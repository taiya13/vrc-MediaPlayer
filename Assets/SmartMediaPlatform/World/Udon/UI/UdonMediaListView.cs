using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

namespace SmartMediaPlatform.World.Udon.UI
{
    /// <summary>
    /// <b>一覧 1 つぶん。</b>Library / 関連 / Queue を<b>この 1 クラスで兼ねます</b>。Phase5-3。
    ///
    /// <b>判断ロジックを 1 つも持っていません。</b>やることは 2 つだけです:
    /// <list type="number">
    /// <item><see cref="UdonCatalogStore"/> / <see cref="UdonPlayerSession"/> の内容を行へ書き写す</item>
    /// <item>行が押されたら <see cref="UdonMediaController"/> へ中継する</item>
    /// </list>
    /// 次に何を再生するかは今までどおり <see cref="UdonPlayerSession"/> が決めます。
    ///
    /// <b>なぜ 3 種類を 1 クラスにしたのか</b><br/>
    /// Phase5-2 は <c>UdonMediaPlayerUI</c> が Library / 関連 / Queue の
    /// <b>3 つぶんの表示を丸ごと抱えて</b>いました。行数を変えるにも、
    /// 一覧を 1 つ増やすにも、あの 1 クラスを触ることになります。
    /// ここでは<b>「どこから引くか」を <see cref="Source"/> の番号 1 つ</b>にしたので、
    /// <list type="bullet">
    /// <item>壁パネルは 3 つ置く / リモコンは Queue だけ 1 つ置く …… <b>Prefab の違いだけ</b></item>
    /// <item>履歴やプレイリストを足す …… <b>番号を 1 つ増やすだけ</b></item>
    /// </list>
    /// で済みます。
    ///
    /// <b>URL は見えません。</b>引くのは <see cref="UdonCatalogStore"/> 越しだけなので、
    /// Phase4-2 で決めた「URL を知るのは <c>UdonVideoBackend</c> だけ」は保たれています。
    ///
    /// <b>スクロールの数え方は
    /// <see cref="SmartMediaPlatform.World.UdonModel.ListScrollModel"/> の写しです。</b>
    /// あちらは純粋 C# で EditMode テスト済み、こちらはそれを UdonSharp の書き方へ
    /// 1 対 1 で移したものです(Phase5-2 の <c>PlaybackModel</c> →
    /// <see cref="UdonPlayerSession"/> と同じ手順)。
    /// <b>数え方を変えるときは必ず両方を直してください。</b>
    ///
    /// <b>Phase5-5 でページ送りをやめました。</b>
    /// ページ送りは最終ページが半端に空き、1 件だけ先を見ることもできません。
    /// いまは<b>「先頭に見えている位置」<see cref="Offset"/> だけ</b>を持ち、
    /// 最後まで送っても行が埋まったままになります。
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonMediaListView : UdonSharpBehaviour
    {

        // ───────── 言葉(2026-12-15)─────────

        [Tooltip("パネルの言葉(日本語・英語・中国語・韓国語)。空なら日本語のまま。UdonMediaPanel が入れる")]
        public SmartMediaPlatform.World.Udon.UdonLocalizer Localizer;

        private string Tr(int key, string ja)
        {
            return Localizer != null ? Localizer.T(key) : ja;
        }

        private string Tr1(int key, string ja, string a)
        {
            return Localizer != null ? Localizer.F1(key, a) : ja.Replace("{0}", a);
        }

        private string Tr2(int key, string ja, string a, string b)
        {
            return Localizer != null ? Localizer.F2(key, a, b) : ja.Replace("{0}", a).Replace("{1}", b);
        }

        private string Tr3(int key, string ja, string a, string b, string c)
        {
            return Localizer != null
                ? Localizer.F3(key, a, b, c)
                : ja.Replace("{0}", a).Replace("{1}", b).Replace("{2}", c);
        }

        /// <summary>カタログの一覧(絞り込み済み)。</summary>
        public const int SourceLibrary = 0;

        /// <summary>いま鳴っているものの関連。</summary>
        public const int SourceRelated = 1;

        /// <summary>再生予定(これから流すものだけ。再生中は入らない)。</summary>
        public const int SourceQueue = 2;

        /// <summary>アーティスト(チャンネル)の一覧。曲ではなく名前が並ぶ(Phase7-6)。</summary>
        public const int SourceArtist = 3;

        /// <summary>お気に入り(Phase7-8)。</summary>
        public const int SourceFavorite = 4;

        /// <summary>最近聴いたもの(Phase7-8)。</summary>
        public const int SourceHistory = 5;

        /// <summary>名前を付けて取っておいたプレイリスト(Phase8-3)。曲ではなく棚の中身が並ぶ。</summary>
        public const int SourcePlaylist = 6;

        [Header("何の一覧か")]
        [Tooltip("0=Library / 1=関連 / 2=Queue / 3=アーティスト / 4=お気に入り / 5=履歴 / 6=プレイリスト")]
        public int Source = SourceLibrary;

        [Header("アーティストで絞る(Phase7-6)")]
        [Tooltip("空でなければ、このアーティストの曲だけを出す。"
                 + "アーティスト一覧から選ばれると書き換わる")]
        public string ArtistFilter = "";

        [Tooltip("アーティスト一覧の側だけ入れる。ここで選んだ結果を映す曲の一覧")]
        public UdonMediaListView SongList;

        [Tooltip("アーティスト一覧の側だけ入れる。選んだあとに開くタブ。"
                 + "レールとして曲の一覧の横に置くときは空にすること"
                 + "(同じ画面にいるので、タブを切り替える必要がない)")]
        public UdonMediaTabs Tabs;

        [Header("レールとして使うとき(Phase8-2)")]
        [Tooltip("先頭に「すべて」を足す。絞り込みを解除する道がここにしかない")]
        public bool ShowAllEntry;

        [Tooltip("その「すべて」に出す文字")]
        public string AllArtistsLabel = "すべて";

        [Header("このアーティストだけ流す(2026-12-07。曲の一覧だけ)")]
        [Tooltip("「〇〇だけ流す」ボタン。アーティストを選んでいるか、限定中のときだけ出す。空でも動く")]
        public GameObject ArtistScopeButton;

        [Tooltip("そのボタンの文字")]
        public Text ArtistScopeLabel;

        [Header("好み(Phase7-8)")]
        [Tooltip("お気に入り・履歴の持ち主。空だと ♥ と履歴タブが動かない")]
        public SmartMediaPlatform.World.Udon.UdonUserProfile Profile;

        [Tooltip("お気に入りの並びを出す先(お気に入りタブだけ)")]
        public Text SortLabel;

        [Tooltip("選んだあとに開くタブの番号")]
        public int SongTabIndex = 1;

        [Tooltip("見出しに出す文字。空なら種類に合わせて「すべての曲 / おすすめ / 再生予定」")]
        public string HeaderLabel = "";

        [Header("プレイリスト(Phase8-3。プレイリストの一覧だけ)")]
        [Tooltip("取っておいたプレイリストの棚。UdonMediaPanel が Core から入れる")]
        public SmartMediaPlatform.World.Udon.UdonPlaylistShelf Shelf;

        [Tooltip("保存するときの名前を打つ欄。空でも動く(そのときは自動で名前が付く)")]
        public VRC.SDK3.Components.VRCUrlInputField NameField;

        [Tooltip("保存ボタンの文字。「〜に上書き保存」のように、押す前に何が起きるかを書く")]
        public Text SaveLabel;

        [Tooltip("「消す」を 1 回押してから、もう一度押せば消える状態でいる秒数")]
        [Range(1f, 10f)]
        public float DeleteConfirmSeconds = 3f;

        [Header("つなぎ先(UdonMediaPanel が自動で入れる)")]
        [Tooltip("状態の 1 行を出す先")]
        public UdonMediaPanel Panel;

        [Tooltip("操作を伝える窓口")]
        public UdonMediaController Controller;

        [Tooltip("表示するもとの状態")]
        public UdonPlayerSession Session;

        [Tooltip("表示用データの窓口(URL は見えない)")]
        public UdonCatalogStore Store;

        /// <summary>
        /// <b>再生予定の一覧の先頭に、あとで流す URL を出すために読みます。</b>
        /// 空なら URL は出ません。<c>UdonMediaPanel</c> が「…」の中身から入れます。
        /// URL は、曲が終わったときに再生予定の曲より先に流れるので、先頭に並べます。
        /// </summary>
        [Tooltip("あとで流す URL を持っている所。UdonMediaPanel が自動で入れる")]
        public SmartMediaPlatform.World.Udon.UdonPlayerOptions Options;

        /// <summary>URL の行に出す見出し。</summary>
        public string ExternalRowTitle = "URL の動画";

        [Header("行(この数がそのまま一度に見える行数)")]
        public UdonMediaListRow[] Rows;

        [Header("見出し / スクロール(空でも動く)")]
        public Text HeaderText;

        [Tooltip("「7〜12 / 24 件」の形で出す")]
        public Text RangeText;

        [Tooltip("先頭では隠す")]
        public GameObject ScrollUpButton;

        [Tooltip("末尾では隠す")]
        public GameObject ScrollDownButton;

        [Tooltip("いま鳴っているもの(無ければ先頭)へ戻る。先頭にいるときは隠す")]
        public GameObject ScrollHomeButton;

        [Tooltip("いまどのあたりを見ているかを示すつまみ(RectTransform を動かす)")]
        public RectTransform ScrollHandle;

        [Tooltip("1 件も無いときだけ出す")]
        public GameObject EmptyMessage;

        [Tooltip("1 件も無いときの文字。空なら種類に合わせた文を出す")]
        public Text EmptyText;

        [Header("スクロール")]
        [Tooltip("先頭に見えている位置(0 から)")]
        public int Offset;

        [Tooltip("ホイールとつまみの担当。空でも ▲▼ ボタンだけで動きます")]
        public UdonListScroller Scroller;

        [Header("いま見ているチャンネル(Phase7-3)")]
        [Tooltip("一覧の上に貼り付いて残るチャンネル名。空でも動く")]
        public Text StickyChannelText;

        [Tooltip("その帯そのもの。チャンネルまとめでないときは隠す")]
        public GameObject StickyChannelBand;

        [Tooltip("▲▼ 1 回で動く行数。0 なら「1 画面 − 1 行」(1 行だけ残して目印にする)")]
        public int ScrollStep;

        [Tooltip("曲が変わったら、鳴っている行が見えるところまで自動で戻す")]
        public bool FollowNowPlaying;

        [Header("続けて押すと速くなる(VR ではボタンしか押せないため)")]
        [Tooltip("連打すると 1 回で動く行数が増える")]
        public bool ScrollAcceleration = true;

        [Tooltip("この秒数以内に続けて押されたら「連打」とみなす")]
        [Range(0.1f, 1.5f)]
        public float AccelerationWindow = 0.45f;

        [Tooltip("連打 1 回ごとに何倍にするか")]
        [Range(1f, 4f)]
        public float AccelerationFactor = 1.8f;

        [Tooltip("加速しても 1 回でこれ以上は動かない")]
        public int MaxScrollStep = 64;

        [Header("検索とまとめ(Phase7-2。すべての曲のときだけ効く)")]
        [Tooltip("検索欄。空でも動く。押すと VRChat のキーボードが出る")]
        public VRC.SDK3.Components.VRCUrlInputField SearchField;

        [Tooltip("検索中だけ出す「×」。空でも動く")]
        public GameObject SearchClearButton;

        [Tooltip("何件当たったかを出す先。空でも動く")]
        public Text SearchResultText;

        [Tooltip("チャンネルごとにまとめて、折りたためるようにする")]
        public bool GroupByChannel = true;

        [Header("押した感じ")]
        [Tooltip("押した行に印を出す秒数。0 で無効")]
        [Range(0f, 2f)]
        public float TouchFeedbackSeconds = 0.6f;

        [Tooltip("同じ行をこの秒数以内に 2 回押されたら 2 回目を捨てる。0 で無効")]
        public float DoubleFireGuard = 0.25f;

        // 行 → catalog index。Refresh のたびに焼き直す。
        // 「画面に出ているもの」と「押したときに再生するもの」を必ず一致させるため、
        // 押された時点で引き直すのではなく、描いた時点の対応を持っておく。
        private int[] _shown;
        private bool _initialized;

        // 直近に受けた押下(二重発火よけ + 押した感じの表示)
        private int _lastRow = -1;
        private int _lastKind = -1;
        private float _lastAt = -999f;

        // 押した行の印。位置で覚えるのは、スクロールしても
        // 「押したのはこの曲」がずれないようにするため。
        private int _touchedPosition = -1;
        private float _touchedAt = -999f;

        // 追いかけ済みの曲(FollowNowPlaying 用)
        private int _followedIndex = -2;

        // 検索とまとめ(Phase7-2)。
        // _viewIndex が -1 なら、その位置はチャンネルの見出し。
        private int[] _viewIndex;
        private string[] _viewName;
        private int[] _viewSize;
        private int _viewLength;

        private string _query = "";
        private string[] _collapsed;
        private int _collapsedCount;
        private int _builtFor = -1;

        // 連打の加速(ListScrollModel の写し)
        private float _lastScrollAt = -999f;
        private int _runLength;
        private int _lastDirection;

        void Start()
        {
            EnsureInitialized();
        }

        /// <summary>遅延初期化。Start の順序に関係なく安全に呼べるようにする。</summary>
        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _shown = new int[RowCount()];
            _shownNames = new string[RowCount()];
        }

        /// <summary>1 ページの行数。</summary>
        public int RowCount()
        {
            return Rows == null ? 0 : Rows.Length;
        }

        /// <summary>この一覧の総件数(見出しの行も 1 つと数える)。</summary>
        public int TotalCount()
        {
            if (Source == SourceQueue) return ExternalRows() + (Session != null ? Session.QueueCount : 0);
            if (Source == SourceFavorite) return Profile != null ? Profile.FavoriteCount : 0;
            if (Source == SourceHistory) return Profile != null ? Profile.HistoryCount : 0;
            if (Source == SourcePlaylist) return Shelf != null ? Shelf.Count : 0;
            if (Source == SourceRelated) return ResolveRelated().Length;

            if (UsesView())
            {
                EnsureView();
                return _viewLength;
            }

            return Store != null ? Store.Count : 0;
        }

        // ───────── 検索とチャンネルまとめ(Phase7-2)─────────

        /// <summary>
        /// 「すべての曲」だけが、検索とまとめを通ります。
        /// <b>再生予定を検索しても意味がありません</b>し、
        /// おすすめは並びそのものに意味があるためです。
        /// </summary>
        public bool UsesView()
        {
            if (Store == null) return false;
            return Source == SourceLibrary || Source == SourceArtist;
        }

        /// <summary>検索欄が変わったとき。<c>InputField.onValueChanged</c> から呼ぶ。</summary>
        public void OnSearchChanged()
        {
            if (ApplySearchFieldText()) Refresh();
        }

        /// <summary>
        /// <see cref="Refresh"/> から毎回呼ぶポーリング版。
        /// <b>変わっていれば取り込むだけで、ここから <see cref="Refresh"/> は呼びません</b>
        /// (呼び出し元がすでに <see cref="Refresh"/> の中にいるため、
        ///  ここで呼び返すと同じ 1 回の書き直しが二重に走ります)。
        /// </summary>
        private void PollSearchField()
        {
            ApplySearchFieldText();
        }

        /// <summary>
        /// 検索欄の文字を読み、変わっていれば取り込む。
        /// <see cref="OnSearchChanged"/>(イベント経路)と
        /// <see cref="PollSearchField"/>(毎フレーム経路)の共通部分です。
        /// </summary>
        /// <returns>変わっていたら true。</returns>
        private bool ApplySearchFieldText()
        {
            string typed = ReadSearchField();

            // 「×」で消したときの文字は、打ち直されるまで無かったことにする。
            // (VRCUrlInputField の中身は Udon から書き換えられないので、
            //  見た目を消す代わりに<b>こちらが読まない</b>ことで消します)
            if (_clearedText != null && typed == _clearedText) typed = "";

            if (typed == _query) return false;

            _query = typed;

            // 検索し直したら先頭から見せる。前の位置に留まると
            // 「打ったのに何も出ない」ように見える。
            Offset = 0;
            _builtFor = -1;

            return true;
        }

        /// <summary>
        /// <b>VRChat のキーボードを出す。</b>Phase7-6。
        ///
        /// 検索欄(<c>InputField</c>)は、<b>uGUI のポインターで選ばれたとき</b>に
        /// VRChat がキーボードを出します。このワールドではそのポインターが
        /// 届いていないので、いつまでも開きませんでした。
        ///
        /// <b>選ぶところだけ、こちらから代わりにやります。</b>
        /// 枠のどこを「使う」でもここへ来て、キーボードが開きます。
        /// 打った文字は今までどおり <see cref="PollSearchField"/> が拾うので、
        /// 検索の仕組みには手を入れていません。
        ///
        /// Phase7-6 の前に置いていた<b>ワールド内キーボードは廃止しました</b>
        /// (一覧に重なって邪魔になるうえ、日本語が打てないため)。
        /// </summary>
        public void OpenSearchKeyboard()
        {
            if (SearchField == null) return;

            SearchField.Select();
            SearchField.ActivateInputField();
        }

        // 「×」で消したときの文字。これと同じ間は「検索していない」とみなす。
        private string _clearedText;

        /// <summary>
        /// <b>検索欄の文字を読む。</b>Phase7-10。
        ///
        /// <c>VRCUrlInputField</c> で Udon から触れるのは
        /// <c>GetUrl()</c> <b>だけ</b>です。<c>text</c> は
        /// 「Method is not exposed to Udon」で弾かれます。
        /// 打ち込まれた文字は URL として包まれて返ってくるので、
        /// そこから中身を取り出します。
        /// </summary>
        private string ReadSearchField()
        {
            if (SearchField == null) return "";

            VRC.SDKBase.VRCUrl url = SearchField.GetUrl();
            if (url == null) return "";

            string text = url.Get();
            return text == null ? "" : text;
        }

        /// <summary>検索をやめる。「×」から呼ぶ。</summary>
        public void ClearSearch()
        {
            // ── <b>欄の中身は書き換えません</b>(Phase7-10)。
            //
            //    Udon から触れるのは <c>GetUrl()</c> だけで、
            //    <c>text</c> も <c>SetUrl</c> も白名簿に無い版があります。
            //    そこで「いま入っている文字は無かったことにする」と覚えておき、
            //    <b>読む側で消します</b>。打ち直せばまた効きます。
            _clearedText = ReadSearchField();

            _query = "";
            Offset = 0;
            _builtFor = -1;

            Refresh();
        }

        /// <summary>
        /// 一覧の中身を組み直す。
        ///
        /// <b>毎フレームは作りません。</b>作り直すのは
        /// <list type="bullet">
        /// <item>検索の文字が変わったとき</item>
        /// <item>チャンネルをたたんだ / 開いたとき</item>
        /// <item>カタログの件数が変わったとき</item>
        /// </list>
        /// の 3 つだけです。200 曲を毎フレーム並べ直すと確実に重くなります。
        /// </summary>
        private void EnsureView()
        {
            int catalogCount = Store != null ? Store.Count : 0;

            // 曲数が同じでも、選んでいるアーティストが変わったら中身は別物です。
            // ここを見ていないと、<b>前に選んだアーティストの曲が残ります</b>。
            string filter = ArtistFilter != null ? ArtistFilter : "";
            bool sameFilter = filter == _builtForArtist;

            if (_builtFor == catalogCount && sameFilter && _viewIndex != null) return;

            _builtFor = catalogCount;
            _builtForArtist = filter;
            BuildView(catalogCount);
        }

        // 直前に組んだときのアーティスト絞り込み。
        private string _builtForArtist = "";

        private void BuildView(int catalogCount)
        {
            // 見出しは多くても曲数と同じ数までしか出ない(1 曲 1 チャンネルの場合)。
            int capacity = catalogCount * 2 + 2;

            _viewIndex = new int[capacity];
            _viewName = new string[capacity];
            _viewSize = new int[capacity];
            _viewLength = 0;

            string query = _query != null ? _query.Trim().ToLower() : "";

            if (Source == SourceArtist)
            {
                FillArtists(catalogCount, query);
                RefreshSearchChrome(query);
                return;
            }

            // アーティストを 1 組に絞っているなら、まとめる必要はありません
            // (見出しが 1 本だけ出て、そのぶん行が減るだけになります)。
            bool filtered = ArtistFilter != null && ArtistFilter.Length > 0;

            if (!GroupByChannel || filtered)
            {
                FillFlat(catalogCount, query);
                RefreshSearchChrome(query);
                return;
            }

            FillGrouped(catalogCount, query);
            RefreshSearchChrome(query);
        }

        /// <summary>まとめずに、当たったものを順に並べる。</summary>
        private void FillFlat(int catalogCount, string query)
        {
            for (int i = 0; i < catalogCount; i++)
            {
                int catalogIndex = Store.GetIndexAt(i);
                if (catalogIndex < 0) continue;
                if (!PassesArtistFilter(catalogIndex)) continue;
                if (!Store.Matches(catalogIndex, query)) continue;

                _viewIndex[_viewLength] = catalogIndex;
                _viewLength++;
            }
        }

        /// <summary>
        /// チャンネルごとにまとめる。
        ///
        /// <b>並びはカタログのままです。</b>チャンネルは<b>最初に出てきた順</b>に並び、
        /// その中の曲もカタログの順のままです。名前順に並べ替えないのは、
        /// <b>取り込んだ順(=新しい順)を保ちたい</b>ためです。
        /// </summary>
        private void FillGrouped(int catalogCount, string query)
        {
            var done = new bool[catalogCount];

            for (int i = 0; i < catalogCount; i++)
            {
                if (done[i]) continue;

                int first = Store.GetIndexAt(i);
                if (first < 0) { done[i] = true; continue; }

                string channel = ChannelOf(first);

                // このチャンネルで当たったものを数えてから見出しを置く。
                // 「0 曲」の見出しが出てしまうのを防ぐため。
                int matched = 0;
                for (int j = i; j < catalogCount; j++)
                {
                    if (done[j]) continue;

                    int candidate = Store.GetIndexAt(j);
                    if (candidate < 0) continue;
                    if (ChannelOf(candidate) != channel) continue;

                    if (Store.Matches(candidate, query)) matched++;
                }

                if (matched == 0)
                {
                    // 当たらなかったチャンネルは、見出しごと出さない。
                    for (int j = i; j < catalogCount; j++)
                    {
                        int candidate = Store.GetIndexAt(j);
                        if (candidate >= 0 && ChannelOf(candidate) == channel) done[j] = true;
                    }
                    continue;
                }

                bool expanded = !IsCollapsed(channel);

                _viewIndex[_viewLength] = -1;
                _viewName[_viewLength] = channel;
                _viewSize[_viewLength] = matched;
                _viewLength++;

                for (int j = i; j < catalogCount; j++)
                {
                    if (done[j]) continue;

                    int candidate = Store.GetIndexAt(j);
                    if (candidate < 0) continue;
                    if (ChannelOf(candidate) != channel) continue;

                    done[j] = true;

                    if (!expanded) continue;
                    if (!Store.Matches(candidate, query)) continue;

                    _viewIndex[_viewLength] = candidate;
                    _viewLength++;
                }
            }
        }

        /// <summary>
        /// <b>アーティスト(投稿チャンネル)の名前だけを並べる。</b>Phase7-6。
        ///
        /// 曲は 1 曲も出しません。<b>見出しだけの一覧</b>です
        /// (行の描き方は、まとめたときの見出しと同じものを使い回します)。
        /// 並びはカタログの順 —— <b>最初に出てきた順</b>です。
        /// 名前順に並べ替えると、取り込んだ順(= 新しい順)が失われます。
        /// </summary>
        private void FillArtists(int catalogCount, string query)
        {
            // ── 先頭の「すべて」(Phase8-2)。
            //
            //    レールにしたことで、<b>絞り込みを解除する道がここにしかなくなりました</b>。
            //    タブだった頃は「曲」タブへ戻れば全部見えましたが、
            //    いまはレールと一覧が同じ画面にいるので、戻る先がありません。
            //    <b>入口と出口を同じ場所に置く</b>ためのものです。
            if (ShowAllEntry)
            {
                int all = 0;
                for (int i = 0; i < catalogCount; i++)
                {
                    int candidate = Store.GetIndexAt(i);
                    if (candidate < 0) continue;
                    if (Store.Matches(candidate, query)) all++;
                }

                _viewIndex[_viewLength] = -1;
                _viewName[_viewLength] = AllArtistsLabel;
                _viewSize[_viewLength] = all;
                _viewLength++;
            }

            for (int i = 0; i < catalogCount; i++)
            {
                int catalogIndex = Store.GetIndexAt(i);
                if (catalogIndex < 0) continue;

                string channel = ChannelOf(catalogIndex);

                // すでに出したアーティストなら飛ばす。
                bool already = false;
                for (int j = 0; j < _viewLength; j++)
                {
                    if (_viewName[j] == channel) { already = true; break; }
                }
                if (already) continue;

                // このアーティストで、検索に当たる曲が何曲あるか。
                int matched = 0;
                for (int j = 0; j < catalogCount; j++)
                {
                    int candidate = Store.GetIndexAt(j);
                    if (candidate < 0) continue;
                    if (ChannelOf(candidate) != channel) continue;
                    if (Store.Matches(candidate, query)) matched++;
                }

                if (matched == 0) continue;

                _viewIndex[_viewLength] = -1;      // -1 = 見出しの行
                _viewName[_viewLength] = channel;
                _viewSize[_viewLength] = matched;
                _viewLength++;
            }
        }

        // ───────── このアーティストだけ流す(2026-12-07)─────────

        /// <summary>
        /// <b>「〇〇だけ流す」ボタンが押された。</b>
        /// 限定中なら解除、そうでなければレールで選んでいるアーティストに限定して流し始めます。
        /// 判断は Session がします。ここは窓口へ頼むだけです。
        /// </summary>
        public void ToggleArtistScope()
        {
            if (Controller == null || Session == null) return;

            if (Session.IsArtistScoped)
            {
                string was = Session.ArtistScope;
                ReportScope(Controller.ClearArtistScope(),
                            Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KScopeStopped, "「{0}」だけ流すのをやめました。次からはおすすめで流れます。", was), "");
                return;
            }

            string artist = ArtistFilter == null ? "" : ArtistFilter;
            if (artist.Length == 0) return;

            ReportScope(Controller.PlayArtistOnly(artist),
                        Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KScopeStarted, "「{0}」の曲だけを流します。", artist),
                        Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KScopeNotFound, "「{0}」の曲が見つかりませんでした。", artist));
        }

        private void ReportScope(bool ok, string done, string failed)
        {
            if (Panel == null) return;

            // 権限が無くて弾かれたときは、いつもの理由を出す。
            if (!ok && Controller != null && Controller.LastDenied)
            {
                Report(false, "", "");
                return;
            }

            if (ok) Panel.SetStatus(done);
            else if (failed.Length > 0) Panel.SetStatus(failed);
        }

        private void RefreshArtistScopeButton()
        {
            if (ArtistScopeButton == null) return;

            bool scoped = Session != null && Session.IsArtistScoped;
            bool picked = ArtistFilter != null && ArtistFilter.Length > 0 && ArtistFilter != "(不明)";

            SetActive(ArtistScopeButton, scoped || picked);
            if (ArtistScopeLabel == null) return;

            string label = scoped
                ? Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KScopeStopButton, "「{0}」だけ流すのをやめる", Session.ArtistScope)
                : Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KScopeStartButton, "▶ {0} だけ流す", ArtistFilter);

            if (ArtistScopeLabel.text != label) ArtistScopeLabel.text = label;
        }

        /// <summary>選んでいるアーティストの曲か(選んでいなければ全部通す)。</summary>
        private bool PassesArtistFilter(int catalogIndex)
        {
            if (ArtistFilter == null || ArtistFilter.Length == 0) return true;
            return ChannelOf(catalogIndex) == ArtistFilter;
        }

        /// <summary>
        /// <b>アーティストが選ばれた。</b>Phase7-6 / Phase8-2。
        ///
        /// 空文字を渡すと<b>絞り込みを解除</b>します(レール先頭の「すべて」)。
        ///
        /// <see cref="Tabs"/> が入っていればそのタブへ移りますが、
        /// <b>レールとして使うときは空</b>にしておきます —— レールと一覧は
        /// 同じ画面にいるので、切り替える先がありません。
        /// </summary>
        public void PickArtist(string artist)
        {
            if (SongList == null) return;

            SongList.ArtistFilter = artist == null ? "" : artist;

            // 前に選んだアーティストの続きから見せない。
            SongList.Offset = 0;
            SongList.ClearSearch();

            if (Tabs != null) Tabs.Select(SongTabIndex);

            // レールの側も書き直す。選ばれている行の印がここでしか動かない。
            Refresh();
        }

        /// <summary>
        /// レールで<b>いまその行が選ばれているか</b>。
        /// <paramref name="position"/> は並びの中の位置です。
        /// </summary>
        private bool IsPickedArtist(int position, string channel)
        {
            if (Source != SourceArtist || SongList == null) return false;

            string picked = SongList.ArtistFilter;
            bool none = picked == null || picked.Length == 0;

            // 「すべて」は必ず先頭。<b>名前では見ません</b> ——
            // 「すべて」という名前のアーティストがいても取り違えないためです。
            if (ShowAllEntry && position == 0) return none;

            return !none && picked == channel;
        }

        private string ChannelOf(int catalogIndex)
        {
            string channel = Store.GetArtist(catalogIndex);
            return channel == null || channel.Length == 0 ? "(不明)" : channel;
        }

        private void RefreshSearchChrome(string query)
        {
            bool searching = query.Length > 0;

            SetActive(SearchClearButton, searching);

            if (SearchResultText == null) return;

            string label = searching ? Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KSearchFound, "{0} 曲が見つかりました", "" + SongCount()) : "";
            if (SearchResultText.text != label) SearchResultText.text = label;
        }

        /// <summary>見出しを除いた曲の数。</summary>
        public int SongCount()
        {
            int count = 0;
            for (int i = 0; i < _viewLength; i++)
            {
                if (_viewIndex[i] >= 0) count++;
            }
            return count;
        }

        // ───────── 折りたたみ ─────────

        private bool IsCollapsed(string channel)
        {
            if (_collapsed == null) return false;

            for (int i = 0; i < _collapsedCount; i++)
            {
                if (_collapsed[i] == channel) return true;
            }
            return false;
        }

        private void ToggleCollapsed(string channel)
        {
            if (_collapsed == null) _collapsed = new string[64];

            for (int i = 0; i < _collapsedCount; i++)
            {
                if (_collapsed[i] != channel) continue;

                // 詰め直す。並びに意味は無いので、最後のものを持ってくれば済む。
                _collapsed[i] = _collapsed[_collapsedCount - 1];
                _collapsedCount--;

                _builtFor = -1;
                return;
            }

            if (_collapsedCount >= _collapsed.Length) return;

            _collapsed[_collapsedCount] = channel;
            _collapsedCount++;

            _builtFor = -1;
        }

        /// <summary>画面を書き直す。<see cref="UdonMediaPanel"/> から呼ばれる。</summary>
        public void Refresh()
        {
            EnsureInitialized();

            // ── 検索欄を毎回ポーリングする(Phase7-4)。
            //
            //    <c>InputField.onValueChanged</c> だけに頼らないのは、
            //    VRChat の実機キーボード(VR のレーザーで文字を打つ画面)から
            //    入力したとき、<b>1 文字ごとにこのイベントが飛んでこない
            //    ことがある</b>ためです。onValueChanged は uGUI が
            //    「コードから text を書き換えた」経路をたどったときにしか
            //    確実に発火せず、VRChat 側のキーボードの実装次第では
            //    素通りします。「検索バーが反応しない」の主因はこれでした。
            //
            //    ここは 0.5 秒に 1 回(<see cref="UdonMediaPanel.RefreshInterval"/>)
            //    しか回らないので、コストはほぼありません。
            //    onValueChanged のほうも残してあるので、効く環境では
            //    そのまま即座に反応します。
            if (Source == SourceLibrary) PollSearchField();

            int rows = RowCount();
            if (rows == 0) return;

            int[] related = new int[0];
            int total;

            if (Source == SourceRelated)
            {
                related = ResolveRelated();
                total = related.Length;
            }
            else if (Source == SourceQueue)
            {
                total = TotalCount();
            }
            else if (Source == SourceFavorite || Source == SourceHistory
                     || Source == SourcePlaylist)
            {
                total = TotalCount();
            }
            else if (UsesView())
            {
                EnsureView();
                total = _viewLength;
            }
            else
            {
                total = Store != null ? Store.Count : 0;
            }

            ClampOffset(total, rows);

            // つまみの長さは件数で決まる。曲が焼き込まれるのは Start より後なので、
            // 書き直しのたびに取り直さないと「0 件のまま動かない」になる。
            if (Scroller != null) Scroller.Rebuild();

            // 曲が変わったときだけ追いかける。毎回追いかけると、
            // 眺めている最中に画面が飛んで操作できなくなる。
            if (FollowNowPlaying && Session != null && Session.CurrentIndex != _followedIndex)
            {
                _followedIndex = Session.CurrentIndex;
                RevealNowPlaying();
                ClampOffset(total, rows);
            }

            int first = Offset;
            bool pressedStillOn = TouchFeedbackSeconds > 0f
                                  && Time.time - _touchedAt < TouchFeedbackSeconds;

            for (int row = 0; row < rows; row++)
            {
                UdonMediaListRow target = Rows[row];
                if (target == null) continue;

                int position = first + row;
                int catalogIndex = -1;

                // プレイリストの行は曲ではないので、別に描く(Phase8-3)。
                if (Source == SourcePlaylist)
                {
                    ShowPlaylistRow(target, row, position);
                    target.SetPressed(pressedStillOn && position == _touchedPosition);
                    continue;
                }

                if (Source == SourceRelated)
                {
                    if (position >= 0 && position < related.Length) catalogIndex = related[position];
                }
                else if (Source == SourceQueue)
                {
                    int urls = ExternalRows();
                    if (position >= 0 && position < urls)
                    {
                        ShowExternalRow(target, position);
                        _shown[row] = -1;
                        target.SetPressed(pressedStillOn && position == _touchedPosition);
                        continue;
                    }

                    if (Session != null) catalogIndex = Session.GetQueueAt(position - urls);
                }
                else if (Source == SourceFavorite)
                {
                    if (Profile != null) catalogIndex = Profile.GetFavoriteAt(position);
                }
                else if (Source == SourceHistory)
                {
                    if (Profile != null) catalogIndex = Profile.GetHistoryAt(position);
                }
                else if (UsesView())
                {
                    if (position >= 0 && position < _viewLength)
                    {
                        catalogIndex = _viewIndex[position];

                        // -1 はチャンネルの見出し。曲ではないので別に描く。
                        if (catalogIndex < 0)
                        {
                            _shown[row] = -1;

                            // アーティスト一覧では、たたむ操作がありません。
                            // 「開く」ことを示す ▶ のまま出します。
                            bool expanded = Source != SourceArtist
                                            && !IsCollapsed(_viewName[position]);

                            string headerName = _viewIndex[position] < 0 && _viewName[position] == AllArtistsLabel
                                ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KAllArtists, AllArtistsLabel)
                                : _viewName[position];

                            target.ShowHeader(
                                headerName, Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KRailCount, "{0} 曲", "" + _viewSize[position]), expanded,
                                IsPickedArtist(position, _viewName[position]));
                            continue;
                        }
                    }
                }
                else
                {
                    if (Store != null) catalogIndex = Store.GetIndexAt(position);
                }

                _shown[row] = catalogIndex;

                if (catalogIndex < 0)
                {
                    target.ShowEmpty();
                    continue;
                }

                string genre = Store != null ? Store.GetGenre(catalogIndex) : "";

                target.ShowItem(
                    IndexLabel(position),
                    Store != null ? Store.GetTitle(catalogIndex) : "",
                    SubLabel(catalogIndex, genre),
                    Store != null ? Store.FormatDuration(catalogIndex) : "",
                    IsNowPlaying(catalogIndex),
                    HasSecondary(position),
                    SecondaryLabel());

                // ♥ は「好み」を持っているときだけ出す(Phase7-8)。
                target.ShowFavorite(
                    Profile != null && Profile.IsFavorite(catalogIndex),
                    Profile != null);

                // 押した行に短く印を出す。
                // uGUI の色変化は「使う」で押したときには出ないので、
                // どちらの押し方でも手応えが返るようにここで出す。
                target.SetPressed(pressedStillOn && position == _touchedPosition);
            }

            RefreshChrome(total, rows);
        }

        // ───────── 行から呼ばれる ─────────

        /// <summary>行そのものが押された。Library / 関連は再生、Queue はそこへ移動。</summary>
        public void OnRowPrimary(int row)
        {
            EnsureInitialized();
            if (Controller == null) return;

            int rows = RowCount();
            if (row < 0 || row >= rows) return;
            if (!Accept(0, row)) return;

            if (Source == SourcePlaylist)
            {
                MarkTouched(Offset + row);
                PlayPlaylist(row, true);
                return;
            }

            // 見出しの行を押したとき。
            if (UsesView())
            {
                int position = Offset + row;
                if (position >= 0 && position < _viewLength && _viewIndex[position] < 0)
                {
                    // アーティスト一覧では、見出しがそのままアーティストです。
                    if (Source == SourceArtist)
                    {
                        // 先頭の「すべて」は絞り込みの解除。
                        // 位置で見るので、同じ名前のアーティストがいても取り違えません。
                        PickArtist(
                            ShowAllEntry && position == 0 ? "" : _viewName[position]);
                        return;
                    }

                    ToggleCollapsed(_viewName[position]);
                    Refresh();
                    return;
                }
            }

            // 見出しは「押す前」に控える。
            // 窓口を呼ぶと Refresh が返ってきて _shown が書き換わるので、
            // 後から引くと「1 つずれた曲名」を報告してしまう。
            string title = TitleAt(row);

            MarkTouched(Offset + row);

            if (Source == SourceQueue)
            {
                int position = Offset + row;
                int urls = ExternalRows();

                if (position < urls)
                {
                    Report(Controller.PlayQueuedUrl(position), Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KActPlay, "再生"), Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KExternalTitle, ExternalRowTitle));
                    return;
                }

                Report(Controller.JumpInQueue(position - urls), Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KActJump, "移動"), title);
                return;
            }

            int catalogIndex = _shown[row];
            if (catalogIndex < 0) return;

            Report(Controller.PlayCatalogIndex(catalogIndex), Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KActPlay, "再生"), title);
        }

        /// <summary>2 つめのボタンが押された。Library / 関連は Queue へ追加、Queue は削除。</summary>
        public void OnRowSecondary(int row)
        {
            EnsureInitialized();
            if (Controller == null) return;

            int rows = RowCount();
            if (row < 0 || row >= rows) return;
            if (!Accept(1, row)) return;

            if (Source == SourcePlaylist)
            {
                MarkTouched(Offset + row);
                PlayPlaylist(row, false);
                return;
            }

            // URL の行は曲ではない(_shown が -1)ので、曲かどうかを見る前に分けます。
            if (Source == SourceQueue && Offset + row < ExternalRows())
            {
                MarkTouched(Offset + row);
                Report(Controller.RemoveQueuedUrl(Offset + row), Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KActRemoveQueue, "再生予定から削除"), Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KExternalTitle, ExternalRowTitle));
                return;
            }

            if (_shown != null && row < _shown.Length && _shown[row] < 0) return;

            string title = TitleAt(row);

            MarkTouched(Offset + row);

            if (Source == SourceQueue)
            {
                Report(Controller.RemoveFromQueue(Offset + row - ExternalRows()), Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KActRemoveQueue, "再生予定から削除"), title);
                return;
            }

            int catalogIndex = _shown[row];
            if (catalogIndex < 0) return;

            Report(Controller.EnqueueCatalogIndex(catalogIndex), Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KActAddQueue, "再生予定に追加"), title);
        }

        /// <summary>
        /// <b>♥ が押された。</b>Phase7-8。
        ///
        /// 入れる / 外すを切り替えるだけです。<b>再生はしません</b> ——
        /// 「好き」と「いま聴く」は別のことなので、同じ操作にまとめると
        /// <b>お気に入りに入れるたびに曲が変わります</b>。
        /// </summary>
        public void OnRowFavorite(int row)
        {
            EnsureInitialized();

            // プレイリストの一覧では、この場所が「消す」(Phase8-3)。
            if (Source == SourcePlaylist)
            {
                if (row < 0 || row >= RowCount()) return;
                if (!Accept(2, row)) return;

                DeletePlaylist(row);
                return;
            }

            if (Profile == null) return;

            int rows = RowCount();
            if (row < 0 || row >= rows) return;
            if (!Accept(2, row)) return;
            if (_shown == null || row >= _shown.Length) return;

            int catalogIndex = _shown[row];
            if (catalogIndex < 0) return;

            string title = TitleAt(row);
            bool added = Profile.ToggleFavorite(catalogIndex);

            MarkTouched(Offset + row);

            // お気に入りタブでは、外した瞬間に並びが縮みます。
            _builtFor = -1;
            Refresh();

            Report(true, added ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KActFavAdd, "お気に入りに追加") : Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KActFavRemove, "お気に入りから削除"), title);
        }

        /// <summary>お気に入りの並びを次のものへ送る。</summary>
        public void CycleSort()
        {
            if (Profile == null) return;

            Profile.CycleFavoriteSort();
            Offset = 0;
            _builtFor = -1;
            Refresh();
        }

        // ───────── プレイリスト(Phase8-3)─────────
        //
        // 棚(UdonPlaylistShelf)の中身を行に写し、押されたら窓口へ中継するだけです。
        // 何をどう積むかは UdonMediaController.LoadList → UdonPlayerSession が決めます。

        // 行 → そこに描いたプレイリストの名前。
        // 押された時点で位置から引き直すと、その間に 1 本消えていたときに
        // <b>隣のプレイリストを流して(消して)しまう</b>ので、描いた名前で探し直します。
        private string[] _shownNames;

        // 「消す」を 1 回押されたもの。もう一度押されたら消す。
        private string _armedName = "";
        private float _armedAt = -999f;

        // 最後に保存した / 流したプレイリストの名前。名前欄が空なら、ここへ上書き保存する。
        private string _rememberedName = "";

        // 保存に使い終わった名前欄の文字。打ち直されるまでは「空」とみなす
        // (VRCUrlInputField の中身は Udon から消せないため。検索の「×」と同じ考え方)。
        private string _clearedName;

        // 「消す」を 1 回目に押してから、2 回目として受け付けるまでの最短の間(秒)。
        // 「使う」と uGUI の両方から同じ押下が届いても、1 回で消えないようにする。
        private const float DeleteMinimumGap = 0.4f;

        private void ShowPlaylistRow(UdonMediaListRow target, int row, int position)
        {
            int count = Shelf != null ? Shelf.Count : 0;

            if (position < 0 || position >= count)
            {
                _shown[row] = -1;
                _shownNames[row] = "";
                target.ShowEmpty();
                return;
            }

            string name = Shelf.NameAt(position);

            _shown[row] = position;
            _shownNames[row] = name;

            target.ShowItem(
                IndexLabel(position), name, Shelf.SummaryAt(position),
                Shelf.TotalDurationAt(position),
                false, true, "＋");

            bool armed = IsArmed(name);
            target.ShowAction(armed ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KDeleteArmed, "消す") : "×", armed, true);
        }

        private bool IsArmed(string name)
        {
            if (_armedName.Length == 0 || name != _armedName) return false;
            return Time.time - _armedAt < DeleteConfirmSeconds;
        }

        /// <summary>行に描いたプレイリストが、いま棚の何番目か。消されていれば -1。</summary>
        private int PlaylistAtRow(int row)
        {
            if (Shelf == null || _shownNames == null) return -1;
            if (row < 0 || row >= _shownNames.Length) return -1;

            string name = _shownNames[row];
            if (name == null || name.Length == 0) return -1;

            return Shelf.FindByName(name);
        }

        /// <summary>
        /// <b>プレイリストを流す。</b>
        /// <paramref name="replace"/> = true(行を押した)なら再生予定を置き換えて 1 曲目から、
        /// false(「＋」)なら再生予定の後ろに足します。
        /// </summary>
        private void PlayPlaylist(int row, bool replace)
        {
            if (Controller == null) return;

            int at = PlaylistAtRow(row);
            if (at < 0)
            {
                Refresh();
                return;
            }

            string name = Shelf.NameAt(at);
            int[] songs = Shelf.Resolve(at);
            int missing = Shelf.LastMissing;

            if (songs.Length == 0)
            {
                SetPanelStatus(Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlNoneInCatalog, "「{0}」の曲はどれもカタログに見つかりません。", name));
                return;
            }

            bool ok = Controller.LoadList(songs, replace);

            if (!ok)
            {
                if (Controller.LastDenied)
                {
                    Report(false, "", "");
                    return;
                }

                SetPanelStatus(replace
                    ? Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlCouldntPlay, "「{0}」を再生できませんでした。", name)
                    : Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KQueueFullOrDup, "再生予定がいっぱいか、もう全部入っています。"));
                return;
            }

            // 名前欄が空のまま「保存」したら、ここへ上書きされる。
            // 「流す → 再生予定を直す → 保存」で、そのプレイリストを直せるようにするため。
            _rememberedName = name;

            int added = Controller.LastAdded;
            string message = replace
                ? Tr2(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlPlaying, "「{0}」を再生します({1} 曲)。", name, "" + added)
                : Tr2(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlQueued, "「{0}」の {1} 曲を再生予定に追加しました。", name, "" + added);

            int skipped = songs.Length - added;
            if (skipped > 0) message += Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlSkipped, "{0} 曲は入りませんでした(再生予定の上限か、すでに入っています)。", "" + skipped);
            if (missing > 0) message += Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlMissing, "{0} 曲はカタログに見つかりません。", "" + missing);

            SetPanelStatus(message);
            Refresh();
        }

        /// <summary>
        /// <b>「消す」が押された。</b>1 回目は確かめるだけ、
        /// <see cref="DeleteConfirmSeconds"/> 秒以内にもう一度押されたら消します。
        /// 消したものは戻せないので、1 回の押し間違いでは消えないようにしています。
        /// </summary>
        private void DeletePlaylist(int row)
        {
            if (Shelf == null) return;

            if (!Shelf.IsReady)
            {
                SetPanelStatus(Shelf.NotReadyMessage());
                return;
            }

            int at = PlaylistAtRow(row);
            if (at < 0)
            {
                Refresh();
                return;
            }

            string name = Shelf.NameAt(at);
            MarkTouched(Offset + row);

            bool confirmed = IsArmed(name) && Time.time - _armedAt >= DeleteMinimumGap;

            if (!confirmed)
            {
                // 同じ行への 2 回目が早すぎたときは、確かめ中のまま待つ(時計は巻き戻さない)。
                if (!IsArmed(name))
                {
                    _armedName = name;
                    _armedAt = Time.time;
                }

                SetPanelStatus(Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlConfirmDelete, "もう一度「消す」を押すと「{0}」を消します。", name));
                Refresh();
                return;
            }

            _armedName = "";
            _armedAt = -999f;

            bool removed = Shelf.Remove(at);
            if (removed && _rememberedName == name) _rememberedName = "";

            SetPanelStatus(removed
                ? Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlDeleted, "「{0}」を消しました。", name)
                : Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlDeleteFailed, "「{0}」を消せませんでした。", name));

            Refresh();
        }

        /// <summary>
        /// <b>いま鳴っている曲と再生予定を、名前を付けて取っておく。</b>保存ボタンから呼ぶ。
        ///
        /// 名前欄に打った名前があればその名前で、無ければ最後に流した / 保存したものへ上書き、
        /// それも無ければ「プレイリスト N」で新しく作ります。
        /// どれになるかは、押す前からボタンの文字に出ています(<see cref="RefreshSaveLabel"/>)。
        /// </summary>
        public void SavePlaylist()
        {
            EnsureInitialized();
            if (Shelf == null) return;
            if (!Accept(3, 0)) return;

            if (!Shelf.IsReady)
            {
                SetPanelStatus(Shelf.NotReadyMessage());
                return;
            }

            string typed = ReadNameField();
            string target = Shelf.SaveTargetName(TypedName(typed), _rememberedName);
            bool overwrite = target.Length > 0 && Shelf.FindByName(target) >= 0;

            int result = Shelf.SaveCurrent(target);

            if (result < 0)
            {
                SetPanelStatus(SaveFailureMessage(result));
                return;
            }

            string name = Shelf.NameAt(result);
            _rememberedName = name;

            // 使い終わった名前は、打ち直されるまで空とみなす。
            // 残したままだと、次に別のものを保存しようとしたときに、うっかり同じ名前へ上書きします。
            _clearedName = typed;

            string message = overwrite
                ? Tr2(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlOverwritten, "「{0}」に上書き保存しました({1} 曲)。", name, "" + Shelf.LastSavedSongs)
                : Tr2(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlSaved, "「{0}」を保存しました({1} 曲)。", name, "" + Shelf.LastSavedSongs);
            if (Shelf.LastTruncated)
            {
                message += Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlTruncated, "入るのは {0} 曲までなので、残りは入れていません。",
                               "" + SmartMediaPlatform.World.Udon.UdonPlaylistShelf.MaxSongs);
            }

            SetPanelStatus(message);

            // 保存したものが見えるところまで動かす。
            RevealPosition(result);
            Refresh();
        }

        /// <summary>名前欄を押したとき。VRChat のキーボードを出す(検索欄と同じ理由)。</summary>
        public void OpenNameKeyboard()
        {
            if (NameField == null) return;

            NameField.Select();
            NameField.ActivateInputField();
        }

        private string SaveFailureMessage(int result)
        {
            if (result == SmartMediaPlatform.World.Udon.UdonPlaylistShelf.ResultNothingToSave)
            {
                return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KSaveNothing, "保存する曲がありません。曲を再生するか、再生予定に入れてから押してください。");
            }

            if (result == SmartMediaPlatform.World.Udon.UdonPlaylistShelf.ResultFull)
            {
                return Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KSaveFull, "プレイリストは {0} 本までです。どれかを消すか、同じ名前で上書きしてください。",
                           "" + SmartMediaPlatform.World.Udon.UdonPlaylistShelf.MaxPlaylists);
            }

            if (result == SmartMediaPlatform.World.Udon.UdonPlaylistShelf.ResultTooLarge)
            {
                return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KSaveTooLarge, "保存できる量を超えます。曲を減らしてから保存してください。");
            }

            if (result == SmartMediaPlatform.World.Udon.UdonPlaylistShelf.ResultNotReady)
            {
                return Shelf != null ? Shelf.NotReadyMessage() : "";
            }

            return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KSaveFailed, "保存できませんでした。");
        }

        /// <summary>保存ボタンの文字を、いま押したら起きることに合わせる。</summary>
        private void RefreshSaveLabel()
        {
            if (Source != SourcePlaylist || SaveLabel == null || Shelf == null) return;

            string label = Shelf.IsReady
                ? Shelf.SaveLabel(Shelf.SaveTargetName(TypedName(ReadNameField()), _rememberedName))
                : Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KLoading, "読み込み中…");

            if (SaveLabel.text != label) SaveLabel.text = label;
        }

        /// <summary>名前欄の文字。使い終わった文字のままなら空とみなす。</summary>
        private string TypedName(string typed)
        {
            if (_clearedName != null && typed == _clearedName) return "";
            return typed;
        }

        /// <summary>名前欄を読む。検索欄と同じく <c>GetUrl()</c> しか読めません。</summary>
        private string ReadNameField()
        {
            if (NameField == null) return "";

            VRC.SDKBase.VRCUrl url = NameField.GetUrl();
            if (url == null) return "";

            string text = url.Get();
            return text == null ? "" : text;
        }

        /// <summary><paramref name="position"/> 番目が見えるところまで動かす。</summary>
        private void RevealPosition(int position)
        {
            int rows = RowCount();
            if (rows <= 0 || position < 0) return;
            if (position >= Offset && position < Offset + rows) return;

            if (position < Offset) ScrollBy(position - Offset);
            else ScrollBy(position - (Offset + rows - 1));
        }

        private void SetPanelStatus(string message)
        {
            if (Panel != null) Panel.SetStatus(message);
        }

        // ───────── スクロール(ボタンからそのまま呼べる)─────────

        /// <summary>▲ 1 回ぶん戻す。<b>連打すると加速します。</b></summary>
        public void ScrollUp()
        {
            ScrollBy(-StepNow(-1));
        }

        /// <summary>▼ 1 回ぶん進める。<b>連打すると加速します。</b></summary>
        public void ScrollDown()
        {
            ScrollBy(StepNow(1));
        }

        public void ScrollToTop()
        {
            ResetAcceleration();
            ScrollBy(-TotalCount());
        }

        public void ScrollToBottom()
        {
            ResetAcceleration();
            ScrollBy(TotalCount());
        }

        /// <summary>
        /// <b>▲▲ = 迷子からの復帰。</b>
        /// いま鳴っているものがこの一覧にあればそこへ、無ければ先頭へ。
        ///
        /// 再生予定には鳴っているものが入らないので、そちらでは先頭へ戻り、
        /// Library では「さっきかけた曲の場所」へ戻ります。
        /// <b>ボタンを 1 つ増やさずに、どちらの一覧でも正しいことをします。</b>
        /// </summary>
        public void ScrollHome()
        {
            ResetAcceleration();

            int position = NowPlayingPosition();
            if (position < 0)
            {
                ScrollToTop();
                return;
            }

            // 上端に置く。「見えるところまで」だと、
            // どこに出るかが押すたびに変わって落ち着かない。
            ScrollBy(position - Offset);
        }

        /// <summary>
        /// <b><paramref name="offset"/> 行目を上端にする。</b>Phase7-3。
        /// つまみやホイールから呼ばれます(<see cref="UdonListScroller"/>)。
        ///
        /// <see cref="ScrollBy"/> と違って<b>つまみへ書き戻しません</b>。
        /// 書き戻すと、動かしている最中に引っぱり合いになります。
        /// </summary>
        public void ScrollTo(int offset)
        {
            int before = Offset;

            Offset = offset;
            ClampOffset(TotalCount(), RowCount());

            if (Offset == before) return;

            ResetAcceleration();
            Refresh();
        }

        /// <summary>
        /// <paramref name="lines"/> 行ぶん動かす。
        /// <see cref="SmartMediaPlatform.World.UdonModel.ListScrollModel.ScrollBy"/> の写しです。
        /// </summary>
        public void ScrollBy(int lines)
        {
            int before = Offset;

            Offset += lines;
            ClampOffset(TotalCount(), RowCount());

            if (Offset == before) return;

            Refresh();

            // ▲▼ で動かしたぶんも、つまみの位置に反映させる。
            // 片方だけ動くと「壊れている」ように見えます。
            if (Scroller != null) Scroller.Follow();
        }

        /// <summary>いま鳴っているものが見えるところまで動かす。</summary>
        public void RevealNowPlaying()
        {
            int position = NowPlayingPosition();
            if (position < 0) return;

            int rows = RowCount();
            if (rows <= 0) return;

            // すでに見えているなら動かさない(勝手に画面が飛ぶのを避ける)
            if (position >= Offset && position < Offset + rows) return;

            if (position < Offset) ScrollBy(position - Offset);
            else ScrollBy(position - (Offset + rows - 1));
        }

        /// <summary>いま鳴っているものが、この一覧の何番目か。無ければ -1。</summary>
        public int NowPlayingPosition()
        {
            if (Session == null) return -1;

            int current = Session.CurrentIndex;
            if (current < 0) return -1;

            if (Source == SourceQueue)
            {
                int inQueue = Session.IndexInQueue(current);
                return inQueue < 0 ? -1 : inQueue + ExternalRows();
            }

            if (Source == SourceLibrary && UsesView())
            {
                EnsureView();

                for (int i = 0; i < _viewLength; i++)
                {
                    if (_viewIndex[i] == current) return i;
                }
                return -1;
            }

            if (Source == SourceLibrary && Store != null) return Store.GetPositionOf(current);

            return -1;
        }

        // ── Phase5-3 の名前でも呼べるようにしておく(既存 Prefab のボタン向け)
        public void NextPage()
        {
            ScrollDown();
        }

        public void PreviousPage()
        {
            ScrollUp();
        }

        public void FirstPage()
        {
            ScrollToTop();
        }

        /// <summary>
        /// ▲▼ 1 回で動く行数。0 なら<b>「1 画面 − 1 行」</b>。
        /// 1 行だけ残すと、その行が目印になって続きから読めます。
        /// <see cref="SmartMediaPlatform.World.UdonModel.ListScrollModel.EffectiveStep"/> の写しです。
        /// </summary>
        public int EffectiveStep()
        {
            if (ScrollStep > 0) return ScrollStep;

            int rows = RowCount();
            if (rows <= 1) return 1;

            return rows - 1;
        }

        /// <summary>
        /// いま押されたぶんの移動量。<b>連打すると増えます。</b>
        /// <see cref="SmartMediaPlatform.World.UdonModel.ListScrollModel.StepAt"/> の写しです。
        /// <b>数え方を変えるときは必ず両方を直してください。</b>
        /// </summary>
        public int StepNow(int direction)
        {
            int step = EffectiveStep();
            if (!ScrollAcceleration) return step;

            // 向きを変えたら初めに戻す。行き過ぎて戻すときに戻しすぎないため。
            bool continued = direction == _lastDirection
                             && Time.time - _lastScrollAt <= AccelerationWindow;

            _runLength = continued ? _runLength + 1 : 0;
            _lastScrollAt = Time.time;
            _lastDirection = direction;

            float grown = step;
            for (int i = 0; i < _runLength; i++)
            {
                grown *= AccelerationFactor;
                if (grown >= MaxScrollStep) break;
            }

            int result = (int)grown;
            if (result < step) result = step;
            if (result > MaxScrollStep) result = MaxScrollStep;

            return result;
        }

        /// <summary>加速を初め(単発)に戻す。</summary>
        public void ResetAcceleration()
        {
            _runLength = 0;
            _lastDirection = 0;
            _lastScrollAt = -999f;
        }

        /// <summary>これ以上は送れない位置。</summary>
        public int MaxOffset()
        {
            int max = TotalCount() - RowCount();
            return max > 0 ? max : 0;
        }

        // ───────── 内部 ─────────

        /// <summary>
        /// 同じ行の同じ押し方が続けて 2 回来たら、2 回目を捨てる。
        ///
        /// 行は uGUI(<c>Button.onClick</c>)と VRChat の「使う」(<c>Interact</c>)の
        /// <b>両方から押せる</b>ようにしてあります(実機ではワールド内 uGUI の
        /// レイキャストが通らないことがあるため)。両方が同時に反応すると
        /// 「Queue から外す」が 2 行消してしまうので、ここで抑えます。
        /// </summary>
        private bool Accept(int kind, int row)
        {
            if (DoubleFireGuard <= 0f) return true;

            if (kind == _lastKind && row == _lastRow
                && Time.time - _lastAt < DoubleFireGuard) return false;

            _lastKind = kind;
            _lastRow = row;
            _lastAt = Time.time;
            return true;
        }

        /// <summary>押した行を覚える(短く印を出すため)。</summary>
        private void MarkTouched(int position)
        {
            _touchedPosition = position;
            _touchedAt = Time.time;
        }

        /// <summary>
        /// <b>いま見ているチャンネル名を、一覧の上に貼り付けておく。</b>Phase7-3。
        ///
        /// <b>なぜ要るのか</b><br/>
        /// チャンネルの見出しは一覧の中に並んでいるので、
        /// <b>1 行スクロールしただけで画面の外へ消えます</b>。
        /// そうなると「いま誰の曲を見ているのか」が分からなくなり、
        /// 別のチャンネルへ移りたいだけなのに<b>いちばん上まで戻る</b>ことになります。
        ///
        /// 上端に見えている曲のチャンネル名をここへ写すと、
        /// スクロールしても<b>必ず 1 つは見出しが見えている</b>状態になります。
        /// </summary>
        private void RefreshStickyChannel()
        {
            if (StickyChannelBand == null && StickyChannelText == null) return;

            bool grouped = Source == SourceLibrary && UsesView();
            SetActive(StickyChannelBand, grouped);

            if (!grouped || StickyChannelText == null) return;

            string channel = ChannelAtView(Offset);
            if (StickyChannelText.text != channel) StickyChannelText.text = channel;
        }

        /// <summary>
        /// 並びの <paramref name="position"/> 番目が属するチャンネル。
        /// その位置が見出しならその名前、曲なら<b>上へさかのぼって</b>探します。
        /// </summary>
        private string ChannelAtView(int position)
        {
            if (_viewIndex == null || _viewLength == 0) return "";

            if (position < 0) position = 0;
            if (position >= _viewLength) position = _viewLength - 1;

            for (int i = position; i >= 0; i--)
            {
                if (_viewIndex[i] < 0) return _viewName[i];
            }
            return "";
        }

        private int[] ResolveRelated()
        {
            if (Session == null || Store == null) return new int[0];

            int current = Session.CurrentIndex;
            if (current < 0) return new int[0];

            return Store.GetRelatedIndices(current);
        }

        /// <summary>
        /// 行き過ぎた位置を戻す。
        ///
        /// <b>上限は「総件数 − 行数」</b>です。ページ送りと違い、
        /// 最後まで送っても行が空かないのはこれが理由です。
        /// </summary>
        private void ClampOffset(int total, int rows)
        {
            if (Offset < 0) Offset = 0;

            int max = total - rows;
            if (max < 0) max = 0;

            if (Offset > max) Offset = max;
        }

        /// <summary>
        /// 見出しに出す文字。<see cref="HeaderLabel"/> が空なら種類から決めます。
        ///
        /// <b>Phase6-4 で英語をやめました。</b>
        /// <c>Library</c> / <c>Queue</c> は<b>ワールドに来た人には通じません</b>。
        /// 既定を空にしてここで決めるようにしたので、
        /// <b>すでに置いてある Prefab も、見出しの文字を消すだけで日本語になります</b>
        /// (作り直しも配線のやり直しも要りません)。
        /// </summary>
        /// <summary>
        /// <b>タブに出す短い名前。</b>Phase7-6。
        /// 見出し(<see cref="EffectiveHeader"/>)と分けているのは、
        /// アーティスト名がタブに入りきらないためです。
        /// </summary>
        public string TabLabel()
        {
            if (Source == SourceQueue) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabQueue, "再生予定");
            if (Source == SourceRelated) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabRelated, "おすすめ");
            if (Source == SourceArtist) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabArtist, "アーティスト");
            if (Source == SourceFavorite) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabFavorite, "お気に入り");
            if (Source == SourceHistory) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabHistory, "履歴");
            if (Source == SourcePlaylist) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabPlaylist, "プレイリスト");
            return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabSongs, "曲");
        }

        public string EffectiveHeader()
        {
            if (HeaderLabel != null && HeaderLabel.Length > 0)
            {
                return Localizer != null ? Localizer.FromJa(HeaderLabel) : HeaderLabel;
            }

            if (Source == SourceQueue) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabQueue, "再生予定");
            if (Source == SourceRelated) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabRelated, "おすすめ");
            if (Source == SourceArtist) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabArtist, "アーティスト");
            if (Source == SourceFavorite) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabFavorite, "お気に入り");
            if (Source == SourceHistory) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KHeaderHistory, "さっき聴いた曲");
            if (Source == SourcePlaylist) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabPlaylist, "プレイリスト");

            // アーティストを選んでいるなら、その名前をそのまま見出しにする。
            // 「すべての曲」と出したまま 1 組しか並んでいないのは嘘になります。
            if (ArtistFilter != null && ArtistFilter.Length > 0) return ArtistFilter;

            return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KTabSongs, "曲");
        }

        /// <summary>
        /// 1 件も無いときに出す文。<b>種類ごとに書き分けます</b>(Phase7)。
        ///
        /// 同じ「ありません」でも、<b>次に何をすればよいかが違います</b>。
        /// おすすめが空なのは何も悪くないので謝りません。
        /// Queue が空なのは「足せば入る」と伝えます。
        /// </summary>
        public string EmptyMessageFor()
        {
            if (Source == SourceRelated)
            {
                // 曲が鳴っていないときと、鳴っているが関連が無いときは別のこと。
                bool playing = Session != null && Session.CurrentIndex >= 0;

                return playing
                    ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KRelatedNone, "関連する曲はありません")
                    : Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KRelatedHint, "曲を再生すると、似た曲がここに出ます");
            }

            // Phase7-3 から、再生予定は「人が入れたものだけ」が並びます。
            // 何もしなければ空なのがふつうなので、入れ方を書いておきます。
            if (Source == SourceQueue) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KQueueEmpty, "再生予定はありません(一覧の ＋ で追加)");

            if (Source == SourcePlaylist)
            {
                if (Shelf != null && !Shelf.IsReady) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlaylistLoading, "保存してあるプレイリストを読み込み中です…");

                // 何をすれば入るのかを書く。「ありません」だけでは次の手が分からない。
                return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlaylistEmpty, "まだありません。曲を再生予定に入れて「保存」を押すと、ここに残ります");
            }

            // 検索で 0 件なのと、そもそも 1 曲も無いのは別のこと。
            // 前者は打ち直せばよく、後者は Catalog Builder で入れる話になる。
            if (_query != null && _query.Trim().Length > 0)
            {
                return Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KSearchNone, "「{0}」に合う曲はありません", _query.Trim());
            }

            return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KNoSongs, "曲がまだ入っていません");
        }

        private void RefreshChrome(int total, int rows)
        {
            string header = EffectiveHeader();
            if (HeaderText != null && HeaderText.text != header)
            {
                HeaderText.text = header;
            }

            RefreshStickyChannel();
            RefreshSaveLabel();
            RefreshArtistScopeButton();

            // 並べ替えのボタンに、いまの並びを書く(お気に入りタブだけ)。
            if (SortLabel != null && Profile != null)
            {
                string sort = Profile.FavoriteSortLabel();
                if (SortLabel.text != sort) SortLabel.text = sort;
            }

            int filled = total - Offset;
            if (filled < 0) filled = 0;
            if (filled > rows) filled = rows;

            if (RangeText != null)
            {
                // 「7〜12 / 24 件」。総数だけでなく、いま何番目を見ているかまで出す。
                string label = total <= 0
                    ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KRangeZero, "0 件")
                    : Tr3(SmartMediaPlatform.World.Udon.UdonLocalizer.KRange, "{0}〜{1} / {2} 件", "" + (Offset + 1), "" + (Offset + filled), "" + total);

                if (RangeText.text != label) RangeText.text = label;
            }

            int max = total - rows;
            if (max < 0) max = 0;

            SetActive(ScrollUpButton, Offset > 0);
            SetActive(ScrollDownButton, Offset < max);

            SetActive(EmptyMessage, total <= 0);
            if (total <= 0 && EmptyText != null)
            {
                string empty = EmptyMessageFor();
                if (EmptyText.text != empty) EmptyText.text = empty;
            }

            // ▲▲ は「戻る先がある」ときだけ出す。
            // 先頭にいるのに出ていると、押しても何も起きなくて戸惑う。
            SetActive(ScrollHomeButton, Offset > 0 || NowPlayingPosition() > 0);

            RefreshScrollHandle(total, rows, max);
        }

        /// <summary>
        /// つまみを動かす。長さが「見えている割合」、位置が「どこまで送ったか」。
        /// 一覧が短くて全部見えているときは、つまみが track いっぱいになります。
        /// </summary>
        private void RefreshScrollHandle(int total, int rows, int max)
        {
            if (ScrollHandle == null) return;

            float visible = total <= 0 || rows >= total ? 1f : (float)rows / total;
            float progress = max <= 0 ? 0f : (float)Offset / max;

            float top = 1f - (1f - visible) * progress;
            float bottom = top - visible;

            if (bottom < 0f) bottom = 0f;
            if (top > 1f) top = 1f;

            ScrollHandle.anchorMin = new Vector2(0f, bottom);
            ScrollHandle.anchorMax = new Vector2(1f, top);
            ScrollHandle.offsetMin = new Vector2(0f, 0f);
            ScrollHandle.offsetMax = new Vector2(0f, 0f);
        }

        /// <summary>行の頭に出す印。Queue だけ「♪ / 次 / 2 …」の並びにする。</summary>
        private string IndexLabel(int position)
        {
            if (Source == SourceQueue)
            {
                // 「次に何がかかるか」がいちばん知りたいこと。数字より言葉で書く。
                if (position == 0) return "♪";
                if (position == 1) return Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KIndexNext, "次");

                return "" + position;
            }

            // ── ここが Phase8-2 の要です。
            //
            //    絵をやめた行の左端は<b>番号</b>です。空にすると、
            //    左に 44 px の空白が並ぶだけの「抜けた列」になります。
            //    番号は<b>情報</b>なので、絵の代用品には見えません。
            //    数えているのは並びの中の位置で、1 から始めます。
            return "" + (position + 1);
        }

        /// <summary>
        /// 2 行目。<b>チャンネル · ジャンル</b>の形にします。
        /// ジャンルまで出すのは、同じチャンネルの中から選ぶときの手がかりになるためです。
        /// </summary>
        /// <summary>
        /// 2 行目に出すもの。
        ///
        /// <b>チャンネルでまとめているときは、チャンネル名を出しません</b>(Phase7-4)。
        /// すぐ上の見出しと、一覧の上に貼り付いた帯に<b>すでに 2 回出ています</b>。
        /// 3 回目を行にも出すと、そのぶん<b>曲名の幅が減って途中で切れます</b> ——
        /// いちばん読みたいものが読めなくなるので、ここでは省きます。
        /// </summary>
        private string SubLabel(int catalogIndex, string genre)
        {
            if (Store == null) return "";

            bool grouped = Source == SourceLibrary && UsesView();
            if (grouped) return genre != null ? genre : "";

            string artist = Store.GetArtist(catalogIndex);

            if (genre == null || genre.Length == 0) return artist;
            if (artist == null || artist.Length == 0) return genre;

            return artist + " · " + genre;
        }

        /// <summary>
        /// 2 つめのボタンに出す文字。
        ///
        /// <b>記号だけにしてあります</b>(Phase7-2)。Phase7-1 では「予定へ」と
        /// 書いていましたが、<b>説明的すぎて画面がうるさくなりました</b>。
        /// 何をするかは、押す前に出る「使う」の案内
        /// (<c>再生予定に追加</c>)が伝えます。
        /// </summary>
        private string SecondaryLabel()
        {
            return Source == SourceQueue ? "×" : "＋";
        }

        private bool IsNowPlaying(int catalogIndex)
        {
            if (Session == null) return false;
            return catalogIndex >= 0 && catalogIndex == Session.CurrentIndex;
        }

        /// <summary>
        /// 2 つめのボタン(Library では「＋」、再生予定では「×」)を出すか。
        ///
        /// <b>Phase7-3 からは、どの行にも出します。</b>
        /// 以前は再生予定の先頭 = 再生中だったので「×」を隠していました。
        /// そのせいで<b>消せない行が必ず 1 つ残り</b>、
        /// 「消しても消えない」ように見えていました。
        /// いま再生中は再生予定に入らないので、隠す理由がありません。
        /// </summary>
        private bool HasSecondary(int position)
        {
            return true;
        }

        /// <summary>再生予定の一覧の先頭に出す URL の数。再生予定以外では 0。</summary>
        private int ExternalRows()
        {
            if (Source != SourceQueue || Options == null) return 0;
            return Options.ExternalCount;
        }

        /// <summary>URL の行を描く。♥ は出しません(お気に入りはカタログの曲だけ)。</summary>
        private void ShowExternalRow(UdonMediaListRow target, int position)
        {
            target.ShowItem(
                IndexLabel(position),
                ExternalRowTitle,
                Options != null ? Options.ExternalTextAt(position) : "",
                "",
                false,
                true,
                SecondaryLabel());

            target.ShowFavorite(false, false);
        }

        private string TitleAt(int row)
        {
            if (_shown == null || row < 0 || row >= _shown.Length) return "";
            if (Store == null) return "";

            return Store.GetTitle(_shown[row]);
        }

        private void Report(bool ok, string what, string title)
        {
            if (Panel == null) return;

            // 権限が無くて弾かれたのか、やってみて駄目だったのかは書き分ける。
            if (!ok && Controller != null && Controller.LastDenied)
            {
                Panel.SetStatus(Controller.Sync != null
                    ? Controller.Sync.DenyReason()
                    : Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KDenyGeneric, "いまは操作できません。"));
                return;
            }

            // 語順が言語で違うので、文ごと引く(2026-12-15)。
            bool titled = title != null && title.Length > 0;
            if (ok)
            {
                Panel.SetStatus(titled
                    ? Tr2(SmartMediaPlatform.World.Udon.UdonLocalizer.KDoneTitled, "{1} を {0}しました。", what, title)
                    : Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KDone, "{0}しました。", what));
            }
            else
            {
                Panel.SetStatus(titled
                    ? Tr2(SmartMediaPlatform.World.Udon.UdonLocalizer.KFailTitled, "{1} を {0}できませんでした。", what, title)
                    : Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KFail, "{0}できませんでした。", what));
            }
        }

        private void SetActive(GameObject target, bool value)
        {
            if (target == null) return;
            if (target.activeSelf == value) return;
            target.SetActive(value);
        }
    }
}
