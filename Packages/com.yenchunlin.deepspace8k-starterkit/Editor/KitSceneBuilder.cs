// Deep Space 8K Unity Starter Kit — Editor
// Generates the "Deep Space Rig" prefab and every example scene from code.
//
// Why generate scenes? So that every scene can be rebuilt identically at any time (menu
// Deep Space Kit > Maintainers > Rebuild All Example Scenes), and so that reviewers can read in plain C# exactly
// what each scene contains. Your own scenes are never touched: only files in Examples/Scenes and
// Prefabs/Deep Space Rig.prefab are (re)written.
// Build Settings: the example scenes are put back at the top of the list (Start Here first), and
// every other scene that was in the list (for example copies in Assets/Projects) stays in it, in the same
// order and with the same tick. Player Settings: the company and product name are only filled in while they still
// have Unity's default values, so the name you gave your app is kept.
//
// Command line (used for automated checks):
//   Unity.exe -batchmode -quit -projectPath <kit> -executeMethod DeepSpaceKit.EditorTools.KitSceneBuilder.BuildAllFromCommandLine
//
// Package layout: this builder is part of the package, the examples are a sample that you import
// (this project already has them in Assets/Samples/…). The scenes are written into the imported examples folder
// (KitPaths.ScenesFolder). The example scripts are looked up by their class name, so that the package also compiles
// in a project where the examples have not been imported (then the menu tells you how to import them).
// The rig prefab lives in the package: it is only rebuilt when the package can be changed (embedded, as in the kit's
// repository); a package installed from a git URL is read-only, so its prefab is used as it is.
// After building, in the kit's own repository, the examples are also copied into the package's Samples~ folder
// (KitSampleSync), so that "Import" in other projects gives exactly these scenes.

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeepSpaceKit.EditorTools
{
    public static class KitSceneBuilder
    {
        /// <summary>The folder the example scenes are written to (null when the examples are not imported). See KitPaths.</summary>
        public static string ScenesFolder => KitPaths.ScenesFolder;

        /// <summary>The rig prefab inside the package. See KitPaths.</summary>
        public const string PrefabPath = KitPaths.PrefabPath;

        public const int WallLayer = 8;
        public const int FloorLayer = 9;

        /// <summary>
        /// All generated scenes, in Build Settings order (index 0 = Start Here).
        /// script = the class name of the example's main script (namespace DeepSpaceKit.Examples, assembly DeepSpaceKit.Examples).
        /// wanderers = simulated people walking around when the scene starts. Start Here has none: the floor stays
        /// calm until you hold the mouse button on it. guides = show the metre grid at start (only example 02).
        /// </summary>
        public static readonly (string name, string script, int wanderers, bool guides)[] Scenes =
        {
            ("00_StartHere", "E00_StartHere", 0, false),
            ("01_WallFloorIdentity", "E01_WallFloorIdentity", 0, false),
            ("02_CoordinatesAndCalibration", "E02_CoordinatesAndCalibration", 1, true),
            ("03_FollowDots", "E03_FollowDots", 3, false),
            ("04_DataInspector", "E04_DataInspector", 3, false),
            ("05_Zones", "E05_Zones", 4, false),
            ("06_AcrossTheSeam", "E06_AcrossTheSeam", 4, false),
            ("07_Connections", "E07_Connections", 5, false),
            ("08_WallMirror", "E08_WallMirror", 3, false),
            ("09_TrailsAndSparks", "E09_TrailsAndSparks", 4, false),
            ("10_FallingBalls", "E10_FallingBalls", 3, false),
            ("11_Unity3DShowcase", "E11_Unity3DShowcase", 4, false),
            ("EmptyProject", "MyFirstInteraction", 0, false),
        };

        /// <summary>The class name of Empty Project's script: its scene object is called "Content" instead of "Example".</summary>
        const string EmptyProjectScript = "MyFirstInteraction";

        /// <summary>
        /// Finds an example's script class by its name, e.g. "E03_FollowDots", or null if the examples are
        /// not imported. (By name, not with typeof(...), because the package must compile without the examples.)
        /// </summary>
        public static System.Type ExampleScript(string className) =>
            System.Type.GetType($"DeepSpaceKit.Examples.{className}, {KitPaths.ExamplesAssembly}");

        [MenuItem("Deep Space Kit/Maintainers/Rebuild All Example Scenes", priority = 199)]
        public static void BuildAll()
        {
            if (!KitPaths.ExamplesImported)
            {
                EditorUtility.DisplayDialog("Rebuild All Example Scenes", KitPaths.ImportExamplesHint, "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAllInternal();
            EditorSceneManager.OpenScene(KitPaths.StartScenePath);
        }

        public static void BuildAllFromCommandLine()
        {
            try
            {
                BuildAllInternal();
                Debug.Log("[KitBuilder] done");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[KitBuilder] FAILED: " + e);
                EditorApplication.Exit(1);
            }
        }

        static void BuildAllInternal()
        {
            if (!KitPaths.ExamplesImported) throw new System.InvalidOperationException(KitPaths.ImportExamplesHint);
            string scenesFolder = KitPaths.ScenesFolder;
            EnsureLayers();
            ConfigurePlayerSettings();
            Directory.CreateDirectory(scenesFolder);

            // the prefab is in the package: rebuild it only where the package can be changed
            GameObject prefab;
            if (KitPaths.PackageIsEditable)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                prefab = BuildRigPrefab();
            }
            else
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab == null) throw new FileNotFoundException("The rig prefab is missing from the package", PrefabPath);
            }

            var examplePaths = new List<string>();
            foreach (var s in Scenes)
            {
                System.Type script = ExampleScript(s.script);
                if (script == null) throw new System.InvalidOperationException($"Example script {s.script} not found. " + KitPaths.ImportExamplesHint);
                string path = $"{scenesFolder}/{s.name}.unity";
                BuildScene(path, prefab, script, s.wanderers, s.guides, s.name);
                examplePaths.Add(path);
                Debug.Log($"[KitBuilder] scene {path}");
            }
            EditorBuildSettings.scenes = MergeBuildScenes(examplePaths, EditorBuildSettings.scenes);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // in the kit's own repository: keep the package's copy of the examples (Samples~) the same
            if (KitSampleSync.CanCopyIntoPackage) KitSampleSync.CopyExamplesIntoPackage();
        }

        /// <summary>
        /// The new Build Settings list: the example scenes first (ticked, in the kit's order, so Start Here
        /// is scene 0 and Esc leads back to it), then every other scene of the old list, unchanged (same order, same tick).
        /// Why: "Rebuild All Example Scenes" used to replace the whole list and so removed students' own scenes from it.
        /// </summary>
        public static EditorBuildSettingsScene[] MergeBuildScenes(IList<string> examplePaths, IEnumerable<EditorBuildSettingsScene> oldList)
        {
            var merged = new List<EditorBuildSettingsScene>();
            foreach (string path in examplePaths) merged.Add(new EditorBuildSettingsScene(path, true));
            foreach (EditorBuildSettingsScene old in oldList)
            {
                if (examplePaths.Contains(old.path)) continue;            // an example: already at the top
                if (merged.Exists(s => s.path == old.path)) continue;     // listed twice in the old list: keep it once
                merged.Add(new EditorBuildSettingsScene(old.path, old.enabled));
            }
            return merged.ToArray();
        }

        // ---------------------------------------------------------------- project setup

        /// <summary>Adds the layers "DS Wall" (8) and "DS Floor" (9) so wall-only and floor-only content can be separated.</summary>
        static void EnsureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            SetLayer(layers, WallLayer, "DS Wall");
            SetLayer(layers, FloorLayer, "DS Floor");
            tagManager.ApplyModifiedProperties();
        }

        static void SetLayer(SerializedProperty layers, int index, string name)
        {
            SerializedProperty p = layers.GetArrayElementAtIndex(index);
            if (string.IsNullOrEmpty(p.stringValue) || p.stringValue == name) p.stringValue = name;
            else Debug.LogWarning($"[KitBuilder] layer {index} is already used as \"{p.stringValue}\"; the kit expects \"{name}\" there.");
        }

        /// <summary>The names the kit gives the app when Player Settings still has Unity's defaults.</summary>
        public const string KitCompanyName = "Yenchun Lin";
        public const string KitProductName = "Deep Space Starter Kit";

        static void ConfigurePlayerSettings()
        {
            // keep the names you gave your app (Edit > Project Settings > Player); fill them in only
            // while they are empty or still Unity's defaults
            string projectFolder = Path.GetFileName(Path.GetDirectoryName(Application.dataPath));
            PlayerSettings.companyName = NameToKeep(PlayerSettings.companyName, KitCompanyName, "DefaultCompany");
            PlayerSettings.productName = NameToKeep(PlayerSettings.productName, KitProductName, projectFolder);
            PlayerSettings.runInBackground = true;          // keep receiving tracking data when the window loses focus
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.SplashScreen.show = false;
        }

        /// <summary>
        /// The name to use in Player Settings: the <paramref name="current"/> one if somebody chose it,
        /// the kit's name if <paramref name="current"/> is empty or still Unity's default (<paramref name="unityDefault"/>).
        /// </summary>
        public static string NameToKeep(string current, string kitName, string unityDefault)
        {
            bool notChosenYet = string.IsNullOrWhiteSpace(current) || current == unityDefault;
            return notChosenYet ? kitName : current;
        }

        // ---------------------------------------------------------------- rig prefab

        static GameObject BuildRigPrefab()
        {
            var root = new GameObject("Deep Space Rig");
            var rig = root.AddComponent<DeepSpaceRig>();
            root.AddComponent<DeepSpaceTracking>();
            root.AddComponent<DeepSpaceSimulator>();
            root.AddComponent<DeepSpaceHud>().startHidden = true; // the data display appears when you press H
            var guides = root.AddComponent<RoomGuides>();
            guides.visibleAtStart = false;
            root.AddComponent<KitNavigation>();
            root.AddComponent<KitHintBar>();                      // the one hint line, the same in every scene

            Camera wall = MakeCamera(root.transform, "Wall Camera", 0, KitPalette.WallBase);
            wall.gameObject.tag = "MainCamera";
            wall.gameObject.AddComponent<AudioListener>();
            Camera floor = MakeCamera(root.transform, "Floor Camera", 1, KitPalette.FloorBase);

            var so = new SerializedObject(rig);
            so.FindProperty("wallCamera").objectReferenceValue = wall;
            so.FindProperty("floorCamera").objectReferenceValue = floor;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Camera MakeCamera(Transform parent, string name, int display, Color background)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            cam.orthographic = true;
            cam.orthographicSize = 4.5f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            cam.targetDisplay = display;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            return cam;
        }

        // ---------------------------------------------------------------- scenes

        static void BuildScene(string path, GameObject prefab, System.Type script, int wanderers, bool guides, string sceneName)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white;

            var rigInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            rigInstance.GetComponent<DeepSpaceSimulator>().wanderersAtStart = wanderers;
            rigInstance.GetComponent<RoomGuides>().visibleAtStart = guides;
            PrefabUtility.RecordPrefabInstancePropertyModifications(rigInstance.GetComponent<DeepSpaceSimulator>());
            PrefabUtility.RecordPrefabInstancePropertyModifications(rigInstance.GetComponent<RoomGuides>());

            var content = new GameObject(script.Name == EmptyProjectScript ? "Content" : "Example");
            content.AddComponent(script);

            EditorSceneManager.SaveScene(scene, path);
        }
    }

    /// <summary>
    /// Copies the settings file next to every Windows/macOS/Linux build:
    ///   [App]_Data/Settings/DeepSpaceSettings.txt   (same location as Tiago Martins' template and Bubble Tea)
    /// so that the display indices, port and calibration can be changed on site with a text editor, without rebuilding.
    /// </summary>
    public class KitBuildPostprocessor : UnityEditor.Build.IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
        {
            string exe = report.summary.outputPath;
            string dataFolder = Path.Combine(Path.GetDirectoryName(exe) ?? "", Path.GetFileNameWithoutExtension(exe) + "_Data");
            if (!Directory.Exists(dataFolder)) return; // not a standalone build with a _Data folder
            KitSettingsFile.EnsureExists(); // made from the package's default if it was missing
            if (!File.Exists(DeepSpaceRig.EditorSettingsPath))
            {
                // a warning instead of an exception at the end of the build; the app then uses its built-in values
                Debug.LogWarning($"[DeepSpaceKit] The settings file {DeepSpaceRig.EditorSettingsPath} is missing, so the app in {dataFolder} " +
                                 "has no DeepSpaceSettings.txt and uses its built-in values. Put the file back and build again.");
                return;
            }
            string target = Path.Combine(dataFolder, DeepSpaceRig.SettingsFileName);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(DeepSpaceRig.EditorSettingsPath, target, true);
            Debug.Log($"[DeepSpaceKit] Copied settings file to {target}");
        }
    }

    public static class KitMenu
    {
        [MenuItem("Deep Space Kit/Open Settings File (DeepSpaceSettings.txt)", priority = 20)]
        static void OpenSettings()
        {
            KitSettingsFile.EnsureExists();
            EditorUtility.OpenWithDefaultApp(Path.GetFullPath(DeepSpaceRig.EditorSettingsPath));
        }

        [MenuItem("Deep Space Kit/Open Start Here Scene", priority = 2)]
        static void OpenStart()
        {
            // the scene is part of the examples sample: say how to import it if it is missing
            if (!KitPaths.ExamplesImported)
            {
                EditorUtility.DisplayDialog("Open Start Here Scene", KitPaths.ImportExamplesHint, "OK");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(KitPaths.StartScenePath);
        }
    }
}
