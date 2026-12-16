using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

namespace SmartMediaPlatform.World.Udon.UI
{
    /// <summary>
    /// <b>「いま鳴っているもの」の表示。</b>Phase5-3。
    ///
    /// <b>判断ロジックを 1 つも持っていません。</b>
    /// <see cref="UdonPlayerSession"/> と <see cref="UdonCatalogStore"/> の内容を
    /// <see cref="Text"/> と進捗バーへ書き写すだけです。
    /// <b>操作の口も持ちません</b>(押すのは <see cref="UdonTransportView"/> の仕事)。
    ///
    /// 割り当ては<b>すべて任意</b>です。見出しだけのリモコンなら
    /// <see cref="TitleText"/> だけ挿しておけば動きます。
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonNowPlayingView : UdonSharpBehaviour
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

        [Header("つなぎ先(UdonMediaPanel が自動で入れる)")]
        [Tooltip("表示するもとの状態")]
        public UdonPlayerSession Session;

        [Tooltip("表示用データの窓口(URL は見えない)")]
        public UdonCatalogStore Store;

        [Tooltip("再生位置を聞く相手。空なら Session のものを使う")]
        public UdonVideoBackend Backend;

        [Tooltip("同期の担当(Phase5-4)。空なら操作者の欄を出さない")]
        public UdonSyncCoordinator Sync;

        [Tooltip("動画の画面。「読み込み中…」「再生できませんでした」を画面の真ん中に出す。空なら出さない")]
        public UdonMediaScreen Screen;

        [Tooltip("エラーの理由を、パネルの結果の行にも残す。空なら残さない")]
        public UdonMediaPanel Panel;

        [Tooltip("動画が再生できない人の手元だけ流す BGM(2026-12-15)。空なら出さない")]
        public UdonFallbackAudio Fallback;

        [Header("文字(空でも動く)")]
        [Tooltip("帯のいちばん上の小さな見出し。「〇〇だけ流しています」もここに出す")]
        public Text KickerText;

        [Tooltip("ふだんの見出し")]
        public string KickerLabel = "い ま 流 れ て い る";

        public Text TitleText;

        [Tooltip("アーティスト / ジャンル")]
        public Text ArtistText;

        [Tooltip("0:12 / 3:45")]
        public Text TimeText;

        [Tooltip("再生中 / 一時停止 / 停止")]
        public Text StateText;

        [Tooltip("Queue の残り件数")]
        public Text QueueCountText;

        [Tooltip("あと何分で終わるか。「次はいつ?」に一番よく答える表示")]
        public Text RemainingText;

        [Tooltip("いま誰が操作しているか(同期しているときだけ出る)")]
        public Text SyncText;

        [Tooltip("ジャンル。丸い札に出す")]
        public Text GenreText;

        [Tooltip("ジャンルの札そのもの。ジャンルが無い曲では隠す")]
        public GameObject GenreChip;

        [Header("進捗(空でも動く)")]
        [Tooltip("Image Type を Filled にしておくこと")]
        public Image ProgressFill;

        [Tooltip("動かせる再生バー。onValueChanged から OnSeekChanged を呼ぶこと。"
                 + "空のままでも再生には影響しません")]
        public Slider SeekSlider;

        [Tooltip("つまみを離してから実際に動かすまでの間(秒)。"
                 + "つかんでいる最中に毎フレーム seek すると、読み込みが追いつかず固まる")]
        [Range(0.05f, 1f)]
        public float SeekApplyDelay = 0.2f;

        [Header("文言")]
        public string NothingLabel = "(何も再生していません)";
        public string PlayingLabel = "▶ 再生中";
        public string PausedLabel = "‖ 一時停止";
        public string StoppedLabel = "■ 停止";
        public string ExhaustedLabel = "次がありません";
        public string LoadingLabel = "読み込み中…";
        public string ErrorLabel = "再生エラー";
        public string FallbackLabel = "BGM 再生中";
        public string FallbackScreenLabel = "動画を再生できないため、BGM を流しています";
        public string ExternalTitle = "URL の動画";

        /// <summary>
        /// <b>バーと時間だけを毎フレーム動かす。</b>Phase7-2。
        ///
        /// <b>なぜ Refresh と分けたのか</b><br/>
        /// <see cref="UdonMediaPanel"/> は<b>0.5 秒に 1 回</b>しか書き直しません
        /// (曲名や一覧を毎フレーム書き直すと重いため)。
        /// バーもその周期で動いていたので、<b>カクカク跳ねるか、まったく動かない</b>
        /// ように見えていました。
        ///
        /// ここで動かすのは<b>3 つの値だけ</b>です。
        /// <list type="bullet">
        /// <item>進捗バーの伸び</item>
        /// <item>経過時間</item>
        /// <item>残り時間</item>
        /// </list>
        /// 曲名・チャンネル・絵・一覧は今までどおり 0.5 秒周期のままなので、
        /// <b>重さはほとんど変わりません</b>。
        /// </summary>
        void Update()
        {
            if (Session == null) return;

            // URL を流しているときもバーを動かす(カタログの番号は -1 のまま)。
            if (!Session.HasCurrent) return;

            UdonVideoBackend backend = ResolveBackend();
            if (backend == null) return;

            float length = backend.GetDuration();

            // ── つまみをつかんでいる間は、こちらから書き戻さない。
            //    書き戻すと、動かした先から毎フレーム引き戻されて操作できません。
            if (_seekPending)
            {
                float wanted = _seekValue * length;

                SetFill(_seekValue);
                SetText(TimeText,
                        FormatSeconds(wanted) + " / " + FormatLength(length, Session.CurrentIndex));
                SetText(RemainingText, FormatRemaining(wanted, length));

                // 手が止まったら実際に動かす。
                // つかんでいる最中に毎フレーム seek すると、読み込みが追いつきません。
                if (Time.time - _lastSeekInput >= SeekApplyDelay) ApplySeek(backend, length);
                return;
            }

            float elapsed = backend.GetTime();

            SetFill(backend.GetProgress());
            SetSeekSlider(backend.GetProgress());
            SetText(TimeText, FormatSeconds(elapsed) + " / " + FormatLength(length, Session.CurrentIndex));
            SetText(RemainingText, FormatRemaining(elapsed, length));
        }

        // ───────── 動かせる再生バー(Phase7-3)─────────

        // つまみを動かしている最中か。動かしている間は書き戻さない。
        private bool _seekPending;
        private float _seekValue;
        private float _lastSeekInput;

        // 自分で書き込んだぶんを「人が動かした」と取り違えないための札。
        private bool _writingSeek;

        /// <summary>
        /// <b><c>Slider.onValueChanged</c> から呼ぶ。</b>引数は取らず、つまみを読みます。
        ///
        /// <b>ここでは動かしません。</b>覚えておいて、手が止まってから動かします
        /// (つかんでいる最中に毎フレーム seek すると、読み込みが追いつかず固まるため)。
        /// </summary>
        public void OnSeekChanged()
        {
            if (_writingSeek) return;
            if (SeekSlider == null || Session == null) return;
            if (!Session.HasCurrent) return;

            _seekValue = Mathf.Clamp01(SeekSlider.value);
            _seekPending = true;
            _lastSeekInput = Time.time;
        }

        /// <summary>覚えていた位置へ実際に動かす。</summary>
        private void ApplySeek(UdonVideoBackend backend, float length)
        {
            _seekPending = false;

            if (backend == null || length <= 0f) return;

            // 同期しているときは、まず持ち主になる。
            // 持ち主でないまま動かすと、次の見回りで元の位置へ戻されます。
            UdonSyncCoordinator sync = ResolveSync();
            if (sync != null && sync.Enabled)
            {
                if (!sync.IsOwner() && !sync.TakeControl()) return;
            }

            float seconds = _seekValue * length;
            if (!backend.SetTime(seconds)) return;

            // 同期の基準もここへ置き直す(置き直さないと引き戻される)。
            if (sync != null && sync.Enabled) sync.NotifySeeked(seconds);
        }

        private void SetSeekSlider(float value)
        {
            if (SeekSlider == null) return;

            float clamped = Mathf.Clamp01(value);
            if (Mathf.Abs(SeekSlider.value - clamped) < 0.0005f) return;

            _writingSeek = true;
            SeekSlider.value = clamped;
            _writingSeek = false;
        }

        /// <summary>画面を書き直す。<see cref="UdonMediaPanel"/> から呼ばれる。</summary>
        public void Refresh()
        {
            RefreshSyncOwner();
            RefreshKicker();

            if (Session == null)
            {
                ShowNothing("");
                return;
            }

            int current = Session.CurrentIndex;

            if (!Session.HasCurrent)
            {
                ShowNothing(Session.IsExhausted ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KExhausted, ExhaustedLabel) : Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KStopped, StoppedLabel));
                ShowScreenMessage("");
                return;
            }

            if (Session.IsExternal)
            {
                // ── URL の動画。題名は動画プレイヤーから取れないので、
                //    見出しは決まった文言にして、2 行目に URL そのものを出します。
                SetText(TitleText, Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KExternalTitle, ExternalTitle));
                SetText(ArtistText, Session.ExternalLabel);
                ShowGenre("");
            }
            else
            {
                SetText(TitleText, Store != null ? Store.GetTitle(current) : "");
                SetText(ArtistText, Store != null ? Store.GetArtist(current) : "");

                ShowGenre(Store != null ? Store.GetGenre(current) : "");
            }

            // Phase7-3 から QueueCount は「これから流すもの」だけの数。
            // 鳴っているものは入っていないので、引き算は要らない。
            SetText(QueueCountText, Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KNextCount, "次 {0} 件", "" + Session.QueueCount));

            UdonVideoBackend backend = ResolveBackend();

            if (backend == null)
            {
                SetText(StateText, Session.IsPlaying ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlaying, PlayingLabel) : Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KPaused, PausedLabel));
                SetText(TimeText, "--:-- / " + Duration(current));
                SetText(RemainingText, "");
                SetFill(0f);
                return;
            }

            // ── 状態は「伝えることがあるときだけ」出す。
            //
            //    ふつうに鳴っているとき「▶ 再生中」と書いても、
            //    <b>バーが動いていることと、ボタンの見た目で既に分かっています</b>。
            //    3 つ並んだ文字のうち 1 つが常に無意味だと、
            //    残りの 2 つ(経過・残り)も読まれなくなります。
            //    読み込み中と一時停止のときだけ出します。
            //    エラーは何より先に出します(2026-10-07)。以前は出しておらず、
            //    再生できなかったのか、まだ読み込んでいるのかが見分けられませんでした。
            bool failed = backend.HasError;
            bool loading = !failed && Session.IsPlaying && (backend.IsLoading || !backend.IsPlaying);

            // 動画の代わりに BGM を流しているなら、エラーや読み込み中よりそれを伝える(2026-12-15)。
            bool fallback = Fallback != null && Fallback.IsActive && Session.IsPlaying;

            SetText(StateText, fallback
                ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KFallbackState, FallbackLabel)
                : (failed ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KPlayError, ErrorLabel)
                          : (loading ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KLoading, LoadingLabel)
                                     : (Session.IsPlaying ? "" : Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KPaused, PausedLabel)))));

            // 画面の真ん中にも出す。何も無ければ消える。
            ShowScreenMessage(fallback
                ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KFallbackScreen, FallbackScreenLabel)
                : (failed ? backend.ErrorMessage() : (loading ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KLoading, LoadingLabel) : "")));

            // エラーになった瞬間だけ、理由をパネルの結果の行に残す(画面を見ていなくても分かるように)。
            if (failed && !_errorReported)
            {
                _errorReported = true;
                if (Panel != null) Panel.SetStatus(backend.ErrorMessage());
            }
            if (!failed) _errorReported = false;

            float elapsed = backend.GetTime();
            float length = backend.GetDuration();

            SetText(TimeText, FormatSeconds(elapsed) + " / " + FormatLength(length, current));
            SetText(RemainingText, FormatRemaining(elapsed, length));
            SetFill(backend.GetProgress());
        }

        // ───────── 内部 ─────────

        /// <summary>アーティストを限定している間は、見出しをそれに変える(いま何が起きているか分かるように)。</summary>
        private void RefreshKicker()
        {
            if (KickerText == null) return;

            string label = Session != null && Session.IsArtistScoped
                ? Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KArtistOnlyKicker, "{0} だけ流しています", Session.ArtistScope)
                : Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KKicker, KickerLabel);

            SetText(KickerText, label);
        }

        // いまのエラーを、もう結果の行に出したか。
        private bool _errorReported;

        private void ShowScreenMessage(string message)
        {
            if (Screen != null) Screen.SetMessage(message);
        }

        private void ShowNothing(string state)
        {
            SetText(TitleText, Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KNothing, NothingLabel));
            SetText(ArtistText, "");
            SetText(TimeText, "--:-- / --:--");
            SetText(RemainingText, "");
            SetText(StateText, state);
            SetText(QueueCountText, "");
            SetFill(0f);

            ShowGenre("");
        }

        /// <summary>ジャンルの札。無い曲では札ごと隠す(空の丸が残らないように)。</summary>
        private void ShowGenre(string genre)
        {
            bool has = genre != null && genre.Length > 0;

            SetActive(GenreChip, has);
            SetText(GenreText, has ? genre : "");
        }

        private void SetActive(GameObject target, bool value)
        {
            if (target == null) return;
            if (target.activeSelf == value) return;
            target.SetActive(value);
        }

        /// <summary>長さ。動画から取れなければカタログの値を使う。</summary>
        private string FormatLength(float seconds, int catalogIndex)
        {
            if (seconds > 0f) return FormatSeconds(seconds);
            if (catalogIndex < 0) return "--:--";
            return Duration(catalogIndex);
        }

        /// <summary>あと何分か。分からなければ空。</summary>
        private string FormatRemaining(float elapsed, float length)
        {
            if (length <= 0f) return "";

            float rest = length - elapsed;
            if (rest < 0f) rest = 0f;

            return Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KRemaining, "残り {0}", FormatSeconds(rest));
        }

        /// <summary>
        /// いま誰が操作しているかを出す。
        ///
        /// <b>「誰が操作できるか」を目に見えるようにする</b>ためだけの 1 行です。
        /// 同期していないときは何も出しません。
        /// </summary>
        private void RefreshSyncOwner()
        {
            if (SyncText == null) return;

            if (Sync == null || !Sync.Enabled)
            {
                SetText(SyncText, "");
                return;
            }

            string owner = Sync.OwnerName();
            string label = owner.Length == 0
                ? ""
                : (Sync.IsOwner() ? Tr(SmartMediaPlatform.World.Udon.UdonLocalizer.KSyncYou, "操作中: あなた") : Tr1(SmartMediaPlatform.World.Udon.UdonLocalizer.KSyncOther, "操作中: {0}", owner));

            SetText(SyncText, label);
        }

        private UdonVideoBackend ResolveBackend()
        {
            // クロスフェード中は A と B が入れ替わるので、
            // 「いま鳴っているほう」を Session に教えてもらう(Phase7-5)。
            // ここを固定にすると、混ざったあとバーが止まって見えます。
            if (Session != null)
            {
                UdonVideoBackend active = Session.ActiveBackend();
                if (active != null) return active;
            }

            if (Backend != null) return Backend;
            return null;
        }

        private UdonSyncCoordinator ResolveSync()
        {
            return Sync;
        }

        private string Duration(int catalogIndex)
        {
            if (Store == null) return "--:--";
            return Store.FormatDuration(catalogIndex);
        }

        private void SetFill(float value)
        {
            if (ProgressFill == null) return;

            float clamped = Mathf.Clamp01(value);
            if (ProgressFill.fillAmount == clamped) return;

            ProgressFill.fillAmount = clamped;
        }

        private void SetText(Text target, string value)
        {
            if (target == null) return;
            if (target.text == value) return;
            target.text = value;
        }

        /// <summary>「3:45」の形。<see cref="UdonCatalogStore.FormatDuration"/> と同じ見た目。</summary>
        private string FormatSeconds(float seconds)
        {
            if (seconds < 0f) return "--:--";

            int total = (int)seconds;
            int minutes = total / 60;
            int rest = total % 60;
            string tail = rest < 10 ? "0" + rest : "" + rest;
            return minutes + ":" + tail;
        }
    }
}
