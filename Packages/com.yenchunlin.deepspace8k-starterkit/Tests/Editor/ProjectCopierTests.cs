// Deep Space 8K Unity Starter Kit — tests for "Duplicate This Example…" (KitProjectCopier).
// The copy is written with import = false: Unity never imports or compiles the files, and the test deletes them
// again before it ends, so the project is left exactly as it was.

using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DeepSpaceKit.EditorTools;
using NUnit.Framework;
using UnityEditor;

namespace DeepSpaceKit.Tests
{
    public class ProjectCopierTests
    {
        // the examples are a sample of the package: their folder comes from KitPaths
        static string Example03Scene => KitPaths.ExampleScene("03_FollowDots");
        static string Example03Script => KitPaths.ScriptsFolder + "/E03_FollowDots.cs";

        string name, folder;
        bool projectsFolderExisted;

        [SetUp]
        public void SetUp()
        {
            name = "KitCopyTest" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
            folder = $"{KitProjectCopier.ProjectsFolder}/{name}";
            projectsFolderExisted = Directory.Exists(KitProjectCopier.ProjectsFolder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            if (!projectsFolderExisted && Directory.Exists(KitProjectCopier.ProjectsFolder)) Directory.Delete(KitProjectCopier.ProjectsFolder, true);
        }

        [Test]
        public void CopyOfExample03_HasRenamedScriptAndSceneThatUsesIt()
        {
            bool ok = KitProjectCopier.CopyExample(Example03Scene, name, false, out string scenePath, out string scriptPath, out string problem);
            Assert.IsTrue(ok, problem);
            Assert.AreEqual($"{folder}/{name}.unity", scenePath);
            Assert.AreEqual($"{folder}/{name}.cs", scriptPath);
            Assert.IsTrue(File.Exists(scenePath) && File.Exists(scriptPath) && File.Exists(scriptPath + ".meta"));

            // the script: renamed class in its own namespace, still finding the kit's helpers, own menu entry
            string code = File.ReadAllText(scriptPath);
            StringAssert.Contains($"public class {name} : MonoBehaviour", code);
            StringAssert.DoesNotContain("E03_FollowDots :", code);
            StringAssert.Contains("namespace MyProjects", code);
            StringAssert.Contains("using DeepSpaceKit;", code);
            StringAssert.Contains("using DeepSpaceKit.Examples;", code);
            StringAssert.Contains($"[AddComponentMenu(\"Projects/{name}\")]", code);

            // the scene: points to the new script's GUID instead of the example's
            string newGuid = File.ReadAllLines(scriptPath + ".meta")[1].Substring("guid: ".Length);
            string oldGuid = AssetDatabase.AssetPathToGUID(Example03Script);
            string scene = File.ReadAllText(scenePath);
            StringAssert.Contains("guid: " + newGuid, scene);
            StringAssert.DoesNotContain("guid: " + oldGuid, scene);
            Assert.AreNotEqual(oldGuid, newGuid);
        }

        [Test]
        public void SecondCopyWithTheSameName_IsRefused()
        {
            Assert.IsTrue(KitProjectCopier.CopyExample(Example03Scene, name, false, out _, out _, out string problem), problem);
            Assert.IsFalse(KitProjectCopier.CopyExample(Example03Scene, name, false, out _, out _, out problem));
            StringAssert.Contains("already exists", problem);
        }

        [TestCase("", TestName = "Name_Empty_IsRefused")]
        [TestCase("2Piece", TestName = "Name_StartsWithDigit_IsRefused")]
        [TestCase("My Piece", TestName = "Name_WithSpace_IsRefused")]
        [TestCase("Mein-Stück", TestName = "Name_WithDashOrAccent_IsRefused")]
        [TestCase("class", TestName = "Name_CSharpKeyword_IsRefused")]
        [TestCase("E03_FollowDots", TestName = "Name_ExistingClass_IsRefused")]
        [TestCase("GameObject", TestName = "Name_UnityClass_IsRefused")]
        public void BadNames_AreRefusedWithAnExplanation(string badName)
        {
            Assert.IsFalse(KitProjectCopier.IsValidName(badName, out string problem));
            Assert.IsFalse(string.IsNullOrEmpty(problem));
        }

        [Test]
        public void GoodName_IsAccepted()
        {
            Assert.IsTrue(KitProjectCopier.IsValidName(name, out string problem), problem);
        }

        // copies are "yours" and ready for the recipes (C) OnParticipantEntered and (F) OnParticipantExited
        [TestCase("03_FollowDots", "03", TestName = "CopyOf03_HasEventsAndOwnTitle")]  // already listens to both events
        [TestCase("07_Connections", "07", TestName = "CopyOf07_HasEventsAndOwnTitle")] // listens to none: gets both + OnDestroy
        [TestCase("11_Unity3DShowcase", "11", TestName = "CopyOf11_HasEventsAndOwnTitle")]
        [TestCase("04_DataInspector", "04", TestName = "CopyOf04_HasEventsAndOwnTitle")] // listens only to "exited"
        public void CopyOfExample_HasSubscribedEventsAndItsOwnTitle(string sceneName, string number)
        {
            string scenePath = KitPaths.ExampleScene(sceneName);
            Assert.IsTrue(KitProjectCopier.CopyExample(scenePath, name, false, out _, out string scriptPath, out string problem), problem);
            string code = File.ReadAllText(scriptPath);

            // first line: whose piece it is and where it came from
            StringAssert.StartsWith($"// {name}: copied from example {number} on ", code);
            // the wall caption and the data display show the new name instead of "07 · Connections"
            StringAssert.Contains($"ShowExampleText(transform, \"{name}\"", code); // through the tick box helper
            StringAssert.DoesNotContain($"\"{number} · ", code);
            AssertListensToBothEvents(code);
        }

        [Test]
        public void CopyOf07_GetsEmptyEventMethodsAboveStart()
        {
            string scenePath = KitPaths.ExampleScene("07_Connections");
            Assert.IsTrue(KitProjectCopier.CopyExample(scenePath, name, false, out _, out string scriptPath, out string problem), problem);
            string code = File.ReadAllText(scriptPath);
            int entered = code.IndexOf("void OnParticipantEntered(Participant p)");
            int exited = code.IndexOf("void OnParticipantExited(Participant p)");
            int start = code.IndexOf("void Start()");
            Assert.IsTrue(entered > 0 && exited > entered && start > exited, "the two new methods come just before Start");
            StringAssert.Contains("foreach (Participant someone in DeepSpace.Participants) OnParticipantEntered(someone);", code);
            StringAssert.Contains("void OnDestroy()", code);
        }

        /// <summary>
        /// 03, 10 and 11 connect both events to their own OnEntered / OnExited. Their copies say above Start that
        /// these are (C) and (F) of docs/RECIPES.md, so nobody adds a second pair with recipe 0. Copies of Empty Project use the
        /// recipes' names already and get no notes.
        /// </summary>
        [TestCase("03_FollowDots", TestName = "CopyOf03_SaysOnEnteredIsC_AndOnExitedIsF")]
        [TestCase("11_Unity3DShowcase", TestName = "CopyOf11_SaysOnEnteredIsC_AndOnExitedIsF")]
        public void CopyWithOwnEventMethods_SaysWhichIsCAndF(string sceneName)
        {
            string scenePath = KitPaths.ExampleScene(sceneName);
            Assert.IsTrue(KitProjectCopier.CopyExample(scenePath, name, false, out _, out string scriptPath, out string problem), problem);
            string code = File.ReadAllText(scriptPath);
            int notes = code.IndexOf(KitProjectCopier.HandlerNotesHeading, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(notes, 0, "the notes are there");
            Assert.Less(notes, code.IndexOf("void Start()", System.StringComparison.Ordinal), "the notes stand above Start");
            StringAssert.Contains("(C) When a person arrives, the kit already calls OnEntered (further down).", code);
            StringAssert.Contains("(F) When a person leaves, the kit already calls OnExited (further down).", code);
            StringAssert.Contains("Do not do recipe 0.", code);
            Assert.AreEqual(0, Regex.Matches(code, @"\bvoid\s+OnParticipantEntered\s*\(").Count, "no second (C) method");
        }

        [Test]
        public void CopyOfEmptyProject_GetsNoEventNotes()
        {
            string code = KitProjectCopier.AddEnterLeaveEvents(File.ReadAllText(KitPaths.ScriptsFolder + "/MyFirstInteraction.cs"));
            StringAssert.DoesNotContain(KitProjectCopier.HandlerNotesHeading, code);
        }

        /// <summary>
        /// Every code line that docs/RECIPES.md says to paste "instead of" must really be in the Empty Project template
        /// (MyFirstInteraction.cs), written exactly like that: otherwise a beginner looks for a line that does not exist.
        /// Only spans with a ";" count as code lines (not hints such as `if (floorObjects.TryGetValue(...)) { … }`).
        /// </summary>
        [Test]
        public void Recipes_EveryLineToReplace_IsInTheEmptyProjectTemplate()
        {
            const string recipesPath = "docs/RECIPES.md";
            if (!File.Exists(recipesPath)) Assert.Ignore("docs/RECIPES.md is not next to Assets (e.g. the kit as a package)");
            string template = Squeeze(File.ReadAllText(KitPaths.ScriptsFolder + "/MyFirstInteraction.cs"));
            int checkedLines = 0;
            // each paragraph (text up to the next empty line) that contains "**instead of**"
            foreach (string paragraph in Regex.Split(File.ReadAllText(recipesPath).Replace("\r\n", "\n"), @"\n\s*\n"))
            {
                int at = paragraph.IndexOf("**instead of**", System.StringComparison.Ordinal);
                if (at < 0) continue;
                foreach (Match code in Regex.Matches(paragraph.Substring(at), "`([^`]+;)`"))
                {
                    StringAssert.Contains(Squeeze(code.Groups[1].Value), template, "RECIPES says to replace a line the Empty Project template does not have: " + code.Groups[1].Value);
                    checkedLines++;
                }
            }
            Assert.GreaterOrEqual(checkedLines, 3, "recipe 3 (one line) and recipe 9 (two lines) were found");
        }

        /// <summary>The text with every run of spaces made one space (so indentation does not matter).</summary>
        static string Squeeze(string text) => Regex.Replace(text, @"\s+", " ");

        [Test]
        public void EventMethods_AreAddedSafely_ToEveryExampleScript()
        {
            // every example's code (and Empty Project's) after AddEnterLeaveEvents: both events connected and disconnected,
            // one Start and at most one OnDestroy, braces still balanced ("compiles-shaped")
            string folder = KitPaths.ScriptsFolder;
            var scripts = Directory.GetFiles(folder, "E*.cs").Where(f => Regex.IsMatch(Path.GetFileName(f), @"^E\d\d_"));
            Assert.GreaterOrEqual(scripts.Count(), 12, "E00 … E11 found");
            foreach (string file in scripts.Append(folder + "/MyFirstInteraction.cs"))
            {
                string original = File.ReadAllText(file);
                string code = KitProjectCopier.AddEnterLeaveEvents(original);
                AssertListensToBothEvents(code, Path.GetFileName(file));
                Assert.AreEqual(1, Regex.Matches(code, @"\bvoid\s+Start\s*\(").Count, file + ": one Start");
                Assert.LessOrEqual(Regex.Matches(code, @"\bvoid\s+OnDestroy\s*\(").Count, 1, file + ": one OnDestroy at most");
                Assert.LessOrEqual(Regex.Matches(code, @"\bvoid\s+OnParticipantEntered\s*\(").Count, 1, file);
                Assert.AreEqual(Balance(original), Balance(code), file + ": every new { has its }");
                Assert.AreEqual(KitProjectCopier.AddEnterLeaveEvents(code), code, file + ": adding twice changes nothing");
            }
        }

        /// <summary>Number of "{" minus number of "}" in the text.</summary>
        static int Balance(string code) => code.Count(c => c == '{') - code.Count(c => c == '}');

        static void AssertListensToBothEvents(string code, string what = "")
        {
            StringAssert.IsMatch(@"ParticipantEntered\s*\+=", code, what + ": subscribes to 'entered'");
            StringAssert.IsMatch(@"ParticipantExited\s*\+=", code, what + ": subscribes to 'exited'");
            StringAssert.IsMatch(@"ParticipantEntered\s*-=", code, what + ": unsubscribes from 'entered'");
            StringAssert.IsMatch(@"ParticipantExited\s*-=", code, what + ": unsubscribes from 'exited'");
        }

        [Test]
        public void EveryExampleScene_HasExactlyOneExampleScript()
        {
            foreach (string scene in Directory.GetFiles(KitPaths.ScenesFolder, "*.unity"))
                Assert.IsTrue(KitProjectCopier.TryFindScript(scene.Replace('\\', '/'), out _, out string problem), problem);
        }

        // ---------------------------------------------------------------- round 2

        /// <summary>
        /// The "+=" lines and the catch-up foreach are the LAST statements of Start, under the warning comment: a line that
        /// creates something must run before OnParticipantEntered is called for the people already on the floor.
        /// </summary>
        [TestCase("07_Connections", TestName = "CopyOf07_SubscribesAtTheEndOfStart")] // the copier adds the block
        [TestCase("03_FollowDots", TestName = "CopyOf03_SubscribesAtTheEndOfStart")]  // the example's own block gets the comment
        public void CopyOfExample_SubscribesAtTheEndOfStart(string sceneName)
        {
            string scenePath = KitPaths.ExampleScene(sceneName);
            Assert.IsTrue(KitProjectCopier.CopyExample(scenePath, name, false, out _, out string scriptPath, out string problem), problem);
            string body = StartBody(File.ReadAllText(scriptPath));

            int comment = body.IndexOf(KitProjectCopier.StartOrderComment, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(comment, 0, "the warning comment is inside Start");
            StringAssert.Contains("ParticipantEntered +=", body.Substring(comment));
            StringAssert.Contains("foreach (Participant", body.Substring(comment), "the catch-up comes after the comment");
            // below the comment: only comments, the "+=" lines and the catch-up foreach
            foreach (string line in body.Substring(comment).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
                Assert.IsTrue(line.StartsWith("//") || Regex.IsMatch(line, @"^DeepSpace\.Tracking\.Participant(Entered|Exited) \+= \w+;$") ||
                              line.StartsWith("foreach (Participant ") ||
                              line.StartsWith("if (DeepSpace.MissingRig(this)) return;"), // the "no rig" guard
                              $"\"{line}\" must be above the comment");
            // a scene without the Deep Space Rig: one warning instead of a NullReferenceException at "+="
            StringAssert.Contains("if (DeepSpace.MissingRig(this)) return;", body.Substring(comment), "the guard sits just above the \"+=\" lines");
            // above the comment: the example's own Start lines are all still there
            StringAssert.Contains("ExampleSetup.Apply(", body.Substring(0, comment));
        }

        /// <summary>The text between the "{" and the "}" of "void Start()".</summary>
        static string StartBody(string code)
        {
            Match start = Regex.Match(code, @"void\s+Start\s*\(\s*\)\s*\{");
            Assert.IsTrue(start.Success, "has a Start method");
            int open = start.Index + start.Length - 1;
            int close = KitProjectCopier.MatchingBrace(code, open);
            Assert.Greater(close, open, "Start has its closing brace");
            return code.Substring(open + 1, close - open - 1);
        }

        [TestCase("00_StartHere", TestName = "CopyOf00_IsRefused")]
        [TestCase("01_WallFloorIdentity", TestName = "CopyOf01_IsRefused")]
        [TestCase("02_CoordinatesAndCalibration", TestName = "CopyOf02_IsRefused")]
        public void ToolScenes_AreNotCopied(string sceneName)
        {
            string scenePath = KitPaths.ExampleScene(sceneName);
            Assert.IsFalse(KitProjectCopier.CopyExample(scenePath, name, false, out _, out _, out string problem));
            StringAssert.Contains("tools", problem);
            StringAssert.Contains("03 to 11", problem);
            Assert.IsFalse(Directory.Exists(folder), "nothing was written");
        }

        [Test]
        public void CopyOf07_HasTheExampleTextTickBox_AndTheStartingValuesNote()
        {
            string scenePath = KitPaths.ExampleScene("07_Connections");
            Assert.IsTrue(KitProjectCopier.CopyExample(scenePath, name, false, out _, out string scriptPath, out string problem), problem);
            string code = File.ReadAllText(scriptPath);

            StringAssert.Contains("// Numbers written after = in this file are only starting values: the scene keeps the value shown in the Inspector.", code);
            // the tick box is the first entry under "Parameters"
            StringAssert.IsMatch(@"\[Header\(""Parameters""\)\]\s*\n\s*\[Tooltip\([^\n]*\n\s*public bool showTheExampleTextOnTheWall = true;", code);
            // 07 writes its caption again from Update (ShowCaption): every caption goes through the helper that respects the tick box
            Assert.AreEqual(1, Regex.Matches(code, @"ExampleCaption\.Show\(").Count, "only the helper calls ExampleCaption.Show");
            StringAssert.Contains("caption = ShowExampleText(transform,", code);
            StringAssert.Contains("Transform ShowExampleText(Transform parent, string title, string whatHappens, string tryThis, float lowerBy = 0f)", code);
            // the first line of Update applies the tick box every frame
            StringAssert.IsMatch(@"void Update\(\)\s*\{\s*ExampleCaption\.SetVisible\(exampleText, showTheExampleTextOnTheWall\);", code);
        }

        [Test]
        public void ExampleTextTickBox_IsAddedSafely_ToEveryExampleScript()
        {
            string scriptsFolder = KitPaths.ScriptsFolder;
            foreach (string file in Directory.GetFiles(scriptsFolder, "E*.cs").Where(f => Regex.IsMatch(Path.GetFileName(f), @"^E(0[3-9]|1\d)_")))
            {
                string original = File.ReadAllText(file);
                string code = KitProjectCopier.AddExampleTextSwitch(original);
                Assert.AreEqual(Balance(original), Balance(code), file + ": every new { has its }");
                Assert.AreEqual(KitProjectCopier.AddExampleTextSwitch(code), code, file + ": adding twice changes nothing");
                if (!original.Contains("ExampleCaption.Show(")) continue;
                Assert.AreEqual(1, Regex.Matches(code, @"public bool showTheExampleTextOnTheWall").Count, file + ": one tick box");
                Assert.AreEqual(1, Regex.Matches(code, @"\bvoid\s+Update\s*\(").Count, file + ": one Update");
                Assert.AreEqual(1, Regex.Matches(code, @"ExampleCaption\.Show\(").Count, file + ": only the helper calls ExampleCaption.Show");
            }
            // Empty Project already has its own tick box: unchanged
            string first = File.ReadAllText(scriptsFolder + "/MyFirstInteraction.cs");
            Assert.AreEqual(first, KitProjectCopier.AddExampleTextSwitch(first));
        }

        [Test]
        public void MatchingBrace_SkipsBracesInStringsAndComments()
        {
            string code = "void A() { string s = \"}\"; char c = '{'; // }\n /* { */ if (x) { y = $\"{z}\"; } }";
            Assert.AreEqual(code.Length - 1, KitProjectCopier.MatchingBrace(code, code.IndexOf('{')));
        }
    }
}
