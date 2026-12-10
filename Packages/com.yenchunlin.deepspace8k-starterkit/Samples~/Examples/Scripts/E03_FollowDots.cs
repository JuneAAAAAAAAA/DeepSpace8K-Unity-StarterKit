// Deep Space 8K Unity Starter Kit — Example 03: Follow Dots
//
// WHAT YOU SEE
//   Floor: a ring with a number follows each person. "2 arrives" / "1 leaves" appears for about 2 seconds
//          next to the ring, then fades. Only the two newest messages are shown, so the floor stays calm.
//   Wall:  how many people are on the floor right now.
//
// WHAT YOU LEARN
//   The basic tracking loop that almost every piece uses:
//     1. OnEntered  - runs once when a person appears       -> create the ring
//     2. Update     - runs every frame (about 60 x a second) -> move each ring to its person
//     3. OnExited   - runs once when a person disappears    -> remove the ring
//   OnEntered and OnExited are "events": the kit calls them for you at the right moment.
//   Every appearance gets a NEW number. If person 1 leaves and comes back, they are person 3:
//   the tracking cannot recognise people. Design your piece so that this does not matter.
//
// TRY CHANGING
//   * Inspector, "Parameters": drag "Ring Radius" to 1 m while playing, and pick a "Ring Colour"
//     (picking a colour unticks "Use Each Persons Colour" for you, so you see it at once).
//   * In OnEntered(), change  p.Number + " arrives"  to your own greeting, e.g. "hello " + p.Number.
//   * In Update(), change  Vector3.up * 0.03f  to  Vector3.forward * 1f : the ring now floats 1 m in front
//     of each person (towards the wall).
//
// CHALLENGE
//   Make the big number on the wall turn red when more than 3 people are on the floor.
//   Hint: in Update(), after  countText.text = ... , set  countText.color = shownCount > 3 ? Color.red : Color.white;

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/03 Follow Dots")]
    public class E03_FollowDots : MonoBehaviour
    {
        [Header("Parameters")]
        [Tooltip("Ring radius in metres. A person standing takes about 0.25 m.")]
        [Range(0.1f, 1.5f)] public float ringRadius = PersonTags.RingRadius;
        [Tooltip("Ticked: each ring has the person's colour. Unticked: all rings use Ring Colour (picking one unticks this).")]
        public bool useEachPersonsColour = true;
        [Tooltip("Colour of all rings. Picking a colour here unticks \"Use Each Persons Colour\".")]
        public Color ringColour = Color.white;
        [Tooltip("How long \"2 arrives\" / \"1 leaves\" stays on the floor, in seconds.")]
        [Range(0.5f, 10f)] public float messageSeconds = 2f; // short: with many people, longer messages fill the floor with words

        /// <summary>One ring per person, looked up by the person's id.</summary>
        readonly Dictionary<int, Transform> rings = new Dictionary<int, Transform>();
        TextMesh countText; // the big number on the wall
        int shownCount = -1; // the number currently written there
        readonly List<TextMesh> messages = new List<TextMesh>(); // the "arrives" / "leaves" texts that are on the floor right now
        const int MaxMessages = 2;                               // at most this many on the floor; a new one removes the oldest
        string lastEvent = "nobody yet";                         // the newest of them, for the Unity Editor's text panel
        Color ringColourBefore;                                  // Ring Colour as it was at the last Inspector change
        bool ringColourKnown;

        /// <summary>
        /// Unity calls this in the Editor whenever a value is changed in the Inspector (also while playing).
        /// Picking a Ring Colour would do nothing while "Use Each Persons Colour" is ticked, so it is unticked for you.
        /// </summary>
        void OnValidate()
        {
            if (ringColourKnown && ringColour != ringColourBefore) useEachPersonsColour = false;
            ringColourBefore = ringColour;
            ringColourKnown = true;
        }

        void Start()
        {
            ExampleSetup.Apply("03 · One ring per person: arrive = create, move = update, leave = remove.",
                KitPalette.WallBase, KitPalette.FloorBase);
            ExampleCaption.Show(transform, "03 · Follow Dots",
                "A numbered ring follows every person.",
                "Press E: two people come and go.");

            // wall: a big number in the middle, and what it means below it (positions in metres: x from the centre, y above the floor)
            countText = KitDraw.Label(transform, "Count", "0", KitType.Giant, KitPalette.Text, Surface.Wall);
            countText.transform.position = KitDraw.OnSurface(Surface.Wall, 0f, 3.7f);
            TextMesh countCaption = KitDraw.Label(transform, "Count caption", "people now", ExampleCaption.TextSize, KitPalette.TextDim, Surface.Wall);
            countCaption.transform.position = KitDraw.OnSurface(Surface.Wall, 0f, 2.1f);

            // Subscribe to the tracking events (and catch up with anyone already on the floor).
            if (DeepSpace.MissingRig(this)) return; // no rig in this scene: one warning, no errors
            DeepSpace.Tracking.ParticipantEntered += OnEntered;
            DeepSpace.Tracking.ParticipantExited += OnExited;
            foreach (Participant p in DeepSpace.Participants) OnEntered(p);
        }

        void OnDestroy()
        {
            KitHintBar.SetLive("");
            if (DeepSpace.Tracking == null) return;
            DeepSpace.Tracking.ParticipantEntered -= OnEntered;
            DeepSpace.Tracking.ParticipantExited -= OnExited;
        }

        // ---- 1. someone arrived: create their ring
        void OnEntered(Participant p)
        {
            // a ring of the standard size; Update() resizes it to ringRadius every frame
            rings[p.Id] = PersonTags.Marker(transform, p, Surface.Floor);
            ShowMessage(p.Number + " arrives", p.WorldPosition + Vector3.forward * (ringRadius + 0.35f)); // just beyond the ring, on the wall side (+Z)
        }

        // ---- 2. every frame: move each ring to its person
        void Update()
        {
            foreach (Participant p in DeepSpace.Participants)
                if (rings.TryGetValue(p.Id, out Transform ring))
                {
                    ring.position = p.WorldPosition + Vector3.up * 0.03f; // 3 cm above the floor
                    // "Parameters" values, applied every frame so Inspector edits show at once
                    PersonTags.SetRadius(ring, ringRadius);
                    PersonTags.SetColor(ring, useEachPersonsColour ? p.Color : ringColour);
                }

            // wall: rewrite the number only when it changes
            if (DeepSpace.Participants.Count != shownCount)
            {
                shownCount = DeepSpace.Participants.Count;
                countText.text = shownCount.ToString();
            }
            // Unity Editor: the same facts in the text panel beside the picture, in a size you can read on a laptop
            KitHintBar.SetLive($"People now: {shownCount}\nLast: {lastEvent}");
        }

        // ---- 3. someone left: remove their ring
        void OnExited(Participant p)
        {
            if (rings.TryGetValue(p.Id, out Transform ring))
            {
                Destroy(ring.gameObject);
                rings.Remove(p.Id);
            }
            ShowMessage(p.Number + " leaves", p.WorldPosition + Vector3.forward * (ringRadius + 0.35f)); // next to where the ring was, like "arrives"
        }

        /// <summary>
        /// Writes a short text on the floor at a world position; it fades away after messageSeconds.
        /// Only the <see cref="MaxMessages"/> newest messages stay: a new one removes the oldest at once.
        /// If another message is still there, the new one is written one line further towards the middle of the floor,
        /// so two texts never lie on top of each other (people often arrive and leave at the same place).
        /// </summary>
        void ShowMessage(string text, Vector3 position)
        {
            lastEvent = text;
            // keep the whole text on the floor when it happens at the very edge (people usually arrive and leave there)
            DeepSpaceMapping m = DeepSpace.Mapping;
            position.x = Mathf.Clamp(position.x, -m.floorWidth * 0.5f + 0.9f, m.floorWidth * 0.5f - 0.9f);
            position.z = Mathf.Clamp(position.z, -m.floorDepth * 0.5f + 0.9f, m.floorDepth * 0.5f - 0.3f);

            const float lineStep = 0.45f;   // metres from one message line to the next
            const float sameColumn = 1.5f;  // messages closer than this left-right could run into each other
            float direction = position.z > 0f ? -1f : 1f; // step towards the middle of the floor: there is always room
            messages.RemoveAll(old => old == null);       // messages that have faded away are destroyed
            while (messages.Count >= MaxMessages)          // keep only the newest ones
            {
                Destroy(messages[0].gameObject);
                messages.RemoveAt(0);
            }
            for (int tries = 0; tries < 12; tries++)
            {
                bool free = true;
                foreach (TextMesh other in messages)
                {
                    Vector3 apart = other.transform.position - position;
                    if (Mathf.Abs(apart.x) < sameColumn && Mathf.Abs(apart.z) < lineStep * 0.9f) { free = false; break; }
                }
                if (free) break;
                position.z += direction * lineStep;
            }

            TextMesh message = KitDraw.Label(transform, text, text, ExampleCaption.TextSize, KitPalette.Text, Surface.Floor);
            message.transform.position = position + Vector3.up * 0.04f;
            messages.Add(message);
            FadeOut.After(message.gameObject, messageSeconds);
        }
    }
}
