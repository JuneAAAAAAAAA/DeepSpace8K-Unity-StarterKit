// Deep Space 8K Unity Starter Kit — make a GIF from a folder of PNG pictures
//
// WHAT IT DOES
//   Reads all *.png files of a folder (sorted by file name: frame_0001.png, frame_0002.png …), scales them to
//   the wanted width and writes them as one looping GIF with GifEncoder. Used for the quick-start clip, which is
//   recorded from the real Unity Editor as single pictures.
//
// MENU          Deep Space Kit > Maintainers > GIF From PNG Folder…
// COMMAND LINE  Unity.exe -batchmode -quit -projectPath <kit> -logFile <log>
//                 -executeMethod DeepSpaceKit.EditorTools.GifFromFrames.BuildFromCommandLine
//                 -gifFrames <folder with PNGs> -gifOut <file.gif> -gifDelay <1/100 s per frame> -gifWidth <pixels>
//               optional: -gifHold <1/100 s>  extra time on the first and the last frame (a calm loop)
//                         -gifColours <2…255>  fewer colours = smaller file (default 255)
//                         -gifIgnore <0…255>   ignore colour changes up to this size = smaller file (default 0; try 8)
//               -gifDelay 8 = 12.5 pictures per second. -gifWidth 0 (or left out) = keep the size of the PNGs.
//               The height follows from the width, so the picture keeps its shape.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeepSpaceKit.EditorTools
{
    public static class GifFromFrames
    {
        /// <summary>Entry point for the command line (see the top of this file). Ends Unity with exit code 1 if it fails.</summary>
        public static void BuildFromCommandLine()
        {
            try
            {
                string folder = Argument("-gifFrames"), output = Argument("-gifOut");
                if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(output))
                    throw new ArgumentException("needs -gifFrames <folder> and -gifOut <file.gif>");
                int delay = int.TryParse(Argument("-gifDelay"), out int d) ? d : 8;
                int width = int.TryParse(Argument("-gifWidth"), out int w) ? w : 0;
                int hold = int.TryParse(Argument("-gifHold"), out int h) ? h : 0;
                int colours = int.TryParse(Argument("-gifColours"), out int c) ? c : 255;
                int ignore = int.TryParse(Argument("-gifIgnore"), out int g) ? g : 0;
                Build(folder, output, delay, width, hold, colours, ignore);
            }
            catch (Exception e)
            {
                Debug.LogError("[DeepSpaceKit] GifFromFrames failed: " + e.Message);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Deep Space Kit/Maintainers/GIF From PNG Folder…", priority = 210)]
        static void BuildFromMenu()
        {
            string folder = EditorUtility.OpenFolderPanel("Folder with PNG frames", "", "");
            if (string.IsNullOrEmpty(folder)) return;
            string output = EditorUtility.SaveFilePanel("Save GIF", folder, "recording", "gif");
            if (string.IsNullOrEmpty(output)) return;
            Build(folder, output, delayCentiseconds: 8, width: 480, holdCentiseconds: 0);
            EditorUtility.RevealInFinder(output);
        }

        /// <summary>
        /// Builds the GIF. <paramref name="delayCentiseconds"/>: time per frame in 1/100 s. <paramref name="width"/>: width of the
        /// GIF in pixels (0 = as the PNGs). <paramref name="holdCentiseconds"/>: extra time for the first and the last frame.
        /// maxColours and ignoreChangesUpTo: see GifEncoder.Write (smaller files).
        /// Returns the number of frames.
        /// </summary>
        public static int Build(string folder, string outputPath, int delayCentiseconds, int width, int holdCentiseconds = 0,
            int maxColours = 255, int ignoreChangesUpTo = 0)
        {
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("folder not found: " + folder);
            string[] files = Directory.GetFiles(folder, "*.png");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            if (files.Length == 0) throw new FileNotFoundException("no *.png files in " + folder);

            var frames = new List<Color32[]>();
            var delays = new List<int>();
            int gifWidth = 0, gifHeight = 0, sourceWidth = 0, sourceHeight = 0;
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            foreach (string file in files)
            {
                if (!picture.LoadImage(File.ReadAllBytes(file))) throw new InvalidDataException("cannot read " + file);
                if (frames.Count == 0)
                {
                    sourceWidth = picture.width;
                    sourceHeight = picture.height;
                    gifWidth = width > 0 ? width : sourceWidth;
                    gifHeight = Mathf.Max(1, Mathf.RoundToInt(sourceHeight * (gifWidth / (float)sourceWidth)));
                }
                else if (picture.width != sourceWidth || picture.height != sourceHeight)
                {
                    throw new InvalidDataException($"{Path.GetFileName(file)} is {picture.width} x {picture.height}, the first picture is {sourceWidth} x {sourceHeight}: all frames must have the same size");
                }
                frames.Add(Resize(picture.GetPixels32(), sourceWidth, sourceHeight, gifWidth, gifHeight));
                delays.Add(delayCentiseconds);
            }
            UnityEngine.Object.DestroyImmediate(picture);
            delays[0] += holdCentiseconds;
            delays[delays.Count - 1] += holdCentiseconds;

            string outputFolder = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.IsNullOrEmpty(outputFolder)) Directory.CreateDirectory(outputFolder);
            GifEncoder.Write(outputPath, frames, gifWidth, gifHeight, delays, maxColours, ignoreChangesUpTo);
            Debug.Log($"[DeepSpaceKit] GIF written: {outputPath}  ({frames.Count} frames, {gifWidth} x {gifHeight} px, {new FileInfo(outputPath).Length / 1024} KB)");
            return frames.Count;
        }

        /// <summary>
        /// Scales a picture to a new size. Every new pixel is the average of the area of old pixels that it covers
        /// ("area averaging"), first along the rows, then along the columns. That keeps thin lines and small
        /// text smooth when a picture is made smaller. (Made bigger, the pixels simply become blocks.)
        /// Pixels are in rows of <paramref name="width"/>; the row order does not matter.
        /// </summary>
        public static Color32[] Resize(Color32[] source, int width, int height, int newWidth, int newHeight)
        {
            if (width == newWidth && height == newHeight) return (Color32[])source.Clone();

            // rows: width -> newWidth  (three numbers per pixel: red, green, blue)
            var wide = new float[newWidth * height * 3];
            Coverage(width, newWidth, out int[] firstX, out float[][] weightX);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < newWidth; x++)
                {
                    float r = 0f, g = 0f, b = 0f;
                    float[] weights = weightX[x];
                    for (int k = 0; k < weights.Length; k++)
                    {
                        Color32 c = source[y * width + firstX[x] + k];
                        r += c.r * weights[k]; g += c.g * weights[k]; b += c.b * weights[k];
                    }
                    int o = (y * newWidth + x) * 3;
                    wide[o] = r; wide[o + 1] = g; wide[o + 2] = b;
                }
            }

            // columns: height -> newHeight
            var result = new Color32[newWidth * newHeight];
            Coverage(height, newHeight, out int[] firstY, out float[][] weightY);
            for (int y = 0; y < newHeight; y++)
            {
                float[] weights = weightY[y];
                for (int x = 0; x < newWidth; x++)
                {
                    float r = 0f, g = 0f, b = 0f;
                    for (int k = 0; k < weights.Length; k++)
                    {
                        int o = ((firstY[y] + k) * newWidth + x) * 3;
                        r += wide[o] * weights[k]; g += wide[o + 1] * weights[k]; b += wide[o + 2] * weights[k];
                    }
                    result[y * newWidth + x] = new Color32((byte)Mathf.Clamp(r + 0.5f, 0f, 255f), (byte)Mathf.Clamp(g + 0.5f, 0f, 255f), (byte)Mathf.Clamp(b + 0.5f, 0f, 255f), 255);
                }
            }
            return result;
        }

        /// <summary>
        /// For one direction: which old pixels does each new pixel cover, and how much of each (the weights of
        /// one new pixel add up to 1). New pixel i covers the old positions from i x size / newSize to (i + 1) x size / newSize.
        /// </summary>
        static void Coverage(int size, int newSize, out int[] first, out float[][] weights)
        {
            first = new int[newSize];
            weights = new float[newSize][];
            double scale = size / (double)newSize;
            for (int i = 0; i < newSize; i++)
            {
                double from = i * scale, to = (i + 1) * scale;
                int a = (int)Math.Floor(from), b = Math.Min(size, (int)Math.Ceiling(to - 1e-9));
                if (b <= a) b = a + 1;
                first[i] = a;
                weights[i] = new float[b - a];
                for (int k = a; k < b; k++)
                    weights[i][k - a] = (float)((Math.Min(to, k + 1) - Math.Max(from, k)) / (to - from));
            }
        }

        /// <summary>The word that follows <paramref name="name"/> on Unity's command line, or null.</summary>
        static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
