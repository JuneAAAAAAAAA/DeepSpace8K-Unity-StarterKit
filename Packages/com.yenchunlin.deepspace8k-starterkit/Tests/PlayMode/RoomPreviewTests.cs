// Deep Space 8K Unity Starter Kit — tests of the Editor's room view (KitRoomPreview).
//
// The room view shows the room in perspective: the live wall and floor pictures and one plain figure per person.
// These tests check that it turns on and off cleanly (the normal preview is untouched afterwards), that there is
// exactly one figure per person, and that it can never be shown in a built app or in exhibition mode.
// RoomView_Picture also saves docs/images/room_preview.png (a SIMULATOR picture, not a photo of the Deep Space).

#if UNITY_EDITOR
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
    public class RoomPreviewTests
    {
        const DeepSpaceRig.PreviewSurfaces Room = DeepSpaceRig.PreviewSurfaces.Room;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return PlayModeTestUtil.LoadEmptyScene();
        }

        [Test]
        public void RoomView_OnlyInTheEditor_NeverInExhibitionMode()
        {
            Assert.IsTrue(KitRoomPreview.Allowed(isEditor: true, exhibitionMode: false, DisplayLayout.Stacked));
            Assert.IsFalse(KitRoomPreview.Allowed(isEditor: false, exhibitionMode: false, DisplayLayout.Stacked), "never in a built app");
            Assert.IsFalse(KitRoomPreview.Allowed(isEditor: false, exhibitionMode: true, DisplayLayout.Stacked), "never in exhibition mode");
            Assert.IsFalse(KitRoomPreview.Allowed(isEditor: true, exhibitionMode: true, DisplayLayout.Stacked), "never in exhibition mode");
            Assert.IsFalse(KitRoomPreview.Allowed(isEditor: true, exhibitionMode: false, DisplayLayout.Dual), "not when wall and floor are on two displays");
            // a built app with "noCursor": 1 is exhibition mode
            Assert.IsFalse(KitRoomPreview.Allowed(false, DeepSpaceRig.IsExhibitionMode(isEditor: false, noCursor: 1), DisplayLayout.Stacked));
        }

        [Test]
        public void Tab_StepsThroughBoth_Wall_Floor_Room_AndBack()
        {
            var s = DeepSpaceRig.PreviewSurfaces.Both;
            s = KitEditorGuide.Next(s); Assert.AreEqual(DeepSpaceRig.PreviewSurfaces.WallOnly, s);
            s = KitEditorGuide.Next(s); Assert.AreEqual(DeepSpaceRig.PreviewSurfaces.FloorOnly, s);
            s = KitEditorGuide.Next(s); Assert.AreEqual(Room, s);
            s = KitEditorGuide.Next(s); Assert.AreEqual(DeepSpaceRig.PreviewSurfaces.Both, s);
        }

        [UnityTest]
        public IEnumerator RoomView_TurnsOnAndOff_OneFigurePerPerson()
        {
            yield return LoadScene("03_FollowDots");
            DeepSpaceRig rig = DeepSpace.Rig;
            var sim = Object.FindFirstObjectByType<DeepSpaceSimulator>();
            var room = Object.FindFirstObjectByType<KitRoomPreview>();
            Assert.IsNotNull(room, "the room view component is created in the Editor");
            Assert.AreEqual(DisplayLayout.Stacked, rig.ActiveLayout);

            sim.SetWanderers(3);
            sim.HoldMouseAt(new Vector2(-2.5f, 0.5f)); // the mouse person
            yield return WaitSeconds(1f);
            Assert.AreEqual(4, DeepSpace.Participants.Count);

            // off at the start: nothing of it exists, the cameras draw into the Game view
            Assert.IsFalse(room.IsOn);
            Assert.AreEqual(0, room.FigureCount);
            Assert.IsNull(rig.WallCamera.targetTexture);
            Rect wallRectBefore = rig.WallCamera.rect, floorRectBefore = rig.FloorCamera.rect;

            // ---- on
            rig.EditorPreviewSurfaces = Room;
            yield return null;
            yield return null;
            Assert.IsTrue(room.IsOn, "the room view is on");
            Assert.IsTrue(room.RoomCamera.isActiveAndEnabled);
            Assert.AreSame(room.WallPicture, rig.WallCamera.targetTexture, "the wall camera draws into the wall picture");
            Assert.AreSame(room.FloorPicture, rig.FloorCamera.targetTexture, "the floor camera draws into the floor picture");
            Assert.AreEqual(16f / 9f, (float)room.WallPicture.width / room.WallPicture.height, 0.01f);
            Assert.AreEqual(4, room.FigureCount, "one figure per person");

            // every figure stands where its person is (room metres = floor metres, on the stage far away from the scene)
            foreach (Participant p in DeepSpace.Participants)
            {
                Transform figure = FindFigure(p.Number);
                Assert.IsNotNull(figure, $"person {p.Number} has a figure");
                Vector3 expected = KitRoomPreview.StagePosition + new Vector3(p.FloorPosition.x, 0f, p.FloorPosition.y);
                Assert.Less(Vector3.Distance(expected, figure.position), 0.05f, $"figure {p.Number} stands at its person");
                // body + head (the number above the head is not a part of the 1.7 m)
                Bounds bounds = figure.Find("Body").GetComponent<Renderer>().bounds;
                bounds.Encapsulate(figure.Find("Head").GetComponent<Renderer>().bounds);
                TextMesh number = figure.Find("Number").GetComponent<TextMesh>();
                Assert.AreEqual(p.Number.ToString(), number.text, "the number above the head is the person's number");
                Assert.Greater(number.transform.position.y, KitRoomPreview.FigureHeight, "the number floats above the head");
                Assert.AreEqual(KitRoomPreview.FigureHeight, bounds.max.y, 0.02f, "a figure is 1.7 m tall");
                Assert.AreEqual(0f, bounds.min.y, 0.02f, "a figure stands on the floor");
            }

            // people leave and come: the figures follow
            sim.SetWanderers(1);
            yield return WaitSeconds(1.5f);
            Assert.AreEqual(DeepSpace.Participants.Count, room.FigureCount, "a person who left has no figure any more");
            Assert.AreEqual(2, room.FigureCount);
            sim.SetWanderers(5);
            yield return WaitSeconds(1.5f);
            Assert.AreEqual(6, DeepSpace.Participants.Count);
            Assert.AreEqual(6, room.FigureCount, "a new person gets a figure");

            // the mouse works in the room view: the middle of the floor is where the room camera sees it
            if (Screen.width >= 300 && Screen.height >= 200)
            {
                Vector3 screen = room.RoomCamera.WorldToScreenPoint(KitRoomPreview.StagePosition + new Vector3(3f, 0f, -2f));
                Assert.IsTrue(rig.TryScreenToFloor(screen, 0, out Vector2 floor), "a point on the floor picture is on the floor");
                Assert.Less(Vector2.Distance(new Vector2(3f, -2f), floor), 0.05f);
            }

            // ---- off: exactly the normal preview again
            rig.EditorPreviewSurfaces = DeepSpaceRig.PreviewSurfaces.Both;
            yield return null;
            yield return null;
            Assert.IsFalse(room.IsOn, "the room view is off");
            Assert.AreEqual(0, room.FigureCount);
            Assert.IsNull(rig.WallCamera.targetTexture, "the wall camera draws into the Game view again");
            Assert.IsNull(rig.FloorCamera.targetTexture, "the floor camera draws into the Game view again");
            Assert.IsNull(room.WallPicture);
            Assert.IsFalse(room.RoomCamera.gameObject.activeInHierarchy, "the room camera draws nothing");
            Assert.AreEqual(wallRectBefore, rig.WallCamera.rect, "the wall has its place in the stacked preview again");
            Assert.AreEqual(floorRectBefore, rig.FloorCamera.rect, "the floor has its place in the stacked preview again");
            Assert.IsTrue(rig.WallCamera.enabled && rig.FloorCamera.enabled);
        }

        [UnityTest]
        public IEnumerator RoomView_IsNotShownOnTwoDisplays()
        {
            yield return LoadScene("03_FollowDots");
            DeepSpaceRig rig = DeepSpace.Rig;
            rig.Settings.displayLayout = "dual"; // the layout of the Deep Space
            rig.ApplyDisplayLayout();
            rig.EditorPreviewSurfaces = Room;
            yield return null;
            yield return null;
            Assert.IsFalse(Object.FindFirstObjectByType<KitRoomPreview>().IsOn);
            Assert.IsNull(rig.WallCamera.targetTexture);
        }

        /// <summary>Saves docs/images/room_preview.png: the room view of example 03 with four people at fixed places.</summary>
        [UnityTest]
        public IEnumerator RoomView_Picture()
        {
            yield return LoadScene("03_FollowDots");
            DeepSpaceRig rig = DeepSpace.Rig;
            Object.FindFirstObjectByType<DeepSpaceSimulator>().enabled = false;
            rig.EditorPreviewSurfaces = Room;

            // Four people at fixed places (floor metres: x = right, z = towards the wall).
            var places = new[] { new Vector2(-4.6f, 1.6f), new Vector2(-1.2f, -1.9f), new Vector2(2.4f, 0.9f), new Vector2(5.6f, -2.6f) };
            var frame = new List<TuioPoint>();
            for (int i = 0; i < places.Length; i++)
            {
                Vector2 raw = DeepSpace.Mapping.FloorToTracking(places[i]); // metres -> the 0..1 values a tracker would send
                frame.Add(new TuioPoint(i + 1, raw.x, raw.y));
            }
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 7f)
            {
                DeepSpace.Tracking.SubmitSimulatorFrame(frame); // (a person who is no longer reported would leave)
                yield return null;
            }

            var room = Object.FindFirstObjectByType<KitRoomPreview>();
            Assert.IsTrue(room.IsOn);
            Assert.AreEqual(places.Length, room.FigureCount);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break; // -nographics: no picture

            // In batch mode Unity does not draw the Game view, so the three cameras are drawn by hand here.
            rig.WallCamera.Render();
            rig.FloorCamera.Render();
            const int width = 1920, height = 1080;
            RenderTexture target = RenderTexture.GetTemporary(new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { msaaSamples = 8 });
            Rect rect = room.RoomCamera.rect;
            room.RoomCamera.rect = new Rect(0f, 0f, 1f, 1f);
            room.RoomCamera.targetTexture = target;
            room.RoomCamera.Render();
            room.RoomCamera.targetTexture = null;
            room.RoomCamera.rect = rect;

            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "images"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "room_preview.png"), image.EncodeToPNG());
            Object.Destroy(image);
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Loads an example as the Editor shows it (stacked preview), with nobody on the floor and no keys or mouse.</summary>
        static IEnumerator LoadScene(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;
            DeepSpace.Tracking.OpenPort(0); // no data from a real tracker or another Unity on this computer
            var sim = Object.FindFirstObjectByType<DeepSpaceSimulator>();
            sim.mouseControl = false;       // somebody using the computer must not change the result
            sim.keyboardControl = false;
            foreach (var nav in Object.FindObjectsByType<KitNavigation>(FindObjectsSortMode.None)) nav.enabled = false;
            Random.InitState(20261207);
            sim.ClearAll();
            yield return null;
        }

        static Transform FindFigure(int number)
        {
            GameObject figure = GameObject.Find("Figure " + number);
            return figure != null ? figure.transform : null;
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds) yield return null;
        }
    }
}
#endif
