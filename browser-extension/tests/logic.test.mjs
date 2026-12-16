import assert from "node:assert/strict";
import { test } from "node:test";

import {
  addVideo, checkCatalogName, checkSongEnd, clearSongEnd, emptyCatalog, findByVideo, findItem, formatSeconds,
  guidFor, newItem, normalizeCatalog, parseBackup, removeItem, setSongEnd,
} from "../lib/catalog.js";
import {
  buildAssetMeta, buildAssetYaml, buildBackupJson, buildCatalogFiles, buildSidecarJson, catalogFromEntries,
  entriesSignature, parseCatalogAsset, toEntries, yamlString,
} from "../lib/unity.js";
import { parseVideoId, titleFromTabTitle } from "../lib/youtube.js";
import { buildZip, crc32 } from "../lib/zip.js";

test("動画 ID を読み取る", () => {
  assert.equal(parseVideoId("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PL123&t=10s"), "dQw4w9WgXcQ");
  assert.equal(parseVideoId("https://music.youtube.com/watch?v=dQw4w9WgXcQ"), "dQw4w9WgXcQ");
  assert.equal(parseVideoId("https://m.youtube.com/watch?v=dQw4w9WgXcQ"), "dQw4w9WgXcQ");
  assert.equal(parseVideoId("https://youtu.be/dQw4w9WgXcQ?si=abc"), "dQw4w9WgXcQ");
  assert.equal(parseVideoId("https://www.youtube.com/shorts/dQw4w9WgXcQ"), "dQw4w9WgXcQ");
});

test("動画でない URL は空", () => {
  assert.equal(parseVideoId("https://www.youtube.com/playlist?list=PL123"), "");
  assert.equal(parseVideoId("https://www.youtube.com/@channel"), "");
  assert.equal(parseVideoId("https://www.youtube.com/watch?v=short"), "");
  assert.equal(parseVideoId("https://evil-youtube.com/watch?v=dQw4w9WgXcQ"), "");
  assert.equal(parseVideoId("https://youtube.com.evil.example/watch?v=dQw4w9WgXcQ"), "");
  assert.equal(parseVideoId("chrome://extensions"), "");
  assert.equal(parseVideoId(""), "");
});

test("タブの見出しから曲名の下書き", () => {
  assert.equal(titleFromTabTitle("(3) 曲名 / 歌手 - YouTube"), "曲名 / 歌手");
  assert.equal(titleFromTabTitle("Song - YouTube Music"), "Song");
  assert.equal(titleFromTabTitle("A - B - YouTube"), "A - B");
  assert.equal(titleFromTabTitle(undefined), "");
});

test("同じ動画は 1 件にまとまり、渡した欄だけ上書きされる", () => {
  const catalog = emptyCatalog();
  addVideo(catalog, "dQw4w9WgXcQ", { title: " 曲 ", durationSeconds: 212.6 }, "t0");
  addVideo(catalog, "dQw4w9WgXcQ", { genre: "J-POP", durationSeconds: 0 }, "t1");

  assert.equal(catalog.items.length, 1);
  const item = findItem(catalog, "dQw4w9WgXcQ");
  assert.equal(item.title, "曲");
  assert.equal(item.genre, "J-POP");
  assert.equal(item.durationSeconds, 213);
  assert.equal(item.addedAt, "t0");

  assert.equal(removeItem(catalog, "dQw4w9WgXcQ"), true);
  assert.equal(catalog.items.length, 0);
});

test("曲の終わりは 20 秒以上・動画の長さ以内", () => {
  assert.notEqual(checkSongEnd(5, 200), "");
  assert.notEqual(checkSongEnd(201, 200), "");
  assert.notEqual(checkSongEnd(NaN, 200), "");
  assert.equal(checkSongEnd(180, 200), "");
  assert.equal(checkSongEnd(180, NaN), "");

  const catalog = emptyCatalog();
  assert.notEqual(setSongEnd(catalog, "dQw4w9WgXcQ", 100, 200, "t"), "");

  addVideo(catalog, "dQw4w9WgXcQ", {}, "t");
  assert.equal(setSongEnd(catalog, "dQw4w9WgXcQ", 183.46, 228.02, "t2"), "");
  const item = findItem(catalog, "dQw4w9WgXcQ");
  assert.equal(item.songEndSeconds, 183.5);
  assert.equal(item.videoSecondsAtMark, 228);

  clearSongEnd(catalog, "dQw4w9WgXcQ");
  assert.equal(item.songEndSeconds, null);
});

test("カタログの名前は Windows のファイル名に使えるものだけ", () => {
  assert.equal(checkCatalogName("BrowserCatalog"), "");
  assert.equal(checkCatalogName("お気に入り 2026"), "");
  assert.notEqual(checkCatalogName(""), "");
  assert.notEqual(checkCatalogName("a/b"), "");
  assert.notEqual(checkCatalogName("a:b"), "");
  assert.notEqual(checkCatalogName(".hidden"), "");
  assert.notEqual(checkCatalogName(" x"), "");
});

test("guid は名前ごとに 1 度だけ作られる", () => {
  const catalog = emptyCatalog();
  let calls = 0;
  const random = () => (++calls).toString(16).padStart(32, "0");
  const first = guidFor(catalog, "A", random);
  assert.equal(guidFor(catalog, "A", random), first);
  assert.notEqual(guidFor(catalog, "B", random), first);
  assert.equal(calls, 2);
});

test("秒の表示", () => {
  assert.equal(formatSeconds(0), "0:00");
  assert.equal(formatSeconds(183.5), "3:03.5");
  assert.equal(formatSeconds(59.96), "1:00");
  assert.equal(formatSeconds(NaN), "-");
});

test("YAML の文字列は引用符と制御文字だけ逃がす", () => {
  assert.equal(yamlString('a"b\\c'), '"a\\"b\\\\c"');
  assert.equal(yamlString("改\n行\t"), '"改\\n行\\t"');
  assert.equal(yamlString("\u0001 "), '"\\u0001\\u2028"');
  assert.equal(yamlString("🎵"), '"🎵"');
  assert.equal(yamlString(undefined), '""');
});

test("アセットはスクリプトの guid を指し、名前とファイル名がそろう", () => {
  const catalog = sampleCatalog();
  const yaml = buildAssetYaml(catalog, "2026-12-07 21:00:00");
  assert.match(yaml, /m_Script: \{fileID: 11500000, guid: 8aee977d67e2326766e0f567025a3072, type: 3\}/);
  assert.match(yaml, /m_Name: "テスト"/);
  assert.match(yaml, /Title: "dQw4w9WgXcQ"/, "曲名が空なら ID で代用");
  assert.match(yaml, /Type: 2/);

  const empty = emptyCatalog();
  assert.match(buildAssetYaml(empty, "x"), /_entries: \[\]/);

  const meta = buildAssetMeta("0123456789abcdef0123456789abcdef");
  assert.match(meta, /^guid: 0123456789abcdef0123456789abcdef$/m);
  assert.match(meta, /mainObjectFileID: 11400000/);
});

test("覚え書きは CatalogSidecar の形で、出どころが入る", () => {
  const sidecar = JSON.parse(buildSidecarJson(sampleCatalog()));
  assert.equal(sidecar.Version, 1);
  assert.equal(sidecar.Items.length, 2);
  assert.equal(sidecar.Items[0].Source, "ブラウザ拡張");
  assert.equal(sidecar.Items[0].ApiFetchedAtUtc, "", "API 由来のデータは入れない");
});

test("書き出すファイルは Catalogs の下に 4 つ", () => {
  const files = buildCatalogFiles(sampleCatalog(), "0123456789abcdef0123456789abcdef", "x");
  assert.deepEqual(files.map((file) => file.path), [
    "SmartMediaPlatform_Data/Catalogs/テスト.asset",
    "SmartMediaPlatform_Data/Catalogs/テスト.asset.meta",
    "SmartMediaPlatform_Data/Catalogs/テスト.builder.json",
    "SmartMediaPlatform_Data/Catalogs/テスト.browser.json",
  ]);
});

test("予備は読み戻すと同じ中身になり、壊れた行だけ捨てる", () => {
  const catalog = sampleCatalog();
  catalog.guids["テスト"] = "0123456789abcdef0123456789abcdef";
  const data = JSON.parse(buildBackupJson(catalog));
  data.items.push({ id: "" }, null, { ...data.items[0] });

  const { catalog: restored, skipped } = parseBackup(JSON.stringify(data));
  assert.equal(skipped, 3);
  assert.deepEqual(restored.items, catalog.items);
  assert.equal(restored.name, "テスト");
  assert.equal(restored.guids["テスト"], "0123456789abcdef0123456789abcdef");

  assert.equal(parseBackup("{").catalog, null);
  assert.equal(parseBackup('{"format":"other","items":[]}').catalog, null);
});

test("zip の CRC と構造", () => {
  assert.equal(crc32(new TextEncoder().encode("123456789")), 0xcbf43926);

  const zip = buildZip([{ path: "a/日本語.txt", content: "hello" }], new Date(2026, 11, 7, 21, 0, 0));
  const view = new DataView(zip.buffer);
  assert.equal(view.getUint32(0, true), 0x04034b50);
  assert.equal(view.getUint16(6, true) & 0x0800, 0x0800, "UTF-8 のファイル名");
  assert.equal(view.getUint32(zip.length - 22, true), 0x06054b50);
  assert.equal(view.getUint16(zip.length - 22 + 10, true), 1);
});

// Unity が保存するときの書き方を混ぜたもの:引用符なし・一重引用符・\u の逃がし・長い文字列の折り返し・
// 空の値・タグの縦並び・ID の重なり・YouTube 以外の URL。
const UNITY_SAVED = `%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 8aee977d67e2326766e0f567025a3072, type: 3}
  m_Name: MediaCatalog
  m_EditorClassIdentifier: 
  _entries:
  - Id: 0012
    Title: "【MV】テスト / a very long title that Unity folds onto the
      next line"
    Artist: 'It''s me'
    Type: 1
    Genre: J-POP
    Tags:
    - anime
    - 'tag: x'
    Url: https://youtu.be/dQw4w9WgXcQ?si=abc
    DurationSeconds: 215
    RelatedIds:
    - music-001
  - Id: radio
    Title: Radio
    Artist: 
    Type: 2
    Genre: 
    Tags: []
    Url: https://example.com/live.m3u8
    DurationSeconds: 0
    RelatedIds: []
  - Id: radio
    Title: duplicate
    Artist: 
    Type: 2
    Genre: 
    Tags: []
    Url: https://example.com/other
    DurationSeconds: 0
    RelatedIds: []
  _sourceDescription: Catalog Builder
  _generatedAt: 2026-12-01 10:00:00
`;

test("Unity が保存したカタログを、文字列のまま崩さずに読む", () => {
  const { entries, error } = parseCatalogAsset(UNITY_SAVED);
  assert.equal(error, "");
  assert.equal(entries.length, 3);
  assert.deepEqual(entries[0], {
    Id: "0012",
    Title: "【MV】テスト / a very long title that Unity folds onto the next line",
    Artist: "It's me",
    Type: 1,
    Genre: "J-POP",
    Tags: ["anime", "tag: x"],
    Url: "https://youtu.be/dQw4w9WgXcQ?si=abc",
    DurationSeconds: 215,
    RelatedIds: ["music-001"],
  });
  assert.equal(entries[1].Artist, "", "空の値は空文字");

  assert.equal(parseCatalogAsset("a: [").entries, null);
  assert.match(parseCatalogAsset("MonoBehaviour:\n  m_Name: x\n").error, /カタログではありません/);
  assert.deepEqual(parseCatalogAsset("MonoBehaviour:\n  _entries: []\n").entries, []);
});

test("読み込んだ曲は ID・タグ・URL を変えずに持ち、曲の終わりを引き継ぐ", () => {
  const { entries } = parseCatalogAsset(UNITY_SAVED);
  const backup = [{ ...newItem("0012", "dQw4w9WgXcQ", ""), songEndSeconds: 200.5, videoSecondsAtMark: 215 }];
  const { catalog, duplicates, notYouTube } = catalogFromEntries("MediaCatalog", entries, {
    guid: "0123456789abcdef0123456789abcdef", carryFrom: [backup],
  });

  assert.equal(duplicates, 1);
  assert.equal(notYouTube, 1);
  assert.equal(catalog.items.length, 2);
  const song = findByVideo(catalog, "dQw4w9WgXcQ");
  assert.equal(song.id, "0012");
  assert.equal(song.songEndSeconds, 200.5);
  assert.equal(findItem(catalog, "radio").videoId, "");
  assert.equal(catalog.guids.MediaCatalog, "0123456789abcdef0123456789abcdef");
  assert.equal(catalog.synced.MediaCatalog, entriesSignature(entries));

  // 書き戻して読み直すと、重なっていた行以外はそのまま。
  const again = parseCatalogAsset(buildAssetYaml(catalog, "x")).entries;
  assert.deepEqual(again, entries.slice(0, 2));
  assert.deepEqual(toEntries(catalog), entries.slice(0, 2));
});

test("読み込んだ曲を YouTube で開いて足すと、新しい行を作らずその曲を直す", () => {
  const { catalog } = catalogFromEntries("MediaCatalog", parseCatalogAsset(UNITY_SAVED).entries);
  addVideo(catalog, "dQw4w9WgXcQ", { genre: "Anime" }, "t");
  assert.equal(catalog.items.length, 2);
  assert.equal(findItem(catalog, "0012").genre, "Anime");

  // 動画 ID と同じ ID を、別の曲がもう使っていたら、ずらして足す。
  const clash = emptyCatalog();
  clash.items.push(newItem("abcdefghijk", "", ""));
  assert.equal(addVideo(clash, "abcdefghijk", {}, "t").id, "abcdefghijk-2");
});

test("覚え書きは Unity 側の購読と既存の曲の分を残し、足した曲だけ加える", () => {
  const existing = JSON.stringify({
    Version: 1,
    Subscriptions: [{ Url: "https://www.youtube.com/@channel" }],
    Items: [
      { Id: "0012", Source: "YouTube", ApiTitle: "原本", ApiFetchedAtUtc: "2026-12-01T00:00:00Z" },
      { Id: "gone", Source: "YouTube" },
    ],
  });
  const { catalog } = catalogFromEntries("MediaCatalog", parseCatalogAsset(UNITY_SAVED).entries);
  addVideo(catalog, "abcdefghijk", {}, "t");

  const sidecar = JSON.parse(buildSidecarJson(catalog, existing));
  assert.deepEqual(sidecar.Subscriptions, [{ Url: "https://www.youtube.com/@channel" }]);
  assert.deepEqual(sidecar.Items.map((meta) => meta.Id), ["0012", "radio", "abcdefghijk"]);
  assert.equal(sidecar.Items[0].ApiTitle, "原本");
  assert.equal(sidecar.Items[2].Source, "ブラウザ拡張");
  assert.deepEqual(JSON.parse(buildSidecarJson(catalog, "{壊れている")).Subscriptions, []);
});

test("前の形(version 1)で保存された中身も読める", () => {
  const v1 = {
    format: "smp-browser-catalog", version: 1, name: "BrowserCatalog", guids: {},
    items: [{ id: "dQw4w9WgXcQ", title: "曲", artist: "", genre: "", durationSeconds: 200, songEndSeconds: 180, videoSecondsAtMark: 200 }],
  };
  const { catalog } = normalizeCatalog(v1);
  const item = catalog.items[0];
  assert.equal(item.videoId, "dQw4w9WgXcQ");
  assert.equal(item.type, 2);
  assert.deepEqual(item.tags, []);
  assert.equal(item.songEndSeconds, 180);
  assert.equal(parseBackup(JSON.stringify(v1)).catalog.items.length, 1);
  assert.equal(normalizeCatalog(undefined).catalog, null);
});

function sampleCatalog() {
  const catalog = emptyCatalog();
  catalog.name = "テスト";
  addVideo(catalog, "dQw4w9WgXcQ", { title: "", durationSeconds: 212 }, "t");
  addVideo(catalog, "abcdefghijk", { title: 'He said "hi" \\ 🎵', artist: "歌手", genre: "J-POP" }, "t");
  setSongEnd(catalog, "dQw4w9WgXcQ", 190.2, 212.5, "t");
  return catalog;
}
