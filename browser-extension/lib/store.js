// カタログの保存場所(chrome.storage.local)。sync は容量の上限が厳しいので使わない。

import { emptyCatalog } from "./catalog.js";

const KEY = "catalog";

export async function loadCatalog() {
  const stored = await chrome.storage.local.get(KEY);
  const catalog = stored[KEY];
  return catalog && Array.isArray(catalog.items) ? catalog : emptyCatalog();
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
    if (area === "local" && changes[KEY]) listener(changes[KEY].newValue || emptyCatalog());
  });
}
