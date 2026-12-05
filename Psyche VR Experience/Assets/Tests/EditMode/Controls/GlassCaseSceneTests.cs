using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PsycheVR.Controls.Tests
{
    /// <summary>
    /// TG-404: the glass case over the launch button swings on its hinge line without entering the desk, is never
    /// moved by physics or carried by the hand, and arms the button before it is fully open.
    /// </summary>
    public class GlassCaseSceneTests
    {
        private const string ScenePath = "Assets/Scenes/Bedroom.unity";
        private const float SweepStepDegrees = 5f;
        /// <summary>Metres the glass may come within of the desk top and still count as resting on it.</summary>
        private const float RestTolerance = 0.0005f;

        private Scene scene;
        private bool wasLoaded;
        private MonoBehaviour glassCase;

        [OneTimeSetUp]
        public void OpenBedroom()
        {
            scene = SceneManager.GetSceneByPath(ScenePath);
            wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            glassCase = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .Single(c => c != null && c.GetType().Name == "ButtonCaseController" && c.gameObject.activeSelf);
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void CloseBedroom()
        {
            if (!wasLoaded && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
        }

        private float Number(string property) => (float)glassCase.GetType().GetProperty(property).GetValue(glassCase);

        private Vector3 Swung(Vector3 local, float angle) => (Vector3)glassCase.GetType().GetMethod("SwungPoint")
            .Invoke(glassCase, new object[] { local, angle });

        [Test]
        public void CaseIsMovedOnlyByItsOwnSwing()
        {
            Assert.That(glassCase.GetComponent<HingeJoint>(), Is.Null, "A physics hinge fights the hand and the desk.");
            var body = glassCase.GetComponent<Rigidbody>();
            Assert.That(body, Is.Not.Null);
            Assert.That(body.isKinematic, Is.True, "A dynamic case is pushed into the desk.");
            var grab = glassCase.GetComponent<XRGrabInteractable>();
            Assert.That(grab, Is.Not.Null, "Selecting the case is what opens it.");
            Assert.That(grab.trackPosition || grab.trackRotation, Is.False, "The hand must not carry the case.");
        }

        [Test]
        public void ButtonArmsBeforeTheCaseIsFullyOpen()
        {
            Assert.That(Number("OpenAngle"), Is.EqualTo(90f), "Open means flat on its back.");
            Assert.That(Number("ButtonClearAngle"), Is.GreaterThanOrEqualTo(40f), "Not clear of the button before 40 degrees.");
            Assert.That(Number("ButtonClearAngle"), Is.LessThan(Number("OpenAngle")));
        }

        [Test]
        public void CaseNeverEntersTheDeskDuringItsSwing()
        {
            // The desk top where the open case comes to lie: straight down from above the hinge line, past the case itself.
            Vector3 hinge = Swung((Vector3)glassCase.GetType()
                .GetField("hingeAnchor", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(glassCase), 0f);
            var deskHit = Physics.RaycastAll(hinge + Vector3.up, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !h.collider.transform.IsChildOf(glassCase.transform.parent))
                .OrderBy(h => h.distance).First();
            float deskTop = deskHit.point.y;

            var glass = glassCase.GetComponentsInChildren<MeshFilter>(false);
            Assert.That(glass, Is.Not.Empty);
            for (float angle = 0f; angle <= Number("OpenAngle"); angle += SweepStepDegrees)
            {
                foreach (var pane in glass)
                {
                    Bounds b = pane.sharedMesh.bounds;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var local = b.center + Vector3.Scale(b.extents,
                            new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                        Vector3 inCase = glassCase.transform.InverseTransformPoint(pane.transform.TransformPoint(local));
                        float y = Swung(inCase, angle).y;
                        Assert.That(y, Is.GreaterThanOrEqualTo(deskTop - RestTolerance),
                            $"{pane.name} is {(deskTop - y) * 1000f:0.0} mm inside {deskHit.collider.name} at {angle:0} degrees.");
                    }
                }
            }
        }
    }
}
