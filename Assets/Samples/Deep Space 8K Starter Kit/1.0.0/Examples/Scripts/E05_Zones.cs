// Deep Space 8K Unity Starter Kit — Example 05: Zones
//
// WHAT YOU SEE
//   Floor: four circular zones, A to D. A zone brightens while people are inside.
//   Wall:  one circle per zone, straight above it. It lights up while its zone is occupied,
//          and the line below it says how many people are inside.
//
// WHAT YOU LEARN
//   Make areas of the floor react: "is anybody standing here?" and "how many?", with an event at the
//   moment a zone becomes occupied or empty. This is the basis of most triggers (start a sound, change
//   the scene …). "Inside" means: the distance from the person to the zone's centre is smaller
//   than the zone's radius.
//
// TRY CHANGING
//   * Inspector, "Parameters": open "Zones", change a zone's Center (metres: x = right, y = towards the wall)
//     and Radius while playing. Pick another "Light Colour".
//   * Set "Exit Margin" to 0 and stand on the edge of a zone: it flickers on and off. That is why it exists
//     (a zone is a bit bigger for leaving than for entering).
//   * In Start(), the line  onZoneOccupied.AddListener(...)  only writes to the Console. Replace the Debug.Log
//     with your own reaction. (Or, without code: add a reaction to "On Zone Occupied" in the Inspector.)
//
// CHALLENGE
//   Add a fifth zone "E" in the middle of the floor (Center 0, 0; Radius 1). Then make the wall show a
//   word when ALL zones are occupied at the same time.
//   Hint: in Update(), count how many zones are  occupied  (inside the loop), and compare the count with zones.Count
//   after the loop. Show the word with a KitDraw.Label on the wall (see example 03 for a wall label).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/05 Zones")]
    public class E05_Zones : MonoBehaviour
    {
        /// <summary>One zone, as you see it in the Inspector: a name, a centre and a radius.</summary>
        [System.Serializable]
        public class Zone
        {
            public string name = "Zone";
            [Tooltip("Centre on the floor in metres (x = right, y = towards the wall).")]
            public Vector2 center;
            [Tooltip("Radius in metres.")]
            [Min(0.2f)] public float radius = 1.5f;
        }

        /// <summary>
        /// What the script keeps for one zone while playing: who is inside, and the shapes that show it.
        /// (Kept apart from Zone, so that editing the zones in the Inspector never loses these.)
        /// </summary>
        class ZoneView
        {
            public readonly HashSet<int> inside = new HashSet<int>(); // ids of the people inside
            public float glow;                                        // 0 = empty … 1 = occupied (eased)
            public int shownCount = -1;                               // the count currently written on the wall
            public GameObject root;                                   // parent of all the zone's shapes
            public MeshRenderer floorFill, floorOutline, wallLight, wallRing;
            public TextMesh floorName, wallName, wallCount;
        }

        [System.Serializable] public class ZoneEvent : UnityEvent<string> { }

        [Header("Parameters")]
        [Tooltip("Each zone: a name, a Center in floor metres (x = right of the middle, y = towards the wall) and a Radius in metres. Editable while playing.")]
        public List<Zone> zones = new List<Zone>
        {
            new Zone { name = "A", center = new Vector2(-5.4f, 1.4f), radius = 1.5f },
            new Zone { name = "B", center = new Vector2(-1.8f, -1.2f), radius = 1.5f },
            new Zone { name = "C", center = new Vector2(1.8f, 1.4f), radius = 1.5f },
            new Zone { name = "D", center = new Vector2(5.4f, -1.2f), radius = 1.5f },
        };
        [Tooltip("Colour of the light of an occupied zone, on the floor (faint) and on the wall (full).")]
        public Color lightColour = KitPalette.Text;
        [Tooltip("Extra metres added to the radius when deciding that someone has LEFT a zone (avoids flicker at the edge).")]
        [Range(0f, 1f)] public float exitMargin = 0.25f;
        [Tooltip("How fast the light follows the occupancy: 1 = it takes 1 second to fade in or out, 4 = a quarter of a second.")]
        [Range(0.5f, 20f)] public float fadeSpeed = 4f;

        [Header("Events (call other scripts without code)")]
        [Tooltip("Called with the zone name when the first person enters it.")]
        public ZoneEvent onZoneOccupied = new ZoneEvent();
        [Tooltip("Called with the zone name when the last person leaves it.")]
        public ZoneEvent onZoneEmptied = new ZoneEvent();

        readonly List<ZoneView> views = new List<ZoneView>();   // views[i] belongs to zones[i]
        readonly HashSet<int> stillInside = new HashSet<int>(); // working list, reused every frame

        const float WallLightRadius = 0.9f, WallLightHeight = 3.6f; // metres

        void Start()
        {
            ExampleSetup.Apply("05 · Floor zones: who is inside. Events when a zone becomes occupied or empty.",
                KitPalette.WallBase, KitPalette.FloorBase);
            ExampleCaption.Show(transform, "05 · Zones",
                "Each zone lights its circle on the wall.",
                "Hold the mouse inside zone A.");
            PersonTags.Create(transform); // the ring and number at everybody's feet

            // What the events are for: here they only write a line in the Console.
            onZoneOccupied.AddListener(zoneName => Debug.Log($"[Example 05] zone {zoneName} is now occupied"));
            onZoneEmptied.AddListener(zoneName => Debug.Log($"[Example 05] zone {zoneName} is now empty"));
        }

        void Update()
        {
            for (int i = 0; i < zones.Count; i++)
            {
                Zone z = zones[i];
                if (i >= views.Count) views.Add(CreateView(z)); // the first frame, or a zone added in the Inspector
                ZoneView v = views[i];
                v.root.SetActive(true);
                bool wasOccupied = v.inside.Count > 0;

                // WHO IS INSIDE? A person enters at the radius and leaves at radius + exitMargin.
                // (The set is rebuilt from the people who are on the floor now, so people who left the floor drop out by themselves.)
                stillInside.Clear();
                foreach (Participant p in DeepSpace.Participants)
                {
                    float distance = Vector2.Distance(p.FloorPosition, z.center);
                    float limit = v.inside.Contains(p.Id) ? z.radius + exitMargin : z.radius;
                    if (distance <= limit) stillInside.Add(p.Id);
                }
                v.inside.Clear();
                v.inside.UnionWith(stillInside);

                // EVENTS: only at the moment the state changes
                bool occupied = v.inside.Count > 0;
                if (occupied && !wasOccupied) onZoneOccupied.Invoke(z.name);
                if (!occupied && wasOccupied) onZoneEmptied.Invoke(z.name);

                UpdateView(z, v, occupied);
            }
            // zones removed in the Inspector: hide their shapes
            for (int i = zones.Count; i < views.Count; i++) views[i].root.SetActive(false);
        }

        /// <summary>Creates the shapes and texts of one zone. Their positions, sizes and colours are set every frame in UpdateView.</summary>
        ZoneView CreateView(Zone z)
        {
            var v = new ZoneView { root = new GameObject($"Zone {z.name}") };
            Transform root = v.root.transform;
            root.SetParent(transform, false);

            // floor: a faint filled circle, its outline, and the name in the middle
            v.floorFill = KitDraw.Disc(root, "fill", 1f, Color.clear, Surface.Floor, 96);
            v.floorOutline = KitDraw.Ring(root, "outline", 1f, 0.02f, KitPalette.Text, Surface.Floor, 128);
            v.floorName = KitDraw.Label(root, "name", z.name, KitType.Heading, KitPalette.TextDim, Surface.Floor);

            // wall: a circle straight above the zone that fills with light, the name inside, the count below
            v.wallLight = KitDraw.Disc(root, "wall light", WallLightRadius, Color.clear, Surface.Wall, 96);
            v.wallRing = KitDraw.Ring(root, "wall ring", WallLightRadius, 0.025f, KitPalette.Text, Surface.Wall, 128);
            v.wallName = KitDraw.Label(root, "wall name", z.name, KitType.Title, KitPalette.Text, Surface.Wall);
            v.wallCount = KitDraw.Label(root, "wall count", "", ExampleCaption.TextSize, KitPalette.TextDim, Surface.Wall);
            return v;
        }

        /// <summary>Light and texts of one zone. Position, size and colour are applied every frame, so Inspector edits show at once.</summary>
        void UpdateView(Zone z, ZoneView v, bool occupied)
        {
            v.glow = Mathf.MoveTowards(v.glow, occupied ? 1f : 0f, fadeSpeed * Time.deltaTime);

            // floor: circle and outline at the zone's centre, sized by its radius (a KitDraw disc's scale = its diameter)
            Vector3 centre = KitDraw.OnSurface(Surface.Floor, z.center.x, z.center.y);
            Vector3 size = new Vector3(z.radius * 2f, z.radius * 2f, 1f);
            v.floorFill.transform.position = centre;
            v.floorFill.transform.localScale = size;
            v.floorOutline.transform.position = centre;
            v.floorOutline.transform.localScale = size;
            v.floorName.transform.position = centre + Vector3.forward * (z.radius * 0.55f); // in the upper part: the middle is where people stand

            // wall: straight above the zone's centre, WallLightHeight metres up
            Vector3 onWall = DeepSpace.Mapping.FloorToWallAbove(z.center, WallLightHeight);
            v.wallLight.transform.position = onWall;
            v.wallRing.transform.position = onWall;
            v.wallName.transform.position = onWall + KitDraw.Lift(Surface.Wall, 10f);
            v.wallCount.transform.position = onWall + Vector3.down * (WallLightRadius + 0.5f);
            if (v.floorName.text != z.name) v.floorName.text = v.wallName.text = z.name; // renamed in the Inspector

            // floor: a soft glow when occupied. wall: fully lit, and the name turns dark on the bright circle.
            KitDraw.SetColor(v.floorFill, KitPalette.WithAlpha(lightColour, 0.16f * v.glow));
            KitDraw.SetColor(v.wallLight, KitPalette.WithAlpha(lightColour, v.glow));
            v.floorName.color = Color.Lerp(KitPalette.TextDim, KitPalette.Text, v.glow);
            v.wallName.color = Color.Lerp(KitPalette.Text, KitPalette.Ink, v.glow);

            // the count is rewritten only when it changes
            if (v.shownCount == v.inside.Count) return;
            v.shownCount = v.inside.Count;
            v.wallCount.text = v.shownCount == 0 ? "empty" : v.shownCount == 1 ? "1 person" : v.shownCount + " people";
        }
    }
}
