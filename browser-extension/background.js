// キーボードショートカット。ポップアップを開かずに使えるので、聴きながら押せる。
// 結果はツールバーのアイコンに小さく出す(成功 = 緑の OK、失敗 = 赤の !)。

import { activeTab, addVideo, markSongEnd } from "./lib/actions.js";

chrome.commands.onCommand.addListener(async (command) => {
  const tab = await activeTab();
  if (!tab) return;

  let result;
  if (command === "add-video") result = await addVideo(tab);
  else if (command === "mark-song-end") result = await markSongEnd(tab);
  else return;

  await showBadge(tab.id, result);
});

async function showBadge(tabId, result) {
  await chrome.action.setBadgeBackgroundColor({ tabId, color: result.ok ? "#1a7f37" : "#cf222e" });
  await chrome.action.setBadgeText({ tabId, text: result.ok ? "OK" : "!" });
  await chrome.action.setTitle({ tabId, title: result.message });
  setTimeout(() => {
    chrome.action.setBadgeText({ tabId, text: "" }).catch(() => {});
    chrome.action.setTitle({ tabId, title: "カタログ作り" }).catch(() => {});
  }, 4000);
}
