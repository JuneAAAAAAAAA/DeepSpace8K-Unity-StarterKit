// Deep Space 8K Unity Starter Kit — 00 Start Here (menu)
//
// The first scene. It answers two questions and nothing else:
//   WALL:  "What is in here?"   A plain list of the examples: a number, a title, one short line.
//   FLOOR: "How do I begin?"    One big sentence: each ring is a person; a small line says how to add one.
//
// HOW TO USE IT
//   Point at a row and click to open it, or press the key of an example (1 … 9; 0 = 10).
//   11 and the Empty Project have no key: click their row. 10 and 11 show their example number, as in the docs;
//   the Empty Project row has no number (it is not an example).
//   Arrow keys + Enter work too. The selected row is the white one.
//   In every example: Esc = back here.
//   (The example keys and Esc are handled by KitNavigation on the Deep Space Rig.)
//
// HOW IT IS BUILT
//   Everything is drawn with KitDraw in real metres (no prefabs, no images): the wall is 16 x 9 m, so a
//   row is about 6.8 m wide and its title letters are 26 cm tall. Change the "entries" list in the
//   Inspector (or below) to add your own scenes; they must be in File > Build Profiles (Unity 2022: Build Settings).
//   Look: black and white, three text sizes (KitType.Heading, Body, Caption). The only "colour" is the
//   white block of the selected row, and the ring under a person's feet (PersonTags).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/00 Start Here")]
    public class E00_StartHere : MonoBehaviour
    {
        [System.Serializable]
        public struct Entry
        {
            [Tooltip("Scene name, e.g. \"03_FollowDots\". It must be in File > Build Profiles (Unity 2022: Build Settings).")]
            public string scene;
            [Tooltip("What is shown big at the start of the row: the example number (\"3\"). Key 0 opens \"10\".")]
            public string number;
            public string title;
            [Tooltip("One short line about the example. Keep it under about 55 characters.")]
            public string description;
        }

        [Tooltip("The rows of the list, in reading order (left, right, next row).")]
        public List<Entry> entries = new List<Entry>
        {
            new Entry { scene = "01_WallFloorIdentity", number = "1", title = "Wall & Floor", description = "Which picture is the wall, which the floor." },
            new Entry { scene = "02_CoordinatesAndCalibration", number = "2", title = "Coordinates & Calibration", description = "Positions on the floor, in metres." },
            new Entry { scene = "03_FollowDots", number = "3", title = "Follow Dots", description = "A numbered ring follows every person." },
            new Entry { scene = "04_DataInspector", number = "4", title = "Data Inspector", description = "How fast, and which way, each person moves." },
            new Entry { scene = "05_Zones", number = "5", title = "Zones", description = "Areas that notice who stands in them." },
            new Entry { scene = "06_AcrossTheSeam", number = "6", title = "Across the Seam", description = "Light runs down the wall to each person's feet." },
            new Entry { scene = "07_Connections", number = "7", title = "Connections", description = "Lines between people who are close." },
            new Entry { scene = "08_WallMirror", number = "8", title = "Wall Mirror", description = "Floor positions, shown on the wall." },
            new Entry { scene = "09_TrailsAndSparks", number = "9", title = "Trails & Sparks", description = "Movement leaves a trace." },
            new Entry { scene = "10_FallingBalls", number = "10", title = "Falling Balls", description = "Wall and floor as one surface. Key 0." },
            new Entry { scene = "11_Unity3DShowcase", number = "11", title = "Unity 3D Showcase", description = "Light, shadows, physics." },
            new Entry { scene = "EmptyProject", number = "", title = "Empty Project", description = "An empty scene to start from." },
        };

        // ---- list layout on the wall, in metres (x = right of the wall centre, y = height)
        const int Columns = 2;
        const float ListLeft = -7f, ListRight = 7f;   // 1 m of empty wall on each side
        const float ListTop = 7.05f;                  // top of the first row
        const float RowHeight = 1.02f, ColumnGap = 0.5f;
        const float NumberColumn = 1.05f;             // the title starts this far right of the row's left edge

        /// <summary>One row of the list: where it is on the wall, and the parts that change when it is selected.</summary>
        class Row
        {
            public string scene;
            public Rect area;            // on the wall, metres (x = right, y = up)
            public MeshRenderer fill;    // the white block behind the selected row
            public TextMesh number, title, description;
        }

        readonly List<Row> rows = new List<Row>();
        int selected;
        Vector3 lastMousePosition;
        float startTime; // seconds (unscaled) when this scene started

        // Mouse clicks are ignored for this many seconds after the scene starts. Why: the click on Unity's Play
        // button (or the click that opened this menu) is still "down" in the first frame and would open a row at once.
        const float IgnoreClicksAtStart = 0.5f;
        // The two floor texts are fixed: the same words whether or not somebody (the mouse person,
        // a simulated walker, a real visitor) is on the floor. The mouse person has no special label.
        /// <summary>The big sentence on the floor.</summary>
        public const string FloorSentence = "Each ring is a person on the floor.";
        /// <summary>The small line below it (two lines on the floor).</summary>
        public const string FloorLine = "Hold the left mouse button on the floor to add a person.\nPress an example's key or click its row to open it.";
        /// <summary>Letter heights (metres) of the two floor texts.</summary>
        public const float FloorSentenceSize = 0.6f, FloorLineSize = KitType.Body;
        /// <summary>The floor texts stay inside this width (metres; the floor is 16 m wide).</summary>
        public const float FloorTextMaxWidth = 14f;

        void Start()
        {
            ExampleSetup.Apply("Start Here: press a number to open an example.", KitPalette.WallBase, KitPalette.FloorBase);
            BuildWall();
            BuildFloor();
            PersonTags.Create(transform); // the same ring + number under everybody's feet as in every example
            lastMousePosition = Input.mousePosition;
            startTime = Time.unscaledTime;
            ShowSelection();
            // The Unity Editor repeats this in a readable size beside the picture (see KitEditorGuide).
            KitHintBar.SetCaption("00 · Start Here", "The top picture is the wall, the bottom picture is the floor. " + FloorSentence,
                "Hold the left mouse button on the floor to add a person.");
        }

        void Update()
        {
            HandleMenuInput();
            ShowSelection();
        }

        // ---------------------------------------------------------------- wall: title and list

        void BuildWall()
        {
            // Title on the left, the one instruction on the right, a thin line under both.
            const float titleY = 8.05f;
            KitDraw.Logo(transform, "Logo", 0.62f, Surface.Wall).position = Wall(ListLeft + 0.4f, titleY + 0.02f);
            const string title = "Deep Space Starter Kit";
            float titleLeft = ListLeft + 1.05f;
            Label(title, Wall(titleLeft, titleY), KitType.Heading, KitPalette.Text, Surface.Wall, TextAnchor.MiddleLeft, FontStyle.Bold);
            // the author, quietly, right after the title (0.3 m gap, 9 cm lower so both texts stand on one line)
            float titleWidth = KitDraw.TextWidth(title, KitType.Heading, FontStyle.Bold);
            Label("by Yenchun Lin", Wall(titleLeft + titleWidth + 0.3f, titleY - 0.09f), KitType.Caption, KitPalette.Text, Surface.Wall, TextAnchor.MiddleLeft);
            Label("Press a key, or click", Wall(ListRight, titleY), KitType.Body, KitPalette.Text, Surface.Wall, TextAnchor.MiddleRight);
            Hairline(ListLeft, ListRight, ListTop + 0.3f);

            float columnWidth = (ListRight - ListLeft - ColumnGap * (Columns - 1)) / Columns;
            for (int i = 0; i < entries.Count; i++)
            {
                int row = i / Columns, column = i % Columns;
                float left = ListLeft + column * (columnWidth + ColumnGap);
                float top = ListTop - row * RowHeight;
                BuildRow(entries[i], new Rect(left, top - RowHeight, columnWidth, RowHeight));
            }
        }

        void BuildRow(Entry e, Rect area)
        {
            var row = new Row { scene = e.scene, area = area };
            Transform root = new GameObject("Row " + e.scene).transform;
            root.SetParent(transform, false);

            // The white block of the selected row (hidden until the row is selected). It is a little smaller than
            // the row, so two neighbouring rows never touch.
            row.fill = KitDraw.RoundedRect(root, "selected", new Vector2(area.width, area.height - 0.12f), 0.06f, KitPalette.Selected, Surface.Wall);
            row.fill.transform.position = Wall(area.center.x, area.center.y, 2f);

            float left = area.xMin + 0.3f, middle = area.center.y;
            // One-character keys ("3") are drawn big; a longer mark ("10", "11") a little smaller, so it
            // fits before the title. It stays larger than the title and bold: at the title size it would
            // read as a dash ("–") when the picture is small.
            bool longMark = e.number != null && e.number.Length > 1;
            float numberSize = longMark ? KitType.Heading * 0.75f : KitType.Heading;
            row.number = Label(e.number, Wall(left, middle), numberSize, KitPalette.TextDim, Surface.Wall, TextAnchor.MiddleLeft, longMark ? FontStyle.Bold : FontStyle.Normal, root);
            row.title = Label(e.title, Wall(area.xMin + NumberColumn, middle + 0.17f), KitType.Body, KitPalette.Text, Surface.Wall, TextAnchor.MiddleLeft, FontStyle.Bold, root);
            row.description = Label(e.description, Wall(area.xMin + NumberColumn, middle - 0.21f), KitType.Caption, KitPalette.TextDim, Surface.Wall, TextAnchor.MiddleLeft, FontStyle.Normal, root);
            rows.Add(row);
        }

        // ---------------------------------------------------------------- floor: one sentence

        void BuildFloor()
        {
            // Floor coordinates: x = metres right of the centre, z = metres towards the wall (the floor is 16 x 9 m).
            // The one sentence, in the half of the floor nearer to the wall, so that the middle stays free for the people
            // (their rings would cover the words).
            Label(FloorSentence, Floor(0f, 2.55f), FloorSentenceSize, KitPalette.Text, Surface.Floor, TextAnchor.MiddleCenter, FontStyle.Bold);
            Label(FloorLine, Floor(0f, 1.45f), FloorLineSize, KitPalette.TextDim, Surface.Floor);

            // Signature near the far edge: the logo, and the people whose work this kit builds on.
            const float z = -3.3f;
            KitDraw.Logo(transform, "Logo", 0.6f, Surface.Floor).position = Floor(0f, z + 0.75f);
            Label("Kunstuni Linz  ·  Ars Electronica Center Deep Space 8K  ·  built on work by Tiago Martins",
                Floor(0f, z), KitType.Caption, KitPalette.TextDim, Surface.Floor);
        }

        // ---------------------------------------------------------------- wall: choosing and opening a row

        void HandleMenuInput()
        {
            if (rows.Count == 0) return;

            // keyboard: move through the list (left / right = neighbour, up / down = the row above / below)
            int move = 0;
            if (Input.GetKeyDown(KeyCode.RightArrow)) move = 1;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) move = -1;
            if (Input.GetKeyDown(KeyCode.DownArrow)) move = Columns;
            if (Input.GetKeyDown(KeyCode.UpArrow)) move = -Columns;
            if (move != 0) selected = Mathf.Clamp(selected + move, 0, rows.Count - 1);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Open(rows[selected].scene);

            // mouse: the row under the pointer is selected (only when the mouse moves, so it does not fight the keyboard)
            bool moved = Input.mousePosition != lastMousePosition;
            lastMousePosition = Input.mousePosition;
            bool clicked = Input.GetMouseButtonDown(0) && Time.unscaledTime - startTime > IgnoreClicksAtStart;
            if ((moved || clicked) && TryMouseOnWall(out Vector2 point))
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    if (!rows[i].area.Contains(point)) continue;
                    selected = i;
                    if (clicked) Open(rows[i].scene);
                }
            }
        }

        /// <summary>Mouse position on the wall in metres (x = right of centre, y = height), if the mouse is over the wall view.</summary>
        bool TryMouseOnWall(out Vector2 point)
        {
            point = default;
            DeepSpaceRig rig = DeepSpace.Rig;
            if (rig == null || rig.WallCamera == null) return false;

            // In a built app with several displays, ask which display the mouse is on (same as the simulator does for the floor).
            Vector3 mouse = Input.mousePosition;
            int display = rig.WallCamera.targetDisplay;
            Vector3 relative = Display.RelativeMouseAt(mouse);
            if (relative != Vector3.zero && Display.displays.Length > 1)
            {
                mouse = new Vector3(relative.x, relative.y);
                display = (int)relative.z;
            }
            // Only inside the wall picture: a mouse outside the Game view (e.g. on Unity's toolbar) or over the floor
            // picture must never select or open a row. TryScreenToWall checks that (also in the Editor's room view).
            if (!rig.TryScreenToWall(mouse, display, out Vector2 normalized)) return false;

            // wall normalized: 0..1 from left to right and from top to bottom
            DeepSpaceMapping m = rig.Mapping;
            point = new Vector2((normalized.x - 0.5f) * m.wallWidth, (1f - normalized.y) * m.wallHeight);
            return true;
        }

        /// <summary>The selected row is a white block with dark text. All other rows are white text on the dark wall.</summary>
        void ShowSelection()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                bool isSelected = i == selected;
                Row row = rows[i];
                row.fill.enabled = isSelected;
                row.number.color = isSelected ? KitPalette.Ink : KitPalette.TextDim;
                row.title.color = isSelected ? KitPalette.Ink : KitPalette.Text;
                row.description.color = isSelected ? KitPalette.Ink : KitPalette.TextDim;
            }
        }

        void Open(string scene)
        {
            if (Application.CanStreamedLevelBeLoaded(scene)) SceneManager.LoadScene(scene);
            else Debug.LogWarning($"[DeepSpaceKit] Scene \"{scene}\" is not in File > Build Profiles (Unity 2022: Build Settings). Run Deep Space Kit > Maintainers > Rebuild All Example Scenes.");
        }

        // ---------------------------------------------------------------- small helpers

        /// <summary>World position of a floor point (x = right, z = towards the wall, metres), lifted a few millimetres.</summary>
        static Vector3 Floor(float x, float z, float lift = 10f) => KitDraw.OnSurface(Surface.Floor, x, z, lift);

        /// <summary>World position of a wall point (x = right, y = height, metres), lifted a few millimetres.</summary>
        static Vector3 Wall(float x, float y, float lift = 10f) => KitDraw.OnSurface(Surface.Wall, x, y, lift);

        /// <summary>A thin horizontal line on the wall from x = left to x = right at height y (metres).</summary>
        void Hairline(float left, float right, float y) =>
            KitDraw.Segment(transform, "hairline", Wall(left, y, 4f), Wall(right, y, 4f), KitPalette.Line, 0.02f, Surface.Wall);

        TextMesh Label(string text, Vector3 position, float height, Color color, Surface surface,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal, Transform parent = null)
        {
            TextMesh t = KitDraw.Label(parent != null ? parent : transform, text, text, height, color, surface, anchor, style);
            t.transform.position = position;
            return t;
        }
    }
}
