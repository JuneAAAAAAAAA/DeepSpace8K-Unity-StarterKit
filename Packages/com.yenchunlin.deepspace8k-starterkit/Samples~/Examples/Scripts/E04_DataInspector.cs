// Deep Space 8K Unity Starter Kit — Example 04: Data Inspector
//
// WHAT YOU SEE
//   Floor: the ring of each person, and an arrow for their velocity (longer = faster).
//   Wall:  one row of values per person.
//
// WHAT YOU LEARN
//   The most useful values the kit measures for each person, with their units. This is the list you
//   will pick from for your own piece:
//
//     on the wall        in code                   meaning
//     left / right       p.FloorPosition.x         metres from the floor centre; minus = left (shown as "m left")
//     from the wall      p.DistanceToWall          metres; 0 = at the wall, 9 = at the far edge
//     speed              p.Speed                   metres per second; walking is about 1 to 1.5
//     time here          p.Age                     seconds since the person arrived
//     walked             p.DistanceTravelled       metres walked since the person arrived
//
//   (There is more: p.Velocity, p.Direction, p.HeadingDegrees, p.Id … see Participant.cs.)
//   "Velocity" = speed AND direction together; the arrow shows both.
//
// TRY CHANGING
//   * Inspector, "Parameters": make "Arrow Meters Per Speed" 3 and walk: the arrows get long.
//     Set "Text Refresh Rate" to 60 to see why 10 is easier to read.
//   * In WriteTable(), change  {p.Speed:0.0} m/s  to  {p.Speed * 3.6f:0} km/h  (km/h instead of m/s).
//   * In Update(), replace  p.Speed * arrowMetersPerSpeed  with  p.Age * 0.2f : the arrow now grows the longer
//     you stay (0.2 m per second), instead of showing your speed.
//
// CHALLENGE
//   Add a seventh column "heading" that shows p.HeadingDegrees (0 = walking towards the wall, 90 = to the right).
//   Hint: add an entry to Headers and to ColumnRight (the wall is 16 m wide: x from -8 to +8), and one more
//   columnText line in WriteTable().

using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/04 Data Inspector")]
    public class E04_DataInspector : MonoBehaviour
    {
        [Header("Parameters")]
        [Tooltip("Arrow length per m/s of speed, in metres. 1 = an arrow 1 m long at walking speed 1 m/s.")]
        [Range(0.2f, 3f)] public float arrowMetersPerSpeed = 1f;
        [Tooltip("How often the numbers are rewritten, per second. 10 is easy to read; 60 flickers.")]
        [Range(1f, 60f)] public float textRefreshRate = 10f;
        [Tooltip("Most people listed on the wall (one row each); further people are left out.")]
        [Range(1, 8)] public int rowsShown = 8;

        const float TableTop = 4.6f;       // metres above the floor edge
        const float RowSpacing = 1.3f;    // line spacing of the table (1 = tight)

        // the table: one text object per column; each holds all rows, one line per person
        static readonly string[] Headers = { "person", "left / right", "from the wall", "speed", "time here", "walked" };
        static readonly float[] ColumnRight = { -5.9f, -3.1f, -0.6f, 1.5f, 3.9f, 6.2f }; // right edge of each column, metres from the wall centre
        readonly TextMesh[] columns = new TextMesh[Headers.Length];
        readonly StringBuilder[] columnText = new StringBuilder[Headers.Length];

        readonly Dictionary<int, ArrowShape> arrows = new Dictionary<int, ArrowShape>(); // one velocity arrow per person (by id)
        float nextTextTime;
        readonly StringBuilder editorTable = new StringBuilder(); // the small copy of the table for the Unity Editor's text panel

        void Start()
        {
            ExampleSetup.Apply("04 · Each person's values, with units. Floor arrow = velocity.",
                KitPalette.WallBase, KitPalette.FloorBase);
            ExampleCaption.Show(transform, "04 · Data Inspector",
                "What the kit measures for each person.",
                "Walk fast, then stand still.");
            PersonTags.Create(transform); // the ring and number at everybody's feet

            for (int i = 0; i < Headers.Length; i++)
            {
                TextMesh header = KitDraw.Label(transform, "Header " + Headers[i], Headers[i], ExampleCaption.TextSize, KitPalette.TextDim, Surface.Wall, TextAnchor.LowerRight);
                header.transform.position = KitDraw.OnSurface(Surface.Wall, ColumnRight[i], TableTop + 0.22f);
                columns[i] = KitDraw.Label(transform, "Column " + Headers[i], "", ExampleCaption.TextSize, KitPalette.Text, Surface.Wall, TextAnchor.UpperRight);
                columns[i].transform.position = KitDraw.OnSurface(Surface.Wall, ColumnRight[i], TableTop);
                columns[i].lineSpacing = RowSpacing;
                columnText[i] = new StringBuilder();
            }
            // a thin line under the headers
            KitDraw.Segment(transform, "Header line", KitDraw.OnSurface(Surface.Wall, -7.2f, TableTop + 0.1f),
                KitDraw.OnSurface(Surface.Wall, ColumnRight[Headers.Length - 1], TableTop + 0.1f), KitPalette.GridStrong, 0.02f, Surface.Wall);

            if (DeepSpace.MissingRig(this)) return; // no rig in this scene: one warning, no errors
            DeepSpace.Tracking.ParticipantExited += OnExited;
        }

        void OnDestroy()
        {
            KitHintBar.SetLive("");
            if (DeepSpace.Tracking != null) DeepSpace.Tracking.ParticipantExited -= OnExited;
        }

        void OnExited(Participant p)
        {
            if (!arrows.TryGetValue(p.Id, out ArrowShape arrow)) return;
            arrow.Destroy();
            arrows.Remove(p.Id);
        }

        void Update()
        {
            // floor: the velocity arrow starts at the edge of the person's ring and points where they walk;
            // its length is speed x arrowMetersPerSpeed
            foreach (Participant p in DeepSpace.Participants)
            {
                if (!arrows.TryGetValue(p.Id, out ArrowShape arrow))
                    arrows[p.Id] = arrow = new ArrowShape(transform, $"Velocity {p.Number}", p.Color, 0.05f, Surface.Floor);
                Vector3 direction = new Vector3(p.Direction.x, 0f, p.Direction.y);
                Vector3 from = p.WorldPosition + direction * PersonTags.RingRadius + Vector3.up * 0.03f;
                arrow.Set(from, from + direction * p.Speed * arrowMetersPerSpeed);
            }

            // wall: rewrite the table a few times per second
            if (Time.time < nextTextTime) return;
            nextTextTime = Time.time + 1f / textRefreshRate;
            WriteTable();
        }

        /// <summary>Fills the columns: one line per person, each value with its unit.</summary>
        void WriteTable()
        {
            foreach (StringBuilder column in columnText) column.Clear();
            int rows = Mathf.Min(DeepSpace.Participants.Count, rowsShown);
            for (int row = 0; row < rows; row++)
            {
                Participant p = DeepSpace.Participants[row];
                columnText[0].Append(KitPalette.Tint(p.Number.ToString(), p.Color)).Append('\n'); // the number in the person's colour
                float side = p.FloorPosition.x; // metres; minus = left of the floor centre
                columnText[1].Append(side < 0 ? $"{-side:0.0} m left\n" : $"{side:0.0} m right\n");
                columnText[2].Append($"{p.DistanceToWall:0.0} m\n");
                columnText[3].Append($"{p.Speed:0.0} m/s\n");
                columnText[4].Append($"{p.Age:0} s\n");
                columnText[5].Append($"{p.DistanceTravelled:0} m\n");
            }
            for (int i = 0; i < columns.Length; i++) columns[i].text = columnText[i].ToString();
            WriteEditorTable();
        }

        /// <summary>
        /// The same table, smaller, for the Unity Editor's text panel beside the picture: on a laptop the
        /// table on the wall is only a few pixels tall. Four columns and at most four people (a tab between two cells
        /// makes the panel line them up in columns, see KitHintBar.SetLive). It changes nothing in a built app.
        /// </summary>
        void WriteEditorTable()
        {
            const int editorRows = 4; // with the header row: five rows
            editorTable.Clear();
            foreach (string header in new[] { "person", "left / right", "from wall", "speed" }) // the header row, in grey
                editorTable.Append(editorTable.Length > 0 ? "\t" : "").Append(KitPalette.Tint(header, KitPalette.TextDim));
            int rows = Mathf.Min(DeepSpace.Participants.Count, editorRows);
            for (int row = 0; row < rows; row++)
            {
                Participant p = DeepSpace.Participants[row];
                float side = p.FloorPosition.x;
                editorTable.Append('\n').Append(KitPalette.Tint("<b>" + p.Number + "</b>", p.Color))
                    .Append(side < 0 ? $"\t{-side:0.0} m left" : $"\t{side:0.0} m right")
                    .Append($"\t{p.DistanceToWall:0.0} m\t{p.Speed:0.0} m/s");
            }
            if (rows == 0) editorTable.Append("\nNobody on the floor yet.");
            KitHintBar.SetLive(editorTable.ToString());
        }
    }
}
