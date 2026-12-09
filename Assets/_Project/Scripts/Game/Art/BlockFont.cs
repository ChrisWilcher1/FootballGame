using System.Collections.Generic;
using UnityEngine;

namespace FootballGame.Game.Art
{
    /// <summary>
    /// A bold 5x7 block alphabet sampled with antialiasing, for logos, end zone lettering and helmet art where
    /// no font texture is available (pixels are painted straight into procedural textures).
    /// </summary>
    public static class BlockFont
    {
        static readonly Dictionary<char, string[]> G = new Dictionary<char, string[]>
        {
            ['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            ['B'] = new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." },
            ['C'] = new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" },
            ['D'] = new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." },
            ['E'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" },
            ['F'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." },
            ['G'] = new[] { ".####", "#....", "#....", "#.###", "#...#", "#...#", ".####" },
            ['H'] = new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            ['I'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####" },
            ['J'] = new[] { "..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##.." },
            ['K'] = new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" },
            ['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
            ['M'] = new[] { "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" },
            ['N'] = new[] { "#...#", "##..#", "##..#", "#.#.#", "#..##", "#..##", "#...#" },
            ['O'] = new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
            ['P'] = new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." },
            ['Q'] = new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" },
            ['R'] = new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
            ['S'] = new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." },
            ['T'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." },
            ['U'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
            ['V'] = new[] { "#...#", "#...#", "#...#", "#...#", ".#.#.", ".#.#.", "..#.." },
            ['W'] = new[] { "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#" },
            ['X'] = new[] { "#...#", ".#.#.", ".#.#.", "..#..", ".#.#.", ".#.#.", "#...#" },
            ['Y'] = new[] { "#...#", ".#.#.", ".#.#.", "..#..", "..#..", "..#..", "..#.." },
            ['Z'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" },
            ['0'] = new[] { ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###." },
            ['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
            ['2'] = new[] { ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####" },
            ['3'] = new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." },
            ['4'] = new[] { "#...#", "#...#", "#...#", "#####", "....#", "....#", "....#" },
            ['5'] = new[] { "#####", "#....", "#....", "####.", "....#", "....#", "####." },
            ['6'] = new[] { ".###.", "#....", "#....", "####.", "#...#", "#...#", ".###." },
            ['7'] = new[] { "#####", "....#", "...#.", "..#..", "..#..", "..#..", "..#.." },
            ['8'] = new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." },
            ['9'] = new[] { ".###.", "#...#", "#...#", ".####", "....#", "....#", ".###." },
            ['-'] = new[] { ".....", ".....", ".....", "#####", ".....", ".....", "....." },
            ['\''] = new[] { "..#..", "..#..", ".....", ".....", ".....", ".....", "....." },
            ['.'] = new[] { ".....", ".....", ".....", ".....", ".....", ".##..", ".##.." },
            [' '] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." },
        };

        /// <summary>Is (u,v) on a lit cell of glyph c? u,v in 0..1 over the 5x7 cell box, v up.</summary>
        public static bool Inside(char c, float u, float v)
        {
            if (u < 0 || u >= 1 || v < 0 || v >= 1) return false;
            if (!G.TryGetValue(char.ToUpperInvariant(c), out var rows)) return false;
            int col = (int)(u * 5f), row = 6 - (int)(v * 7f);
            return rows[row][col] == '#';
        }

        /// <summary>Glyph advance as a fraction of glyph width (letter spacing included).</summary>
        public const float Advance = 1.2f;

        /// <summary>Width/height ratio of a text line: 5 wide per 7 tall plus spacing.</summary>
        public static float Aspect(string text) => text.Length == 0 ? 0 : (text.Length * Advance - (Advance - 1f)) * 5f / 7f;

        /// <summary>Is (u,v) inside the text, laid out across a box u 0..1, v 0..1 (box aspect = Aspect(text))?</summary>
        public static bool TextInside(string text, float u, float v)
        {
            if (u < 0 || u > 1 || v < 0 || v > 1 || text.Length == 0) return false;
            float total = text.Length * Advance - (Advance - 1f);
            float x = u * total;
            int i = (int)(x / Advance);
            if (i >= text.Length) return false;
            float gx = x - i * Advance;
            return gx < 1f && Inside(text[i], gx, v);
        }

        /// <summary>Antialiased coverage of text at (u,v), 3x3 supersampled; du,dv = one pixel in box units.</summary>
        public static float TextCoverage(string text, float u, float v, float du, float dv)
        {
            float hit = 0;
            for (int sy = -1; sy <= 1; sy++)
                for (int sx = -1; sx <= 1; sx++)
                    if (TextInside(text, u + sx * du / 3f, v + sy * dv / 3f)) hit += 1f / 9f;
            return hit;
        }

        /// <summary>Distance-ish test for an outline: true if any point within r (box units) is inside.</summary>
        public static bool NearText(string text, float u, float v, float ru, float rv)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                if (TextInside(text, u + Mathf.Cos(a) * ru, v + Mathf.Sin(a) * rv)) return true;
            }
            return TextInside(text, u, v);
        }
    }
}
