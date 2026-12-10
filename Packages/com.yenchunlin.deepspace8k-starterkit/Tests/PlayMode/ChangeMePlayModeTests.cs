// Deep Space 8K Unity Starter Kit — checks that the "Parameters" Inspector fields of the examples really change
// what you see WHILE PLAYING (not only after the next Play): the test opens a scene with simulated people,
// changes a field the way you would in the Inspector, waits two frames and looks at the objects on screen.
// Results are SIMULATOR results on a laptop.

using System.Collections;
using NUnit.Framework;
using DeepSpaceKit.Examples;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DeepSpaceKit.Tests
{
    public class ChangeMePlayModeTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return PlayModeTestUtil.LoadEmptyScene();
        }

        /// <summary>Loads an example scene on a private port with two simulated people who stand still enough to be found.</summary>
        static IEnumerator OpenWithPeople(string scene, int people)
        {
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(scene), $"{scene} must be in Build Settings");
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;
            DeepSpace.Tracking.OpenPort(0); // no data from a real tracker or another Unity on this computer
            var sim = Object.FindFirstObjectByType<DeepSpaceSimulator>();
            sim.mouseControl = false;
            sim.keyboardControl = false;
            foreach (var nav in Object.FindObjectsByType<KitNavigation>(FindObjectsSortMode.None)) nav.enabled = false;
            Random.InitState(20261207);
            sim.StartCrowdTest(people);
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 1.5f) yield return null;
            Assert.Greater(DeepSpace.Participants.Count, 0, "simulated people are on the floor");
        }

        static Color ColourOf(Renderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.GetColor("_Color");
        }

        static void AssertNear(float expected, float actual, string what) => Assert.AreEqual(expected, actual, 0.01f, what);

        [UnityTest]
        public IEnumerator EmptyProject_MarkAndWallLight_FollowTheInspectorWhilePlaying()
        {
            yield return OpenWithPeople("EmptyProject", 2);
            var script = Object.FindFirstObjectByType<MyFirstInteraction>();
            Assert.IsNotNull(script);

            // what a student does in the Inspector during Play
            script.useEachPersonsColour = false;
            script.ringColour = Color.red;
            script.ringRadius = 1.2f;            // metres: 4 x the standard ring of 0.3 m
            script.wallLightColour = Color.green;
            script.wallLightRadius = 1.5f;       // metres: a disc 3 m wide
            script.wallLightHeight = 6f;         // metres above the floor
            yield return null;
            yield return null;

            int marks = 0, lights = 0;
            foreach (Transform child in script.transform)
            {
                if (child.name.StartsWith("Person "))
                {
                    marks++;
                    AssertNear(4f, child.localScale.x, "ring scaled to Ring Radius");
                    Assert.AreEqual(Color.red, ColourOf(child.Find("ring").GetComponent<Renderer>()), "ring uses Ring Colour");
                }
                else if (child.name.StartsWith("Wall light "))
                {
                    lights++;
                    AssertNear(3f, child.localScale.x, "wall light diameter = 2 x Wall Light Radius");
                    AssertNear(6f, child.position.y, "wall light at Wall Light Height");
                    Assert.AreEqual(Color.green, ColourOf(child.GetComponent<Renderer>()), "wall light uses Wall Light Colour");
                }
            }
            Assert.Greater(marks, 0, "a mark exists for every person");
            Assert.AreEqual(marks, lights, "one wall light per mark");
        }

        [UnityTest]
        public IEnumerator Example03_RingRadiusAndColour_FollowTheInspectorWhilePlaying()
        {
            yield return OpenWithPeople("03_FollowDots", 2);
            var script = Object.FindFirstObjectByType<E03_FollowDots>();
            script.ringRadius = 0.9f;            // 3 x the standard 0.3 m
            script.useEachPersonsColour = false;
            script.ringColour = Color.yellow;
            yield return null;
            yield return null;

            int rings = 0;
            foreach (Transform child in script.transform)
            {
                if (!child.name.StartsWith("Person ")) continue;
                rings++;
                AssertNear(3f, child.localScale.x, "ring scaled to Ring Radius");
                Assert.AreEqual(Color.yellow, ColourOf(child.Find("ring").GetComponent<Renderer>()), "ring uses Ring Colour");
            }
            Assert.Greater(rings, 0);
        }

        [UnityTest]
        public IEnumerator Example05_ZonesCanBeMovedResizedAndAddedWhilePlaying()
        {
            yield return OpenWithPeople("05_Zones", 1);
            var script = Object.FindFirstObjectByType<E05_Zones>();
            script.zones[0].center = new Vector2(0f, 0f);
            script.zones[0].radius = 3f;
            script.zones.Add(new E05_Zones.Zone { name = "E", center = new Vector2(6f, 3f), radius = 1f });
            yield return null;
            yield return null;

            Transform zoneA = script.transform.Find("Zone A");
            Assert.IsNotNull(zoneA);
            Transform fill = zoneA.Find("fill");
            AssertNear(0f, fill.position.x, "zone A moved to x = 0");
            AssertNear(0f, fill.position.z, "zone A moved to z = 0");
            AssertNear(6f, fill.localScale.x, "zone A diameter = 2 x radius");

            Transform zoneE = script.transform.Find("Zone E");
            Assert.IsNotNull(zoneE, "a zone added in the Inspector appears");
            AssertNear(6f, zoneE.Find("fill").position.x, "new zone at its centre");
        }

        [UnityTest]
        public IEnumerator EmptyProject_ExampleText_CanBeSwitchedOffInTheInspector()
        {
            yield return OpenWithPeople("EmptyProject", 1);
            var script = Object.FindFirstObjectByType<MyFirstInteraction>();
            Transform caption = script.transform.Find("Caption (wall)");
            Assert.IsNotNull(caption, "Empty Project shows the three caption lines on the wall");
            Assert.IsTrue(caption.gameObject.activeSelf, "ticked by default");

            script.showTheExampleTextOnTheWall = false; // what a student does for their own piece
            yield return null;
            Assert.IsFalse(caption.gameObject.activeSelf, "unticked: no example text on the wall");

            script.showTheExampleTextOnTheWall = true;
            yield return null;
            Assert.IsTrue(caption.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator DataDisplay_WithShowDebugUiZero_TheHKeyDoesNothing()
        {
            yield return OpenWithPeople("03_FollowDots", 1);
            var hud = Object.FindFirstObjectByType<DeepSpaceHud>();
            Assert.IsNotNull(hud);
            Assert.IsFalse(hud.Visible, "the data display starts hidden");

            DeepSpace.Rig.Settings.showDebugUi = 0;   // the exhibition setting
            hud.Toggle();                             // what the H key does
            Assert.IsFalse(hud.Visible, "\"showDebugUi\": 0 = the H key does nothing");
            hud.SetVisible(true);
            Assert.IsFalse(hud.Visible, "... and a script cannot show it by accident either");
            hud.Toggle(technicianKey: true);          // Ctrl + H: the technician's key
            Assert.IsTrue(hud.Visible, "Ctrl + H still shows it, to check the tracking on site");
            yield return null;
            yield return null;
            Assert.IsTrue(hud.Visible, "... and it stays open");
            hud.Toggle(technicianKey: true);
            Assert.IsFalse(hud.Visible);

            DeepSpace.Rig.Settings.showDebugUi = 1;
            hud.Toggle();
            Assert.IsTrue(hud.Visible, "\"showDebugUi\": 1 = H shows the data display");
        }
    }
}
