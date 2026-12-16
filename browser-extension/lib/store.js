// カタログの保存場所(chrome.storage.local)。sync は容量の上限が厳しいので使わない。

import { emptyCatalog, normalizeCatalog } from "./catalog.js";

const KEY = "catalog";

export async function loadCatalog() {
  const stored = await chrome.storage.local.get(KEY);
  // 古い形(version 1)で保存されていても、ここで今の形に読み替える。
  return normalizeCatalog(stored[KEY]).catalog || emptyCatalog();
}

export async function saveCatalog(catalog) {
  await chrome.storage.local.set({ [KEY]: catalog });
}

// 読んで、書き換えて、書く。書き換え関数の戻り値をそのまま返す。
export async function updateCatalog(change) {
  const catalog = await loadCatalog();
  const result = change(catalog);
  await saveCatalog(catalog);
  return result;
}

export function onCatalogChanged(listener) {
  chrome.storage.onChanged.addListener((changes, area) => {
    if (area === "local" && changes[KEY]) listener(normalizeCatalog(changes[KEY].newValue).catalog || emptyCatalog());
  });
}
