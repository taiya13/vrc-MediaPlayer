// check_unity_files.py が読む。書き出すファイルと zip を JSON で標準出力へ出す。
import { addVideo, emptyCatalog, newItem, setSongEnd } from "../lib/catalog.js";
import { buildCatalogFiles, toEntries } from "../lib/unity.js";
import { buildZip } from "../lib/zip.js";

const catalog = emptyCatalog();
catalog.name = "お気に入り";
addVideo(catalog, "dQw4w9WgXcQ", { title: "曲名「テスト」: #1 - 'x'", artist: "歌手 🎵", genre: "Drum & Bass", durationSeconds: 212 }, "t");
addVideo(catalog, "-abcdefghij", { title: 'He said "hi" \\ back\nslash' }, "t");
addVideo(catalog, "abcdefghijk", { title: "" }, "t");
setSongEnd(catalog, "dQw4w9WgXcQ", 190.2, 212.5, "t");

// Unity から読み込んだ曲の想定:ID が動画 ID と違い、タグ・関連曲・種別があり、YouTube 以外の URL もある。
const imported = newItem("0012", "", "");
Object.assign(imported, {
  title: "ラジオ", type: 1, url: "https://example.com/stream.m3u8",
  tags: ["tag: a", "- b", ""], relatedIds: ["music-001", "0013"], durationSeconds: 0,
});
catalog.items.push(imported);

const files = buildCatalogFiles(catalog, "0123456789abcdef0123456789abcdef", "2026-12-07 21:00:00");
const zip = buildZip(files, new Date(2026, 11, 7, 21, 0, 0));

process.stdout.write(JSON.stringify({
  items: catalog.items,
  entries: toEntries(catalog),
  files,
  zip: Buffer.from(zip).toString("base64"),
}));
