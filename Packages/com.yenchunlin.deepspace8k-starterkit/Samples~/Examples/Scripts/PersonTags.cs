// Deep Space 8K Unity Starter Kit — Examples
// THE PERSON MARKER of the kit: a thin ring in the person's colour with the person's number inside.
// Every example uses this one marker, so a person looks the same everywhere.
//
//     PersonTags.Create(transform);                       // markers for everybody on the floor, kept up to date
//     Transform ring = PersonTags.Marker(transform, p);   // one marker, which you move yourself (example 03 does this)
//
// The number sits INSIDE the ring, and markers of people who stand very close stack like coins
// (the newer person on top), so numbers stay readable in a crowd.
// They are also drawn in an exhibition build, unless the settings file says "showPersonTags": 0
// (the box "Show the numbered rings under people" in Build for the Venue).

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    public class PersonTags : MonoBehaviour
    {
        /// <summary>Standard ring radius in metres (a standing person takes about 0.25 m).</summary>
        public const float RingRadius = 0.3f;
        /// <summary>Standard height of the number in metres.</summary>
        public const float NumberHeight = ExampleCaption.TextSize;
        const float RingThickness = 0.035f; // metres
        // Markers are drawn AFTER the other flat shapes of an example (zone fills, trails, sparks ...),
        // whatever their height above the floor: Unity draws transparent things with a higher sortingOrder later.
        const int MarkerSortingOrder = 100;

        float ringRadius, letterHeight, reachRadius;
        bool backing = true; // false = outline only, no background-coloured disc inside the ring (see Marker)
        readonly Dictionary<int, GameObject> tags = new Dictionary<int, GameObject>();

        /// <summary>
        /// Builds one marker for person <paramref name="p"/> at the person's position: a ring of
        /// <paramref name="ringRadius"/> metres in the person's colour and the number in white, lying on the
        /// floor (or standing on the wall). It does not move by itself: set its position, or use Create.
        /// With ringRadius 0 only the number is drawn, in the person's colour.
        /// <paramref name="backing"/> = a disc in the background colour inside the ring, which hides whatever is below the
        /// marker. Pass false where the ground is not the plain background (example 11: a lit 3D ground), so the
        /// marker stays an outline ring.
        /// </summary>
        public static Transform Marker(Transform parent, Participant p, Surface surface = Surface.Floor,
            float ringRadius = RingRadius, float letterHeight = NumberHeight, bool backing = true)
        {
            Transform root = new GameObject($"Person {p.Number}").transform;
            root.SetParent(parent, false);
            root.position = p.WorldPosition;
            // People who stand very close: their markers stack like coins, the newer person on top (3 mm per number),
            // so two numbers are never drawn into each other.
            int stackStep = p.Number % 40;
            Vector3 stack = KitDraw.Lift(surface, stackStep * 3f);
            int order = MarkerSortingOrder + stackStep * 3; // backing, ring (+1) and number (+2) of one person stay together
            if (ringRadius > 0f)
            {
                // a disc in the background colour hides whatever is below the marker; the ring sits 1 mm in front of it
                if (backing)
                {
                    MeshRenderer disc = KitDraw.Disc(root, "backing", ringRadius, BackgroundColor(surface), surface);
                    disc.transform.localPosition = stack;
                    disc.sortingOrder = order;
                }
                MeshRenderer ring = KitDraw.Ring(root, "ring", ringRadius, RingThickness, p.Color, surface);
                ring.transform.localPosition = stack + KitDraw.Lift(surface, 1f);
                ring.sortingOrder = order + 1;
            }
            Color numberColor = ringRadius > 0f ? KitPalette.Text : p.Color;
            TextMesh number = KitDraw.Label(root, "number", p.Number.ToString(), letterHeight, numberColor, surface);
            number.transform.localPosition = stack + KitDraw.Lift(surface, 2f); // 2 mm in front of the ring
            number.GetComponent<MeshRenderer>().sortingOrder = order + 2;         // the number is drawn last: always readable
            // "showPersonTags": 0 in the settings file: the marker exists (your code can still move it) but is not drawn
            if (!Shown) root.gameObject.SetActive(false);
            return root;
        }

        /// <summary>
        /// False when the settings file says "showPersonTags": 0 (the venue build's box "Show the numbered
        /// rings under people" unticked): then no marker is drawn, neither by Create nor by Marker.
        /// </summary>
        public static bool Shown => DeepSpace.Rig == null || DeepSpace.Rig.Settings.showPersonTags != 0;

        /// <summary>
        /// Changes the colour of a marker made by <see cref="Marker"/>: the ring (or the number, for a marker
        /// without a ring). Cheap enough to call every frame, e.g. to apply an Inspector colour while playing.
        /// </summary>
        public static void SetColor(Transform marker, Color color)
        {
            if (marker == null) return;
            Transform ring = marker.Find("ring");
            if (ring != null) KitDraw.SetColor(ring.GetComponent<MeshRenderer>(), color);
            else
            {
                Transform number = marker.Find("number");
                if (number != null) number.GetComponent<TextMesh>().color = color;
            }
        }

        /// <summary>
        /// Resizes a marker made by <see cref="Marker"/> with the standard <see cref="RingRadius"/>, so that its ring
        /// has <paramref name="ringRadius"/> metres. The number keeps its size (it stays readable). Call it every frame
        /// to follow an Inspector value while playing. <paramref name="surface"/> must be the surface the marker was made for.
        /// </summary>
        public static void SetRadius(Transform marker, float ringRadius, Surface surface = Surface.Floor)
        {
            if (marker == null) return;
            float s = Mathf.Max(0.01f, ringRadius / RingRadius);
            // Scale only across the surface (floor: x and z, wall: x and y), so the few millimetres of "lift"
            // that keep the marker on top of other shapes stay the same.
            marker.localScale = surface == Surface.Floor ? new Vector3(s, 1f, s) : new Vector3(s, s, 1f);
            // Undo the scale on the number. Its own x and y lie across the surface on both floor and wall.
            Transform number = marker.Find("number");
            if (number != null) number.localScale = new Vector3(1f / s, 1f / s, 1f);
        }

        /// <summary>The background colour of the floor or the wall (what its camera clears to).</summary>
        static Color BackgroundColor(Surface surface)
        {
            if (DeepSpace.Rig == null) return KitPalette.Night;
            Camera camera = surface == Surface.Floor ? DeepSpace.Rig.FloorCamera : DeepSpace.Rig.WallCamera;
            return camera != null ? camera.backgroundColor : KitPalette.Night;
        }

        /// <summary>
        /// Adds markers for everybody on the floor and keeps them on their people. <paramref name="ringRadius"/> in metres
        /// (0 = only the number); <paramref name="letterHeight"/> = height of the number in metres;
        /// <paramref name="reachRadius"/> (metres, 0 = none) draws a second, faint circle, e.g. how far a person's influence reaches.
        /// <paramref name="backing"/> false = outline rings without the background-coloured disc inside (see Marker).
        /// </summary>
        public static PersonTags Create(Transform parent, float ringRadius = RingRadius, float letterHeight = NumberHeight,
            float reachRadius = 0f, bool backing = true)
        {
            var go = new GameObject("Person tags");
            go.transform.SetParent(parent, false);
            var tagsComponent = go.AddComponent<PersonTags>();
            tagsComponent.ringRadius = ringRadius;
            tagsComponent.letterHeight = letterHeight;
            tagsComponent.reachRadius = reachRadius;
            tagsComponent.backing = backing;
            return tagsComponent;
        }

        void Start()
        {
            if (DeepSpace.Tracking == null || !Shown) return; // "showPersonTags": 0 = no markers at all
            DeepSpace.Tracking.ParticipantEntered += OnEntered;
            DeepSpace.Tracking.ParticipantExited += OnExited;
            foreach (Participant p in DeepSpace.Participants) OnEntered(p); // people who are already there
        }

        void OnDestroy()
        {
            if (DeepSpace.Tracking == null) return;
            DeepSpace.Tracking.ParticipantEntered -= OnEntered;
            DeepSpace.Tracking.ParticipantExited -= OnExited;
        }

        void OnEntered(Participant p)
        {
            if (tags.ContainsKey(p.Id)) return;
            Transform root = Marker(transform, p, Surface.Floor, ringRadius, letterHeight, backing);
            if (reachRadius > 0f)
                KitDraw.Ring(root, "reach", reachRadius, 0.02f, KitPalette.WithAlpha(p.Color, 0.4f), Surface.Floor, 96);
            root.gameObject.AddComponent<FollowParticipant>().Init(p, 0.05f); // 5 cm above the floor = drawn on top of the example's own shapes
            tags[p.Id] = root.gameObject;
        }

        void OnExited(Participant p)
        {
            if (!tags.TryGetValue(p.Id, out GameObject root)) return;
            Destroy(root);
            tags.Remove(p.Id);
        }
    }
}
