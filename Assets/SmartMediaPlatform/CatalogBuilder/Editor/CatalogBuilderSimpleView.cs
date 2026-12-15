#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SmartMediaPlatform.Catalog;
using SmartMediaPlatform.Catalog.Assets;
using UnityEditor;
using UnityEngine;

namespace SmartMediaPlatform.CatalogBuilder.EditorTools
{
    /// <summary>
    /// <b>Catalog Builder の「ふだんの画面」。</b>Phase7-3。
    ///
    /// <b>なぜ分けたのか</b><br/>
    /// これまでの画面は<b>開発ツールの形</b>でした。一覧・編集・まとめて直す・
    /// 取り込み・絞り込み・並べ替えが<b>全部いちどに見えている</b>ので、
    /// 「YouTube の URL を貼って曲を足したいだけ」の人には、
    /// <b>どこから触ればよいのかが分かりません</b>。
    ///
    /// ここでやることを 1 つに絞ります —— <b>URL を貼って、選んで、足す。</b>
    /// それ以外(1 件ずつの編集・まとめて直す・並べ替え)は
    /// <b>「くわしく」に入れて畳みます</b>。機能は 1 つも減らしていません。
    ///
    /// <b>Apple Music / Spotify / YouTube Music から採った考え方</b>
    /// <list type="number">
    /// <item><b>いま何をする番かを、常に 1 か所で示す。</b>
    ///       ① 取得 → ② 選ぶ → ③ 足す → ④ ワールドへ。
    ///       済んだ番号は色を落とし、いまの番号だけを明るくします</item>
    /// <item><b>次に押すボタンは、いつも 1 つだけ大きい。</b>
    ///       選択肢が同じ大きさで並ぶと、どれが本筋か分かりません</item>
    /// <item><b>取れたものは表ではなくカードで見せる。</b>
    ///       曲を選ぶのは<b>絵</b>でする作業です。文字の行で出すと、
    ///       知らない曲は名前を読むしかありません</item>
    /// <item><b>設定は既定のまま使えるようにして、畳んでおく。</b>
    ///       開かなくても正しく動くものは、開かせない</item>
    /// </list>
    /// </summary>
    public sealed partial class CatalogBuilderWindow
    {
        // ───────── ふだんの画面の状態 ─────────

        /// <summary>表を並べた画面(今までの形)を出すか。</summary>
        private bool _expertMode;

        private Vector2 _simpleScroll;
        private bool _showImportOptions;

        // カード 1 枚の大きさ。絵は 16:9。
        private const float CardWidth = 190f;
        private const float CardGap = 10f;

        // ───────── 上のバー ─────────

        private void DrawModeBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            GUILayout.Label(
                _asset != null ? _asset.name : "カタログ未選択",
                EditorStyles.toolbarButton, GUILayout.Width(180f));

            if (_expertMode)
            {
                var hint = new GUIStyle(EditorStyles.miniLabel);
                hint.normal.textColor = MutedText();
                GUILayout.Label("表の画面(慣れた人向け)", hint);
            }

            GUILayout.FlexibleSpace();

            bool expert = GUILayout.Toggle(
                _expertMode, _expertMode ? "ふだんの画面に戻る" : "表で細かく編集",
                EditorStyles.toolbarButton, GUILayout.Width(120f));

            if (expert != _expertMode)
            {
                _expertMode = expert;
                GUI.FocusControl(null);
            }

            EditorGUILayout.EndHorizontal();
        }

        // ───────── ふだんの画面 ─────────
        //
        // 2026-12-07 に組み直しました。上から
        //   1. いまの状態(何曲・ワールドに反映済みか)と「ワールドへ反映」
        //   2. 曲を足す(URL を貼る → 選ぶ → 足す)
        //   3. 入っている曲(探す・ジャンルを付ける・消す)
        // の 3 つだけです。
        //
        // <b>ふだんの画面では、変えたらすぐ保存します。</b>以前は「足す」のあと保存が要るのに
        // 保存ボタンがこの画面に無く、そのまま「ワールドへ反映」を押すと
        // <b>足した曲が入らないまま焼かれていました</b>。

        private void DrawSimpleFlow()
        {
            _simpleScroll = EditorGUILayout.BeginScrollView(_simpleScroll);

            EditorGUILayout.Space(6f);

            if (_asset == null)
            {
                DrawStepPickCatalog();
                EditorGUILayout.EndScrollView();
                return;
            }

            DrawStatusCard();
            EditorGUILayout.Space(12f);

            DrawSectionTitle("曲を足す");
            DrawStepFetch();

            if (!_selection.IsEmpty)
            {
                EditorGUILayout.Space(10f);
                DrawStepChoose();
            }

            EditorGUILayout.Space(16f);
            DrawLibrary();

            EditorGUILayout.Space(12f);
            EditorGUILayout.EndScrollView();
        }

        private static void DrawSectionTitle(string text)
        {
            var style = new GUIStyle(EditorStyles.boldLabel);
            style.fontSize = 13;
            GUILayout.Label(text, style);
        }

        /// <summary>
        /// <b>いまの状態と、ワールドへ反映するボタン。</b>いちばん上に置きます。
        /// 「足したのにワールドに出ない」のほとんどは反映し忘れなので、
        /// 反映が要るときだけボタンを目立たせ、要らないときは「反映済み」と出します。
        /// </summary>
        private void DrawStatusCard()
        {
            RefreshSyncReport(false);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            var name = new GUIStyle(EditorStyles.boldLabel);
            name.fontSize = 14;
            GUILayout.Label(_asset.name + "  —  " + _draft.Count + " 曲", name);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("別のカタログ", EditorStyles.miniButton, GUILayout.Width(80f)))
            {
                if (ConfirmDiscard())
                {
                    _asset = null;
                    ReloadFromAsset();
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.EndHorizontal();

            int targets = CatalogUrlTableBridge.IsAvailable ? CatalogUrlTableBridge.CountInScene() : 0;
            bool needsBake = _dirty
                             || (_syncReport != null && _syncReport.Checked && !_syncReport.InSync);

            var state = new GUIStyle(EditorStyles.label);
            state.wordWrap = true;

            if (!CatalogUrlTableBridge.IsAvailable)
            {
                state.normal.textColor = MutedText();
                GUILayout.Label("VRChat SDK が見つからないので、ワールドへ反映できません。", state);
            }
            else if (targets == 0)
            {
                state.normal.textColor = WarningText();
                GUILayout.Label(
                    "シーンに SmartMediaPlayer がありません。"
                    + "Tools > Smart Media Platform > SmartMediaPlayer を作る で置いてから反映してください。",
                    state);
            }
            else if (_draft.Count == 0)
            {
                state.normal.textColor = MutedText();
                GUILayout.Label("まだ 1 曲も入っていません。下の欄に URL を貼って曲を足してください。", state);
            }
            else if (needsBake)
            {
                state.normal.textColor = WarningText();
                GUILayout.Label(
                    "● ワールドにはまだ反映されていません。下のボタンを押すと、ワールドで流せるようになります。",
                    state);
            }
            else
            {
                state.normal.textColor = AccentText();
                GUILayout.Label("✓ ワールドに反映済みです。", state);
            }

            using (new EditorGUI.DisabledScope(targets == 0 || _draft.Count == 0))
            {
                var button = new GUIStyle(GUI.skin.button);
                button.fontStyle = needsBake ? FontStyle.Bold : FontStyle.Normal;

                if (GUILayout.Button(needsBake ? "ワールドへ反映する" : "もう一度ワールドへ反映する",
                                     button, GUILayout.Height(needsBake ? 34f : 22f)))
                {
                    // 保存していないぶんがあれば、先に保存する(保存したものしか焼けないため)。
                    if (_dirty) SaveToAsset();
                    Bake();
                }
            }

            if (_libraryMessage.Length > 0)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.HelpBox(_libraryMessage, MessageType.Info);
            }

            EditorGUILayout.EndVertical();
        }

        /// <summary>
        /// 足した・消した・ジャンルを変えた、の結果。いちばん上の状態の欄に出します
        /// (取得の結果は、取得ボタンのすぐ下に出す <c>_importMessage</c> のほう)。
        /// </summary>
        private string _libraryMessage = "";

        // ───────── ① カタログを決める ─────────

        private void DrawStepPickCatalog()
        {
            EditorGUILayout.HelpBox(
                "曲の入れ物(カタログ)を 1 つ決めます。\n"
                + "作った物は Assets/SmartMediaPlatform_Data/Catalogs に置かれ、\n"
                + "システムを更新しても消えません。",
                MessageType.Info);

            if (GUILayout.Button("新しく作る", GUILayout.Height(32f)))
            {
                var created = CatalogDraftIO.CreateNew();
                if (created != null)
                {
                    _asset = created;
                    ReloadFromAsset();
                }
            }

            EditorGUILayout.Space(4f);

            var picked = (MediaCatalogAsset)EditorGUILayout.ObjectField(
                "すでにある物を使う", _asset, typeof(MediaCatalogAsset), false);

            if (picked != _asset)
            {
                _asset = picked;
                ReloadFromAsset();
            }

            // プロジェクトにあるカタログは、探さなくても押せるように並べる。
            var found = CatalogDraftIO.FindAll();
            if (found.Length == 0) return;

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("プロジェクトにあるカタログ", EditorStyles.miniBoldLabel);

            for (int i = 0; i < found.Length; i++)
            {
                if (!GUILayout.Button(found[i].name + "   (" + AssetDatabase.GetAssetPath(found[i]) + ")",
                                      EditorStyles.miniButton)) continue;

                _asset = found[i];
                ReloadFromAsset();
                GUIUtility.ExitGUI();
            }
        }

        // ───────── ① 取得 ─────────

        /// <summary>
        /// いま使う取り込み元。ふだんの画面では<b>選ばせません</b> ——
        /// 実際に選ぶものが 1 つしかないのに選択肢を出すと、
        /// 「何か決めないと先へ進めない」と思わせるためです。
        /// 2 つ以上あるときだけ、「くわしく」で選べます。
        /// </summary>
        private ICatalogImporter CurrentImporter()
        {
            ICatalogImporter[] importers = CatalogImporterRegistry.All();
            if (importers == null || importers.Length == 0) return null;

            int index = Mathf.Clamp(_importerIndex, 0, importers.Length - 1);
            return importers[index];
        }

        private void DrawStepFetch()
        {
            ICatalogImporter importer = CurrentImporter();
            if (importer == null)
            {
                EditorGUILayout.HelpBox("取り込み元が見つかりません。", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField(
                "YouTube の URL を貼ってください。チャンネル・再生リスト・動画 1 本、どれでも構いません。",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space(2f);

            var fieldStyle = new GUIStyle(EditorStyles.textField);
            fieldStyle.fontSize = 13;
            _importerInput = EditorGUILayout.TextField(_importerInput, fieldStyle,
                                                       GUILayout.Height(26f));

            EditorGUILayout.Space(6f);
            DrawFetchOrder();
            EditorGUILayout.Space(6f);

            bool ready = importer.IsAvailable && importer.CanImport(_importerInput);

            using (new EditorGUI.DisabledScope(!ready))
            {
                if (GUILayout.Button("この URL から取得する", GUILayout.Height(36f)))
                {
                    RunImport(importer, false);
                }
            }

            if (!importer.IsAvailable)
            {
                EditorGUILayout.Space(4f);
                DrawImporterSetup(importer);
            }

            DrawImportOptions(importer);

            // 取得の結果(何件取れた・失敗した)は、押したボタンのすぐ下に出す。
            if (_importMessage.Length > 0)
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(
                    _importMessage, _lastImportOk ? MessageType.Info : MessageType.Warning);
            }
        }

        /// <summary>
        /// <b>取り込み方(新着順 / 人気順)。</b>Phase7-4。
        ///
        /// <b>畳まずに出します。</b>ここは<b>押す前に決めておくもの</b>で、
        /// あとから変えると取り直しになるためです。
        /// 既定は新着順のままなので、触らなければ今までどおりです。
        /// </summary>
        private void DrawFetchOrder()
        {
            var modes = CurrentImporter() as ICatalogImporterModes;
            if (modes == null) return;

            string[] names = modes.ModeNames;
            if (names == null || names.Length < 2) return;   // 選べないものは見せない

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("取り込み方", GUILayout.Width(64f));

            int picked = GUILayout.Toolbar(
                Mathf.Clamp(modes.Mode, 0, names.Length - 1), names, GUILayout.Height(22f));

            EditorGUILayout.EndHorizontal();

            if (picked != modes.Mode) modes.Mode = picked;

            string[] amounts = modes.AmountLabels;
            if (amounts != null && amounts.Length > 0)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label("件数", GUILayout.Width(64f));

                int index = GUILayout.Toolbar(
                    Mathf.Clamp(modes.AmountIndex, 0, amounts.Length - 1), amounts,
                    GUILayout.Height(20f));

                EditorGUILayout.EndHorizontal();

                if (index != modes.AmountIndex) modes.AmountIndex = index;
            }

            string hint = modes.ModeHint;
            if (string.IsNullOrEmpty(hint)) return;

            var style = new GUIStyle(EditorStyles.miniLabel);
            style.wordWrap = true;
            style.normal.textColor = MutedText();

            GUILayout.Label(hint, style);
        }

        /// <summary>
        /// <b>取り込みの細かい設定。畳んでおきます。</b>
        /// 既定のままで正しく動くものを開かせると、
        /// 「読まないと使えない」と思わせてしまいます。
        /// </summary>
        private void DrawImportOptions(ICatalogImporter importer)
        {
            EditorGUILayout.Space(2f);

            _showImportOptions = EditorGUILayout.Foldout(
                _showImportOptions, "取り込みの設定", true);

            if (!_showImportOptions) return;

            EditorGUI.indentLevel++;

            DrawShortsToggle(importer);

            if (importer is IIncrementalCatalogImporter)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.LabelField(
                    "一度取り込んだチャンネルは、増えたぶんだけ取り直せます。",
                    EditorStyles.wordWrappedMiniLabel);

                using (new EditorGUI.DisabledScope(!importer.CanImport(_importerInput)))
                {
                    if (GUILayout.Button("新着だけ取る")) RunImport(importer, true);
                }
            }

            EditorGUI.indentLevel--;
        }

        // ───────── ② 選ぶ ─────────

        private void DrawStepChoose()
        {
            EditorGUILayout.LabelField(
                "入れる曲を選ぶ  (" + _selection.SelectedCount
                + " / " + _selection.Count + " 件を選択中。絵を押すと選ぶ / 外す)", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("全部", EditorStyles.miniButtonLeft)) _selection.SelectAll();
            if (GUILayout.Button("解除", EditorStyles.miniButtonMid)) _selection.SelectNone();

            using (new EditorGUI.DisabledScope(_selection.ExistingCount == 0))
            {
                if (GUILayout.Button("まだ無いものだけ", EditorStyles.miniButtonMid))
                {
                    _selection.SelectOnlyNew();
                }
            }

            if (GUILayout.Button("取得結果を消す", EditorStyles.miniButtonRight))
            {
                ClearImportResult();
                return;
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            DrawSelectionCards();
            EditorGUILayout.Space(6f);
            DrawSimpleApply();
        }

        /// <summary>
        /// <b>取れたものをカードで並べる。</b>
        ///
        /// 曲を選ぶのは<b>絵</b>でする作業です。表の行で出すと、
        /// 知らない曲は名前を読むしかありません。
        /// 選んでいるカードだけ枠を強調色にして、
        /// <b>チェックボックスを探さなくても分かる</b>ようにします。
        /// </summary>
        private void DrawSelectionCards()
        {
            float available = position.width - 32f;
            int columns = Mathf.Max(1, Mathf.FloorToInt(available / (CardWidth + CardGap)));

            _selectionScroll = EditorGUILayout.BeginScrollView(
                _selectionScroll, GUILayout.Height(CardHeight() * 2f + CardGap * 2f + 8f));

            for (int i = 0; i < _selection.Count; i += columns)
            {
                EditorGUILayout.BeginHorizontal();

                for (int c = 0; c < columns && i + c < _selection.Count; c++)
                {
                    DrawSelectionCard(i + c);
                    GUILayout.Space(CardGap);
                }

                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
                GUILayout.Space(CardGap);
            }

            EditorGUILayout.EndScrollView();
        }

        private static float CardHeight()
        {
            // 絵(16:9) + 曲名 2 行 + チャンネル + 時間
            return Mathf.Round(CardWidth * 9f / 16f) + 62f;
        }

        private void DrawSelectionCard(int index)
        {
            CatalogDraftItem item = _selection.GetAt(index);
            if (item == null) return;

            bool selected = _selection.IsSelected(index);
            bool existing = _selection.IsExisting(index);

            Rect card = GUILayoutUtility.GetRect(
                CardWidth, CardHeight(), GUILayout.Width(CardWidth), GUILayout.Height(CardHeight()));

            // ── 地と枠。選んでいるものだけ枠が付く。
            EditorGUI.DrawRect(card, selected ? SelectedCardFace() : CardFace());
            if (selected) DrawBorder(card, AccentText());

            float artHeight = Mathf.Round(CardWidth * 9f / 16f);
            var artRect = new Rect(card.x, card.y, card.width, artHeight);

            Texture2D art = CatalogThumbnailCache.Get(item.ThumbnailPath);
            if (art != null) GUI.DrawTexture(artRect, art, ScaleMode.ScaleAndCrop);
            else EditorGUI.DrawRect(artRect, EmptyArtFace());

            // ── すでにあるものは、ひと目で分かるように帯を出す。
            if (existing)
            {
                var badge = new Rect(artRect.x + 6f, artRect.y + 6f, 54f, 18f);
                EditorGUI.DrawRect(badge, new Color(0f, 0f, 0f, 0.72f));

                var badgeStyle = new GUIStyle(EditorStyles.miniLabel);
                badgeStyle.alignment = TextAnchor.MiddleCenter;
                badgeStyle.normal.textColor = MutedText();
                GUI.Label(badge, "追加済み", badgeStyle);
            }

            // ── 時間は絵の右下に重ねる(YouTube と同じ位置)。
            string duration = FormatDuration(item.DurationSeconds);
            var timeRect = new Rect(artRect.xMax - 46f, artRect.yMax - 20f, 40f, 16f);
            EditorGUI.DrawRect(timeRect, new Color(0f, 0f, 0f, 0.72f));

            var timeStyle = new GUIStyle(EditorStyles.miniLabel);
            timeStyle.alignment = TextAnchor.MiddleCenter;
            timeStyle.normal.textColor = Color.white;
            GUI.Label(timeRect, duration, timeStyle);

            // ── 曲名とチャンネル。
            var titleStyle = new GUIStyle(EditorStyles.label);
            titleStyle.wordWrap = true;
            titleStyle.fontSize = 11;

            var titleRect = new Rect(card.x + 6f, artRect.yMax + 3f, card.width - 12f, 32f);
            GUI.Label(titleRect, item.Title, titleStyle);

            var subStyle = new GUIStyle(EditorStyles.miniLabel);
            subStyle.normal.textColor = MutedText();

            var subRect = new Rect(card.x + 6f, titleRect.yMax, card.width - 12f, 16f);
            GUI.Label(subRect, item.Artist, subStyle);

            // ── カードのどこを押しても選び直せる。
            //    小さいチェックボックスを狙わせない。
            if (GUI.Button(card, GUIContent.none, EditorStyles.label))
            {
                _selection.SetSelected(index, !selected);
                GUI.FocusControl(null);
            }
        }

        private void DrawSimpleApply()
        {
            int selected = _selection.SelectedCount;
            int fresh = _draft.CountNew(_selection.SelectedItems());

            using (new EditorGUI.DisabledScope(selected == 0))
            {
                string caption = "選んだ " + selected + " 件をカタログに足す";
                if (fresh != selected) caption += "(新しく増えるのは " + fresh + " 件)";

                if (GUILayout.Button(caption, GUILayout.Height(36f)))
                {
                    // ふだんの画面では、混ぜ方は「すでにある物は飛ばす」で固定。
                    // 上書きしたい人は「表で細かく編集」で選べます。
                    _mergeMode = CatalogDraft.MergeSkip;
                    ApplySelection();

                    // ふだんの画面では、足したらすぐ保存する(保存ボタンを探させない)。
                    SaveToAsset();
                    _libraryMessage = fresh + " 曲を足して保存しました。"
                                      + "ワールドで流すには「ワールドへ反映する」を押してください。";

                    // 足し終わった取得結果は片付ける(画面を短く保つ)。
                    ClearImportResult();
                    GUIUtility.ExitGUI();
                }
            }
        }

        // ───────── 入っている曲 ─────────
        //
        // ふだんの画面で、<b>曲を見る・ジャンルを付ける・消す</b>までできるようにします(2026-12-07)。
        // 以前はこれだけのために「くわしく」(表の画面)へ行く必要がありました。
        // 変えたらすぐ保存します。消したものは 1 つだけ「元に戻す」で戻せます。

        private string _libraryQuery = "";
        private readonly CatalogItemFilter _libraryFilter = new CatalogItemFilter();
        private readonly CatalogItemGrouping _libraryGrouping = new CatalogItemGrouping();
        private bool _libraryGroupingReady;

        // 直前に消した 1 曲(元に戻す用)
        private CatalogDraftItem _lastRemoved;
        private int _lastRemovedAt = -1;

        private const string NoGenreLabel = "(ジャンルなし)";

        private void DrawLibrary()
        {
            DrawSectionTitle("入っている曲  (" + _draft.Count + " 曲)");

            if (_draft.Count == 0)
            {
                EditorGUILayout.LabelField("まだありません。", EditorStyles.miniLabel);
                return;
            }

            DrawUndoRemove();

            // ── 探す欄と、開く / たたむ
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("探す", GUILayout.Width(32f));
            _libraryQuery = EditorGUILayout.TextField(_libraryQuery);
            if (GUILayout.Button("全部開く", EditorStyles.miniButtonLeft, GUILayout.Width(64f)))
            {
                _libraryGrouping.ExpandAll();
            }
            if (GUILayout.Button("全部たたむ", EditorStyles.miniButtonRight, GUILayout.Width(72f)))
            {
                _libraryGrouping.CollapseAll();
            }
            EditorGUILayout.EndHorizontal();

            // ── ジャンルの自動判定
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("ジャンルが無い曲に、自動でジャンルを付ける", EditorStyles.miniButton))
            {
                int[] all = new int[_draft.Count];
                for (int i = 0; i < all.Length; i++) all[i] = i;

                int changed = CatalogBulkEdit.ClassifyGenres(
                    _draft.Items, all, Genres.GenreClassifier.Shared, false);

                SaveIfChanged(changed, changed + " 曲にジャンルを付けました(曲名・チャンネル名から判断。違っていたら下で直せます)。",
                              "付けられるジャンルはありませんでした。");
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);

            _libraryFilter.Query = _libraryQuery;
            var visible = new HashSet<int>(_libraryFilter.Apply(_draft.Items));
            bool searching = !string.IsNullOrWhiteSpace(_libraryQuery);

            if (visible.Count == 0)
            {
                EditorGUILayout.LabelField("「" + _libraryQuery + "」に合う曲はありません。", EditorStyles.miniLabel);
                return;
            }

            _libraryGrouping.Build(_draft.Items);

            // チャンネルがたくさんあるときは、最初はたたんでおく(全部開くと長すぎる)。
            if (!_libraryGroupingReady)
            {
                if (_libraryGrouping.GroupCount > 3) _libraryGrouping.CollapseAll();
                _libraryGroupingReady = true;
            }

            string[] genres = GenreChoices();
            int removeAt = -1;

            for (int group = 0; group < _libraryGrouping.GroupCount; group++)
            {
                int[] members = _libraryGrouping.GetIndices(group);

                var shown = new List<int>();
                for (int i = 0; i < members.Length; i++)
                {
                    if (visible.Contains(members[i])) shown.Add(members[i]);
                }
                if (shown.Count == 0) continue;

                // 探しているときは、当たった曲が見えるように開いて見せる。
                bool expanded = searching || _libraryGrouping.IsExpanded(group);

                EditorGUILayout.BeginHorizontal();

                bool open = EditorGUILayout.Foldout(
                    expanded, _libraryGrouping.GetName(group) + "  (" + shown.Count + " 曲)", true);
                if (!searching) _libraryGrouping.SetExpanded(group, open);

                GUILayout.FlexibleSpace();

                // まとめてジャンルを付ける(このチャンネルの曲全部)。
                int bulk = EditorGUILayout.Popup(0, BulkGenreChoices(genres), GUILayout.Width(150f));
                if (bulk > 0)
                {
                    string value = genres[bulk - 1] == NoGenreLabel ? "" : genres[bulk - 1];
                    int changed = CatalogBulkEdit.SetGenre(_draft.Items, shown.ToArray(), value);

                    SaveIfChanged(changed,
                                  _libraryGrouping.GetName(group) + " の " + changed + " 曲のジャンルを「"
                                  + (value.Length == 0 ? NoGenreLabel : value) + "」にしました。",
                                  "ジャンルはもともと「" + (value.Length == 0 ? NoGenreLabel : value) + "」でした。");
                }

                EditorGUILayout.EndHorizontal();

                if (!open && !searching) continue;

                for (int i = 0; i < shown.Count; i++)
                {
                    if (DrawLibraryRow(shown[i], genres)) removeAt = shown[i];
                }

                EditorGUILayout.Space(2f);
            }

            // 消すのは描き終わってから(描いている途中で数が変わると、Unity の画面が崩れるため)。
            if (removeAt >= 0)
            {
                RemoveFromLibrary(removeAt);
                GUIUtility.ExitGUI();
            }
        }

        /// <summary>1 曲ぶん。消してほしければ true。</summary>
        private bool DrawLibraryRow(int index, string[] genres)
        {
            CatalogDraftItem item = _draft.GetAt(index);
            if (item == null) return false;

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(16f);

            DrawThumbnail(item, 64f);

            var title = new GUIStyle(EditorStyles.label);
            title.clipping = TextClipping.Clip;
            GUILayout.Label(new GUIContent(item.Title, item.Title + "\n" + item.Url), title,
                            GUILayout.MinWidth(80f), GUILayout.ExpandWidth(true));

            GUILayout.Label(FormatDuration(item.DurationSeconds), EditorStyles.miniLabel, GUILayout.Width(40f));

            string current = string.IsNullOrWhiteSpace(item.Genre) ? NoGenreLabel : item.Genre.Trim();
            int at = Array.IndexOf(genres, current);
            if (at < 0) at = 0;

            int picked = EditorGUILayout.Popup(at, genres, GUILayout.Width(110f));
            if (picked != at)
            {
                item.Genre = genres[picked] == NoGenreLabel ? "" : genres[picked];
                SaveIfChanged(1, "「" + item.Title + "」のジャンルを「" + genres[picked] + "」にしました。", "");
            }

            bool remove = GUILayout.Button(new GUIContent("×", "この曲をカタログから消す"),
                                           EditorStyles.miniButton, GUILayout.Width(22f));

            EditorGUILayout.EndHorizontal();
            return remove;
        }

        private void RemoveFromLibrary(int index)
        {
            CatalogDraftItem item = _draft.GetAt(index);
            if (item == null) return;

            _lastRemoved = item.Clone();
            _lastRemovedAt = index;

            _draft.RemoveAt(index);
            _checkedIds.Remove(item.Id == null ? "" : item.Id.Trim());
            if (_selected >= _draft.Count) _selected = _draft.Count - 1;

            SaveToAsset();
            _libraryMessage = "「" + item.Title + "」を消しました。";
        }

        /// <summary>直前に消した 1 曲を、元の位置へ戻す。</summary>
        private void DrawUndoRemove()
        {
            if (_lastRemoved == null) return;

            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label("「" + _lastRemoved.Title + "」を消しました。", EditorStyles.wordWrappedMiniLabel);

            if (GUILayout.Button("元に戻す", GUILayout.Width(72f)))
            {
                int at = _draft.Add(_lastRemoved);

                // Add は末尾に足すので、隣と入れ替えながら元の位置まで上げる。
                while (at > _lastRemovedAt && _draft.Move(at, -1)) at--;

                _libraryMessage = "「" + _lastRemoved.Title + "」を戻しました。";
                _lastRemoved = null;
                _lastRemovedAt = -1;

                SaveToAsset();
                GUIUtility.ExitGUI();
            }

            if (GUILayout.Button("閉じる", GUILayout.Width(56f)))
            {
                _lastRemoved = null;
                _lastRemovedAt = -1;
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndHorizontal();
        }

        /// <summary>
        /// ジャンルの選択肢。決まったジャンル + いまのカタログで使っているジャンル。
        /// 先頭は「ジャンルなし」。
        /// </summary>
        private string[] GenreChoices()
        {
            var list = new List<string> { NoGenreLabel };

            IReadOnlyList<Genres.GenreRule> rules = Genres.GenreClassifier.Shared.Dictionary.Rules;
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i] != null && !list.Contains(rules[i].Genre)) list.Add(rules[i].Genre);
            }

            if (!list.Contains(Genres.GenreClassifier.Unknown)) list.Add(Genres.GenreClassifier.Unknown);

            string[] used = CatalogItemFilter.CollectGenres(_draft.Items);
            for (int i = 0; i < used.Length; i++)
            {
                if (!list.Contains(used[i])) list.Add(used[i]);
            }

            return list.ToArray();
        }

        private static string[] BulkGenreChoices(string[] genres)
        {
            var list = new string[genres.Length + 1];
            list[0] = "まとめてジャンルを付ける…";
            for (int i = 0; i < genres.Length; i++) list[i + 1] = genres[i];
            return list;
        }

        /// <summary>変わったものがあれば保存して、結果を上の欄に出す。</summary>
        private void SaveIfChanged(int changed, string doneMessage, string nothingMessage)
        {
            if (changed > 0)
            {
                SaveToAsset();
                _libraryMessage = doneMessage;
            }
            else if (nothingMessage.Length > 0)
            {
                _libraryMessage = nothingMessage;
            }
            Repaint();
        }

        // ───────── 色 ─────────
        //
        // エディタの見た目(明るい / 暗い)で見え方が変わるので、
        // 決め打ちの色ではなく、地の明るさから決めます。

        private static Color AccentText()
        {
            return IsDark()
                ? new Color(0.35f, 0.82f, 0.76f)
                : new Color(0.05f, 0.45f, 0.42f);
        }

        private static Color WarningText()
        {
            return IsDark()
                ? new Color(0.95f, 0.72f, 0.35f)
                : new Color(0.62f, 0.38f, 0.02f);
        }

        private static Color DoneText()
        {
            return IsDark()
                ? new Color(0.55f, 0.58f, 0.60f)
                : new Color(0.42f, 0.45f, 0.47f);
        }

        private static Color MutedText()
        {
            return IsDark()
                ? new Color(0.62f, 0.64f, 0.66f)
                : new Color(0.38f, 0.40f, 0.42f);
        }

        private static Color CardFace()
        {
            return IsDark()
                ? new Color(0.20f, 0.20f, 0.21f)
                : new Color(0.88f, 0.88f, 0.89f);
        }

        private static Color SelectedCardFace()
        {
            return IsDark()
                ? new Color(0.16f, 0.28f, 0.28f)
                : new Color(0.82f, 0.93f, 0.92f);
        }

        private static Color EmptyArtFace()
        {
            return IsDark()
                ? new Color(0.14f, 0.14f, 0.15f)
                : new Color(0.78f, 0.78f, 0.79f);
        }

        /// <summary>暗い見た目か。色は地の明るさから決めます。</summary>
        private static bool IsDark()
        {
            return EditorGUIUtility.isProSkin;
        }

        private static void DrawBorder(Rect rect, Color color)
        {
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 2f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 2f, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), color);
        }
    }
}
#endif
