// Deep Space 8K Unity Starter Kit — tests for the venue keyboard setting ("technicianKeys"), the Shift + P calibration
// text and file, and the data panel's status sentence. Only small pure functions are tested (no scene, no build).

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using DeepSpaceKit.EditorTools;
using DeepSpaceKit.Examples;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeepSpaceKit.Tests
{
    public class VenueKeysAndCalibrationFileTests
    {
        // ---------------------------------------------------------------- technicianKeys

        [Test]
        public void TechnicianKeys_OffOnlyInABuiltAppWithZero()
        {
            Assert.IsTrue(DeepSpaceRig.TechnicianKeysAllowed(isEditor: false, technicianKeys: 1), "built app, 1: the keys work (default)");
            Assert.IsFalse(DeepSpaceRig.TechnicianKeysAllowed(isEditor: false, technicianKeys: 0), "built app, 0: opening hours, keys off");
            Assert.IsTrue(DeepSpaceRig.TechnicianKeysAllowed(isEditor: true, technicianKeys: 0), "the Editor always keeps the keys");
            Assert.AreEqual(1, new DeepSpaceSettingsData().technicianKeys, "default = 1");
        }

        [Test]
        public void TechnicianKeys_InTheKitsSettingsFile_AndOldFilesKeepTheDefault()
        {
            Assert.IsTrue(DeepSpaceSettingsData.TryParse(File.ReadAllText(DeepSpaceRig.EditorSettingsPath), out DeepSpaceSettingsData s, out string e), e);
            Assert.AreEqual(1, s.technicianKeys);
            StringAssert.Contains("\"technicianKeys\"", File.ReadAllText(DeepSpaceRig.EditorSettingsPath), "listed, so it can be found in Notepad");

            Assert.IsTrue(DeepSpaceSettingsData.TryParse("{ \"tuioPort\": 3333 }", out DeepSpaceSettingsData old, out e), e);
            Assert.AreEqual(1, old.technicianKeys, "a file without the key keeps the keys working");
        }

        [Test]
        public void VenueSettings_TechnicianKeys_AlwaysWrittenIntoTheAppsFile()
        {
            const string json = "{\n  \"tuioPort\": 3333\n}";
            var changes = new List<string>();
            string on = KitBuildTools.ApplyExhibitionValues(json, changes);
            Assert.IsTrue(DeepSpaceSettingsData.TryParse(on, out DeepSpaceSettingsData s, out string e), e);
            Assert.AreEqual(1, s.technicianKeys);
            StringAssert.Contains("\"technicianKeys\": 1", on, "written even though 1 is the default");
            CollectionAssert.Contains(changes, "technicianKeys: (missing) -> 1");

            changes.Clear();
            string off = KitBuildTools.ApplyExhibitionValues(on, changes, technicianKeys: false);
            Assert.IsTrue(DeepSpaceSettingsData.TryParse(off, out s, out e), e);
            Assert.AreEqual(0, s.technicianKeys);
            Assert.IsTrue(KitBuildTools.IsReadyForVenue(s), "0 is a valid venue setting");
            CollectionAssert.Contains(changes, "technicianKeys: 1 -> 0");
        }

        [Test]
        public void BuildInfo_SaysWhenTheTechnicianKeysAreOff_AndWhereShiftPWrites()
        {
            var scenes = new[] { "Assets/Projects/FloorPoem/FloorPoem.unity", KitBuildTools.CalibrationScene };
            DeepSpaceSettingsData.TryParse(KitBuildTools.ApplyExhibitionValues(File.ReadAllText(DeepSpaceRig.EditorSettingsPath), null, technicianKeys: false),
                out DeepSpaceSettingsData off, out _);
            string info = KitBuildTools.BuildInfoText(new System.DateTime(2026, 12, 8, 20, 0, 0), "2022.3.43f1", "FloorPoem", "c", "p",
                scenes, off, new List<string>());
            StringAssert.Contains("technicianKeys: 0", info);
            StringAssert.Contains("OFF in this app", info);
            StringAssert.Contains("CALIBRATION_<date-time>.txt", info);
            StringAssert.Contains("Shift+P BEFORE any restart", info);
            StringAssert.Contains("the settings file is right, not this list", info);
            StringAssert.Contains("\"Settings loaded from\"", info);

            DeepSpaceSettingsData.TryParse(KitBuildTools.ApplyExhibitionValues(File.ReadAllText(DeepSpaceRig.EditorSettingsPath), null), out DeepSpaceSettingsData on, out _);
            string normal = KitBuildTools.BuildInfoText(System.DateTime.Now, "2022.3.43f1", "FloorPoem", "c", "p", scenes, on, new List<string>());
            StringAssert.Contains("technicianKeys: 1", normal);
            StringAssert.DoesNotContain("OFF in this app", normal);
        }

        // ---------------------------------------------------------------- Shift + P

        [Test]
        public void CalibrationText_UsesADot_AlsoOnAGermanComputer()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-AT"); // decimal comma
                var s = new DeepSpaceSettingsData { flipX = 1, scaleX = 1.01f, scaleY = 0.99f, offsetXMeters = 0.05f, offsetYMeters = -0.1f };
                string text = DeepSpaceRig.CalibrationPasteText(s);
                StringAssert.Contains("\"flipX\": 1,", text);
                StringAssert.Contains("\"scaleX\": 1.010,", text);
                StringAssert.Contains("\"offsetYMeters\": -0.100,", text);
                StringAssert.DoesNotContain("1,010", text);

                // pasted into a file, the values are read back exactly
                Assert.IsTrue(DeepSpaceSettingsData.TryParse("{\n" + text.TrimEnd(',') + "\n}", out DeepSpaceSettingsData back, out string e), e);
                Assert.AreEqual(1.01f, back.scaleX, 1e-4f);
                Assert.AreEqual(-0.1f, back.offsetYMeters, 1e-4f);
            }
            finally { Thread.CurrentThread.CurrentCulture = before; }
        }

        [Test]
        public void CalibrationFile_IsWrittenWithDateTimeName()
        {
            Assert.AreEqual("CALIBRATION_2026-12-08_20-15-03.txt", DeepSpaceRig.CalibrationFileName(new System.DateTime(2026, 12, 8, 20, 15, 3)));

            string folder = Path.Combine(Path.GetTempPath(), "KitCalibTest" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(folder);
            try
            {
                var s = new DeepSpaceSettingsData { scaleX = 1.02f, offsetXMeters = 0.15f };
                string path = DeepSpaceRig.WriteCalibrationFile(folder, new System.DateTime(2026, 12, 8, 20, 15, 3), s, out string error);
                Assert.IsNotNull(path, error);
                Assert.AreEqual(Path.Combine(folder, "CALIBRATION_2026-12-08_20-15-03.txt"), path);
                string text = File.ReadAllText(path);
                StringAssert.Contains("\"scaleX\": 1.020,", text);
                StringAssert.Contains("\"offsetXMeters\": 0.150,", text);
                StringAssert.Contains("DeepSpaceSettings.txt", text, "says where to paste");
                StringAssert.Contains(DeepSpaceRig.PasteCommaNote, text, "says what to do with the last comma");

                Assert.IsNull(DeepSpaceRig.WriteCalibrationFile(Path.Combine(folder, "missing", "folder"), System.DateTime.Now, s, out error),
                    "a folder that cannot be written gives null ...");
                Assert.IsNotEmpty(error, "... and the reason");
            }
            finally { Directory.Delete(folder, true); }
        }

        /// <summary>
        /// Shift + P in example 02: the file next to the app, or in the Player.log folder when the app's folder
        /// cannot be written to, or a clear "could not write" — and the wall message says which.
        /// </summary>
        [Test]
        public void ShiftP_SavesNextToTheApp_OrInThePlayerLogFolder_AndSaysWhere()
        {
            string root = Path.Combine(Path.GetTempPath(), "KitShiftPTest" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
            string app = Path.Combine(root, "FloorPoem"), logFolder = Path.Combine(root, "LocalLow");
            string missing = Path.Combine(root, "missing", "folder"); // cannot be written to: it does not exist
            Directory.CreateDirectory(app);
            Directory.CreateDirectory(logFolder);
            var when = new System.DateTime(2026, 12, 8, 20, 15, 3);
            var s = new DeepSpaceSettingsData { offsetXMeters = 0.15f };
            try
            {
                // 1. the app's folder can be written to: the file is there, the wall names it
                string path = E02_CoordinatesAndCalibration.SaveCalibration(app, logFolder, when, s, out string message, out bool failed);
                Assert.AreEqual(Path.Combine(app, "CALIBRATION_2026-12-08_20-15-03.txt"), path);
                Assert.IsTrue(File.Exists(path));
                Assert.IsFalse(failed);
                StringAssert.Contains("Saved to CALIBRATION_2026-12-08_20-15-03.txt", message);
                StringAssert.Contains("next to the app", message);
                StringAssert.Contains("paste into the settings file", message);

                // 2. the app's folder is read-only: the file goes to the Player.log folder, and the wall names that folder
                LogAssert.Expect(LogType.Warning, new Regex("Could not write the calibration file in .*Trying the Player.log folder"));
                path = E02_CoordinatesAndCalibration.SaveCalibration(missing, logFolder, when, s, out message, out failed);
                Assert.AreEqual(Path.Combine(logFolder, "CALIBRATION_2026-12-08_20-15-03.txt"), path);
                Assert.IsTrue(File.Exists(path));
                Assert.IsFalse(failed);
                StringAssert.Contains("Player.log folder", message);
                StringAssert.Contains(logFolder, message.Replace("\n", ""), "the full folder, perhaps over two lines");

                // 3. neither works: nothing written, the wall says so in plain words
                LogAssert.Expect(LogType.Warning, new Regex("Could not write the calibration file in"));
                LogAssert.Expect(LogType.Warning, new Regex("Could not write the calibration file .*Paste into"));
                path = E02_CoordinatesAndCalibration.SaveCalibration(missing, missing, when, s, out message, out failed);
                Assert.IsNull(path);
                Assert.IsTrue(failed);
                StringAssert.StartsWith("Could not write the file: see Player.log", message);

                // 4. in the Editor (no app folder) no file is written
                Assert.IsNull(E02_CoordinatesAndCalibration.SaveCalibration(null, null, when, s, out message, out failed));
                Assert.IsFalse(failed);
                StringAssert.Contains("Console", message);
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public void BreakLongPath_SplitsAfterASlash_AndKeepsEveryCharacter()
        {
            const string shortPath = @"C:\Venue\App";
            Assert.AreEqual(shortPath, E02_CoordinatesAndCalibration.BreakLongPath(shortPath, 44), "short: one line");
            const string longPath = @"C:\Users\technician\AppData\LocalLow\DefaultCompany\FloorPoemForTheDeepSpace";
            string broken = E02_CoordinatesAndCalibration.BreakLongPath(longPath, 44);
            Assert.AreEqual(longPath, broken.Replace("\n", ""), "no character lost");
            StringAssert.Contains("\\\n", broken, "the break comes right after a backslash");
            foreach (string line in broken.Split('\n')) Assert.LessOrEqual(line.Length, 46);
        }

        // ---------------------------------------------------------------- data panel status sentence

        [Test]
        public void StatusText_SaysSimulatorOnly_WhenOnlySimulatedPeopleExist()
        {
            Assert.AreEqual("No tracking data yet", DeepSpaceHud.StatusText(true, -1f, 0));
            Assert.AreEqual("No tracking data yet (simulator only)", DeepSpaceHud.StatusText(true, -1f, 3));
            Assert.AreEqual("Receiving tracking data ✓", DeepSpaceHud.StatusText(true, 0.2f, 0), "empty alive frames from a real tracker count");
            Assert.AreEqual("Tracking data stopped 4 s ago", DeepSpaceHud.StatusText(true, 4f, 0));
            Assert.AreEqual("Not listening for tracking data", DeepSpaceHud.StatusText(false, -1f, 3));
        }

        // ---------------------------------------------------------------- broken settings file

        /// <summary>A typo in the settings file: an ERROR with the path in the log, built-in values, and "BROKEN FILE" on the data panel.</summary>
        [Test]
        public void BrokenSettingsText_LogsAnError_AndThePanelSaysBrokenFile()
        {
            var go = new GameObject("Test Rig (settings)");
            try
            {
                DeepSpaceRig rig = go.AddComponent<DeepSpaceRig>(); // in Edit mode Awake does not run: nothing else is loaded
                LogAssert.Expect(LogType.Error, new Regex(@"BrokenTest\.txt has an error and was NOT used: .+"));
                rig.LoadSettingsFromText("{ \"tuioPort\": 3333, \"showDebugUi\": 0 \"noCursor\": 0 }", "C:/Venue/BrokenTest.txt"); // missing comma
                Assert.IsTrue(rig.SettingsFileBroken);
                Assert.AreEqual("BROKEN FILE – using built-in values", rig.SettingsSummary);
                Assert.AreEqual(1, rig.Settings.showDebugUi, "the built-in value, not the one in the broken file");
                StringAssert.Contains("Settings: BROKEN FILE – using built-in values", DeepSpaceHud.SettingsLine(rig.SettingsSummary, rig.SettingsFileBroken));

                rig.LoadSettingsFromText("{ \"tuioPort\": 3333, \"showDebugUi\": 0 }", "C:/Venue/Fixed.txt");
                Assert.IsFalse(rig.SettingsFileBroken);
                Assert.AreEqual(0, rig.Settings.showDebugUi);
                Assert.AreEqual("Settings: file", DeepSpaceHud.SettingsLine(rig.SettingsSummary, rig.SettingsFileBroken));
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ---------------------------------------------------------------- Editor preference

        [Test]
        public void RecompileSetting_OnlyUnitysDefaultIsChanged()
        {
            Assert.AreEqual(KitRecompileSetting.RecompileAfterFinishedPlaying, KitRecompileSetting.NewValue(KitRecompileSetting.RecompileAndContinuePlaying));
            Assert.AreEqual(KitRecompileSetting.RecompileAfterFinishedPlaying, KitRecompileSetting.NewValue(KitRecompileSetting.RecompileAfterFinishedPlaying));
            Assert.AreEqual(KitRecompileSetting.StopPlayingAndRecompile, KitRecompileSetting.NewValue(KitRecompileSetting.StopPlayingAndRecompile), "a choice is kept");
        }

        // ---------------------------------------------------------------- example 02: size keys

        [Test]
        public void CalibrationSize_StaysBetweenHalfAndDouble()
        {
            Assert.AreEqual(1.01f, E02_CoordinatesAndCalibration.StepScale(1f, 0.01f), 1e-5f);
            Assert.AreEqual(0.5f, E02_CoordinatesAndCalibration.StepScale(0.505f, -0.01f), 1e-5f, "stops exactly at 0.5");
            Assert.AreEqual(0.5f, E02_CoordinatesAndCalibration.StepScale(0.5f, -0.01f), 1e-5f, "never below 0.5 (0 or negative would jump or mirror)");
            Assert.AreEqual(2f, E02_CoordinatesAndCalibration.StepScale(1.995f, 0.01f), 1e-5f, "stops exactly at 2");
            Assert.AreEqual(2f, E02_CoordinatesAndCalibration.StepScale(2f, 0.01f), 1e-5f);
            Assert.AreEqual(0.3f, E02_CoordinatesAndCalibration.StepScale(0.3f, -0.01f), 1e-5f, "a file value outside the range is left alone ...");
            Assert.AreEqual(0.31f, E02_CoordinatesAndCalibration.StepScale(0.3f, 0.01f), 1e-5f, "... and a step towards the range works");
        }
    }
}
