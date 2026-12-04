using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Deadeye.EditorTools
{
    public static class BuildTool
    {
        public const string Exe = "Build/Windows/Deadeye.exe";

        [MenuItem("Deadeye/5. Build Windows EXE", priority = 5)]
        public static void BuildExe()
        {
            DeadeyeSetup.AlwaysIncludedShaders();
            EnvironmentBuilder.RegisterScenes();
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            Directory.CreateDirectory(Path.GetDirectoryName(Exe));
            var opts = new BuildPlayerOptions
            {
                scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path),
                locationPathName = Exe, target = BuildTarget.StandaloneWindows64, options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[Deadeye] Build {report.summary.result}: {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors → {Path.GetFullPath(Exe)}");
            if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        [MenuItem("Deadeye/6. Build DEVELOPMENT EXE (diagnostics)", priority = 6)]
        public static void BuildDev()
        {
            DeadeyeSetup.AlwaysIncludedShaders();
            EnvironmentBuilder.RegisterScenes();
            var opts = new BuildPlayerOptions { scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path), locationPathName = "Build/WindowsDev/Deadeye.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[Deadeye] Dev build " + report.summary.result);
        }

        [MenuItem("Deadeye/>> DO EVERYTHING (configure, download, build scenes, build EXE)", priority = 0)]
        public static void Everything()
        {
            DeadeyeSetup.Configure();
            AssetFetcher.onFinished = () =>
            {
                EnvironmentBuilder.BuildAll();
                BuildExe();
                EditorUtility.RevealInFinder(Exe);
            };
            AssetFetcher.FetchAll();
        }

        [MenuItem("Deadeye/Open Boot scene (press Play to test)", priority = 20)]
        public static void OpenBoot() { EditorSceneManager.OpenScene(EnvironmentBuilder.Scenes + "Boot.unity"); }

        /// <summary>Command line: Unity.exe -batchmode -projectPath D:\DeadEye -executeMethod Deadeye.EditorTools.BuildTool.Batch -quit</summary>
        public static void Batch()
        {
            DeadeyeSetup.Configure();
            EnvironmentBuilder.BuildAll();
            BuildExe();
        }
    }
}
