using UnityEngine;

namespace PsycheVR.Modes
{
    /// <summary>
    /// Build-level mode configuration. One asset lives at
    /// <c>Assets/Resources/GameModeConfig.asset</c> and is loaded by
    /// <see cref="GameModeManager"/> at startup. The editor's Tools &gt; Build APK
    /// menu (GameModeBuilder) writes the flavor's settings here for the length of one
    /// build and restores them afterwards.
    /// </summary>
    [CreateAssetMenu(fileName = GameModeConfig.AssetName, menuName = "Psyche VR/Game Mode Config")]
    public sealed class GameModeConfig : ScriptableObject
    {
        /// <summary>Resource name the manager loads. Must match the asset file name.</summary>
        public const string AssetName = "GameModeConfig";

        [Tooltip("Mode the application boots into. Select opens on the Story / Event select screen.")]
        [SerializeField] private GameMode defaultMode = GameMode.Event;

        [Tooltip("Event kiosk release: the hand-over message stays off until staff complete the reset hold once after each app start, which arms kiosk mode until the app is closed.")]
        [SerializeField] private bool kioskArming = false;

        [Tooltip("Off: session logs stay on the headset and are never uploaded.")]
        [SerializeField] private bool sessionUploads = true;

        /// <summary>Mode the application boots into.</summary>
        public GameMode DefaultMode => defaultMode;

        /// <summary>True in the Event kiosk release build: the reset hold arms the hand-over message.</summary>
        public bool KioskArming => kioskArming;

        /// <summary>False when this build never uploads session logs.</summary>
        public bool SessionUploads => sessionUploads;

        /// <summary>The build's config asset, or null when it is missing.</summary>
        public static GameModeConfig Load() => Resources.Load<GameModeConfig>(AssetName);
    }
}
