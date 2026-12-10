// Deep Space 8K Unity Starter Kit
// The "rig": loads the settings file, places the wall and floor cameras, sends each camera to the
// right display, and handles the mouse cursor in exhibition mode.
//
// Put ONE "Deep Space Rig" prefab in every scene (all example scenes already have it).
//
// Lineage:
//   [Tiago Martins · 2023] DeepSpaceSettingsLoader.cs — JSON file at [App]_Data/Settings/DeepSpaceSettings.txt,
//                          JsonUtility.FromJsonOverwrite, camera targetDisplay from the file; ActivateDisplays.cs.
//   [Bubble Tea · Yenchun Lin · 2026-04] from Assets/Scripts/Deep Space/DeepSpaceSettingsLoader.cs — noCursor setting, ApplyCursorSetting(),
//                          OnApplicationFocus(). Kept below (tagged).
//   Kit: one component instead of three, settings file also used in the Editor, display layouts
//        ("dual" / "stacked" / "auto"), cameras placed automatically from the room size in metres.

using System.IO;
using UnityEngine;

namespace DeepSpaceKit
{
    public enum DisplayLayout
    {
        /// <summary>Wall and floor on two separate displays (Ars Electronica Center Deep Space 8K).</summary>
        Dual,
        /// <summary>One window: wall in the top half, floor in the bottom half (laptop preview; 3840x4320 single display).</summary>
        Stacked,
    }

    [DefaultExecutionOrder(-200)] // load settings before DeepSpaceTracking and the examples start
    [AddComponentMenu("Deep Space Kit/Deep Space Rig")]
    public class DeepSpaceRig : MonoBehaviour
    {
        /// <summary>Path relative to Application.dataPath. In a build: "[App]_Data/Settings/DeepSpaceSettings.txt" (same as Tiago's template).</summary>
        public const string SettingsFileName = "Settings/DeepSpaceSettings.txt";
        /// <summary>The settings file used while working in the Editor (copied next to the build automatically).</summary>
        public const string EditorSettingsPath = "Assets/DeepSpaceKit/Settings/DeepSpaceSettings.txt";

        [Header("Cameras")]
        [Tooltip("Renders the WALL. Looks through the wall surface (z = +4.5 m) into the space behind it.")]
        [SerializeField] Camera wallCamera;
        [Tooltip("Renders the FLOOR. Looks down through the floor surface (y = 0) into the space below it.")]
        [SerializeField] Camera floorCamera;
        [Tooltip("Place and size both cameras from the room size every frame. Turn off to move a camera by hand (for example a perspective wall).")]
        [SerializeField] bool autoPlaceCameras = true;

        [Header("Settings")]
        [Tooltip("Read the settings file in the Editor too (" + EditorSettingsPath + "). In a build the file next to the app is always read.")]
        [SerializeField] bool loadSettingsFileInEditor = true;
        [Tooltip("Current settings. Loaded from the file at start. Values changed here while playing apply at once and are NOT saved to the file.")]
        [SerializeField] DeepSpaceSettingsData settings = new DeepSpaceSettingsData();

        public static DeepSpaceRig Instance { get; private set; }

        public DeepSpaceSettingsData Settings => settings;
        public DeepSpaceMapping Mapping { get; private set; } = DeepSpaceMapping.Default;
        public Camera WallCamera => wallCamera;
        public Camera FloorCamera => floorCamera;
        public DisplayLayout ActiveLayout { get; private set; }
        /// <summary>Where the settings came from, for the HUD ("file: ...", "defaults (file not found)").</summary>
        public string SettingsSource { get; private set; } = "defaults";
        /// <summary>
        /// <see cref="SettingsSource"/> in a few words for the data display (H): "file",
        /// "BROKEN FILE – using built-in values", "no file – using built-in values" ... Why: a typo in the settings file
        /// otherwise goes unnoticed on site, and the app quietly runs with other values than the ones in Notepad.
        /// </summary>
        public string SettingsSummary { get; private set; } = "built-in values";
        /// <summary>True when the settings file exists but could not be understood (a JSON error).</summary>
        public bool SettingsFileBroken { get; private set; }

        /// <summary>
        /// True in a built app whose settings file says "noCursor": 1. That is the kit's "exhibition mode":
        /// no mouse cursor, no hint line, no example captions. Always false in the Unity Editor.
        /// </summary>
        public bool ExhibitionMode => IsExhibitionMode(Application.isEditor, settings.noCursor);

        /// <summary>The rule behind <see cref="ExhibitionMode"/>, as a plain function (so it can be tested).</summary>
        public static bool IsExhibitionMode(bool isEditor, int noCursor) => !isEditor && noCursor != 0;

        /// <summary>
        /// Do the technician keys work (Ctrl + H, Ctrl + T, Ctrl + 2 and the Shift calibration keys in 02)?
        /// Yes, unless this is a built app whose settings file says "technicianKeys": 0 (opening hours: nobody at the
        /// keyboard can change anything). Always yes in the Unity Editor.
        /// </summary>
        public bool TechnicianKeysWork => TechnicianKeysAllowed(Application.isEditor, settings.technicianKeys);

        // "technicianKeys" is read from the file ONCE per session (by the first scene's rig) and kept here.
        // Why: every scene's rig reads the file again. Without this, setting 0 in Notepad while the app runs and then
        // pressing Ctrl + 2 would open 02 with keys off, and Ctrl + 2 back would be blocked. Restart to apply a change.
        static int? sessionTechnicianKeys;

        /// <summary>The rule behind <see cref="TechnicianKeysWork"/>, as a plain function (so it can be tested).</summary>
        public static bool TechnicianKeysAllowed(bool isEditor, int technicianKeys) => isEditor || technicianKeys != 0;

        /// <summary><see cref="TechnicianKeysWork"/> of the rig in the scene; true when there is no rig.</summary>
        public static bool TechnicianKeysActive => Instance == null || Instance.TechnicianKeysWork;

        /// <summary>Layer for floor-only content ("DS Floor"); the wall camera ignores it. 0 (Default) if the layer is missing.</summary>
        public static int FloorLayer => LayerOrDefault("DS Floor");
        /// <summary>Layer for wall-only content ("DS Wall"); the floor camera ignores it. 0 (Default) if the layer is missing.</summary>
        public static int WallLayer => LayerOrDefault("DS Wall");

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[DeepSpaceKit] More than one DeepSpaceRig in the scene. Keeping the first one.", this);
                enabled = false;
                return;
            }
            Instance = this;

            LoadSettings();
            // the first scene of the session decides "technicianKeys"; later scenes use the same value
            if (sessionTechnicianKeys == null) sessionTechnicianKeys = settings.technicianKeys;
            else settings.technicianKeys = sessionTechnicianKeys.Value;
            FileSettings = settings.Clone();
            ApplySessionCalibration();
            Mapping = settings.ToMapping();
            ApplyDisplayLayout();
            ApplyCursorSetting();

            // a window mode given on the command line (e.g. -screen-fullscreen 0 for a test run)
            // wins over the settings file.
            if (!Application.isEditor && settings.fullscreen != 0 && !WindowModeOnCommandLine()) Screen.fullScreen = true;
        }

        // Reset the static instance when entering Play mode, also with domain reloading turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            sessionCalibration = null;
            sessionTechnicianKeys = null;
        }

        // ---------------------------------------------------------------- calibration that lasts for the session

        /// <summary>The settings as they were read from the file when this scene started (before any live changes). Null before Awake.</summary>
        public DeepSpaceSettingsData FileSettings { get; private set; }

        // Every scene has its own rig, and every rig reads the settings file again. A calibration that a
        // technician adjusted live in example 02 (Shift + arrows ...) would therefore be lost the moment Ctrl + 2 goes
        // back to the piece. So the six calibration values are remembered here, outside the scene, until the app is closed
        // (or Play is stopped). They are still NOT written to the settings file: Shift + P saves them to a CALIBRATION file to paste from.
        static DeepSpaceSettingsData sessionCalibration;

        /// <summary>True while a calibration changed in example 02 is in use instead of the one in the settings file.</summary>
        public static bool HasSessionCalibration => sessionCalibration != null;

        /// <summary>
        /// Remembers the current calibration (flipX, flipY, scaleX, scaleY, offsetXMeters, offsetYMeters)
        /// for the rest of the session: the rig of every scene opened later starts with these six values.
        /// Example 02 calls this whenever a calibration key changed something. Not saved to the settings file.
        /// </summary>
        public void KeepCalibrationForSession() => sessionCalibration = settings.Clone();

        /// <summary>Forgets the session calibration: scenes opened later use the settings file again (example 02: Shift + Backspace).</summary>
        public static void ForgetSessionCalibration() => sessionCalibration = null;

        /// <summary>Copies the six remembered calibration values into this rig's settings, if there are any.</summary>
        void ApplySessionCalibration()
        {
            if (sessionCalibration == null) return;
            settings.flipX = sessionCalibration.flipX;
            settings.flipY = sessionCalibration.flipY;
            settings.scaleX = sessionCalibration.scaleX;
            settings.scaleY = sessionCalibration.scaleY;
            settings.offsetXMeters = sessionCalibration.offsetXMeters;
            settings.offsetYMeters = sessionCalibration.offsetYMeters;
            SettingsSource += " + calibration changed in example 02 (not saved)";
            SettingsSummary += " + calibration from 02 (not saved)";
            Debug.Log("[DeepSpaceKit] Using the calibration that was changed in example 02 during this session (it is not in the settings file).");
        }

        // ---------------------------------------------------------------- Shift + P: the calibration values as text

        /// <summary>
        /// The six calibration values as lines to paste into DeepSpaceSettings.txt (what Shift + P in example
        /// 02 prints). Numbers always use a dot (1.010), also on a computer set to German, because the settings file is JSON.
        /// </summary>
        public static string CalibrationPasteText(DeepSpaceSettingsData s)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            return $"  \"flipX\": {s.flipX},\n  \"flipY\": {s.flipY},\n" +
                   $"  \"scaleX\": {s.scaleX.ToString("0.000", c)},\n  \"scaleY\": {s.scaleY.ToString("0.000", c)},\n" +
                   $"  \"offsetXMeters\": {s.offsetXMeters.ToString("0.000", c)},\n  \"offsetYMeters\": {s.offsetYMeters.ToString("0.000", c)},";
        }

        /// <summary>
        /// Printed with the six lines (log and file). All six end with a comma, because in the kit's own file
        /// more settings follow them; JSON does not allow a comma before the closing }.
        /// </summary>
        public const string PasteCommaNote = "If offsetYMeters is the last line before }, delete its comma.";

        /// <summary>"CALIBRATION_2026-12-08_20-15-03.txt": the file Shift + P writes next to a built app.</summary>
        public static string CalibrationFileName(System.DateTime when) =>
            "CALIBRATION_" + when.ToString("yyyy-MM-dd_HH-mm-ss", System.Globalization.CultureInfo.InvariantCulture) + ".txt";

        /// <summary>
        /// The folder of a built app's .exe (the parent of [App]_Data). Shift + P writes its file there, next to
        /// BUILD_INFO.txt, so the technician finds it without looking for Player.log. Null in the Editor (no file is written).
        /// On a Mac, Application.dataPath is MyApp.app/Contents, inside the app bundle: two folders up is the folder that
        /// holds MyApp.app.
        /// </summary>
        public static string AppFolder =>
            Application.isEditor ? null
            : Application.platform == RuntimePlatform.OSXPlayer ? Path.GetDirectoryName(Path.GetDirectoryName(Application.dataPath))
            : Path.GetDirectoryName(Application.dataPath);

        /// <summary>
        /// Writes the calibration values (<see cref="CalibrationPasteText"/>) with a short how-to into
        /// <paramref name="folder"/>/CALIBRATION_&lt;date-time&gt;.txt. Returns the full path, or null if the file could not be
        /// written (then <paramref name="error"/> says why, e.g. no write permission in that folder).
        /// </summary>
        public static string WriteCalibrationFile(string folder, System.DateTime when, DeepSpaceSettingsData s, out string error)
        {
            error = null;
            try
            {
                string path = Path.Combine(folder, CalibrationFileName(when));
                string text =
                    "Calibration from example 02, " + when.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + "\r\n" +
                    "Copy these six lines into <App>_Data\\Settings\\DeepSpaceSettings.txt over the lines with the same names\r\n" +
                    "(keep the commas), save, restart the app. At home also into Assets/DeepSpaceKit/Settings/DeepSpaceSettings.txt.\r\n" +
                    PasteCommaNote + "\r\n\r\n" +
                    CalibrationPasteText(s).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(path, text);
                return path;
            }
            catch (System.Exception e)
            {
                error = e.Message;
                return null;
            }
        }

        /// <summary>True if the app was started with a Unity window-mode argument (-screen-fullscreen, -window-mode, -popupwindow).</summary>
        static bool WindowModeOnCommandLine()
        {
            foreach (string arg in System.Environment.GetCommandLineArgs())
            {
                string a = arg.ToLowerInvariant();
                if (a == "-screen-fullscreen" || a == "-window-mode" || a == "-popupwindow") return true;
            }
            return false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // After the Editor reloaded the scripts while playing, the static Instance is null again
        // (Awake does not run a second time, OnEnable does): find the rig again. See DeepSpaceTracking.OnEnable.
        void OnEnable()
        {
            if (Instance == null) Instance = this;
        }

        void Update()
        {
            // Recompute every frame so that Inspector changes (room size, calibration) apply immediately.
            Mapping = settings.ToMapping();
            if (Application.isEditor && ActiveLayout == DisplayLayout.Stacked) FitStackedPreview(); // the Game view may have been resized
            if (autoPlaceCameras) PlaceCameras();
        }

        // [Bubble Tea · Yenchun Lin · 2026-04] from Assets/Scripts/Deep Space/DeepSpaceSettingsLoader.cs — re-apply the cursor setting whenever the
        // window gets focus again. Why: on the exhibition PC the cursor reappeared after clicking another window
        // (or after Windows changed focus), and stayed visible over the projection.
        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                ApplyCursorSetting();
            }
        }

        // ---------------------------------------------------------------- settings file

        /// <summary>
        /// Reads DeepSpaceSettings.txt. Build: [App]_Data/Settings/DeepSpaceSettings.txt. Editor: Assets/DeepSpaceKit/Settings/.
        /// A missing or broken file is not fatal: the values in the Inspector are used and a warning explains why.
        /// </summary>
        public void LoadSettings()
        {
            SettingsFileBroken = false;
            if (Application.isEditor && !loadSettingsFileInEditor)
            {
                SettingsSource = "Inspector values (file loading off in the Editor)";
                SettingsSummary = "Inspector values (file loading off)";
                return;
            }

            string path = Application.isEditor
                ? Path.GetFullPath(EditorSettingsPath)
                : Path.Combine(Application.dataPath, SettingsFileName);

            // [Tiago Martins · 2023] structure of DeepSpaceSettingsLoader.LoadSettings(): read the text, overwrite, log problems.
            try
            {
                string json = File.ReadAllText(path);
                LoadSettingsFromText(json, path);
            }
            catch (FileNotFoundException)
            {
                SettingsSource = "Inspector values (no settings file found)";
                SettingsSummary = "no file – using built-in values";
                Debug.LogWarning($"[DeepSpaceKit] Settings file not found at {path}. Using the Inspector values.");
            }
            catch (DirectoryNotFoundException)
            {
                SettingsSource = "Inspector values (no settings file found)";
                SettingsSummary = "no file – using built-in values";
                Debug.LogWarning($"[DeepSpaceKit] Settings folder not found for {path}. Using the Inspector values.");
            }
            catch (System.Exception e)
            {
                SettingsSource = "Inspector values (settings file could not be read)";
                SettingsSummary = "file could not be read – using built-in values";
                Debug.LogWarning($"[DeepSpaceKit] Could not load settings from {path}: {e.Message}");
            }
        }

        /// <summary>
        /// Uses the text of a settings file (<paramref name="path"/> is only for the messages). If the text is
        /// not valid JSON (a missing comma or quote after editing it in Notepad), the rig keeps its built-in values (the
        /// Inspector / prefab values), writes an ERROR with the file path and the parser's message to the log (Player.log in
        /// a built app), and the data display (H) says "Settings: BROKEN FILE – using built-in values".
        /// </summary>
        public void LoadSettingsFromText(string json, string path)
        {
            if (DeepSpaceSettingsData.TryParse(json, out DeepSpaceSettingsData loaded, out string error))
            {
                settings = loaded;
                SettingsFileBroken = false;
                SettingsSource = "file: " + path;
                SettingsSummary = "file";
                Debug.Log($"[DeepSpaceKit] Settings loaded from {path}");
            }
            else
            {
                SettingsFileBroken = true;
                SettingsSource = "Inspector values (settings file has an error)";
                SettingsSummary = "BROKEN FILE – using built-in values";
                Debug.LogError($"[DeepSpaceKit] The settings file {path} has an error and was NOT used: {error}. " +
                               "The app runs with its built-in values. Check the commas and quotes in the file (Notepad), save, restart.");
            }
        }

        // ---------------------------------------------------------------- displays

        /// <summary>Decides between "dual" and "stacked" and routes the cameras. Called at start; call again after changing settings.</summary>
        public void ApplyDisplayLayout()
        {
            ActiveLayout = ResolveLayout(settings.displayLayout, Application.isEditor, Display.displays.Length);

            if (ActiveLayout == DisplayLayout.Dual)
            {
                // [Tiago Martins · 2023] ActivateDisplays.cs — Display 1 is always on; extra displays must be activated.
                for (int i = 1; i < Display.displays.Length; i++)
                {
                    if (i == settings.wallCameraDisplayIndex || i == settings.floorCameraDisplayIndex) Display.displays[i].Activate();
                }
                SetCamera(wallCamera, settings.wallCameraDisplayIndex, new Rect(0f, 0f, 1f, 1f));
                SetCamera(floorCamera, settings.floorCameraDisplayIndex, new Rect(0f, 0f, 1f, 1f));
            }
            else
            {
                // [Tiago Martins · 2023] single display stretched: wall viewport (0, 0.5, 1, 0.5), floor (0, 0, 1, 0.5).
                SetCamera(wallCamera, 0, new Rect(0f, 0.5f, 1f, 0.5f));
                SetCamera(floorCamera, 0, new Rect(0f, 0f, 1f, 0.5f));
                if (Application.isEditor) FitStackedPreview(); // the Editor's Game view can have any shape: keep 16:9 per surface
            }

            string message = $"[DeepSpaceKit] Display layout: {ActiveLayout}. Displays connected ({Display.displays.Length}):";
            for (int i = 0; i < Display.displays.Length; i++)
                message += $"\n\t[{i}] system {Display.displays[i].systemWidth}x{Display.displays[i].systemHeight}";
            Debug.Log(message);

            // "dual" with a display index that is not connected renders that surface nowhere.
            if (ActiveLayout == DisplayLayout.Dual && !Application.isEditor &&
                Mathf.Max(settings.wallCameraDisplayIndex, settings.floorCameraDisplayIndex) >= Display.displays.Length)
                Debug.LogWarning($"[DeepSpaceKit] displayLayout is \"dual\" but only {Display.displays.Length} display(s) are connected: " +
                                 "one surface is not visible. Connect both projector outputs, or use \"auto\" / \"stacked\".");

            if (autoPlaceCameras) PlaceCameras();
        }

        /// <summary>"dual" / "stacked" / "auto" -> layout. Auto = stacked in the Editor or with one display, dual otherwise.</summary>
        public static DisplayLayout ResolveLayout(string value, bool isEditor, int displayCount)
        {
            string v = (value ?? "auto").Trim().ToLowerInvariant();
            if (v == "dual") return DisplayLayout.Dual;
            if (v == "stacked" || v == "single") return DisplayLayout.Stacked;
            return isEditor || displayCount < 2 ? DisplayLayout.Stacked : DisplayLayout.Dual;
        }

        Camera barsCamera; // Editor preview only: clears the area around the two surfaces to black

        /// <summary>
        /// What the Editor preview shows. In the Unity Editor the Tab key steps through them (see KitEditorGuide).
        /// Room = the "room view": the room in perspective, seen from the back, with wall and floor as live pictures and a
        /// simple figure for every person (see KitRoomPreview).
        /// </summary>
        public enum PreviewSurfaces { Both, WallOnly, FloorOnly, Room }

        /// <summary>
        /// Editor preview only: the part of the Game view that wall and floor may use, as fractions of the
        /// window (x and y from the bottom-left corner, 0..1). The rest stays black and free for the Editor's text panel
        /// (KitEditorGuide puts the example's caption there, in a size you can read). Default: the whole Game view.
        /// </summary>
        public Rect EditorPreviewArea { get; set; } = new Rect(0f, 0f, 1f, 1f);

        /// <summary>Editor preview only: show both surfaces, or one surface alone (it is then about 1.5 × bigger).</summary>
        public PreviewSurfaces EditorPreviewSurfaces { get; set; } = PreviewSurfaces.Both;

        /// <summary>
        /// Editor preview only, room view: the part of the Game view that the room picture uses, as fractions
        /// of the window (x and y from the bottom-left corner). 16:9, centred in <see cref="EditorPreviewArea"/>.
        /// </summary>
        public Rect EditorRoomRect { get; private set; } = new Rect(0f, 0f, 1f, 1f);

        /// <summary>Width / height of the room view's picture.</summary>
        public const float RoomViewAspect = 16f / 9f;

        /// <summary>
        /// Editor preview in the "stacked" layout: give the wall (top half) and the floor (bottom half) the real
        /// shape of the surfaces (e.g. 16 × 9 m = 16:9), with black bars around them, whatever shape the Game view has.
        /// The two pictures touch where wall and floor meet. They stay inside <see cref="EditorPreviewArea"/>.
        /// Why: with a stretched or wider viewport the cameras show more than the real wall. Flat examples hide it (nothing is
        /// drawn there), but a 3D scene (example 11) shows a room that the projector would cut off. Builds keep Tiago's stretched
        /// viewports, because there each projector already has the surface's shape.
        /// </summary>
        public void FitStackedPreview()
        {
            if (wallCamera == null || floorCamera == null || Screen.width <= 0 || Screen.height <= 0) return;
            DeepSpaceMapping m = Mapping;
            Rect area = EditorPreviewArea;

            // Room view: wall and floor are not drawn into the Game view. Each camera renders its whole picture into a
            // texture (KitRoomPreview gives the cameras their textures), and the room camera shows the room in EditorRoomRect.
            if (EditorPreviewSurfaces == PreviewSurfaces.Room)
            {
                wallCamera.enabled = floorCamera.enabled = true;
                wallCamera.rect = floorCamera.rect = new Rect(0f, 0f, 1f, 1f);
                EditorRoomRect = FitInside(area, RoomViewAspect, 0.5f);
                PlaceBarsCamera();
                return;
            }

            bool showWall = EditorPreviewSurfaces != PreviewSurfaces.FloorOnly;
            bool showFloor = EditorPreviewSurfaces != PreviewSurfaces.WallOnly;
            bool both = showWall && showFloor;

            // Both: the wall gets the top half of the area and sits on its bottom edge, the floor gets the bottom half
            // and hangs from its top edge, so the two meet in the middle. One surface alone: centred in the whole area.
            Rect wallArea = both ? new Rect(area.x, area.y + area.height * 0.5f, area.width, area.height * 0.5f) : area;
            Rect floorArea = both ? new Rect(area.x, area.y, area.width, area.height * 0.5f) : area;
            wallCamera.enabled = showWall;
            floorCamera.enabled = showFloor;
            // A hidden surface gets an empty rectangle, so the mouse can never be "over" it.
            wallCamera.rect = showWall ? FitInside(wallArea, m.wallWidth / m.wallHeight, both ? 0f : 0.5f) : new Rect(0f, 0f, 0f, 0f);
            floorCamera.rect = showFloor ? FitInside(floorArea, m.floorWidth / m.floorDepth, both ? 1f : 0.5f) : new Rect(0f, 0f, 0f, 0f);

            PlaceBarsCamera();
        }

        /// <summary>Editor preview only: a camera that draws nothing and clears the whole Game view to black, before wall and floor are drawn.</summary>
        void PlaceBarsCamera()
        {
            if (barsCamera == null)
            {
                barsCamera = new GameObject("Editor Preview Bars (black)").AddComponent<Camera>();
                barsCamera.transform.SetParent(transform, false);
                barsCamera.gameObject.hideFlags = HideFlags.DontSave;
                barsCamera.cullingMask = 0;                         // draws nothing, only clears
                barsCamera.clearFlags = CameraClearFlags.SolidColor;
                barsCamera.backgroundColor = Color.black;
                barsCamera.rect = new Rect(0f, 0f, 1f, 1f);
            }
            barsCamera.depth = Mathf.Min(wallCamera.depth, floorCamera.depth) - 1f; // renders first, the surfaces on top
        }

        /// <summary>
        /// The largest rectangle with this width/height ratio (in screen pixels) that fits inside <paramref name="area"/>
        /// (fractions of the screen). Centred left-right; <paramref name="vertical"/> says where it sits when the area is
        /// taller than needed: 0 = on the bottom edge, 0.5 = centred, 1 = at the top edge.
        /// </summary>
        static Rect FitInside(Rect area, float aspect, float vertical)
        {
            float areaWidth = area.width * Screen.width, areaHeight = area.height * Screen.height; // pixels
            float width = Mathf.Min(areaWidth, areaHeight * aspect);
            float height = width / aspect;
            float w = width / Screen.width, h = height / Screen.height; // back to 0..1 of the screen
            return new Rect(area.x + (area.width - w) * 0.5f, area.y + (area.height - h) * vertical, w, h);
        }

        static void SetCamera(Camera cam, int display, Rect viewport)
        {
            if (cam == null) return;
            cam.enabled = true; // the Editor preview may have hidden one surface (Tab)
            cam.targetDisplay = Mathf.Max(0, display);
            cam.rect = viewport;
        }

        /// <summary>
        /// Puts both cameras exactly on the projection surfaces, as orthographic cameras whose view equals the surface size.
        ///   Wall camera:  at (0, wallHeight/2, wallZ - 0.5), looking +Z (through the wall). Sees things at z > wallZ - 0.2.
        ///   Floor camera: at (0, 0.5, 0), looking down (-Y), top of image = wall side. Sees things at y &lt; 0.2.
        /// So a 1 m object on the floor is exactly 1/16 of the floor image wide. The people's space (the room itself) is not rendered.
        /// </summary>
        public void PlaceCameras()
        {
            DeepSpaceMapping m = Mapping;
            if (wallCamera != null)
            {
                wallCamera.orthographic = true;
                wallCamera.orthographicSize = m.wallHeight * 0.5f;
                wallCamera.transform.SetPositionAndRotation(new Vector3(0f, m.wallHeight * 0.5f, m.WallZ - 0.5f), Quaternion.identity);
                wallCamera.nearClipPlane = 0.3f;
                wallCamera.farClipPlane = 200f;
                int floorLayer = FloorLayer;
                if (floorLayer != 0) wallCamera.cullingMask &= ~(1 << floorLayer);
            }
            if (floorCamera != null)
            {
                floorCamera.orthographic = true;
                floorCamera.orthographicSize = m.floorDepth * 0.5f;
                floorCamera.transform.SetPositionAndRotation(new Vector3(0f, 0.5f, 0f), Quaternion.Euler(90f, 0f, 0f));
                floorCamera.nearClipPlane = 0.3f;
                floorCamera.farClipPlane = 200f;
                int wallLayer = WallLayer;
                if (wallLayer != 0) floorCamera.cullingMask &= ~(1 << wallLayer);
            }
        }

        /// <summary>
        /// Converts a mouse/screen position into a floor position in metres, if the pointer is over the floor view.
        /// Works in the stacked layout and on the floor display in the dual layout.
        /// </summary>
        public bool TryScreenToFloor(Vector3 screenPosition, int displayIndex, out Vector2 floor)
        {
            floor = default;
            // Editor room view: the mouse points into the perspective picture of the room
            if (EditorPreviewSurfaces == PreviewSurfaces.Room) return KitRoomPreview.TryScreenToFloor(screenPosition, out floor);
            if (floorCamera == null || floorCamera.targetDisplay != displayIndex) return false;
            if (!floorCamera.pixelRect.Contains(screenPosition)) return false;
            Ray ray = floorCamera.ScreenPointToRay(screenPosition);
            if (Mathf.Abs(ray.direction.y) < 1e-5f) return false;
            float t = -ray.origin.y / ray.direction.y;
            Vector3 hit = ray.origin + ray.direction * t;
            floor = new Vector2(hit.x, hit.z);
            return true;
        }

        /// <summary>Converts a screen position into wall normalized coordinates (0..1, v = 0 at the top), if over the wall view.</summary>
        public bool TryScreenToWall(Vector3 screenPosition, int displayIndex, out Vector2 wallNormalized)
        {
            wallNormalized = default;
            if (EditorPreviewSurfaces == PreviewSurfaces.Room) return KitRoomPreview.TryScreenToWall(screenPosition, out wallNormalized);
            if (wallCamera == null || wallCamera.targetDisplay != displayIndex) return false;
            Rect r = wallCamera.pixelRect;
            if (!r.Contains(screenPosition)) return false;
            wallNormalized = new Vector2((screenPosition.x - r.x) / r.width, 1f - (screenPosition.y - r.y) / r.height);
            return true;
        }

        // ---------------------------------------------------------------- cursor

        // [Bubble Tea · Yenchun Lin · 2026-04] from Assets/Scripts/Deep Space/DeepSpaceSettingsLoader.cs ApplyCursorSetting() — hide the mouse cursor
        // in exhibition mode ("noCursor": 1). Kit change: never hidden inside the Editor, so you can still click
        // in the Game view and use the simulator.
        void ApplyCursorSetting()
        {
            if (settings == null)
                return;

            bool hideCursor = settings.noCursor != 0 && !Application.isEditor;
            Cursor.visible = !hideCursor;
            Cursor.lockState = CursorLockMode.None;

            Debug.Log($"[DeepSpaceKit] cursor visible = {!hideCursor}");
        }

        static int LayerOrDefault(string name)
        {
            int layer = LayerMask.NameToLayer(name);
            return layer < 0 ? 0 : layer;
        }
    }
}
