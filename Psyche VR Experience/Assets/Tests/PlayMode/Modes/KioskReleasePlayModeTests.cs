using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PsycheVR.Modes.PlayModeTests
{
    /// <summary>
    /// The Event kiosk release build in the real Bedroom scene: a fresh app start ends in free play with no
    /// hand-over message, the first staff reset hold arms kiosk mode and shows "Kiosk mode activated" once,
    /// and from then on every session ends with the hand-over message. Other builds never arm it.
    /// </summary>
    public class KioskReleasePlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Bedroom.unity";
        private const string SceneName = "Bedroom";

        private static readonly Type Manager = Type.GetType("PsycheVR.Modes.GameModeManager, Assembly-CSharp", true);
        private static readonly Type ModeType = Type.GetType("PsycheVR.Modes.GameMode, Assembly-CSharp", true);
        private static readonly Type Arming = Type.GetType("PsycheVR.Kiosk.KioskArming, Assembly-CSharp", true);
        private object previousActive, previousStart, previousArmingBuild;
        private float previousTimeScale;

        private static object Mode(string name) => Enum.Parse(ModeType, name);
        private static void Set(string property, object value) => Manager.GetProperty(property).SetValue(null, value);
        private static bool IsArmed => (bool)Arming.GetProperty("IsArmed").GetValue(null);
        private static void CallArming(string method) => Arming.GetMethod(method).Invoke(null, null);

        private static MonoBehaviour[] All(string typeName) =>
            UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(c => c != null && c.GetType().Name == typeName).ToArray();

        private static string[] MessageTitles() =>
            All("HandoverMessage").SelectMany(m => m.GetComponentsInChildren<TMPro.TMP_Text>(true)).Select(t => t.text).ToArray();

        [SetUp]
        public void Remember()
        {
            previousActive = Manager.GetProperty("ActiveMode").GetValue(null);
            previousStart = Manager.GetProperty("StartMode").GetValue(null);
            previousArmingBuild = Manager.GetProperty("KioskArmingBuild").GetValue(null);
            previousTimeScale = Time.timeScale;
            CallArming("Clear");
            LogAssert.ignoreFailingMessages = true;
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            var bedroom = SceneManager.GetSceneByName(SceneName);
            if (bedroom.IsValid() && bedroom.isLoaded)
            {
                var empty = SceneManager.CreateScene("After " + SceneName + " " + Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(bedroom);
            }
            foreach (var message in All("HandoverMessage"))
                UnityEngine.Object.Destroy(message.gameObject);
            Set("ActiveMode", previousActive);
            Set("StartMode", previousStart);
            Set("KioskArmingBuild", previousArmingBuild);
            Time.timeScale = previousTimeScale;
            CallArming("Clear");
            Type.GetType("PsycheVR.Gameplay.HandPhysics, Assembly-CSharp", true).GetProperty("Locked").SetValue(null, false);
            LogAssert.ignoreFailingMessages = false;
        }

        /// <summary>Boots the scene as an Event build would, with or without kiosk arming.</summary>
        private static IEnumerator BootEvent(bool armingBuild)
        {
            Set("KioskArmingBuild", armingBuild);
            Set("StartMode", Mode("Event"));
            Set("ActiveMode", Mode("Event"));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        private static IEnumerator HoldReset()
        {
            var reset = All("KioskResetListener").Single();
            reset.GetType().GetMethod("ResetRoom", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(reset, null);
            // SwitchTo loads at the end of the frame; give the new scene its Awake and Start.
            yield return null;
            yield return null;
            yield return null;
        }

        /// <summary>Ends the session the way the clock does, with the video taken away so free play starts at once.</summary>
        private static IEnumerator EndSession()
        {
            var session = All("KioskSession").Single();
            session.GetType().GetField("launchVideo", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(session, null);
            session.GetType().GetMethod("BeginEnding").Invoke(session, new object[] { "test" });
            yield return null;
            yield return null;
            Assert.That(session.GetType().GetProperty("CurrentPhase").GetValue(session).ToString(), Is.EqualTo("FreePlay"));
        }

        [Test]
        public void HandoverShowsWhenSwitchedOnOrWhenAnArmingBuildIsArmed()
        {
            var shows = Arming.GetMethod("ShowsHandover");
            bool Shows(bool switchOn, bool build, bool armed) => (bool)shows.Invoke(null, new object[] { switchOn, build, armed });
            Assert.That(Shows(false, false, false), Is.False);
            Assert.That(Shows(false, false, true), Is.False, "Other builds ignore a stored armed flag.");
            Assert.That(Shows(false, true, false), Is.False, "A fresh kiosk release plays like a personal headset.");
            Assert.That(Shows(false, true, true), Is.True);
            Assert.That(Shows(true, false, false), Is.True, "The session's own switch still works in any build.");
        }

        [UnityTest]
        public IEnumerator FreshKioskReleaseEndsInFreePlayWithNoMessage()
        {
            yield return BootEvent(armingBuild: true);
            yield return EndSession();
            Assert.That(All("HandoverMessage"), Is.Empty, "Nothing tells the player to hand the headset back before kiosk mode is armed this app start.");
        }

        [UnityTest]
        public IEnumerator ResetHoldArmsKioskModeAndShowsTheNoticeOnce()
        {
            yield return BootEvent(armingBuild: true);
            yield return HoldReset();

            Assert.That(IsArmed, Is.True);
            Assert.That(MessageTitles(), Does.Contain("Kiosk mode activated"), "The room after the arming hold shows the notice.");
            var shown = All("HandoverMessage").SelectMany(m => m.GetComponentsInChildren<TMPro.TMP_Text>(false)).Select(t => t.text).ToArray();
            Assert.That(shown, Has.None.Contains("END OF YOUR SESSION"), "The notice is not an end-of-session card.");

            // While the notice is up: no controller card, and both triggers do not start the session.
            Assert.That((bool)Arming.GetProperty("NoticeShowing").GetValue(null), Is.True);
            Assert.That(GameObject.Find("ControllerGuideCanvas"), Is.Null, "The controller card waits for the notice.");
            var session = All("KioskSession").Single();
            Assert.That(session.GetType().GetProperty("CurrentPhase").GetValue(session).ToString(), Is.EqualTo("Armed"));

            yield return new WaitForSecondsRealtime(6.6f);
            Assert.That((bool)Arming.GetProperty("NoticeShowing").GetValue(null), Is.False);
            Assert.That(All("HandoverMessage"), Is.Empty, "The notice has faded away.");
            Assert.That(GameObject.Find("ControllerGuideCanvas"), Is.Not.Null, "The controller card appears once the notice has gone.");

            foreach (var message in All("HandoverMessage"))
                UnityEngine.Object.Destroy(message.gameObject);
            yield return HoldReset();
            Assert.That(All("HandoverMessage"), Is.Empty, "The notice shows only once.");
            Assert.That(IsArmed, Is.True, "Kiosk mode stays armed.");
        }

        [UnityTest]
        public IEnumerator ArmedKioskReleaseEndsWithTheHandoverMessage()
        {
            CallArming("Arm");
            CallArming("TakePendingNotice");
            yield return BootEvent(armingBuild: true);
            yield return EndSession();
            Assert.That(All("HandoverMessage").Length, Is.EqualTo(1), "Every session ends with the hand-over message once armed.");
            Assert.That(MessageTitles(), Has.Some.Contains("Thanks"));
        }

        [UnityTest]
        public IEnumerator OtherEventBuildsNeverArmKioskMode()
        {
            yield return BootEvent(armingBuild: false);
            yield return HoldReset();
            Assert.That(IsArmed, Is.False);
            Assert.That(All("HandoverMessage"), Is.Empty);
        }
    }
}
