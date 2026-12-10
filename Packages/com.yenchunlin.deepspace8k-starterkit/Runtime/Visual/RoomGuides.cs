// Deep Space 8K Unity Starter Kit
// Draws a quiet metre grid with a few numbers on the wall and the floor.
// Use it to check orientation and calibration on site, and to understand the coordinate system.
// Toggle with the G key. Off by default in every scene except example 02.
//
// What you see (all in metres, 1 grid square = gridStep):
//   Floor: x runs left -> right (-8 .. +8), z runs from the far edge (-4.5) to the wall (+4.5).
//          The origin (0, 0) is the centre of the floor. Short red arrow = +x, short blue arrow = +z.
//          Numbers along the two centre lines, like on graph paper.
//          The edge at the wall is a thin strip in the WALL colour (violet).
//   Wall:  x as on the floor, y is the height above the floor (0 .. 9). Red arrow = +x, green arrow = +y.
//          The edge at the floor is a thin strip in the FLOOR colour (lime).
//   Optional (showTrackingCorners, used by example 02 while you calibrate): each floor corner shows the raw
//   value the tracking system sends for it (0..1), with the current calibration applied.

using UnityEngine;

namespace DeepSpaceKit
{
    [AddComponentMenu("Deep Space Kit/Room Guides")]
    public class RoomGuides : MonoBehaviour
    {
        [Tooltip("Show the guides when the scene starts.")]
        public bool visibleAtStart = true;
        [Tooltip("Key that shows/hides the guides.")]
        public KeyCode toggleKey = KeyCode.G;
        [Tooltip("Grid spacing in metres.")]
        [Min(0.25f)] public float gridStep = 1f;
        [Tooltip("Show the metre numbers and the axis letters.")]
        public bool showLabels = true;
        [Tooltip("Show a WALL / FLOOR name tag in a corner of each surface (the hint line already names them, so this is off).")]
        public bool showSurfaceTags = false;
        [Tooltip("Show, in each floor corner, the raw value (0..1) that the tracking system sends for that corner.")]
        public bool showTrackingCorners = false;

        // Line widths in metres. 2 cm is about 5 pixels at 8K: thin, but it survives the projection.
        const float ThinLine = 0.02f, BorderLine = 0.03f, EdgeStrip = 0.06f, AxisLine = 0.04f, AxisLength = 1f;
        // Guides lie 2 mm in front of the surface, so example content (lifted 10 mm or more) is drawn on top of them.
        const float GuideLift = 2f;
        const float NumberSize = KitType.Caption;

        Transform root, trackingCorners;
        DeepSpaceMapping builtFor;

        void Start()
        {
            Build();
            root.gameObject.SetActive(visibleAtStart);
        }

        void Update()
        {
            // exhibition mode (built app, "noCursor": 1): G does nothing, so visitors cannot switch the guides on
            // (also with "technicianKeys": 0 in a built app: opening hours, nobody at the keyboard changes anything)
            bool exhibition = (DeepSpace.Rig != null && DeepSpace.Rig.ExhibitionMode) || !DeepSpaceRig.TechnicianKeysActive;
            if (!exhibition && Input.GetKeyDown(toggleKey)) root.gameObject.SetActive(!root.gameObject.activeSelf);
            if (trackingCorners != null) trackingCorners.gameObject.SetActive(showTrackingCorners);

            // Rebuild if the room size or the calibration changes (e.g. while tuning settings in the Inspector
            // or with the calibration keys of example 02), so the numbers shown are always true.
            DeepSpaceMapping m = DeepSpace.Mapping;
            if (!SameRoom(m, builtFor))
            {
                bool visible = root.gameObject.activeSelf;
                Destroy(root.gameObject);
                Build();
                root.gameObject.SetActive(visible);
            }
        }

        public void SetVisible(bool visible)
        {
            if (root != null) root.gameObject.SetActive(visible);
            else visibleAtStart = visible; // called before Start: remember it
        }

        void Build()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            builtFor = m;
            root = new GameObject("Guides (generated)").transform;
            root.SetParent(transform, false);

            BuildFloor(m);
            BuildWall(m);
        }

        // ---------------------------------------------------------------- floor (x = right, z = towards the wall)

        void BuildFloor(DeepSpaceMapping m)
        {
            Transform floor = new GameObject("Floor guides").transform;
            floor.SetParent(root, false);
            float hw = m.floorWidth * 0.5f, hd = m.floorDepth * 0.5f;

            // grid: one line per gridStep, counted outwards from the centre so that a line always passes through (0, 0)
            for (float x = 0f; x <= hw + 0.001f; x += gridStep)
            {
                FloorLine(floor, x, -hd, x, hd, x == 0f ? KitPalette.GridStrong : KitPalette.Grid, ThinLine);
                if (x > 0f) FloorLine(floor, -x, -hd, -x, hd, KitPalette.Grid, ThinLine);
            }
            for (float z = 0f; z <= hd + 0.001f; z += gridStep)
            {
                FloorLine(floor, -hw, z, hw, z, z == 0f ? KitPalette.GridStrong : KitPalette.Grid, ThinLine);
                if (z > 0f) FloorLine(floor, -hw, -z, hw, -z, KitPalette.Grid, ThinLine);
            }

            // border (the edge at the wall used to be a strip in the wall colour; since round 1 only example 01 uses
            // identity colours on the edges, everywhere else the seam is neutral, see KitHintBar)
            float b = BorderLine * 0.5f;
            FloorLine(floor, -hw, -hd + b, hw, -hd + b, KitPalette.GridStrong, BorderLine);
            FloorLine(floor, -hw + b, -hd, -hw + b, hd, KitPalette.GridStrong, BorderLine);
            FloorLine(floor, hw - b, -hd, hw - b, hd, KitPalette.GridStrong, BorderLine);
            FloorLine(floor, -hw, hd - EdgeStrip * 0.5f, hw, hd - EdgeStrip * 0.5f, KitPalette.GridStrong, EdgeStrip);

            // two short arrows from the origin: +x red, +z blue
            KitDraw.Arrow(floor, "+x", FloorPoint(0f, 0f, 2f), FloorPoint(AxisLength, 0f, 2f), AxisLine, KitPalette.AxisX, Surface.Floor);
            KitDraw.Arrow(floor, "+z", FloorPoint(0f, 0f, 2f), FloorPoint(0f, AxisLength, 2f), AxisLine, KitPalette.AxisZ, Surface.Floor);
            KitDraw.Disc(floor, "origin", 0.06f, KitPalette.Text, Surface.Floor).transform.position = FloorPoint(0f, 0f, 3f);

            if (showLabels)
            {
                Label(floor, "x", FloorPoint(AxisLength + 0.12f, 0.2f), NumberSize, KitPalette.AxisX, Surface.Floor, TextAnchor.MiddleLeft);
                Label(floor, "z", FloorPoint(0.14f, AxisLength + 0.14f), NumberSize, KitPalette.AxisZ, Surface.Floor, TextAnchor.MiddleLeft);

                // numbers along the centre lines, like on graph paper: x every 2 m (below the line), z every metre (left of the line)
                for (float x = 2f; x < hw - 0.5f; x += 2f)
                {
                    Label(floor, $"{x:0}", FloorPoint(x, -0.2f), NumberSize, KitPalette.TextDim, Surface.Floor);
                    Label(floor, $"-{x:0}", FloorPoint(-x, -0.2f), NumberSize, KitPalette.TextDim, Surface.Floor);
                }
                for (float z = 1f; z < hd - 0.6f; z += 1f)
                {
                    Label(floor, $"{z:0}", FloorPoint(-0.14f, z), NumberSize, KitPalette.TextDim, Surface.Floor, TextAnchor.MiddleRight);
                    Label(floor, $"-{z:0}", FloorPoint(-0.14f, -z), NumberSize, KitPalette.TextDim, Surface.Floor, TextAnchor.MiddleRight);
                }
                Label(floor, "0", FloorPoint(-0.14f, -0.2f), NumberSize, KitPalette.TextDim, Surface.Floor, TextAnchor.MiddleRight);
                Label(floor, "metres", FloorPoint(hw - 0.3f, -0.2f), NumberSize, KitPalette.TextDim, Surface.Floor, TextAnchor.MiddleRight);
            }

            // corners: the raw tracking values that land there (only shown while calibrating)
            trackingCorners = new GameObject("Tracking corners").transform;
            trackingCorners.SetParent(floor, false);
            CornerLabel(trackingCorners, m, new Vector2(-hw, hd), TextAnchor.UpperLeft);
            CornerLabel(trackingCorners, m, new Vector2(hw, hd), TextAnchor.UpperRight);
            CornerLabel(trackingCorners, m, new Vector2(-hw, -hd), TextAnchor.LowerLeft);
            CornerLabel(trackingCorners, m, new Vector2(hw, -hd), TextAnchor.LowerRight);
            trackingCorners.gameObject.SetActive(showTrackingCorners);

            if (showSurfaceTags)
                KitDraw.Tag(floor, "FLOOR tag", "FLOOR", NumberSize, KitPalette.Ink, KitPalette.Floor, Surface.Floor).position = FloorPoint(hw - 0.9f, hd - 0.5f);
        }

        void CornerLabel(Transform parent, DeepSpaceMapping m, Vector2 corner, TextAnchor anchor)
        {
            Vector2 raw = m.FloorToTracking(corner);
            // Keep clear of the strip at the wall (top corners) and of the hint line (bottom corners).
            float insetX = 0.25f, insetZ = corner.y > 0f ? 0.25f : 0.6f;
            Vector3 position = FloorPoint(corner.x - Mathf.Sign(corner.x) * insetX, corner.y - Mathf.Sign(corner.y) * insetZ);
            Label(parent, $"tracking sends {raw.x:0.##}, {raw.y:0.##} here", position, NumberSize, KitPalette.TextDim, Surface.Floor, anchor);
        }

        // ---------------------------------------------------------------- wall (x = right, y = up)

        void BuildWall(DeepSpaceMapping m)
        {
            Transform wall = new GameObject("Wall guides").transform;
            wall.SetParent(root, false);
            float hw = m.wallWidth * 0.5f, h = m.wallHeight;

            for (float x = 0f; x <= hw + 0.001f; x += gridStep)
            {
                WallLine(wall, x, 0f, x, h, x == 0f ? KitPalette.GridStrong : KitPalette.Grid, ThinLine);
                if (x > 0f) WallLine(wall, -x, 0f, -x, h, KitPalette.Grid, ThinLine);
            }
            for (float y = 0f; y <= h + 0.001f; y += gridStep)
                WallLine(wall, -hw, y, hw, y, KitPalette.Grid, ThinLine);

            // border (neutral seam, as on the floor)
            float b = BorderLine * 0.5f;
            WallLine(wall, -hw, h - b, hw, h - b, KitPalette.GridStrong, BorderLine);
            WallLine(wall, -hw + b, 0f, -hw + b, h, KitPalette.GridStrong, BorderLine);
            WallLine(wall, hw - b, 0f, hw - b, h, KitPalette.GridStrong, BorderLine);
            WallLine(wall, -hw, EdgeStrip * 0.5f, hw, EdgeStrip * 0.5f, KitPalette.GridStrong, EdgeStrip);

            // two short arrows from the bottom centre: +x red, +y green
            float axisY = EdgeStrip + 0.1f;
            KitDraw.Arrow(wall, "+x", WallPoint(0f, axisY, 2f), WallPoint(AxisLength, axisY, 2f), AxisLine, KitPalette.AxisX, Surface.Wall);
            KitDraw.Arrow(wall, "+y", WallPoint(0f, axisY, 2f), WallPoint(0f, axisY + AxisLength, 2f), AxisLine, KitPalette.AxisY, Surface.Wall);

            if (showLabels)
            {
                Label(wall, "x", WallPoint(AxisLength + 0.12f, axisY + 0.2f), NumberSize, KitPalette.AxisX, Surface.Wall, TextAnchor.MiddleLeft);
                Label(wall, "y", WallPoint(0.14f, axisY + AxisLength + 0.14f), NumberSize, KitPalette.AxisY, Surface.Wall, TextAnchor.MiddleLeft);
                // height above the floor, along the centre line
                for (float y = 2f; y < h - 0.5f; y += 2f)
                    Label(wall, $"{y:0}", WallPoint(-0.14f, y), NumberSize, KitPalette.TextDim, Surface.Wall, TextAnchor.MiddleRight);
            }

            if (showSurfaceTags)
                KitDraw.Tag(wall, "WALL tag", "WALL", NumberSize, Color.white, KitPalette.Wall, Surface.Wall).position = WallPoint(hw - 0.8f, h - 0.5f);
        }

        // ---------------------------------------------------------------- small helpers

        /// <summary>True if room size and calibration are the same (so the guides do not need to be rebuilt).</summary>
        static bool SameRoom(DeepSpaceMapping a, DeepSpaceMapping b)
        {
            return a.floorWidth == b.floorWidth && a.floorDepth == b.floorDepth &&
                   a.wallWidth == b.wallWidth && a.wallHeight == b.wallHeight &&
                   a.calibration.flipX == b.calibration.flipX && a.calibration.flipY == b.calibration.flipY &&
                   a.calibration.scale == b.calibration.scale && a.calibration.offsetMeters == b.calibration.offsetMeters;
        }

        /// <summary>World position of a floor point (x, z in metres), lifted a little above the floor.</summary>
        static Vector3 FloorPoint(float x, float z, float extraLift = 0f) => KitDraw.OnSurface(Surface.Floor, x, z, GuideLift + extraLift);

        /// <summary>World position of a wall point (x, height y in metres), lifted a little in front of the wall.</summary>
        static Vector3 WallPoint(float x, float y, float extraLift = 0f) => KitDraw.OnSurface(Surface.Wall, x, y, GuideLift + extraLift);

        static void FloorLine(Transform parent, float x1, float z1, float x2, float z2, Color c, float width) =>
            KitDraw.Segment(parent, "line", FloorPoint(x1, z1), FloorPoint(x2, z2), c, width, Surface.Floor);

        static void WallLine(Transform parent, float x1, float y1, float x2, float y2, Color c, float width) =>
            KitDraw.Segment(parent, "line", WallPoint(x1, y1), WallPoint(x2, y2), c, width, Surface.Wall);

        static void Label(Transform parent, string text, Vector3 position, float height, Color color, Surface surface, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            TextMesh t = KitDraw.Label(parent, text, text, height, color, surface, anchor);
            t.transform.position = position;
        }
    }
}
