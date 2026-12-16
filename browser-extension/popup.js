import { activeTab, addVideo, markSongEnd, nudgeSongEnd, previewSongEnd, videoIdOf } from "./lib/actions.js";
import { clearSongEnd, findByVideo, formatSeconds, removeItem } from "./lib/catalog.js";
import { fillDatalist, KNOWN_GENRES } from "./lib/genres.js";
import { loadCatalog, updateCatalog } from "./lib/store.js";
import { titleFromTabTitle } from "./lib/youtube.js";

const $ = (id) => document.getElementById(id);

let tab = null;
let videoId = "";

async function render(message = "", ok = true) {
  const catalog = await loadCatalog();
  const item = findByVideo(catalog, videoId);

  const marked = catalog.items.filter((entry) => entry.songEndSeconds !== null).length;
  $("count").textContent = catalog.items.length + " 曲(曲の終わり記録済み " + marked + ")";

  fillDatalist($("artists"), catalog.items.map((entry) => entry.artist));
  fillDatalist($("genres"), [...KNOWN_GENRES, ...catalog.items.map((entry) => entry.genre)]);

  if (videoId) {
    $("video-state").textContent = item ? "リストに入っています" : "まだリストにありません";
    $("save").textContent = item ? "変更を保存" : "リストに入れる";
    $("remove").hidden = !item;

    const end = item ? item.songEndSeconds : null;
    $("song-end").textContent = end === null ? "未記録" : formatSeconds(end);
    $("song-end-note").textContent = end !== null && item.videoSecondsAtMark
      ? "動画の長さ " + formatSeconds(item.videoSecondsAtMark)
        + "(曲のあと " + (item.videoSecondsAtMark - end).toFixed(1) + " 秒)"
      : "曲が鳴り終わった瞬間に「いまの位置を記録」を押します。";
    for (const id of ["minus", "plus", "preview", "clear"]) $(id).disabled = end === null;
  }

  $("message").textContent = message;
  $("message").className = "message " + (message ? (ok ? "ok" : "bad") : "");
}

function fieldValues() {
  return { title: $("title").value, artist: $("artist").value, genre: $("genre").value };
}

async function run(action) {
  const buttons = document.querySelectorAll("button");
  for (const button of buttons) button.disabled = true;

  let result;
  try {
    result = await action();
  } catch (error) {
    result = { ok: false, message: String(error && error.message ? error.message : error) };
  }

  for (const button of buttons) button.disabled = false;
  await render(result.message, result.ok);
}

async function start() {
  tab = await activeTab();
  videoId = videoIdOf(tab);

  $("not-video").hidden = !!videoId;
  $("video").hidden = !videoId;

  if (videoId) {
    const item = findByVideo(await loadCatalog(), videoId);
    $("title").value = item ? item.title : titleFromTabTitle(tab.title);
    $("artist").value = item ? item.artist : "";
    $("genre").value = item ? item.genre : "";
  }

  $("save").addEventListener("click", () => run(() => addVideo(tab, fieldValues())));
  // ボタンは動画 ID で探し、書き換えはカタログの ID で行う(Unity から読み込んだ曲は 2 つが違う)。
  const itemId = async () => (findByVideo(await loadCatalog(), videoId) || {}).id;

  $("remove").addEventListener("click", () => run(async () => {
    const id = await itemId();
    await updateCatalog((catalog) => removeItem(catalog, id));
    return { ok: true, message: "リストから外しました。" };
  }));
  $("mark").addEventListener("click", () => run(async () => {
    if (!findByVideo(await loadCatalog(), videoId)) await addVideo(tab, fieldValues());
    return markSongEnd(tab);
  }));
  $("minus").addEventListener("click", () => run(async () => nudgeSongEnd(await itemId(), -0.5)));
  $("plus").addEventListener("click", () => run(async () => nudgeSongEnd(await itemId(), 0.5)));
  $("preview").addEventListener("click", () => run(() => previewSongEnd(tab)));
  $("clear").addEventListener("click", () => run(async () => {
    const id = await itemId();
    await updateCatalog((catalog) => clearSongEnd(catalog, id));
    return { ok: true, message: "曲の終わりの記録を消しました。" };
  }));
  $("open-manager").addEventListener("click", () => chrome.runtime.openOptionsPage());

  await render();
}

start();
