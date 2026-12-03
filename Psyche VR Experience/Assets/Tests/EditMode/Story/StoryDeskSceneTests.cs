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
    /// TG-401 and TG-402: the Story mission control desk carries its own working ops console and the spacecraft
    /// model on a display stand, and the Event room keeps its console.
    /// </summary>
    public class StoryDeskSceneTests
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
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void CloseBedroom()
        {
            if (!wasLoaded && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
        }

        private GameObject Root(string name) => scene.GetRootGameObjects().Single(go => go.name == name);

        /// <summary>Names of the modes the nearest ModeGate at or above <paramref name="t"/> keeps it active in.</summary>
        private static string[] GateModes(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                var gate = t.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && c.GetType().Name == "ModeGate");
                if (gate == null) continue;
                var modes = (Array)gate.GetType().GetField("activeIn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(gate);
                return modes.Cast<object>().Select(m => m.ToString()).ToArray();
            }
            return new string[0];
        }

        private static Bounds RenderBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(false);
            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        private float DeskTopUnder(Vector3 point, Transform ignore)
        {
            return Physics.RaycastAll(new Vector3(point.x, point.y + 1f, point.z), Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.name.StartsWith("Main_desk") && !h.collider.transform.IsChildOf(ignore))
                .OrderBy(h => h.distance).First().point.y;
        }

        [Test]
        public void EachModeHasItsOwnOpsConsole()
        {
            var consoles = behaviours.Where(c => c.GetType().Name == "OpsConsole").ToArray();
            Assert.That(consoles.Length, Is.EqualTo(2));
            var story = consoles.Single(c => GateModes(c.transform).SequenceEqual(new[] { "Story" }));
            var kiosk = consoles.Single(c => c != story);
            Assert.That(kiosk.transform.root.name, Is.EqualTo("Event_Room"), "The Event room keeps its own console.");
            Assert.That(GateModes(kiosk.transform), Does.Contain("Event").And.Not.Contain("Story"));
            Assert.That(story.enabled && story.gameObject.activeSelf, Is.True);
            foreach (var field in new[] { "screen", "content", "pingKey" })
                Assert.That(story.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(story),
                    Is.Not.Null, $"The Story console needs its {field} to work.");
        }

        [Test]
        public void StoryConsoleStandsOnTheDeskInPlaceOfTheOldComputer()
        {
            var console = Root("StoryOpsConsole");
            Bounds b = RenderBounds(console);
            float desk = DeskTopUnder(b.center, console.transform);
            Assert.That(b.min.y, Is.EqualTo(desk).Within(0.005f), "The console rests on the desk top.");
            var desks = Root("Player_Desk_setup (1)").transform;
            foreach (var name in new[] { "Monitor (8)", "Monitor (9)", "Keyboard 2 (7)", "Computer Mouse 5 (7)" })
                foreach (var old in desks.Cast<Transform>().Where(t => t.name == name))
                    Assert.That(old.gameObject.activeSelf, Is.False, $"{name} is replaced by the console.");
            var clash = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Renderer>(false))
                .Where(r => r.gameObject.activeInHierarchy && !r.transform.IsChildOf(console.transform)
                    && !r.name.StartsWith("Main_desk") && r.bounds.Intersects(b)).Select(r => r.name).ToArray();
            Assert.That(clash, Is.Empty, "Nothing else on the desk may sit inside the console.");
        }

        [Test]
        public void ModelThenConsoleThenLaunchButtonRunLeftToRightAndTheDeskChairIsGone()
        {
            var console = Root("StoryOpsConsole");
            float consoleX = RenderBounds(console).center.x;
            float model = RenderBounds(Root("StorySpacecraftDisplay")).center.x;
            var desks = Root("Player_Desk_setup (1)").transform;
            float button = RenderBounds(desks.Cast<Transform>().Single(t => t.name == "Button_Section (2)").gameObject).center.x;
            float start = Root("StartPoint_Story").transform.position.x;
            Assert.That(model, Is.LessThan(consoleX), "The model stands left of the console.");
            Assert.That(consoleX, Is.LessThan(button), "The launch button is right of the console.");
            Assert.That(consoleX, Is.EqualTo(start).Within(0.05f), "The console is front and centre of the Story start spot.");
            Assert.That(Mathf.DeltaAngle(console.transform.eulerAngles.y, 180f), Is.EqualTo(0f).Within(0.5f), "The console faces the player square on.");
            Assert.That(desks.Cast<Transform>().Any(t => t.name == "Office Chair 3 (7)" && t.gameObject.activeInHierarchy), Is.False,
                "The chair at the player's desk is removed.");
        }

        [Test]
        public void SpacecraftModelRestsOnItsStandClearOfTheDesk()
        {
            var model = Root("StorySpacecraftDisplay");
            var stand = Root("StorySpacecraftStand");
            Assert.That(GateModes(stand.transform), Is.EqualTo(new[] { "Story" }));
            Assert.That(GateModes(model.transform), Is.EqualTo(new[] { "Story" }));
            Assert.That(model.GetComponent<Rigidbody>(), Is.Not.Null);
            Assert.That(model.GetComponents<MonoBehaviour>().Any(c => c != null && c.GetType().Name == "PsycheGrabbable"), Is.True,
                "Phase 2 listens for the grab on this object.");
            var director = behaviours.Single(c => c.GetType().FullName == "PsycheVR.Story.StoryDirector");
            Assert.That(director.GetType().GetField("introSpacecraft", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(director),
                Is.SameAs(model.transform), "The story still points at the same model.");

            float standTop = stand.GetComponents<Collider>().Max(c => c.bounds.max.y);
            Bounds body = model.GetComponent<Collider>().bounds;
            float desk = DeskTopUnder(stand.transform.position, stand.transform);
            Assert.That(standTop - desk, Is.EqualTo(0.12f).Within(0.01f), "The stand lifts the model about 12 cm.");
            Assert.That(body.min.y - standTop, Is.InRange(0f, 0.003f), "The model starts resting on the stand, not dropping onto it.");
            Vector3 top = stand.GetComponents<Collider>().OrderByDescending(c => c.bounds.max.y).First().bounds.center;
            Assert.That(new Vector2(body.center.x - top.x, body.center.z - top.z).magnitude, Is.LessThan(0.03f),
                "The model's weight is over the stand.");

            Bounds b = RenderBounds(model);
            var clash = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Renderer>(false))
                .Where(r => r.gameObject.activeInHierarchy && !r.transform.IsChildOf(model.transform)
                    && !r.transform.IsChildOf(stand.transform) && !r.name.StartsWith("Main_desk") && r.bounds.Intersects(b))
                .Select(r => r.name).ToArray();
            Assert.That(clash, Is.Empty, "The solar panels clear everything else on the desk.");
        }
    }
}
