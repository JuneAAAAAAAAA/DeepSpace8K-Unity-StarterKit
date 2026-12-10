// Deep Space 8K Unity Starter Kit — Example 01: Wall & Floor
//
// LEARNING GOAL
//   Know at a glance which picture goes to the wall and which to the floor, which way round each one is,
//   and fix it if they are swapped, mirrored or turned around.
//   Wall and floor each show a different colour, so a swap is visible at once.
//
// WHAT YOU SEE
//   Wall:  the word WALL, and a thin VIOLET line all around the picture.
//   Floor: the word FLOOR, and a thin LIME line all around the picture.
//   The edge that the two pictures share shows the OTHER colour: the bottom edge of the wall is lime
//   ("the floor starts here"), the top edge of the floor is violet ("the wall stands here").
//   If a part of the line is missing on site, the picture is cropped or shifted.
//
// HOW TO READ IT ON SITE
//   * FLOOR appears on the wall?   -> swap "wallCameraDisplayIndex" and "floorCameraDisplayIndex" in
//                                     [App]_Data/Settings/DeepSpaceSettings.txt (no rebuild needed).
//     (A swap like this is common on a new computer; swapping the two numbers fixes it.)
//   * Writing is mirrored or upside down? -> the projection output is flipped or rotated: ask the technician.
//   * The violet edge of the floor is not at the wall? -> the floor picture is turned around by 180 degrees.
//   * Where the tracking system's own numbers start (its "0, 0" corner) is shown in example 02.
//
// TRY THIS
//   * Change the two colours in the Inspector before pressing Play.

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/01 Wall & Floor")]
    public class E01_WallFloorIdentity : MonoBehaviour
    {
        [Tooltip("Colour of the thin line around the wall picture.")]
        public Color wallColor = KitPalette.Wall;
        [Tooltip("Colour of the thin line around the floor picture.")]
        public Color floorColor = KitPalette.Floor;
        [Tooltip("Slow brightness breathing of the lines: shows that the app is running (0 = off).")]
        [Range(0f, 0.3f)] public float pulse = 0.06f;

        const float EdgeInset = 0.06f;   // distance of the middle of the line from the edge of the picture, metres
        const float LineWidth = 0.06f;   // thin, but about 14 pixels wide at 8K
        const float SharedWidth = 0.1f;  // the shared edge is a little stronger

        // the lines, remembered with their colour for the breathing in Update
        readonly List<(LineRenderer line, Color color)> lines = new List<(LineRenderer, Color)>();

        void Start()
        {
            ExampleSetup.Apply("Violet = the wall picture, lime = the floor picture.", KitPalette.WallBase, KitPalette.FloorBase);
            KitHintBar.SetCaption("01 · Wall & Floor", "Violet = the wall picture, lime = the floor picture.", "Hold the mouse on the floor."); // for the Unity Editor's text panel
            BuildWall();
            BuildFloor();
            PersonTags.Create(transform); // hold the mouse on the floor: the usual ring and number appear
        }

        // ---------------------------------------------------------------- wall (x = right, y = up, metres)

        void BuildWall()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float hw = m.wallWidth * 0.5f, h = m.wallHeight;
            const Surface s = Surface.Wall;

            Text("WALL", s, 0f, h * 0.6f, KitType.Giant, KitPalette.Text, FontStyle.Bold);
            Text("This picture belongs on the wall.", s, 0f, h * 0.6f - 2.0f, KitType.Body, KitPalette.Text);
            Text("If it shows on the floor, exchange the two display numbers in the settings file.",
                s, 0f, h * 0.6f - 2.55f, KitType.Caption, KitPalette.TextDim);
            Text("the floor starts here", s, 0f, 0.55f, KitType.Caption, KitPalette.TextDim);

            // The picture's own colour on three sides, the floor's colour on the shared (bottom) edge.
            float left = -hw + EdgeInset, right = hw - EdgeInset, bottom = EdgeInset, top = h - EdgeInset;
            Line(s, left, bottom, left, top, wallColor, LineWidth);
            Line(s, left, top, right, top, wallColor, LineWidth);
            Line(s, right, top, right, bottom, wallColor, LineWidth);
            Line(s, left, bottom, right, bottom, floorColor, SharedWidth);
        }

        // ---------------------------------------------------------------- floor (x = right, z = towards the wall, metres)

        void BuildFloor()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float hw = m.floorWidth * 0.5f, hd = m.floorDepth * 0.5f;
            const Surface s = Surface.Floor;

            Text("FLOOR", s, 0f, 0.9f, KitType.Giant, KitPalette.Text, FontStyle.Bold);
            Text("This picture belongs on the floor.", s, 0f, -1.1f, KitType.Body, KitPalette.Text);
            Text("The violet edge touches the wall. If it is on the far side, the floor picture is turned around.",
                s, 0f, -1.65f, KitType.Caption, KitPalette.TextDim);
            Text("the wall stands here", s, 0f, hd - 0.55f, KitType.Caption, KitPalette.TextDim);

            // The picture's own colour on three sides, the wall's colour on the shared (top) edge.
            float left = -hw + EdgeInset, right = hw - EdgeInset, far = -hd + EdgeInset, atWall = hd - EdgeInset;
            Line(s, left, atWall, left, far, floorColor, LineWidth);
            Line(s, left, far, right, far, floorColor, LineWidth);
            Line(s, right, far, right, atWall, floorColor, LineWidth);
            Line(s, left, atWall, right, atWall, wallColor, SharedWidth);
        }

        // ---------------------------------------------------------------- live part

        void Update()
        {
            // slow breathing of the lines' brightness: shows that the app is running
            float k = 1f + Mathf.Sin(Time.time * 1.2f) * pulse;
            foreach ((LineRenderer line, Color color) in lines)
                line.startColor = line.endColor = new Color(color.r * k, color.g * k, color.b * k, 1f);
        }

        // ---------------------------------------------------------------- small helpers

        /// <summary>A centred label at a point given in the surface's own coordinates (floor: x, z · wall: x, y).</summary>
        TextMesh Text(string text, Surface surface, float a, float b, float height, Color color, FontStyle style = FontStyle.Normal)
        {
            TextMesh t = KitDraw.Label(transform, text, text, height, color, surface, TextAnchor.MiddleCenter, style);
            t.transform.position = KitDraw.OnSurface(surface, a, b, 12f);
            return t;
        }

        /// <summary>
        /// A straight line between two points in the surface's own coordinates. Its ends are made a little longer
        /// so that the corners of the frame close. It is drawn after the hint line (sortingOrder), because the whole
        /// point of this frame is that you can see all of it.
        /// </summary>
        void Line(Surface surface, float a1, float b1, float a2, float b2, Color color, float width)
        {
            var from = new Vector2(a1, b1);
            var to = new Vector2(a2, b2);
            Vector2 longer = (to - from).normalized * (LineWidth * 0.5f);
            from -= longer;
            to += longer;
            LineRenderer line = KitDraw.Segment(transform, "edge line", KitDraw.OnSurface(surface, from.x, from.y, 6f),
                KitDraw.OnSurface(surface, to.x, to.y, 6f), color, width, surface);
            line.sortingOrder = 40;
            lines.Add((line, color));
        }
    }
}
