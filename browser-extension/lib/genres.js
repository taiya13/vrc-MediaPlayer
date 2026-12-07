// 入力欄の候補。Unity 側 GenreDictionary の名前と同じにしておくと、
// Catalog Builder の自動判定やジャンルの絞り込みとそのまま噛み合う。
export const KNOWN_GENRES = [
  "J-POP", "K-POP", "Rock", "Metal", "EDM", "House", "Trance", "Dubstep", "Drum & Bass",
  "Hardcore", "Lo-fi", "Jazz", "Classical", "Orchestra", "Piano", "Game Music", "Anime",
  "Vocaloid", "Soundtrack", "Epic", "Remix", "Cover", "Live",
];

export function fillDatalist(datalist, values) {
  datalist.replaceChildren(...[...new Set(values.filter(Boolean))].sort().map((value) => {
    const option = document.createElement("option");
    option.value = value;
    return option;
  }));
}
