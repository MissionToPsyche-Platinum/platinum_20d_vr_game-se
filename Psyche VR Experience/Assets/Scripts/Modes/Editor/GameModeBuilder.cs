using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PsycheVR.Modes.Editor
{
    /// <summary>
    /// Builds the Android flavors of the game. Select is the one APK that holds both modes: it opens on
    /// the Story / Event select screen. Event and Story boot straight into one mode. Release (Event kiosk)
    /// is the Event build for the Psyche team: no session uploads, and kiosk mode armed by the staff hold.
    /// Each build temporarily writes the flavor's start mode into
    /// <c>Assets/Resources/GameModeConfig.asset</c>, builds the master scene as the
    /// only scene, and then restores the asset, so the checked-in default never changes.
    ///
    /// Menu: Tools &gt; Build APK. Command line:
    /// <c>Unity -batchmode -quit -buildTarget Android -projectPath &lt;project&gt;
    /// -executeMethod PsycheVR.Modes.Editor.GameModeBuilder.BuildBoth</c>.
    /// </summary>
    public static class GameModeBuilder
    {
        private const string LogPrefix = "[GameModeBuilder]";
        private const string MenuRoot = "Tools/Build APK/";

        /// <summary>Asset the runtime reads its default mode from.</summary>
        private const string ConfigAssetPath = "Assets/Resources/" + GameModeConfig.AssetName + ".asset";

        /// <summary>Serialized field on <see cref="GameModeConfig"/> that holds the default.</summary>
        private const string DefaultModeProperty = "defaultMode";
        private const string KioskArmingProperty = "kioskArming";
        private const string SessionUploadsProperty = "sessionUploads";

        /// <summary>The only scene shipped in either flavor.</summary>
        private const string MasterScenePath = "Assets/Scenes/" + GameModeManager.MasterSceneName + ".unity";

        /// <summary>Output folder, relative to the repository root (one level above Assets).</summary>
        private const string OutputFolder = "Builds/Android";

        private const string OutputFilePrefix = "PsycheVR-";
        private const string OutputFileExtension = ".apk";

        private const int ExitCodeFailure = 1;

        [MenuItem(MenuRoot + "Select screen (Story and Event)", priority = 0)]
        public static void BuildSelect() => BuildFlavors(GameMode.Select);

        [MenuItem(MenuRoot + "Event")]
        public static void BuildEvent() => BuildFlavors(GameMode.Event);

        [MenuItem(MenuRoot + "Story")]
        public static void BuildStory() => BuildFlavors(GameMode.Story);

        [MenuItem(MenuRoot + "Both")]
        public static void BuildBoth() => BuildFlavors(GameMode.Event, GameMode.Story);

        /// <summary>
        /// The Event kiosk release for the Psyche team: Event only, no select screen, no session log upload,
        /// and the hand-over message held back until staff arm kiosk mode with the reset hold.
        /// Command line: <c>-executeMethod PsycheVR.Modes.Editor.GameModeBuilder.BuildKioskRelease</c>.
        /// </summary>
        [MenuItem(MenuRoot + "Release (Event kiosk)", priority = 20)]
        public static void BuildKioskRelease()
        {
            if (!Build(GameMode.Event, KioskRelease) && Application.isBatchMode)
                EditorApplication.Exit(ExitCodeFailure);
        }

        /// <summary>Version name of the Event kiosk release.</summary>
        public const string KioskReleaseVersion = "1.2.0";

        /// <summary>Lowest version code of the Event kiosk release: above the 1.1.0 final build (81), so it installs over it.</summary>
        public const int KioskReleaseMinimumVersionCode = 82;

        /// <summary>What one build writes into the project for its length, besides the start mode.</summary>
        private sealed class Flavor
        {
            public string FileName;
            public string StampName;
            public bool KioskArming;
            public bool SessionUploads = true;
            public string Version;
            public int MinimumVersionCode;
        }

        private static readonly Flavor KioskRelease = new Flavor
        {
            FileName = "EventKiosk",
            StampName = "kiosk",
            KioskArming = true,
            SessionUploads = false,
            Version = KioskReleaseVersion,
            MinimumVersionCode = KioskReleaseMinimumVersionCode
        };

        /// <summary>Path the APK for <paramref name="mode"/> is written to.</summary>
        public static string OutputPathFor(GameMode mode) => OutputPathFor(mode.ToString());

        private static string OutputPathFor(string name)
        {
            var repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            return Path.Combine(repoRoot, OutputFolder, OutputFilePrefix + name + OutputFileExtension);
        }

        private static void BuildFlavors(params GameMode[] modes)
        {
            var allSucceeded = true;
            foreach (var mode in modes)
            {
                if (!Build(mode, null))
                {
                    allSucceeded = false;
                    break;
                }
            }

            if (Application.isBatchMode && !allSucceeded)
                EditorApplication.Exit(ExitCodeFailure);
        }

        /// <summary>
        /// Builds one flavor. Returns true when the player build succeeded. The config
        /// asset is restored to its previous default whether or not the build succeeds.
        /// The asset is re-loaded by path for every read and write: a player build
        /// refreshes the asset database and destroys any object reference held across it.
        /// <paramref name="flavor"/> is null for the plain mode builds.
        /// </summary>
        private static bool Build(GameMode mode, Flavor flavor)
        {
            if (!File.Exists(MasterScenePath))
            {
                Debug.LogError($"{LogPrefix} Master scene not found at '{MasterScenePath}'.");
                return false;
            }

            if (!TryReadDefaultMode(out var originalMode))
                return false;

            var outputPath = flavor != null ? OutputPathFor(flavor.FileName) : OutputPathFor(mode);
            var originalVersion = PlayerSettings.bundleVersion;
            var simulator = SimulatorReference.Detach();

            try
            {
                if (!TryWriteDefaultMode(mode))
                    return false;
                if (flavor != null)
                {
                    if (!TryWriteFlags(flavor.KioskArming, flavor.SessionUploads))
                        return false;
                    PlayerSettings.bundleVersion = flavor.Version;
                }

                SessionBuildPreparation.Prepare(mode, flavor?.StampName, flavor?.MinimumVersionCode ?? 0);
                if (flavor != null && !flavor.SessionUploads)
                {
                    SessionUploadPreparation.EmptyUploadConfig();
                    ClearExportedAssets();
                }
                else
                    SessionUploadPreparation.RefreshUploadConfig();

                Debug.Log($"{LogPrefix} Building {mode} flavor -> {outputPath}");

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { MasterScenePath },
                    locationPathName = outputPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None
                };

                Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                var report = BuildPipeline.BuildPlayer(options);
                if (!ReportResult(mode, report, outputPath))
                    return false;
                return flavor == null || flavor.SessionUploads || ApkHasNoUploadToken(outputPath);
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} {mode} build threw: {ex}");
                return false;
            }
            finally
            {
                simulator.Restore();
                if (!TryWriteDefaultMode(originalMode))
                    Debug.LogError($"{LogPrefix} Could not restore {ConfigAssetPath} to {originalMode}; revert it with git before committing.");
                if (flavor != null)
                {
                    if (!TryWriteFlags(false, true))
                        Debug.LogError($"{LogPrefix} Could not restore the kiosk and upload switches in {ConfigAssetPath}; revert it with git before committing.");
                    PlayerSettings.bundleVersion = originalVersion;
                    AssetDatabase.SaveAssets();
                    if (!flavor.SessionUploads)
                        SessionUploadPreparation.RefreshUploadConfig();
                }
            }
        }

        /// <summary>
        /// Keeps the XR Device Simulator out of player builds. Its settings asset sits in a Resources folder, so a
        /// simulator prefab assigned there (a machine set up for keyboard testing) ships in the APK and loads at
        /// startup even though it only ever runs in the editor: 59 ms of the start freeze on the Quest (profile,
        /// 2026-10-24). The prefab reference and auto-instantiate are cleared for the build and put back after.
        /// </summary>
        private sealed class SimulatorReference
        {
            private const string SettingsPath = "Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset";
            private UnityEngine.Object _prefab;
            private bool _instantiate, _changed;

            public static SimulatorReference Detach()
            {
                var held = new SimulatorReference();
                var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(SettingsPath);
                if (settings == null) return held;
                var so = new SerializedObject(settings);
                var prefab = so.FindProperty("m_SimulatorPrefab");
                var instantiate = so.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab");
                if (prefab == null || instantiate == null || (prefab.objectReferenceValue == null && !instantiate.boolValue)) return held;
                held._prefab = prefab.objectReferenceValue;
                held._instantiate = instantiate.boolValue;
                held._changed = true;
                prefab.objectReferenceValue = null;
                instantiate.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                Debug.Log($"{LogPrefix} XR Device Simulator left out of the build (restored afterwards).");
                return held;
            }

            public void Restore()
            {
                if (!_changed) return;
                var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(SettingsPath);
                if (settings == null) return;
                var so = new SerializedObject(settings);
                so.FindProperty("m_SimulatorPrefab").objectReferenceValue = _prefab;
                so.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab").boolValue = _instantiate;
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>Unity's exported Gradle project, relative to the project folder. Rebuilt by every Android build.</summary>
        private const string ExportedAssetsFolder = "Library/Bee/Android/Prj/IL2CPP/Gradle/unityLibrary/src/main/assets";

        /// <summary>
        /// Deletes the exported Gradle project's assets before a build without uploads. Unity never removes a data
        /// file it no longer produces from that folder, and Gradle packs the whole folder, so an old build's
        /// Resources data (upload token included) would ship again. Unity writes the folder afresh during the build.
        /// </summary>
        private static void ClearExportedAssets()
        {
            if (!Directory.Exists(ExportedAssetsFolder))
                return;
            Directory.Delete(ExportedAssetsFolder, true);
            Debug.Log($"{LogPrefix} Cleared {ExportedAssetsFolder} so no earlier build's data is packed again.");
        }

        /// <summary>
        /// Proves a build without uploads carries no upload token: scans every file in the APK for this machine's
        /// token. A hit deletes the APK and fails the build. Machines with no upload settings have nothing to find.
        /// </summary>
        private static bool ApkHasNoUploadToken(string apkPath)
        {
            var token = SessionUploadPreparation.LocalToken();
            if (token == null)
            {
                Debug.Log($"{LogPrefix} No local upload settings on this machine; nothing to scan the APK for.");
                return true;
            }

            var needle = System.Text.Encoding.UTF8.GetBytes(token);
            string hit = null;
            using (var apk = System.IO.Compression.ZipFile.OpenRead(apkPath))
            {
                foreach (var entry in apk.Entries)
                {
                    using (var stream = entry.Open())
                    {
                        if (StreamContains(stream, needle))
                        {
                            hit = entry.FullName;
                            break;
                        }
                    }
                }
            }

            if (hit == null)
            {
                Debug.Log($"{LogPrefix} Checked: the APK holds no upload token.");
                return true;
            }

            File.Delete(apkPath);
            Debug.LogError($"{LogPrefix} The upload token was found in {hit}; the APK was deleted.");
            return false;
        }

        /// <summary>True when <paramref name="needle"/> occurs in the stream, read in blocks with an overlap.</summary>
        private static bool StreamContains(Stream stream, byte[] needle)
        {
            const int BlockBytes = 1 << 20;
            var buffer = new byte[BlockBytes + needle.Length];
            int carried = 0, read;
            while ((read = stream.Read(buffer, carried, BlockBytes)) > 0)
            {
                int filled = carried + read;
                for (int i = 0; i + needle.Length <= filled; i++)
                {
                    int j = 0;
                    while (j < needle.Length && buffer[i + j] == needle[j]) j++;
                    if (j == needle.Length) return true;
                }
                carried = Math.Min(needle.Length - 1, filled);
                Buffer.BlockCopy(buffer, filled - carried, buffer, 0, carried);
            }
            return false;
        }

        private static bool ReportResult(GameMode mode, BuildReport report, string outputPath)
        {
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                var apkBytes = File.Exists(outputPath) ? new FileInfo(outputPath).Length : 0L;
                Debug.Log($"{LogPrefix} {mode} flavor built: {outputPath} ({apkBytes / (1024 * 1024)} MB, {summary.totalTime:mm\\:ss}).");
                return true;
            }

            Debug.LogError($"{LogPrefix} {mode} flavor {summary.result}: {summary.totalErrors} error(s). See the editor log.");
            return false;
        }

        private static bool TryReadDefaultMode(out GameMode mode)
        {
            mode = GameModeManager.FallbackMode;
            var config = LoadConfig();
            if (config == null)
                return false;

            mode = (GameMode)new SerializedObject(config).FindProperty(DefaultModeProperty).enumValueIndex;
            return true;
        }

        private static bool TryWriteDefaultMode(GameMode mode)
        {
            var config = LoadConfig();
            if (config == null)
                return false;

            var serialized = new SerializedObject(config);
            var property = serialized.FindProperty(DefaultModeProperty);
            if (property.enumValueIndex == (int)mode)
                return true;

            property.enumValueIndex = (int)mode;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            return true;
        }

        /// <summary>Writes the kiosk-arming and upload switches; the checked-in values are off and on.</summary>
        private static bool TryWriteFlags(bool kioskArming, bool sessionUploads)
        {
            var config = LoadConfig();
            if (config == null)
                return false;

            var serialized = new SerializedObject(config);
            serialized.FindProperty(KioskArmingProperty).boolValue = kioskArming;
            serialized.FindProperty(SessionUploadsProperty).boolValue = sessionUploads;
            if (serialized.ApplyModifiedPropertiesWithoutUndo())
            {
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssetIfDirty(config);
            }
            return true;
        }

        private static GameModeConfig LoadConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameModeConfig>(ConfigAssetPath);
            if (config == null)
                Debug.LogError($"{LogPrefix} Config asset not found at '{ConfigAssetPath}'.");
            return config;
        }
    }
}
