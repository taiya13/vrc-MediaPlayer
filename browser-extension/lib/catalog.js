// 拡張機能が持つカタログ 1 冊ぶんの中身と、その書き換え。chrome.* には触らない(テストで動かすため)。
//
// 1 曲は Unity の MediaCatalogAsset.Entry と 1 対 1。id はカタログの ID(Unity のプレイリストが覚える番号)で、
// YouTube の動画 ID(videoId)とは別に持つ。Unity から読み込んだ曲は ID もタグも変えずに書き戻すため。

import { watchUrl } from "./youtube.js";

export const FORMAT = "smp-browser-catalog";
export const FORMAT_VERSION = 2;
export const DEFAULT_NAME = "BrowserCatalog";

// MediaType.Video。ブラウザで足した曲はこれ。
export const TYPE_VIDEO = 2;

// TrackFadeModel.MinimumTrackSeconds と同じ。これより手前の「曲の終わり」は押し間違いとみなす。
export const MIN_SONG_END_SECONDS = 20;

const VIDEO_ID = /^[A-Za-z0-9_-]{11}$/;

export function emptyCatalog() {
  return { format: FORMAT, version: FORMAT_VERSION, name: DEFAULT_NAME, guids: {}, synced: {}, items: [] };
}

export function newItem(id, videoId, nowIso) {
  return {
    id,
    videoId,
    url: "",
    type: TYPE_VIDEO,
    tags: [],
    relatedIds: [],
    title: "",
    artist: "",
    genre: "",
    durationSeconds: 0,
    songEndSeconds: null,
    videoSecondsAtMark: null,
    addedAt: nowIso,
    markedAt: "",
  };
}

export function findItem(catalog, id) {
  return catalog.items.find((item) => item.id === id) || null;
}

export function findByVideo(catalog, videoId) {
  return videoId ? catalog.items.find((item) => item.videoId === videoId) || null : null;
}

// 編集できる欄だけを書き換える。空文字は「空にする」、undefined は「触らない」。
export function applyFields(item, fields) {
  for (const key of ["title", "artist", "genre"]) {
    if (typeof fields[key] === "string") item[key] = fields[key].trim();
  }
  if (Number.isFinite(fields.durationSeconds) && fields.durationSeconds > 0) {
    item.durationSeconds = Math.round(fields.durationSeconds);
  }
  return item;
}

// 見ている動画を入れる。同じ動画がもうあれば(Unity から読み込んだ曲も含めて)それを直す。
export function addVideo(catalog, videoId, fields, nowIso) {
  let item = findByVideo(catalog, videoId);
  if (!item) {
    let id = videoId;
    for (let n = 2; findItem(catalog, id); n++) id = videoId + "-" + n;
    item = newItem(id, videoId, nowIso);
    catalog.items.push(item);
  }
  return applyFields(item, fields);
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

// 曲の終わりを別のカタログから引き継ぐ(読み込み直しても、記録した位置が消えないように)。
// ID が同じ曲を先に、無ければ同じ動画を探す。
export function carrySongEnds(target, ...sources) {
  for (const item of target.items) {
    if (item.songEndSeconds !== null) continue;
    for (const source of sources) {
      const from = source.find((other) => other.id === item.id && other.songEndSeconds !== null)
        || source.find((other) => item.videoId && other.videoId === item.videoId && other.songEndSeconds !== null);
      if (!from) continue;
      item.songEndSeconds = from.songEndSeconds;
      item.videoSecondsAtMark = from.videoSecondsAtMark;
      item.markedAt = from.markedAt;
      break;
    }
  }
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

// 保存してあった中身・予備のファイルを、いまの形にそろえる。
// 古い形(version 1、id が動画 ID だった)もここで読み替える。壊れた行は捨て、読めた分だけ返す。
export function normalizeCatalog(data) {
  if (!data || typeof data !== "object" || !Array.isArray(data.items)) {
    return { catalog: null, skipped: 0 };
  }

  const catalog = emptyCatalog();
  if (typeof data.name === "string" && !checkCatalogName(data.name)) catalog.name = data.name;
  for (const [name, guid] of Object.entries(objectOr(data.guids))) {
    if (typeof guid === "string" && /^[0-9a-f]{32}$/.test(guid)) catalog.guids[name] = guid;
  }
  for (const [name, signature] of Object.entries(objectOr(data.synced))) {
    if (typeof signature === "string") catalog.synced[name] = signature;
  }

  let skipped = 0;
  for (const raw of data.items) {
    if (!raw || typeof raw.id !== "string" || !raw.id.trim() || findItem(catalog, raw.id)) {
      skipped++;
      continue;
    }

    const videoId = raw.videoId === undefined
      ? (VIDEO_ID.test(raw.id) ? raw.id : "")
      : (typeof raw.videoId === "string" && VIDEO_ID.test(raw.videoId) ? raw.videoId : "");

    const item = newItem(raw.id, videoId, str(raw.addedAt));
    item.url = str(raw.url);
    item.type = Number.isInteger(raw.type) ? raw.type : TYPE_VIDEO;
    item.tags = strings(raw.tags);
    item.relatedIds = strings(raw.relatedIds);
    applyFields(item, { title: str(raw.title), artist: str(raw.artist), genre: str(raw.genre), durationSeconds: raw.durationSeconds });

    if (Number.isFinite(raw.songEndSeconds) && !checkSongEnd(raw.songEndSeconds, raw.videoSecondsAtMark)) {
      item.songEndSeconds = raw.songEndSeconds;
      item.videoSecondsAtMark = Number.isFinite(raw.videoSecondsAtMark) ? raw.videoSecondsAtMark : null;
      item.markedAt = str(raw.markedAt);
    }
    catalog.items.push(item);
  }
  return { catalog, skipped };
}

// 予備の書き出し(.browser.json)を読み戻す。
export function parseBackup(text) {
  let data;
  try {
    data = JSON.parse(text);
  } catch {
    return { catalog: null, error: "JSON として読めませんでした。" };
  }
  if (!data || data.format !== FORMAT) {
    return { catalog: null, error: "この拡張機能が書き出したファイルではありません。" };
  }
  const { catalog, skipped } = normalizeCatalog(data);
  return catalog ? { catalog, error: "", skipped } : { catalog: null, error: "中身が読めませんでした。" };
}

// 曲の URL。Unity から読み込んだ曲は元の URL をそのまま使う(書き戻しても変わらないように)。
export function itemUrl(item) {
  return item.url || (item.videoId ? watchUrl(item.videoId) : "");
}

function str(value) {
  return typeof value === "string" ? value : "";
}

function strings(values) {
  return Array.isArray(values) ? values.filter((value) => typeof value === "string") : [];
}

function objectOr(value) {
  return value && typeof value === "object" ? value : {};
}
