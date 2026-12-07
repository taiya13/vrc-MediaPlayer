// YouTube の URL から動画 ID を取り出す。Unity 側の YouTubeUrlParser と同じく、
// 受け付けるのは「動画 1 本」だけ(再生リストやチャンネルは展開しない)。

const ID_PATTERN = /^[A-Za-z0-9_-]{11}$/;

export function parseVideoId(url) {
  let parsed;
  try {
    parsed = new URL(url);
  } catch {
    return "";
  }

  const host = parsed.hostname.toLowerCase();

  if (host === "youtu.be") {
    return validId(parsed.pathname.split("/")[1]);
  }

  if (host !== "youtube.com" && !host.endsWith(".youtube.com")) return "";

  if (parsed.pathname === "/watch") {
    return validId(parsed.searchParams.get("v"));
  }

  const segments = parsed.pathname.split("/").filter(Boolean);
  if (segments.length >= 2 && (segments[0] === "shorts" || segments[0] === "live" || segments[0] === "embed")) {
    return validId(segments[1]);
  }

  return "";
}

export function watchUrl(videoId) {
  return "https://www.youtube.com/watch?v=" + videoId;
}

// タブの見出しから曲名の下書きを作る。ブックマークがページ名を覚えるのと同じで、
// あなたが開いているタブの名前を、あなたが押したときに 1 回読むだけ(裏で取りに行かない)。
export function titleFromTabTitle(tabTitle) {
  if (!tabTitle) return "";
  return tabTitle
    .replace(/^\(\d+\+?\)\s*/, "")
    .replace(/\s*-\s*YouTube( Music)?\s*$/, "")
    .trim();
}

function validId(candidate) {
  return candidate && ID_PATTERN.test(candidate) ? candidate : "";
}
