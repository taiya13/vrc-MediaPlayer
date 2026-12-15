using System.Collections.Generic;
using SmartMediaPlatform.Catalog;

namespace SmartMediaPlatform.CatalogBuilder
{
    /// <summary>
    /// <b>編集中のカタログ 1 冊。</b>Phase6-1。
    ///
    /// <b>Unity にも VRChat にも依存しません。</b>
    /// <c>EditorWindow</c> は「これを表示して押された操作を伝える」だけの入れ物にし、
    /// <b>判断はすべてここへ寄せて EditMode で検証します</b>
    /// (Phase5 の <c>PlaybackModel</c> / <c>ListScrollModel</c> と同じ考え方)。
    ///
    /// <b>ここが持つ判断は 3 つだけ</b>です:
    /// <list type="bullet">
    /// <item>ID が重なっていないか(重なると再生側で別のものを指す)</item>
    /// <item>完成しているものだけを再生側へ渡す</item>
    /// <item>取り込んだものを、既存とどう混ぜるか</item>
    /// </list>
    ///
    /// URL の形が正しいかは<b>見ません</b>。何が正しい URL かは
    /// 取り込み元(YouTube / CSV / 手入力)によって違うので、
    /// <see cref="ICatalogImporter"/> 側の仕事です。
    /// </summary>
    public sealed class CatalogDraft
    {
        private readonly List<CatalogDraftItem> _items = new List<CatalogDraftItem>();

        /// <summary>このカタログの出どころ(アセットに書き残す説明)。</summary>
        public string SourceDescription = "Catalog Builder";

        public int Count { get { return _items.Count; } }

        public CatalogDraftItem GetAt(int index)
        {
            if (index < 0 || index >= _items.Count) return null;
            return _items[index];
        }

        public IReadOnlyList<CatalogDraftItem> Items { get { return _items; } }

        // ───────── 足す・消す・並べ替える ─────────

        /// <summary>空の 1 件を足す。返すのは足した位置。</summary>
        public int Add()
        {
            return Add(new CatalogDraftItem());
        }

        public int Add(CatalogDraftItem item)
        {
            if (item == null) return -1;

            _items.Add(item);
            return _items.Count - 1;
        }

        public bool RemoveAt(int index)
        {
            if (index < 0 || index >= _items.Count) return false;

            _items.RemoveAt(index);
            return true;
        }

        public void Clear()
        {
            _items.Clear();
        }

        /// <summary><paramref name="index"/> の 1 つ上 / 下と入れ替える。</summary>
        public bool Move(int index, int delta)
        {
            int target = index + delta;
            if (index < 0 || index >= _items.Count) return false;
            if (target < 0 || target >= _items.Count) return false;

            var moved = _items[index];
            _items[index] = _items[target];
            _items[target] = moved;
            return true;
        }

        /// <summary>
        /// <b>中身を、渡した並びに入れ替える。</b>2026-12-15。
        /// <paramref name="order"/> は「新しい順に、元の位置を並べたもの」
        /// (<see cref="CatalogSortOrder.Apply"/> の結果をそのまま渡せる)。
        /// 全部の位置がちょうど 1 回ずつ入っていなければ、何もせず false(曲が消えたり増えたりしないように)。
        /// </summary>
        public bool ApplyOrder(int[] order)
        {
            if (order == null || order.Length != _items.Count) return false;

            var seen = new bool[_items.Count];
            for (int i = 0; i < order.Length; i++)
            {
                int at = order[i];
                if (at < 0 || at >= _items.Count || seen[at]) return false;
                seen[at] = true;
            }

            var reordered = new List<CatalogDraftItem>(_items.Count);
            for (int i = 0; i < order.Length; i++) reordered.Add(_items[order[i]]);

            _items.Clear();
            _items.AddRange(reordered);
            return true;
        }

        /// <summary>
        /// <b>選んだ曲をまとめて、<paramref name="insertAt"/> の位置へ動かす。</b>2026-12-15。
        /// 選んだ曲どうしの並びは保ちます。<paramref name="insertAt"/> は「動かす前の並び」での位置で、
        /// その位置にある曲の前に入ります(<see cref="Count"/> なら末尾)。
        /// 返すのは、動かしたあとの先頭の位置(動かせなければ -1)。
        /// </summary>
        public int MoveItemsTo(int[] positions, int insertAt)
        {
            bool[] picked = Picked(positions);
            if (picked == null) return -1;
            if (insertAt < 0) insertAt = 0;
            if (insertAt > _items.Count) insertAt = _items.Count;

            var moving = new List<CatalogDraftItem>();
            var rest = new List<CatalogDraftItem>();
            int restInsert = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                if (picked[i]) moving.Add(_items[i]);
                else
                {
                    rest.Add(_items[i]);
                    if (i < insertAt) restInsert++;
                }
            }

            rest.InsertRange(restInsert, moving);
            _items.Clear();
            _items.AddRange(rest);
            return restInsert;
        }

        /// <summary>
        /// 選んだ曲をまとめて 1 つ上(<paramref name="delta"/> = -1)か下(+1)へ。
        /// すでに端にある曲は動かず、ほかの選んだ曲はその隣まで詰めます。動いたら true。
        /// </summary>
        public bool MoveItemsBy(int[] positions, int delta)
        {
            bool[] picked = Picked(positions);
            if (picked == null || (delta != -1 && delta != 1)) return false;

            bool moved = false;
            int count = _items.Count;
            for (int step = 0; step < count; step++)
            {
                int i = delta < 0 ? step : count - 1 - step;
                int target = i + delta;
                if (!picked[i] || target < 0 || target >= count || picked[target]) continue;

                var item = _items[i];
                _items[i] = _items[target];
                _items[target] = item;
                picked[target] = true;
                picked[i] = false;
                moved = true;
            }
            return moved;
        }

        private bool[] Picked(int[] positions)
        {
            if (positions == null || positions.Length == 0) return null;

            var picked = new bool[_items.Count];
            bool any = false;
            for (int i = 0; i < positions.Length; i++)
            {
                int at = positions[i];
                if (at < 0 || at >= _items.Count) continue;
                picked[at] = true;
                any = true;
            }
            return any ? picked : null;
        }

        /// <summary>複製して真下に置く。似た項目を続けて作るときに使う。</summary>
        public int Duplicate(int index)
        {
            var source = GetAt(index);
            if (source == null) return -1;

            var copy = source.Clone();
            copy.Id = MakeUniqueId(copy.Id);

            _items.Insert(index + 1, copy);
            return index + 1;
        }

        // ───────── ID ─────────

        public int IndexOfId(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return -1;

            string wanted = id.Trim();
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Id != null && _items[i].Id.Trim() == wanted) return i;
            }
            return -1;
        }

        /// <summary>
        /// <paramref name="wanted"/> がすでにあれば「-2」「-3」…と後ろを足して空きを探す。
        /// 空なら <c>media-1</c> から順に付ける。
        /// </summary>
        public string MakeUniqueId(string wanted)
        {
            string baseId = string.IsNullOrWhiteSpace(wanted) ? "media" : wanted.Trim();

            if (IndexOfId(baseId) < 0) return baseId;

            for (int suffix = 2; suffix < 10000; suffix++)
            {
                string candidate = baseId + "-" + suffix;
                if (IndexOfId(candidate) < 0) return candidate;
            }
            return baseId;
        }

        /// <summary>
        /// 重なっている ID の一覧。
        /// <b>重なったまま焼くと、再生側が別のものを指します。</b>
        /// </summary>
        public string[] FindDuplicateIds()
        {
            var seen = new List<string>();
            var duplicates = new List<string>();

            for (int i = 0; i < _items.Count; i++)
            {
                string id = _items[i].Id;
                if (string.IsNullOrWhiteSpace(id)) continue;

                id = id.Trim();
                if (seen.Contains(id))
                {
                    if (!duplicates.Contains(id)) duplicates.Add(id);
                    continue;
                }
                seen.Add(id);
            }

            return duplicates.ToArray();
        }

        // ───────── 状態 ─────────

        /// <summary>再生側へ渡せる件数。</summary>
        public int CompleteCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _items.Count; i++)
                {
                    if (_items[i].IsComplete) count++;
                }
                return count;
            }
        }

        /// <summary>そのまま焼いてよいか(重複が無く、1 件以上そろっている)。</summary>
        public bool CanBuild
        {
            get { return CompleteCount > 0 && FindDuplicateIds().Length == 0; }
        }

        /// <summary>
        /// <b>完成しているものだけ</b>を再生側の形で返す。
        /// 作りかけは黙って落とします(不完全なものを再生側へ流さないため)。
        /// </summary>
        public MediaItem[] ToMediaItems()
        {
            var result = new List<MediaItem>();

            for (int i = 0; i < _items.Count; i++)
            {
                MediaItem item = _items[i].ToMediaItem();
                if (item != null) result.Add(item);
            }
            return result.ToArray();
        }

        // ───────── 取り込み ─────────

        /// <summary>
        /// そのまま足す。同じ ID があれば<b>ずらして別物として入れます</b>。
        ///
        /// <b>Phase6-4 で窓の選択肢から外しました。</b>
        /// 同じチャンネルを 2 回取り込むと同じ曲が <c>abc</c> と <c>abc-2</c> で並び、
        /// ワールドの一覧が二重になってしまうためです。
        /// 意図して複製したいときのために残してあります。
        /// </summary>
        public const int MergeAppend = 0;

        /// <summary>同じ ID があれば上書き、無ければ足す。</summary>
        public const int MergeUpdate = 1;

        /// <summary>いまの中身を捨てて入れ替える。</summary>
        public const int MergeReplace = 2;

        /// <summary>
        /// 同じ ID があれば<b>何もしない</b>、無ければ足す。Phase6-4 の既定。
        ///
        /// 同じチャンネルを取り込み直すのはよくあることで、
        /// そのときに<b>増えた分だけが入る</b>のがいちばん素直な動きです。
        /// </summary>
        public const int MergeSkip = 3;

        /// <summary>
        /// 取り込んだものを混ぜる。
        ///
        /// <b>混ぜ方をここ 1 か所に集めてあります。</b>
        /// 取り込み元がどれだけ増えても、混ぜ方はこのメソッドだけで済みます。
        ///
        /// <b>同じ ID は二重に入りません</b>(<see cref="MergeAppend"/> を除く)。
        /// ID が重なったまま焼くと、再生側が別のものを指します。
        /// </summary>
        /// <returns>足した / 上書きした件数(<b>飛ばしたぶんは数えません</b>)。</returns>
        public int Merge(IReadOnlyList<CatalogDraftItem> incoming, int mode)
        {
            if (incoming == null) return 0;

            if (mode == MergeReplace) _items.Clear();

            int changed = 0;

            for (int i = 0; i < incoming.Count; i++)
            {
                CatalogDraftItem item = incoming[i];
                if (item == null) continue;

                if (mode == MergeUpdate || mode == MergeSkip)
                {
                    int existing = IndexOfId(item.Id);
                    if (existing >= 0)
                    {
                        // 飛ばすときは、手で足した関連や書き直した見出しを残す。
                        if (mode == MergeSkip) continue;

                        // 上書きするときも、手で足した関連だけは引き継ぐ。
                        // 取り込み元は関連を知らないので、ここで消すと
                        // 「更新したらおすすめが消えた」になる。
                        CatalogDraftItem replacement = item.Clone();
                        replacement.RelatedIds = KeepRelated(_items[existing], replacement);

                        _items[existing] = replacement;
                        changed++;
                        continue;
                    }
                }

                var copy = item.Clone();

                // 同じ ID が並ぶと再生側が別のものを指すので、必ずずらす。
                if (mode == MergeAppend) copy.Id = MakeUniqueId(copy.Id);

                _items.Add(copy);
                changed++;
            }

            return changed;
        }

        /// <summary>上書きのとき、取り込み元が持っていない関連は前のものを残す。</summary>
        private static string[] KeepRelated(CatalogDraftItem old, CatalogDraftItem incoming)
        {
            if (incoming.RelatedIds != null && incoming.RelatedIds.Length > 0)
            {
                return incoming.RelatedIds;
            }
            return old != null && old.RelatedIds != null ? old.RelatedIds : new string[0];
        }

        /// <summary>
        /// <paramref name="incoming"/> のうち、まだ入っていないものの件数。
        /// 窓が「N 件が増えます」と出すために使います。
        /// </summary>
        public int CountNew(IReadOnlyList<CatalogDraftItem> incoming)
        {
            if (incoming == null) return 0;

            var seen = new List<string>();
            int count = 0;

            for (int i = 0; i < incoming.Count; i++)
            {
                CatalogDraftItem item = incoming[i];
                if (item == null || string.IsNullOrWhiteSpace(item.Id)) continue;

                string id = item.Id.Trim();
                if (seen.Contains(id)) continue;

                seen.Add(id);
                if (IndexOfId(id) < 0) count++;
            }
            return count;
        }

        /// <summary>既存のカタログを読み込んで編集対象にする。</summary>
        public void LoadFrom(IReadOnlyList<MediaItem> items)
        {
            _items.Clear();
            if (items == null) return;

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == null) continue;
                _items.Add(new CatalogDraftItem(items[i]));
            }
        }
    }
}
