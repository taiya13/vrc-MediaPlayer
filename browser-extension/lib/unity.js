// Unity の Assets フォルダへそのまま置けるカタログ一式を作る。
// 中身は Catalog Builder(CatalogDraftIO / CatalogSidecarIO)が保存するものと同じ形にそろえる。

import { FORMAT, FORMAT_VERSION } from "./catalog.js";
import { watchUrl } from "./youtube.js";

// リポジトリの Assets/SmartMediaPlatform/Catalog/Assets/MediaCatalogAsset.cs.meta の guid。
// Assets へ直接書くときはプロジェクトの .meta から読んだ値を使い、これは zip で出すときだけ使う。
export const MEDIA_CATALOG_SCRIPT_GUID = "8aee977d67e2326766e0f567025a3072";

// CatalogDraftIO.DefaultFolder と同じ。更新(フォルダ入れ替え)で消えない側。
export const CATALOG_FOLDER = "SmartMediaPlatform_Data/Catalogs";

export const SOURCE_NAME = "ブラウザ拡張";

const MEDIA_TYPE_VIDEO = 2;

export function catalogFileNames(name) {
  return {
    asset: name + ".asset",
    meta: name + ".asset.meta",
    sidecar: name + ".builder.json",
    backup: name + ".browser.json",
  };
}

// 書き出す 4 つのファイル。path は Assets フォルダからの相対。
export function buildCatalogFiles(catalog, guid, generatedAt, scriptGuid = MEDIA_CATALOG_SCRIPT_GUID) {
  const names = catalogFileNames(catalog.name);
  const at = (file) => CATALOG_FOLDER + "/" + file;

  return [
    { path: at(names.asset), content: buildAssetYaml(catalog, generatedAt, scriptGuid) },
    { path: at(names.meta), content: buildAssetMeta(guid) },
    { path: at(names.sidecar), content: buildSidecarJson(catalog) },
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

  if (catalog.items.length === 0) {
    lines.push("  _entries: []");
  } else {
    lines.push("  _entries:");
    for (const item of catalog.items) {
      lines.push(
        "  - Id: " + yamlString(item.id),
        // MediaItem は見出し必須。空なら ID で代用する(MediaCatalogAsset.LoadItems と同じ)。
        "    Title: " + yamlString(item.title || item.id),
        "    Artist: " + yamlString(item.artist),
        "    Type: " + MEDIA_TYPE_VIDEO,
        "    Genre: " + yamlString(item.genre),
        "    Tags: []",
        "    Url: " + yamlString(watchUrl(item.id)),
        "    DurationSeconds: " + (Number.isFinite(item.durationSeconds) ? Math.max(0, Math.round(item.durationSeconds)) : 0),
        "    RelatedIds: []",
      );
    }
  }

  lines.push(
    "  _sourceDescription: " + yamlString(SOURCE_NAME),
    "  _generatedAt: " + yamlString(generatedAt),
  );
  return lines.join("\n") + "\n";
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

// CatalogSidecar(JsonUtility)の形。出どころを残すと、Catalog Builder で
// 「どこから来た曲か」が分かり、手入力の曲と見分けられる。
export function buildSidecarJson(catalog) {
  const sidecar = {
    Version: 1,
    Subscriptions: [],
    Items: catalog.items.map((item) => ({
      Id: item.id,
      Source: SOURCE_NAME,
      ThumbnailPath: "",
      PublishedAt: "",
      ApiTitle: "",
      ApiChannel: "",
      ApiTags: [],
      ApiFetchedAtUtc: "",
    })),
  };
  return JSON.stringify(sidecar, null, 4) + "\n";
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
