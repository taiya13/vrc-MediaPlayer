#!/usr/bin/env python3
"""パネルに出る文字の表(日本語・英語・中国語(繁体字)・韓国語)。2026-12-15。

ここが正本です。直したら生成し直してください:
    python3 tools/i18n/panel_text.py

作るもの
  Assets/SmartMediaPlatform/World/Udon/UdonLocalizer.cs        … ワールドで引く表(U#)
  Assets/SmartMediaPlatform/World/Editor/PanelTextTable.cs     … 組み立て時に「この文字はどの番号か」を引く表

{0} {1} … は差し込み。語順が言語で違うので、文ごと訳します。
同じ日本語が 2 つあるときは、先に書いたほうが「組み立てた文字の言い換え」に使われます。
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))

LANG_NAMES = ["日本語", "English", "中文(繁體)", "한국어"]

# (名前, 日本語, 英語, 中国語(繁体字), 韓国語)
TABLE = [
    # ── いま流れている
    ("Kicker", "い ま 流 れ て い る", "N O W   P L A Y I N G", "正 在 播 放", "지 금 재 생 중"),
    ("Nothing", "(何も再生していません)", "(Nothing playing)", "(沒有正在播放的內容)", "(재생 중인 곡 없음)"),
    ("PickSong", "曲を選んでください", "Pick a song", "請選擇歌曲", "곡을 골라 주세요"),
    ("Playing", "▶ 再生中", "▶ Playing", "▶ 播放中", "▶ 재생 중"),
    ("Paused", "‖ 一時停止", "‖ Paused", "‖ 已暫停", "‖ 일시정지"),
    ("StopButton", "■ 停止", "■ Stop", "■ 停止", "■ 정지"),
    ("Stopped", "■ 停止", "■ Stopped", "■ 已停止", "■ 정지됨"),
    ("Exhausted", "次がありません", "Nothing next", "沒有下一首", "다음 곡 없음"),
    ("Loading", "読み込み中…", "Loading…", "載入中…", "불러오는 중…"),
    ("PlayError", "再生エラー", "Playback error", "播放錯誤", "재생 오류"),
    ("FallbackState", "BGM 再生中", "Playing BGM", "播放背景音樂", "BGM 재생 중"),
    ("FallbackScreen", "動画を再生できないため、BGM を流しています",
     "Can't play the video, so BGM is playing instead", "無法播放影片,改為播放背景音樂",
     "영상을 재생할 수 없어 BGM을 재생하고 있습니다"),
    ("ExternalTitle", "URL の動画", "Video from URL", "網址影片", "URL 영상"),
    ("NextCount", "次 {0} 件", "Next: {0}", "接下來 {0} 首", "다음 {0}곡"),
    ("ArtistOnlyKicker", "{0} だけ流しています", "Playing only {0}", "只播放 {0}", "{0}만 재생 중"),
    ("Remaining", "残り {0}", "{0} left", "剩餘 {0}", "남은 시간 {0}"),
    ("SyncYou", "操作中: あなた", "In control: you", "操作中:你", "조작 중: 나"),
    ("SyncOther", "操作中: {0}", "In control: {0}", "操作中:{0}", "조작 중: {0}"),
    ("TapToPlay", "曲を押すと再生します。", "Tap a song to play it.", "點選歌曲即可播放。", "곡을 누르면 재생합니다."),
    ("Remote", "リモコン", "Remote", "遙控器", "리모컨"),

    # ── 再生の操作
    ("PlayLabel", "▶  再生", "▶  Play", "▶  播放", "▶  재생"),
    ("PauseLabel", "‖  一時停止", "‖  Pause", "‖  暫停", "‖  일시정지"),
    ("Volume", "音量 {0}", "Volume {0}", "音量 {0}", "음량 {0}"),
    ("ActPlayPause", "再生 / 一時停止", "Play / Pause", "播放/暫停", "재생/일시정지"),
    ("ActPlay", "再生", "Play", "播放", "재생"),
    ("ActNext", "次へ", "Next", "下一首", "다음 곡"),
    ("ActPrevious", "前へ", "Previous", "上一首", "이전 곡"),
    ("ActStop", "停止", "Stop", "停止", "정지"),
    ("ActClearQueue", "再生予定の掃除", "Clear queue", "清空待播清單", "재생 예정 비우기"),
    ("ActJump", "移動", "Jump", "跳轉", "이동"),
    ("ActRemoveQueue", "再生予定から削除", "Remove from queue", "從待播清單移除", "재생 예정에서 삭제"),
    ("ActAddQueue", "再生予定に追加", "Add to queue", "加入待播清單", "재생 예정에 추가"),
    ("ActFavAdd", "お気に入りに追加", "Add to favorites", "加入最愛", "즐겨찾기에 추가"),
    ("ActFavRemove", "お気に入りから削除", "Remove from favorites", "從最愛移除", "즐겨찾기에서 삭제"),
    ("DoneTitled", "{1} を {0}しました。", "{0}: {1}", "已{0}:{1}", "{0} 완료: {1}"),
    ("Done", "{0}しました。", "{0}: done", "已{0}", "{0} 완료"),
    ("FailTitled", "{1} を {0}できませんでした。", "Failed — {0}: {1}", "無法{0}:{1}", "{0} 실패: {1}"),
    ("Fail", "{0}できませんでした。", "Failed — {0}", "無法{0}", "{0} 실패"),

    # ── 「…」の中
    ("UrlSheetHeading", "YouTube の URL を貼り付けて再生", "Paste a YouTube URL to play", "貼上 YouTube 網址播放",
     "YouTube URL을 붙여넣어 재생"),
    ("UrlPlayButton", "▶ 再生", "▶ Play", "▶ 播放", "▶ 재생"),
    ("UrlQueueButtonLong", "＋ 予定へ", "＋ Queue", "＋ 待播", "＋ 예정에"),
    ("UrlQueueButton", "＋ 予定", "＋ Queue", "＋ 待播", "＋ 예정"),
    ("UrlBarPlaceholder", "YouTube などの URL を貼る", "Paste a YouTube (etc.) URL", "貼上 YouTube 等網址",
     "YouTube 등 URL 붙여넣기"),
    ("ClearQueueButton", "予定を空に", "Clear queue", "清空待播", "예정 비우기"),
    ("Close", "閉じる", "Close", "關閉", "닫기"),
    ("EnterUrl", "URL を入れてください", "Please enter a URL", "請輸入網址", "URL을 입력해 주세요"),
    ("UrlPlaying", "URL の動画を再生します", "Playing the video from the URL", "播放網址影片", "URL 영상을 재생합니다"),
    ("PlayFailed", "再生できませんでした", "Couldn't play it", "無法播放", "재생할 수 없었습니다"),
    ("UrlDuplicate", "この URL はもう再生予定に入っています", "This URL is already in the queue",
     "此網址已在待播清單中", "이 URL은 이미 재생 예정에 있습니다"),
    ("UrlFull", "URL はこれ以上積めません({0} 件まで)", "Can't add more URLs (max {0})",
     "無法再加入網址(最多 {0} 個)", "URL을 더 추가할 수 없습니다(최대 {0}개)"),
    ("UrlQueued", "URL を再生予定に入れました(URL {0} 件)", "Added the URL to the queue ({0} URLs)",
     "已將網址加入待播清單(共 {0} 個)", "URL을 재생 예정에 추가했습니다(URL {0}개)"),
    ("RepeatOff", "繰り返し:切", "Repeat: off", "重複:關", "반복: 끔"),
    ("RepeatOne", "繰り返し:1 曲", "Repeat: one song", "重複:單曲", "반복: 한 곡"),
    ("RepeatQueue", "繰り返し:再生予定", "Repeat: queue", "重複:待播清單", "반복: 재생 예정"),
    ("SleepOff", "おやすみ:切", "Sleep timer: off", "睡眠定時:關", "취침 타이머: 끔"),
    ("SleepTrack", "おやすみ:この曲で", "Sleep timer: after this song", "睡眠定時:這首結束後", "취침 타이머: 이 곡까지"),
    ("SleepLeft", "おやすみ:あと {0} 分", "Sleep timer: {0} min left", "睡眠定時:剩 {0} 分鐘", "취침 타이머: {0}분 남음"),
    ("NoSyncSwitch", "同期していないので、切り替えるものがありません", "Not synced, so there's nothing to switch",
     "未同步,沒有可切換的設定", "동기화하지 않아 바꿀 것이 없습니다"),
    ("MasterOnlySwitch", "操作できる人を変えられるのは、マスターだけです",
     "Only the instance master can change who can control it", "只有房主可以變更操作權限",
     "조작 권한은 마스터만 바꿀 수 있습니다"),
    ("AccessChanged", "{0} にしました", "Changed to {0}", "已改為 {0}", "{0}(으)로 바꿨습니다"),
    ("AccessNoSync", "操作できる人:同期なし", "Control: not synced", "操作權限:未同步", "조작 권한: 동기화 없음"),
    ("AccessMaster", "操作できる人:マスターだけ", "Control: master only", "操作權限:僅房主", "조작 권한: 마스터만"),
    ("AccessOwner", "操作できる人:いまの操作者だけ", "Control: current controller only",
     "操作權限:僅目前操作者", "조작 권한: 현재 조작자만"),
    ("AccessEveryone", "操作できる人:誰でも", "Control: everyone", "操作權限:所有人", "조작 권한: 모두"),
    ("DenyMaster", "いまはマスターだけが操作できます。", "Only the master can control it right now.",
     "目前只有房主可以操作。", "지금은 마스터만 조작할 수 있습니다."),
    ("DenyOwner", "いまは別の人が操作しています。", "Someone else is in control right now.",
     "目前由其他人操作中。", "지금은 다른 사람이 조작 중입니다."),
    ("DenyGeneric", "いまは操作できません。", "You can't control it right now.", "目前無法操作。",
     "지금은 조작할 수 없습니다."),

    # ── 再生できなかった理由
    ("Err1", "URL が正しくないか、動画が見つかりません", "The URL is wrong or the video wasn't found",
     "網址錯誤或找不到影片", "URL이 잘못되었거나 영상을 찾을 수 없습니다"),
    ("Err2", "この URL は再生が許可されていません(VRChat の設定で「Untrusted URL」を許可すると流れることがあります)",
     "This URL isn't allowed (allowing \"Untrusted URLs\" in VRChat settings may help)",
     "此網址不允許播放(在 VRChat 設定中允許「Untrusted URL」可能可以播放)",
     "이 URL은 재생이 허용되지 않습니다(VRChat 설정에서 \"Untrusted URL\"을 허용하면 재생될 수 있습니다)"),
    ("Err3", "動画を読み込めませんでした(YouTube 側の制限の可能性があります)",
     "Couldn't load the video (possibly restricted by YouTube)", "無法載入影片(可能是 YouTube 的限制)",
     "영상을 불러오지 못했습니다(YouTube 측 제한일 수 있습니다)"),
    ("Err4", "読み込みが続いたため制限されました。少し待ってから試してください",
     "Too many loads in a row. Please wait a moment and try again", "載入次數過多而被限制,請稍候再試",
     "연속으로 불러와 제한되었습니다. 잠시 후 다시 시도해 주세요"),
    ("ErrNeverStarted", "再生が始まらないまま終わりました", "It ended without starting", "尚未開始播放就結束了",
     "재생이 시작되지 않은 채 끝났습니다"),
    ("ErrUnknown", "原因の分からないエラーです", "Unknown error", "原因不明的錯誤", "원인을 알 수 없는 오류입니다"),
    ("ErrCode", "(エラー {0})", " (error {0})", "(錯誤 {0})", " (오류 {0})"),
    ("ErrMessage", "再生できませんでした:{0}{1}", "Couldn't play: {0}{1}", "無法播放:{0}{1}", "재생할 수 없었습니다: {0}{1}"),

    # ── 一覧
    ("TabSongs", "曲", "Songs", "歌曲", "곡"),
    ("TabQueue", "再生予定", "Queue", "待播清單", "재생 예정"),
    ("TabRelated", "おすすめ", "For you", "推薦", "추천"),
    ("TabArtist", "アーティスト", "Artists", "歌手", "아티스트"),
    ("TabFavorite", "お気に入り", "Favorites", "最愛", "즐겨찾기"),
    ("TabHistory", "履歴", "History", "紀錄", "기록"),
    ("HeaderHistory", "さっき聴いた曲", "Recently played", "最近聽過", "최근 들은 곡"),
    ("TabPlaylist", "プレイリスト", "Playlists", "歌單", "재생목록"),
    ("ArtistRailHeading", "ア ー テ ィ ス ト", "A R T I S T S", "歌 手", "아 티 스 트"),
    ("AllArtists", "すべて", "All", "全部", "전체"),
    ("SearchPlaceholder", "曲名・チャンネル・ジャンルで探す", "Search by title, channel or genre",
     "以歌名、頻道、類型搜尋", "곡명·채널·장르로 검색"),
    ("SearchFound", "{0} 曲が見つかりました", "{0} songs found", "找到 {0} 首", "{0}곡을 찾았습니다"),
    ("ScopeStartDefault", "▶ このアーティストだけ流す", "▶ Play only this artist", "▶ 只播放這位歌手",
     "▶ 이 아티스트만 재생"),
    ("ScopeStartButton", "▶ {0} だけ流す", "▶ Play only {0}", "▶ 只播放 {0}", "▶ {0}만 재생"),
    ("ScopeStopButton", "「{0}」だけ流すのをやめる", "Stop playing only \"{0}\"", "停止只播放「{0}」",
     "\"{0}\"만 재생 그만두기"),
    ("ScopeStopped", "「{0}」だけ流すのをやめました。次からはおすすめで流れます。",
     "Stopped playing only \"{0}\". Suggestions will play next.", "已停止只播放「{0}」。接下來會播放推薦歌曲。",
     "\"{0}\"만 재생하기를 그만뒀습니다. 다음부터는 추천 곡이 재생됩니다."),
    ("ScopeStarted", "「{0}」の曲だけを流します。", "Playing only songs by \"{0}\".", "只播放「{0}」的歌曲。",
     "\"{0}\"의 곡만 재생합니다."),
    ("ScopeNotFound", "「{0}」の曲が見つかりませんでした。", "No songs by \"{0}\" were found.",
     "找不到「{0}」的歌曲。", "\"{0}\"의 곡을 찾을 수 없었습니다."),
    ("RelatedNone", "関連する曲はありません", "No related songs", "沒有相關歌曲", "관련 곡이 없습니다"),
    ("RelatedHint", "曲を再生すると、似た曲がここに出ます", "Play a song to see similar songs here",
     "播放歌曲後,相似的歌曲會出現在這裡", "곡을 재생하면 비슷한 곡이 여기에 나옵니다"),
    ("QueueEmpty", "再生予定はありません(一覧の ＋ で追加)", "The queue is empty (add songs with ＋)",
     "待播清單是空的(用 ＋ 加入)", "재생 예정이 없습니다(목록의 ＋로 추가)"),
    ("PlaylistLoading", "保存してあるプレイリストを読み込み中です…", "Loading saved playlists…",
     "正在載入已儲存的歌單…", "저장된 재생목록을 불러오는 중…"),
    ("PlaylistEmpty", "まだありません。曲を再生予定に入れて「保存」を押すと、ここに残ります",
     "Nothing yet. Queue some songs and press \"Save\" to keep them here",
     "還沒有。將歌曲加入待播清單後按「儲存」,就會保留在這裡",
     "아직 없습니다. 곡을 재생 예정에 넣고 \"저장\"을 누르면 여기에 남습니다"),
    ("SearchNone", "「{0}」に合う曲はありません", "No songs match \"{0}\"", "沒有符合「{0}」的歌曲",
     "\"{0}\"에 맞는 곡이 없습니다"),
    ("NoSongs", "曲がまだ入っていません", "No songs yet", "還沒有歌曲", "아직 곡이 없습니다"),
    ("RangeZero", "0 件", "0", "0 項", "0개"),
    ("Range", "{0}〜{1} / {2} 件", "{0}–{1} / {2}", "{0}〜{1} / 共 {2} 項", "{0}~{1} / {2}개"),
    ("IndexNext", "次", "Next", "下首", "다음"),
    ("DeleteArmed", "消す", "Delete", "刪除", "삭제"),
    ("SongsCount", "{0} 曲", "{0} songs", "{0} 首", "{0}곡"),
    ("RailCount", "{0} 曲", "{0} ♪", "{0} 首", "{0}곡"),     # アーティストの列の曲数(枠が 72px と狭い)
    ("SongsMissing", "({0} 曲は見つかりません)", " ({0} not found)", "({0} 首找不到)", " ({0}곡 없음)"),
    ("SortNewest", "追加が新しい順", "Newest first", "最新加入", "최근 추가순"),
    ("SortOldest", "追加が古い順", "Oldest first", "最早加入", "오래된 추가순"),
    ("SortArtist", "アーティスト順", "By artist", "依歌手", "아티스트순"),

    # ── プレイリスト
    ("PlaylistNamePlaceholder", "名前(空なら自動で付けます)", "Name (automatic if empty)", "名稱(空白則自動命名)",
     "이름(비우면 자동)"),
    ("SaveNew", "新しいプレイリストとして保存", "Save as a new playlist", "儲存為新歌單", "새 재생목록으로 저장"),
    ("SaveOverwrite", "「{0}」に上書き保存", "Overwrite \"{0}\"", "覆寫「{0}」", "\"{0}\"에 덮어쓰기"),
    ("SaveAs", "「{0}」として保存", "Save as \"{0}\"", "儲存為「{0}」", "\"{0}\"(으)로 저장"),
    ("PlaylistNotReady", "保存してあるプレイリストを読み込み中です。少し待ってからもう一度押してください。",
     "Still loading saved playlists. Please wait a moment and press again.",
     "正在載入已儲存的歌單,請稍候再按一次。", "저장된 재생목록을 불러오는 중입니다. 잠시 후 다시 눌러 주세요."),
    ("PlNoneInCatalog", "「{0}」の曲はどれもカタログに見つかりません。",
     "None of the songs in \"{0}\" are in the catalog.", "「{0}」的歌曲都不在曲目中。",
     "\"{0}\"의 곡이 카탈로그에 하나도 없습니다."),
    ("PlCouldntPlay", "「{0}」を再生できませんでした。", "Couldn't play \"{0}\".", "無法播放「{0}」。",
     "\"{0}\"을(를) 재생할 수 없었습니다."),
    ("QueueFullOrDup", "再生予定がいっぱいか、もう全部入っています。", "The queue is full, or they're all already in it.",
     "待播清單已滿,或已全部加入。", "재생 예정이 가득 찼거나 이미 모두 들어 있습니다."),
    ("PlPlaying", "「{0}」を再生します({1} 曲)。", "Playing \"{0}\" ({1} songs).", "播放「{0}」({1} 首)。",
     "\"{0}\"을(를) 재생합니다({1}곡)."),
    ("PlQueued", "「{0}」の {1} 曲を再生予定に追加しました。", "Added {1} songs from \"{0}\" to the queue.",
     "已將「{0}」的 {1} 首加入待播清單。", "\"{0}\"의 {1}곡을 재생 예정에 추가했습니다."),
    ("PlSkipped", "{0} 曲は入りませんでした(再生予定の上限か、すでに入っています)。",
     " {0} songs weren't added (queue limit, or already queued).", "{0} 首未加入(已達上限或已在清單中)。",
     " {0}곡은 추가되지 않았습니다(재생 예정 한도 또는 이미 있음)."),
    ("PlMissing", "{0} 曲はカタログに見つかりません。", " {0} songs aren't in the catalog.", "{0} 首不在曲目中。",
     " {0}곡은 카탈로그에 없습니다."),
    ("PlConfirmDelete", "もう一度「消す」を押すと「{0}」を消します。", "Press \"Delete\" again to delete \"{0}\".",
     "再按一次「刪除」即可刪除「{0}」。", "\"삭제\"를 한 번 더 누르면 \"{0}\"을(를) 삭제합니다."),
    ("PlDeleted", "「{0}」を消しました。", "Deleted \"{0}\".", "已刪除「{0}」。", "\"{0}\"을(를) 삭제했습니다."),
    ("PlDeleteFailed", "「{0}」を消せませんでした。", "Couldn't delete \"{0}\".", "無法刪除「{0}」。",
     "\"{0}\"을(를) 삭제할 수 없었습니다."),
    ("PlSaved", "「{0}」を保存しました({1} 曲)。", "Saved \"{0}\" ({1} songs).", "已儲存「{0}」({1} 首)。",
     "\"{0}\"을(를) 저장했습니다({1}곡)."),
    ("PlOverwritten", "「{0}」に上書き保存しました({1} 曲)。", "Overwrote \"{0}\" ({1} songs).",
     "已覆寫「{0}」({1} 首)。", "\"{0}\"에 덮어쓰기 저장했습니다({1}곡)."),
    ("PlTruncated", "入るのは {0} 曲までなので、残りは入れていません。",
     " Only {0} songs fit, so the rest weren't saved.", "最多只能 {0} 首,其餘未儲存。",
     " 최대 {0}곡까지만 들어가서 나머지는 저장하지 않았습니다."),
    ("SaveNothing", "保存する曲がありません。曲を再生するか、再生予定に入れてから押してください。",
     "Nothing to save. Play a song or queue some songs first.", "沒有可儲存的歌曲。請先播放歌曲或加入待播清單。",
     "저장할 곡이 없습니다. 곡을 재생하거나 재생 예정에 넣은 뒤 눌러 주세요."),
    ("SaveFull", "プレイリストは {0} 本までです。どれかを消すか、同じ名前で上書きしてください。",
     "You can have up to {0} playlists. Delete one, or overwrite one with the same name.",
     "歌單最多 {0} 個。請刪除一個,或用相同名稱覆寫。",
     "재생목록은 {0}개까지입니다. 하나를 삭제하거나 같은 이름으로 덮어써 주세요."),
    ("SaveTooLarge", "保存できる量を超えます。曲を減らしてから保存してください。",
     "That's more than can be saved. Remove some songs and try again.", "超過可儲存的量。請減少歌曲後再儲存。",
     "저장할 수 있는 양을 넘습니다. 곡을 줄인 뒤 저장해 주세요."),
    ("SaveFailed", "保存できませんでした。", "Couldn't save.", "無法儲存。", "저장할 수 없었습니다."),

    # ── おすすめのカード
    ("ReasonSameArtist", "このアーティスト", "This artist", "這位歌手", "이 아티스트"),
    ("ReasonFavoriteArtist", "お気に入りに近い", "Close to your favorites", "接近你的最愛", "즐겨찾기와 비슷함"),
    ("ReasonSameGenre", "同じジャンル", "Same genre", "相同類型", "같은 장르"),
    ("ReasonSharedTag", "似た雰囲気", "Similar mood", "相似氛圍", "비슷한 분위기"),
    ("ReasonFavoriteGenre", "好きなジャンル", "A genre you like", "你喜歡的類型", "좋아하는 장르"),
    ("ReasonFresh", "まだ聴いていない", "Not heard yet", "還沒聽過", "아직 안 들음"),
    ("ReasonRelated", "この曲と一緒によく聴かれます", "Often played with this song", "常和這首一起聽",
     "이 곡과 자주 함께 들음"),
    ("ReasonPopular", "よく聴かれています", "Popular", "很多人聽", "많이 듣는 곡"),
    ("CardsNothing", "曲を再生すると、おすすめがここに出ます", "Play a song to see suggestions here",
     "播放歌曲後,推薦會出現在這裡", "곡을 재생하면 추천이 여기에 나옵니다"),
    ("CardsSmall", "曲がもっと増えると、おすすめが出るようになります", "Suggestions appear once there are more songs",
     "歌曲再多一些,就會出現推薦", "곡이 더 늘어나면 추천이 나옵니다"),
    ("CardsNoEngine", "おすすめの仕組みが見つかりませんでした", "The suggestion engine wasn't found",
     "找不到推薦功能", "추천 기능을 찾을 수 없었습니다"),
    ("CardsNone", "いまはおすすめが見つかりませんでした", "No suggestions right now", "目前沒有推薦",
     "지금은 추천이 없습니다"),
]


def check_table():
    names = set()
    for row in TABLE:
        assert len(row) == 5, row
        name = row[0]
        assert name not in names, "名前が重複: " + name
        names.add(name)
        ja = row[1]
        for text in row[2:]:
            assert text, name + " の訳が空"
            for mark in ("{0}", "{1}", "{2}"):
                assert (mark in ja) == (mark in text), name + " の差し込み " + mark + " が言語でそろっていない"


def cs(s):
    return '"' + s.replace("\\", "\\\\").replace('"', '\\"') + '"'


def gen_localizer():
    consts = "\n".join(f"        public const int K{row[0]} = {i};" for i, row in enumerate(TABLE))

    def arr(col):
        lines = []
        for row in TABLE:
            lines.append(f"            /* {row[0]} */ {cs(row[col])},")
        return "\n".join(lines)

    names = ", ".join(cs(n) for n in LANG_NAMES)
    return TEMPLATE.replace("@CONSTS@", consts).replace("@COUNT@", str(len(TABLE))) \
        .replace("@JA@", arr(1)).replace("@EN@", arr(2)).replace("@ZH@", arr(3)).replace("@KO@", arr(4)) \
        .replace("@NAMES@", names)


def gen_editor_table():
    rows = "\n".join(f"            /* {i} {row[0]} */ {cs(row[1])}," for i, row in enumerate(TABLE))
    return EDITOR_TEMPLATE.replace("@ROWS@", rows)


TEMPLATE = '''// ───────────────────────────────────────────────────────────────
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

@CONSTS@
        public const int KeyCount = @COUNT@;

        private string[] _ja =
        {
@JA@
        };

        private string[] _en =
        {
@EN@
        };

        private string[] _zh =
        {
@ZH@
        };

        private string[] _ko =
        {
@KO@
        };

        private string[] _names = { @NAMES@ };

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
'''

EDITOR_TEMPLATE = '''// ───────────────────────────────────────────────────────────────
//  このファイルは tools/i18n/panel_text.py が作ります。手で直さないでください。
// ───────────────────────────────────────────────────────────────
#if UNITY_EDITOR
namespace SmartMediaPlatform.World.EditorTools
{
    /// <summary>
    /// パネルを組み立てるときに、「この文字は言葉の表の何番か」を引く表(日本語だけ)。
    /// 番号は <c>UdonLocalizer.K…</c> と同じです。
    /// </summary>
    public static class PanelTextTable
    {
        public static readonly string[] Ja =
        {
@ROWS@
        };

        /// <summary>日本語の文の番号。無ければ -1(同じ文が 2 つあれば先のほう)。</summary>
        public static int KeyOf(string text)
        {
            if (text == null) return -1;
            for (int i = 0; i < Ja.Length; i++)
            {
                if (Ja[i] == text) return i;
            }
            return -1;
        }
    }
}
#endif
'''


def main():
    check_table()
    out1 = os.path.join(ROOT, "Assets", "SmartMediaPlatform", "World", "Udon", "UdonLocalizer.cs")
    out2 = os.path.join(ROOT, "Assets", "SmartMediaPlatform", "World", "Editor", "PanelTextTable.cs")
    with open(out1, "w", encoding="utf-8", newline="\n") as f:
        f.write(gen_localizer())
    with open(out2, "w", encoding="utf-8", newline="\n") as f:
        f.write(gen_editor_table())
    print(f"{len(TABLE)} 件の文を書き出しました。")


if __name__ == "__main__":
    main()
