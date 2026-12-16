// Unity プロジェクトの Assets フォルダへ直接書き込む(File System Access API)。
// 選んだフォルダは IndexedDB に覚えておき、次からは「書き込んでよいか」の確認だけで済む。

import {
  catalogFileNames, CATALOG_FOLDER, entriesSignature, MEDIA_CATALOG_SCRIPT_GUID, parseCatalogAsset, toEntries,
} from "./unity.js";

const DB_NAME = "smp-catalog-maker";
const STORE = "handles";
const KEY = "assets";

function openDb() {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open(DB_NAME, 1);
    request.onupgradeneeded = () => request.result.createObjectStore(STORE);
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}

async function withStore(mode, work) {
  const db = await openDb();
  try {
    return await new Promise((resolve, reject) => {
      const tx = db.transaction(STORE, mode);
      const request = work(tx.objectStore(STORE));
      tx.oncomplete = () => resolve(request ? request.result : undefined);
      tx.onerror = () => reject(tx.error);
    });
  } finally {
    db.close();
  }
}

export async function rememberedFolder() {
  try {
    return (await withStore("readonly", (store) => store.get(KEY))) || null;
  } catch {
    return null;
  }
}

export async function chooseFolder() {
  const handle = await window.showDirectoryPicker({ id: "unity-assets", mode: "readwrite" });
  await withStore("readwrite", (store) => store.put(handle, KEY));
  return handle;
}

// 覚えておいたフォルダは、ブラウザを開き直すと許可が外れている。中を見る前に必ず取り直す
// (ボタンを押した直後でないと確認の画面を出せないので、クリックの処理の最初で呼ぶ)。
export async function ensurePermission(handle) {
  if ((await handle.queryPermission({ mode: "readwrite" })) === "granted") return true;
  return (await handle.requestPermission({ mode: "readwrite" })) === "granted";
}

// 書き出す前の確認。問題があれば理由を返す(空文字なら書いてよい)。
export async function checkFolder(handle) {
  if (handle.name !== "Assets") {
    return "選んだフォルダは「" + handle.name + "」です。Unity プロジェクトの「Assets」フォルダを選んでください。";
  }
  if (!(await hasEntry(handle, "SmartMediaPlatform", "directory"))) {
    return "この Assets には SmartMediaPlatform が入っていません。プレイヤーを入れたプロジェクトの Assets を選んでください。";
  }
  return "";
}

async function catalogsFolder(handle, create) {
  let folder = handle;
  for (const part of CATALOG_FOLDER.split("/")) {
    folder = await folder.getDirectoryHandle(part, { create });
  }
  return folder;
}

// Catalogs にあるカタログの名前(.asset を除いた部分)。フォルダがまだ無ければ空。
export async function listCatalogs(handle) {
  let folder;
  try {
    folder = await catalogsFolder(handle, false);
  } catch {
    return [];
  }
  const names = [];
  for await (const [name, entry] of folder.entries()) {
    if (entry.kind === "file" && name.endsWith(".asset")) names.push(name.slice(0, -".asset".length));
  }
  return names.sort((a, b) => a.localeCompare(b, "ja"));
}

// 1 冊ぶんのファイルを読む。無いファイルは空文字。
export async function readCatalogFiles(handle, name) {
  const folder = await catalogsFolder(handle, false);
  const names = catalogFileNames(name);
  return {
    asset: await readText(folder, names.asset),
    sidecar: await readText(folder, names.sidecar),
    backup: await readText(folder, names.backup),
    guid: await readMetaGuid(folder, names.meta),
  };
}

// 書き込む。Unity 側に同じ名前のカタログがあるときは、拡張機能が最後に読んだ(または書いた)中身から
// 変わっていない場合だけ上書きする。Unity の Catalog Builder で直した分を消さないため。
// .asset.meta が既にあれば、その guid を使い続けて書き換えない(シーンからの参照を保つため)。
export async function writeCatalog(handle, catalog, makeFiles) {
  if (!(await ensurePermission(handle))) return { ok: false, message: "フォルダへの書き込みが許可されませんでした。" };

  const folder = await catalogsFolder(handle, true);
  const names = catalogFileNames(catalog.name);

  const current = await readText(folder, names.asset);
  if (current) {
    const { entries, error } = parseCatalogAsset(current);
    if (!entries) return { ok: false, message: "「" + names.asset + "」を上書きしませんでした。" + error };

    const known = catalog.synced[catalog.name];
    if (!known) {
      return {
        ok: false,
        message: "Unity 側に「" + names.asset + "」があります。上書きしないよう止めました。"
          + "先に「読み込む」で取り込むか、カタログの名前を変えてください。",
      };
    }
    if (entriesSignature(entries) !== known) {
      return {
        ok: false,
        message: "「" + names.asset + "」は、最後に読み込んだあと Unity 側で変更されています。"
          + "上書きしないよう止めました。もう一度「読み込む」で取り込んでから直してください。",
      };
    }
  }

  // アセットがどのスクリプトのものかは guid で指す。決め打ちにせず、このプロジェクトの .meta から読む
  // (入れ方によってはリポジトリと違う guid になっていて、決め打ちだと「Missing (Mono Script)」になる)。
  const scriptGuid = await findScriptGuid(handle);
  if (!scriptGuid) {
    return {
      ok: false,
      message: "この Assets の中に MediaCatalogAsset.cs.meta が見つかりませんでした。"
        + "プレイヤーを入れたプロジェクトの Assets を選んでください。",
    };
  }

  const existingGuid = await readMetaGuid(folder, names.meta);
  const files = makeFiles(existingGuid, scriptGuid, await readText(folder, names.sidecar));

  for (const file of files) {
    const fileName = file.path.split("/").pop();
    if (fileName === names.meta && existingGuid) continue;
    await writeText(folder, fileName, file.content);
  }
  catalog.synced[catalog.name] = entriesSignature(toEntries(catalog));

  const note = scriptGuid === MEDIA_CATALOG_SCRIPT_GUID
    ? ""
    : "(このプロジェクトの MediaCatalogAsset の guid はリポジトリと違いました: " + scriptGuid + ")";
  return { ok: true, message: "書き出しました: Assets/" + CATALOG_FOLDER + "/" + names.asset + note, scriptGuid };
}

const SCRIPT_META = "MediaCatalogAsset.cs.meta";
const SCRIPT_FOLDER = ["SmartMediaPlatform", "Catalog", "Assets"];

// いつもの場所を先に見て、無ければ Assets の中を探す(フォルダを動かしていても見つかるように)。
export async function findScriptGuid(assets) {
  try {
    let folder = assets;
    for (const part of SCRIPT_FOLDER) folder = await folder.getDirectoryHandle(part);
    const guid = await readMetaGuid(folder, SCRIPT_META);
    if (guid) return guid;
  } catch {
    // いつもの場所に無い。下で探す。
  }

  const queue = [assets];
  for (let visited = 0; queue.length > 0 && visited < 5000; visited++) {
    const folder = queue.shift();
    for await (const [name, entry] of folder.entries()) {
      if (entry.kind === "file" && name === SCRIPT_META) {
        const guid = await readMetaGuid(folder, name);
        if (guid) return guid;
      } else if (entry.kind === "directory" && !name.startsWith(".") && name !== "SmartMediaPlatform_Data") {
        queue.push(entry);
      }
    }
  }
  return "";
}

async function hasEntry(folder, name, kind) {
  try {
    if (kind === "directory") await folder.getDirectoryHandle(name);
    else await folder.getFileHandle(name);
    return true;
  } catch {
    return false;
  }
}

async function readMetaGuid(folder, name) {
  const match = /^guid:\s*([0-9a-fA-F]{32})\s*$/m.exec(await readText(folder, name));
  return match ? match[1].toLowerCase() : "";
}

async function readText(folder, name) {
  try {
    return await (await (await folder.getFileHandle(name)).getFile()).text();
  } catch {
    return "";
  }
}

async function writeText(folder, name, content) {
  const writable = await (await folder.getFileHandle(name, { create: true })).createWritable();
  await writable.write(content);
  await writable.close();
}
