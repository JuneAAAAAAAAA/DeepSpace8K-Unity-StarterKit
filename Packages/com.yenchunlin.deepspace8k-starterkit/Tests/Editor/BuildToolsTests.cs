// Deep Space 8K Unity Starter Kit — tests for the build tools: "Rebuild All Example Scenes" keeps your own scenes and
// app name, and "Build for the Venue…" writes the exhibition values into the app's settings file.
// Only the small pure functions are tested here (no scenes are rebuilt, nothing is built).

using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSpaceKit.EditorTools;
using NUnit.Framework;
using UnityEditor;

namespace DeepSpaceKit.Tests
{
    public class BuildToolsTests
    {
        static readonly string[] Examples =
        {
            "Assets/Samples/Deep Space 8K Starter Kit/1.0.0/Examples/Scenes/00_StartHere.unity",
            "Assets/Samples/Deep Space 8K Starter Kit/1.0.0/Examples/Scenes/02_CoordinatesAndCalibration.unity",
        };

        // ---------------------------------------------------------------- Rebuild All Example Scenes

        [Test]
        public void Rebuild_KeepsMyOwnScenesInBuildSettings_ExamplesFirst()
        {
            var old = new[]
            {
                new EditorBuildSettingsScene("Assets/Projects/FloorPoem/FloorPoem.unity", true),
                new EditorBuildSettingsScene(Examples[1], false),
                new EditorBuildSettingsScene("Assets/Projects/Sketch/Sketch.unity", false),
                new EditorBuildSettingsScene("Assets/Projects/FloorPoem/FloorPoem.unity", true), // listed twice
            };
            EditorBuildSettingsScene[] merged = KitSceneBuilder.MergeBuildScenes(Examples, old);

            CollectionAssert.AreEqual(new[]
            {
                Examples[0], Examples[1], "Assets/Projects/FloorPoem/FloorPoem.unity", "Assets/Projects/Sketch/Sketch.unity",
            }, merged.Select(s => s.path).ToArray());
            Assert.IsTrue(merged[0].enabled && merged[1].enabled, "the examples are ticked again");
            Assert.IsTrue(merged[2].enabled, "my scene keeps its tick");
            Assert.IsFalse(merged[3].enabled, "an unticked scene of mine stays unticked");
        }

        [Test]
        public void Rebuild_KeepsACustomProductName_FillsInUnityDefaults()
        {
            Assert.AreEqual("FloorPoem", KitSceneBuilder.NameToKeep("FloorPoem", KitSceneBuilder.KitProductName, "MyUnityFolder"));
            Assert.AreEqual(KitSceneBuilder.KitProductName, KitSceneBuilder.NameToKeep("MyUnityFolder", KitSceneBuilder.KitProductName, "MyUnityFolder"));
            Assert.AreEqual(KitSceneBuilder.KitProductName, KitSceneBuilder.NameToKeep("", KitSceneBuilder.KitProductName, "MyUnityFolder"));
            Assert.AreEqual("My School", KitSceneBuilder.NameToKeep("My School", KitSceneBuilder.KitCompanyName, "DefaultCompany"));
            Assert.AreEqual(KitSceneBuilder.KitCompanyName, KitSceneBuilder.NameToKeep("DefaultCompany", KitSceneBuilder.KitCompanyName, "DefaultCompany"));
        }

        // ---------------------------------------------------------------- Build for the Venue

        [Test]
        public void VenueSettings_FromTheKitsSettingsFile_AreReadyForTheVenue()
        {
            string project = File.ReadAllText(DeepSpaceRig.EditorSettingsPath);
            var changes = new List<string>();
            string venue = KitBuildTools.ApplyExhibitionValues(project, changes);

            Assert.IsTrue(DeepSpaceSettingsData.TryParse(venue, out DeepSpaceSettingsData s, out string error), error);
            Assert.AreEqual(1, s.noCursor);
            Assert.AreEqual(0, s.showDebugUi);
            Assert.AreEqual(0, s.simulatorInBuild);
            Assert.AreEqual(1, s.fullscreen);
            Assert.GreaterOrEqual(s.staleTimeoutSeconds, 1f);
            Assert.IsTrue(KitBuildTools.IsReadyForVenue(s));

            // everything else is exactly as in the project's file
            Assert.IsTrue(DeepSpaceSettingsData.TryParse(project, out DeepSpaceSettingsData p, out _));
            Assert.AreEqual(p.tuioPort, s.tuioPort);
            Assert.AreEqual(p.displayLayout, s.displayLayout);
            Assert.AreEqual(p.floorWidthMeters, s.floorWidthMeters);
            Assert.AreEqual(p.scaleX, s.scaleX);
        }

        [Test]
        public void VenueSettings_ChangeOnlyTheExhibitionValues_AndSayWhatChanged()
        {
            const string json = "{\n  \"showDebugUi\": 1,\n  \"tuioPort\": 4444,\n  \"noCursor\": 0,\n\n  \"displayLayout\": \"dual\",\n" +
                                "  \"fullscreen\": 0,\n  \"flipX\": 1,\n  \"staleTimeoutSeconds\": 0,\n  \"simulatorInBuild\": 1\n}";
            var changes = new List<string>();
            string venue = KitBuildTools.ApplyExhibitionValues(json, changes);

            Assert.IsTrue(DeepSpaceSettingsData.TryParse(venue, out DeepSpaceSettingsData s, out string error), error);
            Assert.IsTrue(KitBuildTools.IsReadyForVenue(s), venue);
            Assert.AreEqual(3f, s.staleTimeoutSeconds, "0 (off) is raised to 3 s");
            Assert.AreEqual(4444, s.tuioPort);
            Assert.AreEqual("dual", s.displayLayout);
            Assert.AreEqual(1, s.flipX);
            StringAssert.Contains("\"tuioPort\": 4444,\n  \"noCursor\": 1,\n\n  \"displayLayout\"", venue, "layout of the file is kept");
            CollectionAssert.AreEquivalent(new[]
            {
                "noCursor: 0 -> 1", "showDebugUi: 1 -> 0", "simulatorInBuild: 1 -> 0", "fullscreen: 0 -> 1", "staleTimeoutSeconds: 0 -> 3.0",
                "technicianKeys: (missing) -> 1",
            }, changes);
        }

        [Test]
        public void VenueSettings_MissingValuesAreAdded_GoodValuesStay()
        {
            const string json = "{\n  \"tuioPort\": 3333,\n  \"noCursor\": 1,\n  \"staleTimeoutSeconds\": 2.5\n}";
            var changes = new List<string>();
            string venue = KitBuildTools.ApplyExhibitionValues(json, changes);

            Assert.IsTrue(DeepSpaceSettingsData.TryParse(venue, out DeepSpaceSettingsData s, out string error), error);
            Assert.IsTrue(KitBuildTools.IsReadyForVenue(s), venue);
            Assert.AreEqual(2.5f, s.staleTimeoutSeconds, "a value of 1 s or more is kept");
            CollectionAssert.DoesNotContain(changes, "noCursor: 1 -> 1");
            CollectionAssert.Contains(changes, "showDebugUi: (missing) -> 0");
        }

        // the box "Show the numbered rings under people"
        [Test]
        public void VenueSettings_PersonRings_WrittenOnlyWhenTheyMustChange()
        {
            const string json = "{\n  \"tuioPort\": 3333\n}";
            var changes = new List<string>();
            KitBuildTools.ApplyExhibitionValues(json, changes, showPersonRings: true);
            Assert.IsFalse(changes.Any(c => c.StartsWith("showPersonTags")), "missing = shown: nothing to write");

            changes.Clear();
            string hidden = KitBuildTools.ApplyExhibitionValues(json, changes, showPersonRings: false);
            Assert.IsTrue(DeepSpaceSettingsData.TryParse(hidden, out DeepSpaceSettingsData s, out string error), error);
            Assert.AreEqual(0, s.showPersonTags);
            CollectionAssert.Contains(changes, "showPersonTags: (missing) -> 0");

            changes.Clear();
            string shownAgain = KitBuildTools.ApplyExhibitionValues(hidden, changes, showPersonRings: true);
            Assert.IsTrue(DeepSpaceSettingsData.TryParse(shownAgain, out s, out _));
            Assert.AreEqual(1, s.showPersonTags);
            CollectionAssert.Contains(changes, "showPersonTags: 0 -> 1");
        }

        [Test]
        public void BuildInfo_ListsScenesValuesKeysAndTheLogFolder()
        {
            var scenes = new[] { "Assets/Projects/FloorPoem/FloorPoem.unity", KitBuildTools.CalibrationScene };
            DeepSpaceSettingsData.TryParse(KitBuildTools.ApplyExhibitionValues(File.ReadAllText(DeepSpaceRig.EditorSettingsPath), null),
                out DeepSpaceSettingsData s, out _);
            string info = KitBuildTools.BuildInfoText(new System.DateTime(2026, 12, 7, 18, 30, 0), "2022.3.43f1", "FloorPoem",
                "My School", "Floor Poem", scenes, s, new List<string> { "noCursor: 0 -> 1" });

            StringAssert.Contains("Built: 2026-12-07 18:30 with Unity 2022.3.43f1", info);
            StringAssert.Contains("  0  FloorPoem   (opens when the app starts)", info);
            StringAssert.Contains("  1  02_CoordinatesAndCalibration   (calibration: Ctrl+2 opens it, Ctrl+2 again goes back)", info);
            StringAssert.Contains("FloorPoem_Data\\Settings\\DeepSpaceSettings.txt", info);
            StringAssert.Contains("showDebugUi: 0   (the data display is hidden from visitors (technicians: Ctrl+H))", info);
            StringAssert.Contains("showPersonTags: 1", info);
            StringAssert.Contains("changed for this app: noCursor: 0 -> 1", info);
            foreach (string key in new[] { "Ctrl+H", "Ctrl+T", "Ctrl+2", "Alt+F4" }) StringAssert.Contains(key, info);
            StringAssert.Contains("%USERPROFILE%\\AppData\\LocalLow\\My School\\Floor Poem\\Player.log", info);

            // without scene 02, Ctrl+2 is said to do nothing
            string alone = KitBuildTools.BuildInfoText(System.DateTime.Now, "6000.3.12f1", "FloorPoem", "c", "p", new[] { scenes[0] }, s, new List<string>());
            StringAssert.Contains("Ctrl+2   (does nothing: the calibration scene 02 is not in this build)", alone);
        }

        [TestCase("FloorPoem", "Scene", "FloorPoem")]
        [TestCase("Floor: Poem?", "Scene", "Floor Poem")]
        [TestCase("  ", "MyScene", "MyScene")]
        [TestCase("Deep Space Starter Kit", "Scene", "Deep Space Starter Kit")]
        public void AppFileName_ComesFromProductName_WithoutForbiddenCharacters(string product, string scene, string expected)
        {
            Assert.AreEqual(expected, KitBuildTools.AppFileName(product, scene));
        }

        [Test]
        public void VenueBuild_RefusesAFolderThatIsNotEmpty()
        {
            string folder = Path.Combine(Path.GetTempPath(), "KitVenueTest" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "something.txt"), "keep me");
            try
            {
                Assert.IsFalse(KitBuildTools.BuildVenue(Examples[0], true, folder, out _, out string message));
                StringAssert.Contains("not empty", message);
                Assert.IsTrue(File.Exists(Path.Combine(folder, "something.txt")));
            }
            finally { Directory.Delete(folder, true); }
        }

        /// <summary>A build folder inside Assets is refused with a clear sentence, before anything is built.</summary>
        [Test]
        public void BuildFolder_InsideAssets_IsRefused()
        {
            string assets = UnityEngine.Application.dataPath;
            Assert.IsTrue(KitBuildTools.IsInsideAssets(assets), "Assets itself");
            Assert.IsTrue(KitBuildTools.IsInsideAssets(assets + "/My Build"), "a folder in Assets");
            Assert.IsTrue(KitBuildTools.IsInsideAssets("Assets/My Build"), "relative to the project");
            Assert.IsTrue(KitBuildTools.IsInsideAssets(assets.ToUpperInvariant() + "\\Builds\\App"), "Windows: other case and backslashes");
            Assert.IsFalse(KitBuildTools.IsInsideAssets(Path.Combine(assets, "..", "Builds")), "Builds next to Assets is fine");
            Assert.IsFalse(KitBuildTools.IsInsideAssets(assets + " backup"), "a folder whose name only starts like Assets");
            Assert.IsFalse(KitBuildTools.IsInsideAssets(Path.GetTempPath()));

            string folder = assets + "/KitTestBuild_NotCreated";
            Assert.IsFalse(KitBuildTools.BuildVenue(Examples[0], true, folder, out _, out string message));
            StringAssert.Contains("inside the project's Assets folder", message);
            Assert.IsFalse(Directory.Exists(folder), "nothing was created");
        }
    }
}
