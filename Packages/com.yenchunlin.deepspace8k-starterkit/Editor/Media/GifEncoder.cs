// Deep Space 8K Unity Starter Kit — a small animated GIF writer
//
// WHAT IT DOES
//   Turns a list of pictures (frames) into one looping animated GIF file. The kit uses it for the short clips in
//   the README and the example guide (docs/media/*.gif). You can use it to record a GIF of your own piece:
//
//       GifEncoder.Write("my_piece.gif", frames, width, height, delayCentiseconds: 8);
//
//   frames            one Color32[] per frame, each width x height pixels, in Unity's order: the first pixel is
//                     the BOTTOM-left corner, rows go upwards (this is what Texture2D.GetPixels32() returns)
//   delayCentiseconds how long each frame is shown, in 1/100 s. 8 = 12.5 pictures per second. 10 = 10 per second.
//
// WHY WRITE OUR OWN
//   Unity has no GIF writer, and the kit must work without extra tools or packages. The GIF format is from 1989
//   and simple enough to write in one readable file.
//
// HOW A GIF WORKS (and how this file keeps it small)
//   1. PALETTE     A GIF picture can only use 256 colours. We choose ONE palette for the whole animation by
//                  looking at the colours of all frames ("median cut", see BuildPalette). The kit's pictures are
//                  mostly black, white and grey plus a few person colours, so 255 colours are plenty.
//                  Colour number 0 is kept free and means "transparent = keep what was there before".
//   2. NO DITHER   Every pixel simply gets the nearest palette colour. (Dithering = mixing dots of two colours.
//                  It would make flat dark areas flicker from frame to frame and the file much bigger.)
//   3. DIFFERENCE  Only the first frame is stored completely. Every later frame stores just the smallest
//                  rectangle that contains all changed pixels; inside it, unchanged pixels are "transparent".
//                  (Optional, for busy pictures: also treat pixels that changed only a tiny bit as unchanged.)
//   4. LZW         The colour numbers of each frame are packed with the LZW method, the compression that the
//                  GIF format prescribes (see LzwCompress).
//
// FILE LAYOUT (GIF89a)
//   "GIF89a" | screen size + palette | NETSCAPE2.0 block ("loop forever") |
//   per frame: graphic control (delay, transparent colour) + image descriptor (rectangle) + LZW data | ";"

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DeepSpaceKit.EditorTools
{
    public static class GifEncoder
    {
        /// <summary>Colour number 0 of the palette is reserved: "transparent", i.e. keep the pixel of the frame before.</summary>
        const byte TransparentIndex = 0;
        /// <summary>A GIF palette holds 256 colours; one is the transparent one, so 255 are left for the picture.</summary>
        const int MaxPictureColours = 255;

        /// <summary>
        /// Writes a looping animated GIF in which every frame is shown for the same time.
        /// <paramref name="frames"/>: one Color32[] of width x height pixels per frame, bottom row first (Unity's order).
        /// <paramref name="delayCentiseconds"/>: time per frame in 1/100 s (browsers show at most 50 frames per second, so use 2 or more).
        /// </summary>
        public static void Write(string path, List<Color32[]> frames, int width, int height, int delayCentiseconds)
        {
            var delays = new List<int>();
            for (int i = 0; i < frames.Count; i++) delays.Add(delayCentiseconds);
            Write(path, frames, width, height, delays);
        }

        /// <summary>
        /// The same, with its own time for every frame (1/100 s). Useful for a calm loop: give the first and the
        /// last frame a longer time, e.g. 80 = hold for 0.8 s.
        /// Two optional ways to make the file smaller (both lose a little quality):
        /// <paramref name="maxColours"/> (2 … 255): use fewer colours. 255 = best quality.
        /// <paramref name="ignoreChangesUpTo"/> (0 … 255): a pixel is only redrawn when its colour differs from what
        /// is on screen by more than this in red, green or blue. 0 = every change is stored. 8 to 16 makes pictures
        /// that shimmer all over (thousands of faint moving points, soft light) several times smaller.
        /// </summary>
        public static void Write(string path, List<Color32[]> frames, int width, int height, List<int> delaysCentiseconds,
            int maxColours = MaxPictureColours, int ignoreChangesUpTo = 0)
        {
            if (frames == null || frames.Count == 0) throw new ArgumentException("GifEncoder: there are no frames.");
            if (width < 1 || height < 1 || width > 65535 || height > 65535) throw new ArgumentException("GifEncoder: width and height must be 1 … 65535 pixels.");
            if (delaysCentiseconds == null || delaysCentiseconds.Count != frames.Count) throw new ArgumentException("GifEncoder: one delay per frame is needed.");
            foreach (Color32[] f in frames)
                if (f == null || f.Length != width * height) throw new ArgumentException("GifEncoder: every frame must have width x height pixels.");

            Color32[] palette = BuildPalette(frames, Mathf.Clamp(maxColours, 2, MaxPictureColours));
            var nearest = new Dictionary<int, byte>(); // colour (as 0xRRGGBB) -> palette number; filled while we go

            using (var file = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var w = new BinaryWriter(file))
            {
                WriteHeader(w, width, height, palette);

                // "canvas" = the colour numbers a viewer has on screen after the frames written so far
                byte[] canvas = null;
                byte background = 0; // the colour number of the background (found in the first frame)
                for (int i = 0; i < frames.Count; i++)
                {
                    byte[] indices = ToPaletteIndices(frames[i], width, height, palette, nearest);
                    int delay = Mathf.Clamp(delaysCentiseconds[i], 0, 65535);
                    if (canvas == null)
                    {
                        WriteFrame(w, indices, width, new RectInt(0, 0, width, height), delay, hasTransparency: false);
                        background = MostFrequent(indices);
                    }
                    else
                    {
                        if (ignoreChangesUpTo > 0) KeepNearlyEqualPixels(indices, canvas, palette, ignoreChangesUpTo, background);
                        WriteChangedPart(w, indices, canvas, width, height, delay);
                    }
                    canvas = indices;
                }

                w.Write((byte)0x3B); // trailer ";" = end of the GIF
            }
        }

        // ---------------------------------------------------------------- 1. palette

        /// <summary>A group of similar colours during the median cut: a part of the sorted colour list.</summary>
        struct ColourBox
        {
            public int start, count;   // which entries of the colour list belong to this box
            public int longestChannel; // 0 = red, 1 = green, 2 = blue: the channel in which the box is widest
            public int range;          // how wide it is in that channel (0 … 255). 0 = one single colour
            public long pixels;        // how many pixels of the frames have a colour of this box
        }

        /// <summary>
        /// Chooses the colours of the GIF ("median cut"):
        ///   1. count how often every colour appears in the frames (a sample of the pixels is enough);
        ///   2. put all colours in one box; again and again choose a box and cut it in two halves with the same
        ///      number of pixels, until there are <paramref name="maxColours"/> boxes;
        ///   3. each box becomes one palette colour: the average of its colours.
        /// Cutting the WIDEST box first separates colours that look different (the person colours, even if they fill
        /// only a few pixels) before palette entries are spent on the many nearly equal greys of smooth edges.
        /// Returns 256 colours; number 0 is the unused "transparent" entry.
        /// </summary>
        static Color32[] BuildPalette(List<Color32[]> frames, int maxColours)
        {
            // 1. histogram. Looking at about 4 million pixels is enough, so long recordings skip some pixels.
            long totalPixels = (long)frames.Count * frames[0].Length;
            int step = (int)Math.Max(1, totalPixels / 4000000);
            if (step > 1 && step % 2 == 0) step++; // an odd step does not walk along the columns of the picture
            var histogram = new Dictionary<int, int>();
            foreach (Color32[] frame in frames)
            {
                for (int i = 0; i < frame.Length; i += step)
                {
                    int key = Key(frame[i]);
                    histogram.TryGetValue(key, out int n);
                    histogram[key] = n + 1;
                }
            }
            var colours = new int[histogram.Count];
            var counts = new int[histogram.Count];
            int c = 0;
            foreach (KeyValuePair<int, int> entry in histogram) { colours[c] = entry.Key; counts[c] = entry.Value; c++; }

            // 2. cut boxes
            var boxes = new List<ColourBox> { Measure(colours, counts, 0, colours.Length) };
            while (boxes.Count < maxColours)
            {
                int chosen = 0; // the widest box
                for (int b = 1; b < boxes.Count; b++) if (boxes[b].range > boxes[chosen].range) chosen = b;
                ColourBox box = boxes[chosen];
                if (box.range == 0) break; // every box holds one single colour: the picture needs fewer colours than allowed

                // sort the box along its longest channel, then cut where half of its pixels are on each side
                int shift = 16 - 8 * box.longestChannel;
                Array.Sort(colours, counts, box.start, box.count, Comparer<int>.Create((a, b) => ((a >> shift) & 255).CompareTo((b >> shift) & 255)));
                long half = 0;
                int cut = box.start;
                while (cut < box.start + box.count - 1 && half + counts[cut] <= box.pixels / 2) half += counts[cut++];
                if (cut == box.start) cut++; // both halves must hold at least one colour
                boxes[chosen] = Measure(colours, counts, box.start, cut - box.start);
                boxes.Add(Measure(colours, counts, cut, box.start + box.count - cut));
            }

            // 3. one palette colour per box: the average, weighted by how often each colour appears
            var palette = new Color32[256];
            for (int i = 0; i < 256; i++) palette[i] = new Color32(0, 0, 0, 255);
            for (int b = 0; b < boxes.Count; b++)
            {
                long r = 0, g = 0, bl = 0, n = 0;
                for (int i = boxes[b].start; i < boxes[b].start + boxes[b].count; i++)
                {
                    r += (long)((colours[i] >> 16) & 255) * counts[i];
                    g += (long)((colours[i] >> 8) & 255) * counts[i];
                    bl += (long)(colours[i] & 255) * counts[i];
                    n += counts[i];
                }
                n = Math.Max(1, n);
                palette[b + 1] = new Color32((byte)((r + n / 2) / n), (byte)((g + n / 2) / n), (byte)((bl + n / 2) / n), 255);
            }
            // Unused entries repeat the last colour, so a picture with few colours has no stray black entries.
            for (int i = boxes.Count + 1; i < 256; i++) palette[i] = palette[boxes.Count];
            return palette;
        }

        /// <summary>Finds the widest colour channel of a part of the colour list, and counts its pixels.</summary>
        static ColourBox Measure(int[] colours, int[] counts, int start, int count)
        {
            var box = new ColourBox { start = start, count = count };
            for (int i = start; i < start + count; i++) box.pixels += counts[i];
            for (int channel = 0; channel < 3; channel++)
            {
                int shift = 16 - 8 * channel, min = 255, max = 0;
                for (int i = start; i < start + count; i++)
                {
                    int v = (colours[i] >> shift) & 255;
                    if (v < min) min = v;
                    if (v > max) max = v;
                }
                if (max - min > box.range) { box.range = max - min; box.longestChannel = channel; }
            }
            return box;
        }


        /// <summary>A colour as one number 0xRRGGBB (transparency is ignored: a GIF frame is opaque).</summary>
        static int Key(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;

        // ---------------------------------------------------------------- 2. pixels -> palette numbers

        /// <summary>
        /// Replaces every pixel by the number of the nearest palette colour (1 … 255) and turns the picture
        /// upside down: Unity's first row is the bottom one, a GIF's first row is the top one.
        /// </summary>
        static byte[] ToPaletteIndices(Color32[] frame, int width, int height, Color32[] palette, Dictionary<int, byte> nearest)
        {
            var indices = new byte[frame.Length];
            for (int y = 0; y < height; y++)
            {
                int from = (height - 1 - y) * width, to = y * width;
                for (int x = 0; x < width; x++)
                {
                    int key = Key(frame[from + x]);
                    if (!nearest.TryGetValue(key, out byte index))
                    {
                        index = NearestPaletteIndex(frame[from + x], palette);
                        nearest[key] = index;
                    }
                    indices[to + x] = index;
                }
            }
            return indices;
        }

        /// <summary>The palette colour with the smallest distance in red, green and blue. Number 0 (transparent) is never chosen.</summary>
        static byte NearestPaletteIndex(Color32 c, Color32[] palette)
        {
            int best = 1, bestDistance = int.MaxValue;
            for (int i = 1; i < palette.Length; i++)
            {
                int dr = c.r - palette[i].r, dg = c.g - palette[i].g, db = c.b - palette[i].b;
                int distance = dr * dr + dg * dg + db * db;
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            return (byte)best;
        }

        // ---------------------------------------------------------------- 3. only the changed part of a frame

        /// <summary>
        /// The optional saving "ignore small changes": where the new colour is nearly the colour that is already on
        /// screen (no channel differs by more than <paramref name="tolerance"/>), the pixel keeps the old colour number
        /// and so counts as unchanged. It is compared with what is ON SCREEN, not with the frame before, so many
        /// small steps in one direction are still drawn as soon as they add up to more than the tolerance.
        /// One exception: a pixel that returns to the background colour is always redrawn. Otherwise the last faint
        /// rest of everything that fades out would stay, and these leftovers would pile up during the clip.
        /// </summary>
        static void KeepNearlyEqualPixels(byte[] indices, byte[] onScreen, Color32[] palette, int tolerance, byte background)
        {
            for (int i = 0; i < indices.Length; i++)
            {
                if (indices[i] == onScreen[i] || indices[i] == background) continue;
                Color32 a = palette[indices[i]], b = palette[onScreen[i]];
                if (Math.Abs(a.r - b.r) <= tolerance && Math.Abs(a.g - b.g) <= tolerance && Math.Abs(a.b - b.b) <= tolerance)
                    indices[i] = onScreen[i];
            }
        }

        /// <summary>The colour number that fills most of a frame: the background.</summary>
        static byte MostFrequent(byte[] indices)
        {
            var counts = new int[256];
            foreach (byte index in indices) counts[index]++;
            int best = 0;
            for (int i = 1; i < 256; i++) if (counts[i] > counts[best]) best = i;
            return (byte)best;
        }

        /// <summary>
        /// Writes a frame as the smallest rectangle that holds every pixel that differs from the frame before.
        /// Inside the rectangle, pixels that did not change are written as "transparent" (long runs of one
        /// number compress very well). If nothing changed, a 1 x 1 transparent frame keeps the timing.
        /// </summary>
        static void WriteChangedPart(BinaryWriter w, byte[] indices, byte[] before, int width, int height, int delay)
        {
            int minX = width, minY = height, maxX = -1, maxY = -1;
            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                for (int x = 0; x < width; x++)
                {
                    if (indices[row + x] == before[row + x]) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxX < 0)
            {
                WriteFrame(w, new[] { TransparentIndex }, 1, new RectInt(0, 0, 1, 1), delay, hasTransparency: true);
                return;
            }

            var rect = new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
            var part = new byte[rect.width * rect.height];
            for (int y = 0; y < rect.height; y++)
            {
                int from = (rect.y + y) * width + rect.x, to = y * rect.width;
                for (int x = 0; x < rect.width; x++)
                    part[to + x] = indices[from + x] == before[from + x] ? TransparentIndex : indices[from + x];
            }
            WriteFrame(w, part, rect.width, rect, delay, hasTransparency: true);
        }

        // ---------------------------------------------------------------- file blocks

        static void WriteHeader(BinaryWriter w, int width, int height, Color32[] palette)
        {
            w.Write(new[] { (byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a' });
            // logical screen descriptor
            w.Write((ushort)width);   // BinaryWriter writes numbers "little-endian" (low byte first), as GIF wants
            w.Write((ushort)height);
            w.Write((byte)0xF7);      // 1 111 0 111: there is a global palette, 8 bits per channel, 2^(7+1) = 256 entries
            w.Write((byte)0);         // background colour number (not used)
            w.Write((byte)0);         // pixel aspect ratio: not given (square pixels)
            foreach (Color32 c in palette) { w.Write(c.r); w.Write(c.g); w.Write(c.b); }

            // application extension "NETSCAPE2.0": repeat the animation. 0 = for ever.
            w.Write(new byte[] { 0x21, 0xFF, 11 });
            w.Write(System.Text.Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            w.Write(new byte[] { 3, 1, 0, 0, 0 }); // block of 3 bytes: 1, loop count (2 bytes) = 0; then the block end 0
        }

        /// <summary>
        /// Writes one frame: <paramref name="indices"/> are the colour numbers of the rectangle <paramref name="rect"/>
        /// (x, y from the top-left corner of the picture), row by row from the top, <paramref name="stride"/> numbers per row.
        /// </summary>
        static void WriteFrame(BinaryWriter w, byte[] indices, int stride, RectInt rect, int delay, bool hasTransparency)
        {
            // graphic control extension: timing and transparency of the image that follows
            w.Write(new byte[] { 0x21, 0xF9, 4 });
            // 000 001 0 t: "disposal method 1" = leave this frame on screen and draw the next one over it; t = uses transparency
            w.Write((byte)(0x04 | (hasTransparency ? 1 : 0)));
            w.Write((ushort)delay);          // 1/100 s
            w.Write(TransparentIndex);
            w.Write((byte)0);                // block end

            // image descriptor: where this frame's rectangle is
            w.Write((byte)0x2C);
            w.Write((ushort)rect.x);
            w.Write((ushort)rect.y);
            w.Write((ushort)rect.width);
            w.Write((ushort)rect.height);
            w.Write((byte)0);                // no palette of its own, not interlaced

            // picture data: LZW with 8-bit colour numbers, cut into blocks of at most 255 bytes
            const int minCodeSize = 8;
            w.Write((byte)minCodeSize);
            byte[] packed = LzwCompress(indices, minCodeSize);
            for (int offset = 0; offset < packed.Length; offset += 255)
            {
                int length = Math.Min(255, packed.Length - offset);
                w.Write((byte)length);
                w.Write(packed, offset, length);
            }
            w.Write((byte)0);                // block end
        }

        // ---------------------------------------------------------------- 4. LZW compression

        /// <summary>
        /// LZW as used by GIF. The idea: keep a table of pixel sequences that were already seen and write one
        /// "code" (a number) for the longest known sequence instead of its pixels.
        ///   codes 0 … 255   the single colour numbers
        ///   code 256        "clear": forget the table (written first, and whenever the table is full)
        ///   code 257        "end of the data"
        ///   codes 258 …     sequences learnt while packing: every new one is a known sequence + one more pixel
        /// Codes are written with 9 bits at first; whenever the table outgrows the current width, one bit more,
        /// up to 12 bits (4096 codes). Then the table is cleared and learning starts again.
        /// Bits are packed into bytes from the lowest bit upwards.
        /// </summary>
        static byte[] LzwCompress(byte[] indices, int minCodeSize)
        {
            int clearCode = 1 << minCodeSize, endCode = clearCode + 1;
            const int maxCodes = 4096;

            var output = new List<byte>(indices.Length / 4 + 16);
            int bitBuffer = 0, bitCount = 0; // bits waiting to be written as whole bytes

            void WriteCode(int code, int size)
            {
                bitBuffer |= code << bitCount;
                bitCount += size;
                while (bitCount >= 8)
                {
                    output.Add((byte)(bitBuffer & 255));
                    bitBuffer >>= 8;
                    bitCount -= 8;
                }
            }

            // table: (code of a known sequence, next pixel) -> code of the longer sequence
            var table = new Dictionary<int, int>();
            int codeSize = minCodeSize + 1, nextCode = endCode + 1;
            WriteCode(clearCode, codeSize);

            int current = indices[0]; // the code of the sequence read so far
            for (int i = 1; i < indices.Length; i++)
            {
                int pixel = indices[i];
                int key = (current << 8) | pixel;
                if (table.TryGetValue(key, out int longer))
                {
                    current = longer; // still a known sequence: keep reading
                    continue;
                }

                WriteCode(current, codeSize);
                if (nextCode < maxCodes)
                {
                    table[key] = nextCode;
                    // The reader adds its table entry one step later than we do. So the width grows when the code
                    // just added no longer fits into the current number of bits.
                    if (nextCode == 1 << codeSize) codeSize++;
                    nextCode++;
                }
                else
                {
                    WriteCode(clearCode, codeSize); // table full: start again
                    table.Clear();
                    codeSize = minCodeSize + 1;
                    nextCode = endCode + 1;
                }
                current = pixel;
            }
            WriteCode(current, codeSize);
            WriteCode(endCode, codeSize);
            if (bitCount > 0) output.Add((byte)(bitBuffer & 255)); // the last, partly filled byte
            return output.ToArray();
        }
    }
}
