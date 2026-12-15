# 実行中に入る文字の「長いほう」を入れて、枠に収まるか見る
from analyze import load, mark_self
from analyze2 import text_width
import re

SAMPLES = [
    (r"/Browser/Tab0/Label$", "曲  1043"),
    (r"/Browser/Tab1/Label$", "おすすめ"),
    (r"/Browser/Tab2/Label$", "お気に入り  128"),
    (r"/Browser/Tab3/Label$", "プレイリスト  20"),
    (r"/Browser/Tab4/Label$", "履歴  100"),
    (r"/Browser/Tab5/Label$", "再生予定  64"),
    # プレイリスト(Phase8-3)。名前は 24 文字まで。保存ボタンは縮めて収める(14px まで)。
    (r"/SaveBar/Save/Label$", "「" + "あ" * 24 + "」に上書き保存"),
    (r"/Page3/Row0/Content/Hit/Duration$", "10:23:45"),
    (r"/Page3/Row0/Content/Favorite/Label$", "消す"),
    (r"/Transport/PlayPause/Label$", "‖  一時停止"),
    (r"/Volume/VolumeText$", "音量 100%"),
    (r"/NowPlaying/Time$", "12:34 / 58:07"),
    (r"/NowPlaying/State$", "‖ 一時停止"),
    (r"/NowPlaying/Remaining$", "残り 45:33"),
    (r"/NowPlayingBand/Status$", "夜に駆ける を 再生予定に追加しました。"),
    (r"/NowPlayingBand/SyncOwner$", "操作中: たいや"),
    (r"/NowPlaying/GenreChip/Genre$", "アニメ"),
    (r"/Range$", "1〜6 / 1043 件"),
    (r"/ArtistRail/Row0/HeaderBand/Channel$", "Official髭男dism"),
    (r"/ArtistRail/Row1/HeaderBand/Channel$", "YOASOBI"),
    (r"/ArtistRail/Row0/HeaderBand/Count$", "1043 曲"),
    (r"/Songs/Row0/Content/Hit/Index$", "1043"),
    (r"/Songs/Row0/Content/Hit/Duration$", "12:34"),
    (r"/Sort/Label$", "追加が新しい順"),
]
FITTED = ("Title", "Artist", "Channel", "Sub")   # FittedLabel は小さくして収める

# ── 言語ごとの文(2026-12-15)。表(tools/i18n/panel_text.py)から引いて、4 言語とも入るかを見る。
#    (場所, 表の名前, 差し込み)。差し込みは長めの値にする。
I18N_SAMPLES = [
    (r"/Browser/Tab0/Label$", "TabSongs", "  1043"),
    (r"/Browser/Tab1/Label$", "TabRelated", ""),
    (r"/Browser/Tab2/Label$", "TabFavorite", "  128"),
    (r"/Browser/Tab3/Label$", "TabPlaylist", "  20"),
    (r"/Browser/Tab4/Label$", "TabHistory", "  100"),
    (r"/Browser/Tab5/Label$", "TabQueue", "  64"),
    (r"/SaveBar/Save/Label$", "SaveOverwrite", ("あ" * 24,)),
    (r"/SaveBar/Save/Label$", "SaveNew", ()),
    (r"/Page3/Row0/Content/Favorite/Label$", "DeleteArmed", ()),
    (r"/Transport/PlayPause/Label$", "PauseLabel", ()),
    (r"/Transport/PlayPause/Label$", "PlayLabel", ()),
    (r"/Volume/VolumeText$", "Volume", ("100%",)),
    (r"/NowPlaying/State$", "Paused", ()),
    (r"/NowPlaying/State$", "PlayError", ()),
    (r"/NowPlaying/State$", "FallbackState", ()),
    (r"/NowPlaying/State$", "Loading", ()),
    (r"/NowPlaying/Remaining$", "Remaining", ("45:33",)),
    (r"/NowPlayingBand/SyncOwner$", "SyncOther", ("たいや",)),
    (r"/Range$", "Range", ("1", "6", "1043")),
    (r"/ArtistRail/Row0/HeaderBand/Count$", "RailCount", ("1043",)),
    (r"/Sort/Label$", "SortOldest", ()),
    (r"/Sort/Label$", "SortNewest", ()),
    (r"/Sort/Label$", "SortArtist", ()),
    (r"/MoreSheet/Repeat/Label$", "RepeatQueue", ()),
    (r"/MoreSheet/Repeat/Label$", "RepeatOne", ()),
    (r"/MoreSheet/Sleep/Label$", "SleepTrack", ()),
    (r"/MoreSheet/Sleep/Label$", "SleepLeft", ("90",)),
    (r"/MoreSheet/Access/Label$", "AccessOwner", ()),
    (r"/MoreSheet/Access/Label$", "AccessMaster", ()),
    (r"/MoreSheet/UrlStatus$", "UrlQueued", ("8",)),
    (r"/MoreSheet/UrlStatus$", "UrlFull", ("8",)),
    (r"/NowPlayingBand/Status$", "DoneTitled", ("@ActAddQueue", "夜に駆ける")),
    (r"/NowPlayingBand/Status$", "FailTitled", ("@ActRemoveQueue", "夜に駆ける")),
    (r"/NowPlayingBand/Status$", "DenyOwner", ()),
    (r"/NowPlaying/Kicker$", "ArtistOnlyKicker", ("Official髭男dism",)),
    (r"/Songs/ArtistScope/Label$", "ScopeStopButton", ("Official髭男dism",)),
    (r"/Songs/ArtistScope/Label$", "ScopeStartButton", ("Official髭男dism",)),
]
FITTED_I18N = ("Status",)   # 状態の行も FittedLabel(13px まで縮む)


def _table():
    import os, sys
    here = os.path.dirname(os.path.abspath(__file__))
    sys.path.insert(0, os.path.join(here, "..", "..", "i18n"))
    import panel_text
    return panel_text.TABLE, panel_text.LANG_NAMES


def _fill(text, args, by_name=None, lang=0):
    if isinstance(args, str):
        return text + args
    for i, a in enumerate(args):
        if a.startswith("@") and by_name is not None:
            a = by_name[a[1:]][lang]        # 「@名前」はその言語の文を差し込む
        text = text.replace("{" + str(i) + "}", a)
    return text


def check_i18n():
    """4 言語とも、文字が枠に入るか。組み立てた文字(表にあるもの)と、実行中に入る文字の両方を見る。"""
    table, names = _table()
    by_name = {row[0]: row for row in table}
    by_ja = {}
    for row in table:
        by_ja.setdefault(row[1], row)
    problems = []
    for kind in ("wall", "remote"):
        nodes, W, H = load(kind)
        for n in nodes:
            if "fontSize" not in n: continue
            have = n["R"] - n["L"]
            name = n["p"].rsplit("/", 1)[-1]
            size = 13 if name in FITTED or name in FITTED_I18N else n["fontSize"]
            if re.search(r"/SaveBar/Save/Label$", n["p"]): size = 14
            if re.search(r"/Page3/Row\d+/Content/Favorite/Label$", n["p"]): size = 16
            checks = []
            row = by_ja.get(n.get("text", ""))
            if row is not None:
                checks.append((row, ()))
            for pat, key, args in I18N_SAMPLES:
                if re.search(pat, n["p"]):
                    checks.append((by_name[key], args))
            for row, args in checks:
                for lang in range(1, 5):
                    s = _fill(row[lang], args, by_name, lang)
                    if text_width(s, size) > have:
                        problems.append(f"[{names[lang - 1]} が枠に入らない] {kind} {n['p']} 「{s}」 "
                                        f"必要≈{text_width(s, size):.0f}px / 枠 {have:.0f}px")
    return problems


def check():
    """入り切らないもの(縮めても入らないもの)だけを返す。"""
    problems = check_i18n()
    for kind in ("wall", "remote"):
        nodes, W, H = load(kind)
        for n in nodes:
            for pat, s in SAMPLES:
                if not (re.search(pat, n["p"]) and "fontSize" in n): continue
                have = n["R"] - n["L"]
                name = n["p"].rsplit("/", 1)[-1]
                size = 13 if name in FITTED else n["fontSize"]
                if re.search(r"/SaveBar/Save/Label$", n["p"]): size = 14      # 縮めて 14px まで
                if re.search(r"/Page3/Row\d+/Content/Favorite/Label$", n["p"]): size = 16
                if text_width(s, size) > have:
                    problems.append(f"[文字が枠に入らない] {kind} {n['p']} 「{s}」 "
                                    f"必要≈{text_width(s, size):.0f}px / 枠 {have:.0f}px")
    return problems


if __name__ == "__main__":
    for line in check(): print(line)
