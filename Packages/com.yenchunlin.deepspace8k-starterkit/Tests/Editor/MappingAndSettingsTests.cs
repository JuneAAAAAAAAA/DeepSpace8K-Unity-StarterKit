// Deep Space 8K Unity Starter Kit — tests for coordinate mapping and the settings file.

using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DeepSpaceKit.Tests
{
    public class MappingTests
    {
        const float Eps = 1e-4f;
        static void Near(Vector2 expected, Vector2 actual) { Assert.AreEqual(expected.x, actual.x, Eps); Assert.AreEqual(expected.y, actual.y, Eps); }
        static void Near(Vector3 expected, Vector3 actual) { Assert.AreEqual(expected.x, actual.x, Eps); Assert.AreEqual(expected.y, actual.y, Eps); Assert.AreEqual(expected.z, actual.z, Eps); }

        [Test]
        public void TrackingCorners_MapToFloorCorners_InMetres()
        {
            DeepSpaceMapping m = DeepSpaceMapping.Default;
            Near(new Vector2(-8f, 4.5f), m.TrackingToFloor(new Vector2(0f, 0f)));   // top-left = left corner at the wall
            Near(new Vector2(8f, 4.5f), m.TrackingToFloor(new Vector2(1f, 0f)));
            Near(new Vector2(-8f, -4.5f), m.TrackingToFloor(new Vector2(0f, 1f)));  // far edge
            Near(new Vector2(8f, -4.5f), m.TrackingToFloor(new Vector2(1f, 1f)));
            Near(Vector2.zero, m.TrackingToFloor(new Vector2(0.5f, 0.5f)));
            Near(new Vector3(0f, 0f, 0f), m.TrackingToWorld(new Vector2(0.5f, 0.5f)));
        }

        [TestCase(false, false, 1f, 1f, 0f, 0f)]
        [TestCase(true, false, 1f, 1f, 0f, 0f)]
        [TestCase(false, true, 1f, 1f, 0f, 0f)]
        [TestCase(true, true, 0.95f, 1.05f, 0.3f, -0.2f)]
        public void Calibration_RoundTrip_IsExact(bool flipX, bool flipY, float sx, float sy, float ox, float oy)
        {
            DeepSpaceMapping m = DeepSpaceMapping.Default;
            m.calibration = new TrackingCalibration { flipX = flipX, flipY = flipY, scale = new Vector2(sx, sy), offsetMeters = new Vector2(ox, oy) };
            for (float u = 0f; u <= 1f; u += 0.125f)
                for (float v = 0f; v <= 1f; v += 0.125f)
                    Near(new Vector2(u, v), m.FloorToTracking(m.TrackingToFloor(new Vector2(u, v))));
        }

        [Test]
        public void FlipX_MirrorsLeftRight()
        {
            DeepSpaceMapping m = DeepSpaceMapping.Default;
            m.calibration.flipX = true;
            Near(new Vector2(8f, 4.5f), m.TrackingToFloor(new Vector2(0f, 0f)));
        }

        [Test]
        public void Offset_IsInMetres()
        {
            DeepSpaceMapping m = DeepSpaceMapping.Default;
            m.calibration.offsetMeters = new Vector2(0.5f, -0.25f);
            Near(new Vector2(0.5f, -0.25f), m.TrackingToFloor(new Vector2(0.5f, 0.5f)));
        }

        [Test]
        public void WallNormalized_CornersAndRoundTrip()
        {
            DeepSpaceMapping m = DeepSpaceMapping.Default;
            Near(new Vector3(-8f, 9f, 4.5f), m.WallNormalizedToWorld(new Vector2(0f, 0f)));   // top-left
            Near(new Vector3(8f, 0f, 4.5f), m.WallNormalizedToWorld(new Vector2(1f, 1f)));    // bottom-right, at the floor
            Near(new Vector2(0.3f, 0.6f), m.WorldToWallNormalized(m.WallNormalizedToWorld(new Vector2(0.3f, 0.6f))));
        }

        [Test]
        public void Unfolded_WallEdgeIsBottom_FarEdgeIsTop()
        {
            DeepSpaceMapping m = DeepSpaceMapping.Default;
            Assert.AreEqual(0f, m.FloorToWallUnfolded(new Vector2(0f, 4.5f)).y, Eps);
            Assert.AreEqual(9f, m.FloorToWallUnfolded(new Vector2(0f, -4.5f)).y, Eps);
            Assert.AreEqual(3f, m.FloorToWallUnfolded(new Vector2(3f, 0f)).x, Eps, "x is kept (same width)");
        }

        [Test]
        public void Pixels_CentreAndCorner()
        {
            DeepSpaceMapping m = DeepSpaceMapping.Default;
            Near(new Vector2(1920f, 1080f), m.FloorToPixel(Vector2.zero, new Vector2Int(3840, 2160)));
            Near(new Vector2(0f, 0f), m.FloorToPixel(new Vector2(-8f, 4.5f), new Vector2Int(3840, 2160)));
            Assert.AreEqual(16f / 3840f, m.MetersPerPixel(3840), 1e-7f);
        }

        [Test]
        public void CustomRoomSize_ScalesMapping()
        {
            var s = new DeepSpaceSettingsData { floorWidthMeters = 10f, floorDepthMeters = 6f };
            DeepSpaceMapping m = s.ToMapping();
            Near(new Vector2(5f, -3f), m.TrackingToFloor(new Vector2(1f, 1f)));
            Assert.AreEqual(3f, m.WallZ, Eps);
        }
    }

    public class SettingsTests
    {
        [Test]
        public void TiagoTemplateFile_StillWorks_NewFieldsKeepDefaults()
        {
            // The sample file shipped with Tiago Martins' template (2023).
            const string json = "{\n  \"showDebugUi\": 1,\n  \"wallCameraDisplayIndex\": 0,\n  \"floorCameraDisplayIndex\": 1,\n  \"tuioPort\": 3333\n}";
            Assert.IsTrue(DeepSpaceSettingsData.TryParse(json, out var s, out _));
            Assert.AreEqual(1, s.showDebugUi);
            Assert.AreEqual(3333, s.tuioPort);
            Assert.AreEqual(16f, s.floorWidthMeters);
            Assert.AreEqual("auto", s.displayLayout);
        }

        [Test]
        public void BubbleTeaFile_WithNoCursor_StillWorks()
        {
            // The file used by Bubble Tea's April 2026 build (Bubble Tea_Data/Settings/DeepSpaceSettings.txt).
            const string json = "{\n  \"showDebugUi\": 0,\n  \"wallCameraDisplayIndex\": 0,\n  \"floorCameraDisplayIndex\": 1,\n  \"tuioPort\": 3333,\n  \"noCursor\": 1\n}";
            Assert.IsTrue(DeepSpaceSettingsData.TryParse(json, out var s, out _));
            Assert.AreEqual(0, s.showDebugUi);
            Assert.AreEqual(1, s.noCursor);
        }

        [Test]
        public void KitSettingsFile_ParsesAndMatchesDefaults()
        {
            string json = File.ReadAllText(DeepSpaceRig.EditorSettingsPath);
            Assert.IsTrue(DeepSpaceSettingsData.TryParse(json, out var s, out string error), error);
            DeepSpaceMapping m = s.ToMapping();
            Assert.AreEqual(16f, m.floorWidth);
            Assert.AreEqual(9f, m.floorDepth);
            Assert.AreEqual(3333, s.tuioPort);
        }

        [Test]
        public void BrokenOrEmptyFile_ReturnsFalse_WithDefaults()
        {
            Assert.IsFalse(DeepSpaceSettingsData.TryParse("", out var a, out _));
            Assert.AreEqual(3333, a.tuioPort);
            Assert.IsFalse(DeepSpaceSettingsData.TryParse("{ this is not json", out var b, out _));
            Assert.AreEqual(3333, b.tuioPort);
        }

        [Test]
        public void KitFields_AreRead_AndDefaultToOff()
        {
            Assert.IsTrue(DeepSpaceSettingsData.TryParse("{ \"statusLogSeconds\": 5, \"maxParticipants\": 12, \"flipY\": 1 }", out var s, out _));
            Assert.AreEqual(5f, s.statusLogSeconds);
            Assert.AreEqual(12, s.maxParticipants);
            Assert.IsTrue(s.ToMapping().calibration.flipY);
            Assert.AreEqual(0f, new DeepSpaceSettingsData().statusLogSeconds, "status log is off unless asked for");
        }

        [TestCase("dual", false, 1, DisplayLayout.Dual)]
        [TestCase("stacked", false, 2, DisplayLayout.Stacked)]
        [TestCase("auto", true, 2, DisplayLayout.Stacked)]
        [TestCase("auto", false, 1, DisplayLayout.Stacked)]
        [TestCase("auto", false, 2, DisplayLayout.Dual)]
        [TestCase(null, false, 2, DisplayLayout.Dual)]
        [TestCase(" Dual ", true, 1, DisplayLayout.Dual)]
        public void DisplayLayout_Resolution(string value, bool editor, int displays, DisplayLayout expected)
        {
            Assert.AreEqual(expected, DeepSpaceRig.ResolveLayout(value, editor, displays));
        }
    }
}
