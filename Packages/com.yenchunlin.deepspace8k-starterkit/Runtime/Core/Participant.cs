// Deep Space 8K Unity Starter Kit
// One tracked person on the floor, with every value already converted into useful units.

using UnityEngine;

namespace DeepSpaceKit
{
    public enum ParticipantSource
    {
        /// <summary>Real tracking data received over the network (TUIO/UDP), including the simulator's loopback mode.</summary>
        Tracking,
        /// <summary>Created by the built-in simulator (mouse, keyboard or scripted walkers).</summary>
        Simulator,
    }

    /// <summary>
    /// A person on the floor. Read these values in your own scripts — they are updated once per frame
    /// before your Update() runs. All distances are in metres, all times in seconds.
    /// </summary>
    public sealed class Participant
    {
        // ------------------------------------------------------------ identity

        /// <summary>
        /// Unique id while this person is tracked (the TUIO session id, 0 or more; simulated people have negative ids:
        /// -1, -2 …). A person who leaves and comes back gets a NEW id — trackers cannot recognise people.
        /// Use it as a dictionary key. To show a number to people, use <see cref="Number"/> (1, 2, 3 …).
        /// </summary>
        public int Id { get; internal set; }

        /// <summary>1 for the first person seen in this scene, 2 for the second... (counted by the scene's DeepSpaceTracking, so it starts again at 1 when a new scene is loaded). Handy for colours and names.</summary>
        public int Number { get; internal set; }

        public ParticipantSource Source { get; internal set; }

        /// <summary>A colour picked from the kit palette by <see cref="Number"/>, so each person keeps their colour.</summary>
        public Color Color { get; internal set; }

        // ------------------------------------------------------------ raw tracking values

        /// <summary>Raw TUIO position 0..1 exactly as received (x left->right, y 0 = wall edge, 1 = far edge). No calibration, no smoothing.</summary>
        public Vector2 TrackingPosition { get; internal set; }

        /// <summary>Velocity as reported by the tracker, in normalized units per second (often 0: not every tracker sends it).</summary>
        public Vector2 TrackingVelocity { get; internal set; }

        /// <summary>Acceleration as reported by the tracker (often 0).</summary>
        public float TrackingAcceleration { get; internal set; }

        // ------------------------------------------------------------ floor values (metres)

        /// <summary>Calibrated floor position in metres, NOT smoothed. x = right of centre, y = towards the wall from the centre.</summary>
        public Vector2 RawFloorPosition { get; internal set; }

        /// <summary>Calibrated and smoothed floor position in metres (x, z). Use this for most things.</summary>
        public Vector2 FloorPosition { get; internal set; }

        /// <summary>Smoothed position in Unity world space on the floor surface (y = 0). 1 unit = 1 metre.</summary>
        public Vector3 WorldPosition => new Vector3(FloorPosition.x, 0f, FloorPosition.y);

        /// <summary>Position in the floor image, 0..1 (0,0 = top-left = left corner at the wall).</summary>
        public Vector2 FloorNormalized { get; internal set; }

        /// <summary>Smoothed velocity on the floor in metres per second (x = right, y = towards the wall).</summary>
        public Vector2 Velocity { get; internal set; }

        /// <summary>Walking speed in metres per second. Standing still ~0-0.1, walking ~1-1.5, running 3+.</summary>
        public float Speed { get; internal set; }

        /// <summary>Last movement direction (unit vector on the floor). Kept when the person stops, so it never jumps to zero.</summary>
        public Vector2 Direction { get; internal set; } = Vector2.up;

        /// <summary>Heading in degrees: 0 = walking towards the wall, 90 = to the right, 180 = away from the wall, -90 = to the left.</summary>
        public float HeadingDegrees => Mathf.Atan2(Direction.x, Direction.y) * Mathf.Rad2Deg;

        /// <summary>Distance from the wall in metres (0 at the wall edge of the floor).</summary>
        public float DistanceToWall { get; internal set; }

        /// <summary>Total distance walked since entering, in metres.</summary>
        public float DistanceTravelled { get; internal set; }

        // ------------------------------------------------------------ time

        /// <summary>Time.time when this person entered.</summary>
        public float EnterTime { get; internal set; }

        /// <summary>Seconds since this person entered.</summary>
        public float Age => Time.time - EnterTime;

        /// <summary>Seconds since the tracker last sent data for this person (large values = data is stale).</summary>
        public float TimeSinceUpdate => Time.time - LastUpdateTime;

        public float LastUpdateTime { get; internal set; }

        /// <summary>False once the person has left. Scripts that keep a reference can check this.</summary>
        public bool IsActive { get; internal set; } = true;

        // ------------------------------------------------------------ helpers

        public float DistanceTo(Participant other) => Vector2.Distance(FloorPosition, other.FloorPosition);

        public float DistanceTo(Vector2 floorPoint) => Vector2.Distance(FloorPosition, floorPoint);

        public override string ToString() => $"Participant #{Number} (id {Id}) at ({FloorPosition.x:0.00} m, {FloorPosition.y:0.00} m), {Speed:0.00} m/s";
    }
}
