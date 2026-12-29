using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Holoterm.EditorTools
{
    public static class Build
    {
        const string ScenePath = "Assets/Holoterm/Main.unity";

        [MenuItem("holoterm/Build macOS")]
        public static void Mac() => Run(BuildTarget.StandaloneOSX, "Build/holoterm.app", BuildOptions.None);

        public static void MacDevelopment() => Run(BuildTarget.StandaloneOSX, "Build/holoterm.app", BuildOptions.Development);

        [MenuItem("holoterm/Build Windows")]
        public static void Windows() => Run(BuildTarget.StandaloneWindows64, "Build/windows/holoterm.exe", BuildOptions.None);

        public static void WindowsDevelopment() => Run(BuildTarget.StandaloneWindows64, "Build/windows/holoterm.exe", BuildOptions.Development);

        static void Run(BuildTarget target, string output, BuildOptions options)
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            PlayerSettings.productName = "holoterm";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1440;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;

            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, output,
                target, options);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
