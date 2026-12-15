using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Woodcutter.World;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Build bản chơi Windows chỉ gồm scene của game: MainMenu, scene nền (RoomManager.DefaultPersistentSceneName)
    /// và các phòng trong Scenes/Rooms. Không đưa scene Sandbox_RoomA/B/C... vào bản build
    /// nhưng cũng không sửa Build Profiles, nên việc thử trong Sandbox của từng người vẫn giữ nguyên.
    /// Menu: Woodcutter > Build > Windows (scene game).
    /// Dòng lệnh: Unity -batchmode -quit -executeMethod Woodcutter.EditorTools.GameBuilder.BuildWindowsBatch -buildOutput "Builds/X/Tieuphu.exe"
    /// </summary>
    public static class GameBuilder
    {
        private const string MainMenuPath = "Assets/_Project/Scenes/MainMenu.unity";
        private const string RoomsFolder = "Assets/_Project/Scenes/Rooms/";
        private const string DefaultOutput = "Builds/Windows/Tieuphu.exe";

        [MenuItem("Woodcutter/Build/Windows (scene game)")]
        public static void BuildWindowsMenu()
        {
            string path = EditorUtility.SaveFilePanel("Build Windows", "Builds", "Tieuphu", "exe");
            if (string.IsNullOrEmpty(path)) return;
            Build(path);
        }

        public static void BuildWindowsBatch()
        {
            string output = DefaultOutput;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-buildOutput") output = args[i + 1];

            bool ok = Build(output);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Danh sách scene của game, theo thứ tự: MainMenu (scene đầu), scene nền, các phòng.</summary>
        public static string[] GetGameScenes()
        {
            var scenes = new List<string> { MainMenuPath };

            string persistent = AssetDatabase.FindAssets($"t:Scene {RoomManager.DefaultPersistentSceneName}")
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p) == RoomManager.DefaultPersistentSceneName);
            if (persistent == null)
                Debug.LogError($"[GameBuilder] Không tìm thấy scene nền '{RoomManager.DefaultPersistentSceneName}'.");
            else
                scenes.Add(persistent);

            // Chỉ lấy phòng đang bật trong Build Profiles để LVL vẫn tắt được phòng dở dang.
            scenes.AddRange(EditorBuildSettings.scenes
                .Where(s => s.enabled && s.path.StartsWith(RoomsFolder))
                .Select(s => s.path));
            return scenes.ToArray();
        }

        private static bool Build(string output)
        {
            string[] scenes = GetGameScenes();
            Debug.Log("[GameBuilder] Scene: " + string.Join(", ", scenes));

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });

            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log($"[GameBuilder] {report.summary.result}: {output} ({report.summary.totalSize / (1024f * 1024f):0.0} MB, " +
                      $"{report.summary.totalErrors} lỗi, {report.summary.totalWarnings} cảnh báo)");
            return ok;
        }
    }
}
