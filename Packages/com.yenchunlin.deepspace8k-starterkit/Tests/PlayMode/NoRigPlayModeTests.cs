// Deep Space 8K Unity Starter Kit — Play Mode test: example scripts in a scene WITHOUT the Deep Space Rig.
// A student who drags an example script into a new scene must get one clear warning ("Add the Deep Space Rig prefab
// to this scene ..."), not a NullReferenceException. An exception would be logged as an error and fail this test.

using System.Collections;
using System.Text.RegularExpressions;
using DeepSpaceKit.Examples;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeepSpaceKit.Tests
{
    public class NoRigPlayModeTests
    {
        [UnityTest]
        public IEnumerator ExampleScripts_InASceneWithoutTheRig_OnlyWarn()
        {
            yield return PlayModeTestUtil.LoadEmptyScene();
            Assert.IsNull(DeepSpace.Rig, "no rig in this scene");
            Assert.IsNull(DeepSpace.Tracking, "no tracking component in this scene");

            var scripts = new[]
            {
                typeof(E03_FollowDots), typeof(E04_DataInspector), typeof(E08_WallMirror),
                typeof(E09_TrailsAndSparks), typeof(E11_Unity3DShowcase), typeof(MyFirstInteraction),
            };
            // Each script writes the one warning (and nothing else): expect it once per script. One pattern for all of
            // them, because the scripts do not start in a fixed order (LogAssert.Expect is matched in order).
            foreach (var script in scripts)
                LogAssert.Expect(LogType.Warning, new Regex(Regex.Escape("Add the Deep Space Rig prefab")));
            var objects = new GameObject[scripts.Length];
            for (int i = 0; i < scripts.Length; i++) objects[i] = new GameObject("No rig: " + scripts[i].Name, scripts[i]);

            for (int frame = 0; frame < 5; frame++) yield return null; // Start, Update and LateUpdate run
            LogAssert.NoUnexpectedReceived();

            foreach (GameObject go in objects) Object.Destroy(go); // OnDestroy without a rig must be quiet too
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
