#if UNITY_EDITOR && VRC_SDK_VRCSDK3
using System.Collections.Generic;
using SmartMediaPlatform.Video.EditorTools;
using SmartMediaPlatform.World.Udon;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SmartMediaPlatform.World.EditorTools
{
    /// <summary>
    /// <b>部屋に置く追加スピーカー。</b>2026-12-07。
    /// <c>Tools > Smart Media Platform > スピーカーを足す</c> / <c>スピーカーをつなぎ直す</c>。
    ///
    /// 画面の音の出口(<c>Screen/Speaker</c>)のほかに、好きな場所で鳴らすための出口を置きます。
    /// 1 組は 2 つの AudioSource でできています。
    /// <code>
    /// SmartMediaSpeaker   ← これを動かす(部屋の好きな場所へ)
    /// ├── A               1 つめの動画プレイヤーの音
    /// └── B               2 つめの動画プレイヤーの音(曲を重ねるとき用)
    /// </code>
    /// <b>名前で見つけます。</b>「SmartMediaSpeaker」で始まる物の子の A / B が対象なので、
    /// Ctrl+D で複製しても、つなぎ直せばそのまま使えます。
    ///
    /// つなぐのは 2 か所です。
    /// <list type="number">
    /// <item>動画プレイヤーの音がその出口から出るようにする(<see cref="VRChatVideoPlayerFactory.WireExtraSpeaker"/>)</item>
    /// <item>画面(<see cref="UdonMediaScreen"/>)に登録して、音量とフェードが届くようにする</item>
    /// </list>
    /// </summary>
    public static class SmartMediaSpeakerTool
    {
        private const string AddMenuPath = "Tools/Smart Media Platform/スピーカーを足す";
        private const string RewireMenuPath = "Tools/Smart Media Platform/スピーカーをつなぎ直す";

        /// <summary>この名前で始まる物を、スピーカーの組とみなす。</summary>
        public const string SetName = "SmartMediaSpeaker";

        [MenuItem(AddMenuPath, false, -80)]
        public static void AddSpeaker()
        {
            UdonSmartMediaPlayer core = FindCore();
            if (core == null)
            {
                EditorUtility.DisplayDialog(
                    "Smart Media Platform",
                    "シーンに SmartMediaPlayer がありません。\n"
                    + "先に Tools > Smart Media Platform > SmartMediaPlayer を作る で置いてください。",
                    "OK");
                return;
            }

            var set = new GameObject(SetName);
            Undo.RegisterCreatedObjectUndo(set, "スピーカーを足す");

            // シーンビューで見ている場所に置く。見つからなければ画面の前。
            Vector3 position = core.transform.position + core.transform.forward * -3f;
            if (SceneView.lastActiveSceneView != null) position = SceneView.lastActiveSceneView.pivot;
            set.transform.position = position;

            CreateOutput(set, "A");
            CreateOutput(set, "B");

            string result = Rewire(core);

            Selection.activeGameObject = set;
            Debug.Log("[SmartMediaSpeakerTool] スピーカーを 1 組足しました。好きな場所へ動かしてください。\n" + result, set);
        }

        [MenuItem(RewireMenuPath, false, -79)]
        public static void RewireMenu()
        {
            UdonSmartMediaPlayer core = FindCore();
            if (core == null)
            {
                EditorUtility.DisplayDialog("Smart Media Platform", "シーンに SmartMediaPlayer がありません。", "OK");
                return;
            }

            string result = Rewire(core);
            EditorUtility.DisplayDialog("Smart Media Platform", result, "OK");
        }

        /// <summary>
        /// <b>Prefab を作り直したあとに呼ぶ。</b>シーンにスピーカーが無ければ何もしません。
        /// 作り直すと動画プレイヤーが新しくなり、スピーカーからの参照が切れるためです。
        /// </summary>
        public static string RewireIfAny()
        {
            if (FindSets().Count == 0) return "";

            UdonSmartMediaPlayer core = FindCore();
            if (core == null) return "";

            return Rewire(core);
        }

        /// <summary>シーンのスピーカーを全部つなぎ直す。結果を 1 文で返す。</summary>
        public static string Rewire(UdonSmartMediaPlayer core)
        {
            return Rewire(core, FindSets(), FindCores().Length);
        }

        /// <summary>渡したスピーカーの組をつなぐ(検査からも呼べるよう、探す所と分けてある)。</summary>
        public static string Rewire(UdonSmartMediaPlayer core, List<GameObject> sets, int coreCount)
        {
            UdonMediaScreen screen = core != null ? core.Screen : null;
            if (screen == null) return "SmartMediaPlayer に Screen がありません。Prefab を作り直してください。";

            var playerA = core.Backend != null ? core.Backend.Player : null;
            var playerB = core.BackendB != null ? core.BackendB.Player : null;

            if (playerA == null) return "動画プレイヤーが見つかりません。Prefab を作り直してください。";

            // Unity 版は、消したスピーカーがプレイヤーの一覧に残るので外しておく。
            Undo.RecordObject(playerA, "スピーカーをつなぐ");
            VRChatVideoPlayerFactory.RemoveMissingSpeakers(playerA);
            if (playerB != null)
            {
                Undo.RecordObject(playerB, "スピーカーをつなぐ");
                VRChatVideoPlayerFactory.RemoveMissingSpeakers(playerB);
            }

            var outputsA = new List<AudioSource>();
            var outputsB = new List<AudioSource>();
            int failed = 0;

            foreach (GameObject set in sets)
            {
                if (set == null) continue;

                AudioSource a = FindOutput(set, "A");
                AudioSource b = FindOutput(set, "B");
                if (a == null) continue;

                if (VRChatVideoPlayerFactory.WireExtraSpeaker(playerA, a)) outputsA.Add(a);
                else failed++;

                if (b == null) continue;

                // 重ねない構成(2 つめのプレイヤーが無い)なら、B は鳴らすものが無いので止めておく。
                if (playerB == null)
                {
                    b.enabled = false;
                    continue;
                }

                b.enabled = true;
                if (VRChatVideoPlayerFactory.WireExtraSpeaker(playerB, b)) outputsB.Add(b);
                else failed++;
            }

            Undo.RecordObject(screen, "スピーカーをつなぐ");
            screen.ExtraSpeakers = outputsA.ToArray();
            screen.ExtraSpeakersB = outputsB.ToArray();

            // U# の値は、裏の UdonBehaviour へ写さないと実機に届かない。
            UdonSharpEditorUtility.CopyProxyToUdon(screen);
            EditorUtility.SetDirty(screen);
            PrefabUtility.RecordPrefabInstancePropertyModifications(screen);

            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(screen);
            if (backing != null)
            {
                EditorUtility.SetDirty(backing);
                PrefabUtility.RecordPrefabInstancePropertyModifications(backing);
            }

            EditorUtility.SetDirty(playerA);
            if (playerB != null) EditorUtility.SetDirty(playerB);
            EditorSceneManager.MarkSceneDirty(core.gameObject.scene);

            string message = "スピーカー " + outputsA.Count + " 組をつなぎました。";
            if (failed > 0)
            {
                message += "\n" + failed + " 個はつなげませんでした(VRChat SDK の部品が見つからない可能性)。"
                           + "Console を確認してください。";
            }
            if (coreCount > 1)
            {
                message += "\nシーンに SmartMediaPlayer が 2 つ以上あります。最初の 1 つにつなぎました。";
            }
            return message;
        }

        // ───────── 内部 ─────────

        /// <summary>スピーカーの組の中に、音の出口を 1 つ作る(検査からも呼べる)。</summary>
        public static void CreateOutput(GameObject set, string name)
        {
            var output = new GameObject(name);
            output.transform.SetParent(set.transform, false);

            var source = output.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;       // 近づくと大きく、離れると小さく
            source.minDistance = 3f;        // この内側は同じ大きさ
            source.maxDistance = 15f;       // ここで聞こえなくなる(部屋 1 つぶんの目安)
            source.volume = 0.6f;           // 実際の音量は再生中に画面の設定で上書きされる
        }

        private static AudioSource FindOutput(GameObject set, string name)
        {
            Transform child = set.transform.Find(name);
            return child != null ? child.GetComponent<AudioSource>() : null;
        }

        private static List<GameObject> FindSets()
        {
            var sets = new List<GameObject>();

            foreach (Transform t in Object.FindObjectsOfType<Transform>(true))
            {
                if (t == null || !t.name.StartsWith(SetName)) continue;
                if (!t.gameObject.scene.IsValid()) continue;     // Prefab の中身ではなくシーンの物だけ
                sets.Add(t.gameObject);
            }
            return sets;
        }

        private static UdonSmartMediaPlayer[] FindCores()
        {
            return Object.FindObjectsOfType<UdonSmartMediaPlayer>(true);
        }

        private static UdonSmartMediaPlayer FindCore()
        {
            // 選んでいる物の親に SmartMediaPlayer があれば、それを優先する。
            if (Selection.activeGameObject != null)
            {
                var selected = Selection.activeGameObject.GetComponentInParent<UdonSmartMediaPlayer>();
                if (selected != null) return selected;
            }

            UdonSmartMediaPlayer[] cores = FindCores();
            return cores.Length > 0 ? cores[0] : null;
        }
    }
}
#endif
