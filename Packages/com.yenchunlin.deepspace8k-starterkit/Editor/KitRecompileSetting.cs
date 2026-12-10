// Deep Space 8K Unity Starter Kit — Editor only.
// Sets Unity's "Script Changes While Playing" preference to "Recompile After Finished Playing", once.
//
// Why: Unity's default is "Recompile And Continue Playing". When you save a script while the Game is running, Unity
// reloads all scripts in the middle of Play mode. Objects that Unity does not save (the tracking's network listener,
// lists, references set in Start) are then gone, so the tracking and most examples stop working until you press Play
// again, and the network port can stay blocked. With "Recompile After Finished Playing" your change simply waits until
// you stop Play mode.
//
// What it does: the first time the kit is opened on this computer, IF the preference is still at Unity's default,
// it is changed and ONE line in the Console says so. It never changes it again, so if you set it back yourself
// (Edit > Preferences > General > Script Changes While Playing), your choice stays. Nothing happens in batch mode
// (automatic builds and tests). The preference belongs to Unity on this computer, not to this project.

using UnityEditor;
using UnityEngine;

namespace DeepSpaceKit.EditorTools
{
    [InitializeOnLoad]
    public static class KitRecompileSetting
    {
        /// <summary>Unity's own key for Preferences > General > Script Changes While Playing.</summary>
        public const string UnityPreferenceKey = "ScriptCompilationDuringPlay";
        /// <summary>The kit's note that it already looked at the preference on this computer (so it only acts once).</summary>
        public const string CheckedKey = "DeepSpaceKit.RecompileSettingChecked";

        /// <summary>Values of Unity's preference.</summary>
        public const int RecompileAndContinuePlaying = 0, RecompileAfterFinishedPlaying = 1, StopPlayingAndRecompile = 2;

        static KitRecompileSetting()
        {
            if (Application.isBatchMode || EditorPrefs.GetBool(CheckedKey, false)) return;
            EditorPrefs.SetBool(CheckedKey, true);

            int current = EditorPrefs.GetInt(UnityPreferenceKey, RecompileAndContinuePlaying);
            int wanted = NewValue(current);
            if (wanted == current) return; // the user already chose something else: keep it

            EditorPrefs.SetInt(UnityPreferenceKey, wanted);
            Debug.Log("[Deep Space Kit] Set Edit > Preferences > General > Script Changes While Playing to " +
                      "\"Recompile After Finished Playing\": a script saved during Play mode is applied when Play mode stops " +
                      "(reloading in the middle of Play mode would stop the tracking). The setting can be changed back there; the kit does not change it again.");
        }

        /// <summary>
        /// The rule, as a plain function (so it can be tested): only Unity's default "Recompile And Continue Playing" (0)
        /// becomes "Recompile After Finished Playing" (1). Any other value was chosen by someone and is kept.
        /// </summary>
        public static int NewValue(int current) => current == RecompileAndContinuePlaying ? RecompileAfterFinishedPlaying : current;
    }
}
