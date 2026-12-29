using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HolonTerm.EditorTools
{
    public static class Build
    {
        const string ScenePath = "Assets/HolonTerm/Main.unity";
        const string IconPath = "Assets/HolonTerm/Icon/AppIcon.png";

        [MenuItem("HolonTerm/Build macOS")]
        public static void Mac() => Run(BuildTarget.StandaloneOSX, "Build/HolonTerm.app", BuildOptions.None);

        public static void MacDevelopment() => Run(BuildTarget.StandaloneOSX, "Build/HolonTerm.app", BuildOptions.Development);

        [MenuItem("HolonTerm/Build Windows")]
        public static void Windows() => Run(BuildTarget.StandaloneWindows64, "Build/windows/HolonTerm.exe", BuildOptions.None);

        public static void WindowsDevelopment() => Run(BuildTarget.StandaloneWindows64, "Build/windows/HolonTerm.exe", BuildOptions.Development);

        [MenuItem("HolonTerm/Build Linux")]
        public static void Linux() => Run(BuildTarget.StandaloneLinux64, "Build/linux/HolonTerm", BuildOptions.None);

        public static void LinuxDevelopment() => Run(BuildTarget.StandaloneLinux64, "Build/linux/HolonTerm", BuildOptions.Development);

        // The default icon, from which Unity makes the sizes for every platform. Drawn in art/icon.svg
        static void SetIcon()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(IconPath);
            if (importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        static void Run(BuildTarget target, string output, BuildOptions options)
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            PlayerSettings.companyName = "Kenji Nakagaki";
            PlayerSettings.productName = "HolonTerm";
            SetIcon();
            PlayerSettings.bundleVersion = File.ReadAllText("VERSION").Trim();
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.holonterm.HolonTerm");
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1440;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            // Start straight in cyberspace, without the "Made with Unity" screen (optional since Unity 6)
            PlayerSettings.SplashScreen.show = false;
#if UNITY_EDITOR_OSX
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
#endif

            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, output,
                target, options);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
