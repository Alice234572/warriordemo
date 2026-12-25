using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using System.IO;

/// <summary>
/// 打包 Windows 可执行版本。菜单 Demo/构建 Windows 版本 或批处理 -executeMethod BuildPlayer.BuildWindows
/// </summary>
public static class BuildPlayer
{
    [MenuItem("Demo/构建 Windows 版本")]
    public static void BuildWindows()
    {
        try
        {
            PlayerSettings.productName = "勇士传说 Demo";
            PlayerSettings.companyName = "WarriorDemo";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.runInBackground = true;

            string outDir = "Build/Windows";
            Directory.CreateDirectory(outDir);

            string[] scenes =
            {
                "Assets/Scenes/Level_1.unity",
                "Assets/Scenes/Level_2.unity",
                "Assets/Scenes/Level_3.unity"
            };

            BuildPlayerOptions opt = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outDir + "/WarriorDemo.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opt);
            Debug.Log("[BuildPlayer] 结果: " + report.summary.result +
                      "  大小: " + (report.summary.totalSize / 1024f / 1024f).ToString("F1") + " MB" +
                      "  错误: " + report.summary.totalErrors);
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[BuildPlayer] 异常: " + e);
            EditorApplication.Exit(1);
        }
    }
}