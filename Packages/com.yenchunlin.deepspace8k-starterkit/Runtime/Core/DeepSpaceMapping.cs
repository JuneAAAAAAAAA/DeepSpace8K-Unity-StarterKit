// Deep Space 8K Unity Starter Kit
// Coordinate systems of the Deep Space, and conversions between them.
//
//                      WALL (projection, 16 m x 9 m)
//           y = 9 m  +---------------------------------+
//                    |                                 |
//                    |   wall normalized (u, v):       |
//                    |   u 0..1 left->right            |
//                    |   v 0..1 top->bottom            |
//           y = 0 m  +---------------------------------+  <- wall meets floor, z = +4.5 m
//                    |                                 |
//                    |   FLOOR (projection 16 m x 9 m) |
//                    |   tracking normalized (u, v):   |
//                    |   u 0..1 left->right            |
//                    |   v 0 at the WALL edge,         |
//                    |     1 at the far edge           |
//                    +---------------------------------+  <- far edge, z = -4.5 m
//                  x = -8 m          x = 0          x = +8 m
//
// World space (Unity units): 1 unit = 1 metre. Origin (0,0,0) = centre of the floor.
//   +X = right (seen by a visitor facing the wall), +Y = up, +Z = towards the wall.
//   Floor surface: y = 0, x in [-8, 8], z in [-4.5, 4.5].
//   Wall surface:  z = +4.5, x in [-8, 8], y in [0, 9].
//
// The numbers above are the kit defaults (Deep Space 8K: wall and floor each about 16 m x 9 m,
// 16:9). They are settings, not constants: measure on site and adjust DeepSpaceSettings.
//
// Lineage: Tiago Martins' template mapped 0..1 into a configurable range relative to a
// parent transform. Bubble Tea used orthographic cameras of size 2.53 and a floor range of
// x +-4.5, y +-2.5 (about 1.78 m per unit). The kit uses real metres, so the numbers you read in
// the Inspector are the numbers you measure in the room.

using UnityEngine;

namespace DeepSpaceKit
{
    /// <summary>Calibration applied to incoming tracking data before mapping it onto the floor.</summary>
    [System.Serializable]
    public struct TrackingCalibration
    {
        [Tooltip("Mirror the tracking data left/right (use if people move left but their dot moves right).")]
        public bool flipX;
        [Tooltip("Mirror the tracking data near/far (use if walking towards the wall moves the dot away from it).")]
        public bool flipY;
        [Tooltip("Scale around the floor centre, per axis. 1 = tracking area exactly covers the floor projection.")]
        public Vector2 scale;
        [Tooltip("Shift in metres after scaling (x = right, y = towards the wall).")]
        public Vector2 offsetMeters;

        public static TrackingCalibration Identity => new TrackingCalibration { scale = Vector2.one };
    }

    /// <summary>
    /// Pure maths for converting between tracking, floor, wall, world and viewport coordinates.
    /// It is a plain struct, so you can use it anywhere (also in tests and Editor tools).
    /// </summary>
    [System.Serializable]
    public struct DeepSpaceMapping
    {
        [Tooltip("Floor projection width in metres (left to right).")]
        public float floorWidth;
        [Tooltip("Floor projection depth in metres (wall edge to far edge).")]
        public float floorDepth;
        [Tooltip("Wall projection width in metres.")]
        public float wallWidth;
        [Tooltip("Wall projection height in metres.")]
        public float wallHeight;
        public TrackingCalibration calibration;

        public static DeepSpaceMapping Default => new DeepSpaceMapping
        {
            floorWidth = 16f,
            floorDepth = 9f,
            wallWidth = 16f,
            wallHeight = 9f,
            calibration = TrackingCalibration.Identity,
        };

        /// <summary>Z of the wall surface (= the floor edge that touches the wall).</summary>
        public float WallZ => floorDepth * 0.5f;
        /// <summary>Floor rectangle in world XZ (x = X, y = Z).</summary>
        public Rect FloorRect => new Rect(-floorWidth * 0.5f, -floorDepth * 0.5f, floorWidth, floorDepth);
        /// <summary>Wall rectangle in world XY.</summary>
        public Rect WallRect => new Rect(-wallWidth * 0.5f, 0f, wallWidth, wallHeight);

        // ---------------------------------------------------------------- tracking -> floor

        /// <summary>
        /// Raw TUIO (0..1, v = 0 at the wall edge) -> floor position in metres, calibration applied.
        /// Returns (x, z): x = metres right of centre, z = metres towards the wall from the centre.
        /// </summary>
        public Vector2 TrackingToFloor(Vector2 tuio)
        {
            float u = calibration.flipX ? 1f - tuio.x : tuio.x;
            float v = calibration.flipY ? 1f - tuio.y : tuio.y;
            Vector2 s = calibration.scale == Vector2.zero ? Vector2.one : calibration.scale;
            float x = (u - 0.5f) * floorWidth * s.x + calibration.offsetMeters.x;
            float z = (0.5f - v) * floorDepth * s.y + calibration.offsetMeters.y;
            return new Vector2(x, z);
        }

        /// <summary>Raw TUIO -> world position on the floor surface (y = <paramref name="height"/>).</summary>
        public Vector3 TrackingToWorld(Vector2 tuio, float height = 0f)
        {
            Vector2 f = TrackingToFloor(tuio);
            return new Vector3(f.x, height, f.y);
        }

        /// <summary>Inverse of <see cref="TrackingToFloor"/>: floor metres (x, z) -> raw TUIO 0..1.</summary>
        public Vector2 FloorToTracking(Vector2 floor)
        {
            Vector2 s = calibration.scale == Vector2.zero ? Vector2.one : calibration.scale;
            float u = (floor.x - calibration.offsetMeters.x) / (floorWidth * s.x) + 0.5f;
            float v = 0.5f - (floor.y - calibration.offsetMeters.y) / (floorDepth * s.y);
            if (calibration.flipX) u = 1f - u;
            if (calibration.flipY) v = 1f - v;
            return new Vector2(u, v);
        }

        // ---------------------------------------------------------------- floor <-> normalized floor

        /// <summary>Floor metres (x, z) -> floor normalized (0..1, 0..1) as seen in the floor image (0,0 = top-left = left corner at the wall).</summary>
        public Vector2 FloorToFloorNormalized(Vector2 floor)
        {
            return new Vector2(floor.x / floorWidth + 0.5f, 0.5f - floor.y / floorDepth);
        }

        public Vector2 FloorNormalizedToFloor(Vector2 n)
        {
            return new Vector2((n.x - 0.5f) * floorWidth, (0.5f - n.y) * floorDepth);
        }

        public Vector3 FloorToWorld(Vector2 floor, float height = 0f) => new Vector3(floor.x, height, floor.y);
        public Vector2 WorldToFloor(Vector3 world) => new Vector2(world.x, world.z);

        public bool IsOnFloor(Vector2 floor) => FloorRect.Contains(floor);

        // ---------------------------------------------------------------- wall

        /// <summary>Wall normalized (u 0..1 left->right, v 0..1 top->bottom) -> world position on the wall surface.</summary>
        public Vector3 WallNormalizedToWorld(Vector2 n, float depth = 0f)
        {
            return new Vector3((n.x - 0.5f) * wallWidth, (1f - n.y) * wallHeight, WallZ + depth);
        }

        public Vector2 WorldToWallNormalized(Vector3 world)
        {
            return new Vector2(world.x / wallWidth + 0.5f, 1f - world.y / wallHeight);
        }

        /// <summary>
        /// "Wall above the person": the wall point straight in front of a floor position, at the given height in metres.
        /// Useful for mirroring floor activity onto the wall.
        /// </summary>
        public Vector3 FloorToWallAbove(Vector2 floor, float heightMeters, float depth = 0f)
        {
            float x = floor.x / floorWidth * wallWidth;
            return new Vector3(x, Mathf.Clamp(heightMeters, 0f, wallHeight), WallZ + depth);
        }

        /// <summary>
        /// "Unfolded" mapping: imagine the floor folded up into the wall. Distance from the wall becomes height.
        /// A person at the wall edge maps to the bottom of the wall, a person at the far edge maps to the top.
        /// </summary>
        public Vector3 FloorToWallUnfolded(Vector2 floor, float depth = 0f)
        {
            float distanceFromWall = WallZ - floor.y;           // 0 .. floorDepth
            float h = distanceFromWall / floorDepth * wallHeight;
            return FloorToWallAbove(floor, h, depth);
        }

        // ---------------------------------------------------------------- pixels

        /// <summary>Floor metres -> pixel coordinates in a floor image of the given size (origin top-left, like TUIO and most image tools).</summary>
        public Vector2 FloorToPixel(Vector2 floor, Vector2Int imageSize)
        {
            Vector2 n = FloorToFloorNormalized(floor);
            return new Vector2(n.x * imageSize.x, n.y * imageSize.y);
        }

        public float MetersPerPixel(int imageWidth) => floorWidth / Mathf.Max(1, imageWidth);
    }
}
