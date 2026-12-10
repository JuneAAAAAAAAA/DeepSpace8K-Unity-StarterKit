// Deep Space 8K Unity Starter Kit — Empty Project
//
// WHAT YOU SEE
//   Floor: a ring with a number under each person.
//   Wall:  a round light on the wall straight in front of each person.
//
// THE THREE MOMENTS OF AN INTERACTIVE PIECE
//     someone ARRIVES  -> OnParticipantEntered() runs once  -> make their things
//     someone MOVES    -> Update() runs every frame          -> move their things  (about 60 times per second)
//     someone LEAVES   -> OnParticipantExited() runs once   -> remove their things
//
// CHANGE IN THE INSPECTOR (no code)
//   * Press Play. "Content" is selected, so the Inspector shows "Parameters". Pick a "Ring Colour" or a
//     "Wall Light Colour" ("Use Each Persons Colour" unticks itself). Unity discards changes made during Play.
//   * "Show The Example Text On The Wall" hides the three lines of text on the wall.
//   * "Ring Radius", "Wall Light Radius" and "Wall Light Height" are in metres.
//   * To keep values: stop Play, make a copy (Deep Space Kit > New Project… or Duplicate This Example…; the copy
//     opens by itself), click "Content", change the values, Ctrl+S. People appear only while Play is on.
// CHANGE IN CODE
//   * In OnParticipantEntered(), replace KitDraw.Disc(...) with KitDraw.Ring(transform, $"Wall light {p.Number}", 1f, 0.1f, p.Color, Surface.Wall)
//     to get a hollow light.
//   * In Update(), add  + Vector3.up * p.Speed  to the wall light's position: walking fast lifts it.
//   * Challenge: let the wall light grow with the time a person has been on the floor (p.Age, seconds):
//     in Update(), use  wallLightRadius + p.Age * 0.05f  instead of wallLightRadius.
//
// Deep Space Kit > New Project… copies this scene and script into Assets/Projects/: edit the copy, not this file.
//
// WHERE THINGS ARE
//   DeepSpace.Participants            everyone on the floor
//   p.WorldPosition                   where they stand, Unity world space, metres (y = 0)
//   p.FloorPosition                   the same as (x, z) metres: x = right, y = towards the wall
//   p.Speed, p.Velocity, p.Direction  movement (m/s, unit vector)
//   p.Color, p.Number                 identity
//   DeepSpace.Mapping                 conversions, e.g. Mapping.FloorToWallUnfolded(p.FloorPosition)
//   Floor things lie at y = 0 … 0.1 (the floor camera sees up to 0.2 m), wall things stand at z = 4.5. The KitDraw helpers
//   (Disc, Ring, Rect, Line, Label) put their objects on the right surface and layer for you.
//   More: docs/RECIPES.md (snippets).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/Empty Project")]
    public class MyFirstInteraction : MonoBehaviour
    {
        [Header("Parameters")]
        [Tooltip("Ticked: each person has their own colour. Unticked: Ring Colour and Wall Light Colour below (picking one unticks this).")]
        public bool useEachPersonsColour = true;
        // (FormerlySerializedAs: this value was called "markColour" before; scenes saved with the old name keep their value)
        [Tooltip("Colour of the ring under each person. Picking a colour here unticks \"Use Each Persons Colour\".")]
        [FormerlySerializedAs("markColour")] public Color ringColour = Color.white;
        [Tooltip("Size of the ring under each person: its radius in metres. A standing person takes about 0.25 m.")]
        [FormerlySerializedAs("markRadius")] [Range(0.1f, 2f)] public float ringRadius = PersonTags.RingRadius;
        [Tooltip("Colour of each person's light on the wall. Picking a colour here unticks \"Use Each Persons Colour\".")]
        public Color wallLightColour = Color.white;
        [Tooltip("Size of the light on the wall: its radius in metres.")]
        [Range(0.05f, 3f)] public float wallLightRadius = 0.6f; // big enough to be seen at the first look
        [Tooltip("Height of each person's light on the wall, in metres above the floor edge.")]
        [Range(0.5f, 8.5f)] public float wallLightHeight = 3f;
        [Tooltip("The three lines of example text on the wall (title, what happens, what to do). Exhibition builds (\"noCursor\": 1) never show them.")]
        public bool showTheExampleTextOnTheWall = true;
        // (A) add your own settings here, below the public ones above

        // what we created for each person, looked up by the person's id
        readonly Dictionary<int, Transform> floorObjects = new Dictionary<int, Transform>();
        readonly Dictionary<int, MeshRenderer> wallObjects = new Dictionary<int, MeshRenderer>();
        Transform caption; // the three lines of example text on the wall
        Color ringColourBefore, wallLightColourBefore; // the two colours as they were at the last Inspector change
        bool coloursKnown;

        /// <summary>
        /// Unity calls this in the Editor whenever a value is changed in the Inspector (also while playing).
        /// Picking a Ring Colour or a Wall Light Colour would do nothing while "Use Each Persons Colour" is ticked,
        /// so it is unticked for you: a colour you pick always shows.
        /// </summary>
        void OnValidate()
        {
            if (coloursKnown && (ringColour != ringColourBefore || wallLightColour != wallLightColourBefore)) useEachPersonsColour = false;
            ringColourBefore = ringColour;
            wallLightColourBefore = wallLightColour;
            coloursKnown = true;
        }

        void Start()
        {
            // The three lines on the wall. Delete this call in your own piece.
            // (If the room guides, key G, are shown from the start, the text moves 0.9 m down.)
            var guides = FindFirstObjectByType<RoomGuides>();
            caption = ExampleCaption.Show(transform, "Empty Project",
                "A ring and a wall light for each person.",
                "Change the colours under \"Parameters\".",
                lowerBy: guides != null && guides.visibleAtStart ? 0.9f : 0f,
                tryInEditor: "In the Inspector (right), change the colours under Parameters.");

            // (B) add Start lines here
            // Additional Start lines go ABOVE this line, so everything exists before people already on the floor are handled.
            if (DeepSpace.MissingRig(this)) return; // no rig in this scene: one warning, no errors
            DeepSpace.Tracking.ParticipantEntered += OnParticipantEntered;
            DeepSpace.Tracking.ParticipantExited += OnParticipantExited;
            // people who are already on the floor when the scene starts get their things too
            // (the "entered" event only happens for people who arrive later; the same line is in example 03)
            foreach (Participant p in DeepSpace.Participants) OnParticipantEntered(p);
        }

        void OnDestroy()
        {
            if (DeepSpace.Tracking == null) return;
            DeepSpace.Tracking.ParticipantEntered -= OnParticipantEntered;
            DeepSpace.Tracking.ParticipantExited -= OnParticipantExited;
        }

        // ---- 1. someone arrived: make their things
        void OnParticipantEntered(Participant p)
        {
            // (C) TODO 1: what appears when someone steps onto the floor?
            floorObjects[p.Id] = PersonTags.Marker(transform, p);
            // a disc of 1 m radius; Update() sizes it to wallLightRadius every frame
            wallObjects[p.Id] = KitDraw.Disc(transform, $"Wall light {p.Number}", 1f, p.Color, Surface.Wall);
        }

        // ---- 2. every frame: move (and restyle) their things
        void Update()
        {
            ExampleCaption.SetVisible(caption, showTheExampleTextOnTheWall);

            foreach (Participant p in DeepSpace.Participants)
            {
                // (D) TODO 2: what happens while they move?
                Color ringColor = useEachPersonsColour ? p.Color : ringColour;
                Color lightColor = useEachPersonsColour ? p.Color : wallLightColour;

                if (floorObjects.TryGetValue(p.Id, out Transform onFloor))
                {
                    onFloor.position = p.WorldPosition + Vector3.up * 0.02f;   // 2 cm above the floor
                    // the "Parameters" values are applied every frame, so Inspector edits show at once
                    PersonTags.SetRadius(onFloor, ringRadius);
                    PersonTags.SetColor(onFloor, ringColor);
                }
                if (wallObjects.TryGetValue(p.Id, out MeshRenderer onWall))
                {
                    onWall.transform.position = DeepSpace.Mapping.FloorToWallAbove(p.FloorPosition, wallLightHeight);
                    float diameter = wallLightRadius * 2f;                     // a KitDraw disc's scale is its diameter in metres
                    onWall.transform.localScale = new Vector3(diameter, diameter, 1f);
                    KitDraw.SetColor(onWall, lightColor);
                }
            }
            // (E) after the loop: runs once per frame
        }

        // ---- 3. someone left: remove their things
        void OnParticipantExited(Participant p)
        {
            // (F) TODO 3: what happens when they leave? (Here: their things are removed.)
            if (floorObjects.TryGetValue(p.Id, out Transform onFloor)) Destroy(onFloor.gameObject);
            if (wallObjects.TryGetValue(p.Id, out MeshRenderer onWall)) Destroy(onWall.gameObject);
            floorObjects.Remove(p.Id);
            wallObjects.Remove(p.Id);
        }
    }
}
