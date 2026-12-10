// Deep Space 8K Unity Starter Kit — Editor
// Making a Windows app (a "build") of your piece. Two menu items:
//
//   Deep Space Kit > Build > Build for the Venue…
//       For the exhibition. Builds the scene that is open now (it starts when the app opens), plus, if you want,
//       example 02 Coordinates & Calibration for lining up the tracking on site (Ctrl + 2 opens it and goes back).
//       The app is named after Player Settings > Product Name (FloorPoem -> FloorPoem.exe) and is written into an
//       EMPTY folder that you choose. The app's copy of the settings file is then set for an exhibition
//       (see ExhibitionValues below); your project's own settings file stays as it is. A box in the window decides whether
//       the numbered rings under people (PersonTags) are shown ("showPersonTags"). BUILD_INFO.txt is
//       written next to the app: build date, Unity version, scenes in order, the values written, the technician keys
//       and where the settings file and Player.log are.
//
//   Deep Space Kit > Maintainers > Test Build of All Scenes (not for the venue)
//       For trying things out on a laptop. Builds every ticked scene of File > Build Profiles (Unity 2022: Build Settings) into
//           Builds/StarterKit-<yyyy-MM-dd>/DeepSpaceStarterKit.exe   (inside the project; ignored by git)
//       Its copy of the settings file gets "noCursor": 0, so the mouse pointer, the hint line and all the
//       navigation keys work (this is not exhibition mode).
//
// Both check afterwards that the settings file was copied next to the app:
//     <app folder>/<App name>_Data/Settings/DeepSpaceSettings.txt
// (the copy is made by KitBuildPostprocessor in KitSceneBuilder.cs), so the display indices, port and room
// size can be changed on site with Notepad, without building again.
//
// Command line (no window; exit code 0 = build and checks OK, 1 = failed):
//   Unity.exe -batchmode -quit -projectPath <kit> -executeMethod DeepSpaceKit.EditorTools.KitBuildTools.BuildWindowsFromCommandLine
//             [-buildOutput <folder>]
//   Unity.exe -batchmode -quit -projectPath <kit> -executeMethod DeepSpaceKit.EditorTools.KitBuildTools.BuildVenueFromCommandLine
//             -scene <Assets/…/MyPiece.unity> -buildOutput <empty folder> [-noCalibrationScene] [-hidePersonRings]
//             [-noTechnicianKeys]   ("technicianKeys": 0: Ctrl+H, Ctrl+T, Ctrl+2 off, for opening hours)
// Testing a build on a laptop: start the .exe with  -screen-fullscreen 0 -screen-width 960 -screen-height 1080
// (a window, wall on top and floor below) and send test data with Deep Space Kit > TUIO Test Sender.
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeepSpaceKit.EditorTools
{
    public static class KitBuildTools
    {
        /// <summary>The app name of the test build of all scenes.</summary>
        public const string ExeName = "DeepSpaceStarterKit.exe";

        /// <summary>Example 02, added to venue builds for calibration on site.</summary>
        // In the imported examples folder (see KitPaths); null when the examples are not imported.
        public static string CalibrationScene => KitPaths.ExampleScene("02_CoordinatesAndCalibration");

        /// <summary>
        /// The values a venue build gets in its copy of the settings file, with what each one means, in plain words.
        /// (Plus "staleTimeoutSeconds" of at least 1 second, see ApplyExhibitionValues.)
        /// </summary>
        public static readonly (string key, string value, string meaning)[] ExhibitionValues =
        {
            ("noCursor", "1", "exhibition mode: no mouse pointer, no hint line or captions, only Ctrl + 2 switches scenes"),
            ("showDebugUi", "0", "the data display is hidden from visitors (technicians: Ctrl+H)"),
            ("simulatorInBuild", "0", "the mouse cannot add simulated people"),
            ("fullscreen", "1", "the app fills the screens"),
        };

        /// <summary>staleTimeoutSeconds below this is raised to StaleTimeoutForVenue (0 would leave "ghost" people on the floor).</summary>
        public const float MinimumStaleTimeout = 1f;
        public const string StaleTimeoutForVenue = "3.0";

        // ================================================================ venue build

        [MenuItem("Deep Space Kit/Build/Build for the Venue…", priority = 30)]
        static void BuildVenueFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string scenePath = EditorSceneManager.GetActiveScene().path;
            if (string.IsNullOrEmpty(scenePath))
            {
                EditorUtility.DisplayDialog("Build for the Venue",
                    "The scene that is open now has not been saved yet, so it cannot be built.\n\n" +
                    "Save it first (File > Save As…, e.g. in a folder under Assets/Projects), then choose this menu again.", "OK");
                return;
            }
            VenueBuildWindow.Open(scenePath);
        }

        /// <summary>
        /// Batchmode entry point for the venue build (the same code the menu uses).
        /// Reads -scene, -buildOutput, -noCalibrationScene, -hidePersonRings and -noTechnicianKeys; exits with code 1 if something fails.
        /// </summary>
        public static void BuildVenueFromCommandLine()
        {
            string scene = TuioTestSenderWindow.Argument("-scene", EditorSceneManager.GetActiveScene().path);
            string folder = TuioTestSenderWindow.Argument("-buildOutput", "");
            bool withCalibration = !Environment.GetCommandLineArgs().Contains("-noCalibrationScene");
            bool showPersonRings = !Environment.GetCommandLineArgs().Contains("-hidePersonRings");
            bool technicianKeys = !Environment.GetCommandLineArgs().Contains("-noTechnicianKeys");
            bool ok;
            string message;
            try { ok = BuildVenue(scene, withCalibration, folder, out _, out message, showPersonRings, technicianKeys); }
            catch (Exception e) { ok = false; message = e.ToString(); }

            if (ok) Debug.Log("[KitBuild] " + message);
            else
            {
                Debug.LogError("[KitBuild] FAILED: " + message);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Builds <paramref name="scenePath"/> (first scene, opens when the app starts) and, if
        /// <paramref name="withCalibration"/>, example 02 into the empty <paramref name="folder"/> as
        /// "&lt;Product Name&gt;.exe", then sets the exhibition values in the app's copy of the settings file (with
        /// "showPersonTags" from <paramref name="showPersonRings"/> and "technicianKeys" from <paramref name="technicianKeys"/>) and writes BUILD_INFO.txt next to the app.
        /// <paramref name="message"/> says, in plain words, what happened and what to do next.
        /// </summary>
        public static bool BuildVenue(string scenePath, bool withCalibration, string folder, out string exePath, out string message,
                                      bool showPersonRings = true, bool technicianKeys = true)
        {
            exePath = null;
            if (string.IsNullOrEmpty(scenePath) || !File.Exists(scenePath))
            {
                message = $"The scene \"{scenePath}\" was not found, so nothing was built. Open the scene and build again.";
                return false;
            }
            if (string.IsNullOrEmpty(folder))
            {
                message = "No folder was chosen, so nothing was built.";
                return false;
            }
            if (IsInsideAssets(folder))
            {
                message = InsideAssetsMessage(folder);
                return false;
            }
            if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
            {
                message = $"Nothing was built: the folder {folder} is not empty.\n\n" +
                          "Choose an empty folder, so that nothing is overwritten or mixed up " +
                          "(e.g. a new folder \"Venue build\").";
                return false;
            }
            // check the settings file before spending minutes on the build
            if (!File.Exists(DeepSpaceRig.EditorSettingsPath)) // a clear sentence instead of an exception
            {
                message = MissingSettingsMessage;
                return false;
            }
            if (!DeepSpaceSettingsData.TryParse(File.ReadAllText(DeepSpaceRig.EditorSettingsPath), out _, out string settingsProblem))
            {
                message = $"Nothing was built: the settings file {DeepSpaceRig.EditorSettingsPath} cannot be read ({settingsProblem}).\n\n" +
                          "Open it with Deep Space Kit > Open Settings File, fix the line that is wrong (often a missing comma), " +
                          "save it and build again.";
                return false;
            }

            var scenes = new List<string> { scenePath };
            if (withCalibration && scenePath != CalibrationScene && File.Exists(CalibrationScene)) scenes.Add(CalibrationScene);

            string appName = AppFileName(PlayerSettings.productName, Path.GetFileNameWithoutExtension(scenePath));
            Directory.CreateDirectory(folder);
            exePath = Path.GetFullPath(Path.Combine(folder, appName + ".exe"));
            if (!RunBuild(scenes.ToArray(), exePath, out message)) return false;

            // the app's copy of the settings file: set it for the exhibition
            string settingsPath = SettingsFileOfApp(exePath);
            if (!File.Exists(settingsPath))
            {
                message = $"The app was built, but its settings file is missing: {settingsPath}\n\n" +
                          "Copy Assets/DeepSpaceKit/Settings/DeepSpaceSettings.txt there by hand, then set the exhibition values in it.";
                return false;
            }
            var changes = new List<string>();
            string json = ApplyExhibitionValues(File.ReadAllText(settingsPath), changes, showPersonRings, technicianKeys);
            File.WriteAllText(settingsPath, json);
            if (!DeepSpaceSettingsData.TryParse(json, out DeepSpaceSettingsData written, out string problem) || !IsReadyForVenue(written))
            {
                message = $"The app was built, but setting the exhibition values in {settingsPath} did not work ({problem}). " +
                          "Open that file with Notepad and set them by hand.";
                return false;
            }

            // BUILD_INFO.txt next to the app: what this build is, for the technician on site
            string info = BuildInfoText(DateTime.Now, Application.unityVersion, Path.GetFileNameWithoutExtension(exePath),
                                        PlayerSettings.companyName, PlayerSettings.productName, scenes, written, changes);
            File.WriteAllText(BuildInfoFileOfApp(exePath), info);

            message = VenueReport(exePath, scenes, settingsPath, changes, written);
            return true;
        }

        /// <summary>
        /// True if <paramref name="folder"/> is the project's Assets folder or a folder inside it. Why: Unity
        /// would import the built app (thousands of files) as assets of the project: a long wait and many errors.
        /// </summary>
        public static bool IsInsideAssets(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return false;
            string full = Path.GetFullPath(folder).TrimEnd('\\', '/') + "/";
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd('\\', '/') + "/";
            return full.Replace('\\', '/').StartsWith(assets.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The sentence shown when the chosen build folder is inside Assets.</summary>
        public static string InsideAssetsMessage(string folder) =>
            $"Nothing was built: the folder {folder} is inside the project's Assets folder.\n\n" +
            "Unity would import the finished app into the project. " +
            "Choose an empty folder outside the project, e.g. a new folder on the Desktop.";

        /// <summary>The sentence shown when the project's settings file is missing.</summary>
        public static readonly string MissingSettingsMessage =
            $"Nothing was built: the settings file {DeepSpaceRig.EditorSettingsPath} is missing.\n\n" +
            "Every built app gets a copy of it. Restore it (from the kit's download or git), then build again.";

        /// <summary>The name of the short text file a venue build writes next to the app.</summary>
        public const string BuildInfoFileName = "BUILD_INFO.txt";

        /// <summary>&lt;app folder&gt;/BUILD_INFO.txt</summary>
        public static string BuildInfoFileOfApp(string exePath) => Path.Combine(Path.GetDirectoryName(exePath) ?? "", BuildInfoFileName);

        /// <summary>
        /// The text of BUILD_INFO.txt: when and with which Unity the app was built, its scenes in order, the
        /// exhibition values, the technician's keys and where the settings file and the log are. Plain text, short, so a
        /// technician who never saw the project can check the build on site. <paramref name="appName"/> = the .exe name
        /// without ".exe"; <paramref name="company"/> and <paramref name="product"/> = Player Settings (they name the log folder).
        /// </summary>
        public static string BuildInfoText(DateTime when, string unityVersion, string appName, string company, string product,
                                           IList<string> scenes, DeepSpaceSettingsData s, IList<string> changes)
        {
            bool calibration = scenes.Skip(1).Any(p => Path.GetFileName(p).StartsWith("02_"));
            var t = new System.Text.StringBuilder();
            t.Append($"{appName} - venue build for the Deep Space 8K (Deep Space 8K Unity Starter Kit)\r\n");
            t.Append($"Built: {when:yyyy-MM-dd HH:mm} with Unity {unityVersion}\r\n");
            t.Append($"App: {appName}.exe   (Player Settings: Company \"{company}\", Product Name \"{product}\")\r\n\r\n");

            t.Append("Scenes, in order:\r\n");
            for (int i = 0; i < scenes.Count; i++)
            {
                string note = i == 0 ? "opens when the app starts" : Path.GetFileName(scenes[i]).StartsWith("02_") ? "calibration: Ctrl+2 opens it, Ctrl+2 again goes back" : "";
                t.Append($"  {i}  {Path.GetFileNameWithoutExtension(scenes[i])}{(note.Length > 0 ? "   (" + note + ")" : "")}\r\n");
            }

            t.Append($"\r\nSettings file (Notepad; restart the app after a change):\r\n  {appName}_Data\\Settings\\DeepSpaceSettings.txt\r\n");
            t.Append("Exhibition values written there:\r\n");
            foreach (var v in ExhibitionValues) t.Append($"  {v.key}: {v.value}   ({v.meaning})\r\n");
            t.Append($"  staleTimeoutSeconds: {s.staleTimeoutSeconds.ToString("0.0##", CultureInfo.InvariantCulture)}   (seconds until a person without tracking disappears)\r\n");
            t.Append($"  showPersonTags: {s.showPersonTags}   ({(s.showPersonTags != 0 ? "numbered rings under people shown" : "numbered rings under people hidden")})\r\n");
            t.Append($"  technicianKeys: {s.technicianKeys}   ({(s.technicianKeys != 0 ? "Ctrl+H, Ctrl+T and Ctrl+2 work; 0 = off for opening hours" : "Ctrl+H, Ctrl+T and Ctrl+2 are OFF (opening hours)")})\r\n");
            t.Append(changes.Count == 0 ? "  (all of these were already set in the project's file)\r\n" : "  changed for this app: " + string.Join(", ", changes) + "\r\n");
            t.Append($"Also in the file: tuioPort {s.tuioPort}, displayLayout \"{s.displayLayout}\", wall display {s.wallCameraDisplayIndex}, floor display {s.floorCameraDisplayIndex}" +
                     " (wall and floor swapped: exchange the two display numbers).\r\n");
            t.Append("If the settings file was edited after the build, the settings file is right, not this list.\r\n\r\n");

            t.Append("Technician keys (keyboard of the Deep Space computer):\r\n");
            if (s.technicianKeys == 0)
                t.Append("  OFF in this app (\"technicianKeys\": 0). To use them: set it to 1 in the settings file, restart the app.\r\n");
            t.Append("  Ctrl+H   data panel on/off (on the wall): tracking data, people, positions\r\n");
            t.Append("  Ctrl+T   self-test: 3 s of test people to this app's own port; result in the data panel\r\n");
            if (calibration)
            {
                t.Append("  Ctrl+2   calibration scene 02 and back to the first scene\r\n");
                t.Append("           in 02 hold Shift: arrows move 5 cm (Shift+Up = towards the wall), [ ] size, X Y mirror,\r\n");
                // German / Austrian keyboards: the - and + keys work too (E02 SmallerKeyDown / BiggerKeyDown)
                t.Append("           German keyboard: the - and + keys also change the size.\r\n");
                t.Append("           Backspace = values from the file. Changes stay until the app closes; they are not\r\n");
                t.Append("           written to the settings file by themselves.\r\n");
                t.Append("           Shift+P BEFORE any restart: writes the values to CALIBRATION_<date-time>.txt next to the .exe\r\n");
                t.Append("           (and to Player.log); copy them into the settings file, restart.\r\n");
                t.Append("           After a restart without Shift+P, the values are in Player-prev.log (search \"Paste into\").\r\n");
            }
            else t.Append("  Ctrl+2   (does nothing: the calibration scene 02 is not in this build)\r\n");
            t.Append("  Alt+F4   quit (always works). A restart goes back to the values in the settings file.\r\n\r\n");

            t.Append($"Log file: %USERPROFILE%\\AppData\\LocalLow\\{company}\\{product}\\Player.log\r\n");
            t.Append("  open it in Notepad (Ctrl+F) and search: \"Settings loaded from\", \"Listening for TUIO on UDP port\",\r\n");
            t.Append("  \"Self-test:\", \"no OSC packet received\", \"Paste into\" (the Shift+P values)\r\n");
            t.Append("  (\"statusLogSeconds\": 60 in the settings file adds a tracking status line every minute)\r\n");
            return t.ToString();
        }

        /// <summary>
        /// The app's file name (without ".exe") from Player Settings > Product Name: characters that Windows does not allow
        /// in file names are left out. Empty name: <paramref name="fallback"/> (the scene's name).
        /// </summary>
        public static string AppFileName(string productName, string fallback)
        {
            string name = new string((productName ?? "").Where(c => !Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim().TrimEnd('.');
            return name.Length > 0 ? name : fallback;
        }

        /// <summary>&lt;app folder&gt;/&lt;App name&gt;_Data/Settings/DeepSpaceSettings.txt</summary>
        public static string SettingsFileOfApp(string exePath) =>
            Path.Combine(Path.GetDirectoryName(exePath) ?? "", Path.GetFileNameWithoutExtension(exePath) + "_Data", DeepSpaceRig.SettingsFileName);

        /// <summary>
        /// Sets the exhibition values (ExhibitionValues, and staleTimeoutSeconds of at least 1 s) in the text of a settings
        /// file. Only those values are changed; the rest of the file (other values, blank lines, order) stays as it was.
        /// Every change is added to <paramref name="changes"/> as "noCursor: 0 -> 1". "technicianKeys" is always written
        /// (1 = Ctrl+H / Ctrl+T / Ctrl+2 work, 0 = off for opening hours).
        /// </summary>
        public static string ApplyExhibitionValues(string json, List<string> changes, bool showPersonRings = true, bool technicianKeys = true)
        {
            foreach (var v in ExhibitionValues) json = SetValue(json, v.key, v.value, changes);

            // technicianKeys: always written, so the technician finds it in the app's file
            json = SetValue(json, "technicianKeys", technicianKeys ? "1" : "0", changes);

            // staleTimeoutSeconds: a missing value keeps the safe default (3 s); 0 or a tiny value is raised
            string stale = GetValue(json, "staleTimeoutSeconds");
            if (stale != null && (!float.TryParse(stale, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds) || seconds < MinimumStaleTimeout))
                json = SetValue(json, "staleTimeoutSeconds", StaleTimeoutForVenue, changes);

            // showPersonTags (the numbered rings under people): written only when it must change
            // (a missing value means 1 = shown)
            string rings = GetValue(json, "showPersonTags");
            bool ringsNow = rings == null || rings.Trim() != "0";
            if (ringsNow != showPersonRings) json = SetValue(json, "showPersonTags", showPersonRings ? "1" : "0", changes);
            return json;
        }

        /// <summary>True if the settings have every exhibition value.</summary>
        public static bool IsReadyForVenue(DeepSpaceSettingsData s) =>
            s.noCursor == 1 && s.showDebugUi == 0 && s.simulatorInBuild == 0 && s.fullscreen == 1 && s.staleTimeoutSeconds >= MinimumStaleTimeout;

        /// <summary>The value written after "key": in a settings file (without quotes for numbers), or null if the key is missing.</summary>
        static string GetValue(string json, string key)
        {
            Match m = Regex.Match(json, $"\"{Regex.Escape(key)}\"\\s*:\\s*(\"[^\"]*\"|[^,\\s}}]+)");
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>Writes "key": value into the settings text: replaces the old value, or adds the key before the last "}".</summary>
        static string SetValue(string json, string key, string value, List<string> changes)
        {
            string old = GetValue(json, key);
            if (old != null)
            {
                bool same = old == value || (float.TryParse(old, NumberStyles.Float, CultureInfo.InvariantCulture, out float a) &&
                                             float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float b) && a == b);
                if (same) return json;
                changes?.Add($"{key}: {old} -> {value}");
                return Regex.Replace(json, $"(\"{Regex.Escape(key)}\"\\s*:\\s*)(\"[^\"]*\"|[^,\\s}}]+)", m => m.Groups[1].Value + value);
            }
            // missing: add it as the last entry (a comma goes after the entry that was last until now)
            int end = json.LastIndexOf('}');
            if (end < 0) return json;
            string before = json.Substring(0, end).TrimEnd();
            string comma = before.EndsWith("{") ? "" : ",";
            changes?.Add($"{key}: (missing) -> {value}");
            return before + comma + $"\n  \"{key}\": {value}\n" + json.Substring(end);
        }

        /// <summary>The text of the "done" dialog: what was built, which values were set, what to do next.</summary>
        static string VenueReport(string exePath, List<string> scenes, string settingsPath, List<string> changes, DeepSpaceSettingsData written)
        {
            string appName = Path.GetFileName(exePath);
            var text = new System.Text.StringBuilder();
            text.Append("Build finished.\n\n");
            text.Append("App: ").Append(exePath).Append("\n");
            text.Append("Scenes: ").Append(Path.GetFileNameWithoutExtension(scenes[0])).Append(" (opens when the app starts)");
            if (scenes.Count > 1) text.Append(", then 02 Coordinates & Calibration (Ctrl + 2 opens it, Ctrl + 2 again goes back)");
            text.Append("\n\nThe app's settings file is set for the exhibition:\n");
            foreach (var v in ExhibitionValues) text.Append($"  {v.key} {v.value}  ({v.meaning})\n");
            text.Append("  staleTimeoutSeconds 1 or more  (a person disappears soon after their tracking stops)\n");
            text.Append(written.showPersonTags != 0
                ? "  showPersonTags 1  (the numbered rings under people are shown, unless the scene removes them)\n"
                : "  showPersonTags 0  (the numbered rings under people are hidden)\n");
            text.Append(written.technicianKeys != 0
                ? "  technicianKeys 1  (Ctrl+H, Ctrl+T, Ctrl+2 work; set 0 in the file for opening hours)\n"
                : "  technicianKeys 0  (Ctrl+H, Ctrl+T, Ctrl+2 are off; set 1 in the file and restart to use them)\n");
            text.Append(changes.Count == 0 ? "(All of these were already set.)\n" : "Changed for this app: " + string.Join(", ", changes) + "\n");
            text.Append("The project's own settings file is unchanged.\n");
            text.Append($"{BuildInfoFileName} next to the app lists the scenes, these values, the technician keys (Ctrl+H, Ctrl+T, Ctrl+2, Alt+F4) and the log path.\n\n");
            text.Append($"Next: copy the whole folder \"{Path.GetFileName(Path.GetDirectoryName(exePath))}\" to the Deep Space computer and start {appName}. ");
            text.Append($"The settings are in {Path.GetFileNameWithoutExtension(exePath)}_Data\\Settings\\DeepSpaceSettings.txt (Notepad).");
            return text.ToString();
        }

        // ================================================================ test build of all scenes

        /// <summary>Builds Builds/StarterKit-&lt;date&gt; inside the project and shows the folder.</summary>
        [MenuItem("Deep Space Kit/Maintainers/Test Build of All Scenes (not for the venue)", priority = 201)]
        static void BuildWindowsFromMenu()
        {
            string folder = DefaultOutputFolder();
            bool ok = BuildWindows(folder, out string message);
            EditorUtility.DisplayDialog("Test Build of All Scenes", message, "OK");
            if (ok) EditorUtility.RevealInFinder(Path.Combine(folder, ExeName));
        }

        /// <summary>Batchmode entry point. Reads -buildOutput; exits with code 1 if the build or the settings check fails.</summary>
        public static void BuildWindowsFromCommandLine()
        {
            string folder = TuioTestSenderWindow.Argument("-buildOutput", DefaultOutputFolder());
            bool ok;
            string message;
            try { ok = BuildWindows(folder, out message); }
            catch (Exception e) { ok = false; message = e.ToString(); }

            if (ok) Debug.Log("[KitBuild] " + message);
            else
            {
                Debug.LogError("[KitBuild] FAILED: " + message);
                EditorApplication.Exit(1);
            }
        }

        static string DefaultOutputFolder()
        {
            return Path.GetFullPath(Path.Combine("Builds", "StarterKit-" + DateTime.Now.ToString("yyyy-MM-dd")));
        }

        /// <summary>
        /// Builds a 64-bit Windows player of all ticked Build Settings scenes into <paramref name="folder"/>, checks that
        /// DeepSpaceStarterKit_Data/Settings/DeepSpaceSettings.txt exists, and sets "noCursor": 0 in it (test, not exhibition).
        /// </summary>
        public static bool BuildWindows(string folder, out string message)
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                message = "Nothing was built: no scene is ticked in File > Build Profiles (Unity 2022: Build Settings).\n\n" +
                          "Open it and tick the scenes to test. If the example scenes are missing " +
                          "from that list, Deep Space Kit > Maintainers > Rebuild All Example Scenes puts them back (other scenes stay in the list). " +
                          "To build one scene for the exhibition, use Deep Space Kit > Build > Build for the Venue… instead.";
                return false;
            }
            // clear sentences instead of a half-imported app or an exception after the build
            if (IsInsideAssets(folder)) { message = InsideAssetsMessage(folder); return false; }
            if (!File.Exists(DeepSpaceRig.EditorSettingsPath)) { message = MissingSettingsMessage; return false; }

            Directory.CreateDirectory(folder);
            string exe = Path.Combine(folder, ExeName);
            if (!RunBuild(scenes, exe, out message)) return false;

            // The settings file must be next to the app (KitBuildPostprocessor copies it).
            string settings = SettingsFileOfApp(exe);
            if (!File.Exists(settings))
            {
                message = $"The test build finished, but its settings file is missing: {settings}";
                return false;
            }
            string project = File.ReadAllText(DeepSpaceRig.EditorSettingsPath);
            string expected = SetValue(project, "noCursor", "0", null);
            File.WriteAllText(settings, expected);

            message = $"Test build finished: {exe}\n" +
                      $"{scenes.Length} scenes (every ticked scene in File > Build Profiles; Unity 2022: Build Settings).\n\n" +
                      "Not an exhibition build: its settings file has \"noCursor\": 0 (mouse pointer, hint line " +
                      $"and all the navigation keys work). Settings file: {settings}\n\n" +
                      "For the exhibition: open the scene, then Deep Space Kit > Build > Build for the Venue…";
            return true;
        }

        // ================================================================ shared

        /// <summary>Runs Unity's build for 64-bit Windows. On failure <paramref name="message"/> says where to look.</summary>
        static bool RunBuild(string[] scenes, string exePath, out string message)
        {
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            Debug.Log($"[KitBuild] building {scenes.Length} scenes ({string.Join(", ", scenes.Select(Path.GetFileNameWithoutExtension))}) -> {exePath}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                message = $"The build did not finish ({summary.result}, {summary.totalErrors} errors).\n\n" +
                          "Open the Console (Window > General > Console): the first red line names the file and line " +
                          "to fix. Fix it and build again. (Needs \"Windows Build Support\" for this Unity version in Unity Hub.)";
                return false;
            }
            message = "";
            return true;
        }
    }

    /// <summary>
    /// The small window of "Build for the Venue…": shows which scene is built, asks for the app name
    /// and whether to add the calibration scene, then asks for an empty folder and builds.
    /// </summary>
    public class VenueBuildWindow : EditorWindow
    {
        const string FolderKey = "DeepSpaceKit.VenueBuild.LastFolder";

        string scenePath;
        string appName;
        bool withCalibration = true;
        bool showPersonRings = true; // "showPersonTags" in the app's settings file
        bool technicianKeys = true;  // "technicianKeys" in the app's settings file
        bool hasRig;

        public static void Open(string scenePath)
        {
            var window = CreateInstance<VenueBuildWindow>();
            window.titleContent = new GUIContent("Build for the Venue");
            window.scenePath = scenePath;
            // Product Name: keep the student's own; replace the kit's default name with the scene's name as a suggestion
            string product = PlayerSettings.productName;
            bool kitDefault = string.IsNullOrWhiteSpace(product) || product == KitSceneBuilder.KitProductName;
            window.appName = kitDefault && !KitPaths.IsInExamples(scenePath) ? Path.GetFileNameWithoutExtension(scenePath) : product;
            window.hasRig = SceneHasRig(scenePath);
            // the box starts as the project's settings file says (missing or unreadable = shown)
            KitSettingsFile.EnsureExists(); // made from the package default if it is missing
            // a missing file is read as "" (no exception); the build itself then says that the file is missing
            string settingsText = File.Exists(DeepSpaceRig.EditorSettingsPath) ? File.ReadAllText(DeepSpaceRig.EditorSettingsPath) : "";
            window.showPersonRings = !DeepSpaceSettingsData.TryParse(settingsText, out DeepSpaceSettingsData s, out _) ||
                                     s.showPersonTags != 0;
            window.technicianKeys = s == null || s.technicianKeys != 0;
            window.minSize = window.maxSize = new Vector2(540f, 520f);
            window.ShowUtility();
        }

        /// <summary>True if the scene file uses the Deep Space Rig (the prefab or the component).</summary>
        static bool SceneHasRig(string path)
        {
            string text = File.ReadAllText(path);
            string prefabGuid = AssetDatabase.AssetPathToGUID(KitSceneBuilder.PrefabPath);
            string scriptGuid = AssetDatabase.AssetPathToGUID(KitPaths.RigScriptPath);
            return (prefabGuid.Length > 0 && text.Contains(prefabGuid)) || (scriptGuid.Length > 0 && text.Contains(scriptGuid));
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Builds a Windows app of the open scene for the Deep Space computer.", EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Scene", Path.GetFileNameWithoutExtension(scenePath) + "   (opens when the app starts)");
            if (!hasRig)
                EditorGUILayout.HelpBox("This scene has no Deep Space Rig: the app will not show wall and floor correctly or " +
                                        "receive tracking. Start from a copy of an example (Deep Space Kit > Duplicate This Example…).", MessageType.Warning);

            appName = EditorGUILayout.TextField(new GUIContent("App name", "Saved as Player Settings > Product Name."), appName);
            string fileName = KitBuildTools.AppFileName(appName, Path.GetFileNameWithoutExtension(scenePath));
            EditorGUILayout.LabelField(" ", $"The app will be called {fileName}.exe", EditorStyles.miniLabel);

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(scenePath == KitBuildTools.CalibrationScene || !File.Exists(KitBuildTools.CalibrationScene)))
                withCalibration = EditorGUILayout.ToggleLeft("Also add 02 Coordinates & Calibration", withCalibration);
            EditorGUILayout.LabelField("Lines up the tracking on site. In the app, Ctrl + 2 opens it, Ctrl + 2 again goes back.",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space();
            showPersonRings = EditorGUILayout.ToggleLeft("Show the numbered rings under people", showPersonRings);
            EditorGUILayout.LabelField("The ring and number at each person's feet (PersonTags). Unticked: hidden in this app " +
                                       "(\"showPersonTags\": 0).", EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space();
            technicianKeys = EditorGUILayout.ToggleLeft("Technician keys work (turn off for opening hours)", technicianKeys);
            EditorGUILayout.LabelField("Ctrl+H (data panel), Ctrl+T (self-test), Ctrl+2 (calibration). Unticked: they do nothing " +
                                       "(\"technicianKeys\": 0; set 1 and restart to use them). Alt+F4 always quits.",
                                       EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("The app's settings file is set for the exhibition: no mouse pointer, hint line or captions; " +
                                    "data display hidden (technicians: Ctrl+H); mouse simulator off; fullscreen. " +
                                    "BUILD_INFO.txt next to the app lists the technician keys. The project's own settings file is unchanged.",
                                    MessageType.Info);

            GUILayout.FlexibleSpace();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Cancel", GUILayout.Width(90f))) Close();
                if (GUILayout.Button("Choose an empty folder and build…", GUILayout.Width(240f)))
                {
                    ChooseFolderAndBuild();
                    GUIUtility.ExitGUI();
                }
            }
        }

        void ChooseFolderAndBuild()
        {
            string start = EditorPrefs.GetString(FolderKey, "");
            string folder = EditorUtility.SaveFolderPanel("Choose an EMPTY folder for the app (a new folder can be made here)", start, "");
            if (string.IsNullOrEmpty(folder)) return; // cancelled: the window stays open
            EditorPrefs.SetString(FolderKey, Path.GetDirectoryName(folder) ?? "");
            if (KitBuildTools.IsInsideAssets(folder)) // the window stays open: choose again
            {
                EditorUtility.DisplayDialog("Build for the Venue", KitBuildTools.InsideAssetsMessage(folder), "OK");
                return;
            }
            if (Directory.EnumerateFileSystemEntries(folder).Any())
            {
                EditorUtility.DisplayDialog("Build for the Venue",
                    $"The folder {folder} is not empty, so nothing was built.\n\n" +
                    "Click the button again and make a new folder in the folder window (e.g. \"Venue build\").", "OK");
                return;
            }

            string name = appName.Trim();
            if (name.Length > 0 && name != PlayerSettings.productName) PlayerSettings.productName = name;
            string scene = scenePath;              // copied before the window closes
            bool calibration = withCalibration;
            bool rings = showPersonRings;
            bool keys = technicianKeys;
            Close();
            bool ok = KitBuildTools.BuildVenue(scene, calibration, folder, out string exePath, out string message, rings, keys);
            EditorUtility.DisplayDialog("Build for the Venue", message, "OK");
            if (ok) EditorUtility.RevealInFinder(exePath);
        }
    }
}
