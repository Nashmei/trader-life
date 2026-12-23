// TRADER LIFE - Editor setup + iOS build entry points.
// IDENTITY (single source of truth): if your provisioning profile is tied to a
// specific App ID (not wildcard), change BundleId below to match it exactly,
// then run TraderLife > Apply Project Settings before building.
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TraderLife.Editor
{
    public static class TraderLifeIdentity
    {
        public const string ProductName = "TRADER LIFE";
        public const string CompanyName = "TraderLife";
        public const string BundleId = "com.traderlife.game"; // <-- change only if profile App ID differs
        public const string Version = "1.0.0";
        public const string BuildNumber = "1";
    }

    public static class TraderLifeSetup
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("TraderLife/Apply Project Settings")]
        public static void ApplyProjectSettings()
        {
            PlayerSettings.companyName = TraderLifeIdentity.CompanyName;
            PlayerSettings.productName = TraderLifeIdentity.ProductName;
            PlayerSettings.bundleVersion = TraderLifeIdentity.Version;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, TraderLifeIdentity.BundleId);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, TraderLifeIdentity.BundleId);
            PlayerSettings.iOS.buildNumber = TraderLifeIdentity.BuildNumber;
            PlayerSettings.iOS.targetOSVersionString = "13.0";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            // No signing identity is embedded by us. The owner signs the final
            // IPA with their own certificate (see README). Xcode-side signing
            // is forced OFF again by UnsignedBuildPostprocessor.
            PlayerSettings.iOS.appleDeveloperTeamID = "";
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;
            AssetDatabase.SaveAssets();
            Debug.Log("TRADER LIFE: project settings applied. Bundle ID = " + TraderLifeIdentity.BundleId);
        }

        [MenuItem("TraderLife/Create Main Scene")]
        public static void CreateMainScene()
        {
            EnsureMainScene();
            Debug.Log("TRADER LIFE: main scene ready at " + ScenePath +
                      " (game builds itself via Bootstrap; the scene is intentionally near-empty).");
        }

        private static void EnsureMainScene()
        {
            if (File.Exists(ScenePath))
            {
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
                return;
            }
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Bootstrap ([RuntimeInitializeOnLoadMethod]) creates camera/room/UI at runtime.
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        [MenuItem("TraderLife/Build iOS Xcode Project (unsigned)")]
        public static void BuildIOSMenu()
        {
            BuildIOS("Builds/iOS");
        }

        /// <summary>
        /// CLI / CI entry point:
        /// Unity -batchmode -quit -projectPath . -buildTarget iOS \
        ///   -executeMethod TraderLife.Editor.TraderLifeSetup.BuildIOSFromCommandLine \
        ///   -customBuildPath Builds/iOS
        /// </summary>
        public static void BuildIOSFromCommandLine()
        {
            string path = System.Environment.GetEnvironmentVariable("TRADERLIFE_BUILD_PATH");
            if (string.IsNullOrEmpty(path)) path = "Builds/iOS";
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-customBuildPath") path = args[i + 1];
            bool ok = BuildIOS(path);
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool BuildIOS(string outputPath)
        {
            TraderLifeFixTools.PinRequiredShaders();
            TraderLifeFixTools.ApplyBranding();
            ApplyProjectSettings();
            EnsureMainScene();
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputPath,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log("TRADER LIFE iOS build " + (ok ? "SUCCEEDED" : "FAILED") +
                      " -> " + outputPath + " (Xcode project; signing disabled, sign the IPA yourself)");
            return ok;
        }
    }
}
