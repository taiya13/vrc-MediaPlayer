#if UNITY_EDITOR && VRC_SDK_VRCSDK3
using System.Collections.Generic;
using SmartMediaPlatform.World.Udon;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SmartMediaPlatform.World.EditorTools
{
    /// <summary>
    /// <b>動画が再生できない人の手元で流す BGM の音源を登録する。</b>2026-12-15。
    /// <c>Tools > Smart Media Platform > BGM(予備の音源)を読み込み直す</c>。
    ///
    /// 音源は <see cref="Folder"/> に入れます。<c>SmartMediaPlatform_Data</c> の下なので、
    /// Git にも配布物にも入りません(音源の権利は、置いた人が確認してください)。
    ///
    /// 読み込むときに、ワールドが大きくなりすぎないよう取り込み設定をそろえます
    /// (Streaming / Vorbis / 品質 50%)。
    /// </summary>
    public static class SmartMediaFallbackAudioTool
    {
        private const string MenuPath = "Tools/Smart Media Platform/BGM(予備の音源)を読み込み直す";

        /// <summary>音源を置くフォルダ。</summary>
        public const string Folder = "Assets/SmartMediaPlatform_Data/FallbackAudio";

        [MenuItem(MenuPath, false, -78)]
        public static void ReloadMenu()
        {
            bool created = EnsureFolder();
            AudioClip[] clips = LoadClips();

            var targets = Object.FindObjectsOfType<UdonFallbackAudio>(true);
            int assigned = 0;
            foreach (UdonFallbackAudio target in targets)
            {
                if (target == null || !target.gameObject.scene.IsValid()) continue;
                Assign(target, clips);
                assigned++;
            }

            string message;
            if (clips.Length == 0)
            {
                message = (created ? "フォルダを作りました。\n" : "")
                          + Folder + " に音源(mp3 / ogg / wav)が 1 つもありません。\n"
                          + "パブリックドメインや CC0 など、ワールドで使ってよい音源を入れてから、もう一度実行してください。";
            }
            else if (assigned == 0)
            {
                message = "音源は " + clips.Length + " 曲ありますが、シーンに BGM の部品がありません。\n"
                          + "SmartMediaPlayer を作り直してください(作り直すと自動で入ります)。";
            }
            else
            {
                message = "BGM の音源を " + clips.Length + " 曲登録しました。\n"
                          + "動画が再生できない人の手元だけで流れます。";
            }

            Debug.Log("[SmartMediaFallbackAudioTool] " + message);
            EditorUtility.DisplayDialog("Smart Media Platform", message, "OK");
        }

        /// <summary>フォルダの音源を名前順で読み込む(取り込み設定もそろえる)。無ければ空の配列。</summary>
        public static AudioClip[] LoadClips()
        {
            var clips = new List<AudioClip>();
            if (!AssetDatabase.IsValidFolder(Folder)) return clips.ToArray();

            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path != null && path.Length > 0 && !paths.Contains(path)) paths.Add(path);
            }
            paths.Sort(System.StringComparer.Ordinal);

            foreach (string path in paths)
            {
                FixImportSettings(path);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null) clips.Add(clip);
            }
            return clips.ToArray();
        }

        /// <summary>BGM の部品に音源を入れ、実機へ届くように写す。</summary>
        public static void Assign(UdonFallbackAudio target, AudioClip[] clips)
        {
            if (target == null) return;

            Undo.RecordObject(target, "BGM の音源を登録");
            target.Clips = clips;

            UdonSharpEditorUtility.CopyProxyToUdon(target);
            EditorUtility.SetDirty(target);
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);

            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(target);
            if (backing != null)
            {
                EditorUtility.SetDirty(backing);
                PrefabUtility.RecordPrefabInstancePropertyModifications(backing);
            }

            if (target.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
        }

        // ───────── 内部 ─────────

        private static bool EnsureFolder()
        {
            if (AssetDatabase.IsValidFolder(Folder)) return false;

            if (!AssetDatabase.IsValidFolder("Assets/SmartMediaPlatform_Data"))
            {
                AssetDatabase.CreateFolder("Assets", "SmartMediaPlatform_Data");
            }
            AssetDatabase.CreateFolder("Assets/SmartMediaPlatform_Data", "FallbackAudio");
            return true;
        }

        /// <summary>
        /// ワールドが大きくなりすぎないように取り込み設定をそろえる。
        /// Streaming なら、鳴らすときに少しずつ読むので、メモリも食いません。
        /// </summary>
        private static void FixImportSettings(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) return;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            bool changed = settings.loadType != AudioClipLoadType.Streaming
                           || settings.compressionFormat != AudioCompressionFormat.Vorbis
                           || settings.quality > 0.5f;
            if (!changed) return;

            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            if (settings.quality > 0.5f) settings.quality = 0.5f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
    }
}
#endif
