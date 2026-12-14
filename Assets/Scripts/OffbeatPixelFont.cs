using System.Collections.Generic;
using UnityEngine;

// A tiny 5 x 7 pixel font (digits and the letters needed for COMBO, SCORE and the hit grades), drawn into a
// texture so text matches the pixel-art look. Used by the Piano Tiles combo.
public static class OffbeatPixelFont
{
    public const float PixelsPerUnit = 24f;

    private static readonly Dictionary<char, string[]> Glyphs =
        new Dictionary<char, string[]>
    {
        {'0', new[]{".###.","#...#","#..##","#.#.#","##..#","#...#",".###."}},
        {'1', new[]{"..#..",".##..","..#..","..#..","..#..","..#..",".###."}},
        {'2', new[]{".###.","#...#","....#","...#.","..#..",".#...","#####"}},
        {'3', new[]{".###.","#...#","....#","..##.","....#","#...#",".###."}},
        {'4', new[]{"...#.","..##.",".#.#.","#..#.","#####","...#.","...#."}},
        {'5', new[]{"#####","#....","####.","....#","....#","#...#",".###."}},
        {'6', new[]{".###.","#....","#....","####.","#...#","#...#",".###."}},
        {'7', new[]{"#####","....#","...#.","..#..",".#...",".#...",".#..."}},
        {'8', new[]{".###.","#...#","#...#",".###.","#...#","#...#",".###."}},
        {'9', new[]{".###.","#...#","#...#",".####","....#","....#",".###."}},
        {'C', new[]{".###.","#...#","#....","#....","#....","#...#",".###."}},
        {'O', new[]{".###.","#...#","#...#","#...#","#...#","#...#",".###."}},
        {'M', new[]{"#...#","##.##","#.#.#","#.#.#","#...#","#...#","#...#"}},
        {'B', new[]{"####.","#...#","#...#","####.","#...#","#...#","####."}},
        {'A', new[]{".###.","#...#","#...#","#####","#...#","#...#","#...#"}},
        {'D', new[]{"####.","#...#","#...#","#...#","#...#","#...#","####."}},
        {'E', new[]{"#####","#....","#....","####.","#....","#....","#####"}},
        {'F', new[]{"#####","#....","#....","####.","#....","#....","#...."}},
        {'G', new[]{".###.","#...#","#....","#.###","#...#","#...#",".###."}},
        {'I', new[]{".###.","..#..","..#..","..#..","..#..","..#..",".###."}},
        {'L', new[]{"#....","#....","#....","#....","#....","#....","#####"}},
        {'N', new[]{"#...#","##..#","#.#.#","#..##","#...#","#...#","#...#"}},
        {'P', new[]{"####.","#...#","#...#","####.","#....","#....","#...."}},
        {'R', new[]{"####.","#...#","#...#","####.","#.#..","#..#.","#...#"}},
        {'S', new[]{".####","#....","#....",".###.","....#","....#","####."}},
        {'T', new[]{"#####","..#..","..#..","..#..","..#..","..#..","..#.."}},
        {'U', new[]{"#...#","#...#","#...#","#...#","#...#","#...#",".###."}},
        {'X', new[]{"#...#","#...#",".#.#.","..#..",".#.#.","#...#","#...#"}},
    };

    // Draws the text with a 1 pixel drop shadow. `scale` makes each font
    // pixel scale x scale texture pixels, so the text stays chunky.
    // The caller owns (and should destroy) the returned sprite's texture.
    public static Sprite Make(string text, Color32 fill, Color32 shadow, int scale)
    {
        int glyphW = 5, glyphH = 7, gap = 1;
        int cols = text.Length * (glyphW + gap) - gap;
        int shadowPx = Mathf.Max(1, scale / 2);    // shadow offset, in texture pixels
        int w = cols * scale + shadowPx;
        int h = glyphH * scale + shadowPx;

        Color32[] px = new Color32[w * h];

        for (int i = 0; i < px.Length; i++)
            px[i] = new Color32(0, 0, 0, 0);

        for (int pass = 0; pass < 2; pass++)
        {
            // pass 0 = shadow (down and right), pass 1 = the letters
            Color32 colour = pass == 0 ? shadow : fill;
            int off = pass == 0 ? shadowPx : 0;

            for (int c = 0; c < text.Length; c++)
            {
                string[] g;

                if (!Glyphs.TryGetValue(text[c], out g))
                    continue;

                for (int gy = 0; gy < glyphH; gy++)
                {
                    for (int gx = 0; gx < glyphW; gx++)
                    {
                        if (g[gy][gx] != '#')
                            continue;

                        int fx = c * (glyphW + gap) + gx;
                        int fy = gy;

                        for (int sy = 0; sy < scale; sy++)
                        {
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int x = fx * scale + sx + off;
                                int tyTop = fy * scale + sy + off;
                                px[(h - 1 - tyTop) * w + x] = colour;
                            }
                        }
                    }
                }
            }
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();

        return Sprite.Create(
            tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
    }
}
