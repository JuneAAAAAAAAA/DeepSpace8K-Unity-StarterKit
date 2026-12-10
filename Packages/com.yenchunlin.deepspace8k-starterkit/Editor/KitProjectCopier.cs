// Deep Space 8K Unity Starter Kit — Editor
// "Make it yours": copies an example (its scene AND its script) into your own folder, under your own name.
//
//   Deep Space Kit > Duplicate This Example…   copies the example scene that is open now
//   Deep Space Kit > New Project…              copies Empty Project (a blank starting point)
//
// What happens when you type the name "FloorPoem" while example 03 is open:
//   1. Assets/Projects/FloorPoem/FloorPoem.cs     a copy of E03_FollowDots.cs; the class is renamed to FloorPoem
//   2. Assets/Projects/FloorPoem/FloorPoem.unity  a copy of 03_FollowDots.unity that uses FloorPoem instead of E03_FollowDots
//   3. the new scene is added to File > Build Profiles (Unity 2022: Build Settings), opened, and the script is selected in the Project window.
// The copied script also becomes "yours": its first line says when it was copied, the wall caption
// and the data display show "FloorPoem" instead of "03 · Follow Dots", and it gets the two event methods
// OnParticipantEntered / OnParticipantExited (empty, already connected at the END of Start) if the example did not
// have them, so the recipes in docs/RECIPES.md can be pasted into any copy, and a "Parameters" tick box
// "Show The Example Text On The Wall" that hides the example's wall caption.
// The original example is never changed, so you can always go back to it.
// Not copied: the kit's tools 00 Start Here, 01 Wall & Floor and 02 Coordinates & Calibration, and nothing during Play.
//
// How the scene is pointed at the new script: Unity remembers which script a component uses by the script's
// GUID (a unique id stored in the script's .meta file). We give the new script a new GUID and replace the old
// GUID with the new one in the copied scene file (scenes are text files).
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeepSpaceKit.EditorTools
{
    public static class KitProjectCopier
    {
        /// <summary>Where students' own projects go, one sub-folder per project.</summary>
        public const string ProjectsFolder = "Assets/Projects";

        /// <summary>The blank starting point used by "New Project…".</summary>
        // In the imported examples folder (see KitPaths); null when the examples are not imported.
        public static string EmptyProjectScene => KitPaths.ExampleScene("EmptyProject");

        /// <summary>Where the example scenes are, for the messages below.</summary>
        static string ScenesFolderText => KitPaths.ScenesFolder ?? "the Examples folder (import the Examples in the Package Manager first)";

        // ---------------------------------------------------------------- menu items

        [MenuItem("Deep Space Kit/Duplicate This Example…", priority = 13)]
        static void MakeCopyOfOpenScene()
        {
            // a copy made while playing would copy the example as it is on disk, not what you see, and the
            // new scene cannot be opened during Play: so ask to stop first
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Duplicate This Example", StopPlayFirst, "OK");
                return;
            }
            // the copy is made from the scene file on disk, so unsaved changes must be saved (or dropped) first
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string scenePath = EditorSceneManager.GetActiveScene().path;
            if (string.IsNullOrEmpty(scenePath))
            {
                EditorUtility.DisplayDialog("Duplicate This Example", $"Open an example scene first (double-click it in {ScenesFolderText}), then choose this menu again.", "OK");
                return;
            }
            if (IsToolScene(scenePath, out string problem) || !TryFindScript(scenePath, out string scriptPath, out problem))
            {
                EditorUtility.DisplayDialog("Duplicate This Example", problem, "OK");
                return;
            }
            string suggestion = "My" + Regex.Replace(Path.GetFileNameWithoutExtension(scriptPath), @"^E\d+_", "");
            ProjectNameWindow.Ask("Duplicate This Example", $"Copy \"{Path.GetFileNameWithoutExtension(scenePath)}\" into {ProjectsFolder}/ under a new name.",
                suggestion, name => CopyAndOpen(scenePath, name));
        }

        [MenuItem("Deep Space Kit/New Project…", priority = 14)]
        public static void NewEmptyProject()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("New Project", "Stop Play first, then choose this menu again.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!KitPaths.ExamplesImported) // Empty Project is part of the examples sample
            {
                EditorUtility.DisplayDialog("New Project", KitPaths.ImportExamplesHint, "OK");
                return;
            }
            ProjectNameWindow.Ask("New Project", $"Create a new project from \"Empty Project\" in {ProjectsFolder}/.",
                "MyProject", name => CopyAndOpen(EmptyProjectScene, name));
        }

        /// <summary>What Duplicate This Example says when it is chosen during Play.</summary>
        public static string StopPlayFirst =>
            $"Stop Play first, then open the example's scene (double-click it in {ScenesFolderText}) and choose this menu again.";

        /// <summary>
        /// True (with a friendly <paramref name="message"/>) for the kit's three tool scenes 00, 01 and 02:
        /// the menu, the wall / floor check and the calibration. They are tools for using the kit, not starting points for a
        /// piece. Only the kit's own scenes count: a scene of yours called "01_..." in Assets/Projects can be copied.
        /// </summary>
        public static bool IsToolScene(string scenePath, out string message)
        {
            message = null;
            string file = Path.GetFileNameWithoutExtension(scenePath ?? "");
            if (!KitPaths.IsInExamples(scenePath) || !Regex.IsMatch(file, @"^0[0-2]_")) return false;
            message = $"\"{file}\" is one of the kit's tools (00 menu, 01 wall and floor check, 02 coordinates and calibration) " +
                      "and is not copied.\n\n" +
                      $"Open an example from 03 to 11 (double-click it in {ScenesFolderText}) and choose this menu again, " +
                      "or use Deep Space Kit > New Project…";
            return true;
        }

        /// <summary>Makes the copy, adds it to Build Settings, opens it and selects the new script.</summary>
        static void CopyAndOpen(string scenePath, string name)
        {
            if (!CopyExample(scenePath, name, true, out string newScene, out string newScript, out string problem))
            {
                EditorUtility.DisplayDialog("Duplicate This Example", problem, "OK");
                return;
            }

            // add the new scene to Build Settings, so it can be built and reached with the kit's keys
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == newScene)) scenes.Add(new EditorBuildSettingsScene(newScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            EditorSceneManager.OpenScene(newScene);
            // The new script is compiled now; Unity then reloads all scripts. OpenAfterReload (below) finishes the job.
            SessionState.SetString(PendingKey, newScene + "|" + newScript);
            Debug.Log($"[Kit] Copy created: {newScene} and {newScript}. Edit the script; the original example is unchanged.");
        }

        const string PendingKey = "DeepSpaceKit.ProjectCopier.Pending";

        /// <summary>
        /// After the new script has been compiled: open the new scene again (so its component is surely connected to
        /// the new script) and select the script, so a double click opens it in the code editor.
        /// </summary>
        [DidReloadScripts]
        static void OpenAfterReload()
        {
            string pending = SessionState.GetString(PendingKey, "");
            if (pending.Length == 0) return;
            SessionState.EraseString(PendingKey);
            string[] parts = pending.Split('|');
            EditorApplication.delayCall += () =>
            {
                if (!EditorSceneManager.GetActiveScene().isDirty) EditorSceneManager.OpenScene(parts[0]);
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(parts[1]);
                Selection.activeObject = script;
                EditorGUIUtility.PingObject(script);
            };
        }

        // ---------------------------------------------------------------- the copy itself (no windows; used by the test too)

        /// <summary>
        /// Copies the scene at <paramref name="scenePath"/> and its example script into ProjectsFolder/name/, renaming the
        /// script's class to <paramref name="name"/>. With <paramref name="import"/> = false only the files are written
        /// (Unity does not import or compile them; the EditMode test uses this and then deletes them).
        /// Returns false with a plain-language <paramref name="problem"/> if something is wrong.
        /// </summary>
        public static bool CopyExample(string scenePath, string name, bool import, out string newScenePath, out string newScriptPath, out string problem)
        {
            newScenePath = newScriptPath = null;
            if (!IsValidName(name, out problem)) return false;
            if (!File.Exists(scenePath)) { problem = $"The scene {scenePath} does not exist."; return false; }
            if (IsToolScene(scenePath, out problem)) return false;
            if (!TryFindScript(scenePath, out string scriptPath, out problem)) return false;

            string folder = $"{ProjectsFolder}/{name}";
            newScriptPath = $"{folder}/{name}.cs";
            newScenePath = $"{folder}/{name}.unity";

            // 1. the script: same code, new class name, its own title on the wall, enter / leave events ready to use,
            //    and a new GUID in its .meta file
            string oldClass = Path.GetFileNameWithoutExtension(scriptPath);
            string code = RenameClass(File.ReadAllText(scriptPath), oldClass, name, Path.GetFileName(scenePath));
            code = MakeTitlesYours(code, name);
            code = AddEnterLeaveEvents(code);
            code = AddExampleTextSwitch(code);
            string newGuid = GUID.Generate().ToString();
            Directory.CreateDirectory(folder);
            File.WriteAllText(newScriptPath, code);
            File.WriteAllText(newScriptPath + ".meta", ScriptMeta(newGuid));

            // 2. the scene: same content, but every reference to the old script now points to the new one
            string oldGuid = AssetDatabase.AssetPathToGUID(scriptPath);
            string scene = File.ReadAllText(scenePath).Replace("guid: " + oldGuid, "guid: " + newGuid);
            File.WriteAllText(newScenePath, scene);

            if (import) AssetDatabase.Refresh(); // imports the folder, the scene and the script (and starts compiling)
            return true;
        }

        /// <summary>
        /// The example script used by a scene: the scene file lists the GUID of every script it uses ("m_Script: … guid: …").
        /// The kit's own runtime scripts (rig, tracking …) are skipped; exactly one script must remain.
        /// </summary>
        public static bool TryFindScript(string scenePath, out string scriptPath, out string problem)
        {
            scriptPath = null;
            var scripts = new List<string>();
            foreach (Match m in Regex.Matches(File.ReadAllText(scenePath), @"m_Script: \{fileID: 11500000, guid: ([0-9a-f]{32})"))
            {
                string path = AssetDatabase.GUIDToAssetPath(m.Groups[1].Value);
                if (path.EndsWith(".cs") && !KitPaths.IsInPackage(path) && !scripts.Contains(path)) scripts.Add(path);
            }
            if (scripts.Count == 1)
            {
                scriptPath = scripts[0];
                problem = null;
                return true;
            }
            problem = scripts.Count == 0
                ? $"No example script found in {Path.GetFileName(scenePath)}. Open one of the example scenes (03 … 11 or Empty Project) and try again."
                : $"{Path.GetFileName(scenePath)} uses several scripts ({string.Join(", ", scripts.Select(Path.GetFileName))}). " +
                  "Copy the scene (Ctrl+D in the Project window) and the scripts by hand.";
            return false;
        }

        /// <summary>
        /// The copied code: class renamed, its own namespace "MyProjects" (with "using" lines so the kit's helpers
        /// are still found), its own Add Component menu entry, and a first line that says where it came from.
        /// </summary>
        public static string RenameClass(string code, string oldClass, string newClass, string fromScene, DateTime? date = null)
        {
            code = Regex.Replace(code, $@"\b{Regex.Escape(oldClass)}\b", newClass);
            code = Regex.Replace(code, @"\[AddComponentMenu\(""[^""]*""\)\]", $"[AddComponentMenu(\"Projects/{newClass}\")]");
            if (Regex.IsMatch(code, @"namespace\s+DeepSpaceKit\.Examples\b"))
            {
                code = Regex.Replace(code, @"namespace\s+DeepSpaceKit\.Examples\b", "namespace MyProjects");
                // put the two "using" lines after the last existing one at the top of the file
                MatchCollection usings = Regex.Matches(code, @"^using [^;\n]+;[ \t]*\r?\n", RegexOptions.Multiline);
                int insertAt = usings.Count > 0 ? usings[usings.Count - 1].Index + usings[usings.Count - 1].Length : 0;
                code = code.Insert(insertAt, "using DeepSpaceKit;\nusing DeepSpaceKit.Examples;\n");
            }
            // The first lines say that this file is yours now; the example's own notes stay below them.
            Match number = Regex.Match(fromScene, @"^(\d\d)_");
            string source = fromScene == "EmptyProject" ? "Empty Project" // "99_YourProject" is the scene's older name
                : number.Success ? "example " + number.Groups[1].Value : fromScene;
            string day = (date ?? DateTime.Now).ToString("yyyy-MM-dd");
            string origin = $"// {newClass}: copied from {source} on {day} ({oldClass}.cs, {fromScene}).\n" +
                            "// Edits here do not change the original example.\n" +
                            "// Numbers written after = in this file are only starting values: the scene keeps the value shown in the Inspector.\n" +
                            "// The notes below are the original example's notes.\n//\n";
            return origin + code;
        }

        /// <summary>
        /// The copy shows its own name instead of the example's: the title of the wall caption
        /// ("07 · Connections" becomes "MyConnections") and the start of the note in the data display (key H).
        /// </summary>
        public static string MakeTitlesYours(string code, string newClass)
        {
            // ExampleCaption.Show(transform, "07 · Connections", ...  ->  ExampleCaption.Show(transform, "MyConnections", ...
            code = Regex.Replace(code, @"(ExampleCaption\.Show\(\s*transform\s*,\s*)""(?:[^""\\]|\\.)*""", $"${{1}}\"{newClass}\"");
            // ExampleSetup.Apply("07 · A line between ...  ->  ExampleSetup.Apply("MyConnections · A line between ...
            code = Regex.Replace(code, @"(ExampleSetup\.Apply\(\s*)""\d\d · ", $"${{1}}\"{newClass} · ");
            return code;
        }

        /// <summary>The name of the "Parameters" tick box that shows or hides the example text in a copy (as in Empty Project).</summary>
        public const string ExampleTextSwitch = "showTheExampleTextOnTheWall";

        /// <summary>
        /// Gives a copy the tick box "Show The Example Text On The Wall" (under Parameters, ticked), like Empty Project has.
        /// Why: some examples write their caption again while playing (07 does it when Connect Distance changes), so deleting
        /// one line was not enough to get rid of the text. In the copy:
        ///   * every ExampleCaption.Show(...) becomes ShowExampleText(...), a small method added at the end of the class
        ///     that remembers the caption and shows it only while the tick box is ticked;
        ///   * the first line of Update applies the tick box every frame, so unticking it while playing hides the text at once.
        /// A script that already has the tick box (Empty Project) or shows no caption is returned unchanged.
        /// </summary>
        public static string AddExampleTextSwitch(string code)
        {
            if (code.Contains(ExampleTextSwitch) || !Regex.IsMatch(code, @"ExampleCaption\.Show\(")) return code;
            Match classOpen = Regex.Match(code, @"class\s+\w+\s*:\s*MonoBehaviour\s*\{");
            if (!classOpen.Success) return code;

            code = Regex.Replace(code, @"ExampleCaption\.Show\(", "ShowExampleText(");
            int classBrace = classOpen.Index + classOpen.Length - 1;
            int classEnd = MatchingBrace(code, classBrace);
            if (classEnd < 0) return code;
            string member = Regex.Match(code.Substring(LineStart(code, classOpen.Index)), @"^[ \t]*").Value + "    "; // indentation of the class's members
            const string apply = "ExampleCaption.SetVisible(exampleText, " + ExampleTextSwitch + ");";

            // the tick box: first entry under "Parameters" (or a new "Parameters" group at the top of the class; copies of older
            // examples still have the old heading "Change me")
            var field = new List<string>
            {
                "[Tooltip(\"The three lines of example text on the wall (title, what happens, what to do). " +
                "Exhibition builds never show them.\")]",
                $"public bool {ExampleTextSwitch} = true; // added by Duplicate This Example",
            };
            Match header = Regex.Match(code, @"^[ \t]*\[Header\(""(?:Parameters|Change me)""\)\][ \t]*\r?\n", RegexOptions.Multiline);
            if (!header.Success) field.Insert(0, "[Header(\"Parameters\")]");
            int fieldAt = header.Success ? header.Index + header.Length : code.IndexOf('\n', classBrace) + 1;

            // the helper method (and an Update, if the class has none), at the end of the class
            var helper = new List<string>
            {
                "",
                "// ---- Added by Duplicate This Example: the example text on the wall (title, what happens, what to do).",
                "// The tick box \"Show The Example Text On The Wall\" (Inspector, under Parameters) shows or hides it, also while playing.",
                "// To remove the text for good, delete the ShowExampleText(...) line in Start.",
                "Transform exampleText;",
                "",
                "Transform ShowExampleText(Transform parent, string title, string whatHappens, string tryThis, float lowerBy = 0f)",
                "{",
                "    exampleText = ExampleCaption.Show(parent, title, whatHappens, tryThis, lowerBy);",
                "    " + apply,
                "    return exampleText;",
                "}",
            };
            var inserts = new List<(int at, string text)>();
            Match update = Regex.Match(code, @"^[ \t]*(?:private\s+|protected\s+|public\s+)?void\s+Update\s*\(\s*\)\s*\{", RegexOptions.Multiline);
            if (update.Success)
                inserts.Add((update.Index + update.Length, AfterBrace(new List<string> { apply + " // the tick box \"Show The Example Text On The Wall\"" }, member + "    ")));
            else
                helper.AddRange(new[] { "", "void Update()", "{", "    " + apply, "}" });

            int classEndLine = LineStart(code, classEnd);
            bool braceAlone = code.Substring(classEndLine, classEnd - classEndLine).Trim().Length == 0;
            inserts.Add(braceAlone ? (classEndLine, Indent(helper, member)) : (classEnd, "\n" + Indent(helper, member)));
            inserts.Add((fieldAt, Indent(field, member)));
            foreach (var insert in inserts.OrderByDescending(i => i.at)) code = code.Insert(insert.at, insert.text);
            return code;
        }

        /// <summary>
        /// Makes sure the copy has the two event methods that docs/RECIPES.md talks about:
        ///   OnParticipantEntered(Participant p)   (C) runs once when a person steps onto the floor
        ///   OnParticipantExited(Participant p)    (F) runs once when a person leaves
        /// Many examples do not need them (they look at DeepSpace.Participants every frame instead), so a copy of
        /// such an example gets them here: empty, and already connected ("subscribed") at the END of Start, disconnected in
        /// OnDestroy. An example that already listens to an event keeps its own method for it.
        /// The new methods are put just above Start, so students find them at once.
        /// </summary>
        public static string AddEnterLeaveEvents(string code)
        {
            bool listensToEnter = Regex.IsMatch(code, @"ParticipantEntered\s*\+=");
            bool listensToLeave = Regex.IsMatch(code, @"ParticipantExited\s*\+=");

            // The Start method: "void Start()" followed by its opening brace. Its indentation is reused for the new lines.
            Match start = Regex.Match(code, @"^([ \t]*)(?:private\s+|protected\s+|public\s+)?void\s+Start\s*\(\s*\)\s*\{", RegexOptions.Multiline);
            string indent = start.Success ? start.Groups[1].Value : "        ";
            string inner = indent + "    ";

            // Nothing to add (e.g. examples 03, 10, 11 and Empty Project): only make sure the warning comment sits above the example's
            // own "+=" lines at the end of Start, so new Start lines are not pasted below them, and (03, 10, 11) say above
            // Start which of the example's own methods are (C) and (F).
            if (listensToEnter && listensToLeave) return AddHandlerNotes(AddStartOrderComment(code, start));

            // the lines that connect the events (go at the END of Start) and disconnect them again (go into OnDestroy)
            var subscribe = new List<string> { "// added by Duplicate This Example: connect the methods just above Start.", StartOrderComment,
                                               NoRigGuardLine }; // a scene without the rig: one warning instead of an error
            var unsubscribe = new List<string>();
            if (!listensToEnter)
            {
                subscribe.Add("DeepSpace.Tracking.ParticipantEntered += OnParticipantEntered;");
                unsubscribe.Add("DeepSpace.Tracking.ParticipantEntered -= OnParticipantEntered;");
            }
            if (!listensToLeave)
            {
                subscribe.Add("DeepSpace.Tracking.ParticipantExited += OnParticipantExited;");
                unsubscribe.Add("DeepSpace.Tracking.ParticipantExited -= OnParticipantExited;");
            }
            if (!listensToEnter)
            {
                subscribe.Add("// people who are already on the floor when the scene starts get the same treatment as new arrivals");
                subscribe.Add("foreach (Participant someone in DeepSpace.Participants) OnParticipantEntered(someone);");
            }

            // the new methods, shown just above Start
            var methods = new List<string>
            {
                "// ---- Added by Duplicate This Example: what happens when people arrive and leave.",
                "// Add code inside the { }. Start connects these methods, OnDestroy disconnects them. See docs/RECIPES.md (also on the kit's GitHub page).", // package installs have no docs folder
                "",
            };
            if (!listensToEnter)
                methods.AddRange(new[]
                {
                    "// (C) runs once, when a person steps onto the floor (also for people already there when the scene starts)",
                    "void OnParticipantEntered(Participant p)",
                    "{",
                    "    // for example:  Debug.Log(\"Hello, person \" + p.Number);",
                    "}",
                    "",
                });
            else
                methods.AddRange(new[] { $"// (C) When a person arrives, the kit already calls {HandlerName(code, "ParticipantEntered")} (further down).", "" });
            if (!listensToLeave)
                methods.AddRange(new[]
                {
                    "// (F) runs once, when a person leaves",
                    "void OnParticipantExited(Participant p)",
                    "{",
                    "    // for example:  Debug.Log(\"Goodbye, person \" + p.Number);",
                    "}",
                    "",
                });
            else
                methods.AddRange(new[] { $"// (F) When a person leaves, the kit already calls {HandlerName(code, "ParticipantExited")} (further down).", "" });

            Match destroy = Regex.Match(code, @"^[ \t]*(?:private\s+|protected\s+|public\s+)?void\s+OnDestroy\s*\(\s*\)\s*\{", RegexOptions.Multiline);
            if (!destroy.Success)
            {
                // no OnDestroy yet: write one (it disconnects the events when the scene is closed)
                methods.Add("// runs when this object is removed (e.g. when another scene opens): stop listening to the events");
                methods.Add("void OnDestroy()");
                methods.Add("{");
                methods.Add("    if (DeepSpace.Tracking == null) return;");
                foreach (string line in unsubscribe) methods.Add("    " + line);
                methods.Add("}");
                methods.Add("");
            }

            // Collect the insertions as (position in the original text, text), then insert them from the end of the file
            // towards the start, so that inserting one does not move the positions of the others.
            var inserts = new List<(int at, string text)>();
            if (destroy.Success)
            {
                var lines = new List<string> { "// added by Duplicate This Example: stop listening to the new events",
                                               "if (DeepSpace.Tracking != null)", "{" };
                foreach (string line in unsubscribe) lines.Add("    " + line);
                lines.Add("}");
                inserts.Add((destroy.Index + destroy.Length, AfterBrace(lines, inner)));
            }
            if (start.Success)
            {
                // at the END of Start, just above its closing "}": everything the example creates in Start
                // exists before OnParticipantEntered runs for the people who are already on the floor
                int close = MatchingBrace(code, start.Index + start.Length - 1);
                if (close < 0) return code; // braces do not match: leave the code as it is
                int lineStart = LineStart(code, close);
                if (code.Substring(lineStart, close - lineStart).Trim().Length == 0)
                    inserts.Add((lineStart, "\n" + Indent(subscribe, inner)));          // "}" alone on its line (the usual case)
                else
                    inserts.Add((close, "\n" + Indent(subscribe, inner) + indent));     // "}" after other code on the same line
                inserts.Add((StartOfLeadingComments(code, start.Index), Indent(methods, indent)));
            }
            else
            {
                // no Start method at all: write one, together with the other new methods, right after the class's "{"
                methods.Add("void Start()");
                methods.Add("{");
                foreach (string line in subscribe) methods.Add("    " + line);
                methods.Add("}");
                methods.Add("");
                Match classOpen = Regex.Match(code, @"class\s+\w+\s*:\s*MonoBehaviour\s*\{[ \t]*\n");
                if (!classOpen.Success) return code; // not a MonoBehaviour script: leave it as it is
                inserts.Add((classOpen.Index + classOpen.Length, Indent(methods, indent)));
            }
            foreach (var insert in inserts.OrderByDescending(i => i.at)) code = code.Insert(insert.at, insert.text);
            return code;
        }

        /// <summary>
        /// The warning above the "+=" lines at the end of Start. Why: a line pasted BELOW them runs after
        /// OnParticipantEntered was already called for the people on the floor, so whatever it creates is still missing
        /// there (a NullReferenceException as soon as somebody is on the floor when the scene starts).
        /// </summary>
        public const string StartOrderComment =
            "// Additional Start lines go ABOVE this line, so everything exists before people already on the floor are handled.";

        /// <summary>
        /// For an example that already connects both events itself (03, 10, 11): puts <see cref="StartOrderComment"/>
        /// just above its first "ParticipantEntered +=" line inside Start (once; nothing happens if it is there already).
        /// </summary>
        /// <summary>
        /// The line that Duplicate This Example puts before the new "+=" lines: in a scene without the Deep Space Rig
        /// there is no tracking component, and the "+=" would throw a NullReferenceException. See DeepSpace.MissingRig.
        /// </summary>
        public const string NoRigGuardLine = "if (DeepSpace.MissingRig(this)) return; // no Deep Space Rig in this scene: one warning, no errors";

        static string AddStartOrderComment(string code, Match start)
        {
            if (!start.Success || code.Contains(StartOrderComment)) return code;
            int open = start.Index + start.Length - 1;
            int close = MatchingBrace(code, open);
            if (close < 0) return code;
            // the comment goes above the "no rig" guard line too, if the example has one just above the "+="
            Match subscribe = Regex.Match(code.Substring(open, close - open),
                @"^([ \t]*)(?:if \(DeepSpace\.MissingRig\(this\)\) return;[^\n]*\n[ \t]*)?DeepSpace\.Tracking\.ParticipantEntered\s*\+=", RegexOptions.Multiline);
            if (!subscribe.Success) return code; // connected somewhere else (e.g. in OnEnable): leave it
            return code.Insert(open + subscribe.Index, subscribe.Groups[1].Value + StartOrderComment + "\n");
        }

        /// <summary>First line of the notes that <see cref="AddHandlerNotes"/> puts above Start.</summary>
        public const string HandlerNotesHeading = "// ---- Added by Duplicate This Example: where code goes when people arrive and leave.";

        /// <summary>
        /// For an example that connects both events to methods with its OWN names (03, 10 and 11: OnEntered,
        /// OnExited): a few comment lines above Start that say which method is (C) and which is (F) in docs/RECIPES.md,
        /// so nobody adds a second pair with recipe 0. Copies of Empty Project already use the recipes' names and get nothing.
        /// Adding twice changes nothing.
        /// </summary>
        static string AddHandlerNotes(string code)
        {
            string enter = HandlerName(code, "ParticipantEntered"), leave = HandlerName(code, "ParticipantExited");
            if (enter == "OnParticipantEntered" && leave == "OnParticipantExited") return code;
            // notes already there (also the single "(C)" / "(F)" note that a copy gets when it had only one event)
            if (code.Contains(HandlerNotesHeading) || code.Contains("the kit already calls")) return code; // ("the kit already calls" also finds copies made with older headings)
            Match start = Regex.Match(code, @"^([ \t]*)(?:private\s+|protected\s+|public\s+)?void\s+Start\s*\(\s*\)\s*\{", RegexOptions.Multiline);
            if (!start.Success) return code;
            var notes = new List<string>
            {
                HandlerNotesHeading,
                $"// In docs/RECIPES.md (also on the kit's GitHub page), (C) is {enter} and (F) is {leave} in this script: paste there. Do not do recipe 0.", // package installs have no docs folder
                $"// (C) When a person arrives, the kit already calls {enter} (further down).",
                $"// (F) When a person leaves, the kit already calls {leave} (further down).",
                "",
            };
            return code.Insert(StartOfLeadingComments(code, start.Index), Indent(notes, start.Groups[1].Value));
        }

        /// <summary>
        /// The position of the "}" that closes the "{" at <paramref name="open"/>, or -1.
        /// Braces inside comments, "strings" and 'c'haracters are not counted.
        /// </summary>
        public static int MatchingBrace(string code, int open)
        {
            int depth = 0;
            for (int i = open; i < code.Length; i++)
            {
                char c = code[i];
                char next = i + 1 < code.Length ? code[i + 1] : '\0';
                if (c == '/' && next == '/') { i = code.IndexOf('\n', i); if (i < 0) return -1; continue; }   // line comment
                if (c == '/' && next == '*') { i = code.IndexOf("*/", i + 2, StringComparison.Ordinal); if (i < 0) return -1; i++; continue; }
                if (c == '"' || c == '\'')
                {
                    // skip to the end of the string or character (a backslash escapes the next character)
                    bool verbatim = c == '"' && i > 0 && (code[i - 1] == '@' || (i > 1 && code[i - 1] == '$' && code[i - 2] == '@'));
                    for (i++; i < code.Length && code[i] != c; i++)
                        if (code[i] == '\\' && !verbatim) i++;
                    continue;
                }
                if (c == '{') depth++;
                else if (c == '}' && --depth == 0) return i;
            }
            return -1;
        }

        /// <summary>The position where the line containing <paramref name="index"/> begins.</summary>
        static int LineStart(string code, int index) => index <= 0 ? 0 : code.LastIndexOf('\n', index - 1) + 1;

        /// <summary>The name of the method an example already connected to an event, e.g. "OnExited" for "ParticipantExited += OnExited".</summary>
        static string HandlerName(string code, string eventName)
        {
            Match m = Regex.Match(code, eventName + @"\s*\+=\s*(\w+)");
            return m.Success ? m.Groups[1].Value : "its own method";
        }

        /// <summary>
        /// Text to insert just after a method's "{": the lines on their own lines, followed by an empty line
        /// (the line break that followed the "{" in the original code ends that empty line).
        /// </summary>
        static string AfterBrace(List<string> lines, string indent) => "\n" + Indent(lines, indent);

        /// <summary>Each line with the indentation in front and "\n" after it (empty lines stay empty).</summary>
        static string Indent(List<string> lines, string indent) =>
            string.Concat(lines.Select(line => (line.Length == 0 ? "" : indent + line) + "\n"));

        /// <summary>
        /// The start of the line at <paramref name="index"/>, moved up over the "///" comments and [Attributes] that
        /// belong to that line, so that new code is not pushed between a method and its own comment.
        /// </summary>
        static int StartOfLeadingComments(string code, int index)
        {
            int lineStart = code.LastIndexOf('\n', Math.Max(0, index - 1)) + 1;
            if (index == 0) lineStart = 0;
            while (lineStart > 0)
            {
                int previousStart = code.LastIndexOf('\n', lineStart - 2) + 1;
                string previous = code.Substring(previousStart, lineStart - previousStart).Trim();
                if (!previous.StartsWith("///") && !previous.StartsWith("[")) break;
                lineStart = previousStart;
            }
            return lineStart;
        }

        /// <summary>
        /// A project name must be a valid C# class name (letters, digits and _, not starting with a digit), must not be
        /// a C# keyword, and must not be used yet (no folder of that name, no class of that name).
        /// </summary>
        public static bool IsValidName(string name, out string problem)
        {
            problem = null;
            if (string.IsNullOrEmpty(name)) problem = "Type a name, for example FloorPoem.";
            else if (name.Length > 60) problem = "Use a shorter name (at most 60 letters).";
            else if (char.IsDigit(name[0])) problem = "The name cannot start with a digit. Example: Piece2 instead of 2Piece.";
            else if (!Regex.IsMatch(name, @"^[A-Za-z_][A-Za-z0-9_]*$")) problem = "Use only English letters (A–Z, a–z), digits and _ : no spaces, dashes, dots or accents. Example: FloorPoem.";
            else if (CSharpKeywords.Contains(name)) problem = $"\"{name}\" is a word that C# reserves for itself. Pick another name.";
            else if (Directory.Exists($"{ProjectsFolder}/{name}")) problem = $"{ProjectsFolder}/{name} already exists. Pick another name.";
            else if (TypeExists(name)) problem = $"A class called \"{name}\" exists already (in Unity or in this project). Pick another name.";
            return problem == null;
        }

        /// <summary>True if any loaded class has this name (two classes with the same name confuse Unity's Add Component menu).</summary>
        static bool TypeExists(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (System.Reflection.ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                if (types.Any(t => t.Name == name)) return true;
            }
            return false;
        }

        static readonly HashSet<string> CSharpKeywords = new HashSet<string>
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
            "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
            "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long",
            "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
            "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch",
            "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void",
            "volatile", "while",
            "MyProjects", // not a C# keyword, but the namespace of the copies: a class with this name would clash with it
        };

        /// <summary>The .meta file of a script, with our own GUID (the same text Unity writes for a new script).</summary>
        static string ScriptMeta(string guid) =>
            "fileFormatVersion: 2\n" +
            $"guid: {guid}\n" +
            "MonoImporter:\n" +
            "  externalObjects: {}\n" +
            "  serializedVersion: 2\n" +
            "  defaultReferences: []\n" +
            "  executionOrder: 0\n" +
            "  icon: {instanceID: 0}\n" +
            "  userData: \n" +
            "  assetBundleName: \n" +
            "  assetBundleVariant: \n";
    }

    /// <summary>A small window that asks for the project name and says at once what is wrong with it.</summary>
    public class ProjectNameWindow : EditorWindow
    {
        string message, projectName;
        Action<string> onOk;
        bool focused;
        // the name is checked only when it changes (the check looks through all classes, too slow for every repaint)
        string checkedName;
        bool checkedOk;
        string checkedProblem;

        public static void Ask(string title, string message, string suggestion, Action<string> onOk)
        {
            var window = CreateInstance<ProjectNameWindow>();
            window.titleContent = new GUIContent(title);
            window.message = message;
            window.projectName = suggestion;
            window.onOk = onOk;
            window.minSize = window.maxSize = new Vector2(460f, 170f);
            window.ShowUtility();
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField(message, EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();
            GUI.SetNextControlName("name");
            projectName = EditorGUILayout.TextField("Project name", projectName).Trim();
            if (!focused) { EditorGUI.FocusTextInControl("name"); focused = true; }

            if (projectName != checkedName)
            {
                checkedName = projectName;
                checkedOk = KitProjectCopier.IsValidName(projectName, out checkedProblem);
            }
            bool ok = checkedOk;
            EditorGUILayout.HelpBox(ok ? $"Will create {KitProjectCopier.ProjectsFolder}/{projectName}/ with {projectName}.unity and {projectName}.cs" : checkedProblem,
                ok ? MessageType.Info : MessageType.Warning);

            GUILayout.FlexibleSpace();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Cancel", GUILayout.Width(90f))) Close();
                using (new EditorGUI.DisabledScope(!ok))
                    if (GUILayout.Button("Create", GUILayout.Width(120f)) ||
                        (ok && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return))
                    {
                        string chosen = projectName;
                        Action<string> callback = onOk;
                        Close();
                        callback(chosen);
                        GUIUtility.ExitGUI();
                    }
            }
        }
    }
}
