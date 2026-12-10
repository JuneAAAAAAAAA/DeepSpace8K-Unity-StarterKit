// Deep Space 8K Unity Starter Kit
// Two small helps for the moment you press Play in the Unity Editor. Editor only: nothing of this is in a built app.
//
//   1. The Game view gets the keyboard. Without this, the kit's keys (1 … 9, Esc, E, H …) do nothing until you
//      have clicked once into the picture, because Unity sends key presses to the window that was used last
//      (the Hierarchy, the Welcome window …).
//
//   2. The object with the "Parameters" values is selected, so the Inspector (on the right) shows them at once:
//      "Example" in the examples, "Content" in Empty Project and in copies of it. This also happens when a
//      number key opens another example while playing. A selection of your own is respected: if you selected an
//      object in the scene yourself before pressing Play, it stays selected.

using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeepSpaceKit.EditorTools
{
    /// <summary>On Play: focus the Game view, and select the object that has the "Parameters" values.</summary>
    [InitializeOnLoad]
    public static class KitPlayModeHelper
    {
        static KitPlayModeHelper()
        {
            if (Application.isBatchMode) return; // command-line builds and tests have no windows
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            // One Editor frame later: Unity is then done with its own window handling for entering Play.
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlaying) return;
                SelectChangeMeObject();
                FocusGameView();
            };
        }

        /// <summary>While playing, a number key (or Esc) opened another scene: show that scene's "Parameters" values.</summary>
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!EditorApplication.isPlaying) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlaying) SelectChangeMeObject();
            };
        }

        /// <summary>
        /// Gives the keyboard to the Game view, if one is open. Returns false if there is none (or if a future Unity
        /// version has renamed the window: it is found by its class name, because Unity has no public name for it).
        /// Works the same in Unity 2022.3 and in Unity 6.
        /// </summary>
        public static bool FocusGameView()
        {
            System.Type gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameView == null || Resources.FindObjectsOfTypeAll(gameView).Length == 0) return false;
            EditorWindow.FocusWindowIfItsOpen(gameView);
            return true;
        }

        /// <summary>
        /// Selects the object whose Inspector has a "Parameters" section (see KitEditorGuide.FindChangeMeObject), unless
        /// you have selected an object of the scene yourself. Returns the object it selected, or null.
        /// </summary>
        public static GameObject SelectChangeMeObject()
        {
            // Something in the scene is selected already (and still exists): that was you. Leave it.
            GameObject selected = Selection.activeGameObject;
            if (selected != null && selected.scene.IsValid()) return null;

            GameObject changeMe = KitEditorGuide.FindChangeMeObject();
            if (changeMe != null) Selection.activeGameObject = changeMe;
            return changeMe;
        }
    }
}
