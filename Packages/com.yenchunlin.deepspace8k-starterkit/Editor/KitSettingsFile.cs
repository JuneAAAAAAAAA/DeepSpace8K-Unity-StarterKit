// Deep Space 8K Unity Starter Kit — Editor
// Makes sure the settings file you edit exists in your project:
//   Assets/DeepSpaceKit/Settings/DeepSpaceSettings.txt
// Why: the kit is a Unity package, and a package installed from a git URL is read-only, so the settings file cannot
// live inside it. The package only carries a default (Editor/DeepSpaceSettings.default.txt). When the Editor starts
// and the project has no settings file yet (for example right after "Add package from git URL"), the default is
// copied into the project. An existing settings file is never overwritten.
// After a build, KitBuildPostprocessor copies the project's file to [App]_Data/Settings/DeepSpaceSettings.txt.

using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeepSpaceKit.EditorTools
{
    /// <summary>Creates the project's settings file from the package's default when it is missing.</summary>
    [InitializeOnLoad]
    public static class KitSettingsFile
    {
        static KitSettingsFile()
        {
            // Wait until the Editor has finished loading: the package's files can then be read.
            EditorApplication.delayCall += () => EnsureExists();
        }

        /// <summary>
        /// Copies the package's default settings to <see cref="KitPaths.SettingsFile"/> if that file does not exist yet.
        /// Returns true if it created the file, false if it was already there (or the default could not be read).
        /// </summary>
        public static bool EnsureExists() => EnsureExists(KitPaths.SettingsFile);

        /// <summary>The same for any target path (used by the tests, which must not touch the real settings file).</summary>
        public static bool EnsureExists(string settingsPath)
        {
            if (File.Exists(settingsPath)) return false;

            string defaultFile = Path.GetFullPath(KitPaths.DefaultSettingsFile); // also works for a package installed from git
            if (!File.Exists(defaultFile))
            {
                Debug.LogWarning($"[DeepSpaceKit] The default settings file is missing from the package ({KitPaths.DefaultSettingsFile}).");
                return false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(settingsPath)));
            File.Copy(defaultFile, settingsPath);
            if (settingsPath.StartsWith("Assets/")) AssetDatabase.ImportAsset(settingsPath);
            Debug.Log($"[DeepSpaceKit] Created the settings file {settingsPath} (from the kit's default). Edit it with Deep Space Kit › Open Settings File.");
            return true;
        }
    }
}
