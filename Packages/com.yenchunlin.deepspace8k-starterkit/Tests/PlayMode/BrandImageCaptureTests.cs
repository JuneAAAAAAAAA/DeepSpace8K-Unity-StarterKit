// Deep Space 8K Unity Starter Kit — renders the pictures used by the README and the docs.
//
// These are not really "tests": they are a repeatable way to produce images with Unity itself, so the
// pictures always match the code. Each one writes a PNG into docs/images:
//
//   Screens_*            00_StartHere.png, 01_…, 02_…, EmptyProject : wall (top) and floor (bottom), 1600 x 900 each
//   Screens_KeysAndData  keys_and_data.png : the data display (key H) and the list of all keys (key F1)
//   Hero                 hero.png        : the room as a calm line drawing, wall and floor showing the Start Here scene, people as rings
//   Palette              palette.png     : the kit's colour system (KitPalette)
//   Coordinates          coordinates.png : the coordinate systems of wall, floor and tracking
//   Brand                brand.png       : logo and name
//
// Run:  Unity.exe -batchmode -projectPath <kit> -runTests -testPlatform PlayMode -testFilter BrandImageCaptureTests
//       (do not use -nographics: the pictures need a graphics device)
// All pictures are SIMULATOR pictures, rendered on a laptop. They are not photos of the Deep Space.

using System.Collections;
using System.Collections.Generic;
using System.IO;
using DeepSpaceKit.Examples;
using DeepSpaceKit.Tuio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DeepSpaceKit.Tests
{
    public class BrandImageCaptureTests
    {
        // ================================================================ screenshots of the kit's own scenes

        // Start Here is shown exactly as a student first sees it: nobody on the floor yet.
        [UnityTest] public IEnumerator Screens_00_StartHere() => CaptureScene("00_StartHere", people: 0);
        [UnityTest] public IEnumerator Screens_01_WallFloorIdentity() => CaptureScene("01_WallFloorIdentity", people: 0);
        [UnityTest] public IEnumerator Screens_02_CoordinatesAndCalibration() => CaptureScene("02_CoordinatesAndCalibration", people: 1);
        [UnityTest] public IEnumerator Screens_EmptyProject() => CaptureScene("EmptyProject", people: 0);

        /// <summary>The data display (H) and the list of all keys (F1), over the Empty Project scene with three simulated people.</summary>
        [UnityTest]
        public IEnumerator Screens_KeysAndData()
        {
            yield return LoadScene("EmptyProject", people: 3, hud: true);
            Object.FindFirstObjectByType<DeepSpaceSimulator>().ShowHelp = true;
            Debug.Log("[KitTest] font has the check mark glyph: " + KitDraw.Font.HasCharacter((char)0x2713));

            // The data panel is a UI canvas. It lays out its text for the size of the picture it is drawn into, and only
            // in its own Update. So the wall camera draws into a picture of the final size (1600 x 900) for the whole
            // wait: then the panel's letters are made at that size. Moved to the camera only at the moment of the picture,
            // the panel would keep the letters it made for the small batch-mode screen, stretched and blurry.
            Camera wall = DeepSpace.Rig.WallCamera;
            RenderTexture layoutTarget = RenderTexture.GetTemporary(1600, 900, 24);
            Rect oldRect = wall.rect;
            wall.targetTexture = layoutTarget;
            wall.rect = new Rect(0f, 0f, 1f, 1f);
            AttachOverlayCanvases(wall);

            yield return WaitSeconds(3f);
            if (HasGraphics) SavePng(RenderWallAboveFloor(), "keys_and_data");

            wall.targetTexture = null;
            wall.rect = oldRect;
            RenderTexture.ReleaseTemporary(layoutTarget);
        }

        /// <summary>Loads a scene with simulated people, lets it run for a few seconds and saves wall + floor as one picture.</summary>
        static IEnumerator CaptureScene(string scene, int people)
        {
            yield return LoadScene(scene, people, hud: false);
            yield return WaitSeconds(3f);
            Assert.AreEqual(people, DeepSpace.Participants.Count, "every simulated person is tracked");
            if (!HasGraphics) yield break;
            SavePng(RenderWallAboveFloor(), scene);
        }

        /// <summary>One picture, 1600 x 1808: the wall on top, the floor below, a grey gap of 8 pixels between them.</summary>
        static Texture2D RenderWallAboveFloor()
        {
            const int w = 1600, h = 900, gap = 8;
            Texture2D wall = RenderCamera(DeepSpace.Rig.WallCamera, w, h, includeOverlayCanvases: true);
            Texture2D floor = RenderCamera(DeepSpace.Rig.FloorCamera, w, h, includeOverlayCanvases: false);
            var image = new Texture2D(w, h * 2 + gap, TextureFormat.RGB24, false);
            var fill = new Color32[image.width * image.height];
            for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(44, 44, 48, 255);
            image.SetPixels32(fill);
            image.SetPixels(0, h + gap, w, h, wall.GetPixels());   // wall on top
            image.SetPixels(0, 0, w, h, floor.GetPixels());        // floor below
            return image;
        }

        // ================================================================ hero picture

        /// <summary>
        /// The room as a calm thin-line drawing, seen from the middle and a little from above: the wall standing behind
        /// the floor, both showing the Start Here scene. People are shown the way the kit shows them: as rings on the
        /// floor, each with its number. Nothing stands in front of the wall, so the whole list stays readable.
        /// redone: no 3D figures (one of them covered the "Empty Project" row).
        /// no "you" label any more: the mouse person is a ring with a number like everyone else.
        /// </summary>
        [UnityTest]
        public IEnumerator Hero()
        {
            yield return LoadScene("00_StartHere", people: 0, hud: false);
            // Three people at fixed places (floor metres: x = right, z = towards the wall), in the free band of the floor
            // between the sentence (near the wall) and the logo (near the far edge).
            var places = new[] { new Vector2(-1.3f, -0.65f), new Vector2(-5.9f, -1.3f), new Vector2(5.6f, 0.1f) };
            yield return HoldPeople(places, 2f);
            if (!HasGraphics) yield break;

            // The rings are the kit's own person markers. For this picture they are 0.5 m in radius instead of 0.3 m,
            // so they are still visible when the picture is shown small in the README.
            const float ringRadius = 0.5f;
            var personTags = Object.FindFirstObjectByType<PersonTags>();
            Assert.IsNotNull(personTags, "Start Here draws the person rings");
            foreach (Transform marker in personTags.transform) PersonTags.SetRadius(marker, ringRadius);

            DeepSpaceMapping m = DeepSpace.Mapping;
            RenderTexture wallImage = RenderToTexture(DeepSpace.Rig.WallCamera, 3840, 2160);
            RenderTexture floorImage = RenderToTexture(DeepSpace.Rig.FloorCamera, 3840, 2160);

            // A small stage far away from the real scene (so the hero camera sees nothing else).
            var stage = new GameObject("Hero stage").transform;
            stage.position = new Vector3(1000f, 0f, 0f);
            Shader unlitTexture = Shader.Find("Unlit/Texture");

            Transform wall = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;   // stands at z = +4.5, faces the room
            wall.SetParent(stage, false);
            wall.localPosition = new Vector3(0f, m.wallHeight * 0.5f, m.WallZ);
            wall.localScale = new Vector3(m.wallWidth, m.wallHeight, 1f);
            wall.GetComponent<Renderer>().material = new Material(unlitTexture) { mainTexture = wallImage };

            Transform floor = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;  // lies at y = 0, top of the picture at the wall
            floor.SetParent(stage, false);
            floor.localRotation = Quaternion.Euler(90f, 0f, 0f);
            floor.localScale = new Vector3(m.floorWidth, m.floorDepth, 1f);
            floor.GetComponent<Renderer>().material = new Material(unlitTexture) { mainTexture = floorImage };

            // The edges of the two surfaces as thin lines in their identity colours (violet wall, lime floor).
            float hw = m.floorWidth * 0.5f, hd = m.floorDepth * 0.5f;
            Outline(stage, KitPalette.Wall, new Vector3(-hw, 0f, hd), new Vector3(-hw, m.wallHeight, hd), new Vector3(hw, m.wallHeight, hd), new Vector3(hw, 0f, hd));
            Outline(stage, KitPalette.Floor, new Vector3(-hw, 0f, hd), new Vector3(-hw, 0f, -hd), new Vector3(hw, 0f, -hd), new Vector3(hw, 0f, hd));


            // The camera stands in the middle, 21 m in front of the floor centre and 11.5 m up, and looks down by about 20 degrees.
            var cameraObject = new GameObject("Hero camera");
            var cam = cameraObject.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = KitPalette.Hex(0x030304);
            cam.fieldOfView = 34f;
            cam.farClipPlane = 200f;
            cam.transform.position = stage.position + new Vector3(0f, 11.5f, -21f);
            cam.transform.LookAt(stage.position + new Vector3(0f, 3.4f, 1f));
            cam.enabled = false; // rendered by hand below

            Texture2D image = RenderCamera(cam, 2400, 1350, includeOverlayCanvases: false);
            SavePng(image, "hero");
            RenderTexture.ReleaseTemporary(wallImage);
            RenderTexture.ReleaseTemporary(floorImage);
        }

        /// <summary>
        /// Puts people at exact floor positions for a picture, for the given time. The simulator is switched off and the
        /// same frame is handed to the tracking component every frame (a person who is no longer reported would leave).
        /// </summary>
        static IEnumerator HoldPeople(Vector2[] floorPositions, float seconds)
        {
            Object.FindFirstObjectByType<DeepSpaceSimulator>().enabled = false;
            var frame = new List<TuioPoint>();
            for (int i = 0; i < floorPositions.Length; i++)
            {
                Vector2 raw = DeepSpace.Mapping.FloorToTracking(floorPositions[i]); // metres -> the 0..1 values a tracker would send
                frame.Add(new TuioPoint(i + 1, raw.x, raw.y));
            }
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                DeepSpace.Tracking.SubmitSimulatorFrame(frame);
                yield return null;
            }
        }

        /// <summary>A thin line through the given points (positions relative to the hero stage), always facing the camera.</summary>
        static void Outline(Transform stage, Color color, params Vector3[] points)
        {
            var line = new GameObject("outline").AddComponent<LineRenderer>();
            line.transform.SetParent(stage, false);
            line.useWorldSpace = false;
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.widthMultiplier = 0.035f;
            line.numCornerVertices = 4;
            line.numCapVertices = 4;
            line.sharedMaterial = KitDraw.Material(Color.white);
            line.startColor = line.endColor = color;
        }

        // ================================================================ brand, palette and coordinate sheets
        // The sheets are drawn on the wall of the Empty Project scene with KitDraw, in "wall metres":
        // the picture is 16 units wide and 9 high, x from -8 to +8, y from 0 to 9.

        [UnityTest]
        public IEnumerator Brand()
        {
            yield return LoadEmptyWall();
            Transform sheet = new GameObject("Brand sheet").transform;

            // logo and name as one centred block, one line under it; everything white on near-black
            const float nameHeight = 0.72f, logoHeight = 1.2f, gapAfterLogo = 0.55f;
            float logoWidth = logoHeight * 1.3f;
            float nameWidth = KitDraw.TextWidth("Deep Space Starter Kit", nameHeight, FontStyle.Bold);
            float left = -(logoWidth + gapAfterLogo + nameWidth) * 0.5f;
            KitDraw.Logo(sheet, "Logo", logoHeight, Surface.Wall).position = At(left + logoWidth * 0.5f, 4.95f);
            Text(sheet, "Deep Space Starter Kit", left + logoWidth + gapAfterLogo, 4.9f, nameHeight, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text(sheet, "by Yenchun Lin", 0f, 3.5f, 0.24f, KitPalette.Text, TextAnchor.MiddleCenter);
            Text(sheet, "Unity examples for the Ars Electronica Center Deep Space 8K: one wall, one floor, and the people on it",
                0f, 2.95f, 0.18f, KitPalette.TextDim, TextAnchor.MiddleCenter);

            yield return WaitSeconds(0.3f);
            if (!HasGraphics) yield break;
            Texture2D full = RenderCamera(DeepSpace.Rig.WallCamera, 1600, 900, includeOverlayCanvases: false);
            // keep the middle band: y from 1.7 m to 7.3 m of the 9 m wall = 560 of 900 pixel rows
            var band = new Texture2D(1600, 560, TextureFormat.RGB24, false);
            band.SetPixels(full.GetPixels(0, 170, 1600, 560));
            SavePng(band, "brand");
        }

        [UnityTest]
        public IEnumerator Palette()
        {
            yield return LoadEmptyWall();
            Transform sheet = new GameObject("Palette sheet").transform;
            const float left = -7f, small = 0.18f, body = 0.26f;

            KitDraw.Logo(sheet, "Logo", 0.62f, Surface.Wall).position = At(left + 0.4f, 8.07f);
            Text(sheet, "Colour", left + 1.05f, 8.05f, 0.42f, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            // one quiet line (the sheet below shows more than two greys, so the line does not count them)
            Text(sheet, "Black, white and greys. Colour is kept for people.", 7f, 8.02f, 0.22f, KitPalette.TextDim, TextAnchor.MiddleRight);
            KitDraw.Segment(sheet, "hairline", At(left, 7.35f, 4f), At(7f, 7.35f, 4f), KitPalette.Line, 0.02f, Surface.Wall);

            // ---- neutrals: the whole look is made of these
            Text(sheet, "Neutrals", left, 6.85f, body, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string[] names = { "Night", "Panel", "PanelBright", "TextFaint", "TextDim", "Text" };
            Color[] colours = { KitPalette.Night, KitPalette.Panel, KitPalette.PanelBright, KitPalette.TextFaint, KitPalette.TextDim, KitPalette.Text };
            for (int i = 0; i < names.Length; i++)
            {
                float x = left + i * 2.36f;
                const float width = 2.2f, height = 1.1f;
                KitDraw.Rect(sheet, names[i], new Vector2(width, height), colours[i], Surface.Wall).transform.position = At(x + width * 0.5f, 5.85f, 8f);
                KitDraw.RoundedFrame(sheet, names[i] + " outline", new Vector2(width, height), 0f, 0.02f, KitPalette.TextFaint, Surface.Wall).transform.position = At(x + width * 0.5f, 5.85f, 9f);
                Text(sheet, names[i], x, 5.02f, small, KitPalette.Text, TextAnchor.MiddleLeft);
                Text(sheet, KitPalette.ToHex(colours[i]), x, 4.72f, small, KitPalette.TextDim, TextAnchor.MiddleLeft);
            }

            // ---- people: the only place where colour lives
            Text(sheet, "People", left, 4.05f, body, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text(sheet, "A ring in the colour, the number in white. The colours differ in hue and in brightness.",
                left + 1.35f, 4.04f, small, KitPalette.TextDim, TextAnchor.MiddleLeft);
            for (int i = 0; i < KitPalette.People.Length; i++)
            {
                float x = left + 0.45f + i * 1.455f;
                Color c = KitPalette.People[i];
                KitDraw.Ring(sheet, "person", 0.34f, 0.04f, c, Surface.Wall).transform.position = At(x, 3.25f);
                Text(sheet, (i + 1).ToString(), x, 3.25f, 0.24f, KitPalette.Text, TextAnchor.MiddleCenter, lift: 14f);
                Text(sheet, KitPalette.PeopleNames[i], x, 2.65f, small, KitPalette.TextDim, TextAnchor.MiddleCenter);
            }

            // ---- small markers, status and axes: used sparingly, always with words
            KitDraw.Segment(sheet, "hairline", At(left, 2.15f, 4f), At(7f, 2.15f, 4f), KitPalette.Line, 0.02f, Surface.Wall);
            Text(sheet, "Surfaces", left, 1.65f, body, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text(sheet, "small markers only", left, 1.22f, small, KitPalette.TextDim, TextAnchor.MiddleLeft);
            Marker(sheet, left, 0.7f, KitPalette.Wall, "Wall");
            Marker(sheet, left + 1.5f, 0.7f, KitPalette.Floor, "Floor");

            Text(sheet, "Status", left + 4.72f, 1.65f, body, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text(sheet, "always with words", left + 4.72f, 1.22f, small, KitPalette.TextDim, TextAnchor.MiddleLeft);
            Marker(sheet, left + 4.72f, 0.7f, KitPalette.Good, "Good");
            Marker(sheet, left + 6.22f, 0.7f, KitPalette.Warning, "Warning");
            Marker(sheet, left + 8.02f, 0.7f, KitPalette.Error, "Error");

            Text(sheet, "Axes", left + 10.6f, 1.65f, body, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text(sheet, "only in the metre grid", left + 10.6f, 1.22f, small, KitPalette.TextDim, TextAnchor.MiddleLeft);
            Marker(sheet, left + 10.6f, 0.7f, KitPalette.AxisX, "x");
            Marker(sheet, left + 11.7f, 0.7f, KitPalette.AxisY, "y");
            Marker(sheet, left + 12.8f, 0.7f, KitPalette.AxisZ, "z");

            yield return WaitSeconds(0.3f);
            if (!HasGraphics) yield break;
            SavePng(RenderCamera(DeepSpace.Rig.WallCamera, 1600, 900, includeOverlayCanvases: false), "palette");
        }

        /// <summary>A small colour square followed by its name: the way the kit uses identity and status colours. x = left end, y = centre.</summary>
        static void Marker(Transform sheet, float x, float y, Color color, string name)
        {
            const float square = 0.2f;
            KitDraw.Rect(sheet, name, new Vector2(square, square), color, Surface.Wall).transform.position = At(x + square * 0.5f, y);
            Text(sheet, name, x + square + 0.16f, y, 0.2f, KitPalette.Text, TextAnchor.MiddleLeft);
        }

        /// <summary>
        /// The coordinate diagram: the room "unfolded" (wall drawn above the floor, as in the stacked preview),
        /// at 0.4 of the sheet scale, with axes, sizes, corner values and the tracking (TUIO) mapping.
        /// </summary>
        [UnityTest]
        public IEnumerator Coordinates()
        {
            yield return LoadEmptyWall();
            Transform sheet = new GameObject("Coordinate sheet").transform;
            DeepSpaceMapping m = DeepSpace.Mapping;

            Text(sheet, "Coordinates", -7.5f, 8.45f, 0.42f, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text(sheet, "1 Unity unit = 1 metre   ·   origin = centre of the floor", 7.5f, 8.43f, 0.22f, KitPalette.TextDim, TextAnchor.MiddleRight);

            // ---- the drawing: 1 room metre = 0.4 sheet units. Room x -> sheet x; wall y and floor z -> sheet y.
            const float scale = 0.4f, centreX = -3.55f, foldY = 4.25f, foldGap = 0.12f;
            float w = m.floorWidth * scale, wallH = m.wallHeight * scale, floorD = m.floorDepth * scale;
            float wallBottom = foldY + foldGap, floorTop = foldY - foldGap, floorCentreY = floorTop - floorD * 0.5f;
            // room point -> sheet point
            Vector2 OnWall(float x, float y) => new Vector2(centreX + x * scale, wallBottom + y * scale);
            Vector2 OnFloor(float x, float z) => new Vector2(centreX + x * scale, floorCentreY + z * scale);

            // wall: a thin white outline; its bottom edge (where the floor starts) in the floor colour
            KitDraw.Rect(sheet, "wall", new Vector2(w, wallH), KitPalette.Panel, Surface.Wall).transform.position = At(centreX, wallBottom + wallH * 0.5f, 4f);
            KitDraw.RoundedFrame(sheet, "wall frame", new Vector2(w, wallH), 0f, 0.025f, KitPalette.TextDim, Surface.Wall).transform.position = At(centreX, wallBottom + wallH * 0.5f, 6f);
            KitDraw.Segment(sheet, "floor edge", At(OnWall(-8f, 0f), 7f), At(OnWall(8f, 0f), 7f), KitPalette.Floor, 0.05f, Surface.Wall);
            Text(sheet, "WALL", OnWall(-7.3f, 8.1f), 0.26f, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text(sheet, "z = +4.5     x  -8 … +8     y  0 … 9", OnWall(-7.3f, 6.95f), 0.19f, KitPalette.TextDim, TextAnchor.MiddleLeft);
            Arrow(sheet, OnWall(0f, 1.2f), OnWall(3.2f, 1.2f), KitPalette.AxisX);
            Arrow(sheet, OnWall(0f, 1.2f), OnWall(0f, 4.2f), KitPalette.AxisY);
            Text(sheet, "+X  right", OnWall(3.5f, 1.2f), 0.19f, KitPalette.AxisX, TextAnchor.MiddleLeft);
            Text(sheet, "+Y  up", OnWall(0.5f, 4.3f), 0.19f, KitPalette.AxisY, TextAnchor.MiddleLeft);

            // floor: a thin white outline; its top edge (where the wall stands) in the wall colour
            KitDraw.Rect(sheet, "floor", new Vector2(w, floorD), KitPalette.Panel, Surface.Wall).transform.position = At(centreX, floorCentreY, 4f);
            KitDraw.RoundedFrame(sheet, "floor frame", new Vector2(w, floorD), 0f, 0.025f, KitPalette.TextDim, Surface.Wall).transform.position = At(centreX, floorCentreY, 6f);
            KitDraw.Segment(sheet, "wall edge", At(OnFloor(-8f, 4.5f), 7f), At(OnFloor(8f, 4.5f), 7f), KitPalette.Wall, 0.05f, Surface.Wall);
            Text(sheet, "FLOOR", OnFloor(-7.3f, -3.6f), 0.26f, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text(sheet, "y = 0     x  -8 … +8     z  -4.5 … +4.5", OnFloor(7.6f, -3.6f), 0.19f, KitPalette.TextDim, TextAnchor.MiddleRight);
            KitDraw.Disc(sheet, "origin", 0.07f, KitPalette.Text, Surface.Wall).transform.position = At(OnFloor(0f, 0f), 14f);
            Arrow(sheet, OnFloor(0f, 0f), OnFloor(3.2f, 0f), KitPalette.AxisX);
            Arrow(sheet, OnFloor(0f, 0f), OnFloor(0f, 2.6f), KitPalette.AxisZ);
            Text(sheet, "+X  right", OnFloor(3.5f, 0f), 0.19f, KitPalette.AxisX, TextAnchor.MiddleLeft);
            Text(sheet, "+Z  to the wall", OnFloor(0.5f, 2.3f), 0.19f, KitPalette.AxisZ, TextAnchor.MiddleLeft);
            Text(sheet, "(0, 0, 0)", OnFloor(-0.4f, -0.6f), 0.19f, KitPalette.Text, TextAnchor.MiddleRight);

            // floor corners: metres (white) and the raw tracking values (grey)
            foreach (float cx in new[] { -1f, 1f })
                foreach (float cz in new[] { -1f, 1f })
                {
                    var corner = new Vector2(cx * m.floorWidth * 0.5f, cz * m.floorDepth * 0.5f);
                    Vector2 tracking = m.FloorToTracking(corner);
                    Vector2 p = OnFloor(corner.x - cx * 0.45f, corner.y - cz * 0.85f);
                    TextAnchor anchor = cx < 0f ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                    // the bottom corners share their row with the FLOOR caption, so their labels sit one line higher
                    float up = cz < 0f ? 0.8f : 0f;
                    Text(sheet, $"x {corner.x:+0.#;-0.#}  z {corner.y:+0.#;-0.#}", p + new Vector2(0f, up + 0.14f), 0.18f, KitPalette.Text, anchor);
                    Text(sheet, $"tracking {tracking.x:0}, {tracking.y:0}", p + new Vector2(0f, up - 0.14f), 0.18f, KitPalette.TextDim, anchor);
                }

            // sizes
            Text(sheet, "16 m", new Vector2(centreX, floorTop - floorD - 0.3f), 0.19f, KitPalette.TextDim, TextAnchor.MiddleCenter);
            Text(sheet, "9 m", new Vector2(centreX - w * 0.5f - 0.2f, floorCentreY), 0.19f, KitPalette.TextDim, TextAnchor.MiddleRight);
            Text(sheet, "9 m", new Vector2(centreX - w * 0.5f - 0.2f, wallBottom + wallH * 0.5f), 0.19f, KitPalette.TextDim, TextAnchor.MiddleRight);

            // ---- the words: on the right
            float tx = 0.75f, ty = 7.45f;
            const float line = 0.43f;
            void Heading(string s) { Text(sheet, s, tx, ty, 0.26f, KitPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold); ty -= line + 0.05f; }
            void Line(string s, Color c) { Text(sheet, s, tx, ty, 0.19f, c, TextAnchor.MiddleLeft); ty -= line; }
            void Space() { ty -= 0.3f; }

            Heading("World (Unity)");
            Line("+X  right, facing the wall", KitPalette.AxisX);
            Line("+Y  up", KitPalette.AxisY);
            Line("+Z  towards the wall", KitPalette.AxisZ);
            Space();
            Heading("Tracking (TUIO, raw)");
            Line("two numbers u, v from 0 to 1", KitPalette.TextDim);
            Line("u  left to right", KitPalette.TextDim);
            Line("v  from the wall (0) to the far edge (1)", KitPalette.TextDim);
            Space();
            Heading("Tracking to floor");
            Line("x = (u - 0.5) × 16 m", KitPalette.Text);
            Line("z = (0.5 - v) × 9 m", KitPalette.Text);
            Line("in code:  DeepSpaceMapping.TrackingToFloor(uv)", KitPalette.TextDim);
            Space();
            Heading("Settings");
            Line("room size, mirror, size, offset:", KitPalette.TextDim);
            Line("DeepSpaceSettings.txt", KitPalette.TextDim);

            yield return WaitSeconds(0.3f);
            if (!HasGraphics) yield break;
            SavePng(RenderCamera(DeepSpace.Rig.WallCamera, 1600, 900, includeOverlayCanvases: false), "coordinates");
        }

        static void Arrow(Transform sheet, Vector2 from, Vector2 to, Color color) =>
            KitDraw.Arrow(sheet, "arrow", At(from, 12f), At(to, 12f), 0.05f, color, Surface.Wall);

        // ================================================================ helpers

        static bool HasGraphics => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        /// <summary>Sheet point (x -8..8, y 0..9) -> world position on the wall, lifted towards the camera by some millimetres.</summary>
        static Vector3 At(float x, float y, float lift = 10f) => KitDraw.OnSurface(Surface.Wall, x, y, lift);
        static Vector3 At(Vector2 p, float lift = 10f) => At(p.x, p.y, lift);

        static void Text(Transform sheet, string text, float x, float y, float height, Color color, TextAnchor anchor,
            FontStyle style = FontStyle.Normal, float lift = 12f)
        {
            KitDraw.Label(sheet, text, text, height, color, Surface.Wall, anchor, style).transform.position = At(x, y, lift);
        }

        static void Text(Transform sheet, string text, Vector2 p, float height, Color color, TextAnchor anchor, FontStyle style = FontStyle.Normal) =>
            Text(sheet, text, p.x, p.y, height, color, anchor, style);

        /// <summary>Loads an example scene in the on-site layout (two 16:9 surfaces) with a repeatable simulated crowd.</summary>
        static IEnumerator LoadScene(string scene, int people, bool hud)
        {
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(scene), $"{scene} must be in Build Settings");
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;
            Assert.IsNotNull(DeepSpace.Rig, "scene has a Deep Space Rig");

            DeepSpace.Rig.Settings.displayLayout = "dual";
            DeepSpace.Rig.ApplyDisplayLayout();
            var hudComponent = Object.FindFirstObjectByType<DeepSpaceHud>();
            if (hudComponent != null) hudComponent.SetVisible(hud);
            var sim = Object.FindFirstObjectByType<DeepSpaceSimulator>();
            Assert.IsNotNull(sim);
            Random.InitState(20261207);
            sim.mouseControl = false; // the pictures must not depend on where the mouse happens to be
            sim.keyboardControl = false;
            foreach (var nav in Object.FindObjectsByType<KitNavigation>(FindObjectsSortMode.None)) nav.enabled = false;
            if (people > 0) sim.StartCrowdTest(people); else sim.ClearAll();
        }

        /// <summary>The Empty Project scene with everything switched off: an empty dark wall to draw a sheet on.</summary>
        static IEnumerator LoadEmptyWall()
        {
            yield return LoadScene("EmptyProject", people: 0, hud: false);
            var guides = Object.FindFirstObjectByType<RoomGuides>();
            if (guides != null) guides.SetVisible(false);
            var content = Object.FindFirstObjectByType<MyFirstInteraction>();
            if (content != null) content.gameObject.SetActive(false);
            var hintBar = Object.FindFirstObjectByType<KitHintBar>();
            if (hintBar != null) hintBar.SetVisible(false);
            DeepSpace.Rig.WallCamera.backgroundColor = KitPalette.Night;
            yield return null;
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds) yield return null;
        }

        /// <summary>Renders a camera into a temporary texture of the given size (8x anti-aliasing, with mipmaps for use as a texture).</summary>
        static RenderTexture RenderToTexture(Camera cam, int width, int height)
        {
            var descriptor = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = 8,
                useMipMap = true,
                autoGenerateMips = true,
            };
            RenderTexture rt = RenderTexture.GetTemporary(descriptor);
            rt.filterMode = FilterMode.Trilinear;
            rt.anisoLevel = 16;
            Rect oldRect = cam.rect;
            cam.targetTexture = rt;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.Render();
            cam.targetTexture = null;
            cam.rect = oldRect;
            return rt;
        }

        /// <summary>Renders a camera into a new Texture2D. Overlay canvases (HUD) are not drawn by Camera.Render, so they can be attached to the camera first.</summary>
        static Texture2D RenderCamera(Camera cam, int width, int height, bool includeOverlayCanvases)
        {
            if (includeOverlayCanvases) AttachOverlayCanvases(cam);
            RenderTexture rt = RenderToTexture(cam, width, height);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            return image;
        }

        /// <summary>Overlay canvases (HUD) are not drawn by Camera.Render: this hangs them in front of the camera (0.4 m) instead.</summary>
        static void AttachOverlayCanvases(Camera cam)
        {
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 0.4f;
            }
            Canvas.ForceUpdateCanvases();
        }

        static void SavePng(Texture2D image, string name)
        {
            image.Apply();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "images"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
        }
    }
}
