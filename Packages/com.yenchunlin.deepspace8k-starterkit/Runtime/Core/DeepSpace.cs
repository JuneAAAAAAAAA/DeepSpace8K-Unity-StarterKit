// Deep Space 8K Unity Starter Kit
// Short names for the things you need most often. Example:
//
//     foreach (Participant p in DeepSpace.Participants)
//         Debug.Log($"#{p.Number} is {p.DistanceToWall:0.0} m from the wall");
//
//     Vector3 onWall = DeepSpace.Mapping.WallNormalizedToWorld(new Vector2(0.5f, 0.5f)); // centre of the wall

using System.Collections.Generic;

namespace DeepSpaceKit
{
    public static class DeepSpace
    {
        static readonly List<Participant> Empty = new List<Participant>();

        /// <summary>The rig in the current scene (settings, cameras, displays), or null.</summary>
        public static DeepSpaceRig Rig => DeepSpaceRig.Instance;

        /// <summary>The tracking component in the current scene, or null.</summary>
        public static DeepSpaceTracking Tracking => DeepSpaceTracking.Instance;

        /// <summary>Everyone currently on the floor (never null).</summary>
        public static IReadOnlyList<Participant> Participants => Tracking != null ? Tracking.Participants : Empty;

        /// <summary>Room size and coordinate conversions (defaults if there is no rig).</summary>
        public static DeepSpaceMapping Mapping => Rig != null ? Rig.Mapping : DeepSpaceMapping.Default;

        /// <summary>The sentence in the Console when a script needs the Deep Space Rig and the scene has none.</summary>
        public const string NoRigWarning =
            "[DeepSpaceKit] Add the Deep Space Rig prefab to this scene (in the Project window: Packages › Deep Space 8K Starter Kit › Prefabs). " +
            "Without it nobody is tracked, so this script does nothing.";

        /// <summary>
        /// True if the scene has no Deep Space Rig (no tracking component), and then writes ONE clear warning
        /// to the Console instead of a NullReferenceException every frame. Use it at the start of Start():
        ///     if (DeepSpace.MissingRig(this)) return;
        /// </summary>
        public static bool MissingRig(UnityEngine.Object context)
        {
            if (Tracking != null) return false;
            UnityEngine.Debug.LogWarning(NoRigWarning + " (" + (context != null ? context.name : "?") + ")", context);
            return true;
        }
    }
}
