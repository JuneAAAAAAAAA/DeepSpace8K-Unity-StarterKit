// Deep Space 8K Unity Starter Kit
// First-open experience in the Unity Editor: when the project opens with an empty "Untitled" scene,
// open the "Start Here" scene, set the Game view to "Free Aspect" and show a small one-page welcome window:
// three numbered steps (Play, the mouse person, the example keys), "New Project…" and the Quick Start guide.

using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeepSpaceKit.EditorTools
{
    /// <summary>
    /// Opens 00_StartHere on the first Editor start of a session (only if nothing else is open)
    /// and shows the welcome window once per computer and project. Reopen it with <i>Deep Space Kit &gt; Welcome</i>.
    /// </summary>
    [InitializeOnLoad]
    public static class KitWelcome
    {
        /// <summary>The Start Here scene in the imported examples (see KitPaths); null when they are not imported.</summary>
        public static string StartScenePath => KitPaths.StartScenePath;
        const string SessionKey = "DeepSpaceKit.WelcomeCheckedThisSession";
        const string ShownKey = "DeepSpaceKit.WelcomeShown"; // per computer and project (see PrefKey)

        static KitWelcome()
        {
            if (Application.isBatchMode) return;               // never during command-line builds and tests
            if (SessionState.GetBool(SessionKey, false)) return; // only once per Editor session, not after every script reload
            SessionState.SetBool(SessionKey, true);
            EditorApplication.delayCall += OnEditorReady;      // wait until the Editor has finished loading
        }

        static string PrefKey => ShownKey + "." + Application.dataPath.GetHashCode();

        static void OnEditorReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            // Only replace an empty, unsaved "Untitled" scene: never close a scene the student is working on.
            var active = EditorSceneManager.GetActiveScene();
            bool nothingOpen = string.IsNullOrEmpty(active.path) && !active.isDirty && EditorSceneManager.sceneCount == 1;
            if (nothingOpen && StartScenePath != null && System.IO.File.Exists(StartScenePath))
                EditorSceneManager.OpenScene(StartScenePath);

            if (!EditorPrefs.GetBool(PrefKey, false))
            {
                EditorPrefs.SetBool(PrefKey, true);
                UseFreeAspectGameView(); // only this first time: later the student's own choice is kept
                KitWelcomeWindow.Open();
            }
        }

        /// <summary>
        /// Sets every open Game view to "Free Aspect" at scale 1x, so the wall and the floor fill the view.
        /// (A new project often starts with a fixed size such as "4K UHD" at scale 0.14x: everything is tiny.)
        /// Returns true if it worked. Unity has no public way to do this, so it reaches into the Editor's
        /// internal GameView class by name ("reflection"). If a future Unity version renames these parts, nothing
        /// happens and the Console says how to do it by hand.
        /// </summary>
        public static bool UseFreeAspectGameView()
        {
            try
            {
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                System.Type gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                if (gameViewType == null) return false;
                PropertyInfo sizeIndex = gameViewType.GetProperty("selectedSizeIndex", any);
                if (sizeIndex == null) return false;
                MethodInfo snapZoom = gameViewType.GetMethod("SnapZoom", any, null, new[] { typeof(float) }, null);

                bool changed = false;
                foreach (Object view in Resources.FindObjectsOfTypeAll(gameViewType))
                {
                    sizeIndex.SetValue(view, 0);                              // 0 = the first entry of the size menu: Free Aspect
                    if (snapZoom != null) snapZoom.Invoke(view, new object[] { 1f }); // scale slider back to 1x
                    ((EditorWindow)view).Repaint();
                    changed = true;
                }
                return changed;
            }
            catch (System.Exception e)
            {
                Debug.Log("[DeepSpaceKit] Could not set the Game view to Free Aspect automatically (" + e.GetType().Name
                    + "). Choose \"Free Aspect\" in the menu at the top of the Game view.");
                return false;
            }
        }
    }

    /// <summary>
    /// The welcome window: one page with three numbered steps (a big Play / Stop button, the mouse person,
    /// the example keys), then "New Project…" and the Quick Start guide. Nothing else: the rest is found by exploring.
    /// </summary>
    public class KitWelcomeWindow : EditorWindow
    {
        // The exact words of the window. The docs quote them: when you change one here, change the docs too.
        public const string PlayButton = "▶   Play";
        public const string StopButton = "■   Stop";
        public const string PlayTrap = "Unity discards changes made during Play mode. Stop before editing.";
        // the three steps: a short bold heading, then one line with the keys and buttons in bold
        public const string Step1 = "1   Press Play";
        public const string Step2 = "2   Hold the mouse on the floor";
        public const string Step3 = "3   Press a key to open an example";
        public const string MouseLine = "<b>Hold the left mouse button</b> on the floor to add a person.";
        // short lines on purpose (one long line wrapped a single word alone); says which example each key
        // opens, because the docs name every example by its number
        public const string KeysLine = "<b>1–9</b>, <b>0</b> open examples 1–10. <b>Esc</b> returns to the menu;\nclick a row there to open it. <b>F1</b> lists all keys.";
        /// <summary>The Quick Start guide on the kit's GitHub page (for projects without the docs folder).</summary>
        public const string QuickStartUrl = "https://github.com/JuneAAAAAAAAA/DeepSpace8K-Unity-StarterKit/blob/main/docs/QUICK_START.md";
        public const string OwnPieceButton = "New Project…";
        public const string QuickStartButton = "Quick Start guide";

        const float Width = 480f, Height = 340f;         // fits the page without empty space (checked in the Editor)
        const float ImportNoticeHeight = 70f;             // extra height while the examples are not imported

        [MenuItem("Deep Space Kit/Welcome", priority = 0)]
        public static void Open()
        {
            var window = GetWindow<KitWelcomeWindow>(true, "Deep Space Starter Kit", true);
            window.FitHeight();
        }

        GUIStyle titleStyle, step, body, author, playStyle, note;

        /// <summary>Fixed size; taller only while the "import the examples first" notice is shown.</summary>
        void FitHeight()
        {
            var size = new Vector2(Width, Height + (KitPaths.ExamplesImported ? 0f : ImportNoticeHeight));
            if (minSize != size) minSize = maxSize = size;
        }

        void OnGUI()
        {
            FitHeight();
            titleStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 22, wordWrap = true };
            step ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 15, wordWrap = true };
            body ??= new GUIStyle(EditorStyles.label) { fontSize = 13, wordWrap = true, richText = true };
            note ??= new GUIStyle(EditorStyles.label) { fontSize = 12, wordWrap = true, richText = true };
            author ??= new GUIStyle(EditorStyles.label) { fontSize = 14 };
            playStyle ??= new GUIStyle(GUI.skin.button) { fontSize = 16, fontStyle = FontStyle.Bold };

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Space(14); // the same margin left and right of everything
                using (new GUILayout.VerticalScope())
                {
                    GUILayout.Space(14);
                    GUILayout.Label("Deep Space Starter Kit", titleStyle);
                    GUILayout.Label("by Yenchun Lin", author);
                    GUILayout.Space(14);
                    DrawPage();
                    GUILayout.Space(14);
                }
                GUILayout.Space(14);
            }
        }

        void OnInspectorUpdate() => Repaint(); // keeps the Play / Stop button up to date

        void DrawPage()
        {
            // kit added to another project with a git URL: the examples (and Start Here) come as a sample
            if (!KitPaths.ExamplesImported)
            {
                GUILayout.Label("<b>Import the examples first:</b> Package Manager › " +
                                "Deep Space 8K Starter Kit › Samples › Import.", body);
                if (GUILayout.Button("Open the Package Manager", GUILayout.Height(26)))
                    UnityEditor.PackageManager.UI.Window.Open(KitPaths.PackageName);
                GUILayout.Space(10);
            }

            // the main action of this window: the biggest button
            GUILayout.Label(Step1, step);
            GUILayout.Space(4);
            bool playing = EditorApplication.isPlayingOrWillChangePlaymode;
            if (GUILayout.Button(playing ? StopButton : PlayButton, playStyle, GUILayout.Height(40)))
            {
                if (playing) EditorApplication.isPlaying = false;
                else Play();
            }
            GUILayout.Space(4);
            GUILayout.Label(PlayTrap, note);
            GUILayout.Space(12);

            Step(Step2, MouseLine);
            Step(Step3, KeysLine); // 11 and Empty Project are rows of the 00 menu: no line for them here

            GUILayout.FlexibleSpace();
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button(OwnPieceButton, GUILayout.Height(30))) KitProjectCopier.NewEmptyProject();
                if (GUILayout.Button(QuickStartButton, GUILayout.Height(30))) OpenQuickStart();
            }
        }

        /// <summary>A numbered step: the heading in bold, then one line (keys and buttons in bold).</summary>
        void Step(string heading, string text)
        {
            GUILayout.Label(heading, step);
            GUILayout.Label(text, body);
            GUILayout.Space(10);
        }

        /// <summary>Enters Play mode. If no scene is open yet (an empty "Untitled" scene), Start Here is opened first.</summary>
        static void Play()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty && KitWelcome.StartScenePath != null && System.IO.File.Exists(KitWelcome.StartScenePath))
                EditorSceneManager.OpenScene(KitWelcome.StartScenePath);
            KitWelcome.UseFreeAspectGameView(); // a fixed size such as "4K UHD" at scale 0.14x makes everything tiny
            EditorApplication.isPlaying = true;
        }

        /// <summary>
        /// Opens docs/QUICK_START.md when the project has it (the full kit downloaded as a ZIP). A project that
        /// added the kit as a package has no docs folder: then the same page opens on the kit's GitHub page in the browser.
        /// </summary>
        static void OpenQuickStart()
        {
            string file = System.IO.Path.GetFullPath("docs/QUICK_START.md");
            if (System.IO.File.Exists(file)) EditorUtility.OpenWithDefaultApp(file); // a "file://" URL broke with #, %, spaces or Chinese in the project path
            else Application.OpenURL(QuickStartUrl);
        }
    }
}
