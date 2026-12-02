using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PsycheVR.Story.Tests
{
    /// <summary>
    /// TG-409: the bedroom puzzle board is the designed board (pictures, description, progress), driven by the slap
    /// buttons beside it, and its completion page is wired to the story's "build complete" line.
    /// </summary>
    public class BedroomBoardSceneTests
    {
        private const string ScenePath = "Assets/Scenes/Bedroom.unity";
        private Scene scene;
        private bool wasLoaded;
        private Transform puzzle;

        [OneTimeSetUp]
        public void OpenBedroom()
        {
            scene = SceneManager.GetSceneByPath(ScenePath);
            wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            puzzle = scene.GetRootGameObjects().Single(go => go.name == "Snappable (1)").transform;
        }

        [OneTimeTearDown]
        public void CloseBedroom()
        {
            if (!wasLoaded && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
        }

        // The page manager is the one on its own object; older copies of the component sit on the text objects.
        private MonoBehaviour One(string typeName) => puzzle.GetComponentsInChildren<MonoBehaviour>(false)
            .Single(c => c != null && c.GetType().Name == typeName && c.gameObject.name == typeName);

        private static object Get(Component c, string field) => c.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(c);

        [Test]
        public void BedroomBoardUsesTheDesignedScreenWithAPicturePerPiece()
        {
            var pages = One("InstructionTextManager");
            var screen = One("PuzzleBoardScreen");
            Assert.That(Get(pages, "screen"), Is.SameAs(screen), "The pages are shown on the designed screen, not as plain text.");
            var plaque = (Renderer)Get(screen, "plaque");
            Assert.That(plaque, Is.Not.Null);
            Assert.That(plaque.transform.IsChildOf(puzzle), Is.True, "The screen covers the bedroom plaque, not the Event room's.");
            Assert.That(plaque.GetComponent<MeshFilter>().sharedMesh.name, Is.EqualTo("Exhibit_Plaque"));
            Assert.That(Get(screen, "faceMarker"), Is.Not.Null);
            Assert.That(Get(screen, "titleFont"), Is.Not.Null);
            Assert.That(Get(screen, "bodyFont"), Is.Not.Null);
            var pieces = (System.Array)Get(screen, "pieces");
            Assert.That(pieces.Length, Is.EqualTo(3), "Bus, solar arrays, antenna.");
            foreach (var piece in pieces)
                Assert.That(piece.GetType().GetField("picture").GetValue(piece), Is.Not.Null, "Every piece page has its picture.");
        }

        [Test]
        public void SlapButtonsDriveTheBedroomPagesAndTheOldFaceButtonsAreGone()
        {
            var pages = One("InstructionTextManager");
            var arrows = puzzle.GetComponentsInChildren<MonoBehaviour>(false).Where(c => c != null && c.GetType().Name == "ArrowButton").ToArray();
            Assert.That(arrows.Length, Is.EqualTo(2), "Back and Next.");
            foreach (var arrow in arrows)
            {
                Assert.That(Get(arrow, "manager"), Is.SameAs(pages), $"{arrow.name} turns the bedroom board's pages.");
                Assert.That(arrow.GetComponents<MonoBehaviour>().Any(c => c != null && c.GetType().Name == "SlapKey"), Is.True,
                    $"{arrow.name} is a slap button like the Event room's.");
            }
            Assert.That(puzzle.GetComponentsInChildren<MonoBehaviour>(false).Count(c => c != null && c.GetType().Name == "ResetPieces"), Is.EqualTo(1));
            foreach (var button in new[] { "nextButton", "previousButton" })
            {
                var go = (GameObject)Get(pages, button);
                Assert.That(go, Is.Not.Null);
                Assert.That(go.transform.IsChildOf(puzzle) && go.activeInHierarchy, Is.True);
            }
        }

        [Test]
        public void CompletionPageShowsTheStoryLine()
        {
            var link = puzzle.GetComponents<MonoBehaviour>().Single(c => c != null && c.GetType().Name == "StoryBuildBoard");
            Assert.That(Get(link, "board"), Is.SameAs(One("PuzzleBoardScreen")));
            Assert.That(Get(link, "pages"), Is.SameAs(One("InstructionTextManager")));
            var text = (ScriptableObject)Get(link, "storyText");
            Assert.That(text, Is.Not.Null);
            string line = (string)text.GetType().GetProperty("BuildComplete").GetValue(text);
            Assert.That(line, Is.Not.Empty);
            var director = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true))
                .Single(c => c != null && c.GetType().Name == "StoryDirector");
            Assert.That(Get(director, "bedroomPuzzle"), Is.SameAs(puzzle), "The story and the board watch the same puzzle.");
            Assert.That(Get(director, "storyText"), Is.SameAs(text), "One source for the story wording.");
        }
    }
}
