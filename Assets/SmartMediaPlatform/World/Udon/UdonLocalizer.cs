// ───────────────────────────────────────────────────────────────
//  このファイルは tools/i18n/panel_text.py が作ります。手で直さないでください。
//  文言を直すときは panel_text.py の表を直して、生成し直してください。
// ───────────────────────────────────────────────────────────────
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

namespace SmartMediaPlatform.World.Udon
{
    /// <summary>
    /// <b>パネルの言葉(日本語・英語・中国語(繁体字)・韓国語)。</b>2026-12-15。
    ///
    /// <list type="bullet">
    /// <item><b>同期しません。</b>見る人ごとに、自分の手元だけ言語が変わります</item>
    /// <item>選んだ言語はその人の保存データ(PlayerData)に残り、次に来たときも同じ言語で始まります</item>
    /// <item>まだ選んだことが無い人は、VRChat の表示言語に合わせます(<c>VRCPlayerApi.GetCurrentLanguage()</c>)。
    ///       日本語・中国語・韓国語以外は English</item>
    /// <item>パネルの右上の「Language」つまみで切り替えます(<see cref="UI.UdonMediaPanel.CycleLanguage"/>)</item>
    /// </list>
    /// 曲名やアーティスト名は訳しません(カタログのまま)。VRCUrl は扱いません。
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonLocalizer : UdonSharpBehaviour
    {
        public const int Ja = 0;
        public const int En = 1;
        public const int Zh = 2;
        public const int Ko = 3;
        public const int LanguageCount = 4;

        public const string StorageKey = "SmartMediaPlatform.Language";

        [Tooltip("ワールドに入ったときの言語(0 = 日本語 / 1 = English / 2 = 中文 / 3 = 한국어)。"
                 + "前に選んだ言語が保存されていれば、そちらが優先。VRChat の表示言語に合わせる設定なら、それが次")]
        [Range(0, 3)]
        public int DefaultLanguage = Ja;

        [Tooltip("選んだ言語を、その人の保存データに残す")]
        public bool UsePersistence = true;

        [Tooltip("まだ言語を選んだことが無い人は、VRChat の表示言語に合わせる(日本語・中国語・韓国語以外は English)")]
        public bool FollowVRChatLanguage = true;

        // 人が選んだ言語(保存データ)を当てたか。当てたあとは、VRChat の表示言語で上書きしない。
        private bool _restoredChoice;

        [Tooltip("言語が変わったら、パネルを全部書き直してもらう窓口")]
        public UdonMediaController Controller;

        private int _language = -1;

        /// <summary>いまの言語。</summary>
        public int Language
        {
            get { return _language < 0 ? DefaultLanguage : _language; }
        }

        public const int KKicker = 0;
        public const int KNothing = 1;
        public const int KPickSong = 2;
        public const int KPlaying = 3;
        public const int KPaused = 4;
        public const int KStopButton = 5;
        public const int KStopped = 6;
        public const int KExhausted = 7;
        public const int KLoading = 8;
        public const int KPlayError = 9;
        public const int KFallbackState = 10;
        public const int KFallbackScreen = 11;
        public const int KExternalTitle = 12;
        public const int KNextCount = 13;
        public const int KArtistOnlyKicker = 14;
        public const int KRemaining = 15;
        public const int KSyncYou = 16;
        public const int KSyncOther = 17;
        public const int KTapToPlay = 18;
        public const int KRemote = 19;
        public const int KPlayLabel = 20;
        public const int KPauseLabel = 21;
        public const int KVolume = 22;
        public const int KActPlayPause = 23;
        public const int KActPlay = 24;
        public const int KActNext = 25;
        public const int KActPrevious = 26;
        public const int KActStop = 27;
        public const int KActClearQueue = 28;
        public const int KActJump = 29;
        public const int KActRemoveQueue = 30;
        public const int KActAddQueue = 31;
        public const int KActFavAdd = 32;
        public const int KActFavRemove = 33;
        public const int KDoneTitled = 34;
        public const int KDone = 35;
        public const int KFailTitled = 36;
        public const int KFail = 37;
        public const int KUrlSheetHeading = 38;
        public const int KUrlPlayButton = 39;
        public const int KUrlQueueButtonLong = 40;
        public const int KUrlQueueButton = 41;
        public const int KUrlBarPlaceholder = 42;
        public const int KClearQueueButton = 43;
        public const int KClose = 44;
        public const int KEnterUrl = 45;
        public const int KUrlPlaying = 46;
        public const int KPlayFailed = 47;
        public const int KUrlDuplicate = 48;
        public const int KUrlFull = 49;
        public const int KUrlQueued = 50;
        public const int KRepeatOff = 51;
        public const int KRepeatOne = 52;
        public const int KRepeatQueue = 53;
        public const int KSleepOff = 54;
        public const int KSleepTrack = 55;
        public const int KSleepLeft = 56;
        public const int KNoSyncSwitch = 57;
        public const int KMasterOnlySwitch = 58;
        public const int KAccessChanged = 59;
        public const int KAccessNoSync = 60;
        public const int KAccessMaster = 61;
        public const int KAccessOwner = 62;
        public const int KAccessEveryone = 63;
        public const int KDenyMaster = 64;
        public const int KDenyOwner = 65;
        public const int KDenyGeneric = 66;
        public const int KErr1 = 67;
        public const int KErr2 = 68;
        public const int KErr3 = 69;
        public const int KErr4 = 70;
        public const int KErrNeverStarted = 71;
        public const int KErrUnknown = 72;
        public const int KErrCode = 73;
        public const int KErrMessage = 74;
        public const int KTabSongs = 75;
        public const int KTabQueue = 76;
        public const int KTabRelated = 77;
        public const int KTabArtist = 78;
        public const int KTabFavorite = 79;
        public const int KTabHistory = 80;
        public const int KHeaderHistory = 81;
        public const int KTabPlaylist = 82;
        public const int KArtistRailHeading = 83;
        public const int KAllArtists = 84;
        public const int KSearchPlaceholder = 85;
        public const int KSearchFound = 86;
        public const int KScopeStartDefault = 87;
        public const int KScopeStartButton = 88;
        public const int KScopeStopButton = 89;
        public const int KScopeStopped = 90;
        public const int KScopeStarted = 91;
        public const int KScopeNotFound = 92;
        public const int KRelatedNone = 93;
        public const int KRelatedHint = 94;
        public const int KQueueEmpty = 95;
        public const int KPlaylistLoading = 96;
        public const int KPlaylistEmpty = 97;
        public const int KSearchNone = 98;
        public const int KNoSongs = 99;
        public const int KRangeZero = 100;
        public const int KRange = 101;
        public const int KIndexNext = 102;
        public const int KDeleteArmed = 103;
        public const int KSongsCount = 104;
        public const int KRailCount = 105;
        public const int KSongsMissing = 106;
        public const int KSortNewest = 107;
        public const int KSortOldest = 108;
        public const int KSortArtist = 109;
        public const int KPlaylistNamePlaceholder = 110;
        public const int KSaveNew = 111;
        public const int KSaveOverwrite = 112;
        public const int KSaveAs = 113;
        public const int KPlaylistNotReady = 114;
        public const int KPlNoneInCatalog = 115;
        public const int KPlCouldntPlay = 116;
        public const int KQueueFullOrDup = 117;
        public const int KPlPlaying = 118;
        public const int KPlQueued = 119;
        public const int KPlSkipped = 120;
        public const int KPlMissing = 121;
        public const int KPlConfirmDelete = 122;
        public const int KPlDeleted = 123;
        public const int KPlDeleteFailed = 124;
        public const int KPlSaved = 125;
        public const int KPlOverwritten = 126;
        public const int KPlTruncated = 127;
        public const int KSaveNothing = 128;
        public const int KSaveFull = 129;
        public const int KSaveTooLarge = 130;
        public const int KSaveFailed = 131;
        public const int KReasonSameArtist = 132;
        public const int KReasonFavoriteArtist = 133;
        public const int KReasonSameGenre = 134;
        public const int KReasonSharedTag = 135;
        public const int KReasonFavoriteGenre = 136;
        public const int KReasonFresh = 137;
        public const int KReasonRelated = 138;
        public const int KReasonPopular = 139;
        public const int KCardsNothing = 140;
        public const int KCardsSmall = 141;
        public const int KCardsNoEngine = 142;
        public const int KCardsNone = 143;
        public const int KeyCount = 144;

        private string[] _ja =
        {
            /* Kicker */ "い ま 流 れ て い る",
            /* Nothing */ "(何も再生していません)",
            /* PickSong */ "曲を選んでください",
            /* Playing */ "▶ 再生中",
            /* Paused */ "‖ 一時停止",
            /* StopButton */ "■ 停止",
            /* Stopped */ "■ 停止",
            /* Exhausted */ "次がありません",
            /* Loading */ "読み込み中…",
            /* PlayError */ "再生エラー",
            /* FallbackState */ "BGM 再生中",
            /* FallbackScreen */ "動画を再生できないため、BGM を流しています",
            /* ExternalTitle */ "URL の動画",
            /* NextCount */ "次 {0} 件",
            /* ArtistOnlyKicker */ "{0} だけ流しています",
            /* Remaining */ "残り {0}",
            /* SyncYou */ "操作中: あなた",
            /* SyncOther */ "操作中: {0}",
            /* TapToPlay */ "曲を押すと再生します。",
            /* Remote */ "リモコン",
            /* PlayLabel */ "▶  再生",
            /* PauseLabel */ "‖  一時停止",
            /* Volume */ "音量 {0}",
            /* ActPlayPause */ "再生 / 一時停止",
            /* ActPlay */ "再生",
            /* ActNext */ "次へ",
            /* ActPrevious */ "前へ",
            /* ActStop */ "停止",
            /* ActClearQueue */ "再生予定の掃除",
            /* ActJump */ "移動",
            /* ActRemoveQueue */ "再生予定から削除",
            /* ActAddQueue */ "再生予定に追加",
            /* ActFavAdd */ "お気に入りに追加",
            /* ActFavRemove */ "お気に入りから削除",
            /* DoneTitled */ "{1} を {0}しました。",
            /* Done */ "{0}しました。",
            /* FailTitled */ "{1} を {0}できませんでした。",
            /* Fail */ "{0}できませんでした。",
            /* UrlSheetHeading */ "YouTube の URL を貼り付けて再生",
            /* UrlPlayButton */ "▶ 再生",
            /* UrlQueueButtonLong */ "＋ 予定へ",
            /* UrlQueueButton */ "＋ 予定",
            /* UrlBarPlaceholder */ "YouTube などの URL を貼る",
            /* ClearQueueButton */ "予定を空に",
            /* Close */ "閉じる",
            /* EnterUrl */ "URL を入れてください",
            /* UrlPlaying */ "URL の動画を再生します",
            /* PlayFailed */ "再生できませんでした",
            /* UrlDuplicate */ "この URL はもう再生予定に入っています",
            /* UrlFull */ "URL はこれ以上積めません({0} 件まで)",
            /* UrlQueued */ "URL を再生予定に入れました(URL {0} 件)",
            /* RepeatOff */ "繰り返し:切",
            /* RepeatOne */ "繰り返し:1 曲",
            /* RepeatQueue */ "繰り返し:再生予定",
            /* SleepOff */ "おやすみ:切",
            /* SleepTrack */ "おやすみ:この曲で",
            /* SleepLeft */ "おやすみ:あと {0} 分",
            /* NoSyncSwitch */ "同期していないので、切り替えるものがありません",
            /* MasterOnlySwitch */ "操作できる人を変えられるのは、マスターだけです",
            /* AccessChanged */ "{0} にしました",
            /* AccessNoSync */ "操作できる人:同期なし",
            /* AccessMaster */ "操作できる人:マスターだけ",
            /* AccessOwner */ "操作できる人:いまの操作者だけ",
            /* AccessEveryone */ "操作できる人:誰でも",
            /* DenyMaster */ "いまはマスターだけが操作できます。",
            /* DenyOwner */ "いまは別の人が操作しています。",
            /* DenyGeneric */ "いまは操作できません。",
            /* Err1 */ "URL が正しくないか、動画が見つかりません",
            /* Err2 */ "この URL は再生が許可されていません(VRChat の設定で「Untrusted URL」を許可すると流れることがあります)",
            /* Err3 */ "動画を読み込めませんでした(YouTube 側の制限の可能性があります)",
            /* Err4 */ "読み込みが続いたため制限されました。少し待ってから試してください",
            /* ErrNeverStarted */ "再生が始まらないまま終わりました",
            /* ErrUnknown */ "原因の分からないエラーです",
            /* ErrCode */ "(エラー {0})",
            /* ErrMessage */ "再生できませんでした:{0}{1}",
            /* TabSongs */ "曲",
            /* TabQueue */ "再生予定",
            /* TabRelated */ "おすすめ",
            /* TabArtist */ "アーティスト",
            /* TabFavorite */ "お気に入り",
            /* TabHistory */ "履歴",
            /* HeaderHistory */ "さっき聴いた曲",
            /* TabPlaylist */ "プレイリスト",
            /* ArtistRailHeading */ "ア ー テ ィ ス ト",
            /* AllArtists */ "すべて",
            /* SearchPlaceholder */ "曲名・チャンネル・ジャンルで探す",
            /* SearchFound */ "{0} 曲が見つかりました",
            /* ScopeStartDefault */ "▶ このアーティストだけ流す",
            /* ScopeStartButton */ "▶ {0} だけ流す",
            /* ScopeStopButton */ "「{0}」だけ流すのをやめる",
            /* ScopeStopped */ "「{0}」だけ流すのをやめました。次からはおすすめで流れます。",
            /* ScopeStarted */ "「{0}」の曲だけを流します。",
            /* ScopeNotFound */ "「{0}」の曲が見つかりませんでした。",
            /* RelatedNone */ "関連する曲はありません",
            /* RelatedHint */ "曲を再生すると、似た曲がここに出ます",
            /* QueueEmpty */ "再生予定はありません(一覧の ＋ で追加)",
            /* PlaylistLoading */ "保存してあるプレイリストを読み込み中です…",
            /* PlaylistEmpty */ "まだありません。曲を再生予定に入れて「保存」を押すと、ここに残ります",
            /* SearchNone */ "「{0}」に合う曲はありません",
            /* NoSongs */ "曲がまだ入っていません",
            /* RangeZero */ "0 件",
            /* Range */ "{0}〜{1} / {2} 件",
            /* IndexNext */ "次",
            /* DeleteArmed */ "消す",
            /* SongsCount */ "{0} 曲",
            /* RailCount */ "{0} 曲",
            /* SongsMissing */ "({0} 曲は見つかりません)",
            /* SortNewest */ "追加が新しい順",
            /* SortOldest */ "追加が古い順",
            /* SortArtist */ "アーティスト順",
            /* PlaylistNamePlaceholder */ "名前(空なら自動で付けます)",
            /* SaveNew */ "新しいプレイリストとして保存",
            /* SaveOverwrite */ "「{0}」に上書き保存",
            /* SaveAs */ "「{0}」として保存",
            /* PlaylistNotReady */ "保存してあるプレイリストを読み込み中です。少し待ってからもう一度押してください。",
            /* PlNoneInCatalog */ "「{0}」の曲はどれもカタログに見つかりません。",
            /* PlCouldntPlay */ "「{0}」を再生できませんでした。",
            /* QueueFullOrDup */ "再生予定がいっぱいか、もう全部入っています。",
            /* PlPlaying */ "「{0}」を再生します({1} 曲)。",
            /* PlQueued */ "「{0}」の {1} 曲を再生予定に追加しました。",
            /* PlSkipped */ "{0} 曲は入りませんでした(再生予定の上限か、すでに入っています)。",
            /* PlMissing */ "{0} 曲はカタログに見つかりません。",
            /* PlConfirmDelete */ "もう一度「消す」を押すと「{0}」を消します。",
            /* PlDeleted */ "「{0}」を消しました。",
            /* PlDeleteFailed */ "「{0}」を消せませんでした。",
            /* PlSaved */ "「{0}」を保存しました({1} 曲)。",
            /* PlOverwritten */ "「{0}」に上書き保存しました({1} 曲)。",
            /* PlTruncated */ "入るのは {0} 曲までなので、残りは入れていません。",
            /* SaveNothing */ "保存する曲がありません。曲を再生するか、再生予定に入れてから押してください。",
            /* SaveFull */ "プレイリストは {0} 本までです。どれかを消すか、同じ名前で上書きしてください。",
            /* SaveTooLarge */ "保存できる量を超えます。曲を減らしてから保存してください。",
            /* SaveFailed */ "保存できませんでした。",
            /* ReasonSameArtist */ "このアーティスト",
            /* ReasonFavoriteArtist */ "お気に入りに近い",
            /* ReasonSameGenre */ "同じジャンル",
            /* ReasonSharedTag */ "似た雰囲気",
            /* ReasonFavoriteGenre */ "好きなジャンル",
            /* ReasonFresh */ "まだ聴いていない",
            /* ReasonRelated */ "この曲と一緒によく聴かれます",
            /* ReasonPopular */ "よく聴かれています",
            /* CardsNothing */ "曲を再生すると、おすすめがここに出ます",
            /* CardsSmall */ "曲がもっと増えると、おすすめが出るようになります",
            /* CardsNoEngine */ "おすすめの仕組みが見つかりませんでした",
            /* CardsNone */ "いまはおすすめが見つかりませんでした",
        };

        private string[] _en =
        {
            /* Kicker */ "N O W   P L A Y I N G",
            /* Nothing */ "(Nothing playing)",
            /* PickSong */ "Pick a song",
            /* Playing */ "▶ Playing",
            /* Paused */ "‖ Paused",
            /* StopButton */ "■ Stop",
            /* Stopped */ "■ Stopped",
            /* Exhausted */ "Nothing next",
            /* Loading */ "Loading…",
            /* PlayError */ "Playback error",
            /* FallbackState */ "Playing BGM",
            /* FallbackScreen */ "Can't play the video, so BGM is playing instead",
            /* ExternalTitle */ "Video from URL",
            /* NextCount */ "Next: {0}",
            /* ArtistOnlyKicker */ "Playing only {0}",
            /* Remaining */ "{0} left",
            /* SyncYou */ "In control: you",
            /* SyncOther */ "In control: {0}",
            /* TapToPlay */ "Tap a song to play it.",
            /* Remote */ "Remote",
            /* PlayLabel */ "▶  Play",
            /* PauseLabel */ "‖  Pause",
            /* Volume */ "Volume {0}",
            /* ActPlayPause */ "Play / Pause",
            /* ActPlay */ "Play",
            /* ActNext */ "Next",
            /* ActPrevious */ "Previous",
            /* ActStop */ "Stop",
            /* ActClearQueue */ "Clear queue",
            /* ActJump */ "Jump",
            /* ActRemoveQueue */ "Remove from queue",
            /* ActAddQueue */ "Add to queue",
            /* ActFavAdd */ "Add to favorites",
            /* ActFavRemove */ "Remove from favorites",
            /* DoneTitled */ "{0}: {1}",
            /* Done */ "{0}: done",
            /* FailTitled */ "Failed — {0}: {1}",
            /* Fail */ "Failed — {0}",
            /* UrlSheetHeading */ "Paste a YouTube URL to play",
            /* UrlPlayButton */ "▶ Play",
            /* UrlQueueButtonLong */ "＋ Queue",
            /* UrlQueueButton */ "＋ Queue",
            /* UrlBarPlaceholder */ "Paste a YouTube (etc.) URL",
            /* ClearQueueButton */ "Clear queue",
            /* Close */ "Close",
            /* EnterUrl */ "Please enter a URL",
            /* UrlPlaying */ "Playing the video from the URL",
            /* PlayFailed */ "Couldn't play it",
            /* UrlDuplicate */ "This URL is already in the queue",
            /* UrlFull */ "Can't add more URLs (max {0})",
            /* UrlQueued */ "Added the URL to the queue ({0} URLs)",
            /* RepeatOff */ "Repeat: off",
            /* RepeatOne */ "Repeat: one song",
            /* RepeatQueue */ "Repeat: queue",
            /* SleepOff */ "Sleep timer: off",
            /* SleepTrack */ "Sleep timer: after this song",
            /* SleepLeft */ "Sleep timer: {0} min left",
            /* NoSyncSwitch */ "Not synced, so there's nothing to switch",
            /* MasterOnlySwitch */ "Only the instance master can change who can control it",
            /* AccessChanged */ "Changed to {0}",
            /* AccessNoSync */ "Control: not synced",
            /* AccessMaster */ "Control: master only",
            /* AccessOwner */ "Control: current controller only",
            /* AccessEveryone */ "Control: everyone",
            /* DenyMaster */ "Only the master can control it right now.",
            /* DenyOwner */ "Someone else is in control right now.",
            /* DenyGeneric */ "You can't control it right now.",
            /* Err1 */ "The URL is wrong or the video wasn't found",
            /* Err2 */ "This URL isn't allowed (allowing \"Untrusted URLs\" in VRChat settings may help)",
            /* Err3 */ "Couldn't load the video (possibly restricted by YouTube)",
            /* Err4 */ "Too many loads in a row. Please wait a moment and try again",
            /* ErrNeverStarted */ "It ended without starting",
            /* ErrUnknown */ "Unknown error",
            /* ErrCode */ " (error {0})",
            /* ErrMessage */ "Couldn't play: {0}{1}",
            /* TabSongs */ "Songs",
            /* TabQueue */ "Queue",
            /* TabRelated */ "For you",
            /* TabArtist */ "Artists",
            /* TabFavorite */ "Favorites",
            /* TabHistory */ "History",
            /* HeaderHistory */ "Recently played",
            /* TabPlaylist */ "Playlists",
            /* ArtistRailHeading */ "A R T I S T S",
            /* AllArtists */ "All",
            /* SearchPlaceholder */ "Search by title, channel or genre",
            /* SearchFound */ "{0} songs found",
            /* ScopeStartDefault */ "▶ Play only this artist",
            /* ScopeStartButton */ "▶ Play only {0}",
            /* ScopeStopButton */ "Stop playing only \"{0}\"",
            /* ScopeStopped */ "Stopped playing only \"{0}\". Suggestions will play next.",
            /* ScopeStarted */ "Playing only songs by \"{0}\".",
            /* ScopeNotFound */ "No songs by \"{0}\" were found.",
            /* RelatedNone */ "No related songs",
            /* RelatedHint */ "Play a song to see similar songs here",
            /* QueueEmpty */ "The queue is empty (add songs with ＋)",
            /* PlaylistLoading */ "Loading saved playlists…",
            /* PlaylistEmpty */ "Nothing yet. Queue some songs and press \"Save\" to keep them here",
            /* SearchNone */ "No songs match \"{0}\"",
            /* NoSongs */ "No songs yet",
            /* RangeZero */ "0",
            /* Range */ "{0}–{1} / {2}",
            /* IndexNext */ "Next",
            /* DeleteArmed */ "Delete",
            /* SongsCount */ "{0} songs",
            /* RailCount */ "{0} ♪",
            /* SongsMissing */ " ({0} not found)",
            /* SortNewest */ "Newest first",
            /* SortOldest */ "Oldest first",
            /* SortArtist */ "By artist",
            /* PlaylistNamePlaceholder */ "Name (automatic if empty)",
            /* SaveNew */ "Save as a new playlist",
            /* SaveOverwrite */ "Overwrite \"{0}\"",
            /* SaveAs */ "Save as \"{0}\"",
            /* PlaylistNotReady */ "Still loading saved playlists. Please wait a moment and press again.",
            /* PlNoneInCatalog */ "None of the songs in \"{0}\" are in the catalog.",
            /* PlCouldntPlay */ "Couldn't play \"{0}\".",
            /* QueueFullOrDup */ "The queue is full, or they're all already in it.",
            /* PlPlaying */ "Playing \"{0}\" ({1} songs).",
            /* PlQueued */ "Added {1} songs from \"{0}\" to the queue.",
            /* PlSkipped */ " {0} songs weren't added (queue limit, or already queued).",
            /* PlMissing */ " {0} songs aren't in the catalog.",
            /* PlConfirmDelete */ "Press \"Delete\" again to delete \"{0}\".",
            /* PlDeleted */ "Deleted \"{0}\".",
            /* PlDeleteFailed */ "Couldn't delete \"{0}\".",
            /* PlSaved */ "Saved \"{0}\" ({1} songs).",
            /* PlOverwritten */ "Overwrote \"{0}\" ({1} songs).",
            /* PlTruncated */ " Only {0} songs fit, so the rest weren't saved.",
            /* SaveNothing */ "Nothing to save. Play a song or queue some songs first.",
            /* SaveFull */ "You can have up to {0} playlists. Delete one, or overwrite one with the same name.",
            /* SaveTooLarge */ "That's more than can be saved. Remove some songs and try again.",
            /* SaveFailed */ "Couldn't save.",
            /* ReasonSameArtist */ "This artist",
            /* ReasonFavoriteArtist */ "Close to your favorites",
            /* ReasonSameGenre */ "Same genre",
            /* ReasonSharedTag */ "Similar mood",
            /* ReasonFavoriteGenre */ "A genre you like",
            /* ReasonFresh */ "Not heard yet",
            /* ReasonRelated */ "Often played with this song",
            /* ReasonPopular */ "Popular",
            /* CardsNothing */ "Play a song to see suggestions here",
            /* CardsSmall */ "Suggestions appear once there are more songs",
            /* CardsNoEngine */ "The suggestion engine wasn't found",
            /* CardsNone */ "No suggestions right now",
        };

        private string[] _zh =
        {
            /* Kicker */ "正 在 播 放",
            /* Nothing */ "(沒有正在播放的內容)",
            /* PickSong */ "請選擇歌曲",
            /* Playing */ "▶ 播放中",
            /* Paused */ "‖ 已暫停",
            /* StopButton */ "■ 停止",
            /* Stopped */ "■ 已停止",
            /* Exhausted */ "沒有下一首",
            /* Loading */ "載入中…",
            /* PlayError */ "播放錯誤",
            /* FallbackState */ "播放背景音樂",
            /* FallbackScreen */ "無法播放影片,改為播放背景音樂",
            /* ExternalTitle */ "網址影片",
            /* NextCount */ "接下來 {0} 首",
            /* ArtistOnlyKicker */ "只播放 {0}",
            /* Remaining */ "剩餘 {0}",
            /* SyncYou */ "操作中:你",
            /* SyncOther */ "操作中:{0}",
            /* TapToPlay */ "點選歌曲即可播放。",
            /* Remote */ "遙控器",
            /* PlayLabel */ "▶  播放",
            /* PauseLabel */ "‖  暫停",
            /* Volume */ "音量 {0}",
            /* ActPlayPause */ "播放/暫停",
            /* ActPlay */ "播放",
            /* ActNext */ "下一首",
            /* ActPrevious */ "上一首",
            /* ActStop */ "停止",
            /* ActClearQueue */ "清空待播清單",
            /* ActJump */ "跳轉",
            /* ActRemoveQueue */ "從待播清單移除",
            /* ActAddQueue */ "加入待播清單",
            /* ActFavAdd */ "加入最愛",
            /* ActFavRemove */ "從最愛移除",
            /* DoneTitled */ "已{0}:{1}",
            /* Done */ "已{0}",
            /* FailTitled */ "無法{0}:{1}",
            /* Fail */ "無法{0}",
            /* UrlSheetHeading */ "貼上 YouTube 網址播放",
            /* UrlPlayButton */ "▶ 播放",
            /* UrlQueueButtonLong */ "＋ 待播",
            /* UrlQueueButton */ "＋ 待播",
            /* UrlBarPlaceholder */ "貼上 YouTube 等網址",
            /* ClearQueueButton */ "清空待播",
            /* Close */ "關閉",
            /* EnterUrl */ "請輸入網址",
            /* UrlPlaying */ "播放網址影片",
            /* PlayFailed */ "無法播放",
            /* UrlDuplicate */ "此網址已在待播清單中",
            /* UrlFull */ "無法再加入網址(最多 {0} 個)",
            /* UrlQueued */ "已將網址加入待播清單(共 {0} 個)",
            /* RepeatOff */ "重複:關",
            /* RepeatOne */ "重複:單曲",
            /* RepeatQueue */ "重複:待播清單",
            /* SleepOff */ "睡眠定時:關",
            /* SleepTrack */ "睡眠定時:這首結束後",
            /* SleepLeft */ "睡眠定時:剩 {0} 分鐘",
            /* NoSyncSwitch */ "未同步,沒有可切換的設定",
            /* MasterOnlySwitch */ "只有房主可以變更操作權限",
            /* AccessChanged */ "已改為 {0}",
            /* AccessNoSync */ "操作權限:未同步",
            /* AccessMaster */ "操作權限:僅房主",
            /* AccessOwner */ "操作權限:僅目前操作者",
            /* AccessEveryone */ "操作權限:所有人",
            /* DenyMaster */ "目前只有房主可以操作。",
            /* DenyOwner */ "目前由其他人操作中。",
            /* DenyGeneric */ "目前無法操作。",
            /* Err1 */ "網址錯誤或找不到影片",
            /* Err2 */ "此網址不允許播放(在 VRChat 設定中允許「Untrusted URL」可能可以播放)",
            /* Err3 */ "無法載入影片(可能是 YouTube 的限制)",
            /* Err4 */ "載入次數過多而被限制,請稍候再試",
            /* ErrNeverStarted */ "尚未開始播放就結束了",
            /* ErrUnknown */ "原因不明的錯誤",
            /* ErrCode */ "(錯誤 {0})",
            /* ErrMessage */ "無法播放:{0}{1}",
            /* TabSongs */ "歌曲",
            /* TabQueue */ "待播清單",
            /* TabRelated */ "推薦",
            /* TabArtist */ "歌手",
            /* TabFavorite */ "最愛",
            /* TabHistory */ "紀錄",
            /* HeaderHistory */ "最近聽過",
            /* TabPlaylist */ "歌單",
            /* ArtistRailHeading */ "歌 手",
            /* AllArtists */ "全部",
            /* SearchPlaceholder */ "以歌名、頻道、類型搜尋",
            /* SearchFound */ "找到 {0} 首",
            /* ScopeStartDefault */ "▶ 只播放這位歌手",
            /* ScopeStartButton */ "▶ 只播放 {0}",
            /* ScopeStopButton */ "停止只播放「{0}」",
            /* ScopeStopped */ "已停止只播放「{0}」。接下來會播放推薦歌曲。",
            /* ScopeStarted */ "只播放「{0}」的歌曲。",
            /* ScopeNotFound */ "找不到「{0}」的歌曲。",
            /* RelatedNone */ "沒有相關歌曲",
            /* RelatedHint */ "播放歌曲後,相似的歌曲會出現在這裡",
            /* QueueEmpty */ "待播清單是空的(用 ＋ 加入)",
            /* PlaylistLoading */ "正在載入已儲存的歌單…",
            /* PlaylistEmpty */ "還沒有。將歌曲加入待播清單後按「儲存」,就會保留在這裡",
            /* SearchNone */ "沒有符合「{0}」的歌曲",
            /* NoSongs */ "還沒有歌曲",
            /* RangeZero */ "0 項",
            /* Range */ "{0}〜{1} / 共 {2} 項",
            /* IndexNext */ "下首",
            /* DeleteArmed */ "刪除",
            /* SongsCount */ "{0} 首",
            /* RailCount */ "{0} 首",
            /* SongsMissing */ "({0} 首找不到)",
            /* SortNewest */ "最新加入",
            /* SortOldest */ "最早加入",
            /* SortArtist */ "依歌手",
            /* PlaylistNamePlaceholder */ "名稱(空白則自動命名)",
            /* SaveNew */ "儲存為新歌單",
            /* SaveOverwrite */ "覆寫「{0}」",
            /* SaveAs */ "儲存為「{0}」",
            /* PlaylistNotReady */ "正在載入已儲存的歌單,請稍候再按一次。",
            /* PlNoneInCatalog */ "「{0}」的歌曲都不在曲目中。",
            /* PlCouldntPlay */ "無法播放「{0}」。",
            /* QueueFullOrDup */ "待播清單已滿,或已全部加入。",
            /* PlPlaying */ "播放「{0}」({1} 首)。",
            /* PlQueued */ "已將「{0}」的 {1} 首加入待播清單。",
            /* PlSkipped */ "{0} 首未加入(已達上限或已在清單中)。",
            /* PlMissing */ "{0} 首不在曲目中。",
            /* PlConfirmDelete */ "再按一次「刪除」即可刪除「{0}」。",
            /* PlDeleted */ "已刪除「{0}」。",
            /* PlDeleteFailed */ "無法刪除「{0}」。",
            /* PlSaved */ "已儲存「{0}」({1} 首)。",
            /* PlOverwritten */ "已覆寫「{0}」({1} 首)。",
            /* PlTruncated */ "最多只能 {0} 首,其餘未儲存。",
            /* SaveNothing */ "沒有可儲存的歌曲。請先播放歌曲或加入待播清單。",
            /* SaveFull */ "歌單最多 {0} 個。請刪除一個,或用相同名稱覆寫。",
            /* SaveTooLarge */ "超過可儲存的量。請減少歌曲後再儲存。",
            /* SaveFailed */ "無法儲存。",
            /* ReasonSameArtist */ "這位歌手",
            /* ReasonFavoriteArtist */ "接近你的最愛",
            /* ReasonSameGenre */ "相同類型",
            /* ReasonSharedTag */ "相似氛圍",
            /* ReasonFavoriteGenre */ "你喜歡的類型",
            /* ReasonFresh */ "還沒聽過",
            /* ReasonRelated */ "常和這首一起聽",
            /* ReasonPopular */ "很多人聽",
            /* CardsNothing */ "播放歌曲後,推薦會出現在這裡",
            /* CardsSmall */ "歌曲再多一些,就會出現推薦",
            /* CardsNoEngine */ "找不到推薦功能",
            /* CardsNone */ "目前沒有推薦",
        };

        private string[] _ko =
        {
            /* Kicker */ "지 금 재 생 중",
            /* Nothing */ "(재생 중인 곡 없음)",
            /* PickSong */ "곡을 골라 주세요",
            /* Playing */ "▶ 재생 중",
            /* Paused */ "‖ 일시정지",
            /* StopButton */ "■ 정지",
            /* Stopped */ "■ 정지됨",
            /* Exhausted */ "다음 곡 없음",
            /* Loading */ "불러오는 중…",
            /* PlayError */ "재생 오류",
            /* FallbackState */ "BGM 재생 중",
            /* FallbackScreen */ "영상을 재생할 수 없어 BGM을 재생하고 있습니다",
            /* ExternalTitle */ "URL 영상",
            /* NextCount */ "다음 {0}곡",
            /* ArtistOnlyKicker */ "{0}만 재생 중",
            /* Remaining */ "남은 시간 {0}",
            /* SyncYou */ "조작 중: 나",
            /* SyncOther */ "조작 중: {0}",
            /* TapToPlay */ "곡을 누르면 재생합니다.",
            /* Remote */ "리모컨",
            /* PlayLabel */ "▶  재생",
            /* PauseLabel */ "‖  일시정지",
            /* Volume */ "음량 {0}",
            /* ActPlayPause */ "재생/일시정지",
            /* ActPlay */ "재생",
            /* ActNext */ "다음 곡",
            /* ActPrevious */ "이전 곡",
            /* ActStop */ "정지",
            /* ActClearQueue */ "재생 예정 비우기",
            /* ActJump */ "이동",
            /* ActRemoveQueue */ "재생 예정에서 삭제",
            /* ActAddQueue */ "재생 예정에 추가",
            /* ActFavAdd */ "즐겨찾기에 추가",
            /* ActFavRemove */ "즐겨찾기에서 삭제",
            /* DoneTitled */ "{0} 완료: {1}",
            /* Done */ "{0} 완료",
            /* FailTitled */ "{0} 실패: {1}",
            /* Fail */ "{0} 실패",
            /* UrlSheetHeading */ "YouTube URL을 붙여넣어 재생",
            /* UrlPlayButton */ "▶ 재생",
            /* UrlQueueButtonLong */ "＋ 예정에",
            /* UrlQueueButton */ "＋ 예정",
            /* UrlBarPlaceholder */ "YouTube 등 URL 붙여넣기",
            /* ClearQueueButton */ "예정 비우기",
            /* Close */ "닫기",
            /* EnterUrl */ "URL을 입력해 주세요",
            /* UrlPlaying */ "URL 영상을 재생합니다",
            /* PlayFailed */ "재생할 수 없었습니다",
            /* UrlDuplicate */ "이 URL은 이미 재생 예정에 있습니다",
            /* UrlFull */ "URL을 더 추가할 수 없습니다(최대 {0}개)",
            /* UrlQueued */ "URL을 재생 예정에 추가했습니다(URL {0}개)",
            /* RepeatOff */ "반복: 끔",
            /* RepeatOne */ "반복: 한 곡",
            /* RepeatQueue */ "반복: 재생 예정",
            /* SleepOff */ "취침 타이머: 끔",
            /* SleepTrack */ "취침 타이머: 이 곡까지",
            /* SleepLeft */ "취침 타이머: {0}분 남음",
            /* NoSyncSwitch */ "동기화하지 않아 바꿀 것이 없습니다",
            /* MasterOnlySwitch */ "조작 권한은 마스터만 바꿀 수 있습니다",
            /* AccessChanged */ "{0}(으)로 바꿨습니다",
            /* AccessNoSync */ "조작 권한: 동기화 없음",
            /* AccessMaster */ "조작 권한: 마스터만",
            /* AccessOwner */ "조작 권한: 현재 조작자만",
            /* AccessEveryone */ "조작 권한: 모두",
            /* DenyMaster */ "지금은 마스터만 조작할 수 있습니다.",
            /* DenyOwner */ "지금은 다른 사람이 조작 중입니다.",
            /* DenyGeneric */ "지금은 조작할 수 없습니다.",
            /* Err1 */ "URL이 잘못되었거나 영상을 찾을 수 없습니다",
            /* Err2 */ "이 URL은 재생이 허용되지 않습니다(VRChat 설정에서 \"Untrusted URL\"을 허용하면 재생될 수 있습니다)",
            /* Err3 */ "영상을 불러오지 못했습니다(YouTube 측 제한일 수 있습니다)",
            /* Err4 */ "연속으로 불러와 제한되었습니다. 잠시 후 다시 시도해 주세요",
            /* ErrNeverStarted */ "재생이 시작되지 않은 채 끝났습니다",
            /* ErrUnknown */ "원인을 알 수 없는 오류입니다",
            /* ErrCode */ " (오류 {0})",
            /* ErrMessage */ "재생할 수 없었습니다: {0}{1}",
            /* TabSongs */ "곡",
            /* TabQueue */ "재생 예정",
            /* TabRelated */ "추천",
            /* TabArtist */ "아티스트",
            /* TabFavorite */ "즐겨찾기",
            /* TabHistory */ "기록",
            /* HeaderHistory */ "최근 들은 곡",
            /* TabPlaylist */ "재생목록",
            /* ArtistRailHeading */ "아 티 스 트",
            /* AllArtists */ "전체",
            /* SearchPlaceholder */ "곡명·채널·장르로 검색",
            /* SearchFound */ "{0}곡을 찾았습니다",
            /* ScopeStartDefault */ "▶ 이 아티스트만 재생",
            /* ScopeStartButton */ "▶ {0}만 재생",
            /* ScopeStopButton */ "\"{0}\"만 재생 그만두기",
            /* ScopeStopped */ "\"{0}\"만 재생하기를 그만뒀습니다. 다음부터는 추천 곡이 재생됩니다.",
            /* ScopeStarted */ "\"{0}\"의 곡만 재생합니다.",
            /* ScopeNotFound */ "\"{0}\"의 곡을 찾을 수 없었습니다.",
            /* RelatedNone */ "관련 곡이 없습니다",
            /* RelatedHint */ "곡을 재생하면 비슷한 곡이 여기에 나옵니다",
            /* QueueEmpty */ "재생 예정이 없습니다(목록의 ＋로 추가)",
            /* PlaylistLoading */ "저장된 재생목록을 불러오는 중…",
            /* PlaylistEmpty */ "아직 없습니다. 곡을 재생 예정에 넣고 \"저장\"을 누르면 여기에 남습니다",
            /* SearchNone */ "\"{0}\"에 맞는 곡이 없습니다",
            /* NoSongs */ "아직 곡이 없습니다",
            /* RangeZero */ "0개",
            /* Range */ "{0}~{1} / {2}개",
            /* IndexNext */ "다음",
            /* DeleteArmed */ "삭제",
            /* SongsCount */ "{0}곡",
            /* RailCount */ "{0}곡",
            /* SongsMissing */ " ({0}곡 없음)",
            /* SortNewest */ "최근 추가순",
            /* SortOldest */ "오래된 추가순",
            /* SortArtist */ "아티스트순",
            /* PlaylistNamePlaceholder */ "이름(비우면 자동)",
            /* SaveNew */ "새 재생목록으로 저장",
            /* SaveOverwrite */ "\"{0}\"에 덮어쓰기",
            /* SaveAs */ "\"{0}\"(으)로 저장",
            /* PlaylistNotReady */ "저장된 재생목록을 불러오는 중입니다. 잠시 후 다시 눌러 주세요.",
            /* PlNoneInCatalog */ "\"{0}\"의 곡이 카탈로그에 하나도 없습니다.",
            /* PlCouldntPlay */ "\"{0}\"을(를) 재생할 수 없었습니다.",
            /* QueueFullOrDup */ "재생 예정이 가득 찼거나 이미 모두 들어 있습니다.",
            /* PlPlaying */ "\"{0}\"을(를) 재생합니다({1}곡).",
            /* PlQueued */ "\"{0}\"의 {1}곡을 재생 예정에 추가했습니다.",
            /* PlSkipped */ " {0}곡은 추가되지 않았습니다(재생 예정 한도 또는 이미 있음).",
            /* PlMissing */ " {0}곡은 카탈로그에 없습니다.",
            /* PlConfirmDelete */ "\"삭제\"를 한 번 더 누르면 \"{0}\"을(를) 삭제합니다.",
            /* PlDeleted */ "\"{0}\"을(를) 삭제했습니다.",
            /* PlDeleteFailed */ "\"{0}\"을(를) 삭제할 수 없었습니다.",
            /* PlSaved */ "\"{0}\"을(를) 저장했습니다({1}곡).",
            /* PlOverwritten */ "\"{0}\"에 덮어쓰기 저장했습니다({1}곡).",
            /* PlTruncated */ " 최대 {0}곡까지만 들어가서 나머지는 저장하지 않았습니다.",
            /* SaveNothing */ "저장할 곡이 없습니다. 곡을 재생하거나 재생 예정에 넣은 뒤 눌러 주세요.",
            /* SaveFull */ "재생목록은 {0}개까지입니다. 하나를 삭제하거나 같은 이름으로 덮어써 주세요.",
            /* SaveTooLarge */ "저장할 수 있는 양을 넘습니다. 곡을 줄인 뒤 저장해 주세요.",
            /* SaveFailed */ "저장할 수 없었습니다.",
            /* ReasonSameArtist */ "이 아티스트",
            /* ReasonFavoriteArtist */ "즐겨찾기와 비슷함",
            /* ReasonSameGenre */ "같은 장르",
            /* ReasonSharedTag */ "비슷한 분위기",
            /* ReasonFavoriteGenre */ "좋아하는 장르",
            /* ReasonFresh */ "아직 안 들음",
            /* ReasonRelated */ "이 곡과 자주 함께 들음",
            /* ReasonPopular */ "많이 듣는 곡",
            /* CardsNothing */ "곡을 재생하면 추천이 여기에 나옵니다",
            /* CardsSmall */ "곡이 더 늘어나면 추천이 나옵니다",
            /* CardsNoEngine */ "추천 기능을 찾을 수 없었습니다",
            /* CardsNone */ "지금은 추천이 없습니다",
        };

        private string[] _names = { "日本語", "English", "中文(繁體)", "한국어" };

        // ───────── 引く ─────────

        /// <summary>いまの言語の文。番号が違えば空。</summary>
        public string T(int key)
        {
            if (key < 0 || key >= KeyCount) return "";

            int language = Language;
            string text;
            if (language == En) text = _en[key];
            else if (language == Zh) text = _zh[key];
            else if (language == Ko) text = _ko[key];
            else text = _ja[key];

            return text == null || text.Length == 0 ? _ja[key] : text;
        }

        /// <summary>{0} を差し込む。</summary>
        public string F1(int key, string a)
        {
            return T(key).Replace("{0}", a == null ? "" : a);
        }

        /// <summary>{0} {1} を差し込む。</summary>
        public string F2(int key, string a, string b)
        {
            return T(key).Replace("{0}", a == null ? "" : a).Replace("{1}", b == null ? "" : b);
        }

        /// <summary>{0} {1} {2} を差し込む。</summary>
        public string F3(int key, string a, string b, string c)
        {
            return T(key).Replace("{0}", a == null ? "" : a).Replace("{1}", b == null ? "" : b)
                         .Replace("{2}", c == null ? "" : c);
        }

        /// <summary>日本語の文が表のどこにあるか。無ければ -1。</summary>
        public int KeyOfJa(string text)
        {
            if (text == null) return -1;
            for (int i = 0; i < KeyCount; i++)
            {
                if (_ja[i] == text) return i;
            }
            return -1;
        }

        /// <summary>日本語の文を、いまの言語に言い換える。表に無ければそのまま。</summary>
        public string FromJa(string text)
        {
            int key = KeyOfJa(text);
            return key < 0 ? text : T(key);
        }

        /// <summary>言語の名前(その言語で書いたもの)。</summary>
        public string LanguageName(int language)
        {
            if (language < 0 || language >= LanguageCount) return "";
            return _names[language];
        }

        /// <summary>つまみに出す文字。どの言語でも「Language」を入れる(読めない人にも分かるように)。</summary>
        public string LanguageButtonLabel()
        {
            return "Language: " + LanguageName(Language);
        }

        // ───────── 最初の言語 ─────────

        void Start()
        {
            if (!FollowVRChatLanguage || _restoredChoice) return;

            int language = LanguageOfVRChatCode(VRCPlayerApi.GetCurrentLanguage());
            if (language >= 0) SetLanguage(language);
        }

        /// <summary>
        /// <see cref="SmartMediaPlatform.World.UdonModel.LanguagePickModel.LanguageOfVRChatCode"/> の写し。
        /// 言語コード(en / ja / zh-CN …)からパネルの言語。コードが空なら -1(決めない)。
        /// </summary>
        public int LanguageOfVRChatCode(string code)
        {
            if (code == null) return -1;

            string trimmed = code.Trim();
            if (trimmed.Length < 2) return -1;

            string head = trimmed.Substring(0, 2).ToLower();
            if (head == "ja") return Ja;
            if (head == "zh") return Zh;
            if (head == "ko") return Ko;
            return En;
        }

        // ───────── 切り替える ─────────

        /// <summary>日本語 → English → 中文 → 한국어 → 日本語 …… と送る。選んだ言語は保存する。</summary>
        public void CycleLanguage()
        {
            SetLanguage((Language + 1) % LanguageCount);
            Save();
        }

        public void SetLanguage(int language)
        {
            if (language < 0 || language >= LanguageCount) return;
            if (_language == language) return;

            _language = language;
            if (Controller != null) Controller.NotifyChanged();
        }

        /// <summary>保存データが届いた。自分の分なら、前に選んだ言語にする。</summary>
        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (player == null || !player.isLocal) return;
            if (!UsePersistence) return;
            if (!PlayerData.HasKey(player, StorageKey)) return;

            string code = PlayerData.GetString(player, StorageKey);
            int language = LanguageOfCode(code);
            if (language < 0) return;

            _restoredChoice = true;
            SetLanguage(language);
        }

        private void Save()
        {
            if (!UsePersistence) return;
            PlayerData.SetString(StorageKey, CodeOf(Language));
        }

        private string CodeOf(int language)
        {
            if (language == En) return "en";
            if (language == Zh) return "zh";
            if (language == Ko) return "ko";
            return "ja";
        }

        private int LanguageOfCode(string code)
        {
            if (code == "ja") return Ja;
            if (code == "en") return En;
            if (code == "zh") return Zh;
            if (code == "ko") return Ko;
            return -1;
        }
    }
}
