#if UNITY_EDITOR && VRC_SDK_VRCSDK3
using System.Collections.Generic;
using SmartMediaPlatform.Video.EditorTools;
using SmartMediaPlatform.World.Udon;
using SmartMediaPlatform.World.Udon.UI;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SmartMediaPlatform.World.EditorTools
{
    /// <summary>
    /// <b>パネルの言語切り替え(日本語・英語・中国語・韓国語)。</b>2026-12-15。
    /// <c>Tools > Smart Media Platform > パネルの言語切り替えを足す</c>。
    ///
    /// <b>Prefab を作り直さずに使えます。</b>置いてある SmartMediaPlayer に言葉の部品(<see cref="UdonLocalizer"/>)を足し、
    /// 置いてあるパネル全部に、右上の「Language」つまみと、言い換える文字の登録を足します。
    /// パネルの中の並びは変えません(つまみはパネルの外、右上の上に出ます)。
    /// 新しく作る Prefab には、組み立てのときに同じものが入ります。
    /// </summary>
    public static class SmartMediaLanguageTool
    {
        private const string MenuPath = "Tools/Smart Media Platform/パネルの言語切り替えを足す";

        /// <summary>つまみの名前(パネルの直下)。</summary>
        public const string TabName = "LanguageTab";

        private const float TabWidth = 300f;
        private const float TabHeight = 54f;
        private const float TabGap = 10f;

        [MenuItem(MenuPath, false, -77)]
        public static void AddMenu()
        {
            int cores = 0;
            int panels = 0;
            bool needsCompile = false;

            foreach (UdonSmartMediaPlayer core in Object.FindObjectsOfType<UdonSmartMediaPlayer>(true))
            {
                if (core == null || !core.gameObject.scene.IsValid()) continue;
                if (EnsureLocalizer(core, ref needsCompile) != null) cores++;
            }

            if (needsCompile)
            {
                EditorUtility.DisplayDialog("Smart Media Platform",
                    UdonSharpSceneUtility.RecompileInstruction(MenuPath), "OK");
                return;
            }

            foreach (UdonMediaPanel panel in Object.FindObjectsOfType<UdonMediaPanel>(true))
            {
                if (panel == null || !panel.gameObject.scene.IsValid()) continue;

                Undo.RegisterFullObjectHierarchyUndo(panel.gameObject, "パネルの言語切り替えを足す");
                SetUp(panel);
                UdonWorldUiKit.SyncProxies(panel.gameObject);
                PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
                EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
                panels++;
            }

            string message = cores == 0
                ? "シーンに SmartMediaPlayer がありません。"
                : "言葉の部品を用意しました(SmartMediaPlayer " + cores + " 台)。\n"
                  + "パネル " + panels + " 枚に「Language」つまみを付けました(パネルの右上の上)。\n"
                  + "シーンを保存してアップロードしてください。";

            Debug.Log("[SmartMediaLanguageTool] " + message);
            EditorUtility.DisplayDialog("Smart Media Platform", message, "OK");
        }

        /// <summary>パネル 1 枚に、つまみと言い換える文字の登録を入れる(組み立てからも呼ぶ)。</summary>
        public static void SetUp(UdonMediaPanel panel)
        {
            if (panel == null) return;
            EnsureLanguageTab(panel);
            RegisterStaticTexts(panel);
        }

        /// <summary>プレイヤーの言葉の部品を返す。無ければ足す。</summary>
        public static UdonLocalizer EnsureLocalizer(UdonSmartMediaPlayer core, ref bool needsCompile)
        {
            if (core.Localizer != null) return core.Localizer;

            var localizerObject = new GameObject("Localizer");
            Undo.RegisterCreatedObjectUndo(localizerObject, "言葉の部品を足す");
            localizerObject.transform.SetParent(core.transform, false);

            bool compile;
            var localizer = UdonSharpSceneUtility.AddUdonSharpComponent(
                localizerObject, typeof(UdonLocalizer), out compile) as UdonLocalizer;
            if (compile || localizer == null)
            {
                needsCompile = true;
                Object.DestroyImmediate(localizerObject);
                return null;
            }

            localizer.Controller = core.Controller;
            UdonSharpEditorUtility.CopyProxyToUdon(localizer);

            Undo.RecordObject(core, "言葉の部品を足す");
            core.Localizer = localizer;
            UdonSharpEditorUtility.CopyProxyToUdon(core);
            EditorUtility.SetDirty(core);
            PrefabUtility.RecordPrefabInstancePropertyModifications(core);

            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(core);
            if (backing != null)
            {
                EditorUtility.SetDirty(backing);
                PrefabUtility.RecordPrefabInstancePropertyModifications(backing);
            }
            return localizer;
        }

        /// <summary>
        /// 右上の「Language」つまみ。パネルの Canvas の<b>外</b>(右上の上)に、小さな Canvas を 1 枚足します。
        /// 中の並びに手を入れないので、置いてあるパネルにも後から付けられます。すでにあれば何もしない。
        /// </summary>
        public static Text EnsureLanguageTab(UdonMediaPanel panel)
        {
            Transform root = panel.transform;

            Transform existing = root.Find(TabName);
            if (existing != null)
            {
                Text found = FindText(existing);
                panel.LanguageLabel = found;
                return found;
            }

            var mainCanvas = root.Find("Canvas") as RectTransform;
            if (mainCanvas == null) return null;

            float metersPerPixel = mainCanvas.localScale.x;
            Vector2 size = mainCanvas.sizeDelta;

            RectTransform tab = UdonWorldUiKit.WorldCanvas(root.gameObject, TabName, TabWidth, TabHeight, metersPerPixel);
            tab.localRotation = mainCanvas.localRotation;
            // パネルの Canvas は根っこに対して回していない(向きは根っこで変える)前提で、横と縦に足すだけ。
            tab.localPosition = mainCanvas.localPosition + new Vector3(
                (size.x * 0.5f - TabWidth * 0.5f) * metersPerPixel,
                (size.y * 0.5f + TabGap + TabHeight * 0.5f) * metersPerPixel,
                0f);

            Text label;
            Button button = UdonWorldUiKit.RoundedButton(
                tab, "Button", 0f, 0f, TabWidth, TabHeight, "Language: 日本語",
                UdonMediaTheme.TextCaption, UdonMediaTheme.SurfaceRaised, UdonMediaTheme.RadiusLarge, out label);
            UdonWorldUiKit.Wire(button, panel, "CycleLanguage", "Language");

            panel.LanguageLabel = label;
            return label;
        }

        /// <summary>
        /// 組み立てたときから変わらない文字を、言葉の表の番号と一緒に登録する。
        /// 日本語の文が表にそのまま載っているものだけが対象です(曲名などは載っていないので触らない)。
        /// 状態の 1 行は中身が毎回変わるので外します。
        /// </summary>
        public static int RegisterStaticTexts(UdonMediaPanel panel)
        {
            var texts = new List<Text>();
            var keys = new List<int>();
            Collect(panel.transform, panel, texts, keys);

            panel.LocalizedTexts = texts.ToArray();
            panel.LocalizedKeys = keys.ToArray();
            return texts.Count;
        }

        // ───────── 内部 ─────────

        private static void Collect(Transform node, UdonMediaPanel panel, List<Text> texts, List<int> keys)
        {
            if (node == null) return;
            if (node.name == TabName) return;

            Text text = node.GetComponent<Text>();
            if (text != null && text != panel.StatusText && text != panel.LanguageLabel)
            {
                int key = PanelTextTable.KeyOf(text.text);
                if (key >= 0)
                {
                    texts.Add(text);
                    keys.Add(key);
                }
            }

            for (int i = 0; i < node.childCount; i++) Collect(node.GetChild(i), panel, texts, keys);
        }

        private static Text FindText(Transform node)
        {
            if (node == null) return null;
            Text text = node.GetComponent<Text>();
            if (text != null) return text;
            for (int i = 0; i < node.childCount; i++)
            {
                Text found = FindText(node.GetChild(i));
                if (found != null) return found;
            }
            return null;
        }
    }
}
#endif
