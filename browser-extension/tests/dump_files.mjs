// check_unity_files.py が読む。書き出すファイルと zip を JSON で標準出力へ出す。
import { emptyCatalog, setSongEnd, upsertItem } from "../lib/catalog.js";
import { buildCatalogFiles } from "../lib/unity.js";
import { buildZip } from "../lib/zip.js";

const catalog = emptyCatalog();
catalog.name = "お気に入り";
upsertItem(catalog, { id: "dQw4w9WgXcQ", title: "曲名「テスト」: #1 - 'x'", artist: "歌手 🎵", genre: "Drum & Bass", durationSeconds: 212 }, "t");
upsertItem(catalog, { id: "-abcdefghij", title: 'He said "hi" \\ back\nslash', artist: "", genre: "" }, "t");
upsertItem(catalog, { id: "abcdefghijk", title: "" }, "t");
setSongEnd(catalog, "dQw4w9WgXcQ", 190.2, 212.5, "t");

const files = buildCatalogFiles(catalog, "0123456789abcdef0123456789abcdef", "2026-12-07 21:00:00");
const zip = buildZip(files, new Date(2026, 11, 7, 21, 0, 0));

process.stdout.write(JSON.stringify({
  items: catalog.items,
  files,
  zip: Buffer.from(zip).toString("base64"),
}));
