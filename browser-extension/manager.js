import {
  chooseFolder, checkFolder, ensurePermission, listCatalogs, readCatalogFiles, rememberedFolder, writeCatalog,
} from "./lib/assets-folder.js";
import {
  applyFields, checkCatalogName, findItem, formatSeconds, guidFor, itemUrl, parseBackup, removeItem,
} from "./lib/catalog.js";
import { fillDatalist, KNOWN_GENRES } from "./lib/genres.js";
import { loadCatalog, onCatalogChanged, saveCatalog, updateCatalog } from "./lib/store.js";
import {
  buildBackupJson, buildCatalogFiles, catalogFromEntries, entriesSignature, localTimestamp, parseCatalogAsset,
  randomGuid, toEntries,
} from "./lib/unity.js";
import { buildZip } from "./lib/zip.js";

const $ = (id) => document.getElementById(id);
const canWriteDirectly = typeof window.showDirectoryPicker === "function";

let folder = null;

function render(catalog) {
  if (document.activeElement !== $("name")) $("name").value = catalog.name;

  const marked = catalog.items.filter((item) => item.songEndSeconds !== null).length;
  $("count").textContent = catalog.items.length + " 曲(曲の終わり記録済み " + marked + ")";
  $("empty").hidden = catalog.items.length > 0;
  $("table").hidden = catalog.items.length === 0;
  // フォルダがまだでも押せる。押したときに選ぶ画面を出す(押せない理由が画面から分からなかったため)。
  $("write").disabled = !canWriteDirectly || catalog.items.length === 0;
  $("list-catalogs").disabled = !canWriteDirectly;
  $("zip").disabled = catalog.items.length === 0;

  fillDatalist($("artists"), catalog.items.map((item) => item.artist));
  fillDatalist($("genres"), [...KNOWN_GENRES, ...catalog.items.map((item) => item.genre)]);

  $("rows").replaceChildren(...catalog.items.map((item, index) => row(item, index)));
}

function row(item, index) {
  const tr = document.createElement("tr");

  tr.append(cell(String(index + 1), "num"));
  for (const [field, list] of [["title", ""], ["artist", "artists"], ["genre", "genres"]]) {
    const input = document.createElement("input");
    input.type = "text";
    input.value = item[field];
    if (field === "title") input.placeholder = item.id;
    if (list) input.setAttribute("list", list);
    input.addEventListener("change", () => updateCatalog((catalog) => {
      const target = findItem(catalog, item.id);
      if (target) applyFields(target, { [field]: input.value });
    }));
    const td = document.createElement("td");
    td.append(input);
    tr.append(td);
  }

  tr.append(cell(item.durationSeconds ? formatSeconds(item.durationSeconds) : "-", "num"));
  tr.append(cell(
    !item.videoId ? "YouTube 以外" : item.songEndSeconds === null ? "未記録" : formatSeconds(item.songEndSeconds),
    "num"));

  const actions = document.createElement("td");
  actions.className = "row";
  const url = itemUrl(item);
  const open = document.createElement(/^https?:\/\//.test(url) ? "a" : "span");
  if (open.tagName === "A") {
    open.href = url;
    open.target = "_blank";
    open.rel = "noopener";
  }
  open.textContent = "開く";
  const remove = document.createElement("button");
  remove.textContent = "外す";
  remove.addEventListener("click", () => {
    if (confirm("「" + (item.title || item.id) + "」をリストから外しますか?")) {
      updateCatalog((catalog) => removeItem(catalog, item.id));
    }
  });
  actions.append(open, remove);
  tr.append(actions);
  return tr;
}

function cell(text, className) {
  const td = document.createElement("td");
  td.textContent = text;
  if (className) td.className = className;
  return td;
}

function say(message, ok) {
  $("export-message").textContent = message;
  $("export-message").className = "message " + (ok ? "ok" : "bad");
}

// ダウンロードの名前に日本語を含めると、Chromium によっては「download」に置き換えられる。
// zip の中の名前は UTF-8 なので日本語のままでよく、外側の名前だけ英数字にする。
function downloadName(catalogName, suffix) {
  return (/^[A-Za-z0-9 _.-]+$/.test(catalogName) ? catalogName : "catalog") + suffix;
}

function download(fileName, content, type) {
  const url = URL.createObjectURL(new Blob([content], { type }));
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  link.hidden = true;
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 10000);
}

// guid は名前ごとに 1 度だけ作る。Unity 側に .asset.meta が既にあれば、その guid に合わせる。
function filesFor(catalog, existingGuid, scriptGuid, existingSidecar) {
  if (existingGuid) catalog.guids[catalog.name] = existingGuid;
  const guid = guidFor(catalog, catalog.name, randomGuid);
  return buildCatalogFiles(catalog, guid, localTimestamp(new Date()), scriptGuid, existingSidecar);
}

// Unity の Catalogs にあるカタログを読み込んで、いまのリストと置き換える。
// files は { asset, backup, guid }(ファイルの中身)。フォルダから読んでも、ドロップされても同じ。
async function importCatalog(name, files) {
  const { entries, error } = parseCatalogAsset(files.asset);
  if (!entries) return say(error, false);

  const current = await loadCatalog();
  const unsaved = current.items.length > 0
    && current.synced[current.name] !== entriesSignature(toEntries(current));
  const question = "いまのリスト(「" + current.name + "」" + current.items.length + " 曲)を、Unity の「"
    + name + "」(" + entries.length + " 曲)で置き換えますか?\n記録した曲の終わりは、同じ曲なら引き継ぎます。"
    + (unsaved ? "\n\n注意: いまのリストには、まだ Unity へ書き出していない変更があります。" : "");
  if (current.items.length > 0 && !confirm(question)) return;

  const backup = parseBackup(files.backup).catalog;
  const { catalog, duplicates, notYouTube } = catalogFromEntries(name, entries, {
    guid: files.guid,
    carryFrom: [backup ? backup.items : [], current.items],
  });
  catalog.guids = { ...current.guids, ...catalog.guids };
  catalog.synced = { ...current.synced, ...catalog.synced };
  await saveCatalog(catalog);

  say("「" + name + "」を読み込みました(" + catalog.items.length + " 曲)。"
    + (notYouTube ? "YouTube 以外の " + notYouTube + " 曲は、曲の終わりを記録できませんが、書き出すときはそのまま残します。" : "")
    + (duplicates ? "ID が重なっていた " + duplicates + " 行は読み込んでいません(Unity も読みません)。" : ""), true);
}

async function restoreBackup(text) {
  const { catalog, error, skipped } = parseBackup(text);
  if (!catalog) return say(error, false);

  const current = await loadCatalog();
  if (current.items.length > 0
      && !confirm("いまのリスト(" + current.items.length + " 曲)を、予備の " + catalog.items.length + " 曲で置き換えますか?")) return;
  await saveCatalog(catalog);
  say("予備から戻しました。" + (skipped ? "読めなかった行が " + skipped + " 行ありました。" : ""), true);
}

// 落とされたファイルを見分ける。.asset があればカタログとして読み込み、同じ名前の .browser.json・.asset.meta も使う。
// .browser.json だけなら予備として戻す。
async function importDropped(files) {
  const byName = new Map(files.map((file) => [file.name, file]));
  const assets = files.filter((file) => file.name.endsWith(".asset"));

  if (assets.length > 1) return say("カタログ(.asset)は 1 つずつ落としてください。", false);
  if (assets.length === 1) {
    const name = assets[0].name.slice(0, -".asset".length);
    const problem = checkCatalogName(name);
    if (problem) return say("ファイル名をカタログの名前にできません: " + problem, false);

    const text = async (fileName) => (byName.has(fileName) ? byName.get(fileName).text() : "");
    const meta = /^guid:\s*([0-9a-fA-F]{32})\s*$/m.exec(await text(name + ".asset.meta"));
    return importCatalog(name, {
      asset: await assets[0].text(),
      backup: await text(name + ".browser.json"),
      guid: meta ? meta[1].toLowerCase() : "",
    });
  }

  const backup = files.find((file) => file.name.endsWith(".browser.json"));
  if (backup) return restoreBackup(await backup.text());

  say("読み込めるのは、カタログの .asset か、予備の .browser.json です。", false);
}

function showFolder() {
  $("folder").textContent = !canWriteDirectly
    ? "このブラウザでは直接書き込めません。zip を使ってください。"
    : folder ? "選択中: " + folder.name : "まだ選んでいません";
  $("choose").disabled = !canWriteDirectly;
}

async function start() {
  if (canWriteDirectly) folder = await rememberedFolder();
  showFolder();

  $("name").addEventListener("change", async () => {
    const name = $("name").value;
    const problem = checkCatalogName(name);
    $("name-note").textContent = problem;
    if (!problem) await updateCatalog((catalog) => { catalog.name = name; });
  });

  // まだ選んでいなければ選ぶ画面を出す(取り消されたら AbortError で止まる)。
  async function haveFolder() {
    if (folder) return;
    folder = await chooseFolder();
    showFolder();
  }

  $("choose").addEventListener("click", async () => {
    try {
      const chosen = await chooseFolder();
      const problem = await checkFolder(chosen);
      folder = chosen;
      showFolder();
      say(problem || "Assets フォルダを覚えました。", !problem);
      render(await loadCatalog());
    } catch (error) {
      if (error.name !== "AbortError") say(String(error.message || error), false);
    }
  });

  $("write").addEventListener("click", async () => {
    try {
      await haveFolder();
      if (!(await ensurePermission(folder))) return say("フォルダへの書き込みが許可されませんでした。", false);
      const problem = await checkFolder(folder);
      if (problem && !confirm(problem + "\n\nそれでも書き出しますか?")) return;

      const catalog = await loadCatalog();
      const result = await writeCatalog(folder, catalog,
        (existingGuid, scriptGuid, existingSidecar) => filesFor(catalog, existingGuid, scriptGuid, existingSidecar));
      if (result.ok) await saveCatalog(catalog);
      say(result.message, result.ok);
    } catch (error) {
      if (error.name !== "AbortError") say("書き出せませんでした: " + (error.message || error), false);
    }
  });

  $("list-catalogs").addEventListener("click", async () => {
    try {
      await haveFolder();
      if (!(await ensurePermission(folder))) return say("フォルダの読み取りが許可されませんでした。", false);
      const names = await listCatalogs(folder);
      $("import-name").replaceChildren(...names.map((name) => {
        const option = document.createElement("option");
        option.value = name;
        option.textContent = name;
        return option;
      }));
      $("import-row").hidden = names.length === 0;
      say(names.length ? names.length + " 冊見つかりました。読み込むカタログを選んでください。"
        : "Assets/SmartMediaPlatform_Data/Catalogs にカタログがありません。", names.length > 0);
    } catch (error) {
      if (error.name !== "AbortError") say("カタログを探せませんでした: " + (error.message || error), false);
    }
  });

  $("import").addEventListener("click", async () => {
    try {
      if (!(await ensurePermission(folder))) return say("フォルダの読み取りが許可されませんでした。", false);
      const name = $("import-name").value;
      await importCatalog(name, await readCatalogFiles(folder, name));
    } catch (error) {
      say("読み込めませんでした: " + (error.message || error), false);
    }
  });

  $("zip").addEventListener("click", async () => {
    const catalog = await loadCatalog();
    const files = filesFor(catalog, "");
    await saveCatalog(catalog);
    download(downloadName(catalog.name, "_unity.zip"), buildZip(files, new Date()), "application/zip");
    say("zip を作りました。中の SmartMediaPlatform_Data フォルダを Assets へドラッグしてください。", true);
  });

  $("backup").addEventListener("click", async () => {
    const catalog = await loadCatalog();
    download(downloadName(catalog.name, ".browser.json"), buildBackupJson(catalog), "application/json");
  });

  $("restore").addEventListener("click", () => $("restore-file").click());
  $("restore-file").addEventListener("change", async () => {
    const file = $("restore-file").files[0];
    $("restore-file").value = "";
    if (file) await restoreBackup(await file.text());
  });

  // ファイルをページに落としたら読み込む。ブラウザが落としたファイルを開いてしまわないよう、ページ全体で受ける。
  window.addEventListener("dragover", (event) => {
    event.preventDefault();
    $("drop").classList.add("over");
  });
  window.addEventListener("dragleave", (event) => {
    if (!event.relatedTarget) $("drop").classList.remove("over");
  });
  window.addEventListener("drop", async (event) => {
    event.preventDefault();
    $("drop").classList.remove("over");
    try {
      await importDropped([...event.dataTransfer.files]);
    } catch (error) {
      say("読み込めませんでした: " + (error.message || error), false);
    }
  });

  onCatalogChanged((catalog) => {
    // 入力中に書き換えると、打っている途中の文字が消える。外れたときにまとめて描き直す。
    if (document.activeElement && $("rows").contains(document.activeElement)) {
      document.activeElement.addEventListener("blur", async () => render(await loadCatalog()), { once: true });
      return;
    }
    render(catalog);
  });

  render(await loadCatalog());
}

start();
