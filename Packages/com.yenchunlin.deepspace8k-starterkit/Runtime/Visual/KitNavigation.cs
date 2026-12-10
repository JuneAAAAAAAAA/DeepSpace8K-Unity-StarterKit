// Deep Space 8K Unity Starter Kit
// Keyboard navigation between the example scenes (scenes must be in File > Build Profiles (Unity 2022: Build Settings)).
//   1 … 9      open example 01 … 09 directly        0   open example 10
//   Esc        back to the "Start Here" menu (scene 0)
//   Example 11 and the Empty Project: click their row in the "Start Here" menu (or arrow keys + Enter there).
//   Ctrl + 2   (built app) open 02 Coordinates & Calibration; Ctrl + 2 again goes back to the scene you came from
// The same keys work in every example, so students only have to learn them once.
// In your own project you can remove this component (it lives on the Deep Space Rig).
//
// Exhibition mode = a built app whose settings file says "noCursor": 1 (the same rule that hides
// the hint line and the captions). There a visitor must not switch scenes by touching a key, so only Ctrl + 2 works:
// the technician's way into calibration and back. Tick "Keys Work In Exhibition Mode" to allow all keys again.
// (Inside the Unity Editor, Ctrl + 2 is Unity's own shortcut for the Game window; press plain 2 there instead.)

using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeepSpaceKit
{
    /// <summary>
    /// Switches between the example scenes with simple keys.
    /// Number keys pick an example by the two-digit number at the start of its scene name
    /// ("03_FollowDots" → key 3), so the order in Build Settings does not matter.
    /// </summary>
    [AddComponentMenu("Deep Space Kit/Kit Navigation")]
    public class KitNavigation : MonoBehaviour
    {
        public KeyCode menuKey = KeyCode.Escape;
        [Tooltip("1-9 open examples 01-09, 0 opens example 10.")]
        public bool numberKeysOpenExamples = true;
        [Tooltip("Exhibition mode (a built app with \"noCursor\": 1): unticked = only Ctrl + 2 works (calibration and back), " +
                 "so visitors cannot switch scenes. Ticked = all keys work there too.")]
        public bool keysWorkInExhibitionMode = false;

        /// <summary>The scene that was open before Ctrl + 2 opened scene 02 (-1 = none yet). Static: survives scene changes.</summary>
        static int sceneBeforeCalibration = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => sceneBeforeCalibration = -1;

        /// <summary>True in a built app whose settings file says "noCursor": 1 (same rule as the hint line and the captions:
        /// <see cref="DeepSpaceRig.ExhibitionMode"/>) or "technicianKeys": 0 (opening hours). Never true in the Editor.</summary>
        public static bool InExhibitionMode => DeepSpace.Rig != null && (DeepSpace.Rig.ExhibitionMode || !DeepSpace.Rig.TechnicianKeysWork);

        void Update()
        {
            int count = SceneManager.sceneCountInBuildSettings;
            if (count == 0) return;
            int current = SceneManager.GetActiveScene().buildIndex;

            // Ctrl + 2: calibration and back. Works in every mode, also in exhibition mode, unless the settings file of a
            // built app says "technicianKeys": 0 (opening hours).
            // Inside 02 itself Ctrl + 2 (back) always works, so nobody can get stuck in the calibration scene.
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool inCalibration = current >= 0 && current == FindSceneByNumber(2);
            if (ctrl && (DeepSpaceRig.TechnicianKeysActive || inCalibration) && (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)))
            {
                ToggleCalibrationScene(current);
                return;
            }
            if (ctrl) return; // Ctrl + a number is not a plain number: do not navigate
            if (InExhibitionMode && !keysWorkInExhibitionMode) return; // exhibition: visitors cannot switch scenes

            if (Input.GetKeyDown(menuKey) && current != 0) SceneManager.LoadScene(0);

            // Shift + number is used by the simulator (number of walkers), so only plain numbers navigate.
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (!numberKeysOpenExamples || shift) return;
            for (int key = 0; key <= 9; key++)
            {
                if (!Input.GetKeyDown(KeyCode.Alpha0 + key) && !Input.GetKeyDown(KeyCode.Keypad0 + key)) continue;
                int exampleNumber = key == 0 ? 10 : key;
                int index = FindSceneByNumber(exampleNumber);
                if (index >= 0 && index != current) SceneManager.LoadScene(index);
            }
        }

        /// <summary>File name (without .unity) of the empty scene (the last row of the "Start Here" menu).</summary>
        public const string EmptyProjectScene = "EmptyProject";

        /// <summary>
        /// Opens scene 02 (Coordinates &amp; Calibration) if it is in the build. Pressed again inside 02,
        /// goes back to the scene that was open before (or to scene 0, the first scene of the build, if there was none).
        /// </summary>
        static void ToggleCalibrationScene(int current)
        {
            int calibration = FindSceneByNumber(2);
            if (calibration < 0) return; // 02 is not part of this build: nothing to open
            if (current != calibration)
            {
                sceneBeforeCalibration = current;
                SceneManager.LoadScene(calibration);
                return;
            }
            int back = sceneBeforeCalibration >= 0 ? sceneBeforeCalibration : 0;
            if (back != calibration) SceneManager.LoadScene(back);
        }

        /// <summary>Build index of the scene whose file name starts with this two-digit number, or -1.</summary>
        public static int FindSceneByNumber(int number)
        {
            string prefix = number.ToString("00") + "_";
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string file = System.IO.Path.GetFileName(SceneUtility.GetScenePathByBuildIndex(i));
                if (file.StartsWith(prefix)) return i;
            }
            return -1;
        }

        /// <summary>Build index of the scene with exactly this file name (without .unity), or -1.</summary>
        public static int FindSceneByName(string sceneName)
        {
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string file = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
                if (file == sceneName) return i;
            }
            return -1;
        }
    }
}
