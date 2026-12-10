// Deep Space 8K Unity Starter Kit
// The Editor guide: a text panel NEXT TO the picture in Unity's Game view. It exists only in the Unity Editor.
//
// Why: everything in the kit is drawn in real metres for a 16 m wide wall. In the Deep Space a caption with
// 22 cm letters is easy to read. In Unity's Game view on a laptop the whole wall is only about 400 pixels wide,
// and the same caption is 4 pixels tall: you cannot read it. So in the Editor the panel repeats the texts you need,
// in a fixed size that is always readable:
//
//     Help · F2 hides                         <- what this panel is (Editor only, never in builds)
//     03 · Follow Dots                        <- which example this is
//     A numbered ring follows every person.   <- what happens
//     Press E: two people come and go.        <- the one thing to do (the biggest text)
//     People now: 4                           <- a few lines that change while the example runs (KitHintBar.SetLive)
//     ...
//     Hold left mouse on floor = a person <- the hint line, one hint per row
//     1–9, 0  examples
//     Esc menu ...
//
// While the panel is shown, the same texts are NOT drawn in the picture (the wall caption, the hint line on the
// floor): there they would only be a second, unreadable copy. Press F2 and the panel goes away and they come back.
// In a built app, and in the kit's own screenshots (which use the two-display layout), they are always drawn.
//
// Where: the Game view is usually much wider than the picture (wall on top, floor below, both 16:9), so the panel
// takes a column on the left and the picture moves to the right. In a tall, narrow Game view the panel becomes
// a strip across the top instead. The panel never covers the wall or the floor: the picture is fitted into the
// rest of the Game view (see DeepSpaceRig.EditorPreviewArea).
//
// Keys (Editor only):  F2 hides the help (panel and hint line).   F1 lists all keys in the panel.
//                      Tab steps through: both, wall, floor, room (one surface alone is bigger; the room view shows
//                      the room in perspective with a figure for every person: KitRoomPreview.cs).
//
// The keys in the panel come from the same list as the hint line on the floor (KitHintBar.Hints), so every scene
// shows the same keys. In a low Game view the least important parts are left out first (see PlanHints): the Play-mode
// note, then the example's live rows, then the scene's words, then Tab, Shift + 0, G and H. The mouse hint, the
// number keys, Esc and "F1 all keys" (always the last row) are never left out.
//
// In a built app this component is never created (KitHintBar adds it only when Application.isEditor is true),
// so nothing of it can appear in an exhibition. It is drawn with Unity's simple "OnGUI" text functions, in screen
// pixels, on top of the Game view.

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit
{
    /// <summary>Editor-only text panel beside the stacked preview: the example's caption, its live lines and the hint line, readable at any Game view size.</summary>
    [AddComponentMenu("")] // not in the Add Component menu: KitHintBar creates it
    public class KitEditorGuide : MonoBehaviour
    {
        /// <summary>Key that steps through: both (wall and floor), wall, floor, room view.</summary>
        public KeyCode surfacesKey = KeyCode.Tab;

        /// <summary>The first line of the panel: what the panel is, and how to hide it.</summary>
        public const string Header = "<b>Help</b>  ·  F2 hides"; // (  is a space at which the line is never broken)
        /// <summary>Shown while an example with "Parameters" values is playing: Unity does not keep Inspector changes made during Play.</summary>
        public const string PlayModeNote = "Unity discards changes made during Play mode.";
        /// <summary>An example can give the panel at most this many live rows (KitHintBar.SetLive); more are cut off.</summary>
        public const int MaxLiveRows = 6;

        // All sizes in pixels on a normal screen; they are multiplied by Scale on screens with bigger pixels density.
        const float ColumnMin = 230f, ColumnMax = 360f; // width of the panel as a column on the left
        const float ColumnShare = 0.34f;                // ... it takes about a third of the Game view
        const float StripHeight = 178f;                 // usual height of the panel as a strip across the top (it grows with its text)
        const float LiveRowHeight = 16f;                // height of one live row
        const float KeyColumn = 84f;                    // width of the column with the keys in the hint rows
        const float Padding = 18f;                      // empty space between the panel's edge and its text
        const int TitleSize = 12, SentenceSize = 14, TrySize = 18, HintSize = 12, SmallSize = 10, HeaderSize = 11, LiveSize = 13;

        /// <summary>
        /// The key rows that may be left out when the Game view is too low, in this order (after the
        /// Play-mode note, the live rows and the scene's words). Never left out: the mouse hint, the number keys, Esc
        /// and F1 (the way to see everything that was left out).
        /// </summary>
        public static readonly string[] KeysLeftOutFirst = { "Tab", "Shift + 0", "G", "H" };

        /// <summary>
        /// What the panel shows of its parts that may be left out: the key rows (<see cref="hints"/>),
        /// how many of the example's live rows, and whether the scene's words and the Play-mode note are shown.
        /// </summary>
        public class HintPlan
        {
            public List<(string key, string does)> hints;
            public int liveRows;
            public bool sceneWords, note;
        }

        /// <summary>
        /// Leaves out the least important parts until <paramref name="fits"/> says the rest fits:
        /// first the Play-mode note, then the live rows one by one from the bottom (03 "Last:", the rows of 04's table),
        /// then the scene's words, then the key rows in <see cref="KeysLeftOutFirst"/> order. The mouse hint, the number
        /// keys, Esc and F1 are never left out, and F1 ("F1 all keys") stays the last row. If even that does not fit,
        /// the smallest plan is returned. No drawing here, so tests can check the order.
        /// </summary>
        public static HintPlan PlanHints(List<(string key, string does)> hints, int liveRows, bool sceneWords, bool note, System.Func<HintPlan, bool> fits)
        {
            var plan = new HintPlan { hints = new List<(string key, string does)>(hints), liveRows = liveRows, sceneWords = sceneWords, note = note };
            if (fits(plan)) return plan;
            if (plan.note) { plan.note = false; if (fits(plan)) return plan; }
            while (plan.liveRows > 0) { plan.liveRows--; if (fits(plan)) return plan; }
            if (plan.sceneWords) { plan.sceneWords = false; if (fits(plan)) return plan; }
            foreach (string key in KeysLeftOutFirst)
            {
                if (plan.hints.RemoveAll(hint => hint.key == key) > 0 && fits(plan)) return plan;
            }
            return plan;
        }

        KitHintBar hintBar;
        GUIStyle titleStyle, sentenceStyle, tryStyle, hintStyle, smallStyle, nameStyle, headerStyle, liveStyle, roomLineStyle;
        float builtForScale;
        bool hasChangeMe;        // this scene has a script with "Parameters" values in the Inspector
        bool duplicatesHidden;   // the wall caption and the hint line in the picture are switched off right now
        int duplicatesCount = -1;
        float stripNeeds;        // pixels the strip across the top needs for its text (measured while drawing; 0 = not known yet)
        float hintsBottom;       // y just below the hints drawn last (measured while drawing)

        // What Tab chose last. Every scene has its own rig, so without this the preview would jump back
        // to "wall and floor" whenever another example is opened. Kept until Play is stopped.
        static DeepSpaceRig.PreviewSurfaces chosenSurfaces;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => chosenSurfaces = DeepSpaceRig.PreviewSurfaces.Both;

        /// <summary>The next thing Tab shows: wall and floor, wall, floor, room view, and round again.</summary>
        public static DeepSpaceRig.PreviewSurfaces Next(DeepSpaceRig.PreviewSurfaces now) => (DeepSpaceRig.PreviewSurfaces)(((int)now + 1) % 4);

        /// <summary>
        /// The panel is shown only in the Unity Editor and only in the "stacked" preview (wall and floor in one window).
        /// Never in a built app, never when wall and floor are on two displays.
        /// </summary>
        public static bool ShouldShow(bool isEditor, DisplayLayout layout) => isEditor && layout == DisplayLayout.Stacked;

        /// <summary>
        /// How much bigger than its basic pixel sizes the panel is drawn: 1 on a normal screen (96 dots per inch), 1.25 or 1.5
        /// on laptops whose display is set to 125 % or 150 %. In a very low Game view (less than 460 pixels high) it is
        /// up to 20 % smaller, so that caption and hints still fit below each other.
        /// </summary>
        public static float Scale => Mathf.Clamp(Screen.dpi > 0f ? Screen.dpi / 96f : 1f, 1f, 2f) * Mathf.Clamp(Screen.height / 460f, 0.8f, 1f);

        /// <summary>
        /// Divides a Game view of <paramref name="screen"/> pixels into the text panel and the area for the picture.
        /// Both rectangles are in pixels with y counted from the TOP (as OnGUI counts). <paramref name="pictureAspect"/>
        /// = width / height of the whole picture (wall and floor stacked: 16 / 18; one surface: 16 / 9).
        /// It tries the panel as a column on the left and as a strip across the top, and takes the one that leaves
        /// the bigger picture. <paramref name="column"/> tells which one it took. <paramref name="stripNeeds"/> = the height
        /// in pixels that the strip's text needs, if that is known (a long caption or an example's live rows make the
        /// strip higher than usual; it never takes more than 55 % of the Game view's height).
        /// </summary>
        public static void Layout(Vector2 screen, float pictureAspect, float scale, out Rect panel, out Rect pictureArea, out bool column, float stripNeeds = 0f)
        {
            // (in a very small Game view the panel never takes more than 60 % of the width)
            float columnWidth = Mathf.Min(Mathf.Clamp(screen.x * ColumnShare, ColumnMin * scale, ColumnMax * scale), screen.x * 0.6f);
            float stripHeight = Mathf.Min(Mathf.Max(StripHeight * scale, stripNeeds), screen.y * (stripNeeds > 0f ? 0.55f : 0.5f));
            // width of the picture in each case: as wide as the free area, or as wide as its height allows
            float pictureBesideColumn = Mathf.Min(screen.x - columnWidth, screen.y * pictureAspect);
            float pictureBelowStrip = Mathf.Min(screen.x, (screen.y - StripHeight * scale) * pictureAspect); // (the choice uses the usual height, so the layout never jumps between column and strip when the text changes)

            column = pictureBesideColumn >= pictureBelowStrip;
            if (column)
            {
                panel = new Rect(0f, 0f, columnWidth, screen.y);
                pictureArea = new Rect(columnWidth, 0f, screen.x - columnWidth, screen.y);
            }
            else
            {
                panel = new Rect(0f, 0f, screen.x, stripHeight);
                pictureArea = new Rect(0f, stripHeight, screen.x, screen.y - stripHeight);
            }
        }

        void Start()
        {
            hintBar = GetComponent<KitHintBar>();
            hasChangeMe = FindChangeMeObject() != null;
            DeepSpaceRig rig = DeepSpace.Rig;
            if (rig != null && ShouldShow(Application.isEditor, rig.ActiveLayout)) rig.EditorPreviewSurfaces = chosenSurfaces;
        }

        void OnDisable()
        {
            ShowDuplicates(true);
            // give the whole Game view back to the picture
            if (DeepSpace.Rig == null) return;
            DeepSpace.Rig.EditorPreviewArea = new Rect(0f, 0f, 1f, 1f);
            DeepSpace.Rig.EditorPreviewSurfaces = DeepSpaceRig.PreviewSurfaces.Both;
        }

        /// <summary>True while the panel is drawn: Editor, stacked preview, not hidden with F2, and the Game view is not tiny.</summary>
        public bool Visible
        {
            get
            {
                DeepSpaceRig rig = DeepSpace.Rig;
                return rig != null && hintBar != null && hintBar.Visible && ShouldShow(Application.isEditor, rig.ActiveLayout)
                    && Screen.width >= 300 && Screen.height >= 200;
            }
        }

        /// <summary>
        /// The object whose Inspector has a "Parameters" section: the first script in the open scenes
        /// with a public value under the heading "Parameters" (the examples' "Example" object, "Content" in Empty Project, and
        /// copies made from them). Null if there is none. The Editor selects it when Play starts (KitPlayModeHelper).
        /// </summary>
        public static GameObject FindChangeMeObject()
        {
            foreach (MonoBehaviour script in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (script == null) continue;
                foreach (System.Reflection.FieldInfo field in script.GetType().GetFields())
                    foreach (object heading in field.GetCustomAttributes(typeof(HeaderAttribute), true))
                        if (IsParametersHeading(((HeaderAttribute)heading).header)) return script.gameObject;
            }
            return null;
        }

        /// <summary>The Inspector heading of the values to edit: "Parameters" ("Change me" in copies made with older versions of the kit).</summary>
        public static bool IsParametersHeading(string heading) => heading == ParametersHeading || heading == "Change me";

        /// <summary>The Inspector heading above the values to edit, in every example and in Empty Project.</summary>
        public const string ParametersHeading = "Parameters";

        void Update()
        {
            DeepSpaceRig rig = DeepSpace.Rig;
            if (rig == null) return;

            if (Input.GetKeyDown(surfacesKey) && ShouldShow(Application.isEditor, rig.ActiveLayout))
                rig.EditorPreviewSurfaces = chosenSurfaces = Next(rig.EditorPreviewSurfaces);

            // The panel says it in a readable size: do not draw the same words in the picture as well.
            ShowDuplicates(!Visible);

            // Tell the rig which part of the Game view the picture may use (the rig fits wall and floor into it).
            if (!Visible)
            {
                rig.EditorPreviewArea = new Rect(0f, 0f, 1f, 1f);
                return;
            }
            Layout(new Vector2(Screen.width, Screen.height), PictureAspect(rig), Scale, out _, out Rect area, out _, stripNeeds);
            // from pixels counted from the top to fractions counted from the bottom (what cameras use)
            rig.EditorPreviewArea = new Rect(area.x / Screen.width, 1f - area.yMax / Screen.height, area.width / Screen.width, area.height / Screen.height);
        }

        /// <summary>
        /// Switches the drawing of everything in <see cref="KitHintBar.PanelDuplicates"/> on or off (the wall caption, the
        /// hint line on the floor). Only the drawing: the objects stay as they are, so an example that shows or hides
        /// its own caption is not disturbed.
        /// </summary>
        void ShowDuplicates(bool show)
        {
            List<Transform> duplicates = KitHintBar.PanelDuplicates;
            if (duplicatesHidden == !show && duplicatesCount == duplicates.Count) return; // nothing changed since the last frame
            duplicatesHidden = !show;
            duplicatesCount = duplicates.Count;
            foreach (Transform duplicate in duplicates)
            {
                if (duplicate == null) continue;
                foreach (Renderer r in duplicate.GetComponentsInChildren<Renderer>(true)) r.enabled = show;
            }
        }

        /// <summary>The example's live rows (KitHintBar.SetLive), at most <see cref="MaxLiveRows"/>. Empty if there are none.</summary>
        string[] LiveRows()
        {
            if (hintBar == null || hintBar.LiveText.Length == 0) return System.Array.Empty<string>();
            string[] rows = hintBar.LiveText.Split('\n');
            if (rows.Length > MaxLiveRows) System.Array.Resize(ref rows, MaxLiveRows);
            return rows;
        }

        /// <summary>Width / height of what the preview shows: wall above floor, or one of them alone.</summary>
        static float PictureAspect(DeepSpaceRig rig)
        {
            DeepSpaceMapping m = rig.Mapping;
            switch (rig.EditorPreviewSurfaces)
            {
                case DeepSpaceRig.PreviewSurfaces.WallOnly: return m.wallWidth / m.wallHeight;
                case DeepSpaceRig.PreviewSurfaces.FloorOnly: return m.floorWidth / m.floorDepth;
                case DeepSpaceRig.PreviewSurfaces.Room: return DeepSpaceRig.RoomViewAspect;
                default: return m.wallWidth / (m.wallHeight + m.floorDepth * m.wallWidth / m.floorWidth);
            }
        }

        // ---------------------------------------------------------------- drawing (screen pixels, y from the top)

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Visible) return;
            DeepSpaceRig rig = DeepSpace.Rig;
            float s = Scale;
            BuildStyles(s);
            string[] live = LiveRows();
            Layout(new Vector2(Screen.width, Screen.height), PictureAspect(rig), s, out Rect panel, out _, out bool column, stripNeeds);

            Fill(panel, KitPalette.Panel);
            bool roomView = rig.EditorPreviewSurfaces == DeepSpaceRig.PreviewSurfaces.Room;
            if (roomView) DrawRoomViewLine(rig, s);
            else if (column) DrawSurfaceNames(rig, panel, s);
            float pad = (column ? Padding : 16f) * s;
            var inside = new Rect(panel.x + pad, panel.y + pad, panel.width - pad * 2f, panel.height - pad * 2f);

            // the first line: what this panel is. Normal brightness, with a thin line under it.
            float headerBottom = Text(Header, headerStyle, inside.x, inside.y, inside.width) + 7f * s;
            Fill(new Rect(inside.x, headerBottom, inside.width, 1f), KitPalette.PanelBright);
            inside.yMin = headerBottom + 10f * s;

            DeepSpaceSimulator simulator = hintBar.Simulator;
            bool allKeys = simulator != null && simulator.IsActive && simulator.ShowHelp;
            bool sceneWords = hintBar.sceneHint.Length > 0;
            hintsBottom = 0f;
            if (column)
            {
                // top: the caption and the live rows (or the list of all keys). bottom: the hints, with a thin line above them.
                if (allKeys) DrawAllKeys(inside, s);
                else
                {
                    // leave out the least important parts until caption, live rows and hints fit below each other
                    float width = inside.width, height = inside.height;
                    HintPlan plan = PlanHints(PanelHints(), live.Length, sceneWords, hasChangeMe,
                        p => CaptionHeight(width, s, p.liveRows) + 18f * s + MeasureHints(p, width, s).height <= height);
                    float captionBottom = DrawCaption(inside, s, live, plan.liveRows);
                    HintText text = MeasureHints(plan, inside.width, s);
                    float hintsTop = Mathf.Max(inside.yMax - text.height, captionBottom + 18f * s);
                    DrawHints(text, inside.x, hintsTop, inside.width, s);
                    Fill(new Rect(inside.x, hintsTop - 12f * s, inside.width, 1f), KitPalette.PanelBright);
                }
            }
            else
            {
                // strip: the caption and the live rows on the left (56 %), the hints on the right
                float gap = 24f * s, left = Mathf.Round(inside.width * 0.56f);
                float captionBottom = DrawCaption(new Rect(inside.x, inside.y, left - gap, inside.height), s, live, live.Length);
                Fill(new Rect(inside.x + left - gap * 0.5f, inside.y, 1f, inside.height), KitPalette.PanelBright);
                var right = new Rect(inside.x + left, inside.y, inside.width - left, inside.height);
                if (allKeys) DrawAllKeys(right, s);
                else
                {
                    // the strip grows with its text (see stripNeeds), but only up to 55 % of the Game view's height
                    float room = Screen.height * 0.55f - right.y - Padding * s;
                    HintPlan plan = PlanHints(PanelHints(), 0, sceneWords, hasChangeMe, p => MeasureHints(p, right.width, s).height <= room);
                    hintsBottom = DrawHints(MeasureHints(plan, right.width, s), right.x, right.y, right.width, s);
                }
                // How high must the strip be for all of this? Update() uses the answer from the next frame on.
                stripNeeds = Mathf.Max(captionBottom, hintsBottom) + pad - panel.y;
            }
        }

        /// <summary>The keys of the panel: the shared list (KitHintBar.Hints) with the Editor's Tab key.</summary>
        List<(string key, string does)> PanelHints()
        {
            DeepSpaceSimulator sim = hintBar.Simulator;
            bool dataKey = DeepSpace.Rig == null || DeepSpace.Rig.Settings.showDebugUi != 0;
            return KitHintBar.Hints(sim != null && sim.IsActive, dataKey, editor: true);
        }

        /// <summary>
        /// The three caption lines, then the first <paramref name="liveCount"/> of the example's live rows. The thing to
        /// try is the biggest and brightest text: it is what you should do next. Returns the y just below what was drawn.
        /// </summary>
        float DrawCaption(Rect area, float s, string[] live, int liveCount)
        {
            float y = area.y;
            if (hintBar.CaptionTitle.Length > 0) y = Text(hintBar.CaptionTitle, titleStyle, area.x, y, area.width) + 6f * s;
            if (hintBar.CaptionSentence.Length > 0) y = Text(hintBar.CaptionSentence, sentenceStyle, area.x, y, area.width) + 10f * s;
            if (hintBar.CaptionTry.Length > 0) y = Text(hintBar.CaptionTry, tryStyle, area.x, y, area.width);
            liveCount = Mathf.Min(liveCount, live.Length);
            if (liveCount > 0)
            {
                if (liveCount < live.Length) System.Array.Resize(ref live, liveCount);
                y = DrawLiveRows(live, area.x, y + 12f * s, area.width, s);
            }
            return y;
        }

        /// <summary>The height in pixels that <see cref="DrawCaption"/> needs, with <paramref name="liveCount"/> live rows.</summary>
        float CaptionHeight(float width, float s, int liveCount)
        {
            float h = 0f;
            if (hintBar.CaptionTitle.Length > 0) h += titleStyle.CalcHeight(new GUIContent(hintBar.CaptionTitle), width) + 6f * s;
            if (hintBar.CaptionSentence.Length > 0) h += sentenceStyle.CalcHeight(new GUIContent(hintBar.CaptionSentence), width) + 10f * s;
            if (hintBar.CaptionTry.Length > 0) h += tryStyle.CalcHeight(new GUIContent(hintBar.CaptionTry), width);
            if (liveCount > 0) h += 12f * s + liveCount * LiveRowHeight * s;
            return h;
        }

        /// <summary>
        /// The live rows, one below the other. Rows with tabs are table rows: every cell starts where its column starts,
        /// and a column is as wide as its widest cell. Returns the y just below the last row.
        /// </summary>
        float DrawLiveRows(string[] rows, float x, float y, float width, float s)
        {
            // how wide is each column of the table? (rows without a tab are plain lines and do not count)
            var columnWidths = new List<float>();
            foreach (string row in rows)
            {
                if (row.IndexOf('\t') < 0) continue;
                string[] cells = row.Split('\t');
                for (int c = 0; c < cells.Length; c++)
                {
                    float cellWidth = liveStyle.CalcSize(new GUIContent(cells[c])).x;
                    if (c == columnWidths.Count) columnWidths.Add(cellWidth);
                    else columnWidths[c] = Mathf.Max(columnWidths[c], cellWidth);
                }
            }
            // the columns share the free width as gaps, but never more than 16 pixels between two columns
            float used = 0f;
            foreach (float w in columnWidths) used += w;
            float gap = columnWidths.Count > 1 ? Mathf.Clamp((width - used) / (columnWidths.Count - 1), 4f * s, 16f * s) : 0f;

            foreach (string row in rows)
            {
                var line = new Rect(x, y, width, LiveRowHeight * s);
                if (row.IndexOf('\t') < 0) GUI.Label(line, row, liveStyle);
                else
                {
                    string[] cells = row.Split('\t');
                    float cellX = x;
                    for (int c = 0; c < cells.Length; c++)
                    {
                        GUI.Label(new Rect(cellX, y, columnWidths[c] + gap, LiveRowHeight * s), cells[c], liveStyle);
                        cellX += columnWidths[c] + gap;
                    }
                }
                y += LiveRowHeight * s;
            }
            return y;
        }

        /// <summary>The hint rows as they will be drawn: texts and their heights in pixels (see <see cref="MeasureHints"/>).</summary>
        struct HintText
        {
            public string intro, keys, does, footer;
            public float introHeight, tableHeight, footerHeight;
            public float height => introHeight + tableHeight + footerHeight;
        }

        /// <summary>
        /// Lays out the hints of <paramref name="plan"/> in two columns: the keys (white) and what they do (grey). A long
        /// "key" such as "Hold left mouse on floor" gets a row of its own, with what it does on the row below it.
        /// Small last lines: the scene's few words and the reminder about Play mode (examples with "Parameters").
        /// </summary>
        HintText MeasureHints(HintPlan plan, float width, float s)
        {
            float keyColumn = KeyColumn * s;
            var t = new HintText { intro = "", keys = "", does = "" };
            foreach ((string key, string what) in plan.hints)
            {
                if (hintStyle.CalcSize(new GUIContent(key)).x > keyColumn - 8f * s) t.intro += key + "\n" + KitPalette.Tint(what, KitPalette.TextDim) + "\n";
                else { t.keys += key + "\n"; t.does += what + "\n"; }
            }
            t.intro = t.intro.TrimEnd('\n'); t.keys = t.keys.TrimEnd('\n'); t.does = t.does.TrimEnd('\n');
            string sceneWords = plan.sceneWords ? hintBar.sceneHint : "", note = plan.note ? PlayModeNote : "";
            t.footer = sceneWords.Length > 0 && note.Length > 0 ? sceneWords + "\n" + note : sceneWords + note;
            t.introHeight = t.intro.Length > 0 ? hintStyle.CalcHeight(new GUIContent(t.intro), width) + 6f * s : 0f;
            t.tableHeight = hintStyle.CalcHeight(new GUIContent(t.keys), keyColumn);
            t.footerHeight = t.footer.Length > 0 ? smallStyle.CalcHeight(new GUIContent(t.footer), width) + 6f * s : 0f;
            return t;
        }

        /// <summary>
        /// Draws the hint rows (the same keys as the hint line on the floor's far edge, plus Tab) with their top at
        /// <paramref name="top"/>. Returns the y just below them.
        /// </summary>
        float DrawHints(HintText t, float x, float top, float width, float s)
        {
            float keyColumn = KeyColumn * s;
            float y = top;
            hintStyle.normal.textColor = KitPalette.Text;
            if (t.intro.Length > 0) y = Text(t.intro, hintStyle, x, y, width) + 6f * s;
            Text(t.keys, hintStyle, x, y, keyColumn);
            hintStyle.normal.textColor = KitPalette.TextDim;
            y = Text(t.does, hintStyle, x + keyColumn, y, width - keyColumn);
            if (t.footer.Length > 0) y = Text(t.footer, smallStyle, x, y + 6f * s, width);
            return y;
        }

        /// <summary>
        /// The small words WALL and FLOOR in the black gap left of the two pictures (only if the gap is wide enough),
        /// each next to the middle of its picture. In the picture itself these names are too small to read.
        /// </summary>
        void DrawSurfaceNames(DeepSpaceRig rig, Rect panel, float s)
        {
            foreach (Camera surface in new[] { rig.WallCamera, rig.FloorCamera })
            {
                if (surface == null || !surface.enabled) continue;
                Rect picture = surface.pixelRect; // pixels, y from the bottom
                float gap = picture.x - panel.xMax;
                if (gap < 40f * s) continue;
                string surfaceName = surface == rig.WallCamera ? "WALL" : "FLOOR";
                float middle = Screen.height - picture.center.y; // y from the top
                GUI.Label(new Rect(panel.xMax, middle - 10f * s, gap - 10f * s, 20f * s), surfaceName, nameStyle);
            }
        }

        /// <summary>
        /// Room view: one small line under the room that says what you are looking at
        /// (<see cref="KitRoomPreview.Explanation"/>). It is written into the dark band below the floor's near edge.
        /// </summary>
        void DrawRoomViewLine(DeepSpaceRig rig, float s)
        {
            Rect room = rig.EditorRoomRect; // fractions of the Game view, y from the bottom
            float width = Mathf.Min(room.width * Screen.width - 24f * s, 560f * s);
            if (width < 200f * s) return;
            var content = new GUIContent(KitRoomPreview.Explanation + "  Tab = next view.");
            float height = roomLineStyle.CalcHeight(content, width);
            float bottom = Screen.height * (1f - room.y) - 8f * s; // y from the top
            GUI.Label(new Rect((room.x + room.width * 0.5f) * Screen.width - width * 0.5f, bottom - height, width, height), content, roomLineStyle);
        }

        /// <summary>The list of all keys (F1), the same rows as the list on the floor, one key per row.</summary>
        void DrawAllKeys(Rect area, float s)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < KitHintBar.KeyTopics.Length; i++)
            {
                if (i > 0) text.Append('\n');
                text.Append(KitPalette.Tint("<b>" + KitHintBar.KeyTopics[i] + "</b>", KitPalette.Text)).Append('\n');
                text.Append(KitHintBar.KeyRows[i].Replace(KitHintBar.Separator, "\n"));
            }
            text.Append('\n').Append(KitPalette.Tint("<b>Unity Editor</b>", KitPalette.Text)).Append("\nTab = " + KitHintBar.TabWords);
            Text(text.ToString(), hintStyle, area.x, area.y, area.width);
        }

        /// <summary>Draws wrapped text with its top-left corner at (x, y) and returns the y just below it.</summary>
        static float Text(string text, GUIStyle style, float x, float y, float width)
        {
            var content = new GUIContent(text);
            float height = style.CalcHeight(content, width);
            GUI.Label(new Rect(x, y, width, height), content, style);
            return y + height;
        }

        static void Fill(Rect area, Color color)
        {
            GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
        }

        void BuildStyles(float s)
        {
            if (titleStyle != null && Mathf.Approximately(builtForScale, s)) return;
            builtForScale = s;
            titleStyle = Style(TitleSize, KitPalette.TextDim, s);
            sentenceStyle = Style(SentenceSize, KitPalette.Text, s);
            tryStyle = Style(TrySize, Color.white, s);
            hintStyle = Style(HintSize, KitPalette.TextDim, s);
            smallStyle = Style(SmallSize, KitPalette.TextDim, s);
            headerStyle = Style(HeaderSize, KitPalette.Text, s);
            liveStyle = Style(LiveSize, KitPalette.Text, s);
            liveStyle.wordWrap = false; // one row = one line
            liveStyle.alignment = TextAnchor.MiddleLeft;
            nameStyle = Style(SmallSize, KitPalette.TextDim, s);
            nameStyle.alignment = TextAnchor.MiddleRight;
            nameStyle.wordWrap = false;
            roomLineStyle = Style(SmallSize, KitPalette.TextDim, s);
            roomLineStyle.alignment = TextAnchor.LowerCenter;
        }

        static GUIStyle Style(int size, Color color, float s)
        {
            var style = new GUIStyle
            {
                font = KitDraw.Font,
                fontSize = Mathf.RoundToInt(size * s),
                wordWrap = true,
                richText = true,
                alignment = TextAnchor.UpperLeft,
            };
            style.normal.textColor = color;
            return style;
        }
    }
}
