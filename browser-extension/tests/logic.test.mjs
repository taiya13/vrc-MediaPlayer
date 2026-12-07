import assert from "node:assert/strict";
import { test } from "node:test";

import {
  checkCatalogName, checkSongEnd, clearSongEnd, emptyCatalog, findItem, formatSeconds,
  guidFor, parseBackup, removeItem, setSongEnd, upsertItem,
} from "../lib/catalog.js";
import { buildAssetMeta, buildAssetYaml, buildBackupJson, buildCatalogFiles, buildSidecarJson, yamlString } from "../lib/unity.js";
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

test("同じ動画は 1 件にまとまり、空でない値だけ上書きされる", () => {
  const catalog = emptyCatalog();
  upsertItem(catalog, { id: "dQw4w9WgXcQ", title: " 曲 ", durationSeconds: 212.6 }, "t0");
  upsertItem(catalog, { id: "dQw4w9WgXcQ", genre: "J-POP", durationSeconds: 0 }, "t1");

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

  upsertItem(catalog, { id: "dQw4w9WgXcQ" }, "t");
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
  data.items.push({ id: "bad" }, null, { ...data.items[0] });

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

function sampleCatalog() {
  const catalog = emptyCatalog();
  catalog.name = "テスト";
  upsertItem(catalog, { id: "dQw4w9WgXcQ", title: "", durationSeconds: 212 }, "t");
  upsertItem(catalog, { id: "abcdefghijk", title: 'He said "hi" \\ 🎵', artist: "歌手", genre: "J-POP" }, "t");
  setSongEnd(catalog, "dQw4w9WgXcQ", 190.2, 212.5, "t");
  return catalog;
}
