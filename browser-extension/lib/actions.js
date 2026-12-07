// ポップアップとキーボードショートカットの両方から使う操作。

import { findItem, setSongEnd, upsertItem, checkSongEnd } from "./catalog.js";
import { loadCatalog, updateCatalog } from "./store.js";
import { parseVideoId, titleFromTabTitle } from "./youtube.js";

// 見る秒数。「曲の終わり」を確かめるとき、この秒数だけ手前から流す。
export const PREVIEW_LEAD_SECONDS = 5;

export async function activeTab() {
  const [tab] = await chrome.tabs.query({ active: true, lastFocusedWindow: true });
  return tab || null;
}

export function videoIdOf(tab) {
  return tab && tab.url ? parseVideoId(tab.url) : "";
}

// ページの中で動く。外の変数は使えない(chrome.scripting が関数の本文だけを送るため)。
function readPlayerInPage() {
  const video = document.querySelector("video.html5-main-video")
    || document.querySelector("#movie_player video")
    || document.querySelector("video");
  if (!video) return { found: false };

  // YouTube の画面の作りに頼っている。見つからなければ「広告ではない」とみなす。
  const ad = !!document.querySelector(".html5-video-player.ad-showing");
  return { found: true, ad, time: video.currentTime, duration: video.duration, paused: video.paused };
}

function seekInPage(seconds) {
  const video = document.querySelector("video.html5-main-video")
    || document.querySelector("#movie_player video")
    || document.querySelector("video");
  if (!video) return false;
  video.currentTime = Math.max(0, seconds);
  video.play();
  return true;
}

export async function readPlayer(tabId) {
  try {
    const [result] = await chrome.scripting.executeScript({ target: { tabId }, func: readPlayerInPage });
    return result && result.result ? result.result : { found: false };
  } catch (error) {
    return { found: false, error: String(error && error.message ? error.message : error) };
  }
}

async function seek(tabId, seconds) {
  const [result] = await chrome.scripting.executeScript({ target: { tabId }, func: seekInPage, args: [seconds] });
  return !!(result && result.result);
}

// 返すのは { ok, message, item }。message はそのまま画面に出す。

export async function addVideo(tab, fields = {}) {
  const id = videoIdOf(tab);
  if (!id) return fail("YouTube の動画ページではありません。");

  const player = await readPlayer(tab.id);
  const duration = player.found && Number.isFinite(player.duration) && !player.ad ? player.duration : 0;
  const now = new Date().toISOString();

  const item = await updateCatalog((catalog) => {
    const isNew = !findItem(catalog, id);
    const title = fields.title !== undefined ? fields.title : (isNew ? titleFromTabTitle(tab.title) : undefined);
    return upsertItem(catalog, { ...fields, id, title, durationSeconds: duration }, now);
  });
  return { ok: true, message: "リストに入れました。", item };
}

export async function markSongEnd(tab) {
  const id = videoIdOf(tab);
  if (!id) return fail("YouTube の動画ページではありません。");

  const player = await readPlayer(tab.id);
  if (!player.found) return fail("動画が見つかりませんでした。ページを読み込み直してください。");
  if (player.ad) return fail("広告の再生中です。本編に戻ってから押してください。");

  const now = new Date().toISOString();
  return updateCatalog((catalog) => {
    const title = findItem(catalog, id) ? undefined : titleFromTabTitle(tab.title);
    upsertItem(catalog, { id, title, durationSeconds: player.duration }, now);
    const problem = setSongEnd(catalog, id, player.time, player.duration, now);
    const item = findItem(catalog, id);
    return problem ? { ok: false, message: problem, item } : { ok: true, message: "曲の終わりを記録しました。", item };
  });
}

export async function nudgeSongEnd(id, deltaSeconds) {
  return updateCatalog((catalog) => {
    const item = findItem(catalog, id);
    if (!item || item.songEndSeconds === null) return fail("まだ曲の終わりが記録されていません。");

    const next = Math.round((item.songEndSeconds + deltaSeconds) * 10) / 10;
    const problem = checkSongEnd(next, item.videoSecondsAtMark);
    if (problem) return { ok: false, message: problem, item };

    item.songEndSeconds = next;
    item.markedAt = new Date().toISOString();
    return { ok: true, message: "", item };
  });
}

export async function previewSongEnd(tab) {
  const id = videoIdOf(tab);
  const catalog = await loadCatalog();
  const item = findItem(catalog, id);
  if (!item || item.songEndSeconds === null) return fail("まだ曲の終わりが記録されていません。");

  const ok = await seek(tab.id, item.songEndSeconds - PREVIEW_LEAD_SECONDS);
  return ok
    ? { ok: true, message: PREVIEW_LEAD_SECONDS + " 秒前から流しています。", item }
    : fail("動画が見つかりませんでした。");
}

function fail(message) {
  return { ok: false, message, item: null };
}
