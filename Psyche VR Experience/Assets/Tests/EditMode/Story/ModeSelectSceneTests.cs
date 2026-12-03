using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PsycheVR.Story.Tests
{
    /// <summary>
    /// TG-406, TG-407 and TG-234 as the scene holds them: one select screen that is on only while choosing, a start
    /// point per mode, the Event room shared by Event and the select screen, the hand-over message off, and the
    /// Event interactables copied into Story mission control.
    /// </summary>
    public class ModeSelectSceneTests
    {
        private const string ScenePath = "Assets/Scenes/Bedroom.unity";
        private Scene scene;
        private bool wasLoaded;
        private MonoBehaviour[] behaviours;

        [OneTimeSetUp]
        public void OpenBedroom()
        {
            scene = SceneManager.GetSceneByPath(ScenePath);
            wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            behaviours = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .Where(c => c != null).ToArray();
        }

        [OneTimeTearDown]
        public void CloseBedroom()
        {
            if (!wasLoaded && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
        }

        private MonoBehaviour[] Of(string typeName) => behaviours.Where(c => c.GetType().Name == typeName).ToArray();

        private static object Private(Component c, string field) =>
            c.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(c);

        private static string[] Modes(Component gate) =>
            ((Array)Private(gate, "activeIn")).Cast<object>().Select(m => m.ToString()).OrderBy(m => m).ToArray();

        private static Component GateAbove(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                var gate = t.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && c.GetType().Name == "ModeGate");
                if (gate != null) return gate;
            }
            return null;
        }

        [Test]
        public void EveryModeHasExactlyOneStartPoint()
        {
            var modes = Of("ModeStartPoint").Select(p => p.GetType().GetProperty("Mode").GetValue(p).ToString()).OrderBy(m => m).ToArray();
            Assert.That(modes, Is.EqualTo(new[] { "Event", "Select", "Story" }));
        }

        [Test]
        public void SelectScreenIsOnOnlyWhileChoosing()
        {
            var screen = Of("ModeSelectScreen").Single();
            Assert.That(Modes(GateAbove(screen.transform)), Is.EqualTo(new[] { "Select" }));
            var start = Of("ModeStartPoint").Single(p => p.GetType().GetProperty("Mode").GetValue(p).ToString() == "Select");
            Assert.That(Modes(GateAbove(start.transform)), Is.EqualTo(new[] { "Select" }));
            Assert.That(Private(screen, "startPoint"), Is.SameAs(start), "The card takes its height from the select spot.");

            // The card hangs in front of the player, within reach of a pointing hand and not behind them.
            Vector3 toCard = screen.transform.position - start.transform.position;
            float ahead = Vector3.Dot(start.transform.forward, toCard);
            Assert.That(ahead, Is.InRange(0.5f, 1.2f));
            Assert.That(Mathf.Abs(Vector3.Dot(start.transform.right, toCard)), Is.LessThan(0.05f), "Centred on the player.");
        }

        [Test]
        public void PlayerChoosesInTheEventRoomWithNoKioskOrStoryRunning()
        {
            var room = scene.GetRootGameObjects().Single(go => go.name == "Event_Room");
            Assert.That(Modes(GateAbove(room.transform)), Is.EqualTo(new[] { "Event", "Select" }));
            var selectStart = Of("ModeStartPoint").Single(p => p.GetType().GetProperty("Mode").GetValue(p).ToString() == "Select");
            var eventStart = Of("ModeStartPoint").Single(p => p.GetType().GetProperty("Mode").GetValue(p).ToString() == "Event");
            Assert.That(Vector3.Distance(selectStart.transform.position, eventStart.transform.position), Is.LessThan(0.01f),
                "Choosing Event leaves the player standing where they are.");
            Assert.That(Modes(GateAbove(Of("KioskSession").Single().transform)), Is.EqualTo(new[] { "Event" }), "No kiosk clock while choosing.");
            var storyRoot = scene.GetRootGameObjects().Single(go => go.name == "Story");
            Assert.That(Modes(GateAbove(storyRoot.transform)), Is.EqualTo(new[] { "Story" }), "No story objects while choosing.");
        }

        [Test]
        public void HandoverMessageIsSwitchedOff()
        {
            Assert.That(Private(Of("KioskSession").Single(), "showHandoverMessage"), Is.False);
        }

        [Test]
        public void EventInteractablesAreAlsoInStoryMissionControl()
        {
            var props = scene.GetRootGameObjects().Single(go => go.name == "StoryFreePlayProps");
            Assert.That(Modes(GateAbove(props.transform)), Is.EqualTo(new[] { "Story" }));
            var names = props.transform.Cast<Transform>().Select(t => t.name).ToArray();
            Assert.That(names.Count(n => n.StartsWith("InteractiveBook")), Is.EqualTo(4));
            Assert.That(names.Count(n => n.StartsWith("ScrappedPlan_")), Is.EqualTo(6));
            foreach (var one in new[] { "MissionHeadset", "CoffeeMug" })
                Assert.That(names, Does.Contain(one));
            Assert.That(names.Where(n => n.StartsWith("BasketBall") || n == "Basketball_Hoop" || n == "EventBookshelf"), Is.Empty,
                "The bookshelf, the basketballs and the hoop are not in Story mission control.");

            // The three shelf books rest on the bedroom bookshelf, not in mission control.
            var bedroomShelf = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == "bookshelf");
            Bounds shelfBounds = bedroomShelf.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            foreach (var book in new[] { "InteractiveBook 1", "InteractiveBook PsycheAtMars", "InteractiveBook CallingPsyche" })
            {
                var b = props.transform.Find(book).GetComponentInChildren<Renderer>().bounds;
                Assert.That(shelfBounds.Contains(b.center), Is.True, $"{book} sits on the bedroom bookshelf.");
            }

            // None of it may lean on the Event room, which is switched off in Story.
            var eventRoom = scene.GetRootGameObjects().Single(go => go.name == "Event_Room").transform;
            var eventNames = eventRoom.Cast<Transform>().Select(t => t.name).ToArray();
            foreach (var name in names)
                Assert.That(eventNames, Does.Contain(name), $"{name} is a copy of an Event room object, which must stay where it is.");
            Assert.That(props.GetComponentsInChildren<Transform>(true).All(t => !t.IsChildOf(eventRoom)), Is.True);
        }
    }
}
