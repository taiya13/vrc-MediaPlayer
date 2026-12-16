using UdonSharp;
using UnityEngine;
using SmartMediaPlatform.Recommendation.Udon;

namespace SmartMediaPlatform.World.Udon
{
    /// <summary>
    /// <b>再生の判断をする中核。</b><c>PlayerSession</c> + <c>MediaQueue</c> +
    /// <c>LibraryPlaybackBridge</c> の Udon 版。
    ///
    /// <b>中身は <see cref="SmartMediaPlatform.World.UdonModel.PlaybackModel"/> の写しです。</b>
    /// あちらは純粋 C# で EditMode テスト済み、こちらはそれを UdonSharp の書き方へ
    /// 1 対 1 で移したものです(Phase1-2 の <c>ParallelMediaCatalog</c> →
    /// <c>UdonMediaCatalog</c>、Phase1-3 の <c>RecommendationEngine</c> →
    /// <c>UdonRecommendationEngine</c> と同じ手順)。
    /// <b>アルゴリズムを変えるときは必ず両方を直してください。</b>
    ///
    /// <b>責務は今までと同じ</b>です:
    /// <list type="bullet">
    /// <item>次に何を再生するかを決める</item>
    /// <item>再生予定(Queue)を保つ</item>
    /// <item>再生予定が空のとき、<see cref="UdonRecommendationEngine"/> に候補を出させる</item>
    /// </list>
    /// <b>実際の再生も、URL も、画面のことも知りません。</b>
    /// 再生してほしいものは <see cref="UdonVideoBackend"/> に頼むだけです。
    ///
    /// <b>Phase7-3:「再生中」と「再生予定」を分けました。</b>
    /// Phase7-2 まで「Queue の先頭 = 再生中」だったため、
    /// <b>選ぶだけで再生予定が増える / 再生中を消せない / 補充が勝手に埋める</b>が
    /// 構造的に起きていました。理由と新しい決まりごとは
    /// <see cref="SmartMediaPlatform.World.UdonModel.PlaybackModel"/> に書いてあります。
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonPlayerSession : UdonSharpBehaviour
    {
        [Tooltip("表示用データの窓口(URL は見えない)")]
        public UdonCatalogStore Store;

        [Tooltip("次の候補を出すエンジン")]
        public UdonRecommendationEngine Recommendation;

        [Tooltip("実際に鳴らす相手")]
        public UdonVideoBackend Backend;

        [Tooltip("曲と曲をなめらかに繋ぐ担当(Phase7-5)。"
                 + "空なら今までどおり Backend へ直接読ませます")]
        public UdonCrossfadeCoordinator Crossfade;

        [Tooltip("その人の好み(お気に入り・履歴・再生回数)。Phase7-8。空でも動く")]
        public UdonUserProfile Profile;

        [Tooltip("「…」の中身(繰り返し・おやすみ・URL)。Phase7-9。空でも動く")]
        public UdonPlayerOptions Options;

        [Tooltip("再生予定を一周し続ける(Phase7-9)。"
                 + "取り出したものを後ろへ戻すので、予定が減りません")]
        public bool RepeatQueue;

        [Header("再生予定が空になったときの動き(Phase7-3 / 既定は Phase7-5 で変更)")]
        [Tooltip("曲が終わって再生予定が空だったときにどうするか。"
                 + "0 = 止まる / 1 = いまの 1 曲を繰り返す / 2 = おすすめで流し続ける(既定)。"
                 + "再生予定に何か入っているときは、必ずその先頭へ進みます")]
        [Range(0, 2)]
        public int EndBehaviour = EndBehaviourRecommend;

        [Tooltip("「次へ」を押したのに再生予定が空だったとき、おすすめから選んでよい。"
                 + "選んでも再生予定には積みません(そのまま次の曲になるだけ)")]
        public bool AutoQueueEnabled = true;

        [Header("そのほか")]
        [Tooltip("履歴として保持する上限")]
        public int MaxHistory = 32;

        [Tooltip("続けてこの回数だけ再生に失敗したら自動送りをやめる。0 で無制限。"
                 + "これが無いと「失敗 → 次へ → 失敗」が永遠に回る")]
        public int MaxConsecutiveErrors = 4;

        [Header("同期(Phase5-4)")]
        [Tooltip("動画が終わった / 失敗したときに自分で次へ進む。"
                 + "同期中は持ち主(Owner)だけ true にする")]
        public bool AutoAdvance = true;

        /// <summary>Queue に積める上限(Udon は固定長配列なので上限が要る)。</summary>
        public const int QueueCapacity = 64;

        /// <summary>止まる。<b>既定</b>。</summary>
        public const int EndBehaviourStop = 0;

        /// <summary>いまの 1 曲を繰り返す。</summary>
        public const int EndBehaviourRepeatOne = 1;

        /// <summary>おすすめで流し続ける。</summary>
        public const int EndBehaviourRecommend = 2;

        // ───────── 状態 ─────────

        /// <summary>これから流すものだけ。再生中は入らない(Phase7-3)。</summary>
        private int[] _queue;
        private int _queueCount;

        private int[] _history;
        private int _historyCount;

        /// <summary>いま鳴っている(鳴らそうとしている)もの。無ければ -1。</summary>
        private int _currentIndex = -1;

        private int _selectedIndex = -1;
        private bool _isPlaying;
        private bool _exhausted;
        private int _requestedIndex = -1;
        private int _loadCount;

        // 続けて失敗した回数。実際に鳴り始めたら 0 に戻す。
        private int _consecutiveErrors;

        // カタログに無い URL を流しているか。カタログの曲へ移ると(_currentIndex >= 0)自然に外れる。
        private bool _externalPlaying;
        private string _externalLabel = "";

        // URL を流し始めるたびに 1 つ進める番号(同期用)。同じ URL をもう一度流したときも進むので、
        // 受け取る側は「番号が変わった = 読み直す」で判断できる。
        private int _externalSerial;

        private bool _initialized;

        void Start()
        {
            EnsureInitialized();
        }

        /// <summary>遅延初期化。Start の順序に関係なく安全に呼べるようにする。</summary>
        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _queue = new int[QueueCapacity];
            _history = new int[QueueCapacity];
        }

        // ───────── 読み取り ─────────

        public int QueueCount
        {
            get { EnsureInitialized(); return _queueCount; }
        }

        public int GetQueueAt(int position)
        {
            EnsureInitialized();
            if (position < 0 || position >= _queueCount) return -1;
            return _queue[position];
        }

        /// <summary>
        /// <b>いま鳴っているもの。</b>無ければ -1。
        /// Phase7-3 から Queue とは別の場所を指します。
        /// </summary>
        public int CurrentIndex
        {
            get { return _currentIndex; }
        }

        public bool IsPlaying { get { return _isPlaying; } }

        /// <summary>
        /// <b>カタログに無い URL を流しているか。</b>
        /// このときは <see cref="CurrentIndex"/> が -1 でも「何かが鳴っている」状態です
        /// (再生バー・一時停止・停止が効くようにするため)。
        /// </summary>
        public bool IsExternal { get { return _externalPlaying && _currentIndex < 0; } }

        /// <summary>URL を流しているときの見出し(打ち込まれた URL そのもの)。</summary>
        public string ExternalLabel { get { return IsExternal ? _externalLabel : ""; } }

        // ───────── URL の目印(2026-09-28、URL も重ねてつなぐ)─────────
        //
        // 重ねる担当は「次の曲」を<b>番号</b>で扱います(裏に読ませたのはどれか・入れ替えたらどれへ進むか)。
        // URL には番号が無いので、<b>URL の文字から作った目印</b>を、カタログと重ならない範囲の番号として使います。
        // 同じ URL は必ず同じ目印になるので、持ち主でない人の手元でも同じ番号になります。

        /// <summary>URL の目印の始まり。カタログの番号(0〜数千)とは重ならない。</summary>
        public const int ExternalKeyBase = 268435456;

        /// <summary><paramref name="key"/> が URL の目印か(カタログの番号でないか)。</summary>
        public bool IsExternalKey(int key)
        {
            return key >= ExternalKeyBase;
        }

        /// <summary>URL の文字から目印を作る。空なら -1。</summary>
        public int ExternalKeyOf(string text)
        {
            if (text == null || text.Length == 0) return -1;

            int hash = 0;
            for (int i = 0; i < text.Length; i++) hash = hash * 31 + (int)text[i];

            return ExternalKeyBase + (hash & 0x0FFFFFFF);
        }

        /// <summary>
        /// <b>いまの曲の目印。</b>カタログの曲なら番号、URL なら URL の目印、何も無ければ -1。
        /// 重ねる担当が「表のプレイヤーが、いまの曲を鳴らしているか」を確かめるのに使います。
        /// </summary>
        public int CurrentKey
        {
            get
            {
                if (_currentIndex >= 0) return _currentIndex;
                if (IsExternal) return ExternalKeyOf(_externalLabel);
                return -1;
            }
        }

        /// <summary>
        /// <b>次に流すものの目印。</b>あとで流す URL があれば先頭の URL、無ければ <see cref="PeekNextIndex"/>。
        /// 曲が終わったとき(<see cref="NotifyEnded"/>)と同じ順番です。
        /// </summary>
        public int PeekNextKey()
        {
            if (Options != null && Options.ExternalCount > 0) return Options.ExternalKeyAt(0);
            return PeekNextIndex();
        }

        /// <summary>
        /// <b>重ねて入れ替えたので、次へ進んだことにする。</b>目印が URL なら URL を、番号なら曲を。
        /// 読み込みは済んでいるので頼みません。
        /// </summary>
        public bool CommitAdvanceToKey(int key)
        {
            if (!IsExternalKey(key)) return CommitAdvanceTo(key);
            if (Options == null) return false;

            return Options.AdoptExternalFromQueue(key);
        }

        /// <summary>URL を流し始めるたびに進む番号(同期で「読み直すか」を決めるのに使う)。</summary>
        public int ExternalSerial { get { return _externalSerial; } }

        /// <summary>カタログの曲か URL の、どちらかが「いまの曲」としてあるか。</summary>
        public bool HasCurrent { get { return _currentIndex >= 0 || IsExternal; } }

        public bool IsExhausted { get { return _exhausted; } }

        public int SelectedIndex { get { return _selectedIndex; } }

        public int HistoryCount { get { EnsureInitialized(); return _historyCount; } }

        public int GetHistoryAt(int position)
        {
            EnsureInitialized();
            if (position < 0 || position >= _historyCount) return -1;
            return _history[position];
        }

        public int RequestedIndex { get { return _requestedIndex; } }

        public int LoadCount { get { return _loadCount; } }

        /// <summary>
        /// <b>いま実際に音を出している動画プレイヤー。</b>Phase7-5。
        ///
        /// クロスフェードを使う構成では、A と B が入れ替わりながら鳴るので、
        /// <see cref="Backend"/>(= A 固定)を直接触ると<b>裏側を操作してしまいます</b>。
        /// 止める・鳴らす・時間を読む —— どれもここを通してください。
        /// </summary>
        public UdonVideoBackend ActiveBackend()
        {
            if (Crossfade != null)
            {
                UdonVideoBackend front = Crossfade.Front;
                if (front != null) return front;
            }
            return Backend;
        }

        /// <summary>いま鳴っているものの見出し。何も無ければ空文字。</summary>
        public string CurrentTitle
        {
            get
            {
                int index = CurrentIndex;
                if (index < 0 || Store == null) return "";
                return Store.GetTitle(index);
            }
        }

        // ───────── 一覧の選択 ─────────

        public bool Select(int catalogIndex)
        {
            if (!IsInCatalog(catalogIndex)) return false;

            _selectedIndex = catalogIndex;
            return true;
        }

        /// <summary>一覧の <paramref name="position"/> 番目を選ぶ。</summary>
        public bool SelectAt(int position)
        {
            if (Store == null) return false;
            return Select(Store.GetIndexAt(position));
        }

        public void ClearSelection()
        {
            _selectedIndex = -1;
        }

        // ───────── 再生 ─────────

        public bool Play()
        {
            EnsureInitialized();

            // 人が押したら、失敗の数え直し。
            // 「もう駄目」と諦めたあとでも、もう一度試せるようにするため。
            _consecutiveErrors = 0;

            if (IsExternal)
            {
                // URL を一時停止していた。続きから鳴らす。
                UdonVideoBackend resumed = ActiveBackend();
                if (resumed != null) resumed.Play();
            }
            else if (_currentIndex < 0)
            {
                // まだ何も鳴っていないなら、再生予定の先頭を取り出して始める。
                if (_queueCount == 0) return false;
                if (!TakeFromQueue(0)) return false;
            }
            else if (_requestedIndex != _currentIndex)
            {
                Load(_currentIndex);
            }
            else
            {
                UdonVideoBackend active = ActiveBackend();
                if (active != null) active.Play();
            }

            _isPlaying = true;
            _exhausted = false;
            return true;
        }

        public bool Stop()
        {
            EnsureInitialized();
            if (!HasCurrent) return false;

            _isPlaying = false;
            _holding = false;

            // 混ぜている最中に止められたら、混ぜるのもやめる。
            if (Crossfade != null) Crossfade.CancelFade();

            UdonVideoBackend active = ActiveBackend();
            if (active != null) active.Stop();
            return true;
        }

        public bool TogglePlayPause()
        {
            EnsureInitialized();
            if (!HasCurrent && _queueCount == 0) return false;

            if (_isPlaying)
            {
                _isPlaying = false;

                // 重ねている最中なら、裏も止める(片方だけ鳴り続けないように)。Phase8-5。
                if (Crossfade != null) Crossfade.CancelFade();

                UdonVideoBackend active = ActiveBackend();
                if (active != null) active.Pause();
                return true;
            }
            return Play();
        }

        /// <summary>
        /// <b>次へ進む(人が押したとき)。</b>
        /// 再生予定に何かあれば必ずその先頭へ。空のときだけ、
        /// <see cref="AutoQueueEnabled"/> ならおすすめから 1 件選びます
        /// (選んでも<b>再生予定には積みません</b>)。
        /// </summary>
        public bool Next()
        {
            EnsureInitialized();

            // 最後まで聴かずに送ったなら、それは「飛ばした」ということ(Phase7-8)。
            if (Profile != null && _currentIndex >= 0) Profile.NoteSkipped(_currentIndex);

            // 「あとで流す」に積んだ URL が先。再生予定の一覧でも先頭に出ている。
            // 重ねている最中で、裏でもう鳴っている URL なら、読み直さずにそれを表にする。
            if (Options != null && Options.ExternalCount > 0 && Crossfade != null
                && Crossfade.PromoteNow(Options.ExternalKeyAt(0)))
            {
                return true;
            }
            if (Options != null && Options.TryPlayNextExternal()) return true;

            if (_queueCount > 0) return TakeFromQueue(0);

            int pick = AutoQueueEnabled ? TakeRecommendation() : -1;
            if (pick < 0)
            {
                _exhausted = true;
                return false;
            }

            return MoveTo(pick);
        }

        /// <summary>前へ戻る。履歴が無ければ false。</summary>
        public bool Previous()
        {
            EnsureInitialized();
            if (_historyCount == 0) return false;

            int previous = _history[_historyCount - 1];
            _historyCount--;

            // いま鳴っていたものは、戻ったあとの「次」になる。
            if (_currentIndex >= 0) InsertAt(0, _currentIndex);

            _currentIndex = previous;
            Load(previous);

            _isPlaying = true;
            _exhausted = false;
            return true;
        }

        // ───────── 一覧 / 関連から再生 ─────────

        /// <summary>
        /// <paramref name="catalogIndex"/> を今すぐ再生する。
        ///
        /// <b>再生予定には触りません</b>(Phase7-3)。
        /// 一覧から 1 曲選んだだけで再生予定が増えるのは、
        /// 人から見れば「勝手に追加された」ようにしか見えないためです。
        /// 選んだものが再生予定に入っていた場合だけ、そこからは外します
        /// (いま流し始めたものが「これから流すもの」に残っていたら二重表示になる)。
        /// </summary>
        public bool PlayAt(int catalogIndex)
        {
            EnsureInitialized();
            if (!IsInCatalog(catalogIndex)) return false;

            if (_currentIndex == catalogIndex)
            {
                // すでにこれが鳴っている。止まっていたら鳴らし直すだけ。
                if (_isPlaying) return true;
                return Play();
            }

            _consecutiveErrors = 0;

            // 人が選んだ曲のアーティストを、次に選ぶときの「元のアーティスト」にし直す。
            _homeArtist = "";
            return MoveTo(catalogIndex);
        }

        /// <summary>一覧の <paramref name="position"/> 番目を再生する。</summary>
        public bool PlayVisibleAt(int position)
        {
            if (Store == null) return false;
            return PlayAt(Store.GetIndexAt(position));
        }

        /// <summary>選んでいるものを再生する。</summary>
        public bool PlaySelected()
        {
            return PlayAt(_selectedIndex);
        }

        public bool Enqueue(int catalogIndex)
        {
            EnsureInitialized();
            if (!IsInCatalog(catalogIndex)) return false;
            if (IndexInQueue(catalogIndex) >= 0) return false;
            if (_queueCount >= QueueCapacity) return false;

            _queue[_queueCount] = catalogIndex;
            _queueCount++;
            _exhausted = false;

            // おすすめを裏で仕込んでいたら、予定のほうを優先し直してもらう(Phase7-5)。
            if (Crossfade != null) Crossfade.NotifyQueueChanged();
            return true;
        }

        /// <summary>選んでいるものを Queue の末尾へ積む。</summary>
        public bool EnqueueSelected()
        {
            return Enqueue(_selectedIndex);
        }

        /// <summary>再生予定の先頭に割り込ませる(再生はしない)。</summary>
        public bool PlayNext(int catalogIndex)
        {
            EnsureInitialized();
            if (!IsInCatalog(catalogIndex)) return false;

            int position = IndexInQueue(catalogIndex);
            if (position >= 0)
            {
                if (position != 0) Move(position, 0);
                return true;
            }

            if (_queueCount >= QueueCapacity) return false;

            InsertAt(0, catalogIndex);
            _exhausted = false;

            if (Crossfade != null) Crossfade.NotifyQueueChanged();
            return true;
        }

        /// <summary>選んでいるものを次に割り込ませる。</summary>
        public bool PlayNextSelected()
        {
            return PlayNext(_selectedIndex);
        }

        // ───────── Queue の操作 ─────────

        /// <summary>
        /// 再生予定の <paramref name="position"/> 番目へ飛ぶ。飛び越したものは外れます。
        /// Phase7-3 から<b>先頭(0 番目)も指定できます</b>
        /// (再生中は再生予定に入っていないため)。
        /// </summary>
        public bool JumpTo(int position)
        {
            EnsureInitialized();
            if (position < 0 || position >= _queueCount) return false;

            return TakeFromQueue(position);
        }

        /// <summary>
        /// 再生予定から外す。Phase7-3 から<b>どの位置でも外せます</b>
        /// (以前は先頭 = 再生中だったので外せず、「消しても消えない」が起きていました)。
        /// </summary>
        public bool RemoveFromQueue(int position)
        {
            EnsureInitialized();
            if (position < 0 || position >= _queueCount) return false;

            RemoveAt(position);
            return true;
        }

        /// <summary>
        /// <b>再生予定を空にする。</b>いま鳴っているものはそのまま流れ続けます。
        /// </summary>
        public int ClearUpcoming()
        {
            EnsureInitialized();

            int removed = _queueCount;
            _queueCount = 0;

            // 「あとで流す」URL も再生予定の一覧に出ているので、一緒に空にする。
            if (Options != null) removed += Options.ClearExternal();
            return removed;
        }

        /// <summary>再生予定を空にして、再生も止める。</summary>
        public void ClearQueue()
        {
            EnsureInitialized();
            _queueCount = 0;
            _externalPlaying = false;
            _currentIndex = -1;
            _requestedIndex = -1;
            _isPlaying = false;
        }

        public int IndexInQueue(int catalogIndex)
        {
            EnsureInitialized();
            for (int i = 0; i < _queueCount; i++)
            {
                if (_queue[i] == catalogIndex) return i;
            }
            return -1;
        }

        // ───────── 動画プレイヤーからの知らせ ─────────

        /// <summary>続けて失敗した回数(診断用)。</summary>
        public int ConsecutiveErrors { get { return _consecutiveErrors; } }

        /// <summary>
        /// <b>カタログに無い URL を鳴らし始める。</b>Phase7-9。
        /// カタログの番号は空にします —— カタログの何番でもないので、
        /// 一覧が別の曲を鳴っていることにしてしまわないためです。
        /// 代わりに <see cref="IsExternal"/> が立ち、再生バーや一時停止はそのまま効きます。
        /// </summary>
        /// <param name="label">見出しに出す文字(打ち込まれた URL)。</param>
        public void NotifyExternalPlayback(string label)
        {
            EnsureInitialized();

            // 重ねている最中なら、裏の曲はやめる(URL は表のプレイヤーで鳴らすため)。
            if (Crossfade != null) Crossfade.CancelFade();

            if (_currentIndex >= 0) PushHistory(_currentIndex);

            _currentIndex = -1;
            _requestedIndex = -1;
            _externalPlaying = true;
            _externalLabel = label == null ? "" : label;
            _externalSerial++;
            _isPlaying = true;
            _exhausted = false;
        }

        /// <summary>
        /// <b>同期で「持ち主は URL を流している」と届いた。</b>2026-09-28。
        /// <see cref="ApplySyncedState"/> のあとに呼びます(あちらは URL の印を消すため)。
        /// 読み込みはしません(読むかどうかは <see cref="UdonSyncCoordinator"/> が番号で決める)。
        /// </summary>
        public void ApplySyncedExternal(string label, int serial)
        {
            EnsureInitialized();

            _currentIndex = -1;
            _requestedIndex = -1;
            _externalPlaying = true;
            _externalLabel = label == null ? "" : label;
            _externalSerial = serial;
        }

        /// <summary>実際に鳴り始めた。ここで失敗の数を戻す。</summary>
        public void NotifyStarted()
        {
            _consecutiveErrors = 0;

            // 実際に鳴ったので、待つのをやめる(あとは動画の終わりで進む)。
            _holding = false;

            // ── 実際に鳴り始めたときだけ履歴に積む(Phase7-8)。
            //
            //    <b>「読み込みを頼んだ」ではなく「鳴った」で数えます。</b>
            //    読み込みに失敗した曲や、鳴る前に飛ばした曲が履歴に残ると、
            //    おすすめが「聴いていない曲」を避け始めます。
            if (Profile != null && _currentIndex >= 0) Profile.NotePlayed(_currentIndex);
        }

        /// <summary>
        /// 最後まで再生された。<see cref="UdonVideoBackend"/> から呼ばれる。
        ///
        /// <list type="number">
        /// <item>再生予定に何かあれば<b>必ず</b>その先頭へ進み、再生予定から外す</item>
        /// <item>空なら <see cref="EndBehaviour"/> に従う(既定は停止)</item>
        /// </list>
        ///
        /// <b><see cref="AutoAdvance"/> が false のときは何もしません。</b>
        /// 動画の終了イベントは<b>全員の手元で別々に起きる</b>ので、
        /// 同期中に全員が次へ進むと、人によって違うものが鳴り始めます。
        /// 進むのは持ち主(Owner)だけにして、残りは同期で追いつきます。
        ///
        /// <see cref="SmartMediaPlatform.World.UdonModel.PlaybackModel.NotifyEnded"/> の写しです。
        /// </summary>
        public void NotifyEnded()
        {
            if (!AutoAdvance) return;
            EnsureInitialized();

            // ── 混ぜている最中に飛んできた「終わりました」は、
            //    <b>古いほうの曲</b>のものです(Phase7-5)。
            //    そのまま次へ進めると、裏でもう鳴っている曲を飛ばして
            //    <b>1 曲抜けます</b>。ここは Coordinator に締めてもらいます。
            if (Crossfade != null && Crossfade.IsBusy)
            {
                if (Crossfade.FinishNow()) return;

                // 裏がまだ鳴っていなかった。今までどおりの道で進む。
            }

            // ── おやすみタイマーが「この曲で」なら、ここで止まる(Phase7-9)。
            if (Options != null && Options.ShouldStopAfterTrack())
            {
                _isPlaying = false;

                UdonVideoBackend stopping = ActiveBackend();
                if (stopping != null) stopping.Stop();
                return;
            }

            // ── 「あとで流す」に積まれた URL があれば、そちらが先(Phase7-9)。
            //    人が明示的に積んだものなので、おすすめより優先します。
            if (Options != null && Options.TryPlayNextExternal()) return;

            if (_queueCount > 0)
            {
                TakeFromQueue(0);
                return;
            }

            if (EndBehaviour == EndBehaviourRepeatOne && _currentIndex >= 0)
            {
                Load(_currentIndex);
                _isPlaying = true;
                return;
            }

            // ── URL の動画も 1 曲繰り返す(2026-09-28)。
            //    URL には番号が無いので、上の道(番号で読み直す)を通れず、
            //    おすすめへ進んでしまっていました。同じ URL を読み直してもらいます。
            if (EndBehaviour == EndBehaviourRepeatOne && IsExternal)
            {
                UdonVideoBackend replaying = ActiveBackend();
                if (replaying != null && replaying.ReplayExternal())
                {
                    // 同じ URL でも「もう一度流した」ことを同期で伝えるため、番号を進める。
                    _externalSerial++;
                    _isPlaying = true;
                    return;
                }
            }

            if (EndBehaviour == EndBehaviourRecommend)
            {
                int pick = TakeRecommendation();
                if (pick >= 0)
                {
                    MoveTo(pick);
                    return;
                }
            }

            // 既定 = 停止。
            _isPlaying = false;
            _exhausted = true;

            UdonVideoBackend active = ActiveBackend();
            if (active != null) active.Stop();
        }

        /// <summary>
        /// 再生に失敗した。壊れているものを飛ばして次へ送る。
        ///
        /// <b><see cref="MaxConsecutiveErrors"/> 回続けて失敗したら、そこで諦めます。</b>
        /// 諦めないと、失敗するたびに次を読み込み、その読み込みがまた失敗し …… と
        /// 無限に回ります。VRChat は読み込み回数を制限していて、制限に掛かった
        /// 読み込みは<b>即座に失敗して返る</b>ので、この輪はフレーム単位で回り、
        /// <b>クライアントごと固まります</b>(Phase5-5 で実際に起きました)。
        ///
        /// <b>失敗のときだけは、おすすめを使いません。</b>
        /// 壊れた URL を飛ばすのが目的で、勝手に別の曲を流し始めるためではないからです。
        ///
        /// <see cref="SmartMediaPlatform.World.UdonModel.PlaybackModel.NotifyError"/> の写しです。
        /// </summary>
        public void NotifyError()
        {
            if (!AutoAdvance) return;
            EnsureInitialized();

            // ── 持ち主の手元で失敗しても、曲を飛ばさずに曲の長さぶん待つ(2026-12-15)。
            //    YouTube に止められるかは人によって違うので、ほかの人は聞けているかもしれない。
            //    待っている間、持ち主の手元では BGM が流れます(UdonFallbackAudio)。
            //    続けて失敗しても、曲の長さぶん待ってから進むので、読み込みが空回りしません。
            if (BeginHold()) return;

            _consecutiveErrors++;

            if (MaxConsecutiveErrors > 0 && _consecutiveErrors > MaxConsecutiveErrors)
            {
                _isPlaying = false;
                _exhausted = true;

                Debug.LogWarning("[UdonPlayerSession] 続けて " + _consecutiveErrors
                                 + " 回失敗したので自動送りをやめます。"
                                 + "URL が正しいか確認してください。", gameObject);
                return;
            }

            if (_queueCount > 0)
            {
                TakeFromQueue(0);
                return;
            }

            _isPlaying = false;
            _exhausted = true;
        }

        // ───────── 失敗した曲を待つ(2026-12-15)─────────

        [Tooltip("持ち主の手元で動画が再生できなかったとき、曲を飛ばさずに曲の長さぶん待つ。"
                 + "ほかの人の手元では流れているかもしれないため。URL と長さの分からない曲は今までどおり飛ばす")]
        public bool HoldFailedSongs = true;

        private bool _holding;
        private int _holdIndex = -1;
        private float _holdElapsed;
        private float _holdLastTick;
        private bool _holdTickScheduled;

        /// <summary>失敗した曲を、飛ばさずに待っているところか。</summary>
        public bool IsHolding
        {
            get { return _holding && _holdIndex == _currentIndex && !IsExternal; }
        }

        /// <summary>待つ形に入れたら true(入れなければ今までどおり飛ばす)。</summary>
        private bool BeginHold()
        {
            if (IsHolding) return true;     // 同じ曲の失敗が重ねて届いた

            int duration = Store != null && _currentIndex >= 0 ? Store.GetDurationSeconds(_currentIndex) : 0;
            if (!ShouldHold(HoldFailedSongs, IsExternal, _currentIndex, duration)) return false;

            _holding = true;
            _holdIndex = _currentIndex;
            _holdElapsed = 0f;
            _holdLastTick = Time.time;

            Debug.LogWarning("[UdonPlayerSession] 動画を再生できませんでした。曲を飛ばさずに "
                             + duration + " 秒待ちます(ほかの人の手元では流れているかもしれないため)。",
                             gameObject);

            ScheduleHoldTick();
            return true;
        }

        private void ScheduleHoldTick()
        {
            if (_holdTickScheduled) return;
            _holdTickScheduled = true;
            SendCustomEventDelayedSeconds(nameof(_HoldTick), 1f);
        }

        /// <summary>待っている間、1 秒ごとに呼ばれる。曲の長さぶん待ったら次へ進む。</summary>
        public void _HoldTick()
        {
            _holdTickScheduled = false;
            if (!_holding) return;

            // 曲が変わった・URL になった・止めた —— もう待つ理由が無い。
            if (!IsHolding)
            {
                _holding = false;
                return;
            }

            float now = Time.time;
            _holdElapsed = Advance(_holdElapsed, now - _holdLastTick, _isPlaying);
            _holdLastTick = now;

            int duration = Store != null ? Store.GetDurationSeconds(_currentIndex) : 0;
            if (IsOver(_holdElapsed, duration))
            {
                _holding = false;
                NotifyEnded();
                return;
            }

            ScheduleHoldTick();
        }

        /// <summary>
        /// <see cref="SmartMediaPlatform.World.UdonModel.FailureHoldModel.ShouldHold"/> の写し。
        /// </summary>
        public bool ShouldHold(bool enabled, bool isExternal, int currentIndex, int durationSeconds)
        {
            if (!enabled) return false;
            if (isExternal) return false;
            if (currentIndex < 0) return false;
            return durationSeconds > 0;
        }

        /// <summary>
        /// <see cref="SmartMediaPlatform.World.UdonModel.FailureHoldModel.Advance"/> の写し。
        /// </summary>
        public float Advance(float elapsed, float deltaSeconds, bool playing)
        {
            if (!playing) return elapsed;
            if (deltaSeconds <= 0f) return elapsed;
            return elapsed + deltaSeconds;
        }

        /// <summary>
        /// <see cref="SmartMediaPlatform.World.UdonModel.FailureHoldModel.IsOver"/> の写し。
        /// </summary>
        public bool IsOver(float elapsed, int durationSeconds)
        {
            return elapsed >= durationSeconds;
        }

        // ───────── 同期(Phase5-4)─────────

        /// <summary>
        /// <b>受け取った状態をそのまま当てる。</b>
        /// <see cref="SmartMediaPlatform.World.UdonModel.PlaybackModel.ApplySyncedState"/> の写しです。
        ///
        /// <b>ここは何も判断しません。</b>次に何を再生するかを決めるのは
        /// 今までどおり<b>持ち主(Owner)側のこのクラス</b>で、
        /// 受け取る側はその結果を映すだけです。補充も再生もしません
        /// (実際に動画を読ませるのは <see cref="UdonSyncCoordinator"/> の仕事)。
        ///
        /// <b>中身を検査しません。</b>持ち主がすでに検査したものなので、
        /// ここで弾くと<b>人によって Queue が違う</b>という一番困る形になります。
        /// </summary>
        public void ApplySyncedState(int[] queue, bool isPlaying, int loadedIndex)
        {
            EnsureInitialized();

            int count = queue == null ? 0 : queue.Length;
            if (count > QueueCapacity) count = QueueCapacity;

            for (int i = 0; i < count; i++) _queue[i] = queue[i];
            _queueCount = count;

            // 持ち主が読み込ませているものが、そのまま「再生中」になる(Phase7-3)。
            _currentIndex = loadedIndex;
            _externalPlaying = false;

            _isPlaying = isPlaying;
            if (isPlaying) _exhausted = false;

            _requestedIndex = loadedIndex;
        }

        /// <summary>いまの Queue を写し取る。持ち主が配るために使う。</summary>
        public int[] SnapshotQueue()
        {
            EnsureInitialized();

            int[] snapshot = new int[_queueCount];
            for (int i = 0; i < _queueCount; i++) snapshot[i] = _queue[i];
            return snapshot;
        }

        // ───────── 内部 ─────────

        /// <summary>
        /// 再生予定の <paramref name="position"/> 番目を取り出して再生する。
        /// <b>そこまでの曲は飛ばしたものとして外します</b>(履歴には積む)。
        /// <see cref="SmartMediaPlatform.World.UdonModel.PlaybackModel"/> の同名メソッドの写しです。
        /// </summary>
        private bool TakeFromQueue(int position)
        {
            if (position < 0 || position >= _queueCount) return false;

            int next = _queue[position];

            // 履歴は聴いた順に積む。先に終わったのは「いま鳴っていたもの」で、
            // そのあとに「飛び越した曲」が続く。
            if (_currentIndex >= 0 && _currentIndex != next) PushHistory(_currentIndex);
            for (int i = 0; i < position; i++) PushHistory(_queue[i]);

            // 取り出した位置までを再生予定から外す(飛び越したぶんも一緒に消える)。
            for (int i = position + 1; i < _queueCount; i++) _queue[i - position - 1] = _queue[i];
            _queueCount -= position + 1;

            // ── 再生予定を一周し続けるなら、取り出したものを後ろへ戻す(Phase7-9)。
            //    <b>飛び越したぶんは戻しません。</b>飛ばしたのは人の意思なので、
            //    戻すと「消したのにまた出てくる」になります。
            if (RepeatQueue && _queueCount < QueueCapacity)
            {
                _queue[_queueCount] = next;
                _queueCount++;
            }

            _currentIndex = next;
            Load(next);

            _isPlaying = true;
            _exhausted = false;
            return true;
        }

        /// <summary>いま鳴っているものを履歴へ送り、<paramref name="next"/> へ移る。</summary>
        private bool MoveTo(int next)
        {
            if (!IsInCatalog(next)) return false;

            if (_currentIndex >= 0 && _currentIndex != next) PushHistory(_currentIndex);

            // これから流すものが再生予定にも残っていると二重に見えるので外す。
            int duplicate = IndexInQueue(next);
            if (duplicate >= 0) RemoveAt(duplicate);

            _currentIndex = next;
            Load(next);

            _isPlaying = true;
            _exhausted = false;
            return true;
        }

        /// <summary>
        /// <b>おすすめを 1 件だけ選ぶ。</b>いま鳴っているものと、
        /// すでに再生予定にあるものは選びません。無ければ -1。
        ///
        /// <b>ここで選んだものを再生予定へ積むことはしません</b>(Phase7-3)。
        /// 積んでいたのが「勝手に追加され続ける」の原因でした。
        /// 種は「再生中 → 直近の履歴 → 一覧の先頭」の順です。
        /// </summary>
        private int PickRecommendation()
        {
            // 「このアーティストだけ流す」の間は、おすすめではなくそのアーティストの曲から選ぶ。
            if (IsScoped(_artistScope)) return PickFromArtist();

            if (Recommendation == null || Store == null) return -1;

            int seed = ResolveSeedIndex();
            if (seed < 0) return -1;

            string seedId = Store.GetId(seed);
            if (seedId == null || seedId.Length == 0) return -1;

            // 使えない候補(再生中・再生予定・さっき聴いたもの)があるので多めに出させる。
            // ── 発見の仕組みを通す(Phase7-8)。
            //
            //    以前はここだけ Phase7-3 の重み付き合計を使っていたので、
            //    <b>おすすめタブと自動再生で別のものが出ていました</b>。
            //    再生予定を渡すのは、engine 側で下げてもらうためです。
            int count = Recommendation.GetRecommendations(
                seedId, _queueCount + RecentSkipDepth + 8, _queue, _queueCount);
            if (count <= 0) return -1;

            // ── 元のアーティストを優先する(2026-12-13)。
            //    ほかのアーティストへ寄り道しても、元のアーティストへ戻ってくる。
            //    元のアーティストを聴き尽くしたら、ほかへ移ってそこを新しい「元」にする。
            //    選べなかったときは、下の今までの選び方に任せます。
            if (PreferSameArtist)
            {
                int flow = PickWithArtistFlow(count, seed);
                if (flow >= 0) return flow;
            }

            // ── 0 周目:<b>できるだけ、いまの曲と同じジャンル</b>から選ぶ(2026-12-08)。
            //
            //    上位から等確率で引くだけだと、同じジャンルの曲が少ないカタログでは
            //    「hiphop を聴いていたのに次が AOR」になりやすい(実機で報告あり)。
            //    同じジャンルがおすすめの上位に無ければ、カタログ全体の同じジャンルから引きます。
            //    どちらにも無いときだけ、今までどおりジャンルを問わずに選びます。
            if (KeepGenre)
            {
                string genre = Store.GetGenre(seed);
                if (!IsBlankGenre(genre))
                {
                    int same = PickRandomUsable(count, true, genre);
                    if (same >= 0) return same;

                    same = PickSameGenreFromCatalog(genre);
                    if (same >= 0) return same;

                    // 同じジャンルを全部さっき聴いてしまったら、<b>いちばん前に聴いた曲</b>へ戻る。
                    // ジャンルを変えるより、少し前の曲が流れるほうが「同じ雰囲気」が続く。
                    same = PickSameGenreLongestAgo(genre);
                    if (same >= 0) return same;
                }
            }

            // ── 1 周目:さっき聴いたばかりのものを避けて、<b>ランダムに</b>選ぶ。
            //
            //    <b>先頭から順に選んではいけません。</b>
            //    「A に似ている B」は、たいてい「B に似ている A」でもあるので、
            //    いつも 1 位を取ると A → B → A → B と往復します。
            //    直近に聴いたものを避けたうえで、残りから等確率で引きます。
            int pick = PickRandomUsable(count, true, "");
            if (pick >= 0) return pick;

            // ── 2 周目:それでも見つからないなら、さっき聴いたものも許す。
            //
            //    曲が少ないカタログでは、避けているだけで候補が尽きます。
            //    <b>止まるより、少し前に聴いた曲でも流れ続けるほうがまし</b>です。
            pick = PickRandomUsable(count, false, "");
            if (pick >= 0) return pick;

            // ── 3 周目:おすすめが 1 件も使えないときは、カタログから引く。
            //
            //    <b>ここが無いと、同じ曲を鳴らし直すか止まるかしかありません。</b>
            //    「再生予定が空になったら、おすすめから次を流す」という約束は、
            //    おすすめが尽きた日も守られていなければ意味がないので、
            //    最後は<b>カタログの中の別の曲</b>まで下がって探します。
            return PickAnyOtherFromCatalog();
        }

        /// <summary>
        /// <b>使える候補から 1 つを等確率で引く。</b>Phase7-6。
        ///
        /// 使える候補が何個あるかは最後まで見ないと分からないので、
        /// 配列に貯めずに<b>リザーバー抽出</b>で選びます
        /// (<see cref="SmartMediaPlatform.Recommendation.UdonModel.RecommendationScoringModel.TakeAsRandomPick"/>
        /// の写しです)。
        /// </summary>
        private int PickRandomUsable(int count, bool avoidRecent, string genre)
        {
            int seen = 0;
            int chosen = -1;

            for (int i = 0; i < count; i++)
            {
                int candidate = Recommendation.GetResultIndex(i);
                if (!IsUsableRecommendation(candidate)) continue;
                if (avoidRecent && WasPlayedRecently(candidate)) continue;
                if (!IsBlankGenre(genre) && !SameGenre(Store.GetGenre(candidate), genre)) continue;

                seen++;
                if (seen <= 1 || Random.Range(0, seen) == 0) chosen = candidate;
            }

            return chosen;
        }

        // ───────── 元のアーティストへ戻る(2026-12-13)─────────

        [Tooltip("おすすめで次を選ぶとき、人が選んだ曲のアーティストを優先する。"
                 + "ほかのアーティストを挟みつつ、元のアーティストへ戻ってくる")]
        public bool PreferSameArtist = true;

        [Tooltip("元のアーティストが 2 曲続いたあと、もう 1 曲続ける割合(%)。"
                 + "寄り道したあとは必ず戻って 2 曲は続け、4 曲続いたら必ず 1 回寄り道する")]
        [Range(0, 100)]
        public int SameArtistPercent = 50;

        // 人が曲を選んだときのアーティスト。空なら、次に選ぶときにいまの曲のアーティストにする。
        private string _homeArtist = "";

        /// <summary>いま優先している「元のアーティスト」。無ければ空。</summary>
        public string HomeArtist
        {
            get { return _homeArtist == null ? "" : _homeArtist; }
        }

        /// <summary>
        /// 元のアーティストを優先して 1 曲選ぶ。選べなければ -1(今までの選び方に任せる)。
        /// </summary>
        private int PickWithArtistFlow(int count, int seed)
        {
            if (Store == null) return -1;

            if (!IsScoped(_homeArtist))
            {
                string seedArtist = Store.GetArtist(seed);
                _homeArtist = seedArtist == null ? "" : seedArtist;
            }

            // アーティストが分からない曲なら、今までどおり。
            if (!IsScoped(_homeArtist)) return -1;

            string genre = KeepGenre ? Store.GetGenre(seed) : "";

            int home = PickHomeArtistSong(genre);
            if (home < 0)
            {
                // 元のアーティストを聴き尽くした。ほかへ移り、移った先を新しい「元」にする。
                int moved = PickOtherArtistSong(count, genre);
                if (moved >= 0) _homeArtist = Store.GetArtist(moved);
                return moved;
            }

            bool wantHome = WantHomeArtist(HomeArtistRun(seed), Random.Range(0, 100), SameArtistPercent);
            if (wantHome) return home;

            // 寄り道する。ほかのアーティストが見つからなければ、元のアーティストのまま。
            int other = PickOtherArtistSong(count, genre);
            return other >= 0 ? other : home;
        }

        /// <summary>
        /// <see cref="SmartMediaPlatform.World.UdonModel.ArtistFlowModel.MinHomeRun"/> の写し。
        /// </summary>
        public const int MinHomeRun = 2;

        /// <summary>
        /// <see cref="SmartMediaPlatform.World.UdonModel.ArtistFlowModel.MaxHomeRun"/> の写し。
        /// </summary>
        public const int MaxHomeRun = 4;

        /// <summary>
        /// <see cref="SmartMediaPlatform.World.UdonModel.ArtistFlowModel.WantHomeArtist"/> の写し。
        /// </summary>
        public bool WantHomeArtist(int homeRun, int roll, int homePercent)
        {
            // 寄り道した(いまの曲が元のアーティストではない)なら、戻る。
            // 戻ったばかりなら、もう少し続ける(2026-12-13 実機で「交互になる」と報告)。
            if (homeRun < MinHomeRun) return true;

            // 続きすぎたら、いったんほかへ。同じアーティストばかりにしないため。
            if (homeRun >= MaxHomeRun) return false;

            return roll < homePercent;
        }

        /// <summary>いまの曲までで、元のアーティストが何曲続いているか(いまの曲が違えば 0)。</summary>
        private int HomeArtistRun(int seed)
        {
            if (!InArtistScope(Store.GetArtist(seed), _homeArtist)) return 0;

            int run = 1;

            // いまの曲は履歴に入っていない。URL を流している間は、種が履歴のいちばん後ろ。
            int from = _currentIndex >= 0 ? _historyCount - 1 : _historyCount - 2;
            for (int i = from; i >= 0 && run < MaxHomeRun; i--)
            {
                if (!InArtistScope(Store.GetArtist(_history[i]), _homeArtist)) break;
                run++;
            }
            return run;
        }

        /// <summary>
        /// 元のアーティストの曲を 1 つ引く(さっき聴いた曲・いまの曲・再生予定は避ける)。
        /// ジャンルをそろえる設定なら、同じジャンルの曲だけ。無ければ「聴き尽くした」扱い。
        /// </summary>
        private int PickHomeArtistSong(string genre)
        {
            return PickCatalogByArtist(genre, true);
        }

        /// <summary>
        /// 元のアーティスト以外の曲を 1 つ引く。おすすめの上位を先に見て、無ければカタログ全体から。
        /// </summary>
        private int PickOtherArtistSong(int count, string genre)
        {
            int seen = 0;
            int chosen = -1;

            for (int i = 0; i < count; i++)
            {
                int candidate = Recommendation.GetResultIndex(i);
                if (!IsUsableRecommendation(candidate)) continue;
                if (WasPlayedRecently(candidate)) continue;
                if (InArtistScope(Store.GetArtist(candidate), _homeArtist)) continue;
                if (!IsBlankGenre(genre) && !SameGenre(Store.GetGenre(candidate), genre)) continue;

                seen++;
                if (seen <= 1 || Random.Range(0, seen) == 0) chosen = candidate;
            }
            if (chosen >= 0) return chosen;

            return PickCatalogByArtist(genre, false);
        }

        /// <summary>
        /// カタログから 1 曲引く。<paramref name="home"/> なら元のアーティストの曲、違えばそれ以外。
        /// <paramref name="genre"/> が空ならジャンルを問わない。
        /// </summary>
        private int PickCatalogByArtist(string genre, bool home)
        {
            if (Store == null || Store.Catalog == null) return -1;

            int total = Store.Catalog.Count;
            int seen = 0;
            int chosen = -1;

            for (int i = 0; i < total; i++)
            {
                if (!IsUsableRecommendation(i)) continue;
                if (WasPlayedRecently(i)) continue;
                if (InArtistScope(Store.GetArtist(i), _homeArtist) != home) continue;
                if (!IsBlankGenre(genre) && !SameGenre(Store.GetGenre(i), genre)) continue;

                seen++;
                if (seen <= 1 || Random.Range(0, seen) == 0) chosen = i;
            }

            return chosen;
        }

        [Tooltip("おすすめで次を選ぶとき、できるだけいまの曲と同じジャンルにする。"
                 + "切ると、ジャンルを問わずおすすめの上位から選ぶ(いろいろ聴きたいとき)")]
        public bool KeepGenre = true;

        /// <summary>
        /// カタログ全体から、同じジャンルの曲を 1 つ引く(さっき聴いた曲・いまの曲・再生予定は避ける)。
        /// おすすめの上位に同じジャンルが無かったときに使います。
        /// </summary>
        private int PickSameGenreFromCatalog(string genre)
        {
            if (Store == null || Store.Catalog == null) return -1;

            int total = Store.Catalog.Count;
            int seen = 0;
            int chosen = -1;

            for (int i = 0; i < total; i++)
            {
                if (!IsUsableRecommendation(i)) continue;
                if (WasPlayedRecently(i)) continue;
                if (!SameGenre(Store.GetGenre(i), genre)) continue;

                seen++;
                if (seen <= 1 || Random.Range(0, seen) == 0) chosen = i;
            }

            return chosen;
        }

        /// <summary>
        /// 同じジャンルの曲のうち、<b>いちばん前に聴いた曲</b>を選ぶ(いまの曲・再生予定は避ける)。
        /// 同じジャンルの曲が少なく、全部さっき聴いたときに使います。
        /// </summary>
        private int PickSameGenreLongestAgo(string genre)
        {
            if (Store == null || Store.Catalog == null) return -1;

            int total = Store.Catalog.Count;
            int chosen = -1;
            int chosenLastPlayed = int.MaxValue;

            for (int i = 0; i < total; i++)
            {
                if (!IsUsableRecommendation(i)) continue;
                if (!SameGenre(Store.GetGenre(i), genre)) continue;

                int lastPlayed = LastPlayedAt(i);
                if (lastPlayed < chosenLastPlayed)
                {
                    chosen = i;
                    chosenLastPlayed = lastPlayed;
                }
            }

            return chosen;
        }

        /// <summary>履歴でいちばん新しく聴いた位置。聴いていなければ -1(いちばん前扱い)。</summary>
        private int LastPlayedAt(int catalogIndex)
        {
            for (int i = _historyCount - 1; i >= 0; i--)
            {
                if (_history[i] == catalogIndex) return i;
            }
            return -1;
        }

        private bool IsBlankGenre(string genre)
        {
            return genre == null || genre.Trim().Length == 0;
        }

        /// <summary>同じジャンルか(前後の空白・大文字小文字は無視)。</summary>
        private bool SameGenre(string a, string b)
        {
            if (IsBlankGenre(a) || IsBlankGenre(b)) return false;
            return a.Trim().ToLower() == b.Trim().ToLower();
        }

        /// <summary>
        /// カタログの中から、いま鳴っているもの・再生予定のものを除いて 1 つ引く。
        /// <b>おすすめが尽きたときの最後の砦</b>です。
        /// </summary>
        private int PickAnyOtherFromCatalog()
        {
            if (Store == null || Store.Catalog == null) return -1;

            int total = Store.Catalog.Count;
            int seen = 0;
            int chosen = -1;

            for (int i = 0; i < total; i++)
            {
                if (i == _currentIndex) continue;
                if (IndexInQueue(i) >= 0) continue;

                seen++;
                if (seen <= 1 || Random.Range(0, seen) == 0) chosen = i;
            }

            return chosen;
        }

        // ───────── このアーティストだけ流す(2026-12-07)─────────
        //
        // 限定している間は、<b>再生予定が空になったときの次の曲</b>(おすすめ・▶▶・重ねるときの次)を
        // そのアーティストの曲から選びます。人が再生予定に入れた曲は、今までどおり先に流れます。
        // 同期で全員にそろえます(<see cref="UdonSyncCoordinator"/>)。

        // 限定しているアーティスト。空なら限定していない。
        private string _artistScope = "";

        /// <summary>限定しているアーティスト。空なら限定していない。</summary>
        public string ArtistScope { get { return _artistScope; } }

        /// <summary>アーティストを限定しているか。</summary>
        public bool IsArtistScoped { get { return IsScoped(_artistScope); } }

        /// <summary>
        /// <b>アーティストを限定する(空で解除)。</b>
        /// 裏で読んでいた次の曲が別のアーティストなら、読み直してもらいます。
        /// </summary>
        public void SetArtistScope(string artist)
        {
            _artistScope = artist == null ? "" : artist.Trim();

            // 取っておいた「次」は、限定する前に選んだものなので捨てる。
            _reservedNext = -1;
            _reservedFor = -2;

            if (Crossfade != null) Crossfade.NotifyQueueChanged();
        }

        /// <summary>同期で届いた限定をそのまま当てる(持ち主以外の手元)。</summary>
        public void ApplySyncedArtistScope(string artist)
        {
            string value = artist == null ? "" : artist;
            if (value == _artistScope) return;

            _artistScope = value;
            _reservedNext = -1;
            _reservedFor = -2;
        }

        /// <summary>
        /// <b>このアーティストだけ流し始める。</b>いま鳴っているのがそのアーティストの曲ならそのまま続け、
        /// そうでなければ(何も鳴っていない・URL・別の人)そのアーティストの曲をすぐ流します。
        /// </summary>
        /// <returns>そのアーティストの曲が鳴っている(鳴らし始めた)なら true。曲が無ければ false。</returns>
        public bool PlayArtistOnly(string artist)
        {
            EnsureInitialized();
            SetArtistScope(artist);
            if (!IsScoped(_artistScope)) return false;

            if (_currentIndex >= 0 && InArtistScope(Store.GetArtist(_currentIndex), _artistScope))
            {
                if (_isPlaying) return true;
                return Play();
            }

            int pick = PickFromArtist();
            if (pick < 0) return false;

            _consecutiveErrors = 0;
            return MoveTo(pick);
        }

        /// <summary>
        /// 限定しているアーティストの曲から 1 つを等確率で選ぶ。
        /// 1 周目はさっき聴いた曲を避け、2 周目は許し、3 周目はいまの曲も許す(1 曲しか無い人のため)。
        /// </summary>
        private int PickFromArtist()
        {
            int pick = PickFromArtistPass(true, false);
            if (pick >= 0) return pick;

            pick = PickFromArtistPass(false, false);
            if (pick >= 0) return pick;

            return PickFromArtistPass(false, true);
        }

        private int PickFromArtistPass(bool avoidRecent, bool allowCurrent)
        {
            if (Store == null || Store.Catalog == null) return -1;

            int total = Store.Catalog.Count;
            int seen = 0;
            int chosen = -1;

            for (int i = 0; i < total; i++)
            {
                if (!InArtistScope(Store.GetArtist(i), _artistScope)) continue;
                if (!allowCurrent && i == _currentIndex) continue;
                if (IndexInQueue(i) >= 0) continue;
                if (avoidRecent && WasPlayedRecently(i)) continue;

                seen++;
                if (seen <= 1 || Random.Range(0, seen) == 0) chosen = i;
            }

            return chosen;
        }

        // ── 以下 3 つは SmartMediaPlatform.World.UdonModel.ArtistScopeModel の写しです。

        private string NormalizeArtist(string artist)
        {
            if (artist == null) return "";
            return artist.Trim().ToLower();
        }

        private bool IsScoped(string scope)
        {
            return NormalizeArtist(scope).Length > 0;
        }

        private bool InArtistScope(string artist, string scope)
        {
            string wanted = NormalizeArtist(scope);
            if (wanted.Length == 0) return true;

            return NormalizeArtist(artist) == wanted;
        }

        /// <summary>おすすめとして使えるか(カタログにあり、いま鳴っておらず、予定にも無い)。</summary>
        private bool IsUsableRecommendation(int candidate)
        {
            if (!IsInCatalog(candidate)) return false;
            if (!InArtistScope(Store.GetArtist(candidate), _artistScope)) return false;
            if (candidate == _currentIndex) return false;
            if (IndexInQueue(candidate) >= 0) return false;
            return true;
        }

        /// <summary>
        /// <b>直近この数だけ聴いたものは、おすすめで選ばない。</b>Phase7-5。
        /// 大きくしすぎると、曲が少ないカタログで候補が尽きます
        /// (尽きたときは 2 周目で拾うので、止まりはしません)。
        /// </summary>
        [Tooltip("おすすめで自動再生するとき、直近この曲数は選び直さない")]
        public int RecentSkipDepth = 8;

        private bool WasPlayedRecently(int catalogIndex)
        {
            if (RecentSkipDepth <= 0) return false;

            int from = _historyCount - RecentSkipDepth;
            if (from < 0) from = 0;

            for (int i = from; i < _historyCount; i++)
            {
                if (_history[i] == catalogIndex) return true;
            }
            return false;
        }

        // ───────── クロスフェード用の覗き見(Phase7-5)─────────

        /// <summary>
        /// <b>次に流れるものを、状態を変えずに教える。</b>
        ///
        /// クロスフェードは曲が終わる<b>前</b>に次を読み始める必要があります。
        /// ところが「次へ進む」(<see cref="Next"/>)を先に呼ぶと、
        /// まだ前の曲が鳴っているのに履歴も再生予定も動いてしまいます。
        /// <b>覗くだけ</b>と<b>実際に進む</b>を分けているのはそのためです。
        ///
        /// 実際に進むときは <see cref="CommitAdvanceTo"/> を呼びます。
        /// </summary>
        /// <returns>次の catalog index。無ければ -1。</returns>
        public int PeekNextIndex()
        {
            EnsureInitialized();

            // 再生予定が最優先。ここは Next() と同じ順番でなければならない。
            if (_queueCount > 0) return _queue[0];

            if (!AutoQueueEnabled) return -1;
            if (EndBehaviour != EndBehaviourRecommend) return -1;

            // ── おすすめは<b>1 曲の間に 1 回だけ選び、そのまま取っておく</b>(Phase8-5)。
            //
            //    選び方にはランダムが入っているので、覗くたびに選び直すと
            //    <b>裏で読み込んだ曲と、実際に次に流れる曲が食い違います</b>。
            //    見回りは 0.1 秒ごとなので、毎回選ぶと重くもなります。
            if (_reservedFor == _currentIndex)
            {
                if (_reservedNext < 0) return -1;
                if (IsUsableRecommendation(_reservedNext)) return _reservedNext;
            }

            // 持ち主でない人は、自分では選ばない。持ち主が選んだものが同期で届く
            // (人によって違う曲を裏で読み込まないように)。
            if (!AutoAdvance) return -1;

            int pick = PickRecommendation();
            _reservedNext = pick;
            _reservedFor = _currentIndex;
            return pick;
        }

        // おすすめで選んで取っておいた次の曲と、そのとき鳴っていた曲。
        // 鳴っている曲が変われば、取っておいたものは使わない。
        private int _reservedNext = -1;
        private int _reservedFor = -2;

        /// <summary>
        /// <b>おすすめから次の曲を取り出す。</b>取っておいたものがあればそれを使う(Phase8-5)。
        /// 覗いたとき(<see cref="PeekNextIndex"/>)と、実際に進むときで、同じ曲になります。
        /// </summary>
        private int TakeRecommendation()
        {
            int pick;

            if (_reservedFor == _currentIndex && _reservedNext >= 0
                && IsUsableRecommendation(_reservedNext))
            {
                pick = _reservedNext;
            }
            else
            {
                pick = PickRecommendation();
            }

            _reservedNext = -1;
            _reservedFor = -2;
            return pick;
        }

        /// <summary>
        /// <b>持ち主が選んだ「次の曲」を受け取る。</b>Phase8-5。
        /// <see cref="ApplySyncedState"/> のあとに呼ぶ(いま鳴っている曲に紐づけるため)。
        /// </summary>
        public void ApplySyncedNext(int next)
        {
            EnsureInitialized();

            _reservedNext = next;
            _reservedFor = _currentIndex;
        }

        /// <summary>
        /// <b>いまは曲を重ねてはいけないか。</b>Phase8-5。
        /// おやすみタイマーが「この曲で止める」になっている・あとで流す URL が積まれている、のどちらか。
        /// どちらも「次の曲へ進む」より優先されるので、裏で次の曲を鳴らしてはいけません。
        /// </summary>
        public bool CrossfadeBlocked()
        {
            if (Options == null) return false;

            // あとで流す URL も、いまは重ねてつなげる(2026-09-28)ので、止める理由にはしない。
            return Options.WillStopAfterTrack();
        }

        /// <summary>
        /// <b>覗いておいた次の曲へ、実際に移る。</b>
        ///
        /// <b>動画は読み込ませません。</b>クロスフェードでは、
        /// もう裏で読み終わって鳴っているものへ移るからです
        /// (ここで読み込ませると、鳴っているものを読み直してしまいます)。
        /// </summary>
        /// <returns>移れたら true。</returns>
        public bool CommitAdvanceTo(int catalogIndex)
        {
            EnsureInitialized();
            if (!IsInCatalog(catalogIndex)) return false;

            if (_currentIndex >= 0 && _currentIndex != catalogIndex)
            {
                PushHistory(_currentIndex);
            }

            // 再生予定に入っていたぶんは、そこから外す。
            int inQueue = IndexInQueue(catalogIndex);
            if (inQueue >= 0) RemoveAt(inQueue);

            _currentIndex = catalogIndex;

            // 読み込みは済んでいるので、頼まない。数だけ合わせる。
            _requestedIndex = catalogIndex;
            _loadCount++;

            _isPlaying = true;
            _exhausted = false;
            return true;
        }

        private int ResolveSeedIndex()
        {
            if (_currentIndex >= 0) return _currentIndex;
            if (_historyCount > 0) return _history[_historyCount - 1];
            if (Store != null && Store.Count > 0) return Store.GetIndexAt(0);
            return -1;
        }

        private void Load(int catalogIndex)
        {
            _requestedIndex = catalogIndex;
            _loadCount++;

            // ── クロスフェードを使う構成なら、そちらに任せる(Phase7-5)。
            //
            //    ここを通るのは<b>「いますぐ切り替える」道</b>だけです
            //    (人が曲を選んだ・次へを押した・失敗して飛ばした)。
            //    混ぜながら移るときは Coordinator が裏で読み込んでから
            //    CommitAdvanceTo を呼ぶので、ここは通りません。
            if (Crossfade != null)
            {
                Crossfade.PlayImmediate(catalogIndex);
                return;
            }

            if (Backend != null) Backend.LoadAndPlay(catalogIndex);
        }

        private bool IsInCatalog(int catalogIndex)
        {
            if (catalogIndex < 0) return false;
            if (Store == null || Store.Catalog == null) return false;
            return catalogIndex < Store.Catalog.Count;
        }

        private void PushHistory(int catalogIndex)
        {
            if (catalogIndex < 0) return;

            if (_historyCount >= MaxHistory || _historyCount >= QueueCapacity)
            {
                for (int i = 1; i < _historyCount; i++) _history[i - 1] = _history[i];
                _historyCount--;
            }

            _history[_historyCount] = catalogIndex;
            _historyCount++;
        }

        private void RemoveAt(int position)
        {
            for (int i = position + 1; i < _queueCount; i++) _queue[i - 1] = _queue[i];
            _queueCount--;
        }

        private bool InsertAt(int position, int catalogIndex)
        {
            if (_queueCount >= QueueCapacity) return false;

            for (int i = _queueCount; i > position; i--) _queue[i] = _queue[i - 1];
            _queue[position] = catalogIndex;
            _queueCount++;
            return true;
        }

        private void Move(int from, int to)
        {
            if (from == to || from < 0 || from >= _queueCount) return;
            if (to < 0 || to >= _queueCount) return;

            int value = _queue[from];
            if (from < to)
            {
                for (int i = from; i < to; i++) _queue[i] = _queue[i + 1];
            }
            else
            {
                for (int i = from; i > to; i--) _queue[i] = _queue[i - 1];
            }
            _queue[to] = value;
        }
    }
}
