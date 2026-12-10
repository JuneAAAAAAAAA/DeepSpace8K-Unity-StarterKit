// Deep Space 8K Unity Starter Kit — Examples (decoration only, no interaction logic here)
// The three lines that every example shows on the wall:
//
//     03 · Follow Dots                                  <- the title: small and grey (you already know where you are)
//     A numbered ring follows every person.             <- ONE sentence: what happens
//     Press E: two people come and go.                  <- ONE thing to do: the biggest, whitest text of the three,
//                                                          because it is what the reader should do next
//
// Where: the top-right quarter of the wall (the data panel, key H, uses the top-left quarter).
// Sizes are letter heights in metres on the 16 m x 9 m wall: title 0.26, sentence 0.22, the thing to do 0.34.
//
// In the Unity Editor these letters are only a few pixels tall, so the same three lines are also given to the
// Editor's text panel beside the picture (KitHintBar.SetCaption, drawn by KitEditorGuide). While that panel is
// shown, the caption on the wall is not drawn (it would be an unreadable second copy); F2 hides the panel and
// brings the wall caption back. A built app, and the two-display layout, always draw it on the wall.
//
// Exhibitions: the caption is NOT shown in a built app whose settings file says "noCursor": 1 (exhibition mode),
// the same rule as for the hint line. An audience should see the piece, not the teaching text.

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    /// <summary>What sits behind a caption's text on the wall.</summary>
    public enum CaptionBacking
    {
        /// <summary>A see-through panel in the wall's background colour (the usual one: busy pictures stay readable).</summary>
        Panel,
        /// <summary>A soft darkening that fades out towards its edges (no hard edge across the picture; 11).</summary>
        Soft,
        /// <summary>Nothing: the text alone.</summary>
        None,
    }

    public static class ExampleCaption
    {
        const float LeftEdge = 1.4f;   // metres right of the wall centre
        const float TopMargin = 0.7f;  // metres below the top of the wall
        const float MaxWidth = 6.0f;   // metres: longer sentences are wrapped onto a second line (0.6 m stay free at the wall's right edge)

        /// <summary>Letter height (metres) of the small text in all examples: the caption sentences, counts, table rows.</summary>
        public const float TextSize = 0.22f;
        /// <summary>Letter height (metres) of the caption's title.</summary>
        public const float TitleSize = KitType.Body;
        /// <summary>Letter height (metres) of the line with the thing to do, the most visible line of the caption.</summary>
        public const float TrySize = 0.34f;

        const float LineSpacing = 1.15f;
        const float FontLinePitch = 1.61f; // distance from one line to the next in the kit font, per metre of letter height

        /// <summary>
        /// Builds the caption. <paramref name="title"/> e.g. "03 · Follow Dots"; <paramref name="whatHappens"/> is one plain
        /// sentence; <paramref name="tryThis"/> is one thing to do, as a plain instruction ("Press E: two people come and go."; keep it under about 7 words).
        /// <paramref name="lowerBy"/> moves the whole block down by that many metres.
        /// <paramref name="tryInEditor"/> (optional): what the Unity Editor's text panel says instead of
        /// <paramref name="tryThis"/>, for an instruction that only makes sense in the Editor ("in the Inspector ...").
        /// <paramref name="backing"/> (optional): what sits behind the text (see <see cref="CaptionBacking"/>). 11 uses Soft: in a lit
        /// 3D hall the flat see-through rectangle cut hard across the columns.
        /// </summary>
        public static Transform Show(Transform parent, string title, string whatHappens, string tryThis, float lowerBy = 0f, string tryInEditor = null, CaptionBacking backing = CaptionBacking.Panel)
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            Transform root = new GameObject("Caption (wall)").transform;
            root.SetParent(parent, false);
            // 6 cm in front of the wall: the caption stays on top of whatever an example draws on the wall
            root.position = new Vector3(LeftEdge, m.wallHeight - TopMargin - lowerBy, m.WallZ - 0.06f);

            // Three texts below each other. y = the top of each text, in metres below the top of the caption.
            KitDraw.Label(root, "Title", title, TitleSize, KitPalette.TextDim, Surface.Wall, TextAnchor.UpperLeft);

            float y = TitleSize * FontLinePitch + 0.12f;
            string sentence = KitDraw.Wrap(whatHappens, TextSize, MaxWidth);
            TextMesh sentenceText = KitDraw.Label(root, "What happens", sentence, TextSize, KitPalette.Text, Surface.Wall, TextAnchor.UpperLeft);
            sentenceText.transform.localPosition = new Vector3(0f, -y, 0f);
            sentenceText.lineSpacing = LineSpacing;
            y += LineCount(sentence) * TextSize * FontLinePitch * LineSpacing + 0.2f;

            // the one thing to do: white and bigger than the rest of the caption (no "Try:" in front any more)
            string tryLine = KitDraw.Wrap(tryThis, TrySize, MaxWidth);
            TextMesh tryText = KitDraw.Label(root, "Try", tryLine, TrySize, Color.white, Surface.Wall, TextAnchor.UpperLeft);
            tryText.transform.localPosition = new Vector3(0f, -y, 0f);
            tryText.lineSpacing = LineSpacing;
            y += LineCount(tryLine) * TrySize * FontLinePitch * LineSpacing;

            // a see-through backing in the wall's background colour dims whatever an example draws behind the text (e.g. the balls falling in example 10)
            var backingParts = new List<Renderer>(); // empty when the caller asked for no backing
            Color wallColor = DeepSpace.Rig != null ? DeepSpace.Rig.WallCamera.backgroundColor : KitPalette.Night;
            if (backing == CaptionBacking.Panel)
            {
                const float around = 0.3f; // metres of backing around the text
                var backingSize = new Vector2(MaxWidth + around * 2f, y + around * 2f);
                MeshRenderer backingRect = KitDraw.Rect(root, "Backing", backingSize, KitPalette.WithAlpha(wallColor, 0.8f), Surface.Wall);
                backingRect.transform.localPosition = new Vector3(backingSize.x * 0.5f - around, -backingSize.y * 0.5f + around, 0.005f); // just behind the text
                backingParts.Add(backingRect);
            }
            else if (backing == CaptionBacking.Soft)
            {
                // a soft backing: one rectangle whose picture (a small texture made here) is 75 % dark
                // behind the text and fades smoothly to nothing over its outer metre. No hard edge crosses the picture
                // (11: the columns of the hall). Its own material, so the shared kit materials stay untouched.
                const float fade = 1f; // metres over which the darkening fades out
                var size = new Vector2(MaxWidth + fade * 2f, y + fade * 2f);
                MeshRenderer soft = KitDraw.Rect(root, "Soft backing", size, wallColor, Surface.Wall); // KitDraw tints it with this colour
                soft.sharedMaterial = new Material(Shader.Find("Sprites/Default"))
                    { mainTexture = SoftEdgeTexture(fade / size.x, fade / size.y, 0.75f), name = "Caption soft backing" };
                soft.transform.localPosition = new Vector3(MaxWidth * 0.5f, -y * 0.5f, 0.005f); // centred behind the text
                backingParts.Add(soft);
            }

            // Draw the caption after everything else on the wall. (See-through things are normally sorted by distance,
            // which is unreliable against a big particle system; sortingOrder decides it: backing first, then the text.)
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>()) r.sortingOrder = backingParts.Contains(r) ? 10 : 11;

            KitHintBar.SetCaption(title, whatHappens, tryInEditor ?? tryThis); // the Unity Editor repeats the caption in a readable size ...
            KitHintBar.RegisterPanelDuplicate(root);            // ... and does not draw this one while it does
            SetVisible(root, true);
            return root;
        }

        /// <summary>
        /// Shows or hides a caption made by <see cref="Show"/>. In exhibition mode (a built app with "noCursor": 1)
        /// it always stays hidden, whatever you ask for.
        /// </summary>
        public static void SetVisible(Transform caption, bool visible)
        {
            if (caption == null) return;
            bool exhibition = DeepSpace.Rig != null && DeepSpace.Rig.ExhibitionMode;
            bool show = visible && !exhibition;
            if (caption.gameObject.activeSelf != show) caption.gameObject.SetActive(show);
        }

        static int LineCount(string text) => text.Split('\n').Length;

        /// <summary>
        /// A small white texture for <see cref="CaptionBacking.Soft"/>: <paramref name="darkest"/> opacity in
        /// the middle, fading smoothly to 0 at the edges. <paramref name="edgeX"/> / <paramref name="edgeY"/> = how much of the
        /// width / height (0 … 0.5) the fade takes. The material's colour tints it (the wall's background colour).
        /// </summary>
        static Texture2D SoftEdgeTexture(float edgeX, float edgeY, float darkest)
        {
            const int w = 128, h = 64;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Caption soft edge" };
            var pixels = new Color32[w * h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float u = (i + 0.5f) / w, v = (j + 0.5f) / h;
                // 0 at an edge, 1 once "edge" away from it; SmoothStep makes the fade gentle at both ends
                float fadeU = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / edgeX);
                float fadeV = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / edgeY);
                pixels[j * w + i] = new Color(1f, 1f, 1f, darkest * fadeU * fadeV);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
