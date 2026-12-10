// Deep Space 8K Unity Starter Kit — opens every example scene with simulated people, checks that it runs
// without errors, and saves a screenshot (wall on top, floor below) to docs/images for visual review.
// Results are SIMULATOR results on a laptop.

using System.Collections;
using System.Collections.Generic;
using System.IO;
using DeepSpaceKit.Tuio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DeepSpaceKit.Tests
{
    public class SceneSmokeAndScreenshotTests
    {
        static readonly (string scene, int people, bool hud)[] Scenes =
        {
            ("00_StartHere", 3, false),
            ("01_WallFloorIdentity", 0, false),
            ("02_CoordinatesAndCalibration", 2, false),
            ("03_FollowDots", 4, false),
            ("04_DataInspector", 3, false),
            ("05_Zones", 6, false),
            ("06_AcrossTheSeam", 4, false),
            ("07_Connections", 6, false),
            ("08_WallMirror", 4, false),
            ("09_TrailsAndSparks", 5, false),
            ("10_FallingBalls", 4, false),
            // 11_Unity3DShowcase has its own test with placed people and 3D checks: Showcase3DScreenshotTest.cs
            ("EmptyProject", 3, false),
        };

        /// <summary>
        /// Scenes whose picture needs people at chosen places instead of the random crowd (floor metres:
        /// x = right of the centre, y = towards the wall). 07: five people close enough for lines (closer than 3 m) and
        /// one further away without a line, so the picture shows the rule.
        /// </summary>
        static readonly Dictionary<string, Vector2[]> PlacedPeople = new Dictionary<string, Vector2[]>
        {
            ["07_Connections"] = new[]
            {
                new Vector2(-2.9f, 0.5f), new Vector2(-1.0f, 1.9f), new Vector2(0.7f, -0.1f),
                new Vector2(-1.3f, -1.6f), new Vector2(2.9f, 1.3f), new Vector2(6.0f, -1.9f),
            },
            // Empty Project: three people well apart, so the picture shows three rings and three wall lights
            ["EmptyProject"] = new[] { new Vector2(-4.6f, -0.6f), new Vector2(0.4f, 1.6f), new Vector2(4.9f, -1.9f) },
            // 06: four people standing at different distances from the wall, none below the caption. After the
            // 4 s of the test the light has reached the people close to the wall (glows) and is still on its way to the far one.
            ["06_AcrossTheSeam"] = new[] { new Vector2(-6.0f, 2.4f), new Vector2(-3.2f, -0.4f), new Vector2(-0.3f, 1.4f), new Vector2(7.5f, -2.6f) },
        };

        static IEnumerable SceneCases()
        {
            // .Returns(null) is required by the Unity Test Framework for [UnityTest] cases from a TestCaseSource
            // (without it every case is reported "Invalid: Method has non-void return value").
            foreach (var s in Scenes) yield return new TestCaseData(s.scene, s.people, s.hud).Returns(null).SetName($"Scene_{s.scene}");
        }

        /// <summary>Leave an empty scene behind, so the next test (in any order) starts without this scene's rig and port.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return PlayModeTestUtil.LoadEmptyScene();
        }

        [UnityTest, TestCaseSource(nameof(SceneCases))]
        public IEnumerator RunsWithSimulatedPeople_AndSavesScreenshot(string scene, int people, bool hud)
        {
            Debug.Log($"[KitTest] start scene {scene}");
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(scene), $"{scene} must be in Build Settings");
            // Placed people: the scene's own wandering simulator people are switched off the moment it loads.
            // Otherwise they walk for the first frames and the placed people take over their ids, gliding in from where the
            // wanderers were (in 06 the light that started above the wanderers would still run to the placed people's feet).
            void NoWanderers(Scene loaded, LoadSceneMode mode)
            {
                foreach (var s in Object.FindObjectsByType<DeepSpaceSimulator>(FindObjectsSortMode.None)) s.wanderersAtStart = 0;
            }
            bool placedOnly = PlacedPeople.ContainsKey(scene);
            if (placedOnly) SceneManager.sceneLoaded += NoWanderers;
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;
            if (placedOnly) SceneManager.sceneLoaded -= NoWanderers;

            Assert.IsNotNull(DeepSpace.Rig, "scene has a Deep Space Rig");
            Assert.IsNotNull(DeepSpace.Tracking, "scene has Deep Space Tracking");
            Assert.AreEqual(1, Object.FindObjectsByType<DeepSpaceTracking>(FindObjectsSortMode.None).Length, "exactly one tracking component (no leftovers from earlier scenes)");

            // Isolation: move the scene's TUIO listener from 3333 to a free port, so data from a real tracker,
            // the TUIO test sender or another Unity on this computer cannot change the number of people.
            DeepSpace.Tracking.OpenPort(0);

            // Same layout as on site (two 16:9 surfaces), deterministic crowd.
            DeepSpace.Rig.Settings.displayLayout = "dual";
            DeepSpace.Rig.ApplyDisplayLayout();
            var hudComponent = Object.FindFirstObjectByType<DeepSpaceHud>();
            if (hudComponent != null) hudComponent.SetVisible(hud);
            var sim = Object.FindFirstObjectByType<DeepSpaceSimulator>();
            Assert.IsNotNull(sim);
            // Ignore real keyboard and mouse: someone typing at the computer must not change the test.
            sim.mouseControl = false;
            sim.keyboardControl = false;
            foreach (var nav in Object.FindObjectsByType<KitNavigation>(FindObjectsSortMode.None)) nav.enabled = false;
            Random.InitState(20261207);
            // Placed people: the simulator is switched off and the same tracking frame is handed in every frame
            // (a person who is no longer reported would leave).
            List<TuioPoint> placedFrame = null;
            if (PlacedPeople.TryGetValue(scene, out Vector2[] places))
            {
                Assert.AreEqual(people, places.Length, "one place per person");
                sim.ClearAll();
                sim.enabled = false;
                placedFrame = new List<TuioPoint>();
                for (int i = 0; i < places.Length; i++)
                {
                    Vector2 raw = DeepSpace.Mapping.FloorToTracking(places[i]); // metres -> the 0..1 values a tracker would send
                    placedFrame.Add(new TuioPoint(i + 1, raw.x, raw.y));
                }
            }
            else if (people > 0) sim.StartCrowdTest(people);
            else sim.ClearAll();

            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 4f)
            {
                if (placedFrame != null) DeepSpace.Tracking.SubmitSimulatorFrame(placedFrame);
                yield return null;
            }

            Assert.AreEqual(people, DeepSpace.Participants.Count, "every simulated person is tracked");

            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                SaveScreenshot(scene);
        }

        static void SaveScreenshot(string name)
        {
            Camera wall = DeepSpace.Rig.WallCamera, floor = DeepSpace.Rig.FloorCamera;
            const int w = 1600, h = 900, gap = 8;

            // Overlay canvases (HUD, menu) are not drawn by Camera.Render: attach them to the wall camera for the capture.
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = wall;
                c.planeDistance = 0.4f;
            }

            var image = new Texture2D(w, h * 2 + gap, TextureFormat.RGB24, false);
            var fill = new Color32[image.width * image.height];
            for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(40, 44, 56, 255);
            image.SetPixels32(fill);
            Render(wall, image, w, h, h + gap);
            Render(floor, image, w, h, 0);
            image.Apply();

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "images"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            Object.Destroy(image);
        }

        static void Render(Camera cam, Texture2D target, int w, int h, int y)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            Rect oldRect = cam.rect;
            cam.targetTexture = rt;
            cam.rect = new Rect(0, 0, 1, 1);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            target.ReadPixels(new Rect(0, 0, w, h), 0, y);
            RenderTexture.active = null;
            cam.targetTexture = null;
            cam.rect = oldRect;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
