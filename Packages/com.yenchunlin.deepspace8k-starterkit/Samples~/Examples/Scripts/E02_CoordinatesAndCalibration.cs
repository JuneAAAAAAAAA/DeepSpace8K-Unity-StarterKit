// Deep Space 8K Unity Starter Kit — Example 02: Coordinates & Calibration
//
// TWO JOBS, KEPT APART ON THE WALL
//   1. Positions (always shown): where a point on the floor is, in metres.
//   2. Calibration (on site only): line the tracking up so that a person's ring lands under their feet.
//      Normally just ONE quiet line, "Calibration: hold Shift". The full panel appears only while Shift is held,
//      while the calibration differs from the settings file ("CHANGED ..." stays visible), and for 5 s after Shift + P.
//
// WHAT YOU SEE (normal state)
//   Floor: a metre grid (the Room Guides) and a thin white cross, the PROBE. It follows the mouse over the
//          floor, or (without a mouse, as on site) the person with the lowest number on the floor.
//          The edge that touches the wall is a violet line (violet = the wall's colour).
//   Wall:  left,  the probe's position in two plain lines:
//                     6.4 m right of centre
//                     5.4 m in front of the wall
//          right, the caption, and below it the quiet calibration line.
//          The edge that touches the floor is a lime line (lime = the floor's colour).
//   The same point as numbers (x and z in metres, tracking values 0..1, floor pixel) is in the data display:
//   key H (in a venue build: Ctrl + H). While the data display is open, x and z are also written next to the cross.
//
// CHECK ON SITE (this works in a venue build that contains only your piece and this scene: Ctrl + 2 opens it)
//   * The picture that says WALL is on the wall, the one that says FLOOR is on the floor.
//     If not: swap wallCameraDisplayIndex and floorCameraDisplayIndex in the settings file.
//   * The violet edge of the floor picture touches the wall. If it is on the far side, the floor picture is turned around.
//
// THE COORDINATE SYSTEMS (see also DeepSpaceMapping.cs)
//   floor metres   x = right of the floor centre, z = towards the wall.  x -8..+8, z -4.5..+4.5
//   world (Unity)  the same point as a Vector3 (x, 0, z). 1 unit = 1 metre
//   tracking raw   what the tracking system sends (TUIO): two numbers from 0 to 1.
//                  first: left -> right. second: 0 at the wall .. 1 at the far edge
//   floor pixel    the pixel in a 3840 x 2160 floor picture, counted from its top-left corner
//
// CALIBRATION KEYS — they only work while you HOLD SHIFT, so that you cannot change the calibration by accident
// (the arrow keys alone move through the menu in Start Here).
//   On site: stand on a known spot, e.g. a grid crossing, and adjust until your ring matches.
//   Shift + arrow keys   move by 5 cm (up = towards the wall)     Shift + [ or ]   make smaller / bigger by 1 %
//   Shift + X            mirror left-right                        Shift + Y        mirror near-far
//   Shift + Backspace    back to the values of the settings file
//   Shift + P            save the values to a file: in a build CALIBRATION_<date-time>.txt next to the .exe (or, if
//                        that folder is read-only, in the Player.log folder); the wall says where for 5 s. The values
//                        also go to the Console / Player.log.
//   German / Austrian keyboard (QWERTZ): [ and ] need AltGr there, so Shift + - and + (also on the keypad) do the same.
//   X and Y are the keys with those letters printed on them (Unity follows the keyboard layout for letters).
// The changes are live but NOT saved to the file: the wall then says "CHANGED · not saved". They stay in use
// until the app is closed, also after Ctrl + 2 went back to your piece (DeepSpaceRig.KeepCalibrationForSession).
// Copy the saved values into the settings file to keep them for the next start.
//
// EXHIBITION MODE (a built app with "noCursor": 1): the probe never follows the (hidden) mouse, only a person.

using System.IO;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/02 Coordinates & Calibration")]
    public class E02_CoordinatesAndCalibration : MonoBehaviour
    {
        [Tooltip("Calibration step for Shift + arrow keys, in metres.")]
        public float offsetStep = 0.05f;
        [Tooltip("Calibration step for Shift + [ and ], as a fraction (0.01 = 1 %).")]
        public float scaleStep = 0.01f;
        [Tooltip("Floor picture size in pixels, used for the pixel readout (Deep Space input: 3840 x 2160 per surface).")]
        public Vector2Int surfacePixels = new Vector2Int(3840, 2160);

        // Wall layout, metres. Left block: where the probe is (job 1). Right block, below the caption: the calibration (job 2).
        const float LeftBlock = -7f, RightBlock = 1.4f;
        // the first position line stands level with the caption's title (top 0.7 m below the wall's top)
        const float WordsY = 8.09f;                                                          // left block
        const float CalibrationY = 4.95f, StateY = 4.35f, ValuesY = 3.75f, KeysY = 1.25f;    // right block
        const float LinePitch = 2.1f;   // distance from one text line to the next, in letter heights
        const float IdentityX = -3.5f;  // centre of the small "WALL · ..." / "FLOOR · ..." lines, metres left of the middle
        const float SharedEdgeWidth = 0.1f; // width of the coloured line where wall and floor meet, metres (as in example 01)
        const float EditorEdgePixels = 1.5f; // in the Editor's small preview the edge is about this many pixels wide

        DeepSpaceSimulator simulator;
        DeepSpaceHud hud;
        RoomGuides guides;

        // floor
        Transform probe;
        LineRenderer probeAcross, probeAlong;
        TextMesh probeText;
        LineRenderer edgeOnWall, edgeOnFloor;   // the coloured shared edge (see BuildIdentity, UpdateEdgeWidth)
        float edgeWidth;                        // its width right now, metres

        // wall
        TextMesh probeWords;                                       // the two position lines
        TextMesh probeMissing;                                     // shown instead while there is no probe
        TextMesh calibrationHint;                                  // the one quiet line
        Transform calibrationPanel;                                // the full panel (Shift held, or something changed)
        TextMesh calibrationState, calibrationWords, calibrationKeys;

        // After Shift + P the wall says for a few seconds where the file went (or that it failed).
        // Why: before, the result was only in the log, and the technician could not tell whether anything was saved.
        const float SaveMessageSeconds = 5f;
        string saveMessage = "";        // the lines shown instead of the values while the message is up
        bool saveFailed;                // shown in the warning colour
        float saveMessageUntil = -1f;   // Time.unscaledTime when the message goes away
        DeepSpaceSettingsData savedValues;  // the values the last good Shift + P wrote (null = none yet)

        void Start()
        {
            ExampleSetup.Apply("02 · Floor positions in metres from the centre.", KitPalette.WallBase, KitPalette.FloorBase);
            ExampleCaption.Show(transform, "02 · Coordinates & Calibration", "Floor positions in metres from the centre.", "Hold the mouse in a corner.");

            guides = FindFirstObjectByType<RoomGuides>();
            if (guides != null) guides.SetVisible(true);
            hud = FindFirstObjectByType<DeepSpaceHud>();

            BuildFloorProbe();
            BuildWallText();
            BuildIdentity();
            // The line above already says "WALL · ..." near the wall's bottom-left corner: the hint line's own
            // small "WALL" name right beside it would say it twice.
            if (KitHintBar.Instance != null) KitHintBar.Instance.SetWallNameVisible(false);
            PersonTags.Create(transform); // the usual ring and number under everybody's feet
        }

        void Update()
        {
            // "technicianKeys": 0 (built app, opening hours) switches the Shift calibration keys off too
            bool shift = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && DeepSpaceRig.TechnicianKeysActive;
            if (shift) HandleCalibrationKeys();
            // While Shift is held, the floor corners show the raw values the tracking system sends for them.
            if (guides != null) guides.showTrackingCorners = shift;

            UpdateProbe();
            UpdateCalibrationText(shift);
            UpdateEdgeWidth();
        }

        void OnDestroy()
        {
            KitHintBar.SetLive("");
            if (hud != null) hud.liveNote = "";
        }

        // ---------------------------------------------------------------- building

        void BuildFloorProbe()
        {
            probe = new GameObject("Probe").transform;
            probe.SetParent(transform, false);
            Color line = KitPalette.WithAlpha(KitPalette.Text, 0.7f);
            probeAcross = KitDraw.Line(probe, "across (constant z)", line, 0.025f, Surface.Floor);
            probeAlong = KitDraw.Line(probe, "along (constant x)", line, 0.025f, Surface.Floor);
            probeText = KitDraw.Label(probe, "Probe text", "", KitType.Caption, KitPalette.Text, Surface.Floor, TextAnchor.LowerLeft);
        }

        void BuildWallText()
        {
            // left: where is the probe? Two white lines in plain words (or one grey line while there is no probe)
            probeMissing = WallLabel("", LeftBlock, WordsY, KitType.Caption, KitPalette.TextDim);
            probeWords = WallLabel("", LeftBlock, WordsY, KitType.Body, KitPalette.Text);

            // right, below the caption: the calibration. Normally only this one quiet line ...
            calibrationHint = WallLabel("Calibration: hold Shift", RightBlock, CalibrationY, KitType.Caption, KitPalette.TextDim);

            // ... and the full panel, in the same place, while Shift is held / something is changed / Shift + P was pressed (see UpdateCalibrationText)
            calibrationPanel = new GameObject("Calibration panel").transform;
            calibrationPanel.SetParent(transform, false);
            WallLabel("Calibration", RightBlock, CalibrationY, KitType.Body, KitPalette.Text, FontStyle.Bold, calibrationPanel);
            calibrationState = WallLabel("", RightBlock, StateY, KitType.Caption, KitPalette.TextDim, FontStyle.Normal, calibrationPanel);
            calibrationWords = WallLabel("", RightBlock, ValuesY, KitType.Body, KitPalette.Text, FontStyle.Normal, calibrationPanel);
            // "- +" for German keyboards, where [ ] need AltGr; "P save the values to a file" = the docs' words.
            // Three short lines: two long ones would reach the wall's right edge (about 6.6 m of room here).
            calibrationKeys = WallLabel("Hold Shift:  arrows move  ·  [ ] or - + size  ·  X Y mirror\nBackspace: values from the file\nP: save the values to a file",
                RightBlock, KeysY, KitType.Caption, KitPalette.TextDim, FontStyle.Normal, calibrationPanel);
        }

        /// <summary>
        /// Which picture is which, and which way round the floor lies. A venue build often contains only
        /// the piece and this scene (not example 01), so the two checks of example 01 are repeated here in small:
        /// a name on each surface, and the shared edge in the OTHER surface's colour (the floor's edge at the wall is
        /// violet, the wall's edge at the floor is lime). These are drawn in exhibition mode too: that is when they are needed.
        /// </summary>
        void BuildIdentity()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float hw = m.floorWidth * 0.5f, hd = m.floorDepth * 0.5f;

            IdentityLine("WALL", "the floor starts at the lime edge", KitPalette.Wall, Surface.Wall, 0.5f);
            IdentityLine("FLOOR", "the wall stands at the violet edge", KitPalette.Floor, Surface.Floor, hd - 0.5f);

            float e = SharedEdgeWidth * 0.5f;
            edgeOnWall = KitDraw.Segment(transform, "shared edge (on the wall, floor colour)",
                KitDraw.OnSurface(Surface.Wall, -m.wallWidth * 0.5f, e, 6f), KitDraw.OnSurface(Surface.Wall, m.wallWidth * 0.5f, e, 6f),
                KitPalette.Floor, SharedEdgeWidth, Surface.Wall);
            edgeOnFloor = KitDraw.Segment(transform, "shared edge (on the floor, wall colour)",
                KitDraw.OnSurface(Surface.Floor, -hw, hd - e, 6f), KitDraw.OnSurface(Surface.Floor, hw, hd - e, 6f),
                KitPalette.Wall, SharedEdgeWidth, Surface.Floor);
            edgeOnWall.sortingOrder = edgeOnFloor.sortingOrder = 40; // after the hint line's grey seam: this edge must be seen
            edgeWidth = SharedEdgeWidth;
        }

        /// <summary>
        /// In the Unity Editor's small preview (wall and floor in one Game view) 10 cm are several pixels
        /// and the coloured edges look heavy, so there they are made about <see cref="EditorEdgePixels"/> pixels wide
        /// (never wider than 10 cm, never thinner than 2 cm). In the Deep Space, and in any build, they stay 10 cm.
        /// </summary>
        void UpdateEdgeWidth()
        {
            DeepSpaceRig rig = DeepSpace.Rig;
            float width = SharedEdgeWidth;
            if (rig != null && rig.WallCamera != null && KitEditorGuide.ShouldShow(Application.isEditor, rig.ActiveLayout)
                && rig.WallCamera.pixelWidth > 0)
            {
                float metresPerPixel = DeepSpace.Mapping.wallWidth / rig.WallCamera.pixelWidth;
                width = Mathf.Clamp(EditorEdgePixels * metresPerPixel, 0.02f, SharedEdgeWidth);
            }
            if (Mathf.Approximately(width, edgeWidth) || edgeOnWall == null) return;
            edgeWidth = width;
            DeepSpaceMapping m = DeepSpace.Mapping;
            float hw = m.floorWidth * 0.5f, hd = m.floorDepth * 0.5f, e = width * 0.5f;
            edgeOnWall.startWidth = edgeOnWall.endWidth = edgeOnFloor.startWidth = edgeOnFloor.endWidth = width;
            // keep each line's outer side on the seam
            edgeOnWall.SetPosition(0, KitDraw.OnSurface(Surface.Wall, -m.wallWidth * 0.5f, e, 6f));
            edgeOnWall.SetPosition(1, KitDraw.OnSurface(Surface.Wall, m.wallWidth * 0.5f, e, 6f));
            edgeOnFloor.SetPosition(0, KitDraw.OnSurface(Surface.Floor, -hw, hd - e, 6f));
            edgeOnFloor.SetPosition(1, KitDraw.OnSurface(Surface.Floor, hw, hd - e, 6f));
        }

        /// <summary>
        /// One small line: a square in the surface's colour, the surface's name in bold, and a few grey words.
        /// <paramref name="b"/> = the line's height on the wall, or its z on the floor (metres).
        /// </summary>
        void IdentityLine(string surfaceName, string words, Color color, Surface surface, float b)
        {
            const float square = 0.16f, gap = 0.14f;
            float nameWidth = KitDraw.TextWidth(surfaceName, KitType.Caption, FontStyle.Bold);
            float wordsWidth = KitDraw.TextWidth("  ·  " + words, KitType.Caption);
            float left = IdentityX - (square + gap + nameWidth + wordsWidth) * 0.5f;

            KitDraw.Rect(transform, surfaceName + " square", new Vector2(square, square), color, surface)
                .transform.position = KitDraw.OnSurface(surface, left + square * 0.5f, b, 12f);
            TextMesh nameText = KitDraw.Label(transform, surfaceName + " name", surfaceName, KitType.Caption, KitPalette.Text, surface, TextAnchor.MiddleLeft, FontStyle.Bold);
            nameText.transform.position = KitDraw.OnSurface(surface, left + square + gap, b, 12f);
            TextMesh wordsText = KitDraw.Label(transform, surfaceName + " words", "  ·  " + words, KitType.Caption, KitPalette.TextDim, surface, TextAnchor.MiddleLeft);
            wordsText.transform.position = KitDraw.OnSurface(surface, left + square + gap + nameWidth, b, 12f);
        }

        /// <summary>A left-aligned label on the wall. (x, y) = its left end and the middle of its first line, in metres.</summary>
        TextMesh WallLabel(string text, float x, float y, float height, Color color, FontStyle style = FontStyle.Normal, Transform parent = null)
        {
            TextMesh t = KitDraw.Label(parent != null ? parent : transform, text.Length > 0 ? text : "text", text, height, color, Surface.Wall, TextAnchor.UpperLeft, style);
            t.lineSpacing = LinePitch / 1.61f; // 1.61 = line pitch of the kit font per letter height
            t.transform.position = KitDraw.OnSurface(Surface.Wall, x, y + height * 0.8f);
            return t;
        }

        // ---------------------------------------------------------------- probe

        /// <summary>
        /// Where is the probe? The mouse, if it is over the floor view (and the simulator's mouse control is on);
        /// otherwise the person with the lowest number on the floor (on site there is usually no mouse over the floor).
        /// In exhibition mode (a built app with "noCursor": 1) the mouse is hidden and never counts.
        /// Returns false if there is neither. <paramref name="person"/> is null when the probe is the mouse.
        /// </summary>
        bool TryGetProbe(out Vector2 floor, out Participant person)
        {
            person = null;
            if (simulator == null) simulator = FindFirstObjectByType<DeepSpaceSimulator>();
            bool mouseCounts = simulator != null && simulator.IsActive && simulator.mouseControl
                               && (DeepSpace.Rig == null || !DeepSpace.Rig.ExhibitionMode);
            if (mouseCounts && simulator.TryMouseFloor(out floor)) return true;
            if (DeepSpace.Participants.Count > 0)
            {
                // the person with the lowest number: the one who has been on the floor the longest
                foreach (Participant p in DeepSpace.Participants)
                    if (person == null || p.Number < person.Number) person = p;
                floor = person.FloorPosition;
                return true;
            }
            floor = default;
            return false;
        }

        void UpdateProbe()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            bool hasProbe = TryGetProbe(out Vector2 floor, out Participant person);
            probe.gameObject.SetActive(hasProbe);
            if (!hasProbe)
            {
                probeMissing.text = "Move the mouse over the floor, or step onto it.";
                probeWords.text = "";
                KitHintBar.SetLive("Move the mouse over the floor.");
                if (hud != null) hud.liveNote = "";
                return;
            }

            // The same point in the other coordinate systems (all conversions come from DeepSpaceMapping).
            Vector2 tracking = m.FloorToTracking(floor);              // raw 0..1, second value = 0 at the wall edge
            Vector2 pixel = m.FloorToPixel(floor, surfacePixels);     // pixel in the floor picture
            float distanceToWall = m.WallZ - floor.y;                 // metres

            // floor: a cross over the whole floor. The two numbers next to the point only while the data
            // display (H) is open: the normal view shows the point in plain words on the wall, the numbers are for checking.
            float hw = m.floorWidth * 0.5f, hd = m.floorDepth * 0.5f;
            probeAcross.SetPosition(0, KitDraw.OnSurface(Surface.Floor, -hw, floor.y, 14f));
            probeAcross.SetPosition(1, KitDraw.OnSurface(Surface.Floor, hw, floor.y, 14f));
            probeAlong.SetPosition(0, KitDraw.OnSurface(Surface.Floor, floor.x, -hd, 14f));
            probeAlong.SetPosition(1, KitDraw.OnSurface(Surface.Floor, floor.x, hd, 14f));
            probeText.gameObject.SetActive(hud != null && hud.Visible);
            // always a dot (also on a German Windows), so the numbers match the docs and the settings file
            probeText.text = string.Format(System.Globalization.CultureInfo.InvariantCulture, "x {0:+0.00;-0.00}   z {1:+0.00;-0.00} m", floor.x, floor.y);
            // keep the numbers inside the floor: they move to the other side of the point near the right or the wall edge
            bool leftSide = floor.x > hw - 3f, below = floor.y > hd - 1f;
            // ... and below the point when they would otherwise cover the row of metre numbers just under the centre line (z = -0.2)
            if (floor.y > -1.0f && floor.y < -0.4f) below = true;
            probeText.anchor = below ? (leftSide ? TextAnchor.UpperRight : TextAnchor.UpperLeft) : (leftSide ? TextAnchor.LowerRight : TextAnchor.LowerLeft);
            probeText.transform.position = KitDraw.OnSurface(Surface.Floor, floor.x + (leftSide ? -0.15f : 0.15f), floor.y + (below ? -0.4f : 0.4f), 16f);

            // wall: the same point in two plain lines (the Unity Editor's text panel repeats them in a readable size)
            // no line about what the cross follows: the cross itself shows it (mouse, or that person's ring)
            probeMissing.text = "";
            // under 5 cm from the centre line the text would read "0.0 m left of centre": say "At the centre" instead
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string across = Mathf.Abs(floor.x) < 0.05f ? "At the centre"
                : string.Format(inv, "{0:0.0} m {1} of centre", Mathf.Abs(floor.x), floor.x >= 0f ? "right" : "left");
            string twoLines = across + string.Format(inv, "\n{0:0.0} m in front of the wall", distanceToWall);
            probeWords.text = twoLines;
            KitHintBar.SetLive(twoLines);

            // data display (H, in a venue build Ctrl + H): the same point as raw numbers, for programmers and technicians
            if (hud != null)
                hud.liveNote =
                    $"cross: x {floor.x:+0.00;-0.00} m   z {floor.y:+0.00;-0.00} m   ·   tracking sends {tracking.x:0.000}, {tracking.y:0.000}\n" +
                    $"floor pixel {pixel.x:0}, {pixel.y:0} of {surfacePixels.x} × {surfacePixels.y}";
        }

        // ---------------------------------------------------------------- calibration

        /// <summary>Called only while Shift is held (see Update).</summary>
        void HandleCalibrationKeys()
        {
            DeepSpaceRig rig = DeepSpace.Rig;
            if (rig == null) return;
            DeepSpaceSettingsData s = rig.Settings;
            bool changed = true; // set to false below if no calibration key was pressed in this frame

            if (Input.GetKeyDown(KeyCode.X)) s.flipX = s.flipX != 0 ? 0 : 1;
            else if (Input.GetKeyDown(KeyCode.Y)) s.flipY = s.flipY != 0 ? 0 : 1;
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) s.offsetXMeters -= offsetStep;
            else if (Input.GetKeyDown(KeyCode.RightArrow)) s.offsetXMeters += offsetStep;
            else if (Input.GetKeyDown(KeyCode.UpArrow)) s.offsetYMeters += offsetStep;   // towards the wall
            else if (Input.GetKeyDown(KeyCode.DownArrow)) s.offsetYMeters -= offsetStep;
            else if (SmallerKeyDown()) { s.scaleX = StepScale(s.scaleX, -scaleStep); s.scaleY = StepScale(s.scaleY, -scaleStep); }
            else if (BiggerKeyDown()) { s.scaleX = StepScale(s.scaleX, scaleStep); s.scaleY = StepScale(s.scaleY, scaleStep); }
            else changed = false;

            // The changed values stay in use when Ctrl + 2 goes back to the piece (every scene has its own rig,
            // which would otherwise read the settings file again). They are still not written to the file.
            if (changed) rig.KeepCalibrationForSession();

            DeepSpaceSettingsData file = rig.FileSettings;
            if (Input.GetKeyDown(KeyCode.Backspace) && file != null)
            {
                // back to the values of the settings file
                s.flipX = file.flipX; s.flipY = file.flipY;
                s.scaleX = file.scaleX; s.scaleY = file.scaleY;
                s.offsetXMeters = file.offsetXMeters; s.offsetYMeters = file.offsetYMeters;
                DeepSpaceRig.ForgetSessionCalibration();
            }
            if (Input.GetKeyDown(KeyCode.P))
            {
                Debug.Log("[DeepSpaceKit] Paste into DeepSpaceSettings.txt:\n" + DeepSpaceRig.CalibrationPasteText(s) + "\n" + DeepSpaceRig.PasteCommaNote);
                // in a built app also save the values to CALIBRATION_<date-time>.txt next to the .exe (or in the
                // Player.log folder when the app's folder is read-only), so the technician does not have to find Player.log.
                // The wall shows the result for a few seconds (see UpdateCalibrationText).
                string appFolder = DeepSpaceRig.AppFolder;
                string fallbackFolder = appFolder != null ? Application.persistentDataPath : null;
                string savedPath = SaveCalibration(appFolder, fallbackFolder, System.DateTime.Now, s, out saveMessage, out saveFailed);
                savedValues = savedPath != null ? s.Clone() : null;
                saveMessageUntil = Time.unscaledTime + SaveMessageSeconds;
            }
        }

        /// <summary>
        /// Shift + [, or the keys that do the same on a German / Austrian keyboard (QWERTZ), where [ needs AltGr:
        /// Shift + - (the minus key) or the keypad -.
        /// </summary>
        static bool SmallerKeyDown() =>
            Input.GetKeyDown(KeyCode.LeftBracket) || Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus);

        /// <summary>Shift + ], or on a German keyboard Shift + + (Unity calls that key Plus or Equals), or the keypad +.</summary>
        static bool BiggerKeyDown() =>
            Input.GetKeyDown(KeyCode.RightBracket) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.Equals)
            || Input.GetKeyDown(KeyCode.KeypadPlus);

        /// <summary>
        /// What Shift + P does with the file, and what the wall says about it. Kept free of keys and scene
        /// objects so a test can call it.
        ///   appFolder null (the Unity Editor): no file, the values are only in the Console.
        ///   Otherwise CALIBRATION_&lt;date-time&gt;.txt in appFolder (next to the .exe). If that folder cannot be written to
        ///   (e.g. a protected Program Files folder), the same file in fallbackFolder (Application.persistentDataPath, the
        ///   folder that also holds Player.log), and the message names that folder.
        /// Returns the file's full path, or null. <paramref name="message"/> = the lines for the wall; <paramref name="failed"/>
        /// = true when nothing could be written in a built app.
        /// </summary>
        public static string SaveCalibration(string appFolder, string fallbackFolder, System.DateTime when, DeepSpaceSettingsData s,
            out string message, out bool failed)
        {
            failed = false;
            if (appFolder == null)
            {
                message = "In the Editor the values are in the Console:\npaste them into the settings file.";
                return null;
            }

            string path = DeepSpaceRig.WriteCalibrationFile(appFolder, when, s, out string error);
            if (path != null)
            {
                Debug.Log("[DeepSpaceKit] Calibration values saved to " + path);
                message = "Saved to " + Path.GetFileName(path) + "\nnext to the app:\npaste into the settings file.";
                return path;
            }

            Debug.LogWarning($"[DeepSpaceKit] Could not write the calibration file in {appFolder} ({error}). Trying the Player.log folder.");
            if (fallbackFolder != null)
            {
                path = DeepSpaceRig.WriteCalibrationFile(fallbackFolder, when, s, out string fallbackError);
                if (path != null)
                {
                    Debug.Log("[DeepSpaceKit] Calibration values saved to " + path + " (the app's folder is read-only)");
                    message = "Saved to " + Path.GetFileName(path) + "\nin the Player.log folder\n(the app's folder is read-only):\n" +
                              BreakLongPath(fallbackFolder, 44) + "\npaste into the settings file.";
                    return path;
                }
                error = fallbackError;
            }

            Debug.LogWarning($"[DeepSpaceKit] Could not write the calibration file ({error}). Copy the values from this log: search for \"Paste into\".");
            failed = true;
            message = "Could not write the file: see Player.log\n(search for \"Paste into\").";
            return null;
        }

        /// <summary>
        /// Splits a long folder path into lines of about <paramref name="maxChars"/> characters, after a \ or /,
        /// so it fits on the wall (a TextMesh does not wrap by itself, and a path has no spaces to wrap at).
        /// </summary>
        public static string BreakLongPath(string path, int maxChars)
        {
            var lines = new System.Text.StringBuilder();
            int lineStart = 0, lastBreak = -1;
            for (int i = 0; i < path.Length; i++)
            {
                if (path[i] == '\\' || path[i] == '/') lastBreak = i;
                if (i - lineStart >= maxChars && lastBreak > lineStart)
                {
                    lines.Append(path, lineStart, lastBreak + 1 - lineStart).Append('\n');
                    lineStart = lastBreak + 1;
                }
            }
            lines.Append(path, lineStart, path.Length - lineStart);
            return lines.ToString();
        }

        /// <summary>Smallest and largest size factor the Shift + [ / ] keys can reach (0.5 = half size, 2 = double size).</summary>
        public const float MinScale = 0.5f, MaxScale = 2f;

        /// <summary>
        /// One Shift + [ or ] step of a size factor, kept between <see cref="MinScale"/> and <see cref="MaxScale"/>.
        /// Why: holding [ for a while used to reach 0 (which the kit reads as "1", so the picture jumped) or negative values
        /// (a mirrored picture). A value from the settings file outside that range is left alone until a step brings it back inside.
        /// </summary>
        public static float StepScale(float scale, float step)
        {
            float next = scale + step;
            if (step < 0f && next < MinScale) return Mathf.Min(scale, MinScale); // stop at 0.5 (or stay where the file put it)
            if (step > 0f && next > MaxScale) return Mathf.Max(scale, MaxScale); // stop at 2
            return next;
        }

        /// <summary>True if the live calibration differs from the one in the settings file.</summary>
        static bool CalibrationChanged(DeepSpaceSettingsData s, DeepSpaceSettingsData file)
        {
            return file != null && (s.flipX != file.flipX || s.flipY != file.flipY ||
                   !Mathf.Approximately(s.scaleX, file.scaleX) || !Mathf.Approximately(s.scaleY, file.scaleY) ||
                   !Mathf.Approximately(s.offsetXMeters, file.offsetXMeters) || !Mathf.Approximately(s.offsetYMeters, file.offsetYMeters));
        }

        void UpdateCalibrationText(bool shiftHeld)
        {
            if (DeepSpace.Rig == null) return;
            DeepSpaceSettingsData s = DeepSpace.Rig.Settings;

            // the state, always visible: nothing changed (quiet grey) or changed and not saved (amber, in capitals)
            bool changed = CalibrationChanged(s, DeepSpace.Rig.FileSettings);
            // after a good Shift + P (and until the values change again) say that the file exists, so nobody
            // presses Shift + P again and again: the values are only in the settings file once they are pasted there
            bool savedToFile = changed && savedValues != null && !CalibrationChanged(s, savedValues);
            calibrationState.text = !changed ? "Nothing changed." :
                savedToFile ? "CHANGED  ·  saved to a file  ·  paste it into the settings file" :
                "CHANGED  ·  not saved  ·  Shift + P saves the values to a file";
            calibrationState.color = changed ? KitPalette.Warning : KitPalette.TextDim;
            // the key line lights up while Shift is held: "the keys are live now"
            calibrationKeys.color = shiftHeld ? KitPalette.Text : KitPalette.TextDim;
            // One quiet line normally. The full panel while Shift is held, and for as long as something is changed.
            // ... and while the Shift + P message is up.
            bool showMessage = Time.unscaledTime < saveMessageUntil;
            bool showPanel = shiftHeld || changed || showMessage;
            calibrationPanel.gameObject.SetActive(showPanel);
            // the quiet line only where Shift does something ("technicianKeys": 0 switches the keys off)
            calibrationHint.gameObject.SetActive(!showPanel && DeepSpaceRig.TechnicianKeysActive);

            // For 5 s after Shift + P: where the file went, in place of the values (the key lines make room)
            calibrationKeys.gameObject.SetActive(!showMessage);
            calibrationWords.color = showMessage && saveFailed ? KitPalette.Warning : KitPalette.Text;
            if (showMessage)
            {
                calibrationState.text = saveFailed ? "NOT SAVED" : "Saved the values to a file.";
                calibrationState.color = saveFailed ? KitPalette.Warning : KitPalette.Text;
                calibrationWords.text = saveMessage;
                return;
            }

            string mirrored = s.flipX != 0 && s.flipY != 0 ? "left-right and near-far" : s.flipX != 0 ? "left-right" : s.flipY != 0 ? "near-far" : "no";
            // Numbers always with a dot (1.01, not 1,01 on a German Windows): technicians copy them by hand
            // into the settings file, which is JSON. Both size factors are shown when they differ (the file can set them apart).
            var c = System.Globalization.CultureInfo.InvariantCulture;
            string size = Mathf.Approximately(s.scaleX, s.scaleY)
                ? "× " + s.scaleX.ToString("0.00", c)
                : "× " + s.scaleX.ToString("0.00", c) + " left-right, × " + s.scaleY.ToString("0.00", c) + " near-far";
            calibrationWords.text =
                $"moved {(s.offsetXMeters >= 0f ? "right" : "left")}   {Mathf.Abs(s.offsetXMeters).ToString("0.00", c)} m\n" +
                $"moved {(s.offsetYMeters >= 0f ? "towards the wall" : "away from the wall")}   {Mathf.Abs(s.offsetYMeters).ToString("0.00", c)} m\n" +
                $"size   {size}\n" +
                $"mirrored   {mirrored}";
        }
    }
}
