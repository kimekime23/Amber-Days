using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// Windows 빌드(오두막 → 호숫가 두 씬). 디버그 창 "빌드" 또는 배치:
    /// Unity.exe -batchmode -quit -projectPath &lt;프로젝트&gt; -executeMethod AmberDays.EditorTools.BuildTool.BuildWindows [-buildOut 폴더]
    /// 기본 출력: Build/Windows/AmberDays.exe (git에 안 올림).
    /// </summary>
    public static class BuildTool
    {
        static readonly string[] Scenes = { "Assets/AmberDays/Scenes/Cottage.unity", "Assets/AmberDays/Scenes/Lake.unity" };

        public static void BuildMenu() => Build(Path.GetFullPath("Build/Windows"));

        public static void BuildWindows()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-buildOut");
            bool ok = Build(i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.GetFullPath("Build/Windows"));
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Build(string dir)
        {
            Directory.CreateDirectory(dir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = Path.Combine(dir, "AmberDays.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[AmberDays][Build] {s.result} · {s.totalErrors}개 오류 · {s.totalSize / (1024 * 1024)} MB · {s.totalTime.TotalSeconds:0}초 → {dir}");
            return s.result == BuildResult.Succeeded;
        }
    }
}
