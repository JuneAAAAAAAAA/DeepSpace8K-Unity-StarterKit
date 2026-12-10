// Deep Space 8K Unity Starter Kit — Examples
// Tiny shared helper for the example scenes: background colours, the HUD note and a soft dot texture.
// Your own scenes do not need it.

using UnityEngine;

namespace DeepSpaceKit.Examples
{
    public static class ExampleSetup
    {
        /// <summary>
        /// Sets the wall and floor background colours and the one line about this example that the data display (key H) shows.
        /// Use KitPalette.WallBase and KitPalette.FloorBase (near-black) unless the example needs something else.
        /// </summary>
        public static void Apply(string hudNote, Color wallBackground, Color floorBackground)
        {
            DeepSpaceRig rig = DeepSpace.Rig;
            if (rig != null)
            {
                if (rig.WallCamera != null) { rig.WallCamera.clearFlags = CameraClearFlags.SolidColor; rig.WallCamera.backgroundColor = wallBackground; }
                if (rig.FloorCamera != null) { rig.FloorCamera.clearFlags = CameraClearFlags.SolidColor; rig.FloorCamera.backgroundColor = floorBackground; }
            }
            var hud = Object.FindFirstObjectByType<DeepSpaceHud>();
            if (hud != null && string.IsNullOrEmpty(hud.sceneNote)) hud.sceneNote = hudNote;
        }

        static Texture2D softDot;
        static Material softMaterial;

        /// <summary>A round, soft-edged white dot (generated once). Good for particles and glows.</summary>
        public static Texture2D SoftDot
        {
            get
            {
                if (softDot != null) return softDot;
                const int size = 64;
                softDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Kit Soft Dot", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                        float a = Mathf.Clamp01(1f - d);
                        softDot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                    }
                softDot.Apply();
                return softDot;
            }
        }

        /// <summary>A material using the soft dot (Sprites/Default, transparent, vertex colours).</summary>
        public static Material SoftMaterial
        {
            get
            {
                if (softMaterial == null)
                    softMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftDot, name = "Kit Soft Dot" };
                return softMaterial;
            }
        }

        /// <summary>Creates a ParticleSystem lying on a surface, emitting only when you call Emit (no automatic emission).</summary>
        public static ParticleSystem CreateParticles(Transform parent, string name, Surface surface, int maxParticles)
        {
            var go = new GameObject(name);
            go.layer = KitDraw.SurfaceLayer(surface);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.5f;
            main.startSpeed = 0f;
            main.startSize = 0.2f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SoftMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }
    }
}
