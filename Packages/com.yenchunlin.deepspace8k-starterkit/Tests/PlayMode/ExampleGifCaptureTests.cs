// Deep Space 8K Unity Starter Kit — records the short GIF clips of the README and the example guide.
//
// Like BrandImageCaptureTests these are not really "tests": they are a repeatable way to let Unity itself make
// the moving pictures, so the clips always match the code. Each one loads an example scene, lets a few scripted
// people walk a short "choreography" that shows the idea of the example, and writes docs/media/<scene>.gif
// (wall on top, floor below) with the kit's own GIF writer (Editor/Media/GifEncoder.cs).
//
// RE-RECORD ALL CLIPS with this one command (about 3 minutes; close the project in the Unity Editor first):
//   "C:/Program Files/Unity/Hub/Editor/6000.3.12f1/Editor/Unity.exe" -batchmode -projectPath <kit folder> -runTests -testPlatform PlayMode -testFilter ExampleGifCaptureTests -testResults <results.xml> -logFile <log.txt>
//   One clip: -testFilter Gif_03_FollowDots        (do not use -nographics: the pictures need a graphics device)
//   The log then has one line per clip: "[KitTest] GIF 03_FollowDots.gif: 75 frames, 480 x 544 px, 49 KB, 0 slow frames".
// They are marked [Explicit]: a normal test run skips them and stays fast. They only run when the filter names them.
//
// HOW A CLIP IS MADE
//   * Time is fixed: Unity is told that every frame lasts exactly 1/25 s (Time.captureFramerate), however long
//     the computer needs to draw it. Every 2nd frame is kept: 12.5 pictures per second, 8/100 s per GIF frame.
//   * The simulator's own walkers are switched off. The people of a clip are small functions "time -> place on
//     the floor in metres" (x = right of the centre, z = towards the wall); they are handed to DeepSpaceTracking
//     in every frame exactly like simulator people, so the examples see ordinary participants.
//   * Clips either start and end with an empty floor, or the movement repeats exactly after the clip's length
//     (then the scene first runs for some seconds unrecorded, "pre-roll", so trails and lights are already there).
//     Both give a calm loop. Where things do not repeat exactly (hopping blocks, sparks, the drifting points), the
//     last pictures are faded into the pictures from just before the start ("crossFade"), so the loop has no jump.
//   * Both cameras are drawn twice as big as needed (with anti-aliasing) and halved: smooth small text.
//   * Real time is kept in step with the fixed time (see KeepRealTimePace), because the tracking measures real time.
// All clips are SIMULATOR pictures, rendered on a laptop. They are not recordings of the Deep Space.

#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DeepSpaceKit.EditorTools;
using DeepSpaceKit.Examples;
using DeepSpaceKit.Tuio;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DeepSpaceKit.Tests
{
    /// <summary>What one clip needs: the scene, its length and who walks where.</summary>
    public class GifClip
    {
        public string scene;
        /// <summary>Length of the clip in seconds.</summary>
        public float seconds = 5f;
        /// <summary>Seconds the scene runs before the recording starts (clip time is negative then).</summary>
        public float preRoll = 0f;
        /// <summary>Extra time for the first / the last picture, in 1/100 s: a short rest before the loop starts again.</summary>
        public int holdStart = 0, holdEnd = 0;
        /// <summary>Smaller file for busy pictures, see GifEncoder.Write: number of colours (2 … 255) and "ignore colour changes up to".</summary>
        public int maxColours = 255, ignoreChangesUpTo = 0;
        /// <summary>
        /// For clips whose people repeat exactly but whose picture does not (sparks, drifting points): the last N pictures
        /// fade into the N pictures recorded just before the clip started. Needs a pre-roll of at least N x 0.08 s.
        /// </summary>
        public int crossFade = 0;
        /// <summary>
        /// Record the Editor's room view (KitRoomPreview: the room in perspective, a figure per person)
        /// instead of wall above floor. The file is then called <see cref="fileName"/>.gif.
        /// </summary>
        public bool roomView = false;
        /// <summary>Name of the GIF file without ".gif". Empty = the name of the scene.</summary>
        public string fileName = "";
        /// <summary>Runs once after the scene has started, e.g. to set a "Parameters" value.</summary>
        public Action setup;
        /// <summary>Runs every frame with the clip time in seconds.</summary>
        public Action<float> everyFrame;
        /// <summary>One function per person: clip time (seconds) -> place on the floor (metres), or null = not on the floor.</summary>
        public readonly List<Func<float, Vector2?>> people = new List<Func<float, Vector2?>>();
    }

    /// <summary>
    /// Sits in the scene while a clip is recorded. Update: puts the scripted people on the floor.
    /// LateUpdate: after ALL other scripts (execution order 10000) draws both cameras into one small picture.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class GifCaptureDriver : MonoBehaviour
    {
        // ---- size of the GIF, in pixels
        public const int Width = 480;            // both surfaces are 16:9
        public const int SurfaceHeight = 270;
        public const int Gap = 4;                // grey line between wall and floor
        public const int Height = SurfaceHeight * 2 + Gap;
        public const int RoomWidth = 640, RoomHeight = 360; // size of a room view clip (one 16:9 picture)
        const int Supersample = 2;               // the cameras draw 2 x 2 pixels for every GIF pixel

        // ---- time
        public const int SimulationFps = 25;     // one Unity frame = 1/25 s (two physics steps). Slow enough that drawing both cameras fits in.
        public const int KeepEvery = 2;          // every 2nd frame goes into the GIF: 12.5 per second
        public const int DelayCentiseconds = 100 * KeepEvery / SimulationFps; // = 8

        public GifClip clip;
        public readonly List<Color32[]> frames = new List<Color32[]>();
        /// <summary>The pictures just before the clip starts (only if the clip wants a cross-fade).</summary>
        public readonly List<Color32[]> leadIn = new List<Color32[]>();
        public bool done;
        /// <summary>Size of this clip's pictures in pixels.</summary>
        public int FrameWidth => clip.roomView ? RoomWidth : Width;
        public int FrameHeight => clip.roomView ? RoomHeight : Height;

        int frameNumber;          // counts Unity frames since the recording started
        bool updated;             // Update has run in this frame
        /// <summary>Time of the clip in seconds; negative during the pre-roll.</summary>
        float ClipTime => frameNumber / (float)SimulationFps - clip.preRoll;
        readonly List<TuioPoint> points = new List<TuioPoint>();
        readonly Dictionary<int, Vector2> lastRaw = new Dictionary<int, Vector2>(); // person -> tracking value of the frame before
        Texture2D readback;

        void Update()
        {
            if (done) return;
            float clipTime = ClipTime;
            clip.everyFrame?.Invoke(clipTime);

            // Hand the people to the tracking, in the tracker's own units (0..1), with their speed: the same data as from the simulator.
            points.Clear();
            DeepSpaceMapping m = DeepSpace.Mapping;
            for (int i = 0; i < clip.people.Count; i++)
            {
                int id = i + 1;
                Vector2? place = clip.people[i](clipTime);
                if (place == null || !m.IsOnFloor(place.Value)) { lastRaw.Remove(id); continue; }
                Vector2 raw = m.FloorToTracking(place.Value);
                Vector2 velocity = lastRaw.TryGetValue(id, out Vector2 before) ? (raw - before) * SimulationFps : Vector2.zero;
                lastRaw[id] = raw;
                points.Add(new TuioPoint(id, raw.x, raw.y, velocity.x, velocity.y));
            }
            DeepSpace.Tracking.SubmitSimulatorFrame(points);
            updated = true;
        }

        void LateUpdate()
        {
            if (done) return;
            if (!updated) return; // made in the middle of a frame: wait for the first whole frame
            if (frameNumber % KeepEvery == 0)
            {
                float leadSeconds = (clip.crossFade * KeepEvery + 0.5f) / SimulationFps;
                if (ClipTime >= 0f) frames.Add(Capture());
                else if (ClipTime >= -leadSeconds) leadIn.Add(Capture());
            }
            frameNumber++;
            if (ClipTime >= clip.seconds) done = true;
            KeepRealTimePace();
        }

        void OnDestroy()
        {
            if (readback != null) Destroy(readback);
        }

        /// <summary>One GIF frame: the wall on top, the floor below, a thin grey line between them. Pixels bottom row first.</summary>
        Color32[] Capture()
        {
            if (clip.roomView)
            {
                // The room camera shows the wall and floor textures: draw those two first, then the room.
                DeepSpace.Rig.WallCamera.Render();
                DeepSpace.Rig.FloorCamera.Render();
                return Render(KitRoomPreview.Instance.RoomCamera, RoomWidth, RoomHeight);
            }
            var frame = new Color32[Width * Height];
            Color32[] floor = Render(DeepSpace.Rig.FloorCamera, Width, SurfaceHeight);
            Color32[] wall = Render(DeepSpace.Rig.WallCamera, Width, SurfaceHeight);
            Array.Copy(floor, 0, frame, 0, floor.Length);
            for (int i = Width * SurfaceHeight; i < Width * (SurfaceHeight + Gap); i++) frame[i] = new Color32(44, 44, 48, 255);
            Array.Copy(wall, 0, frame, Width * (SurfaceHeight + Gap), wall.Length);
            return frame;
        }

        /// <summary>
        /// Draws one camera at twice the size with 8x anti-aliasing, lets the graphics card halve it (every GIF pixel
        /// is the average of 2 x 2 drawn pixels) and reads the small picture back: width x height pixels.
        /// </summary>
        Color32[] Render(Camera cam, int width, int height)
        {
            int w = width * Supersample, h = height * Supersample;
            var big = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 8);
            var small = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 1);
            big.filterMode = FilterMode.Bilinear;
            Rect oldRect = cam.rect;
            cam.targetTexture = big;
            cam.rect = new Rect(0, 0, 1, 1);
            cam.Render();
            cam.targetTexture = null;
            cam.rect = oldRect;
            Graphics.Blit(big, small);
            if (readback == null) readback = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture.active = small;
            readback.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(big);
            RenderTexture.ReleaseTemporary(small);
            return readback.GetPixels32();
        }

        /// <summary>
        /// Waits until 1/25 s of REAL time has passed since the frame before. Why: DeepSpaceTracking smooths positions
        /// and measures speed with the real frame time (Time.unscaledDeltaTime, so it also works while a piece is
        /// paused). In a recording Unity's own clock is fixed at 1/25 s per frame; real frames must take the same
        /// time, or the rings would lag behind the people and the speeds would be wrong.
        /// </summary>
        void KeepRealTimePace()
        {
            double frameSeconds = 1.0 / SimulationFps;
            double spent = pace.Elapsed.TotalSeconds;
            if (spent > frameSeconds * 1.5 && frameNumber > 2) slowFrames++;
            while (pace.Elapsed.TotalSeconds < frameSeconds) { } // a short busy wait: more exact than Thread.Sleep
            pace.Restart();
        }

        readonly System.Diagnostics.Stopwatch pace = System.Diagnostics.Stopwatch.StartNew();
        /// <summary>Frames that took clearly longer than 1/25 s of real time (a few are harmless; many = the computer is too slow for exact speeds).</summary>
        public int slowFrames;
    }

    [Explicit("Records docs/media/*.gif. Run with -testFilter ExampleGifCaptureTests (see the top of this file).")]
    [Category("Media")]
    public class ExampleGifCaptureTests
    {
        const float Tau = Mathf.PI * 2f;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureFramerate = 0; // back to real time
            yield return PlayModeTestUtil.LoadEmptyScene();
        }

        // ================================================================ the clips
        // Floor places are in metres: x = right of the centre (-8 … 8), z = towards the wall (-4.5 … 4.5).

        /// <summary>00: somebody appears ("Each ring is a person on the floor."), the white selection walks down the list, the person leaves.</summary>
        [UnityTest]
        public IEnumerator Gif_00_StartHere()
        {
            var clip = new GifClip { scene = "00_StartHere", seconds = 5.2f, holdStart = 50, holdEnd = 30 };
            clip.people.Add(Walk((0.8f, -2.6f, -0.3f), (2.4f, 0.4f, -1.0f), (4.2f, 3.0f, -0.2f)));
            // The selected row is normally moved with the arrow keys. A recording has no keyboard, so the private
            // field "selected" of the menu script is set directly (this needs no change in the example script).
            FieldInfo selected = typeof(E00_StartHere).GetField("selected", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(selected, "E00_StartHere has a field 'selected'");
            clip.everyFrame = t =>
            {
                int row = t < 1.8f ? 0 : t < 2.6f ? 1 : t < 4.6f ? 2 : 0; // 0 = "1 Wall & Floor", 2 = "3 Follow Dots"
                selected.SetValue(Object.FindFirstObjectByType<E00_StartHere>(), row);
            };
            yield return Record(clip);
        }

        /// <summary>01: the two frames breathe; one person is dragged across the floor like with the mouse.</summary>
        [UnityTest]
        public IEnumerator Gif_01_WallFloorIdentity()
        {
            var clip = new GifClip { scene = "01_WallFloorIdentity", seconds = 5.2f }; // 5.2 s = one breath of the lines
            clip.people.Add(Walk((0.8f, -4.5f, -2.9f), (4.4f, 4.5f, -2.9f)));
            yield return Record(clip);
        }

        /// <summary>02: one person walks to and fro; the cross follows and the wall reads the place in metres.</summary>
        [UnityTest]
        public IEnumerator Gif_02_CoordinatesAndCalibration()
        {
            var clip = new GifClip { scene = "02_CoordinatesAndCalibration", seconds = 5.6f, preRoll = 1f };
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(-4f, -1.5f), new Vector2(3f, 1.5f)));
            yield return Record(clip);
        }

        /// <summary>
        /// 03: two people are already walking (a clip that starts with an empty floor shows nothing in its first
        /// picture). Then 3 arrives and leaves again: a ring appears and disappears with each person.
        /// </summary>
        [UnityTest]
        public IEnumerator Gif_03_FollowDots()
        {
            // pre-roll 2.4 s: the messages "1 arrives" and "2 arrives" have faded before the first picture
            var clip = new GifClip { scene = "03_FollowDots", seconds = 6f, preRoll = 2.4f };
            clip.setup = () => Object.FindFirstObjectByType<E03_FollowDots>().messageSeconds = 1.3f; // "3 leaves" fades before the clip ends
            clip.people.Add(Circle(clip.seconds, new Vector2(-4.2f, -0.4f), 1.5f, 1f));
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(0.4f, -1.7f), new Vector2(2.4f, 1.3f)));
            clip.people.Add(Walk((0.9f, 7.8f, 0.8f), (2.5f, 5.0f, 0.2f), (3.5f, 5.4f, -1.5f), (4.6f, 7.9f, -2.0f)));
            yield return Record(clip);
        }

        /// <summary>04: a fast, a slow and a standing person: arrows of different length, numbers on the wall.</summary>
        [UnityTest]
        public IEnumerator Gif_04_DataInspector()
        {
            var clip = new GifClip { scene = "04_DataInspector", seconds = 4.8f, preRoll = 1.5f };
            clip.people.Add(Circle(clip.seconds, new Vector2(-4.4f, -0.4f), 1.7f, 1f));
            clip.people.Add(Circle(clip.seconds, new Vector2(0.6f, -1.2f), 0.8f, -1f));
            clip.people.Add(t => new Vector2(5.2f, 0.4f));
            yield return Record(clip);
        }

        /// <summary>05: people step into the zones A, B, C, D and out again; the circles on the wall light up.</summary>
        [UnityTest]
        public IEnumerator Gif_05_Zones()
        {
            var clip = new GifClip { scene = "05_Zones", seconds = 5.6f, preRoll = 1.5f };
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(-7.4f, -1.8f), new Vector2(-5.2f, 1.0f)));            // into A and out
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(-1.9f, -1.5f), new Vector2(1.9f, 1.6f)));             // from B over to C
            clip.people.Add(t => new Vector2(5.9f, -1.6f));                                                          // stays in D
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(4.6f, -0.6f), new Vector2(3.4f, 2.6f), 0.5f));        // a second one in D, later
            yield return Record(clip);
        }

        /// <summary>
        /// 06: one person stands (a steady beam and a glow), one arrives in the middle (the first beads fall down the wall,
        /// cross the seam and run to the feet) and leaves again, one walks slowly sideways (the beam bends, old glows
        /// fade behind).
        /// </summary>
        [UnityTest]
        public IEnumerator Gif_06_AcrossTheSeam()
        {
            // The pre-roll is one whole clip length, so the picture at the start is the picture at the end (a calm loop).
            var clip = new GifClip { scene = "06_AcrossTheSeam", seconds = 8f, preRoll = 8f, crossFade = 6, maxColours = 64, ignoreChangesUpTo = 5 };
            clip.people.Add(t => new Vector2(-4.8f, -1.6f));                                              // stands
            clip.people.Add(Walk((0f, 0.4f, -0.8f), (5f, 0.4f, -0.8f)));                                  // arrives, stays 5 s
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(3.4f, 0.6f), new Vector2(6.0f, -0.6f)));   // walks sideways
            yield return Record(clip);
        }

        /// <summary>
        /// 07: four people stand close (lines between all of them), move apart (the lines get thin and break) and come
        /// together again. The clip starts with the close group, so its first picture already shows the lines.
        /// </summary>
        [UnityTest]
        public IEnumerator Gif_07_Connections()
        {
            var clip = new GifClip { scene = "07_Connections", seconds = 5.2f, preRoll = 1f };
            for (int i = 0; i < 4; i++)
            {
                int person = i;
                float length = clip.seconds;
                clip.people.Add(t =>
                {
                    float phase = Tau * t / length;
                    float radius = 1.9f - 0.8f * Mathf.Cos(phase);                          // metres from the middle: 1.1 (start) … 2.7
                    float angle = Mathf.PI * 0.25f + person * Mathf.PI * 0.5f + 0.45f * Mathf.Sin(phase);
                    return new Vector2(Mathf.Cos(angle) * radius * 1.35f, Mathf.Sin(angle) * radius * 0.85f - 0.3f);
                });
            }
            yield return Record(clip);
        }

        /// <summary>08: one person walks to the wall and back, one walks sideways: their twins on the wall follow.</summary>
        [UnityTest]
        public IEnumerator Gif_08_WallMirror()
        {
            var clip = new GifClip { scene = "08_WallMirror", seconds = 5.2f, preRoll = 1f };
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(-4.5f, -3.4f), new Vector2(-4.5f, 3.2f)));
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(0.2f, -0.6f), new Vector2(5.6f, -0.6f), 0.25f));
            yield return Record(clip);
        }

        /// <summary>09: three people run in loops: trails, sparks and the wave on the wall.</summary>
        [UnityTest]
        public IEnumerator Gif_09_TrailsAndSparks()
        {
            var clip = new GifClip { scene = "09_TrailsAndSparks", seconds = 5.2f, preRoll = 7.8f, crossFade = 4 };
            float length = clip.seconds;
            clip.people.Add(t => new Vector2(-3.8f + 2.6f * Mathf.Sin(Tau * t / length), -0.3f + 1.5f * Mathf.Sin(2f * Tau * t / length))); // a figure of eight
            clip.people.Add(Circle(length, new Vector2(3.8f, 0f), 2.1f, -1f));
            clip.people.Add(Circle(length, new Vector2(0.2f, -2.4f), 0.9f, 1f, 0.3f));
            yield return Record(clip);
        }

        /// <summary>10: balls fall down the wall into the pile on the floor; two people wade through the pile.</summary>
        [UnityTest]
        public IEnumerator Gif_10_FallingBalls()
        {
            // The pre-roll lets the starting balls settle into a pile. Shaded balls need more colours than flat shapes.
            var clip = new GifClip { scene = "10_FallingBalls", seconds = 5.2f, preRoll = 4f, crossFade = 4, maxColours = 96, ignoreChangesUpTo = 6 };
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(-5.6f, -3.0f), new Vector2(-0.8f, -3.4f)));
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(4.2f, -1.2f), new Vector2(3.4f, -3.8f)));
            yield return Record(clip);
        }

        /// <summary>11: two people walk through the balls and push them; their lamps move through the hall on the wall.</summary>
        [UnityTest]
        public IEnumerator Gif_11_Unity3DShowcase()
        {
            // Soft light over the whole floor is hard for a GIF. 176 colours and "ignore changes up to 4" give about 0.9 MB.
            // Tried 2026-12: 96 colours with ignore 6 or 14 = 0.7 / 0.4 MB, but with hard bands and grey stains behind the lamps.
            // both people walk to and fro and are already there during the pre-roll, so the FIRST picture
            // shows them with their rings and lamps (the old walks came in from the edges and the clip began empty).
            var clip = new GifClip { scene = "11_Unity3DShowcase", seconds = 5.6f, preRoll = 2.5f, maxColours = 176, ignoreChangesUpTo = 4 };
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(-5.2f, -0.6f), new Vector2(4.4f, 2.4f)));
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(5.2f, -2.4f), new Vector2(-3.4f, -3.0f)));
            yield return Record(clip);
        }

        /// <summary>
        /// Empty Project: the starter scene: a ring under each person and a light on the wall in front of them. All three people are
        /// there from the first picture on and their walks repeat, so the clip loops without a jump.
        /// </summary>
        [UnityTest]
        public IEnumerator Gif_EmptyProject()
        {
            var clip = new GifClip { scene = "EmptyProject", seconds = 5.6f, preRoll = 1.5f };
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(-5.4f, -1.4f), new Vector2(-1.0f, 1.2f)));
            clip.people.Add(Circle(clip.seconds, new Vector2(4.4f, -0.3f), 1.6f, -1f, 0.25f));
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(0.6f, -2.9f), new Vector2(1.5f, 2.3f), 0.5f));
            yield return Record(clip);
        }

        /// <summary>
        /// The Editor's room view (Tab) of example 08: one person walks to the wall and back, one walks
        /// sideways, one walks a circle. Their figures stand on the floor picture, their twins move on the wall behind them.
        /// </summary>
        [UnityTest]
        public IEnumerator Gif_RoomPreview()
        {
            var clip = new GifClip { scene = "08_WallMirror", fileName = "RoomPreview", roomView = true, seconds = 7.2f, preRoll = 1f };
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(-4.5f, -3.2f), new Vector2(-4.5f, 2.8f)));
            clip.people.Add(ToAndFro(clip.seconds, new Vector2(0.4f, -1.2f), new Vector2(5.8f, -1.2f), 0.25f));
            clip.people.Add(Circle(clip.seconds, new Vector2(1.2f, 1.6f), 1.5f, 1f, 0.4f));
            yield return Record(clip);
        }

        /// <summary>
        /// For checking a clip by eye without a GIF viewer: if the environment variable KIT_GIF_SHEETS names a
        /// folder, four pictures of the clip (start, 1/4, 1/2, 3/4) are saved there side by side as <name>.png.
        /// </summary>
        static void SaveContactSheet(string name, GifCaptureDriver driver)
        {
            string folder = Environment.GetEnvironmentVariable("KIT_GIF_SHEETS");
            if (string.IsNullOrEmpty(folder)) return;
            const int count = 4;
            int w = driver.FrameWidth, h = driver.FrameHeight;
            var sheet = new Texture2D(w * count, h, TextureFormat.RGB24, false);
            for (int i = 0; i < count; i++) sheet.SetPixels32(i * w, 0, w, h, driver.frames[driver.frames.Count * i / count]);
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), sheet.EncodeToPNG());
            Object.Destroy(sheet);
        }

        // ================================================================ ways to walk

        /// <summary>
        /// A person who walks in straight lines through the given points: (time in seconds, x, z). They are on the
        /// floor from the first time to the last time; before and after they are not there.
        /// </summary>
        static Func<float, Vector2?> Walk(params (float time, float x, float z)[] keys)
        {
            return t =>
            {
                if (t < keys[0].time || t > keys[keys.Length - 1].time) return null;
                for (int i = 1; i < keys.Length; i++)
                {
                    if (t > keys[i].time) continue;
                    float k = Mathf.InverseLerp(keys[i - 1].time, keys[i].time, t);
                    return Vector2.Lerp(new Vector2(keys[i - 1].x, keys[i - 1].z), new Vector2(keys[i].x, keys[i].z), k);
                }
                return new Vector2(keys[keys.Length - 1].x, keys[keys.Length - 1].z);
            };
        }

        /// <summary>
        /// A person who walks from a to b and back once per <paramref name="period"/> seconds, slowing down at both ends.
        /// <paramref name="startAt"/> 0 = starts at a, 0.5 = starts at b.
        /// </summary>
        static Func<float, Vector2?> ToAndFro(float period, Vector2 a, Vector2 b, float startAt = 0f)
        {
            return t => Vector2.Lerp(a, b, 0.5f - 0.5f * Mathf.Cos(Tau * (t / period + startAt)));
        }

        /// <summary>A person who walks once around a circle per <paramref name="period"/> seconds. direction +1 = counter-clockwise seen from above, -1 = clockwise.</summary>
        static Func<float, Vector2?> Circle(float period, Vector2 centre, float radius, float direction, float startAt = 0f)
        {
            return t =>
            {
                float angle = Tau * (t / period + startAt) * direction;
                return centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            };
        }

        // ================================================================ recording

        static IEnumerator Record(GifClip clip)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("No graphics device (-nographics): a GIF cannot be recorded.");

            string scenePath = KitPaths.ExampleScene(clip.scene);
            Assert.IsTrue(File.Exists(scenePath), scenePath + " exists");
            // The scenes start with a few wandering simulator people. A clip brings its own people, so the wanderers are
            // set to 0 the moment the scene is loaded (before the simulator starts): person numbers then begin at 1.
            void NoWanderers(Scene loaded, LoadSceneMode mode)
            {
                foreach (var s in Object.FindObjectsByType<DeepSpaceSimulator>(FindObjectsSortMode.None)) s.wanderersAtStart = 0;
            }
            SceneManager.sceneLoaded += NoWanderers;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
            SceneManager.sceneLoaded -= NoWanderers;
            yield return null;
            Assert.IsNotNull(DeepSpace.Rig, "scene has a Deep Space Rig");
            Assert.IsNotNull(DeepSpace.Tracking, "scene has Deep Space Tracking");

            // Same isolation as the screenshot tests: a free port, the on-site layout, no real keyboard or mouse, no menu keys.
            DeepSpace.Tracking.OpenPort(0);
            if (clip.roomView)
            {
                DeepSpace.Rig.EditorPreviewSurfaces = DeepSpaceRig.PreviewSurfaces.Room; // the same as pressing Tab three times
                yield return null;
                yield return null;
                Assert.IsTrue(KitRoomPreview.Instance != null && KitRoomPreview.Instance.IsOn, "the room view is on");
            }
            else
            {
                DeepSpace.Rig.Settings.displayLayout = "dual";
                DeepSpace.Rig.ApplyDisplayLayout();
            }
            var hud = Object.FindFirstObjectByType<DeepSpaceHud>();
            if (hud != null) hud.SetVisible(false);
            var simulator = Object.FindFirstObjectByType<DeepSpaceSimulator>();
            Assert.IsNotNull(simulator);
            simulator.mouseControl = false;
            simulator.keyboardControl = false;
            simulator.enabled = false; // from now on the clip brings the people (GifCaptureDriver). The hint line still says "simulator on".
            Assert.AreEqual(0, DeepSpace.Participants.Count, "the floor is empty before the clip starts");

            foreach (var nav in Object.FindObjectsByType<KitNavigation>(FindObjectsSortMode.None)) nav.enabled = false;
            // Overlay canvases are not drawn by Camera.Render: attach them to the wall camera.
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = DeepSpace.Rig.WallCamera;
                c.planeDistance = 0.4f;
            }
            UnityEngine.Random.InitState(20261207);
            clip.setup?.Invoke();

            Time.captureFramerate = GifCaptureDriver.SimulationFps;
            yield return null; // the fixed frame time starts with the next frame
            var driver = new GameObject("GIF capture").AddComponent<GifCaptureDriver>();
            driver.clip = clip;
            while (!driver.done) yield return null;
            Time.captureFramerate = 0;

            Assert.Greater(driver.frames.Count, 10, "frames were recorded");
            if (clip.crossFade > 0)
            {
                // Fade the end of the clip into the pictures from just before its start: after the last picture the loop
                // continues with the first one, which is what followed those lead-in pictures.
                int n = clip.crossFade, last = driver.frames.Count - n, lead = driver.leadIn.Count - n;
                Assert.GreaterOrEqual(lead, 0, "the pre-roll is long enough for the cross-fade");
                for (int i = 0; i < n; i++)
                {
                    Color32[] a = driver.frames[last + i], b = driver.leadIn[lead + i];
                    // "Lighter of the two": the clip's picture fades out while the lead-in picture fades in, and each pixel
                    // takes the brighter one. On a black background this keeps bright things bright (a plain mix would dim them).
                    float share = (i + 1f) / (n + 1f);                       // grows towards the end: 0 … 1
                    float old = Mathf.Min(1f, 2f * (1f - share)), next = Mathf.Min(1f, 2f * share);
                    for (int p = 0; p < a.Length; p++)
                    {
                        a[p] = new Color32(
                            (byte)Mathf.Max(a[p].r * old, b[p].r * next),
                            (byte)Mathf.Max(a[p].g * old, b[p].g * next),
                            (byte)Mathf.Max(a[p].b * old, b[p].b * next), 255);
                    }
                }
            }
            var delays = new List<int>();
            foreach (Color32[] unused in driver.frames) delays.Add(GifCaptureDriver.DelayCentiseconds);
            delays[0] += clip.holdStart;
            delays[delays.Count - 1] += clip.holdEnd;

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "media"));
            Directory.CreateDirectory(folder);
            string name = clip.fileName.Length > 0 ? clip.fileName : clip.scene;
            string path = Path.Combine(folder, name + ".gif");
            GifEncoder.Write(path, driver.frames, driver.FrameWidth, driver.FrameHeight, delays, clip.maxColours, clip.ignoreChangesUpTo);
            long kilobytes = new FileInfo(path).Length / 1024;
            Debug.Log($"[KitTest] GIF {name}.gif: {driver.frames.Count} frames, {driver.FrameWidth} x {driver.FrameHeight} px, {kilobytes} KB, {driver.slowFrames} slow frames");
            Assert.Less(kilobytes, 1536, "a README clip should stay small (aim: under 1 MB)");
            SaveContactSheet(name, driver);
        }
    }
}
#endif
