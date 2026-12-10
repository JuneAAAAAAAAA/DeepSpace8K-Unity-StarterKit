// Deep Space 8K Unity Starter Kit — tests for the GIF writer (Editor/Media/GifEncoder.cs) and the picture scaler.
// A tiny GIF reader lives in this file, so the tests can check that what was written can be read back
// pixel by pixel (header, palette, loop block, frame rectangles, transparency and the LZW data).

using System.Collections.Generic;
using System.IO;
using DeepSpaceKit.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace DeepSpaceKit.Tests
{
    public class GifEncoderTests
    {
        string path;

        [SetUp] public void SetUp() => path = Path.Combine(Path.GetTempPath(), "kit_gif_test_" + System.Guid.NewGuid().ToString("N") + ".gif");
        [TearDown] public void TearDown() { if (File.Exists(path)) File.Delete(path); }

        static readonly Color32 Black = new Color32(8, 8, 10, 255), White = new Color32(244, 244, 241, 255), Violet = new Color32(122, 92, 255, 255);

        /// <summary>A 4 x 3 picture in one colour, with one pixel in another colour (x from the left, y from the BOTTOM, as in Unity).</summary>
        static Color32[] Tiny(Color32 background, int dotX, int dotY, Color32 dot)
        {
            var pixels = new Color32[4 * 3];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = background;
            pixels[dotY * 4 + dotX] = dot;
            return pixels;
        }

        [Test]
        public void ThreeTinyFrames_HaveHeaderLoopBlockAndTrailer()
        {
            var frames = new List<Color32[]> { Tiny(Black, 0, 0, White), Tiny(Black, 1, 1, White), Tiny(Black, 2, 2, Violet) };
            GifEncoder.Write(path, frames, 4, 3, 8);
            byte[] gif = File.ReadAllBytes(path);

            Assert.AreEqual("GIF89a", System.Text.Encoding.ASCII.GetString(gif, 0, 6));
            Assert.AreEqual(4, gif[6] | (gif[7] << 8), "width, low byte first");
            Assert.AreEqual(3, gif[8] | (gif[9] << 8), "height");
            Assert.AreEqual(0xF7, gif[10], "global palette with 256 colours");
            int afterPalette = 13 + 256 * 3;
            Assert.AreEqual(0x21, gif[afterPalette]);
            Assert.AreEqual(0xFF, gif[afterPalette + 1], "application extension");
            Assert.AreEqual("NETSCAPE2.0", System.Text.Encoding.ASCII.GetString(gif, afterPalette + 3, 11));
            Assert.AreEqual(0, gif[afterPalette + 16] | (gif[afterPalette + 17] << 8), "loop count 0 = for ever");
            Assert.AreEqual(0x3B, gif[gif.Length - 1], "trailer");
        }

        [Test]
        public void ThreeTinyFrames_ReadBackExactly_WithDelaysAndSmallRectangles()
        {
            var frames = new List<Color32[]> { Tiny(Black, 0, 0, White), Tiny(Black, 1, 1, White), Tiny(Black, 2, 2, Violet) };
            GifEncoder.Write(path, frames, 4, 3, new List<int> { 50, 8, 120 });
            TinyGifReader gif = TinyGifReader.Read(path);

            Assert.AreEqual(3, gif.frames.Count);
            CollectionAssert.AreEqual(new[] { 50, 8, 120 }, gif.delays);
            for (int f = 0; f < 3; f++)
                for (int i = 0; i < 12; i++)
                    Assert.AreEqual(frames[f][i], gif.frames[f][i], $"frame {f}, pixel {i}: few colours are stored exactly");

            Assert.AreEqual(new RectInt(0, 0, 4, 3), gif.rects[0], "the first frame is complete");
            // frame 2 changes the pixels (0, bottom row) and (1, middle row): a 2 x 2 rectangle. GIF rows count from the top.
            Assert.AreEqual(new RectInt(0, 1, 2, 2), gif.rects[1], "later frames store only the changed rectangle");
        }

        [Test]
        public void EqualFrames_AreStoredAsOnePixel_AndKeepTheirTime()
        {
            Color32[] same = Tiny(Black, 3, 1, White);
            GifEncoder.Write(path, new List<Color32[]> { same, same, same }, 4, 3, 10);
            TinyGifReader gif = TinyGifReader.Read(path);
            Assert.AreEqual(3, gif.frames.Count);
            Assert.AreEqual(new RectInt(0, 0, 1, 1), gif.rects[1]);
            CollectionAssert.AreEqual(same, gif.frames[2]);
        }

        [Test]
        public void LargeNoisyFrames_SurviveTheLzwTableFillingUp()
        {
            // 200 x 150 pixels of repeatable noise in 200 colours: the LZW table (4096 codes) fills up and is cleared many times.
            const int w = 200, h = 150;
            var random = new System.Random(7);
            var shades = new Color32[200];
            for (int i = 0; i < shades.Length; i++) shades[i] = new Color32((byte)i, (byte)(255 - i), (byte)(i * 7 % 256), 255);
            var frames = new List<Color32[]>();
            for (int f = 0; f < 3; f++)
            {
                var pixels = new Color32[w * h];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = shades[random.Next(shades.Length)];
                frames.Add(pixels);
            }
            GifEncoder.Write(path, frames, w, h, 8);
            TinyGifReader gif = TinyGifReader.Read(path);
            Assert.AreEqual(3, gif.frames.Count);
            for (int f = 0; f < 3; f++) CollectionAssert.AreEqual(frames[f], gif.frames[f], "200 colours fit into the palette, so every pixel is exact");
        }

        [Test]
        public void ManyColours_AreReducedToThePalette_AndStayClose()
        {
            // a smooth grey ramp with a strip of a person colour: 256 greys + violet do not fit into 255 colours
            const int w = 256, h = 8;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = y == 0 ? Violet : new Color32((byte)x, (byte)x, (byte)x, 255);
            GifEncoder.Write(path, new List<Color32[]> { pixels }, w, h, 8);
            TinyGifReader gif = TinyGifReader.Read(path);
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 a = pixels[i], b = gif.frames[0][i];
                Assert.LessOrEqual(Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b), 6, "at most 2 steps off per channel");
            }
            Assert.AreEqual(Violet, gif.frames[0][0], "the one colour that is far from the others keeps its own palette entry");
        }

        [Test]
        public void MaxColours_LimitsThePalette()
        {
            // 16 different greys in one frame, but only 4 colours allowed
            var pixels = new Color32[16];
            for (int i = 0; i < 16; i++) pixels[i] = new Color32((byte)(i * 16), (byte)(i * 16), (byte)(i * 16), 255);
            GifEncoder.Write(path, new List<Color32[]> { pixels }, 4, 4, new List<int> { 8 }, maxColours: 4);
            var used = new HashSet<int>();
            foreach (Color32 c in TinyGifReader.Read(path).frames[0]) used.Add(c.r);
            Assert.AreEqual(4, used.Count);
        }

        [Test]
        public void IgnoreChangesUpTo_KeepsNearlyEqualPixels_ButAlwaysRedrawsTheBackground()
        {
            Color32 grey = new Color32(100, 100, 100, 255), greyPlus4 = new Color32(104, 104, 104, 255), nearBlack = new Color32(12, 12, 14, 255);
            // frame 1: black with a grey pixel (x 0) and a nearly black pixel (x 1), both in the bottom row
            Color32[] first = Tiny(Black, 0, 0, grey);
            first[1] = nearBlack;
            // frame 2: the grey pixel is 4 steps brighter (ignored), the nearly black one is black again (redrawn),
            //          and one pixel turns white (a big change: drawn)
            Color32[] second = Tiny(Black, 0, 0, greyPlus4);
            second[2] = White;
            GifEncoder.Write(path, new List<Color32[]> { first, second }, 4, 3, new List<int> { 8, 8 }, ignoreChangesUpTo: 8);
            TinyGifReader gif = TinyGifReader.Read(path);

            Assert.AreEqual(grey, gif.frames[1][0], "a change of 4 is ignored: the pixel keeps the colour that is on screen");
            Assert.AreEqual(Black, gif.frames[1][1], "a pixel that returns to the background is always redrawn");
            Assert.AreEqual(White, gif.frames[1][2], "a big change is drawn");
            Assert.AreEqual(new RectInt(1, 2, 2, 1), gif.rects[1], "only the two redrawn pixels are stored");

            // without the option every change is stored
            GifEncoder.Write(path, new List<Color32[]> { first, second }, 4, 3, new List<int> { 8, 8 });
            Assert.AreEqual(greyPlus4, TinyGifReader.Read(path).frames[1][0]);
        }

        [Test]
        public void Write_RejectsWrongInput()
        {
            Assert.Throws<System.ArgumentException>(() => GifEncoder.Write(path, new List<Color32[]>(), 4, 3, 8), "no frames");
            Assert.Throws<System.ArgumentException>(() => GifEncoder.Write(path, new List<Color32[]> { new Color32[5] }, 4, 3, 8), "wrong number of pixels");
        }

        [Test]
        public void Resize_AveragesAreas()
        {
            // 4 x 2: left half black, right half white -> 2 x 1: one black, one white pixel
            var source = new Color32[8];
            for (int i = 0; i < 8; i++) source[i] = i % 4 < 2 ? new Color32(0, 0, 0, 255) : new Color32(255, 255, 255, 255);
            Color32[] half = GifFromFrames.Resize(source, 4, 2, 2, 1);
            Assert.AreEqual(new Color32(0, 0, 0, 255), half[0]);
            Assert.AreEqual(new Color32(255, 255, 255, 255), half[1]);
            // 4 x 2 -> 1 x 1: the average grey
            Color32 one = GifFromFrames.Resize(source, 4, 2, 1, 1)[0];
            Assert.That(one.r, Is.InRange(127, 128));
            // 3 -> 2 pixels in a row: each new pixel covers 1.5 old ones: (0 x 1 + 90 x 0.5) / 1.5 = 30, (90 x 0.5 + 255 x 1) / 1.5 = 200
            var row = new[] { new Color32(0, 0, 0, 255), new Color32(90, 90, 90, 255), new Color32(255, 255, 255, 255) };
            Color32[] two = GifFromFrames.Resize(row, 3, 1, 2, 1);
            Assert.AreEqual(30, two[0].r);
            Assert.AreEqual(200, two[1].r);
        }

        [Test]
        public void GifFromFrames_BuildsAGifFromAFolderOfPngs_SortedByName()
        {
            string folder = Path.Combine(Path.GetTempPath(), "kit_gif_frames_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                // three 8 x 4 pictures: black, white, violet. Written in another order than their names.
                var colours = new[] { Black, White, Violet };
                foreach (int i in new[] { 2, 0, 1 })
                {
                    var texture = new Texture2D(8, 4, TextureFormat.RGBA32, false);
                    var pixels = new Color32[32];
                    for (int p = 0; p < 32; p++) pixels[p] = colours[i];
                    texture.SetPixels32(pixels);
                    File.WriteAllBytes(Path.Combine(folder, $"frame_{i:0000}.png"), texture.EncodeToPNG());
                    Object.DestroyImmediate(texture);
                }
                int count = GifFromFrames.Build(folder, path, delayCentiseconds: 8, width: 4, holdCentiseconds: 40);
                Assert.AreEqual(3, count);
                TinyGifReader gif = TinyGifReader.Read(path);
                Assert.AreEqual(4, gif.width);
                Assert.AreEqual(2, gif.height, "the height follows the width");
                CollectionAssert.AreEqual(new[] { 48, 8, 48 }, gif.delays, "the first and the last frame are held longer");
                Assert.AreEqual(Black, gif.frames[0][0]);
                Assert.AreEqual(White, gif.frames[1][0]);
                Assert.AreEqual(Violet, gif.frames[2][0]);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }

    /// <summary>
    /// A minimal GIF reader for the tests: global palette, graphic control (delay, transparency, "leave on screen"),
    /// image rectangles and LZW. Frames come back as complete pictures in Unity's order (bottom row first).
    /// </summary>
    public class TinyGifReader
    {
        public int width, height;
        public readonly List<Color32[]> frames = new List<Color32[]>();
        public readonly List<int> delays = new List<int>();
        public readonly List<RectInt> rects = new List<RectInt>();

        public static TinyGifReader Read(string path)
        {
            byte[] d = File.ReadAllBytes(path);
            var gif = new TinyGifReader { width = d[6] | (d[7] << 8), height = d[8] | (d[9] << 8) };
            Assert.AreEqual("GIF89a", System.Text.Encoding.ASCII.GetString(d, 0, 6));
            int paletteSize = 1 << ((d[10] & 7) + 1);
            var palette = new Color32[paletteSize];
            int p = 13;
            for (int i = 0; i < paletteSize; i++, p += 3) palette[i] = new Color32(d[p], d[p + 1], d[p + 2], 255);

            var canvas = new Color32[gif.width * gif.height]; // top row first while reading
            int delay = 0, transparent = -1;
            while (true)
            {
                byte block = d[p++];
                if (block == 0x3B) break;
                if (block == 0x21)
                {
                    byte label = d[p++];
                    if (label == 0xF9)
                    {
                        Assert.AreEqual(4, d[p]);
                        Assert.AreEqual(1, (d[p + 1] >> 2) & 7, "disposal method 1: leave the frame on screen");
                        transparent = (d[p + 1] & 1) != 0 ? d[p + 4] : -1;
                        delay = d[p + 2] | (d[p + 3] << 8);
                    }
                    while (d[p] != 0) p += d[p] + 1; // skip the sub-blocks
                    p++;
                    continue;
                }
                Assert.AreEqual(0x2C, block, "image descriptor");
                var rect = new RectInt(d[p] | (d[p + 1] << 8), d[p + 2] | (d[p + 3] << 8), d[p + 4] | (d[p + 5] << 8), d[p + 6] | (d[p + 7] << 8));
                Assert.AreEqual(0, d[p + 8], "no local palette, not interlaced");
                p += 9;
                int minCodeSize = d[p++];
                var packed = new List<byte>();
                while (d[p] != 0) { for (int i = 0; i < d[p]; i++) packed.Add(d[p + 1 + i]); p += d[p] + 1; }
                p++;
                byte[] indices = LzwExpand(packed, minCodeSize, rect.width * rect.height);
                for (int y = 0; y < rect.height; y++)
                    for (int x = 0; x < rect.width; x++)
                    {
                        int index = indices[y * rect.width + x];
                        if (index != transparent) canvas[(rect.y + y) * gif.width + rect.x + x] = palette[index];
                    }
                var frame = new Color32[canvas.Length];
                for (int y = 0; y < gif.height; y++) System.Array.Copy(canvas, y * gif.width, frame, (gif.height - 1 - y) * gif.width, gif.width);
                gif.frames.Add(frame);
                gif.delays.Add(delay);
                gif.rects.Add(rect);
            }
            return gif;
        }

        static byte[] LzwExpand(List<byte> packed, int minCodeSize, int pixelCount)
        {
            int clear = 1 << minCodeSize, end = clear + 1;
            var prefix = new int[4096];
            var suffix = new byte[4096];
            var stack = new byte[4097];
            var output = new byte[pixelCount];
            int outCount = 0, codeSize = minCodeSize + 1, next = end + 1, previous = -1;
            int bits = 0, bitCount = 0, position = 0;
            byte first = 0;
            while (true)
            {
                while (bitCount < codeSize) { bits |= packed[position++] << bitCount; bitCount += 8; }
                int code = bits & ((1 << codeSize) - 1);
                bits >>= codeSize;
                bitCount -= codeSize;

                if (code == clear) { codeSize = minCodeSize + 1; next = end + 1; previous = -1; continue; }
                if (code == end) break;

                int top = 0, c = code;
                if (previous == -1) { Assert.Less(code, clear, "a single colour follows a clear code"); }
                else if (code >= next) { Assert.AreEqual(next, code, "a code can be at most one ahead of the table"); stack[top++] = first; c = previous; }
                while (c >= clear) { stack[top++] = suffix[c]; c = prefix[c]; }
                first = (byte)c;
                stack[top++] = first;
                while (top > 0) output[outCount++] = stack[--top];

                if (previous != -1 && next < 4096)
                {
                    prefix[next] = previous;
                    suffix[next] = first;
                    next++;
                    if (next == 1 << codeSize && codeSize < 12) codeSize++;
                }
                previous = code;
            }
            Assert.AreEqual(pixelCount, outCount, "the LZW data holds exactly the pixels of the rectangle");
            return output;
        }
    }
}
