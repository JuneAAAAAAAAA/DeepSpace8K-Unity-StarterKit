// Deep Space 8K Unity Starter Kit — Editor
// One place for every folder and file path the kit's Editor tools use.
//
// The kit is a Unity package with its examples as a "sample":
//   Packages/com.yenchunlin.deepspace8k-starterkit/        the kit itself (Runtime, Editor, Prefabs, Tests)
//   Assets/Samples/Deep Space 8K Starter Kit/1.0.0/Examples/  the examples, after "Import" in the Package Manager
//                                                           (this project already has them there)
//   Assets/DeepSpaceKit/Settings/DeepSpaceSettings.txt     the settings file: in your project, so you can edit it
//                                                           (a package installed from a git URL is read-only)
//
// The examples folder is not hard-coded: it is wherever the examples' assembly definition
// (DeepSpaceKit.Examples.asmdef) is. So the tools keep working if you move the Examples folder, and they can tell
// when the examples have not been imported yet (then ExamplesFolder is null).

using System.IO;
using UnityEditor;
using UnityEditor.Compilation;

namespace DeepSpaceKit.EditorTools
{
    /// <summary>Every path the kit's Editor tools need. Paths are Unity asset paths ("Assets/…", "Packages/…").</summary>
    public static class KitPaths
    {
        /// <summary>The package's name, as in package.json and in the Package Manager's "Add package from git URL".</summary>
        public const string PackageName = "com.yenchunlin.deepspace8k-starterkit";

        /// <summary>The package's folder. Works the same for an embedded package (this project) and one installed from git.</summary>
        public const string PackageRoot = "Packages/" + PackageName;

        /// <summary>The camera rig used by every example scene (rebuilt by the scene builder).</summary>
        public const string PrefabPath = PackageRoot + "/Prefabs/Deep Space Rig.prefab";

        /// <summary>The script of the rig, used to recognise "a scene with the Deep Space Rig" in the build window.</summary>
        public const string RigScriptPath = PackageRoot + "/Runtime/Core/DeepSpaceRig.cs";

        /// <summary>The default settings file inside the package; copied to <see cref="SettingsFile"/> when that is missing.</summary>
        public const string DefaultSettingsFile = PackageRoot + "/Editor/DeepSpaceSettings.default.txt";

        /// <summary>The settings file you edit (in your project, not in the package). The same path the runtime reads in the Editor.</summary>
        public const string SettingsFile = DeepSpaceRig.EditorSettingsPath;

        /// <summary>The name of the examples' assembly definition; its folder is the examples folder.</summary>
        public const string ExamplesAssembly = "DeepSpaceKit.Examples";

        /// <summary>
        /// The imported examples folder, e.g. "Assets/Samples/Deep Space 8K Starter Kit/1.0.0/Examples",
        /// or null when the examples have not been imported (Package Manager › Deep Space 8K Starter Kit › Samples › Import).
        /// </summary>
        public static string ExamplesFolder
        {
            get
            {
                string asmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(ExamplesAssembly);
                if (string.IsNullOrEmpty(asmdef)) return null;
                return Path.GetDirectoryName(asmdef)?.Replace('\\', '/');
            }
        }

        /// <summary>True when the examples are in this project.</summary>
        public static bool ExamplesImported => ExamplesFolder != null;

        /// <summary>The example scenes (00 … 11 and Empty Project), or null when the examples are not imported.</summary>
        public static string ScenesFolder => ExamplesFolder == null ? null : ExamplesFolder + "/Scenes";

        /// <summary>The example scripts, or null when the examples are not imported.</summary>
        public static string ScriptsFolder => ExamplesFolder == null ? null : ExamplesFolder + "/Scripts";

        /// <summary>The path of one example scene, e.g. ExampleScene("03_FollowDots"); null when the examples are not imported.</summary>
        public static string ExampleScene(string sceneName) => ScenesFolder == null ? null : $"{ScenesFolder}/{sceneName}.unity";

        /// <summary>The menu scene "00 Start Here", or null when the examples are not imported.</summary>
        public static string StartScenePath => ExampleScene("00_StartHere");

        /// <summary>True if <paramref name="assetPath"/> is inside the imported examples folder.</summary>
        public static bool IsInExamples(string assetPath)
        {
            string folder = ExamplesFolder;
            return folder != null && (assetPath ?? "").StartsWith(folder + "/");
        }

        /// <summary>True if <paramref name="assetPath"/> is inside the kit's package (Runtime, Editor …).</summary>
        public static bool IsInPackage(string assetPath) => (assetPath ?? "").StartsWith(PackageRoot + "/");

        /// <summary>
        /// True when the package's files can be changed: it is embedded in the project's Packages folder (like in the kit's
        /// own repository) or a local folder. False when it was installed from a git URL (then Unity keeps it read-only).
        /// </summary>
        public static bool PackageIsEditable
        {
            get
            {
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PackageRoot);
                return info != null && (info.source == UnityEditor.PackageManager.PackageSource.Embedded
                                        || info.source == UnityEditor.PackageManager.PackageSource.Local);
            }
        }

        /// <summary>
        /// The package's own copy of the examples (Samples~/Examples), as a full path on disk. Unity does not import folders
        /// whose name ends in "~": this is what the Package Manager copies into your project when you press "Import".
        /// </summary>
        public static string PackageSamplesFolderOnDisk => Path.GetFullPath(PackageRoot + "/Samples~/Examples");

        /// <summary>The text shown when a tool needs the examples but they are not in the project.</summary>
        public const string ImportExamplesHint =
            "The examples are not in this project yet. Open Window › Package Manager, select \"Deep Space 8K Starter Kit\", " +
            "open \"Samples\" and press \"Import\" next to \"Examples\".";
    }
}
