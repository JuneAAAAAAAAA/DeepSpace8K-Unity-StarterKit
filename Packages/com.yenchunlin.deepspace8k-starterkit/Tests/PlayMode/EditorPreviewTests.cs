// Deep Space 8K Unity Starter Kit — what a student sees in the Unity Editor.
// The other screenshot tests draw each surface 1600 pixels wide (venue scale). A student who opens the kit for
// the first time has Unity's default window layout: the Game view is only about 820 x 460 pixels, the wall in it
// about 400 pixels wide. These tests look at exactly that picture: the stacked preview (wall on top, floor below)
// at Editor size, with everything that is drawn on top of it.
//
// The pictures are saved to <project>/Temp/EditorPreview (or to the folder in the environment variable
// KIT_EDITOR_SHOTS). They are for looking at, they are not part of the docs.
// A picture can only be taken when Unity runs WITH its window (not with -batchmode): in batch mode the Game view
// is never drawn. The checks that do not need a picture run in both.

#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DeepSpaceKit.Tests
{
    public class EditorPreviewTests
    {
        // scene, Game view width and height in pixels, simulated walkers, a mouse person ("you") on the floor?
        static readonly (string scene, int width, int height, int people, bool mousePerson)[] Views =
        {
            ("00_StartHere", 820, 460, 0, false),
            ("00_StartHere", 820, 460, 0, true),
            ("03_FollowDots", 820, 460, 3, true),
            ("03_FollowDots", 640, 340, 3, true),    // a small laptop screen
            ("03_FollowDots", 1280, 720, 3, true),   // a big Game view
            ("03_FollowDots", 500, 620, 3, true),    // a tall, narrow Game view
            ("02_CoordinatesAndCalibration", 820, 460, 1, true),
            ("02_CoordinatesAndCalibration", 500, 620, 1, true),
            ("04_DataInspector", 820, 460, 4, true),
            ("04_DataInspector", 500, 620, 4, true),
            ("10_FallingBalls", 820, 460, 3, false),
            ("EmptyProject", 820, 460, 0, true),
        };

        static IEnumerable ViewCases()
        {
            foreach (var v in Views)
                yield return new TestCaseData(v.scene, v.width, v.height, v.people, v.mousePerson).Returns(null)
                    .SetName($"EditorPreview_{v.scene}_{v.width}x{v.height}{(v.mousePerson ? "_you" : "")}");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameViewSize.Restore();
            yield return PlayModeTestUtil.LoadEmptyScene();
        }

        [UnityTest, TestCaseSource(nameof(ViewCases))]
        public IEnumerator StackedPreview_AtEditorSize(string scene, int width, int height, int people, bool mousePerson)
        {
            bool canTakePicture = !Application.isBatchMode && GameViewSize.Set(width, height);
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;

            DeepSpace.Tracking.OpenPort(0); // no data from a real tracker or another Unity on this computer
            var sim = Object.FindFirstObjectByType<DeepSpaceSimulator>();
            sim.mouseControl = false;       // somebody using the computer must not change the picture
            sim.keyboardControl = false;
            foreach (var nav in Object.FindObjectsByType<KitNavigation>(FindObjectsSortMode.None)) nav.enabled = false;
            Random.InitState(20261207);
            sim.ClearAll();
            sim.SetWanderers(people);
            if (mousePerson) sim.HoldMouseAt(new Vector2(-2.5f, 0.5f)); // the mouse person: the same as holding the left mouse button there

            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 2.5f) yield return null;

            Assert.AreEqual(DisplayLayout.Stacked, DeepSpace.Rig.ActiveLayout, "the Editor shows wall and floor in one Game view");

            // The Editor's text panel is there, and the two pictures stay out of it.
            var guide = Object.FindFirstObjectByType<KitEditorGuide>();
            Assert.IsNotNull(guide, "the Editor guide is created in the Editor");
            if (!Application.isBatchMode || Screen.width >= 300)
            {
                Assert.IsTrue(guide.Visible, "the Editor guide is shown in the stacked preview");
                KitEditorGuide.Layout(new Vector2(Screen.width, Screen.height), 16f / 18f, KitEditorGuide.Scale, out Rect panel, out _, out _);
                foreach (Camera surface in new[] { DeepSpace.Rig.WallCamera, DeepSpace.Rig.FloorCamera })
                {
                    Rect r = surface.pixelRect; // y from the bottom; the panel's y is from the top
                    var fromTop = new Rect(r.x, Screen.height - r.yMax, r.width, r.height);
                    Assert.IsFalse(panel.Overlaps(new Rect(fromTop.x + 1f, fromTop.y + 1f, fromTop.width - 2f, fromTop.height - 2f)), $"{surface.name} is not covered by the text panel");
                    Assert.AreEqual(16f / 9f, r.width / r.height, 0.02f, $"{surface.name} keeps the 16:9 shape");
                }
            }

            if (!canTakePicture) yield break;
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            string folder = System.Environment.GetEnvironmentVariable("KIT_EDITOR_SHOTS");
            if (string.IsNullOrEmpty(folder)) folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "EditorPreview"));
            Directory.CreateDirectory(folder);
            string file = $"{scene}_{width}x{height}{(mousePerson ? "_you" : "")}.png";
            File.WriteAllBytes(Path.Combine(folder, file), picture.EncodeToPNG());
            Debug.Log($"[KitTest] Editor preview saved: {file} ({picture.width} x {picture.height} px, screen {Screen.dpi:0} dpi)");
            Object.Destroy(picture);
        }
    }

    /// <summary>
    /// Sets the Game view to a fixed size in pixels for a test, and puts it back afterwards. Unity has no public way to
    /// do this, so it reaches into the Editor's internal GameView classes by name ("reflection"). If that fails
    /// (a future Unity version), Set returns false and the test takes no picture.
    /// </summary>
    static class GameViewSize
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static object group;        // the list of sizes in the Game view's size menu
        static int addedIndex = -1; // our temporary entry in that list
        static int previousIndex;

        public static bool Set(int width, int height)
        {
            try
            {
                Restore();
                Assembly editor = typeof(EditorWindow).Assembly;
                System.Type viewType = editor.GetType("UnityEditor.GameView");
                System.Type sizesType = editor.GetType("UnityEditor.GameViewSizes");
                object sizes = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance", Any).GetValue(null);
                group = sizesType.GetProperty("currentGroup", Any).GetValue(sizes);

                System.Type sizeType = editor.GetType("UnityEditor.GameViewSize");
                System.Type kindType = editor.GetType("UnityEditor.GameViewSizeType");
                object fixedResolution = System.Enum.ToObject(kindType, 1); // 0 = aspect ratio, 1 = fixed resolution
                object size = System.Activator.CreateInstance(sizeType, fixedResolution, width, height, "Kit test");
                group.GetType().GetMethod("AddCustomSize", Any).Invoke(group, new[] { size });
                addedIndex = (int)group.GetType().GetMethod("GetTotalCount", Any).Invoke(group, null) - 1;

                EditorWindow view = EditorWindow.GetWindow(viewType, false, null, false);
                PropertyInfo selected = viewType.GetProperty("selectedSizeIndex", Any);
                previousIndex = (int)selected.GetValue(view);
                selected.SetValue(view, addedIndex);
                view.Repaint();
                return true;
            }
            catch (System.Exception e)
            {
                Debug.Log("[KitTest] Could not set the Game view size (" + e.GetType().Name + ": " + e.Message + "). No picture is taken.");
                return false;
            }
        }

        public static void Restore()
        {
            if (addedIndex < 0 || group == null) return;
            try
            {
                System.Type viewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                EditorWindow view = EditorWindow.GetWindow(viewType, false, null, false);
                viewType.GetProperty("selectedSizeIndex", Any).SetValue(view, previousIndex);
                // RemoveCustomSize takes the position in the whole menu (built-in sizes first, then custom ones)
                group.GetType().GetMethod("RemoveCustomSize", Any).Invoke(group, new object[] { addedIndex });
            }
            catch (System.Exception e)
            {
                Debug.Log("[KitTest] Could not restore the Game view size (" + e.GetType().Name + ").");
            }
            addedIndex = -1;
        }
    }
}
#endif
