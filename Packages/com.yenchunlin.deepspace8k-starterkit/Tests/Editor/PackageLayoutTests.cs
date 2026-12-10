// Deep Space 8K Unity Starter Kit — tests for the package layout.
// The kit is a Unity package (Packages/com.yenchunlin.deepspace8k-starterkit) with its examples as a sample. These tests
// check what keeps that working: the examples are where the Package Manager's "Import" puts them, the package's copy of
// the examples (Samples~) is the same as the imported copy, the package compiles without the examples, the scene
// builder finds every example script, and the settings file is created from the package's default when it is missing.

using System.IO;
using DeepSpaceKit.EditorTools;
using NUnit.Framework;

namespace DeepSpaceKit.Tests
{
    public class PackageLayoutTests
    {
        [Test]
        public void Examples_AreWhereThePackageManagerImportsThem()
        {
            if (!KitPaths.ExamplesImported) Assert.Ignore(KitPaths.ImportExamplesHint);
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(KitPaths.PackageRoot);
            Assert.IsNotNull(info, "the package is installed");
            // Unity's rule: Assets/Samples/<package display name>/<version>/<sample display name>
            Assert.AreEqual($"Assets/Samples/{info.displayName}/{info.version}/Examples", KitPaths.ExamplesFolder,
                "after a version change in package.json, move the imported Examples folder to the new version folder");
        }

        [Test]
        public void SampleCopyInThePackage_IsTheSameAsTheImportedExamples()
        {
            if (!KitSampleSync.CanCopyIntoPackage) Assert.Ignore("only in the kit's own repository (embedded package with imported examples)");
            var differences = KitSampleSync.Differences();
            Assert.IsEmpty(differences, "Run Deep Space Kit › Maintainers › Copy Examples Into the Package (Samples~):\n" +
                                        string.Join("\n", differences));
        }

        [Test]
        public void PackageAssemblies_DoNotNeedTheExamples()
        {
            // the examples are optional: neither the runtime nor the Editor tools may reference their assembly
            foreach (string asmdef in new[] { "Runtime/DeepSpaceKit.Runtime.asmdef", "Editor/DeepSpaceKit.Editor.asmdef" })
            {
                string text = File.ReadAllText(Path.GetFullPath($"{KitPaths.PackageRoot}/{asmdef}"));
                StringAssert.DoesNotContain(KitPaths.ExamplesAssembly, text, asmdef);
            }
        }

        [Test]
        public void SceneBuilder_FindsEveryExampleScript()
        {
            if (!KitPaths.ExamplesImported) Assert.Ignore(KitPaths.ImportExamplesHint);
            foreach (var scene in KitSceneBuilder.Scenes)
                Assert.IsNotNull(KitSceneBuilder.ExampleScript(scene.script), scene.script);
            Assert.IsTrue(File.Exists(KitPaths.StartScenePath), KitPaths.StartScenePath);
        }

        [Test]
        public void SettingsFile_IsCreatedFromThePackageDefault_AndNeverOverwritten()
        {
            string folder = Path.Combine("Temp", "KitSettingsTest" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
            string path = Path.Combine(folder, "DeepSpaceSettings.txt");
            try
            {
                Assert.IsTrue(KitSettingsFile.EnsureExists(path), "created");
                string text = File.ReadAllText(path);
                Assert.AreEqual(File.ReadAllText(Path.GetFullPath(KitPaths.DefaultSettingsFile)), text);
                Assert.IsTrue(DeepSpaceSettingsData.TryParse(text, out DeepSpaceSettingsData data, out string problem), problem);
                Assert.AreEqual(3333, data.tuioPort);

                File.WriteAllText(path, "{ \"tuioPort\": 4444 }");      // a student's own value
                Assert.IsFalse(KitSettingsFile.EnsureExists(path), "an existing file is kept");
                StringAssert.Contains("4444", File.ReadAllText(path));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void ProjectSettingsFile_Exists()
        {
            // created on Editor start by KitSettingsFile if it was missing; the build copies it next to the app
            Assert.IsTrue(File.Exists(KitPaths.SettingsFile), KitPaths.SettingsFile);
        }
    }
}
