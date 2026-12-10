// Deep Space 8K Unity Starter Kit — Editor (for the kit's maintainers)
// Keeps the two copies of the examples the same:
//   Assets/Samples/Deep Space 8K Starter Kit/1.0.0/Examples/            the imported copy: the one this project uses,
//                                                                       the one you edit and the scene builder writes
//   Packages/com.yenchunlin.deepspace8k-starterkit/Samples~/Examples/   the package's copy: what "Import" gives other
//                                                                       projects (Unity ignores folders ending in "~")
// Why two copies: the repository is a ready-to-open project for beginners (examples already imported) AND a package
// that others add with a git URL (examples as an optional sample).
//
// The copy goes one way only: imported copy -> package copy (all files, .meta files included, so the GUIDs stay the same).
// It runs automatically after "Rebuild All Example Scenes" in the kit's repository; after editing an example script,
// use the menu Deep Space Kit › Maintainers › Copy Examples Into the Package (Samples~).
// An EditMode test (SampleCopyTests) fails when the two copies differ.
// Only possible when the package is embedded (in the project's Packages folder); a package from a git URL is read-only.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DeepSpaceKit.EditorTools
{
    /// <summary>Copies the imported examples into the package's Samples~ folder and compares the two copies.</summary>
    public static class KitSampleSync
    {
        /// <summary>True when both copies can be used: the examples are imported and the package's files can be changed.</summary>
        public static bool CanCopyIntoPackage => KitPaths.ExamplesImported && KitPaths.PackageIsEditable;

        [MenuItem("Deep Space Kit/Maintainers/Copy Examples Into the Package (Samples~)", priority = 200)]
        static void CopyFromMenu()
        {
            if (!CanCopyIntoPackage)
            {
                EditorUtility.DisplayDialog("Copy Examples Into the Package",
                    "Only possible in the kit's own repository: the examples must be imported and the package must be in the project's Packages folder.", "OK");
                return;
            }
            int files = CopyExamplesIntoPackage();
            EditorUtility.DisplayDialog("Copy Examples Into the Package", $"Copied {files} files to Samples~/Examples.", "OK");
        }

        /// <summary>
        /// Replaces the package's Samples~/Examples with the imported examples folder (every file, .meta files included).
        /// Returns the number of files copied.
        /// </summary>
        public static int CopyExamplesIntoPackage()
        {
            string source = Path.GetFullPath(KitPaths.ExamplesFolder);
            string target = KitPaths.PackageSamplesFolderOnDisk;
            if (Directory.Exists(target)) Directory.Delete(target, true);

            int count = 0;
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(target, file.Substring(source.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, true);
                count++;
            }
            Debug.Log($"[DeepSpaceKit] Copied {count} example files into {target}");
            return count;
        }

        /// <summary>
        /// The differences between the two copies, one line per file ("only in …" or "different: …"). Empty = identical.
        /// Paths are relative to the Examples folder, with "/" separators.
        /// </summary>
        public static List<string> Differences()
        {
            string imported = Path.GetFullPath(KitPaths.ExamplesFolder);
            string package = KitPaths.PackageSamplesFolderOnDisk;
            Dictionary<string, string> a = FilesIn(imported), b = FilesIn(package);

            var problems = new List<string>();
            foreach (string file in a.Keys.Union(b.Keys).OrderBy(f => f))
            {
                if (!b.ContainsKey(file)) problems.Add("only in the imported copy (Assets/Samples/…): " + file);
                else if (!a.ContainsKey(file)) problems.Add("only in the package copy (Samples~): " + file);
                else if (!File.ReadAllBytes(a[file]).SequenceEqual(File.ReadAllBytes(b[file]))) problems.Add("different: " + file);
            }
            return problems;
        }

        /// <summary>Every file below <paramref name="folder"/>: relative path ("/" separators) → full path.</summary>
        static Dictionary<string, string> FilesIn(string folder)
        {
            var files = new Dictionary<string, string>();
            if (!Directory.Exists(folder)) return files;
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                files[file.Substring(folder.Length + 1).Replace('\\', '/')] = file;
            return files;
        }
    }
}
