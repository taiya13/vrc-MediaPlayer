// Unity の Assets フォルダに置くカタログ一式の読み書き。
// 中身は Catalog Builder(CatalogDraftIO / CatalogSidecarIO)が保存するものと同じ形にそろえる。

import { carrySongEnds, emptyCatalog, FORMAT, FORMAT_VERSION, itemUrl, newItem } from "./catalog.js";
import { FAILSAFE_SCHEMA, load, Type } from "./vendor/js-yaml.mjs";
import { parseVideoId } from "./youtube.js";

// リポジトリの Assets/SmartMediaPlatform/Catalog/Assets/MediaCatalogAsset.cs.meta の guid。
// Assets へ直接書くときはプロジェクトの .meta から読んだ値を使い、これは zip で出すときだけ使う。
export const MEDIA_CATALOG_SCRIPT_GUID = "8aee977d67e2326766e0f567025a3072";

// CatalogDraftIO.DefaultFolder と同じ。更新(フォルダ入れ替え)で消えない側。
export const CATALOG_FOLDER = "SmartMediaPlatform_Data/Catalogs";

export const SOURCE_NAME = "ブラウザ拡張";

export function catalogFileNames(name) {
  return {
    asset: name + ".asset",
    meta: name + ".asset.meta",
    sidecar: name + ".builder.json",
    backup: name + ".browser.json",
  };
}

// ───────── MediaCatalogAsset.Entry の形 ─────────

// 読んだものも書くものも、この形にそろえてから比べる(書式の違いで「変わった」と取り違えないように)。
export function normalizeEntry(raw) {
  const text = (value) => (value === null || value === undefined ? "" : String(value));
  const list = (value) => (Array.isArray(value) ? value.map(text) : []);
  const int = (value, fallback) => {
    const parsed = Number.parseInt(text(value), 10);
    return Number.isFinite(parsed) ? parsed : fallback;
  };
  return {
    Id: text(raw.Id),
    Title: text(raw.Title),
    Artist: text(raw.Artist),
    Type: int(raw.Type, 0),
    Genre: text(raw.Genre),
    Tags: list(raw.Tags),
    Url: text(raw.Url),
    DurationSeconds: int(raw.DurationSeconds, 0),
    RelatedIds: list(raw.RelatedIds),
  };
}

export function toEntries(catalog) {
  return catalog.items.map((item) => normalizeEntry({
    Id: item.id,
    // MediaItem は見出し必須。空なら ID で代用する(MediaCatalogAsset.LoadItems と同じ)。
    Title: item.title || item.id,
    Artist: item.artist,
    Type: item.type,
    Genre: item.genre,
    Tags: item.tags,
    Url: itemUrl(item),
    DurationSeconds: Math.max(0, Math.round(item.durationSeconds || 0)),
    RelatedIds: item.relatedIds,
  }));
}

export function entriesSignature(entries) {
  return JSON.stringify(entries);
}

// ───────── 書く ─────────

// 書き出す 4 つのファイル。path は Assets フォルダからの相対。
// existingSidecar(Unity 側の .builder.json の中身)を渡すと、購読や API の原本を消さずに残す。
export function buildCatalogFiles(catalog, guid, generatedAt, scriptGuid = MEDIA_CATALOG_SCRIPT_GUID, existingSidecar = "") {
  const names = catalogFileNames(catalog.name);
  const at = (file) => CATALOG_FOLDER + "/" + file;

  return [
    { path: at(names.asset), content: buildAssetYaml(catalog, generatedAt, scriptGuid) },
    { path: at(names.meta), content: buildAssetMeta(guid) },
    { path: at(names.sidecar), content: buildSidecarJson(catalog, existingSidecar) },
    { path: at(names.backup), content: buildBackupJson(catalog) },
  ];
}

export function buildAssetYaml(catalog, generatedAt, scriptGuid = MEDIA_CATALOG_SCRIPT_GUID) {
  const lines = [
    "%YAML 1.1",
    "%TAG !u! tag:unity3d.com,2011:",
    "--- !u!114 &11400000",
    "MonoBehaviour:",
    "  m_ObjectHideFlags: 0",
    "  m_CorrespondingSourceObject: {fileID: 0}",
    "  m_PrefabInstance: {fileID: 0}",
    "  m_PrefabAsset: {fileID: 0}",
    "  m_GameObject: {fileID: 0}",
    "  m_Enabled: 1",
    "  m_EditorHideFlags: 0",
    "  m_Script: {fileID: 11500000, guid: " + scriptGuid + ", type: 3}",
    // Unity はファイル名と m_Name が食い違うと警告を出すので、そろえる。
    "  m_Name: " + yamlString(catalog.name),
    "  m_EditorClassIdentifier: ",
  ];

  const entries = toEntries(catalog);
  if (entries.length === 0) {
    lines.push("  _entries: []");
  } else {
    lines.push("  _entries:");
    for (const entry of entries) {
      lines.push(
        "  - Id: " + yamlString(entry.Id),
        "    Title: " + yamlString(entry.Title),
        "    Artist: " + yamlString(entry.Artist),
        "    Type: " + entry.Type,
        "    Genre: " + yamlString(entry.Genre),
        ...yamlList("    ", "Tags", entry.Tags),
        "    Url: " + yamlString(entry.Url),
        "    DurationSeconds: " + entry.DurationSeconds,
        ...yamlList("    ", "RelatedIds", entry.RelatedIds),
      );
    }
  }

  lines.push(
    "  _sourceDescription: " + yamlString(SOURCE_NAME),
    "  _generatedAt: " + yamlString(generatedAt),
  );
  return lines.join("\n") + "\n";
}

function yamlList(indent, key, values) {
  if (values.length === 0) return [indent + key + ": []"];
  return [indent + key + ":", ...values.map((value) => indent + "- " + yamlString(value))];
}

export function buildAssetMeta(guid) {
  return [
    "fileFormatVersion: 2",
    "guid: " + guid,
    "NativeFormatImporter:",
    "  externalObjects: {}",
    "  mainObjectFileID: 11400000",
    "  userData: ",
    "  assetBundleName: ",
    "  assetBundleVariant: ",
  ].join("\n") + "\n";
}

// CatalogSidecar(JsonUtility)の形。Unity 側の覚え書きがあれば、購読と既存の曲の分(出どころ・
// API の原本と取得日時)はそのまま残し、ブラウザで足した曲だけ「ブラウザ拡張」として足す。
// API の原本は拡張機能の中には持たず、書き出す瞬間に Unity 側のファイルから写すだけ。
export function buildSidecarJson(catalog, existingSidecar = "") {
  const existing = parseSidecar(existingSidecar);
  const sidecar = {
    Version: 1,
    Subscriptions: existing.Subscriptions,
    Items: catalog.items.map((item) => existing.Items.find((meta) => meta && meta.Id === item.id) || {
      Id: item.id,
      Source: SOURCE_NAME,
      ThumbnailPath: "",
      PublishedAt: "",
      ApiTitle: "",
      ApiChannel: "",
      ApiTags: [],
      ApiFetchedAtUtc: "",
    }),
  };
  return JSON.stringify(sidecar, null, 4) + "\n";
}

function parseSidecar(text) {
  try {
    const data = text ? JSON.parse(text) : null;
    return {
      Subscriptions: data && Array.isArray(data.Subscriptions) ? data.Subscriptions : [],
      Items: data && Array.isArray(data.Items) ? data.Items : [],
    };
  } catch {
    return { Subscriptions: [], Items: [] };
  }
}

// 拡張機能の全データ。曲の終わりの位置は、再生側が読めるようになるまでここにだけ残る。
// 拡張機能の「予備から戻す」でそのまま読み戻せる。
export function buildBackupJson(catalog) {
  const data = {
    format: FORMAT,
    version: FORMAT_VERSION,
    name: catalog.name,
    guids: catalog.guids,
    items: catalog.items,
  };
  return JSON.stringify(data, null, 2) + "\n";
}

// YAML の二重引用符つき文字列。表示できる文字はそのまま UTF-8 で書き、
// 引用符・バックスラッシュ・制御文字だけを逃がす。
export function yamlString(value) {
  let out = '"';
  for (const ch of String(value ?? "")) {
    const code = ch.codePointAt(0);
    if (ch === '"') out += '\\"';
    else if (ch === "\\") out += "\\\\";
    else if (ch === "\n") out += "\\n";
    else if (ch === "\t") out += "\\t";
    else if (ch === "\r") out += "\\r";
    else if (code < 0x20 || (code >= 0x7f && code <= 0x9f) || code === 0x2028 || code === 0x2029 || code === 0xfeff) {
      out += "\\u" + code.toString(16).padStart(4, "0");
    } else out += ch;
  }
  return out + '"';
}

export function randomGuid() {
  const bytes = new Uint8Array(16);
  crypto.getRandomValues(bytes);
  return Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join("");
}

export function localTimestamp(date) {
  const pad = (n) => String(n).padStart(2, "0");
  return date.getFullYear() + "-" + pad(date.getMonth() + 1) + "-" + pad(date.getDate())
    + " " + pad(date.getHours()) + ":" + pad(date.getMinutes()) + ":" + pad(date.getSeconds());
}

// ───────── 読む ─────────

// Unity の !u!114 などの型の印は、ただの対応表として読む。
// 値はすべて文字列のまま読む(FAILSAFE)。ID の "0012" が 12 に、"1e10" が数に化けないように。
const UNITY_TAG = new Type("tag:unity3d.com,2011:", { kind: "mapping", multi: true, construct: (data) => data || {} });
const UNITY_SCHEMA = FAILSAFE_SCHEMA.extend([UNITY_TAG]);

// MediaCatalogAsset の .asset を読む。{ entries, error }。
export function parseCatalogAsset(text) {
  let root;
  try {
    root = load(text, { schema: UNITY_SCHEMA });
  } catch (error) {
    return { entries: null, error: "カタログのファイルを読めませんでした: " + String(error.message || error).split("\n")[0] };
  }

  const body = root && root.MonoBehaviour;
  if (!body || !("_entries" in body)) {
    return { entries: null, error: "Smart Media Platform のカタログではありません。" };
  }
  const raw = Array.isArray(body._entries) ? body._entries : [];
  return { entries: raw.filter((entry) => entry && typeof entry === "object").map(normalizeEntry), error: "" };
}

// 読み込んだ中身から、拡張機能のカタログを作る。曲の終わりは予備(.browser.json)と、
// いま拡張機能が持っている分から引き継ぐ。ID が重なった行は、Unity も読まないので捨てる。
export function catalogFromEntries(name, entries, { guid = "", carryFrom = [] } = {}) {
  const catalog = emptyCatalog();
  catalog.name = name;
  if (guid) catalog.guids[name] = guid;

  let duplicates = 0;
  for (const entry of entries) {
    if (!entry.Id.trim() || catalog.items.some((item) => item.id === entry.Id)) {
      duplicates++;
      continue;
    }
    const item = newItem(entry.Id, parseVideoId(entry.Url), "");
    item.title = entry.Title;
    item.artist = entry.Artist;
    item.genre = entry.Genre;
    item.type = entry.Type;
    item.tags = entry.Tags;
    item.relatedIds = entry.RelatedIds;
    item.url = entry.Url;
    item.durationSeconds = entry.DurationSeconds;
    catalog.items.push(item);
  }

  carrySongEnds(catalog, ...carryFrom);
  catalog.synced[name] = entriesSignature(entries);
  return { catalog, duplicates, notYouTube: catalog.items.filter((item) => !item.videoId).length };
}
