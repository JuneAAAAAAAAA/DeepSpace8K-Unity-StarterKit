// Deep Space 8K Unity Starter Kit
// Small helpers that create simple visuals from code: discs, rings, rectangles, rounded panels,
// arrows, lines, text labels and the kit logo. The examples use them so that every scene works
// without any imported art.
//
// Surfaces: things "on the floor" lie flat in the XZ plane (seen by the floor camera from above);
// things "on the wall" stand in the XY plane (seen by the wall camera from the front).
// All sizes are in metres.
//
// What is drawn on top of what? Everything here is transparent geometry, which Unity sorts by distance
// to the camera. So "on top" simply means "a little closer to the camera":
//   floor: a slightly larger y (the floor camera looks down),
//   wall:  a slightly smaller z (the wall camera looks towards +Z).
// A few millimetres are enough. KitDraw.Lift(surface, mm) gives that offset as a world vector.
//
// All materials use the built-in "Sprites/Default" shader: unlit, supports transparency and vertex
// colours, and is always included in builds.

using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DeepSpaceKit
{
    public enum Surface
    {
        /// <summary>Lies flat on the floor (XZ plane), drawn on the "DS Floor" layer.</summary>
        Floor,
        /// <summary>Stands on the wall (XY plane), drawn on the "DS Wall" layer.</summary>
        Wall,
    }

    public static class KitDraw
    {
        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        static readonly Dictionary<int, Mesh> discMeshes = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Mesh> ringMeshes = new Dictionary<int, Mesh>();
        static readonly Dictionary<string, Mesh> roundedMeshes = new Dictionary<string, Mesh>();
        static Font font;
        static Mesh quadMesh;

        /// <summary>Rotation that turns an XY-plane object (quad, text) so it lies on the given surface, readable from its camera.</summary>
        public static Quaternion SurfaceRotation(Surface surface) =>
            surface == Surface.Floor ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;

        public static int SurfaceLayer(Surface surface) =>
            surface == Surface.Floor ? DeepSpaceRig.FloorLayer : DeepSpaceRig.WallLayer;

        /// <summary>
        /// World offset that moves something <paramref name="millimetres"/> towards the surface's camera, so it is
        /// drawn on top of things with a smaller lift (floor: up, +Y; wall: out of the wall, -Z).
        /// </summary>
        public static Vector3 Lift(Surface surface, float millimetres) =>
            (surface == Surface.Floor ? Vector3.up : Vector3.back) * (millimetres * 0.001f);

        /// <summary>
        /// A point given in the surface's own 2D coordinates as a world position.
        /// Floor: (x, z) metres from the floor centre. Wall: (x, y) metres, y = height above the floor.
        /// <paramref name="liftMillimetres"/> raises it towards the camera (see <see cref="Lift"/>).
        /// </summary>
        public static Vector3 OnSurface(Surface surface, float a, float b, float liftMillimetres = 10f)
        {
            Vector3 p = surface == Surface.Floor ? new Vector3(a, 0f, b) : new Vector3(a, b, DeepSpace.Mapping.WallZ);
            return p + Lift(surface, liftMillimetres);
        }

        /// <summary>An unlit transparent material of this colour (shared and cached: do not destroy it).</summary>
        public static Material Material(Color color)
        {
            if (materials.TryGetValue(color, out Material m) && m != null) return m;
            m = new Material(Shader.Find("Sprites/Default")) { color = color, name = "Kit " + ColorUtility.ToHtmlStringRGBA(color) };
            materials[color] = m;
            return m;
        }

        /// <summary>The built-in font used by all kit labels.</summary>
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        // ---------------------------------------------------------------- shapes

        /// <summary>A filled circle of <paramref name="radius"/> metres lying on the surface.</summary>
        public static MeshRenderer Disc(Transform parent, string name, float radius, Color color, Surface surface, int segments = 48)
        {
            return Shape(parent, name, DiscMesh(segments), radius * 2f, color, surface);
        }

        /// <summary>A ring (circle outline). <paramref name="thickness"/> is the line width in metres.</summary>
        public static MeshRenderer Ring(Transform parent, string name, float radius, float thickness, Color color, Surface surface, int segments = 64)
        {
            float inner = Mathf.Clamp01(1f - thickness / Mathf.Max(radius, 0.0001f));
            MeshRenderer r = Shape(parent, name, RingMesh(segments, inner), radius * 2f, color, surface);
            return r;
        }

        /// <summary>A rectangle of width x height metres (centred) lying on the surface.</summary>
        public static MeshRenderer Rect(Transform parent, string name, Vector2 size, Color color, Surface surface)
        {
            MeshRenderer r = Shape(parent, name, QuadMesh(), 1f, color, surface);
            r.transform.localScale = new Vector3(size.x, size.y, 1f);
            return r;
        }

        /// <summary>
        /// A rectangle with rounded corners (centred), width x height metres, corner radius in metres.
        /// Used for cards, panels and tags.
        /// </summary>
        public static MeshRenderer RoundedRect(Transform parent, string name, Vector2 size, float radius, Color color, Surface surface)
        {
            return Shape(parent, name, RoundedMesh(size, radius, 0f), 1f, color, surface);
        }

        /// <summary>
        /// The outline of a rounded rectangle: a band of <paramref name="thickness"/> metres just inside the given size.
        /// Used to highlight a card or to frame an area.
        /// </summary>
        public static MeshRenderer RoundedFrame(Transform parent, string name, Vector2 size, float radius, float thickness, Color color, Surface surface)
        {
            return Shape(parent, name, RoundedMesh(size, radius, Mathf.Max(0.001f, thickness)), 1f, color, surface);
        }

        /// <summary>
        /// A filled convex polygon. Points are in metres in the shape's own flat coordinates
        /// (x = right, y = up on the wall / towards the wall on the floor), listed in any order around the shape.
        /// Used for triangles, arrow heads and the logo.
        /// </summary>
        public static MeshRenderer Polygon(Transform parent, string name, Vector2[] points, Color color, Surface surface)
        {
            var vertices = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++) vertices[i] = points[i];
            // A fan of triangles from the first point. (The shader draws both sides, so the direction around the shape does not matter.)
            var triangles = new List<int>();
            for (int i = 1; i < points.Length - 1; i++)
            {
                triangles.Add(0); triangles.Add(i); triangles.Add(i + 1);
            }
            var mesh = new Mesh { name = "Kit Polygon", vertices = vertices, triangles = triangles.ToArray() };
            mesh.RecalculateBounds();
            return Shape(parent, name, mesh, 1f, color, surface);
        }

        /// <summary>
        /// A solid arrow from <paramref name="from"/> to <paramref name="to"/> (world positions on the surface).
        /// <paramref name="width"/> is the shaft width in metres; the head is three times as wide.
        /// Returns the arrow's root object (shaft and head are its children).
        /// </summary>
        public static Transform Arrow(Transform parent, string name, Vector3 from, Vector3 to, float width, Color color, Surface surface)
        {
            // Work in the surface's flat coordinates: floor (x, z), wall (x, y).
            Vector2 a = surface == Surface.Floor ? new Vector2(from.x, from.z) : new Vector2(from.x, from.y);
            Vector2 b = surface == Surface.Floor ? new Vector2(to.x, to.z) : new Vector2(to.x, to.y);
            float length = Vector2.Distance(a, b);
            float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            float headLength = Mathf.Min(width * 3f, length);
            float headHalfWidth = width * 1.5f;

            var root = new GameObject(name).transform;
            root.gameObject.layer = SurfaceLayer(surface);
            root.SetParent(parent, false);
            root.position = from;
            // First lay the arrow on the surface, then turn it in the surface plane. Its local +X now points at "to".
            root.rotation = SurfaceRotation(surface) * Quaternion.Euler(0f, 0f, angle);

            float shaftLength = length - headLength;
            if (shaftLength > 0.001f)
            {
                MeshRenderer shaft = FlatShape(root, "shaft", QuadMesh(), color, surface);
                shaft.transform.localPosition = new Vector3(shaftLength * 0.5f, 0f, 0f);
                shaft.transform.localScale = new Vector3(shaftLength, width, 1f);
            }
            var headMesh = new Mesh
            {
                name = "Kit Arrow Head",
                vertices = new[] { new Vector3(shaftLength, headHalfWidth), new Vector3(length, 0f), new Vector3(shaftLength, -headHalfWidth) },
                triangles = new[] { 0, 1, 2 },
            };
            headMesh.RecalculateBounds();
            FlatShape(root, "head", headMesh, color, surface);
            return root;
        }

        /// <summary>
        /// The kit logo, in one colour: the wall (the outline of a 16:9 rectangle) standing behind the floor (a solid
        /// shape that widens towards you), with one dark dot for a person. <paramref name="height"/> is the logo's
        /// height in metres; it is 1.3 times as wide. Centred on its own position.
        /// </summary>
        public static Transform Logo(Transform parent, string name, float height, Surface surface) =>
            Logo(parent, name, height, surface, KitPalette.Text);

        /// <summary>The kit logo in a colour of your choice (white by default; use KitPalette.Ink on a bright background).</summary>
        public static Transform Logo(Transform parent, string name, float height, Surface surface, Color color)
        {
            var root = new GameObject(name).transform;
            root.gameObject.layer = SurfaceLayer(surface);
            root.SetParent(parent, false);
            root.localRotation = SurfaceRotation(surface);

            // All numbers are fractions of the height. y runs from -0.5 (bottom) to +0.5 (top).
            float h = height;
            float wallWidth = 1.0f * h, wallHeight = 0.5625f * h;         // 16:9
            float wallBottom = 0.5f * h - wallHeight;
            float floorTop = wallBottom - 0.045f * h, floorBottom = -0.5f * h;
            float floorTopHalf = 0.5f * h, floorBottomHalf = 0.65f * h;

            MeshRenderer wall = FlatShape(root, "wall", RoundedMesh(new Vector2(wallWidth, wallHeight), 0f, 0.05f * h), color, surface);
            wall.transform.localPosition = new Vector3(0f, wallBottom + wallHeight * 0.5f, 0f);

            var floorMesh = new Mesh
            {
                name = "Kit Logo Floor",
                vertices = new[]
                {
                    new Vector3(-floorTopHalf, floorTop), new Vector3(floorTopHalf, floorTop),
                    new Vector3(floorBottomHalf, floorBottom), new Vector3(-floorBottomHalf, floorBottom),
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            floorMesh.RecalculateBounds();
            FlatShape(root, "floor", floorMesh, color, surface);

            MeshRenderer person = FlatShape(root, "person", DiscMesh(32), KitPalette.TextOn(color), surface);
            person.transform.localScale = Vector3.one * (0.16f * h);
            person.transform.localPosition = new Vector3(0.14f * h, (floorTop + floorBottom) * 0.5f, -0.002f); // -Z = in front
            return root;
        }

        static MeshRenderer Shape(Transform parent, string name, Mesh mesh, float diameter, Color color, Surface surface)
        {
            MeshRenderer renderer = FlatShape(parent, name, mesh, color, surface);
            renderer.transform.localRotation = SurfaceRotation(surface);
            renderer.transform.localScale = new Vector3(diameter, diameter, 1f);
            return renderer;
        }

        /// <summary>A mesh object WITHOUT the surface rotation: for children of something that already lies on the surface.</summary>
        static MeshRenderer FlatShape(Transform parent, string name, Mesh mesh, Color color, Surface surface)
        {
            var go = new GameObject(name);
            go.layer = SurfaceLayer(surface);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Material(Color.white);
            SetColor(renderer, color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        static MaterialPropertyBlock block;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>
        /// Changes the colour (including alpha) of a shape made by KitDraw. Cheap enough to call every frame:
        /// it sets a per-renderer colour (MaterialPropertyBlock) instead of creating a new material.
        /// </summary>
        public static void SetColor(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(block);
        }

        // ---------------------------------------------------------------- lines

        /// <summary>
        /// A LineRenderer lying on the surface. Set points with line.SetPosition(i, worldPos) in world space.
        /// Width in metres.
        /// </summary>
        public static LineRenderer Line(Transform parent, string name, Color color, float width, Surface surface, int points = 2)
        {
            var go = new GameObject(name);
            go.layer = SurfaceLayer(surface);
            go.transform.SetParent(parent, false);
            go.transform.rotation = SurfaceRotation(surface); // the line ribbon faces the transform's Z axis
            var line = go.AddComponent<LineRenderer>();
            line.alignment = LineAlignment.TransformZ;
            line.useWorldSpace = true;
            line.positionCount = points;
            line.widthMultiplier = width;
            line.sharedMaterial = Material(Color.white);
            line.startColor = line.endColor = color;
            line.numCapVertices = 4;
            line.numCornerVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        /// <summary>
        /// A straight line with square ends between two world positions (for grids, borders and rulers,
        /// where the rounded ends of <see cref="Line"/> would stick out). Width in metres.
        /// </summary>
        public static LineRenderer Segment(Transform parent, string name, Vector3 from, Vector3 to, Color color, float width, Surface surface)
        {
            LineRenderer line = Line(parent, name, color, width, surface);
            line.numCapVertices = 0;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            return line;
        }

        // ---------------------------------------------------------------- text

        /// <summary>
        /// A text label on a surface. <paramref name="height"/> = letter height in metres
        /// (see KitType for recommended sizes: 0.18 m is the smallest that reads well on the projection).
        /// </summary>
        public static TextMesh Label(Transform parent, string name, string text, float height, Color color, Surface surface,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            return Label(parent, name, text, height, color, surface, anchor, FontStyle.Normal);
        }

        /// <summary>Same as <see cref="Label(Transform,string,string,float,Color,Surface,TextAnchor)"/>, with a font style (bold for titles).</summary>
        public static TextMesh Label(Transform parent, string name, string text, float height, Color color, Surface surface,
            TextAnchor anchor, FontStyle style)
        {
            var go = new GameObject(name);
            go.layer = SurfaceLayer(surface);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = SurfaceRotation(surface);
            var tm = go.AddComponent<TextMesh>();
            tm.font = Font;
            tm.fontSize = FontPixels(height);
            tm.fontStyle = style;
            tm.characterSize = CharacterSize(height, tm.fontSize);
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.UpperLeft || anchor == TextAnchor.LowerLeft
                ? TextAlignment.Left
                : anchor == TextAnchor.MiddleRight || anchor == TextAnchor.UpperRight || anchor == TextAnchor.LowerRight
                    ? TextAlignment.Right
                    : TextAlignment.Center;
            tm.color = color;
            tm.text = text;
            go.GetComponent<MeshRenderer>().sharedMaterial = Font.material;
            return tm;
        }

        /// <summary>
        /// Font texture size (pixels per line) for a letter height in metres. Bigger letters get a bigger
        /// font texture so that they stay sharp at 8K (240 px per metre); a few fixed steps keep the font atlas small.
        /// </summary>
        static int FontPixels(float height) => height < 0.3f ? 96 : height < 0.7f ? 160 : height < 1.4f ? 256 : 400;

        /// <summary>TextMesh draws 10 font pixels per world unit at characterSize 1; one line is 1.4 x the capital letter height.</summary>
        static float CharacterSize(float height, int fontPixels) => height * 10f / fontPixels * 1.4f;

        /// <summary>
        /// Width in metres of one line of text at the given letter height (as drawn by <see cref="Label"/>).
        /// Rich text tags are not understood: pass plain text.
        /// </summary>
        public static float TextWidth(string text, float height, FontStyle style = FontStyle.Normal)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            int pixels = FontPixels(height);
            Font.RequestCharactersInTexture(text, pixels, style);
            float advance = 0f;
            foreach (char c in text)
                if (Font.GetCharacterInfo(c, out CharacterInfo info, pixels, style)) advance += info.advance;
            return advance * CharacterSize(height, pixels) / 10f;
        }

        /// <summary>
        /// Breaks text into lines that are at most <paramref name="maxWidth"/> metres wide at the given letter height
        /// (TextMesh cannot wrap by itself). Returns the text with line breaks inserted between words.
        /// </summary>
        public static string Wrap(string text, float height, float maxWidth, FontStyle style = FontStyle.Normal)
        {
            var result = new StringBuilder();
            string line = "";
            foreach (string word in text.Split(' '))
            {
                string candidate = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && TextWidth(candidate, height, style) > maxWidth)
                {
                    result.Append(line).Append('\n');
                    line = word;
                }
                else line = candidate;
            }
            return result.Append(line).ToString();
        }

        /// <summary>
        /// A short text on a rounded, filled background ("tag"), for example a surface name or a key hint.
        /// The background grows with the text. Returns the root object; position it like a label (its centre).
        /// </summary>
        public static Transform Tag(Transform parent, string name, string text, float height, Color textColor, Color fillColor, Surface surface)
        {
            var root = new GameObject(name).transform;
            root.gameObject.layer = SurfaceLayer(surface);
            root.SetParent(parent, false);
            var size = new Vector2(TextWidth(text, height, FontStyle.Bold) + height * 1.4f, height * 2.1f);
            RoundedRect(root, "fill", size, size.y * 0.5f, fillColor, surface);
            TextMesh label = Label(root, "text", text, height, textColor, surface, TextAnchor.MiddleCenter, FontStyle.Bold);
            label.transform.localPosition = Lift(surface, 2f);
            return root;
        }

        // ---------------------------------------------------------------- meshes (unit size, XY plane, centred)

        static Mesh QuadMesh()
        {
            if (quadMesh != null) return quadMesh;
            quadMesh = new Mesh { name = "Kit Quad" };
            quadMesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) };
            quadMesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            quadMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quadMesh.RecalculateBounds();
            return quadMesh;
        }

        static Mesh DiscMesh(int segments)
        {
            if (discMeshes.TryGetValue(segments, out Mesh m) && m != null) return m;
            var v = new Vector3[segments + 1];
            var t = new int[segments * 3];
            v[0] = Vector3.zero;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                v[i + 1] = new Vector3(Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f);
                t[i * 3] = 0;
                t[i * 3 + 1] = (i + 1) % segments + 1;
                t[i * 3 + 2] = i + 1;
            }
            m = new Mesh { name = "Kit Disc " + segments, vertices = v, triangles = t };
            m.RecalculateBounds();
            discMeshes[segments] = m;
            return m;
        }

        static Mesh RingMesh(int segments, float innerFraction)
        {
            int key = segments * 1000 + Mathf.RoundToInt(innerFraction * 999f);
            if (ringMeshes.TryGetValue(key, out Mesh m) && m != null) return m;
            var v = new Vector3[segments * 2];
            var t = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f;
                v[i * 2] = dir;
                v[i * 2 + 1] = dir * innerFraction;
                int n = (i + 1) % segments;
                t[i * 6 + 0] = i * 2; t[i * 6 + 1] = i * 2 + 1; t[i * 6 + 2] = n * 2;
                t[i * 6 + 3] = n * 2; t[i * 6 + 4] = i * 2 + 1; t[i * 6 + 5] = n * 2 + 1;
            }
            m = new Mesh { name = "Kit Ring", vertices = v, triangles = t };
            m.RecalculateBounds();
            ringMeshes[key] = m;
            return m;
        }

        /// <summary>
        /// Rounded rectangle in real metres (not unit size, so the corners stay round), centred, in the XY plane.
        /// <paramref name="frame"/> = 0: filled. <paramref name="frame"/> &gt; 0: only an outline band of that thickness.
        /// The outline is built by walking around the shape: each outer point has a partner point further inside.
        /// </summary>
        static Mesh RoundedMesh(Vector2 size, float radius, float frame)
        {
            string key = $"{size.x:0.000}/{size.y:0.000}/{radius:0.000}/{frame:0.000}";
            if (roundedMeshes.TryGetValue(key, out Mesh m) && m != null) return m;

            const int cornerSteps = 8;
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(size.x, size.y) * 0.5f);
            var outer = new List<Vector3>();
            var inner = new List<Vector3>();
            // Corner centres, counter-clockwise starting at the right-top corner; each corner sweeps 90 degrees.
            var half = size * 0.5f;
            var centres = new[]
            {
                new Vector2(half.x - radius, half.y - radius), new Vector2(-half.x + radius, half.y - radius),
                new Vector2(-half.x + radius, -half.y + radius), new Vector2(half.x - radius, -half.y + radius),
            };
            float innerRadius = Mathf.Max(0f, radius - frame);
            for (int corner = 0; corner < 4; corner++)
            {
                // The inner corner centre moves inwards when the band is thicker than the corner radius.
                float pull = Mathf.Max(0f, frame - radius);
                var innerCentre = new Vector2(centres[corner].x - Mathf.Sign(centres[corner].x) * pull, centres[corner].y - Mathf.Sign(centres[corner].y) * pull);
                for (int step = 0; step <= cornerSteps; step++)
                {
                    float a = (corner + step / (float)cornerSteps) * Mathf.PI * 0.5f;
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    outer.Add(centres[corner] + dir * radius);
                    inner.Add(innerCentre + dir * innerRadius);
                }
            }

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            int count = outer.Count;
            if (frame <= 0f)
            {
                // filled: a fan around the centre
                vertices.Add(Vector3.zero);
                vertices.AddRange(outer);
                for (int i = 0; i < count; i++)
                {
                    triangles.Add(0); triangles.Add((i + 1) % count + 1); triangles.Add(i + 1);
                }
            }
            else
            {
                // outline: a strip between the outer and the inner path
                for (int i = 0; i < count; i++) { vertices.Add(outer[i]); vertices.Add(inner[i]); }
                for (int i = 0; i < count; i++)
                {
                    int n = (i + 1) % count;
                    triangles.Add(i * 2); triangles.Add(i * 2 + 1); triangles.Add(n * 2);
                    triangles.Add(n * 2); triangles.Add(i * 2 + 1); triangles.Add(n * 2 + 1);
                }
            }
            m = new Mesh { name = "Kit Rounded " + key };
            m.SetVertices(vertices);
            m.SetTriangles(triangles, 0);
            m.RecalculateBounds();
            roundedMeshes[key] = m;
            return m;
        }
    }
}
