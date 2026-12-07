// 拡張機能が持つカタログ 1 冊ぶんの中身と、その書き換え。chrome.* には触らない(テストで動かすため)。

export const FORMAT = "smp-browser-catalog";
export const FORMAT_VERSION = 1;
export const DEFAULT_NAME = "BrowserCatalog";

// TrackFadeModel.MinimumTrackSeconds と同じ。これより手前の「曲の終わり」は押し間違いとみなす。
export const MIN_SONG_END_SECONDS = 20;

export function emptyCatalog() {
  return { format: FORMAT, version: FORMAT_VERSION, name: DEFAULT_NAME, guids: {}, items: [] };
}

export function findItem(catalog, id) {
  return catalog.items.find((item) => item.id === id) || null;
}

export function upsertItem(catalog, fields, nowIso) {
  let item = findItem(catalog, fields.id);
  if (!item) {
    item = {
      id: fields.id,
      title: "",
      artist: "",
      genre: "",
      durationSeconds: 0,
      songEndSeconds: null,
      videoSecondsAtMark: null,
      addedAt: nowIso,
      markedAt: "",
    };
    catalog.items.push(item);
  }

  for (const key of ["title", "artist", "genre"]) {
    if (typeof fields[key] === "string") item[key] = fields[key].trim();
  }
  if (Number.isFinite(fields.durationSeconds) && fields.durationSeconds > 0) {
    item.durationSeconds = Math.round(fields.durationSeconds);
  }
  return item;
}

export function removeItem(catalog, id) {
  const before = catalog.items.length;
  catalog.items = catalog.items.filter((item) => item.id !== id);
  return catalog.items.length !== before;
}

// 曲の終わりの位置を検める。問題なければ空文字、あれば理由。
export function checkSongEnd(seconds, videoSeconds) {
  if (!Number.isFinite(seconds)) return "再生位置が読めませんでした。";
  if (seconds < MIN_SONG_END_SECONDS) {
    return MIN_SONG_END_SECONDS + " 秒より前は「曲の終わり」にできません(押し間違いの可能性)。";
  }
  if (Number.isFinite(videoSeconds) && videoSeconds > 0 && seconds > videoSeconds) {
    return "動画の長さより後ろになっています。";
  }
  return "";
}

export function setSongEnd(catalog, id, seconds, videoSeconds, nowIso) {
  const item = findItem(catalog, id);
  if (!item) return "この動画はまだリストにありません。";

  const rounded = Math.round(seconds * 10) / 10;
  const problem = checkSongEnd(rounded, videoSeconds);
  if (problem) return problem;

  item.songEndSeconds = rounded;
  item.videoSecondsAtMark = Number.isFinite(videoSeconds) && videoSeconds > 0
    ? Math.round(videoSeconds * 10) / 10
    : null;
  item.markedAt = nowIso;
  return "";
}

export function clearSongEnd(catalog, id) {
  const item = findItem(catalog, id);
  if (!item) return;
  item.songEndSeconds = null;
  item.videoSecondsAtMark = null;
  item.markedAt = "";
}

// Unity のファイル名にそのまま使うので、Windows で使えない文字と先頭の点を弾く。
export function checkCatalogName(name) {
  if (!name || !name.trim()) return "名前が空です。";
  if (name !== name.trim()) return "名前の前後に空白があります。";
  if (name.length > 64) return "名前が長すぎます(64 文字まで)。";
  if (/[\\/:*?"<>|]/.test(name)) return "名前に \\ / : * ? \" < > | は使えません。";
  if (name.startsWith(".")) return "名前を点で始めることはできません。";
  return "";
}

// .asset.meta の guid は名前ごとに 1 度だけ作って覚える。
// 書き出し直すたびに変わると、シーンからの参照が外れるため。
export function guidFor(catalog, name, randomHex) {
  if (!catalog.guids[name]) catalog.guids[name] = randomHex();
  return catalog.guids[name];
}

export function formatSeconds(seconds) {
  if (!Number.isFinite(seconds)) return "-";
  const minutes = Math.floor(seconds / 60);
  const rest = seconds - minutes * 60;
  const whole = Math.floor(rest);
  const tenth = Math.round((rest - whole) * 10);
  if (tenth === 10) return formatSeconds(Math.floor(seconds) + 1);
  return minutes + ":" + String(whole).padStart(2, "0") + (tenth ? "." + tenth : "");
}

// 予備の書き出し(.browser.json)を読み戻す。壊れた行は捨て、読めた分だけ返す。
export function parseBackup(text) {
  let data;
  try {
    data = JSON.parse(text);
  } catch {
    return { catalog: null, error: "JSON として読めませんでした。" };
  }
  if (!data || data.format !== FORMAT || !Array.isArray(data.items)) {
    return { catalog: null, error: "この拡張機能が書き出したファイルではありません。" };
  }

  const catalog = emptyCatalog();
  if (typeof data.name === "string" && !checkCatalogName(data.name)) catalog.name = data.name;
  if (data.guids && typeof data.guids === "object") {
    for (const [name, guid] of Object.entries(data.guids)) {
      if (/^[0-9a-f]{32}$/.test(guid)) catalog.guids[name] = guid;
    }
  }

  let skipped = 0;
  for (const raw of data.items) {
    if (!raw || typeof raw.id !== "string" || !/^[A-Za-z0-9_-]{11}$/.test(raw.id) || findItem(catalog, raw.id)) {
      skipped++;
      continue;
    }
    const item = upsertItem(catalog, {
      id: raw.id,
      title: str(raw.title),
      artist: str(raw.artist),
      genre: str(raw.genre),
      durationSeconds: raw.durationSeconds,
    }, str(raw.addedAt));
    if (Number.isFinite(raw.songEndSeconds) && !checkSongEnd(raw.songEndSeconds, raw.videoSecondsAtMark)) {
      item.songEndSeconds = raw.songEndSeconds;
      item.videoSecondsAtMark = Number.isFinite(raw.videoSecondsAtMark) ? raw.videoSecondsAtMark : null;
      item.markedAt = str(raw.markedAt);
    }
  }
  return { catalog, error: "", skipped };
}

function str(value) {
  return typeof value === "string" ? value : "";
}
