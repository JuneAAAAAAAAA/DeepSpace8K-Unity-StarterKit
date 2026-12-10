// Deep Space 8K Unity Starter Kit
// The hint line: ONE quiet line of text that tells you how to use the kit. It is the same in every
// scene and always in the same place, so you only have to find it once.
//
// Where: along the FAR edge of the floor (the edge away from the wall). In the stacked preview on a
// laptop (wall on top, floor below) that is the bottom of the Game view. The strip is 0.45 m deep and as
// wide as the floor. A small "WALL" name sits in the bottom-left corner of the wall, a small "FLOOR" name
// at the start of the hint line, each with a little square in the surface's colour (violet / lime). Where the
// two surfaces meet, a thin grey line marks the seam (example 01 draws its own coloured edges on top of it).
//
// What it says:
//   Hold left mouse on floor = a person   ·   1–9, 0 examples   ·   Esc menu   ·   H data   ·   F1 all keys
//   * The mouse part and "F1" are shown only while the simulator is active (always in the Editor;
//     in a built app only with "simulatorInBuild": 1). With real tracking they are left out.
//   * With the simulator it also says "Shift + 0 no walkers" (in every scene, so every scene shows the same keys).
//   * "H data" is left out when the settings file says "showDebugUi": 0 (plain H is then switched off; Ctrl + H, a technician key, works in the Editor and with "technicianKeys": 1).
//   * A scene can add a few words of its own on the right: KitHintBar.SetSceneHint("...").
//   * F1 opens the list of all keys (KeyTopics, KeyRows) just above the line.
//
// In the Unity Editor the letters of this line are only a few pixels tall (the whole 16 m floor is squeezed
// into a small Game view). So in the Editor the same words are shown again, in a readable size, in a panel
// beside the picture: see KitEditorGuide.cs. The example's caption is repeated there too (SetCaption), and an
// example can add a few lines that change while it runs (SetLive). While that panel is shown, the hint line in the
// picture is switched off: it would say the same thing twice, once readable and once not.
//
// Exhibitions: the line is hidden in a built app when the settings file says "noCursor": 1
// (exhibition mode: no cursor, no hints). F2 hides the help (panel and hint line), and shows it again.
//
// It is drawn with KitDraw in real metres, like everything else in the kit (letters 0.18 m high).

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit
{
    /// <summary>The persistent hint line on the floor's far edge, and the list of all keys (F1).</summary>
    [AddComponentMenu("Deep Space Kit/Kit Hint Bar")]
    public class KitHintBar : MonoBehaviour
    {
        [Tooltip("F2 hides the help (panel and hint line); press again to show it.")]
        public KeyCode toggleKey = KeyCode.F2;
        [Tooltip("Small WALL and FLOOR names with colour squares.")]
        public bool showSurfaceNames = true;
        [Tooltip("Thin grey line where wall and floor meet.")]
        public bool showEdgeStrips = true;
        [Tooltip("Optional words at the right end of the line, under about 40 characters.")]
        public string sceneHint = "";
        [Tooltip("Hide the line in a built app with \"noCursor\": 1 (exhibition mode).")]
        public bool hideInExhibitionMode = true;

        /// <summary>Depth of the strip on the floor, in metres. Keep this much of the floor's far edge free of text.</summary>
        public const float StripDepth = 0.45f;
        /// <summary>Letter height of the hint line, in metres.</summary>
        public const float LetterHeight = KitType.Caption;
        /// <summary>What stands between two hints on the line.</summary>
        public const string Separator = "  ·  ";

        /// <summary>Metres between the strip's content and the floor's side edges.</summary>
        public const float SideMargin = 0.3f;
        /// <summary>The list of all keys (F1): its keys start this many metres right of its topics.</summary>
        public const float KeyColumnLeft = 2.6f;
        const float EdgeStrip = 0.03f;      // width of the thin seam line on each surface, metres
        const int DrawOrder = 30;           // sortingOrder: drawn after everything an example puts on the floor

        /// <summary>What F2 does, in the one wording used everywhere in the kit.</summary>
        public const string F2Words = "F2 hides the help (panel and hint line)";

        /// <summary>The list of all keys (F1): the topics ...</summary>
        public static readonly string[] KeyTopics = { "Mouse on the floor", "Walkers", "Test people", "Show", "Examples" };
        /// <summary>... and the keys of each topic. Shown on the floor above the hint line, and in the Editor's text panel.</summary>
        public static readonly string[] KeyRows =
        {
            "hold left = a person follows the mouse" + Separator + "right click = a person stays (again = gone)",
            "Shift + 1…9 = walkers" + Separator + "Shift + 0 = none",
            "E = two people come and go",
            "H = data (Ctrl + H: technician key)" + Separator + "G = metre grid" + Separator + F2Words + Separator + "F1 = close this list",
            // 11 and the Empty Project have no key: they open with a click on their row in the menu
            "1–9, 0 = examples 1–10" + Separator + "Esc = menu (click a row there to open it)",
        };

        Transform root, helpPanel;
        TextMesh hintText, sceneText;
        float hintLeft;                     // x of the hint line's first letter, floor metres
        DeepSpaceSimulator simulator;
        string shownHint, shownSceneHint;

        /// <summary>The hint bar of the current scene's rig, or null.</summary>
        public static KitHintBar Instance { get; private set; }

        /// <summary>True while the line is shown.</summary>
        public bool Visible => root != null && root.gameObject.activeSelf;

        /// <summary>The scene's simulator (mouse person, walkers), or null.</summary>
        public DeepSpaceSimulator Simulator
        {
            get
            {
                if (simulator == null) simulator = FindFirstObjectByType<DeepSpaceSimulator>();
                return simulator;
            }
        }

        /// <summary>The current example's caption (title, what happens, what to try). The Editor's text panel shows it; "" = none.</summary>
        public string CaptionTitle { get; private set; } = "";
        public string CaptionSentence { get; private set; } = "";
        public string CaptionTry { get; private set; } = "";

        /// <summary>
        /// A few short lines that change while the example runs (for example "6.4 m right of centre"), shown in the Unity
        /// Editor's text panel under the "Try" line. "" = none. See <see cref="SetLive"/>.
        /// </summary>
        public string LiveText { get; private set; } = "";

        /// <summary>
        /// Things in the picture that say the same as the Editor's text panel (the wall caption, the hint
        /// line). KitEditorGuide switches their drawing off while the panel is shown, and on again when it is hidden.
        /// Nothing is ever switched off in a built app, and nothing when wall and floor are on two displays.
        /// </summary>
        public static readonly List<Transform> PanelDuplicates = new List<Transform>();

        /// <summary>Registers something that only repeats the Editor's text panel (see <see cref="PanelDuplicates"/>).</summary>
        public static void RegisterPanelDuplicate(Transform duplicate)
        {
            PanelDuplicates.RemoveAll(t => t == null); // objects of scenes that were closed
            if (duplicate != null && !PanelDuplicates.Contains(duplicate)) PanelDuplicates.Add(duplicate);
        }

        /// <summary>
        /// Gives the Unity Editor's text panel a few lines that change while the example runs, so that
        /// they can be read at laptop size (the same words on the wall are only a few pixels tall there).
        /// One line per row ("\n" between rows, at most 6 rows). A row can be a table row: put a tab ("\t") between
        /// its cells, and the panel lines the cells up in columns. Cheap to call every frame. Safe to call when there is
        /// no hint bar; it changes nothing in a built app.
        /// </summary>
        public static void SetLive(string lines)
        {
            if (Instance == null) Instance = FindFirstObjectByType<KitHintBar>();
            if (Instance != null) Instance.LiveText = lines ?? "";
        }

        /// <summary>Sets the few words about the current scene at the right end of the line. Safe to call when there is no hint bar.</summary>
        public static void SetSceneHint(string text)
        {
            if (Instance == null) Instance = FindFirstObjectByType<KitHintBar>();
            if (Instance != null) Instance.sceneHint = text ?? "";
        }

        /// <summary>
        /// Tells the kit the caption of the current scene, so that the Unity Editor can repeat it in a readable size beside
        /// the picture (KitEditorGuide). ExampleCaption.Show calls this. <paramref name="tryThis"/> is the line with the one
        /// thing to do (a plain instruction, e.g. "Press E: two people come and go."). Safe to call when there is no hint bar; it changes nothing in a built app.
        /// </summary>
        public static void SetCaption(string title, string whatHappens, string tryThis)
        {
            if (Instance == null) Instance = FindFirstObjectByType<KitHintBar>();
            if (Instance == null) return;
            Instance.CaptionTitle = title ?? "";
            Instance.CaptionSentence = whatHappens ?? "";
            Instance.CaptionTry = tryThis ?? "";
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            Build();
            // Exhibition mode: a built app with "noCursor": 1 shows no hints. In the Editor the line is always there.
            bool exhibition = hideInExhibitionMode && DeepSpace.Rig != null && DeepSpace.Rig.ExhibitionMode;
            root.gameObject.SetActive(!exhibition);
            // Unity Editor only: the readable text panel beside the picture. It is never created in a built app.
            if (Application.isEditor && GetComponent<KitEditorGuide>() == null) gameObject.AddComponent<KitEditorGuide>();
            // Unity Editor only: the room view (Tab). It is never created in a built app either.
            if (Application.isEditor && GetComponent<KitRoomPreview>() == null) gameObject.AddComponent<KitRoomPreview>();
        }

        void Update()
        {
            // exhibition mode: F2 does nothing, so the hint line cannot come back in front of visitors
            // (also with "technicianKeys": 0 in a built app: opening hours, nobody at the keyboard changes anything)
            bool exhibitionMode = (hideInExhibitionMode && DeepSpace.Rig != null && DeepSpace.Rig.ExhibitionMode) || !DeepSpaceRig.TechnicianKeysActive;
            if (!exhibitionMode && Input.GetKeyDown(toggleKey)) SetVisible(!Visible);
            if (!Visible) return;

            DeepSpaceSimulator sim = Simulator;
            bool simulatorOn = sim != null && sim.IsActive;
            bool dataKey = DeepSpace.Rig == null || (DeepSpace.Rig.Settings.showDebugUi != 0 && DeepSpace.Rig.TechnicianKeysWork); // same rule as DeepSpaceHud.Allowed

            // Rewrite the texts only when they change (cheap, and the text meshes are not rebuilt every frame).
            string hint = HintLine(simulatorOn, dataKey);
            if (hint != shownHint) hintText.text = shownHint = hint;
            if (sceneHint != shownSceneHint) sceneText.text = shownSceneHint = sceneHint;
            // The scene's own words are only shown if they do not run into the hint line.
            float hintRight = hintLeft + KitDraw.TextWidth(hint, LetterHeight);
            float sceneLeft = DeepSpace.Mapping.floorWidth * 0.5f - SideMargin - KitDraw.TextWidth(sceneHint, LetterHeight);
            sceneText.gameObject.SetActive(sceneLeft > hintRight + 0.4f);

            helpPanel.gameObject.SetActive(simulatorOn && sim.ShowHelp);
        }

        /// <summary>Shows or hides the hint line (same as pressing F2).</summary>
        public void SetVisible(bool visible)
        {
            if (root != null) root.gameObject.SetActive(visible);
        }

        /// <summary>What Tab does in the Unity Editor, in the real order of its views (KitEditorGuide.Next).</summary>
        public const string TabWords = "both, wall, floor, room";

        /// <summary>
        /// THE list of keys, shared by the hint line on the floor (in a test build) and the Editor's help
        /// panel (KitEditorGuide), so that every scene shows the same keys in both places. Pairs of the key (or what to do
        /// with the mouse) and what it does, in this order: mouse, number keys, Shift + 0, Esc, H, Tab, F1 (or G).
        /// With the simulator: how to be a person with the mouse, how to send walkers away, and F1 (the simulator's list
        /// of all keys). Without: only the keys, and G for the grid.
        /// <paramref name="dataKey"/>: the H key is switched on ("showDebugUi": 1 in the settings file).
        /// <paramref name="editor"/>: add the Editor-only Tab key (the help panel; the floor line has no room for it).
        /// </summary>
        public static List<(string key, string does)> Hints(bool simulatorOn, bool dataKey = true, bool editor = false)
        {
            var hints = new List<(string, string)>();
            if (simulatorOn) hints.Add(("Hold left mouse on floor", "= a person")); // "the" left out: with all example keys the line reached the floor's right edge
            hints.Add(("1–9, 0", "examples")); // 0 = example 10
            if (simulatorOn) hints.Add(("Shift + 0", "no walkers"));
            hints.Add(("Esc", "menu"));
            if (dataKey) hints.Add(("H", "data"));
            if (editor) hints.Add(("Tab", TabWords));
            hints.Add(simulatorOn ? ("F1", "all keys") : ("G", "grid"));
            return hints;
        }

        /// <summary>The words of the hint line: all <see cref="Hints"/> in one row, with a dot between them.</summary>
        public static string HintLine(bool simulatorOn, bool dataKey = true)
        {
            var line = new System.Text.StringBuilder();
            foreach ((string key, string does) in Hints(simulatorOn, dataKey))
            {
                if (line.Length > 0) line.Append(Separator);
                line.Append(key).Append(' ').Append(does);
            }
            return line.ToString();
        }

        // ---------------------------------------------------------------- building

        void Build()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float hw = m.floorWidth * 0.5f, hd = m.floorDepth * 0.5f;
            root = new GameObject("Hint bar (generated)").transform;
            root.SetParent(transform, false);

            // ---- floor: a dark strip along the far edge, so the line stays readable over anything an example draws
            float z = -hd + StripDepth * 0.5f;   // centre line of the strip
            MeshRenderer strip = KitDraw.Rect(root, "strip", new Vector2(m.floorWidth, StripDepth), KitPalette.WithAlpha(KitPalette.Night, 0.82f), Surface.Floor);
            strip.transform.position = KitDraw.OnSurface(Surface.Floor, 0f, z, 40f);

            float x = -hw + SideMargin;
            if (showSurfaceNames) x = SurfaceName(Surface.Floor, "FLOOR", KitPalette.Floor, x, z) + 0.45f;

            hintLeft = x;
            hintText = KitDraw.Label(root, "hint", "", LetterHeight, KitPalette.TextDim, Surface.Floor, TextAnchor.MiddleLeft);
            hintText.transform.position = KitDraw.OnSurface(Surface.Floor, x, z, 42f);
            sceneText = KitDraw.Label(root, "scene hint", "", LetterHeight, KitPalette.Text, Surface.Floor, TextAnchor.MiddleRight);
            sceneText.transform.position = KitDraw.OnSurface(Surface.Floor, hw - SideMargin, z, 42f);

            // ---- the shared edge: each surface shows a thin strip in the OTHER surface's colour ("the wall / the floor starts here")
            if (showEdgeStrips)
            {
                KitDraw.Rect(root, "seam (on the floor)", new Vector2(m.floorWidth, EdgeStrip), KitPalette.TextFaint, Surface.Floor)
                    .transform.position = KitDraw.OnSurface(Surface.Floor, 0f, hd - EdgeStrip * 0.5f, 40f);
                KitDraw.Rect(root, "seam (on the wall)", new Vector2(m.wallWidth, EdgeStrip), KitPalette.TextFaint, Surface.Wall)
                    .transform.position = KitDraw.OnSurface(Surface.Wall, 0f, EdgeStrip * 0.5f, 40f);
            }

            // ---- wall: only its name, in the bottom-left corner
            if (showSurfaceNames) SurfaceName(Surface.Wall, "WALL", KitPalette.Wall, -m.wallWidth * 0.5f + SideMargin, StripDepth * 0.5f);
            SetWallNameVisible(wallNameVisible);

            BuildHelpPanel(m);

            // In the Unity Editor the text panel says all of this in a readable size: these parts are then not drawn.
            RegisterPanelDuplicate(strip.transform);
            RegisterPanelDuplicate(hintText.transform);
            RegisterPanelDuplicate(sceneText.transform);
            RegisterPanelDuplicate(helpPanel);

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                r.sortingOrder = r is MeshRenderer && r.GetComponent<TextMesh>() == null ? DrawOrder : DrawOrder + 1; // shapes first, then text
        }

        /// <summary>
        /// Shows or hides the small "WALL" name in the wall's bottom-left corner. Example 02 hides it,
        /// because it writes its own, longer "WALL · the floor starts at the lime edge" just beside that corner.
        /// May be called before or after the hint line is built.
        /// </summary>
        public void SetWallNameVisible(bool visible)
        {
            wallNameVisible = visible;
            if (root == null) return; // not built yet: Build() applies the value
            foreach (string part in new[] { "WALL square", "WALL name" })
            {
                Transform t = root.Find(part);
                if (t != null) t.gameObject.SetActive(visible);
            }
        }
        bool wallNameVisible = true;

        /// <summary>
        /// A small square in the surface's identity colour followed by the surface's name.
        /// (a, b) = the left end and the centre line, in the surface's own coordinates. Returns the right end of the name.
        /// </summary>
        float SurfaceName(Surface surface, string surfaceName, Color color, float a, float b)
        {
            const float square = 0.16f;
            KitDraw.Rect(root, surfaceName + " square", new Vector2(square, square), color, surface)
                .transform.position = KitDraw.OnSurface(surface, a + square * 0.5f, b, 42f);
            TextMesh label = KitDraw.Label(root, surfaceName + " name", surfaceName, LetterHeight, KitPalette.Text, surface, TextAnchor.MiddleLeft, FontStyle.Bold);
            float left = a + square + 0.14f;
            label.transform.position = KitDraw.OnSurface(surface, left, b, 42f);
            return left + KitDraw.TextWidth(surfaceName, LetterHeight, FontStyle.Bold);
        }

        /// <summary>The list of all keys (F1): a dark panel on the floor just above the hint line, with one row per topic.</summary>
        void BuildHelpPanel(DeepSpaceMapping m)
        {
            // Left column: the topic. Right column: its keys. One text mesh per column keeps the rows aligned.
            string[] topics = KeyTopics, keys = KeyRows;

            const float linePitch = LetterHeight * 1.61f * 1.25f; // 1.61 = line pitch of the kit font per letter height; 1.25 = our line spacing
            float hw = m.floorWidth * 0.5f, hd = m.floorDepth * 0.5f;
            float height = topics.Length * linePitch + 0.5f;
            float bottom = -hd + StripDepth;

            helpPanel = new GameObject("All keys (F1)").transform;
            helpPanel.SetParent(root, false);
            KitDraw.Rect(helpPanel, "panel", new Vector2(m.floorWidth, height), KitPalette.WithAlpha(KitPalette.Night, 0.92f), Surface.Floor)
                .transform.position = KitDraw.OnSurface(Surface.Floor, 0f, bottom + height * 0.5f, 40f);
            KitDraw.Segment(helpPanel, "top line", KitDraw.OnSurface(Surface.Floor, -hw, bottom + height, 41f),
                KitDraw.OnSurface(Surface.Floor, hw, bottom + height, 41f), KitPalette.Line, 0.02f, Surface.Floor);

            float top = bottom + height - 0.25f;
            TextMesh topicText = KitDraw.Label(helpPanel, "topics", string.Join("\n", topics), LetterHeight, KitPalette.Text, Surface.Floor, TextAnchor.UpperLeft, FontStyle.Bold);
            topicText.lineSpacing = 1.25f;
            topicText.transform.position = KitDraw.OnSurface(Surface.Floor, -hw + SideMargin, top, 42f);
            TextMesh keyText = KitDraw.Label(helpPanel, "keys", string.Join("\n", keys), LetterHeight, KitPalette.TextDim, Surface.Floor, TextAnchor.UpperLeft);
            keyText.lineSpacing = 1.25f;
            keyText.transform.position = KitDraw.OnSurface(Surface.Floor, -hw + SideMargin + KeyColumnLeft, top, 42f);
            helpPanel.gameObject.SetActive(false);
        }
    }
}
