using UnityEngine;

namespace PsycheVR.Kiosk
{
    /// <summary>
    /// Kiosk mode for the Event kiosk release build. Each time the app starts it plays like a personal headset:
    /// the launch video is followed by free play with no hand-over message. The first completed staff reset hold
    /// arms kiosk mode, shows "Kiosk mode activated" once after the reload, and from then on every session ends
    /// with the hand-over message. The armed state lives in memory only: it survives the reset reloads and is
    /// gone when the app is closed, so staff arm it again at every app start. Other builds never read or write it.
    /// </summary>
    public static class KioskArming
    {
        private static bool _armed;
        private static bool _noticePending;

        /// <summary>Shown once, after the reload that follows the arming hold.</summary>
        public const string ActivatedText = "Kiosk mode activated";

        /// <summary>Unscaled time at which the "Kiosk mode activated" notice has faded away.</summary>
        private static float _noticeEndsAt = -1f;

        /// <summary>
        /// True while the "Kiosk mode activated" notice is on screen. The controller guide and the visitor's
        /// two-trigger start wait for it to fade.
        /// </summary>
        public static bool NoticeShowing => Time.unscaledTime < _noticeEndsAt;

        /// <summary>Marks the notice as on screen for <paramref name="seconds"/> from now.</summary>
        public static void NoticeShownFor(float seconds) => _noticeEndsAt = Time.unscaledTime + Mathf.Max(0f, seconds);

        /// <summary>True once kiosk mode has been armed since the app started.</summary>
        public static bool IsArmed => _armed;

        /// <summary>
        /// Whether the hand-over message follows the launch video.
        /// </summary>
        /// <param name="messageSwitchOn">The session's own switch, which turns the message on in any build.</param>
        /// <param name="armingBuild">True in the Event kiosk release build.</param>
        /// <param name="armed">True once kiosk mode has been armed.</param>
        public static bool ShowsHandover(bool messageSwitchOn, bool armingBuild, bool armed) =>
            messageSwitchOn || (armingBuild && armed);

        /// <summary>
        /// Arms kiosk mode. The first call also queues the one-time notice; later calls change nothing.
        /// </summary>
        /// <returns>True when this call armed it.</returns>
        public static bool Arm()
        {
            if (_armed)
                return false;

            _armed = true;
            _noticePending = true;
            return true;
        }

        /// <summary>Returns true once after <see cref="Arm"/> first armed kiosk mode, and clears the notice.</summary>
        public static bool TakePendingNotice()
        {
            if (!_noticePending)
                return false;

            _noticePending = false;
            return true;
        }

        /// <summary>Back to the state of a fresh app start. Used by tests.</summary>
        public static void Clear()
        {
            _noticeEndsAt = -1f;
            _armed = false;
            _noticePending = false;
        }

        /// <summary>A fresh app start is never armed, even when the editor keeps statics between Play sessions.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnAppStart() => Clear();
    }
}
