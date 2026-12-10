// Deep Space 8K Unity Starter Kit
// On-screen data display ("HUD"): is tracking data arriving, and where is every person?
// Hidden until you press H. Shown in the top-left corner of the wall picture.
//
// Exhibitions: with "showDebugUi": 0 in the settings file the plain H key is switched off (nobody opens the display
// by accident in front of an audience). Ctrl + H still shows and hides it: that is the technician's key, to check on
// site that tracking data arrives. With 1 (the default) H shows and hides it.
// "technicianKeys": 0 in the settings file of a built app switches plain H and Ctrl + H off (opening hours).
//
// What it shows, in plain words:
//   * one status line: "Receiving tracking data ✓", "No tracking data yet" or "Tracking data stopped 3 s ago"
//   * how many people are on the floor (and how many of them are simulated)
//   * a table with one row per person: number, x and z in metres, speed in metres per second
//       x = metres right of the floor centre, z = metres towards the wall
//   * one small "details" line for technicians (network port, messages per second, problems), and under it the
//     few lines an example adds for technicians (liveNote; example 02: the raw values of its cross)
// Everything else (raw ids, headings, distances ...) is drawn in example 04, the Data Inspector.
//
// It is built from code (no prefab needed) with Unity UI and the built-in font.

using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSpaceKit
{
    [AddComponentMenu("Deep Space Kit/Deep Space HUD")]
    public class DeepSpaceHud : MonoBehaviour
    {
        [Tooltip("Key that shows/hides the data display.")]
        public KeyCode toggleKey = KeyCode.H;
        [Tooltip("Maximum number of people listed in the table.")]
        [Range(1, 30)] public int maxRows = 10;
        [Tooltip("Text refreshes per second (lower = cheaper).")]
        [Range(1, 30)] public float refreshRate = 10f;
        [Tooltip("One line under the title: what the current example is about (set by the example).")]
        [TextArea] public string sceneNote = "";
        [Tooltip("Start hidden (press H to show). Off: the display is visible from the start. With \"showDebugUi\": 0 in the settings file it stays hidden until Ctrl + H.")]
        public bool startHidden = true;

        /// <summary>
        /// A few lines that an example adds at the bottom of the display while it runs ("\n" between lines),
        /// for values that are too technical for the wall. Example 02 puts the raw tracking values of its cross here.
        /// </summary>
        [System.NonSerialized] public string liveNote = "";

        // Four columns only: who, where (two numbers), how fast.
        const int ColumnCount = 4;
        static readonly string[] ColumnTitles = { "#", "x m", "z m", "speed m/s" };
        static readonly float[] ColumnWidths = { 90, 130, 130, 190 };

        // Text sizes in canvas pixels (the canvas is 1920 wide, so 28 is about 1.5 % of the wall's width).
        const int TitleSize = 34, BodySize = 28, SmallSize = 22;

        // Colours for rich text tags, taken from the kit palette (KitPalette) so the HUD matches everything else.
        static readonly string Dim = KitPalette.ToHex(KitPalette.TextDim);
        static readonly string Good = KitPalette.ToHex(KitPalette.Good);
        static readonly string Warn = KitPalette.ToHex(KitPalette.Warning);

        Canvas canvas;
        GameObject panel;
        Text header, details;
        readonly Text[] columns = new Text[ColumnCount];
        float nextRefresh;
        readonly StringBuilder sb = new StringBuilder(512);
        readonly StringBuilder[] col = new StringBuilder[ColumnCount];

        void Start()
        {
            for (int i = 0; i < col.Length; i++) col[i] = new StringBuilder(128);
            Build();
            panel.SetActive(!startHidden && Allowed);
        }

        void Update()
        {
            // H = show / hide. Ctrl + H does the same and also works with "showDebugUi": 0 (the technician's key).
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (Input.GetKeyDown(toggleKey)) Toggle(technicianKey: ctrl && DeepSpaceRig.TechnicianKeysActive);

            // Follow the wall camera's display (it can change when the layout is applied).
            if (DeepSpace.Rig != null && DeepSpace.Rig.WallCamera != null)
                canvas.targetDisplay = DeepSpace.Rig.WallCamera.targetDisplay;

            if (panel.activeSelf && Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 1f / refreshRate;
                Refresh();
            }
        }

        /// <summary>
        /// Does the plain H key work? Yes, unless the settings file says "showDebugUi": 0
        /// (the exhibition setting: H does nothing; only Ctrl + H, the technician's key, shows the display).
        /// </summary>
        // In a built app "technicianKeys": 0 switches plain H off too (opening hours: nobody at the keyboard changes anything).
        public bool Allowed => DeepSpace.Rig == null || (DeepSpace.Rig.Settings.showDebugUi != 0 && DeepSpace.Rig.TechnicianKeysWork);

        /// <summary>True while the data display is on screen.</summary>
        public bool Visible => panel != null && panel.activeSelf;

        /// <summary>
        /// What the H key does: show the display if it is hidden, hide it if it is shown. Does nothing with "showDebugUi": 0,
        /// unless <paramref name="technicianKey"/> is true (Ctrl + H).
        /// </summary>
        public void Toggle(bool technicianKey = false) => SetVisible(!Visible, technicianKey);

        /// <summary>Shows or hides the HUD panel. With "showDebugUi": 0 it stays hidden, unless <paramref name="technicianKey"/> is true (Ctrl + H).</summary>
        public void SetVisible(bool visible, bool technicianKey = false)
        {
            if (panel == null) return;
            visible = visible && (Allowed || technicianKey);
            panel.SetActive(visible);
            if (visible) nextRefresh = 0f; // fill in the texts in the next frame
        }

        void Refresh()
        {
            DeepSpaceTracking tracking = DeepSpace.Tracking;
            DeepSpaceSimulator sim = FindSimulator();
            bool simulatorOn = sim != null && sim.IsActive;

            // ---- title, scene note, status, people count
            sb.Clear();
            sb.Append("<size=").Append(TitleSize).Append("><b>Data</b></size>\n");
            if (!string.IsNullOrEmpty(sceneNote)) sb.Append("<color=#" + Dim + ">").Append(Sanitize(sceneNote)).Append("</color>\n");
            if (tracking != null)
            {
                sb.Append(StatusLine(tracking, simulatorOn ? sim.SimulatedCount : 0)).Append('\n');
                // the result of the technician's self-test (Ctrl + T), once it has been run
                string selfTest = tracking.SelfTest.Line;
                if (selfTest.Length > 0)
                    sb.Append("<color=#").Append(tracking.SelfTest.IsRunning ? Dim : tracking.SelfTest.IsGoodNews ? Good : Warn).Append('>')
                      .Append(Sanitize(selfTest, 200)).Append("</color>\n");
                sb.Append("People on the floor: <b>").Append(tracking.Count).Append("</b>");
                if (simulatorOn && sim.SimulatedCount > 0) sb.Append("  <color=#" + Dim + ">(").Append(sim.SimulatedCount).Append(" simulated)</color>");
            }
            header.text = sb.ToString();

            // ---- table: one row per person
            for (int i = 0; i < col.Length; i++) col[i].Clear().Append("<color=#" + Dim + ">").Append(ColumnTitles[i]).Append("</color>\n");
            if (tracking != null)
            {
                int rows = 0;
                foreach (Participant p in tracking.Participants)
                {
                    if (rows++ >= maxRows) break;
                    col[0].Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(p.Color)).Append("><b>").Append(p.Number).Append("</b></color>\n");
                    col[1].Append(p.FloorPosition.x.ToString("+0.0;-0.0")).Append('\n');
                    col[2].Append(p.FloorPosition.y.ToString("+0.0;-0.0")).Append('\n');
                    col[3].Append(p.Speed.ToString("0.0")).Append('\n');
                }
                if (tracking.Count > maxRows) col[0].Append("<color=#" + Dim + ">+").Append(tracking.Count - maxRows).Append("</color>");
            }
            for (int i = 0; i < columns.Length; i++) columns[i].text = col[i].ToString();

            sb.Clear();
            if (tracking != null) sb.Append(DetailsLine(tracking));
            // where the settings came from ("Settings: file"); a broken file is shown in the warning colour
            if (DeepSpace.Rig != null) sb.Append(sb.Length > 0 ? "\n" : "").Append(SettingsLine(DeepSpace.Rig.SettingsSummary, DeepSpace.Rig.SettingsFileBroken));
            if (!string.IsNullOrEmpty(liveNote))
                foreach (string line in liveNote.Split('\n')) sb.Append(sb.Length > 0 ? "\n" : "").Append(Sanitize(line));
            details.text = sb.Length > 0 ? "<color=#" + Dim + ">" + sb + "</color>" : "";
        }

        /// <summary>The one status sentence: is data from the real tracking system arriving? (coloured for the panel)</summary>
        static string StatusLine(DeepSpaceTracking tracking, int simulatedPeople)
        {
            var listener = tracking.Listener;
            float silent = listener != null ? listener.SecondsSinceLastPacket : -1f;
            string text = StatusText(listener != null, silent, simulatedPeople);
            string colour = listener == null ? Warn : silent < 0f ? Dim : silent < 1f ? Good : Warn;
            return "<color=#" + colour + ">" + text + "</color>";
        }

        /// <summary>
        /// The status sentence as plain text. <paramref name="secondsSinceLastPacket"/>: seconds since the last
        /// network message, negative = never. A tracker that keeps sending (also empty "alive" frames when nobody is on the
        /// floor) gives "Receiving tracking data ✓"; one that only sends while people move gives "stopped N s ago" on an
        /// empty floor. When nothing came from the network but the simulator has people, the sentence says so, so
        /// "No tracking data yet" above "People on the floor: 3" does not look like a contradiction.
        /// </summary>
        public static string StatusText(bool listening, float secondsSinceLastPacket, int simulatedPeople)
        {
            if (!listening) return "Not listening for tracking data";
            if (secondsSinceLastPacket < 0f) return simulatedPeople > 0 ? "No tracking data yet (simulator only)" : "No tracking data yet";
            if (secondsSinceLastPacket < 1f) return "Receiving tracking data ✓";
            return "Tracking data stopped " + secondsSinceLastPacket.ToString("0") + " s ago";
        }

        /// <summary>The small line for technicians: where we listen, how much arrives, and any problems (counted, in words).</summary>
        static string DetailsLine(DeepSpaceTracking tracking)
        {
            var listener = tracking.Listener;
            if (listener == null) return "details: " + Sanitize(tracking.Status);

            string line = "details: network port " + tracking.ListeningPort + " · " + tracking.PacketsPerSecond.ToString("0") + " messages per second";
            int unreadable = listener.ParseErrors + listener.DroppedMessages + tracking.HandlerErrors;
            int missed = tracking.NetworkTracker != null ? tracking.NetworkTracker.MissedFrames : 0;
            if (unreadable > 0) line += " · " + unreadable + " unreadable";
            if (missed > 0) line += " · " + missed + " missed";
            if (tracking.IgnoredOverCapacity > 0) line += " · " + tracking.IgnoredOverCapacity + " people over the limit";
            return line;
        }

        /// <summary>
        /// The line that says where the settings came from: "Settings: file", or (in the warning colour)
        /// "Settings: BROKEN FILE – using built-in values" when the settings file has a typo. See DeepSpaceRig.SettingsSummary.
        /// </summary>
        public static string SettingsLine(string summary, bool broken)
        {
            string line = "Settings: " + Sanitize(summary);
            return broken ? "<color=#" + Warn + ">" + line + "</color>" : line;
        }

        /// <summary>
        /// Makes any text safe to show in the HUD: control characters (line breaks, NUL, ...) become spaces,
        /// the angle brackets become ‹ › (so the text cannot be read as a rich text tag and break the display),
        /// and very long texts are cut. Use it for every string that comes from outside (error messages, names).
        /// </summary>
        public static string Sanitize(string text, int maxLength = 160)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var clean = new StringBuilder(Mathf.Min(text.Length, maxLength) + 1);
            foreach (char c in text)
            {
                if (clean.Length >= maxLength) { clean.Append('…'); break; }
                if (c == '<') clean.Append('‹');
                else if (c == '>') clean.Append('›');
                else if (char.IsControl(c)) clean.Append(' ');
                else clean.Append(c);
            }
            return clean.ToString().Trim();
        }

        DeepSpaceSimulator cachedSim;
        DeepSpaceSimulator FindSimulator()
        {
            if (cachedSim == null) cachedSim = FindFirstObjectByType<DeepSpaceSimulator>();
            return cachedSim;
        }

        // ---------------------------------------------------------------- UI construction

        void Build()
        {
            var canvasGo = new GameObject("HUD Canvas (generated)");
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0f; // scale with width, so stacked (16:18) and dual (16:9) look the same size

            // The panel: top-left corner of the wall picture (in the stacked layout the wall is the top half of the window).
            panel = new GameObject("Panel");
            panel.transform.SetParent(canvasGo.transform, false);
            var prt = panel.AddComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = new Vector2(36f, -36f);
            prt.sizeDelta = new Vector2(820f, 400f);
            panel.AddComponent<Image>().color = KitPalette.WithAlpha(KitPalette.Night, 0.92f);
            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(36, 30, 24, 26);
            layout.spacing = 14f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = true;
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            header = MakeText(panel.transform, "Header", BodySize, TextAnchor.UpperLeft);

            var table = new GameObject("Table");
            table.transform.SetParent(panel.transform, false);
            table.AddComponent<RectTransform>();
            var row = table.AddComponent<HorizontalLayoutGroup>();
            row.childForceExpandWidth = false;
            row.childControlWidth = true;
            row.childControlHeight = true;
            for (int i = 0; i < columns.Length; i++)
            {
                columns[i] = MakeText(table.transform, ColumnTitles[i], BodySize, i == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight);
                columns[i].gameObject.AddComponent<LayoutElement>().preferredWidth = ColumnWidths[i];
            }

            details = MakeText(panel.transform, "Details", SmallSize, TextAnchor.UpperLeft);
        }

        static Text MakeText(Transform parent, string name, int size, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<Text>();
            t.font = KitDraw.Font;
            t.fontSize = size;
            t.supportRichText = true;
            t.alignment = anchor;
            t.color = KitPalette.Text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.2f;
            return t;
        }
    }
}
