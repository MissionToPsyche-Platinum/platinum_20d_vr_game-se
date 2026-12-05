using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PsycheVR.Modes
{
    /// <summary>
    /// Persistent owner of the active <see cref="GameMode"/>.
    /// Created by code before the first scene loads, so no scene has to contain it
    /// and pressing Play in any scene works. It is the only script that stores mode
    /// state; the few systems that care (currently <see cref="ModeSpawnPlacer"/>)
    /// read <see cref="ActiveMode"/>.
    ///
    /// A mode switch is a full reload of the master scene, which resets every
    /// scene object to its saved state. That reload is the whole point: an admin
    /// moving from Event to Story must get Story exactly as a cold boot would.
    /// </summary>
    public sealed class GameModeManager : MonoBehaviour
    {
        /// <summary>The single scene every mode runs in.</summary>
        public const string MasterSceneName = "Bedroom";

        /// <summary>Mode used when the config asset cannot be loaded.</summary>
        public const GameMode FallbackMode = GameMode.Event;

        private const string LogPrefix = "[GameModeManager]";
        private const string RuntimeObjectName = "[GameModeManager]";

        private static GameModeManager instance;

        /// <summary>The mode the master scene is currently running in.</summary>
        public static GameMode ActiveMode { get; private set; } = FallbackMode;

        /// <summary>True when <see cref="ActiveMode"/> is <see cref="GameMode.Story"/>.</summary>
        public static bool IsStory => ActiveMode == GameMode.Story;

        /// <summary>The mode this build boots into, read once from <see cref="GameModeConfig"/>.</summary>
        public static GameMode StartMode { get; private set; } = FallbackMode;

        /// <summary>True when the build opens on the Story / Event select screen.</summary>
        public static bool HasSelectScreen => StartMode == GameMode.Select;

        /// <summary>True in the Event kiosk release build, read once from <see cref="GameModeConfig"/>.</summary>
        public static bool KioskArmingBuild { get; private set; }

        /// <summary>
        /// Where a staff reset of Event mode goes: back to the select screen in a build that has one,
        /// otherwise straight back into Event.
        /// </summary>
        public static GameMode EventResetTarget => HasSelectScreen ? GameMode.Select : GameMode.Event;

        /// <summary>
        /// Raised before an accepted admin restart or mode switch reloads the scene.
        /// The argument is the next mode; ActiveMode still identifies the ending mode.
        /// </summary>
        public static event Action<GameMode> SessionRestarting;

        /// <summary>
        /// Creates the persistent manager before the first scene loads and reads the
        /// default mode from <see cref="GameModeConfig"/>. Runs in builds and in the
        /// editor alike, whatever scene Play starts in.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;

            var go = new GameObject(RuntimeObjectName);
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameModeManager>();

            StartMode = ReadDefaultMode();
            ActiveMode = StartMode;
            var config = GameModeConfig.Load();
            KioskArmingBuild = config != null && config.KioskArming;
            Debug.Log($"{LogPrefix} Booting in {ActiveMode} mode{(KioskArmingBuild ? " (kiosk arming build)" : "")}.");
        }

        /// <summary>
        /// Sets the active mode and reloads the master scene so the target mode starts
        /// from a clean slate. Switching to the current mode is a plain reset.
        /// </summary>
        /// <param name="mode">Mode to start.</param>
        public static void SwitchTo(GameMode mode)
        {
            if (!Application.CanStreamedLevelBeLoaded(MasterSceneName))
            {
                Debug.LogError($"{LogPrefix} Cannot switch to {mode}: scene '{MasterSceneName}' is not in Build Settings.");
                return;
            }

            Debug.Log($"{LogPrefix} Switching {ActiveMode} -> {mode}; reloading '{MasterSceneName}'.");
            SessionRestarting?.Invoke(mode);
            ActiveMode = mode;
            // A reload is a cold boot: the pause menu that may have frozen time is about to
            // be destroyed without restoring it, and time scale survives a scene load.
            Time.timeScale = 1f;
            SceneManager.LoadScene(MasterSceneName, LoadSceneMode.Single);
        }

        private static GameMode ReadDefaultMode()
        {
            var config = GameModeConfig.Load();
            if (config != null)
                return config.DefaultMode;

            Debug.LogError($"{LogPrefix} Resources/{GameModeConfig.AssetName}.asset not found; defaulting to {FallbackMode}.");
            return FallbackMode;
        }

        private void Awake()
        {
            // Guard against a copy dropped into a scene by hand.
            if (instance != null && instance != this)
            {
                Debug.LogWarning($"{LogPrefix} Duplicate on '{gameObject.name}' destroyed; the bootstrapped instance owns mode state.");
                Destroy(gameObject);
            }
        }
    }
}
