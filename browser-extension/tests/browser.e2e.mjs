// 本物の Chromium に拡張機能を読み込んで、通しで動かす。
// YouTube には繋がず、youtube.com への通信を偽のページ(<video> 1 つ)で差し替える。
//   node tests/browser.e2e.mjs
import assert from "node:assert/strict";
import { mkdtempSync, rmSync } from "node:fs";
import { createRequire } from "node:module";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";

const require = createRequire(import.meta.url);
const { chromium } = require(process.env.PLAYWRIGHT_MODULE || "playwright");

const EXTENSION = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const VIDEO_ID = "dQw4w9WgXcQ";
const MEDIA_SECONDS = 25;

function silentWav(seconds) {
  const rate = 8000;
  const samples = rate * seconds;
  const buffer = Buffer.alloc(44 + samples, 128);
  buffer.write("RIFF", 0);
  buffer.writeUInt32LE(36 + samples, 4);
  buffer.write("WAVEfmt ", 8);
  buffer.writeUInt32LE(16, 16);
  buffer.writeUInt16LE(1, 20);
  buffer.writeUInt16LE(1, 22);
  buffer.writeUInt32LE(rate, 24);
  buffer.writeUInt32LE(rate, 28);
  buffer.writeUInt16LE(1, 32);
  buffer.writeUInt16LE(8, 34);
  buffer.write("data", 36);
  buffer.writeUInt32LE(samples, 40);
  return buffer;
}

const fakeWatchPage = `<!doctype html><meta charset="utf-8"><title>(2) テスト曲 / 歌手 - YouTube</title>
<div id="movie_player" class="html5-video-player"><video class="html5-main-video" src="/fake-media.wav" preload="auto"></video></div>`;

const userData = mkdtempSync(path.join(tmpdir(), "smp-ext-"));
const context = await chromium.launchPersistentContext(userData, {
  channel: "chromium",
  headless: true,
  args: [`--disable-extensions-except=${EXTENSION}`, `--load-extension=${EXTENSION}`],
});

const errors = [];
const results = [];
async function step(name, work) {
  await work();
  results.push(name);
  console.log("ok - " + name);
}

try {
  await context.route("https://www.youtube.com/**", (route) => {
    const url = new URL(route.request().url());
    if (url.pathname === "/fake-media.wav") {
      // シークできるように部分取得(Range)に応える。
      const media = silentWav(MEDIA_SECONDS);
      const range = /bytes=(\d+)-(\d*)/.exec(route.request().headers().range || "");
      const from = range ? Number(range[1]) : 0;
      const to = range && range[2] ? Number(range[2]) : media.length - 1;
      return route.fulfill({
        status: range ? 206 : 200,
        headers: {
          "content-type": "audio/wav",
          "accept-ranges": "bytes",
          ...(range ? { "content-range": `bytes ${from}-${to}/${media.length}` } : {}),
        },
        body: media.subarray(from, to + 1),
      });
    }
    return route.fulfill({ status: 200, contentType: "text/html; charset=utf-8", body: fakeWatchPage });
  });

  let [worker] = context.serviceWorkers();
  if (!worker) worker = await context.waitForEvent("serviceworker");
  const extensionId = new URL(worker.url()).host;
  const base = `chrome-extension://${extensionId}/`;

  const youtube = await context.newPage();
  await youtube.goto(`https://www.youtube.com/watch?v=${VIDEO_ID}&t=1s`);
  await youtube.waitForFunction(() => document.querySelector("video").readyState >= 1, null, { polling: 100 });
  await youtube.evaluate(() => { document.querySelector("video").currentTime = 22.34; });
  await youtube.waitForFunction(() => Math.abs(document.querySelector("video").currentTime - 22.34) < 0.05, null, { polling: 100 });

  const manager = await context.newPage();
  manager.on("pageerror", (error) => errors.push("manager: " + error.message));
  manager.on("console", (message) => { if (message.type() === "error") errors.push("manager: " + message.text()); });
  await manager.goto(base + "manager.html");

  // 拡張機能のページの中で actions.js を呼ぶ(本物の chrome.scripting で YouTube のタブを読む)。
  const call = (name, ...args) => manager.evaluate(async ({ name, args }) => {
    const actions = await import("./lib/actions.js");
    const [tab] = await chrome.tabs.query({ url: "https://www.youtube.com/*" });
    return name === "nudgeSongEnd" ? actions.nudgeSongEnd(...args) : actions[name](tab, ...args);
  }, { name, args });

  await step("動画をリストに入れると、タブ名から曲名・動画から長さが入る", async () => {
    const result = await call("addVideo");
    assert.equal(result.ok, true, result.message);
    assert.equal(result.item.id, VIDEO_ID);
    assert.equal(result.item.title, "テスト曲 / 歌手");
    assert.equal(result.item.durationSeconds, MEDIA_SECONDS);
  });

  await step("曲の終わりを記録すると、いまの再生位置が 0.1 秒単位で入る", async () => {
    const result = await call("markSongEnd");
    assert.equal(result.ok, true, result.message);
    assert.equal(result.item.songEndSeconds, 22.3);
    assert.equal(result.item.videoSecondsAtMark, MEDIA_SECONDS);
  });

  await step("±0.5 秒で直せて、動画の長さを越えると断られる", async () => {
    assert.equal((await call("nudgeSongEnd", VIDEO_ID, 0.5)).item.songEndSeconds, 22.8);
    for (let i = 0; i < 4; i++) await call("nudgeSongEnd", VIDEO_ID, 0.5);
    const over = await call("nudgeSongEnd", VIDEO_ID, 0.5);
    assert.equal(over.ok, false);
    assert.equal(over.item.songEndSeconds, 24.8);
    await call("nudgeSongEnd", VIDEO_ID, -2.5);
  });

  await step("「確かめる」で記録した位置の 5 秒前へ飛ぶ", async () => {
    const result = await call("previewSongEnd");
    assert.equal(result.ok, true, result.message);
    const time = await youtube.evaluate(() => document.querySelector("video").currentTime);
    assert.ok(Math.abs(time - 17.3) < 0.3, "位置 " + time);
  });

  await step("広告の再生中は記録しない", async () => {
    await youtube.evaluate(() => document.querySelector("#movie_player").classList.add("ad-showing"));
    const result = await call("markSongEnd");
    assert.equal(result.ok, false);
    assert.match(result.message, /広告/);
    await youtube.evaluate(() => document.querySelector("#movie_player").classList.remove("ad-showing"));
  });

  await step("一覧に出て、ジャンルを直すと保存される", async () => {
    await manager.reload();
    await manager.waitForSelector("#rows tr");
    assert.equal(await manager.locator("#rows tr").count(), 1);
    assert.match(await manager.locator("#count").textContent(), /1 曲.*記録済み 1/);
    const genre = manager.locator("#rows tr td:nth-child(4) input");
    await genre.fill("J-POP");
    await genre.press("Enter");
    await genre.blur();
    await manager.waitForFunction(async () => (await chrome.storage.local.get("catalog")).catalog.items[0].genre === "J-POP", null, { polling: 100 });
  });

  await step("zip でダウンロードできる", async () => {
    const [download] = await Promise.all([manager.waitForEvent("download"), manager.click("#zip")]);
    assert.equal(download.suggestedFilename(), "BrowserCatalog_unity.zip");
    const file = path.join(userData, "out.zip");
    await download.saveAs(file);
    const { readFileSync } = await import("node:fs");
    assert.equal(readFileSync(file).subarray(0, 2).toString(), "PK");
  });

  // フォルダ選択のダイアログは自動では押せないので、同じ API を持つブラウザ内の領域(OPFS)で書き込みを確かめる。
  await step("Assets へ直接書き出し、スクリプトの guid はプロジェクトから読み、2 回目は guid を保ち、Unity のカタログは上書きしない", async () => {
    const outcome = await manager.evaluate(async () => {
      const { writeCatalog, checkFolder } = await import("./lib/assets-folder.js");
      const { buildCatalogFiles, localTimestamp } = await import("./lib/unity.js");
      const { guidFor } = await import("./lib/catalog.js");

      const root = await navigator.storage.getDirectory();
      const assets = await root.getDirectoryHandle("Assets", { create: true });
      const folderCheckBefore = await checkFolder(assets);
      await assets.getDirectoryHandle("SmartMediaPlatform", { create: true });
      const folderCheckAfter = await checkFolder(assets);

      const catalog = (await chrome.storage.local.get("catalog")).catalog;
      const make = (existing, scriptGuid) => {
        if (existing) catalog.guids[catalog.name] = existing;
        return buildCatalogFiles(catalog, guidFor(catalog, catalog.name, () => "aa".repeat(16)), localTimestamp(new Date()), scriptGuid);
      };

      // スクリプトの .meta が無いプロジェクトには書かない。
      const noScript = await writeCatalog(assets, catalog, make);

      // スクリプトは別の場所に動かしてあり、guid もリポジトリと違う(Windows の改行)想定。
      let scriptFolder = assets;
      for (const part of ["Plugins", "SMP", "Catalog", "Assets"]) {
        scriptFolder = await scriptFolder.getDirectoryHandle(part, { create: true });
      }
      const scriptMeta = await (await scriptFolder.getFileHandle("MediaCatalogAsset.cs.meta", { create: true })).createWritable();
      await scriptMeta.write("fileFormatVersion: 2\r\nguid: " + "CC".repeat(16) + "\r\nMonoImporter:\r\n");
      await scriptMeta.close();

      const first = await writeCatalog(assets, catalog, make);
      const folder = await (await assets.getDirectoryHandle("SmartMediaPlatform_Data")).getDirectoryHandle("Catalogs");
      const read = async (name) => (await (await folder.getFileHandle(name)).getFile()).text();
      const names = [];
      for await (const name of folder.keys()) names.push(name);

      // Unity が .meta の guid を書き換えた想定。2 回目はそれに合わせ、.meta は書き換えない。
      const unityMeta = (await read("BrowserCatalog.asset.meta")).replace(/^guid: \w+$/m, "guid: " + "bb".repeat(16));
      const writable = await (await folder.getFileHandle("BrowserCatalog.asset.meta")).createWritable();
      await writable.write(unityMeta);
      await writable.close();
      catalog.guids = {};
      const second = await writeCatalog(assets, catalog, make);

      const unityMade = await folder.getFileHandle("UnityMade.asset", { create: true });
      const w2 = await unityMade.createWritable();
      await w2.write("MonoBehaviour:\n  m_Name: UnityMade\n  _entries: []\n");
      await w2.close();
      const conflict = await writeCatalog(assets, { ...catalog, name: "UnityMade" }, make);

      return {
        folderCheckBefore, folderCheckAfter, noScript, first, second, conflict, names: names.sort(),
        asset: await read("BrowserCatalog.asset"),
        meta: await read("BrowserCatalog.asset.meta"),
        guidAfterSecond: catalog.guids.BrowserCatalog,
        unityMadeAfter: await (await unityMade.getFile()).text(),
      };
    });

    assert.match(outcome.folderCheckBefore, /SmartMediaPlatform/);
    assert.equal(outcome.folderCheckAfter, "");
    assert.equal(outcome.noScript.ok, false);
    assert.match(outcome.noScript.message, /MediaCatalogAsset\.cs\.meta/);
    assert.equal(outcome.first.ok, true, outcome.first.message);
    assert.match(outcome.first.message, /リポジトリと違いました/);
    assert.match(outcome.asset, new RegExp("m_Script: \\{fileID: 11500000, guid: " + "cc".repeat(16) + ", type: 3\\}"));
    assert.deepEqual(outcome.names, [
      "BrowserCatalog.asset", "BrowserCatalog.asset.meta", "BrowserCatalog.browser.json", "BrowserCatalog.builder.json",
    ]);
    assert.match(outcome.asset, /Title: "テスト曲 \/ 歌手"/);
    assert.match(outcome.asset, /Genre: "J-POP"/);
    assert.equal(outcome.second.ok, true, outcome.second.message);
    assert.match(outcome.meta, new RegExp("guid: " + "bb".repeat(16)));
    assert.equal(outcome.guidAfterSecond, "bb".repeat(16));
    assert.equal(outcome.conflict.ok, false);
    assert.match(outcome.conflict.message, /上書きしない/);
    assert.match(outcome.unityMadeAfter, /m_Name: UnityMade/);
    assert.match(outcome.conflict.message, /先に「読み込む」/);
  });

  await step("Unity のカタログを画面から読み込み、直して書き戻すと ID・タグ・購読が残り、Unity 側で変わっていたら止まる", async () => {
    const unityAsset = [
      "%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:", "--- !u!114 &11400000", "MonoBehaviour:",
      "  m_Script: {fileID: 11500000, guid: " + "cc".repeat(16) + ", type: 3}",
      "  m_Name: MediaCatalog", "  m_EditorClassIdentifier: ", "  _entries:",
      "  - Id: 0012", "    Title: \"\\u66F2A\"", "    Artist: ", "    Type: 1", "    Genre: Rock",
      "    Tags:", "    - live", "    Url: https://youtu.be/" + VIDEO_ID, "    DurationSeconds: 25",
      "    RelatedIds:", "    - radio",
      "  - Id: radio", "    Title: Radio", "    Artist: ", "    Type: 2", "    Genre: ", "    Tags: []",
      "    Url: https://example.com/live.m3u8", "    DurationSeconds: 0", "    RelatedIds: []",
      "  _sourceDescription: Catalog Builder", "  _generatedAt: 2026-12-01 10:00:00", "",
    ].join("\n");
    const unitySidecar = JSON.stringify({
      Version: 1, Subscriptions: [{ Url: "https://www.youtube.com/@channel" }],
      Items: [{ Id: "0012", Source: "YouTube", ApiTitle: "原本", ApiFetchedAtUtc: "2026-12-01T00:00:00Z" }],
    });

    // 前の手順の Assets(ブラウザ内の領域)に Unity のカタログを置き、拡張機能が覚えているフォルダにする。
    await manager.evaluate(async ({ unityAsset, unitySidecar }) => {
      const root = await navigator.storage.getDirectory();
      const assets = await root.getDirectoryHandle("Assets");
      const folder = await (await assets.getDirectoryHandle("SmartMediaPlatform_Data")).getDirectoryHandle("Catalogs");
      for (const [name, text] of [["MediaCatalog.asset", unityAsset], ["MediaCatalog.builder.json", unitySidecar]]) {
        const writable = await (await folder.getFileHandle(name, { create: true })).createWritable();
        await writable.write(text);
        await writable.close();
      }
      await new Promise((resolve, reject) => {
        const open = indexedDB.open("smp-catalog-maker", 1);
        open.onupgradeneeded = () => open.result.createObjectStore("handles");
        open.onsuccess = () => {
          const tx = open.result.transaction("handles", "readwrite");
          tx.objectStore("handles").put(assets, "assets");
          tx.oncomplete = () => { open.result.close(); resolve(); };
          tx.onerror = () => reject(tx.error);
        };
      });
    }, { unityAsset, unitySidecar });

    manager.on("dialog", (dialog) => dialog.accept());
    await manager.reload();
    await manager.click("#list-catalogs");
    await manager.waitForSelector("#import-row:not([hidden])");
    const options = await manager.locator("#import-name option").allTextContents();
    assert.deepEqual(options, ["BrowserCatalog", "MediaCatalog", "UnityMade"]);

    await manager.selectOption("#import-name", "MediaCatalog");
    await manager.click("#import");
    await manager.waitForFunction(() => /読み込みました/.test(document.querySelector("#export-message").textContent), null, { polling: 100 });
    assert.match(await manager.locator("#export-message").textContent(), /2 曲.*YouTube 以外の 1 曲/);
    assert.equal(await manager.locator("#name").inputValue(), "MediaCatalog");
    assert.equal(await manager.locator("#rows tr").count(), 2);
    assert.equal(await manager.locator("#rows tr:nth-child(1) td:nth-child(6)").textContent(), "0:22.3",
      "前に記録した曲の終わり(同じ動画)を引き継ぐ");
    assert.equal(await manager.locator("#rows tr:nth-child(2) td:nth-child(6)").textContent(), "YouTube 以外");

    const genre = manager.locator("#rows tr:nth-child(1) td:nth-child(4) input");
    await genre.fill("Anime");
    await genre.press("Enter");
    await genre.blur();
    await manager.waitForFunction(async () => (await chrome.storage.local.get("catalog")).catalog.items[0].genre === "Anime", null, { polling: 100 });

    const writeAndWait = async () => {
      await manager.evaluate(() => { document.querySelector("#export-message").textContent = ""; });
      await manager.click("#write");
      await manager.waitForFunction(() => document.querySelector("#export-message").textContent !== "", null, { polling: 100 });
      return manager.locator("#export-message").textContent();
    };
    const readBack = () => manager.evaluate(async () => {
      const root = await navigator.storage.getDirectory();
      const folder = await (await (await root.getDirectoryHandle("Assets")).getDirectoryHandle("SmartMediaPlatform_Data")).getDirectoryHandle("Catalogs");
      const read = async (name) => (await (await folder.getFileHandle(name)).getFile()).text();
      return { asset: await read("MediaCatalog.asset"), sidecar: JSON.parse(await read("MediaCatalog.builder.json")) };
    });

    assert.match(await writeAndWait(), /書き出しました/);
    const written = await readBack();
    assert.match(written.asset, /- Id: "0012"\n    Title: "曲A"\n    Artist: ""\n    Type: 1\n    Genre: "Anime"\n    Tags:\n    - "live"\n    Url: "https:\/\/youtu.be\/dQw4w9WgXcQ"/);
    assert.match(written.asset, /RelatedIds:\n    - "radio"/);
    assert.match(written.asset, /- Id: "radio"[\s\S]*Url: "https:\/\/example.com\/live.m3u8"/);
    assert.deepEqual(written.sidecar.Subscriptions, [{ Url: "https://www.youtube.com/@channel" }]);
    assert.equal(written.sidecar.Items[0].ApiTitle, "原本");

    // Unity の Catalog Builder で直して保存された想定。取り込み直すまで上書きしない。
    await manager.evaluate(async () => {
      const root = await navigator.storage.getDirectory();
      const folder = await (await (await root.getDirectoryHandle("Assets")).getDirectoryHandle("SmartMediaPlatform_Data")).getDirectoryHandle("Catalogs");
      const handle = await folder.getFileHandle("MediaCatalog.asset");
      const text = (await (await handle.getFile()).text()).replace('Title: "Radio"', "Title: Radio in Unity");
      const writable = await handle.createWritable();
      await writable.write(text);
      await writable.close();
    });
    assert.match(await writeAndWait(), /Unity 側で変更されています/);
    assert.match((await readBack()).asset, /Title: Radio in Unity/, "Unity 側の変更が残っている");

    await manager.click("#list-catalogs");
    await manager.waitForFunction(() => /冊見つかりました/.test(document.querySelector("#export-message").textContent), null, { polling: 100 });
    await manager.selectOption("#import-name", "MediaCatalog");
    await manager.click("#import");
    await manager.waitForFunction(() => /読み込みました/.test(document.querySelector("#export-message").textContent), null, { polling: 100 });
    assert.match(await writeAndWait(), /書き出しました/);
    assert.match((await readBack()).asset, /Title: "Radio in Unity"/);
  });

  await step("ファイルをドラッグ&ドロップすると読み込み、.browser.json だけなら予備から戻す", async () => {
    const drop = (files) => manager.evaluate(async (files) => {
      document.querySelector("#export-message").textContent = "";
      const transfer = new DataTransfer();
      for (const [name, text] of files) transfer.items.add(new File([text], name));
      window.dispatchEvent(new DragEvent("drop", { dataTransfer: transfer, bubbles: true, cancelable: true }));
    }, files);
    const message = async () => {
      await manager.waitForFunction(() => document.querySelector("#export-message").textContent !== "", null, { polling: 100 });
      return manager.locator("#export-message").textContent();
    };

    const asset = [
      "%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:", "--- !u!114 &11400000", "MonoBehaviour:",
      "  m_Name: chill", "  _entries:",
      "  - Id: song-1", "    Title: Who I Am", "    Artist: Yellow Bucks", "    Type: 2", "    Genre: hiphop",
      "    Tags: []", "    Url: https://www.youtube.com/watch?v=abcdefghijk", "    DurationSeconds: 79", "    RelatedIds: []", "",
    ].join("\n");
    const backup = JSON.stringify({
      format: "smp-browser-catalog", version: 2, name: "chill", guids: {},
      items: [{ id: "song-1", videoId: "abcdefghijk", songEndSeconds: 76.3, videoSecondsAtMark: 79 }],
    });

    await drop([["chill.asset", asset], ["chill.browser.json", backup], ["chill.asset.meta", "guid: " + "dd".repeat(16) + "\n"]]);
    assert.match(await message(), /「chill」を読み込みました\(1 曲\)/);
    const stored = await manager.evaluate(async () => (await chrome.storage.local.get("catalog")).catalog);
    assert.equal(stored.name, "chill");
    assert.equal(stored.items[0].id, "song-1");
    assert.equal(stored.items[0].songEndSeconds, 76.3);
    assert.equal(stored.guids.chill, "dd".repeat(16));

    await drop([["a.asset", asset], ["b.asset", asset]]);
    assert.match(await message(), /1 つずつ/);
    await drop([["note.txt", "x"]]);
    assert.match(await message(), /読み込めるのは/);

    const restore = JSON.stringify({ format: "smp-browser-catalog", version: 2, name: "fromBackup", guids: {}, items: [{ id: "x1" }, { id: "x2" }] });
    await drop([["fromBackup.browser.json", restore]]);
    assert.match(await message(), /予備から戻しました/);
    assert.equal(await manager.locator("#rows tr").count(), 2);
  });

  await step("ポップアップは動画でないタブでも壊れずに開く", async () => {
    const popup = await context.newPage();
    popup.on("pageerror", (error) => errors.push("popup: " + error.message));
    await popup.goto(base + "popup.html");
    await popup.waitForSelector("#count:not(:empty)");
    assert.equal(await popup.locator("#not-video").isVisible(), true);
  });

  assert.deepEqual(errors, []);
  console.log(`\n${results.length} 件すべて通りました`);
} finally {
  await context.close();
  rmSync(userData, { recursive: true, force: true });
}
