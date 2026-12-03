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
    /// TG-406 and TG-407 in the real Bedroom scene: the app opens on the select screen, each tile starts its mode
    /// by a full reload, Event ends in free play with nothing on screen, and the staff reset returns to the select
    /// screen. Also checks the Story desk props that only physics can prove (TG-402, TG-408).
    /// </summary>
    public class BedroomModePlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Bedroom.unity";
        private const string SceneName = "Bedroom";
        private const float SettleSeconds = 2f;

        private static readonly Type Manager = Type.GetType("PsycheVR.Modes.GameModeManager, Assembly-CSharp", true);
        private static readonly Type ModeType = Type.GetType("PsycheVR.Modes.GameMode, Assembly-CSharp", true);
        private object previousActive, previousStart;
        private float previousTimeScale;

        private static object Mode(string name) => Enum.Parse(ModeType, name);
        private static string Active => Manager.GetProperty("ActiveMode").GetValue(null).ToString();
        private static void Set(string property, object value) => Manager.GetProperty(property).SetValue(null, value);

        private static MonoBehaviour[] All(string typeName, bool includeInactive = true) =>
            UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                    includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(c => c != null && c.GetType().Name == typeName).ToArray();

        private static GameObject Root(string name) =>
            SceneManager.GetSceneByName(SceneName).GetRootGameObjects().Single(go => go.name == name);

        [SetUp]
        public void Remember()
        {
            previousActive = Manager.GetProperty("ActiveMode").GetValue(null);
            previousStart = Manager.GetProperty("StartMode").GetValue(null);
            previousTimeScale = Time.timeScale;
            // A warning-only scene (missing XR device, editor-only assets) must not fail these tests.
            LogAssert.ignoreFailingMessages = true;
        }

        /// <summary>Leaves an empty scene behind, so the live Bedroom (its director, kiosk and rig) cannot touch later tests.</summary>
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
            Set("ActiveMode", previousActive);
            Set("StartMode", previousStart);
            Time.timeScale = previousTimeScale;
            Type.GetType("PsycheVR.Gameplay.HandPhysics, Assembly-CSharp", true).GetProperty("Locked").SetValue(null, false);
            LogAssert.ignoreFailingMessages = false;
        }

        /// <summary>Boots the scene as a build whose start mode is <paramref name="startMode"/> would.</summary>
        private IEnumerator Boot(string startMode)
        {
            Set("StartMode", Mode(startMode));
            Set("ActiveMode", Mode(startMode));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;   // Start
            yield return null;
        }

        private static IEnumerator WaitForReload()
        {
            // SwitchTo loads synchronously at the end of the frame; give the new scene its Awake and Start.
            yield return null;
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator AppOpensOnTheSelectScreenWithNeitherModeRunning()
        {
            yield return Boot("Select");

            var screen = All("ModeSelectScreen", false).Single();
            Assert.That(screen.isActiveAndEnabled, Is.True);
            Assert.That(Root("Kiosk").activeSelf, Is.False, "No kiosk clock while choosing.");
            Assert.That(Root("Story").activeSelf, Is.False, "No story while choosing.");
            Assert.That(Root("Event_Room").activeSelf, Is.True, "The player chooses standing in the Event room.");

            var start = All("ModeStartPoint", false).Single(p => p.GetType().GetProperty("Mode").GetValue(p).ToString() == "Select");
            var rig = All("ModeSpawnPlacer", false).Single().transform;
            Assert.That(Vector3.Distance(rig.position, start.transform.position), Is.LessThan(0.05f), "The rig stands on the select spot.");

            // Two tiles, in front of the player, and nothing else in the room answers a hand.
            var tiles = screen.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
            Assert.That(tiles.Length, Is.EqualTo(2));
            foreach (var tile in tiles)
                Assert.That(Vector3.Dot(start.transform.forward, tile.transform.position - start.transform.position), Is.GreaterThan(0.3f));
            var handPhysics = Type.GetType("PsycheVR.Gameplay.HandPhysics, Assembly-CSharp", true);
            Assert.That(handPhysics.GetProperty("Locked").GetValue(null), Is.True, "Hands push nothing on the select screen.");
        }

        [UnityTest]
        public IEnumerator ChoosingStoryStartsStoryFromACleanReload()
        {
            yield return Boot("Select");
            var screen = All("ModeSelectScreen", false).Single();
            screen.GetType().GetMethod("Choose").Invoke(screen, new[] { Mode("Story") });
            yield return WaitForReload();

            Assert.That(Active, Is.EqualTo("Story"));
            Assert.That(All("ModeSelectScreen", false), Is.Empty, "The select screen is gone once a mode runs.");
            Assert.That(Root("Story").activeSelf, Is.True);
            Assert.That(Root("Kiosk").activeSelf, Is.False);
            Assert.That(Root("Event_Room").activeSelf, Is.False);
            var start = All("ModeStartPoint", false).Single(p => p.GetType().GetProperty("Mode").GetValue(p).ToString() == "Story");
            var rig = All("ModeSpawnPlacer", false).Single().transform;
            Assert.That(Vector3.Distance(rig.position, start.transform.position), Is.LessThan(0.05f), "Story starts at its own spot.");
            var handPhysics = Type.GetType("PsycheVR.Gameplay.HandPhysics, Assembly-CSharp", true);
            Assert.That(handPhysics.GetProperty("Locked").GetValue(null), Is.False, "The select screen's lock does not follow the player into Story.");
            var pause = All("PauseMenuController", false).Single();
            Assert.That((bool)pause.GetType().GetProperty("IsMenuVisible").GetValue(pause), Is.False, "Story chosen on the select screen starts without the pause menu.");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Story chosen on the select screen starts running.");
        }

        [UnityTest]
        public IEnumerator ChoosingEventStartsEventAndTheStaffResetReturnsToTheSelectScreen()
        {
            yield return Boot("Select");
            var screen = All("ModeSelectScreen", false).Single();
            screen.GetType().GetMethod("Choose").Invoke(screen, new[] { Mode("Event") });
            yield return WaitForReload();

            Assert.That(Active, Is.EqualTo("Event"));
            Assert.That(All("ModeSelectScreen", false), Is.Empty);
            Assert.That(Root("Kiosk").activeSelf, Is.True);
            Assert.That(Root("Story").activeSelf, Is.False);
            var session = All("KioskSession", false).Single();
            Assert.That(session.GetType().GetProperty("CurrentPhase").GetValue(session).ToString(), Is.EqualTo("Armed"),
                "Event from the select screen starts like any Event session.");

            // The completed staff hold.
            var reset = All("KioskResetListener", false).Single();
            reset.GetType().GetMethod("ResetRoom", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(reset, null);
            yield return WaitForReload();

            Assert.That(Active, Is.EqualTo("Select"));
            Assert.That(All("ModeSelectScreen", false).Length, Is.EqualTo(1), "The staff hold brings the select screen back.");
            Assert.That(Root("Kiosk").activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator EventOnlyBuildStillResetsStraightIntoEvent()
        {
            yield return Boot("Event");
            Assert.That(All("ModeSelectScreen", false), Is.Empty, "A build that boots into Event never shows the select screen.");
            var reset = All("KioskResetListener", false).Single();
            reset.GetType().GetMethod("ResetRoom", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(reset, null);
            yield return WaitForReload();
            Assert.That(Active, Is.EqualTo("Event"));
            Assert.That(Root("Kiosk").activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator EventEndsInFreePlayWithNoMessage()
        {
            yield return Boot("Event");
            var session = All("KioskSession", false).Single();
            Assert.That(session.GetType().GetField("showHandoverMessage", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(session),
                Is.False, "The scene keeps the hand-over message switched off.");

            // End the session the way the clock does, with the video taken away so the ending is immediate.
            session.GetType().GetField("launchVideo", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(session, null);
            session.GetType().GetMethod("BeginEnding").Invoke(session, new object[] { "test" });
            yield return null;
            yield return null;

            Assert.That(session.GetType().GetProperty("CurrentPhase").GetValue(session).ToString(), Is.EqualTo("FreePlay"));
            Assert.That(All("HandoverMessage"), Is.Empty, "Nothing tells the player to hand the headset back.");
        }

        [UnityTest]
        public IEnumerator BedroomBoardShowsTheStoryLineWhenTheSpacecraftIsBuilt()
        {
            yield return Boot("Story");
            var link = All("StoryBuildBoard", false).Single();
            var screen = All("PuzzleBoardScreen", false).Single(s => s.transform.IsChildOf(link.transform));
            var text = (ScriptableObject)link.GetType().GetField("storyText", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(link);
            string line = (string)text.GetType().GetProperty("BuildComplete").GetValue(text);
            Assert.That(screen.GetType().GetProperty("CompleteTitle").GetValue(screen), Is.EqualTo(line));

            // The board owns the bedroom puzzle's completion watcher, which the story reuses.
            var watcher = link.GetComponents<MonoBehaviour>().Single(c => c != null && c.GetType().Name == "PuzzleCompletion");
            Assert.That(watcher.GetType().GetProperty("PuzzleRoot").GetValue(watcher), Is.SameAs(link.transform));

            // What the watcher's Completed event runs.
            link.GetType().GetMethod("ShowComplete", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(link, null);
            yield return null;
            var shown = screen.transform.parent.GetComponentsInChildren<TMPro.TMP_Text>(false).Select(t => t.text).ToArray();
            Assert.That(shown, Does.Contain(line), "The completion page shows the story's line.");
        }

        [UnityTest]
        public IEnumerator BoardScreensFitTheirPlaquesInBothRooms()
        {
            foreach (var mode in new[] { "Story", "Event" })
            {
                yield return Boot(mode);
                foreach (var screen in All("PuzzleBoardScreen", false))
                {
                    var plaque = (Renderer)screen.GetType().GetField("plaque", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(screen);
                    var canvas = screen.transform.parent.GetComponentsInChildren<Canvas>(false).Single(c => c.name == "PuzzleBoardCanvas");
                    var rect = (RectTransform)canvas.transform;
                    var corners = new Vector3[4];
                    rect.GetWorldCorners(corners);
                    float width = Vector3.Distance(corners[0], corners[3]), height = Vector3.Distance(corners[0], corners[1]);
                    // The plaque's own size across and up its face: its local box is flat along local y.
                    Vector3 size = Vector3.Scale(plaque.localBounds.size, plaque.transform.lossyScale);
                    float faceLong = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.z)), faceShort = Mathf.Min(Mathf.Abs(size.x), Mathf.Abs(size.z));
                    Assert.That(width, Is.LessThan(faceLong).And.GreaterThan(faceLong * 0.7f), $"{mode}: screen width fits the plaque.");
                    Assert.That(height, Is.LessThan(faceShort).And.GreaterThan(faceShort * 0.5f), $"{mode}: screen height fits the plaque.");
                    foreach (var corner in corners)
                        Assert.That(plaque.bounds.SqrDistance(corner), Is.LessThan(0.02f * 0.02f), $"{mode}: the screen lies on the plaque.");
                }
            }
        }

        [UnityTest]
        public IEnumerator StoryDeskPropsStayPutUnderPhysics()
        {
            yield return Boot("Story");
            Time.timeScale = 1f;   // Story opens paused; physics needs the clock.

            var model = Root("StorySpacecraftDisplay").transform;
            var stand = Root("StorySpacecraftStand");
            Vector3 modelStart = model.position;
            float standTop = stand.GetComponents<Collider>().Max(c => c.bounds.max.y);
            var console = Root("StoryOpsConsole");
            Assert.That(console.activeInHierarchy, Is.True, "Story has its working console.");
            var toy = SceneManager.GetSceneByName(SceneName).GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "toy_001");
            Vector3 toyStart = toy != null ? toy.position : Vector3.zero;

            var props = Root("StoryFreePlayProps").transform.Cast<Transform>().ToArray();
            var propStarts = props.Select(p => p.position).ToArray();

            yield return new WaitForSeconds(SettleSeconds);

            for (int i = 0; i < props.Length; i++)
                Assert.That(Vector3.Distance(props[i].position, propStarts[i]), Is.LessThan(0.05f),
                    $"{props[i].name} stays where it was placed.");

            Assert.That(Vector3.Distance(model.position, modelStart), Is.LessThan(0.01f), "The model rests on its stand.");
            Assert.That(model.GetComponent<Collider>().bounds.min.y, Is.GreaterThanOrEqualTo(standTop - 0.002f));
            Assert.That(toy, Is.Not.Null);
            Assert.That(Vector3.Distance(toy.position, toyStart), Is.LessThan(0.03f), "The toy stays on its shelf instead of falling through it.");
        }

        [UnityTest]
        public IEnumerator StoryWaterCoolerStandsByTheDeskAndFillsItsGlass()
        {
            yield return Boot("Story");
            Time.timeScale = 1f;   // Story opens paused; physics needs the clock.

            var root = Root("StoryWaterCooler");
            Assert.That(root.activeInHierarchy, Is.True, "Story has the water cooler.");
            var cooler = root.transform.Find("Water_Cooler");
            var glass = root.transform.Find("Glass");
            Vector3 coolerStart = cooler.position, glassStart = glass.position;

            yield return new WaitForSeconds(SettleSeconds);
            Assert.That(Vector3.Distance(cooler.position, coolerStart), Is.LessThan(0.01f), "The cooler stands on the floor.");
            Assert.That(Vector3.Distance(glass.position, glassStart), Is.LessThan(0.03f), "The glass stays on the desk.");

            // Hold the glass under the spout and press Cold: the glass fills.
            var zone = cooler.GetComponentsInChildren<MonoBehaviour>(true).First(m => m.GetType().Name == "WaterFillZone");
            var dispenser = (MonoBehaviour)zone.GetType().GetField("dispenser", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(zone);
            Assert.That(dispenser, Is.Not.Null, "The fill zone knows its dispenser.");
            var body = glass.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.position = zone.GetComponent<Collider>().bounds.center;
            glass.position = body.position;
            dispenser.GetType().GetMethod("PressCold").Invoke(dispenser, null);

            yield return new WaitForSeconds(1.5f);
            var level = glass.GetComponentsInChildren<Transform>(true).First(t => t.name == "Water_Pivot");
            Assert.That(level.localScale.y, Is.GreaterThan(0.2f), "Water rises in the glass while Cold is held.");
            dispenser.GetType().GetMethod("ReleaseCold").Invoke(dispenser, null);
        }
    }
}
