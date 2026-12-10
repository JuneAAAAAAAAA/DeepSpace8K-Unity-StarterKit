// Deep Space 8K Unity Starter Kit — opens example 11 (Unity 3D Showcase) with 4 simulated people, checks that it
// runs without errors and that its 3D parts exist, and saves docs/images/11_Unity3DShowcase.png (wall on top,
// floor below) for visual review. Results are SIMULATOR results on a laptop.
//
// The scene is loaded by its path (Editor only), so it does not have to be in the Build Settings yet.

#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DeepSpaceKit.Tests
{
    /// <summary>Runs <c>work</c> once at the very end of LateUpdate, after all other scripts (execution order 10000).</summary>
    [DefaultExecutionOrder(10000)]
    public class LateSignal : MonoBehaviour
    {
        public System.Action work;
        public bool done;
        void LateUpdate() { if (done) return; done = true; work(); }
    }

    public class Showcase3DScreenshotTest
    {
        static string ScenePath => DeepSpaceKit.EditorTools.KitPaths.ExampleScene("11_Unity3DShowcase");
        const string ImageName = "11_Unity3DShowcase";
        const int People = 4;

        /// <summary>Leave an empty scene behind, so the next test (in any order) starts without this scene's rig and port.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return PlayModeTestUtil.LoadEmptyScene();
        }

        [UnityTest]
        public IEnumerator Scene_11_Unity3DShowcase_RunsWithFourPeople_AndSavesScreenshot()
        {
            Assert.IsTrue(File.Exists(ScenePath), ScenePath + " exists (menu Deep Space Kit > Rebuild Scene 11)");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            Assert.IsNotNull(DeepSpace.Rig, "scene has a Deep Space Rig");
            Assert.IsNotNull(DeepSpace.Tracking, "scene has Deep Space Tracking");

            // Same isolation and layout as SceneSmokeAndScreenshotTests: a free port, two 16:9 surfaces, no real keyboard or mouse.
            DeepSpace.Tracking.OpenPort(0);
            DeepSpace.Rig.Settings.displayLayout = "dual";
            DeepSpace.Rig.ApplyDisplayLayout();
            var hud = Object.FindFirstObjectByType<DeepSpaceHud>();
            if (hud != null) hud.SetVisible(false);
            var sim = Object.FindFirstObjectByType<DeepSpaceSimulator>();
            Assert.IsNotNull(sim);
            sim.mouseControl = false;
            sim.keyboardControl = false;
            foreach (var nav in Object.FindObjectsByType<KitNavigation>(FindObjectsSortMode.None)) nav.enabled = false;
            Random.InitState(7);
            sim.StartCrowdTest(People);

            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 4f) yield return null;
            // The example turns the wall camera into a perspective camera in LateUpdate (after the rig placed it in Update).
            // A test resumes between Update and LateUpdate, when the camera is still orthographic. So the camera check and the
            // screenshot run in a helper at the very end of LateUpdate. (WaitForEndOfFrame never returns in batch mode.)
            bool perspectiveWall = false;
            var late = new GameObject("Late signal").AddComponent<LateSignal>();
            late.work = () =>
            {
                perspectiveWall = !DeepSpace.Rig.WallCamera.orthographic;
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) SaveScreenshot();
            };
            while (!late.done) yield return null;

            Assert.AreEqual(People, DeepSpace.Participants.Count, "every simulated person is tracked");
            Assert.IsTrue(perspectiveWall, "the wall camera is a perspective camera in this scene");
            Assert.IsTrue(DeepSpace.Rig.FloorCamera.orthographic, "the floor camera stays orthographic");

            int pointLights = 0;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (light.type == LightType.Point) pointLights++;
            Assert.AreEqual(People * 2, pointLights, "one lamp on the floor and one in the room per person");

            // physics: every ball is still on the ground (1 m below the floor) and inside the floor edges
            Rigidbody[] bodies = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
            Assert.Greater(bodies.Length, People, "there are balls besides the people's bodies");
            DeepSpaceMapping m = DeepSpace.Mapping;
            foreach (Rigidbody body in bodies)
            {
                if (body.isKinematic) continue; // a person's body
                Vector3 p = body.position;
                Assert.IsTrue(p.y > -1.1f && p.y < 0.2f, $"ball stays on the ground and in the floor camera's view (y = {p.y:0.00})");
                Assert.IsTrue(Mathf.Abs(p.x) < m.floorWidth * 0.5f && Mathf.Abs(p.z) < m.floorDepth * 0.5f, $"ball stays on the floor ({p.x:0.0}, {p.z:0.0})");
            }
            // (Any error or exception logged during the test fails it automatically: Unity Test Framework default.)

        }

        /// <summary>Renders both cameras at 1600 x 900 into one image: wall on top, floor below (same layout as the other scene screenshots).</summary>
        static void SaveScreenshot()
        {
            Camera wall = DeepSpace.Rig.WallCamera, floor = DeepSpace.Rig.FloorCamera;
            const int w = 1600, h = 900, gap = 8;

            var image = new Texture2D(w, h * 2 + gap, TextureFormat.RGB24, false);
            var fill = new Color32[image.width * image.height];
            for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(40, 44, 56, 255);
            image.SetPixels32(fill);
            Render(wall, image, w, h, h + gap);
            Render(floor, image, w, h, 0);
            image.Apply();

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "images"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, ImageName + ".png"), image.EncodeToPNG());
            Object.Destroy(image);
        }

        static void Render(Camera cam, Texture2D target, int w, int h, int y)
        {
            // 4x anti-aliasing: smooth edges on the 3D shapes, as with the quality settings of a build
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            Rect oldRect = cam.rect;
            cam.targetTexture = rt;
            cam.rect = new Rect(0, 0, 1, 1);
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
#endif
