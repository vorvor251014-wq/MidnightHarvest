using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Midnight Harvest brand art: new lobby logo (emblem + wordmark) and the game's display
    /// typeface as a bitmap glyph atlas (+ JSON/CSV mapping).
    ///
    /// Outputs (each PNG written to Assets/Resources/UI/ and Assets/Art/UI/Theme/):
    ///   logo_emblem.png      512x512 transparent emblem only (night sky, moon, fields, barn, tower, wheat)
    ///   logo_wordmark.png    1200x420 transparent: emblem + "MIDNIGHT HARVEST" display wordmark
    ///   logo_text.png        1200x300 transparent: wordmark only (no emblem)
    ///   font_display_atlas.png  640x720 sprite sheet (full-colour outlined glyphs, sliced sprites A-Z a-z 0-9 punct)
    ///   font_display_mono.png   640x720 white glyphs (tintable) same layout/names
    ///   font_display_map.json   glyph -> sprite name / rect / advance (also copied to Assets/Art/UI/Theme/)
    ///   font_display_specimen.png  usage specimen (Screenshots/ too)
    ///   Screenshots/Logo_Lobby_Mockup.png (logo composited over LobbyBackground.jpg)
    /// </summary>
    public static class BrandArtBuilder
    {
        public const string ResDir = "Assets/Resources/UI";
        public const string ArtDir = "Assets/Art/UI/Theme";
        public const int CellW = 64, CellH = 80, Cols = 10, Rows = 9;
        public const int AtlasW = CellW * Cols, AtlasH = CellH * Rows;

        static readonly Color Ink = new Color(0.14f, 0.10f, 0.07f, 1f);
        static readonly Color GoldLight = new Color(0.96f, 0.87f, 0.60f, 1f);
        static readonly Color GoldMid = new Color(0.87f, 0.66f, 0.30f, 1f);
        static readonly Color GoldDeep = new Color(0.62f, 0.42f, 0.17f, 1f);
        static readonly Color Cream = new Color(1f, 0.95f, 0.83f, 1f);
        static readonly Color Navy = new Color(0.055f, 0.075f, 0.15f, 1f);
        static readonly Color Navy2 = new Color(0.11f, 0.15f, 0.26f, 1f);
        static readonly Color Olive = new Color(0.36f, 0.46f, 0.22f, 1f);
        static readonly Color OliveDark = new Color(0.20f, 0.28f, 0.14f, 1f);
        static readonly Color Wood = new Color(0.36f, 0.24f, 0.14f, 1f);
        static readonly Color Straw = new Color(0.88f, 0.72f, 0.34f, 1f);

        static Color A(Color c, float a) { c.a = a; return c; }
        static Color C(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }
        static Color LerpC(Color a, Color b, float t) { return Color.Lerp(a, b, Mathf.Clamp01(t)); }

        // ================================================================== canvas

        private sealed class Canvas
        {
            public readonly int W, H, S;
            public readonly Color[] px;
            public Canvas(int w, int h, int ss = 2)
            {
                W = w; H = h; S = ss; px = new Color[w * h];
            }

            private void Blend(int x, int y, Color c)
            {
                if (x < 0 || y < 0 || x >= W || y >= H || c.a <= 0.0005f) return;
                int i = y * W + x;
                Color d = px[i];
                float a = c.a + d.a * (1f - c.a);
                if (a <= 0.0001f) { px[i] = new Color(0, 0, 0, 0); return; }
                px[i] = new Color((c.r * c.a + d.r * d.a * (1f - c.a)) / a, (c.g * c.a + d.g * d.a * (1f - c.a)) / a, (c.b * c.a + d.b * d.a * (1f - c.a)) / a, a);
            }

            // paint pixels in box [x0,x1) x [y0,y1) using supersampled coverage; shade(fx,fy) returns colour (alpha respected)
            public void PaintBox(float bx0, float by0, float bx1, float by1, System.Func<float, float, bool> inside, System.Func<float, float, Color> shade)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt(bx0)), x1 = Mathf.Min(W, Mathf.CeilToInt(bx1));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(by0)), y1 = Mathf.Min(H, Mathf.CeilToInt(by1));
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        float rr = 0, gg = 0, bb = 0, aa = 0; int hits = 0;
                        for (int sy = 0; sy < S; sy++)
                            for (int sx = 0; sx < S; sx++)
                            {
                                float fx = x + (sx + 0.5f) / S, fy = y + (sy + 0.5f) / S;
                                if (!inside(fx, fy)) continue;
                                Color c = shade(fx, fy);
                                rr += c.r * c.a; gg += c.g * c.a; bb += c.b * c.a; aa += c.a; hits++;
                            }
                        if (hits == 0) continue;
                        float a = aa / hits;
                        if (a <= 0.0005f) continue;
                        Blend(x, y, new Color((rr / hits) / a, (gg / hits) / a, (bb / hits) / a, a));
                    }
            }
            public void PaintBox(float bx0, float by0, float bx1, float by1, System.Func<float, float, bool> inside, Color c)
            { Color cc = c; PaintBox(bx0, by0, bx1, by1, inside, (x, y) => cc); }

            public Texture2D ToTexture()
            {
                var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
                t.SetPixels(px); t.Apply();
                return t;
            }
        }

        static void Disc(Canvas cv, float cx, float cy, float r, Color c) => cv.PaintBox(cx - r - 1, cy - r - 1, cx + r + 1, cy + r + 1, (x, y) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r, c);
        static void DiscShade(Canvas cv, float cx, float cy, float r, System.Func<float, float, Color> shade) => cv.PaintBox(cx - r - 1, cy - r - 1, cx + r + 1, cy + r + 1, (x, y) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r, shade);
        static void Ring(Canvas cv, float cx, float cy, float r0, float r1, Color c) => cv.PaintBox(cx - r1 - 1, cy - r1 - 1, cx + r1 + 1, cy + r1 + 1, (x, y) => { float d = (x - cx) * (x - cx) + (y - cy) * (y - cy); return d >= r0 * r0 && d <= r1 * r1; }, c);
        static void Poly(Canvas cv, float[] pts, Color c)
        {
            float mnx = 1e9f, mny = 1e9f, mxx = -1e9f, mxy = -1e9f;
            for (int i = 0; i < pts.Length; i += 2) { mnx = Mathf.Min(mnx, pts[i]); mxx = Mathf.Max(mxx, pts[i]); mny = Mathf.Min(mny, pts[i + 1]); mxy = Mathf.Max(mxy, pts[i + 1]); }
            cv.PaintBox(mnx - 1, mny - 1, mxx + 1, mxy + 1, (x, y) => InPoly(x, y, pts), c);
        }
        static void PolyShade(Canvas cv, float[] pts, System.Func<float, float, Color> shade)
        {
            float mnx = 1e9f, mny = 1e9f, mxx = -1e9f, mxy = -1e9f;
            for (int i = 0; i < pts.Length; i += 2) { mnx = Mathf.Min(mnx, pts[i]); mxx = Mathf.Max(mxx, pts[i]); mny = Mathf.Min(mny, pts[i + 1]); mxy = Mathf.Max(mxy, pts[i + 1]); }
            cv.PaintBox(mnx - 1, mny - 1, mxx + 1, mxy + 1, (x, y) => InPoly(x, y, pts), shade);
        }
        static bool InPoly(float x, float y, float[] pts)
        {
            bool inside = false; int n = pts.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = pts[i * 2], yi = pts[i * 2 + 1], xj = pts[j * 2], yj = pts[j * 2 + 1];
                if (((yi > y) != (yj > y)) && (x < (xj - xi) * (y - yi) / (yj - yi) + xi)) inside = !inside;
            }
            return inside;
        }
        static void Ellipse(Canvas cv, float cx, float cy, float rx, float ry, Color c) => cv.PaintBox(cx - rx - 1, cy - ry - 1, cx + rx + 1, cy + ry + 1, (x, y) => { float dx = (x - cx) / rx, dy = (y - cy) / ry; return dx * dx + dy * dy <= 1f; }, c);
        // thick round-capped circle (for dots / round marks)
        static void Dot(Canvas cv, float x, float y, float r, Color c) => Disc(cv, x, y, r, c);

        // ================================================================== stroke glyph definitions (grid 0..5 x 0..7)

        private static Dictionary<char, float[][]> _glyphs;

        private static float[][] P(params float[][] polys) { return polys; }
        private static float[] L(params float[] pts) { return pts; }

        private static void Add(Dictionary<char, float[][]> g, char c, params float[][] polys) { g[c] = polys; }

        private static Dictionary<char, float[][]> Glyphs()
        {
            if (_glyphs != null) return _glyphs;
            var g = new Dictionary<char, float[][]>();
            Add(g, 'A', L(0, 0, 2.5f, 7, 5, 0), L(0.95f, 2.5f, 4.05f, 2.5f));
            Add(g, 'B', L(0, 0, 0, 7, 3.3f, 7, 4.4f, 6.2f, 4.4f, 4.6f, 2.6f, 3.8f, 0, 3.8f), L(2.6f, 3.8f, 4.7f, 3.0f, 4.75f, 1.3f, 3.6f, 0, 0, 0));
            Add(g, 'C', L(4.8f, 5.6f, 4.2f, 6.7f, 2.8f, 7, 1.2f, 6.6f, 0.3f, 5.4f, 0, 3.5f, 0.3f, 1.6f, 1.2f, 0.4f, 2.8f, 0, 4.2f, 0.3f, 4.8f, 1.3f));
            Add(g, 'D', L(0, 0, 0, 7, 2.5f, 7, 4.1f, 6.2f, 5, 4.9f, 5, 2.1f, 4.1f, 0.8f, 2.5f, 0, 0, 0));
            Add(g, 'E', L(4.6f, 7, 0, 7, 0, 0, 4.6f, 0), L(0, 3.6f, 3.6f, 3.6f));
            Add(g, 'F', L(4.6f, 7, 0, 7, 0, 0), L(0, 3.6f, 3.4f, 3.6f));
            Add(g, 'G', L(4.8f, 5.6f, 4.2f, 6.7f, 2.8f, 7, 1.2f, 6.6f, 0.3f, 5.4f, 0, 3.5f, 0.3f, 1.6f, 1.2f, 0.4f, 2.8f, 0, 4.3f, 0.3f, 5, 1.2f, 5, 3.3f), L(5, 3.3f, 2.9f, 3.3f));
            Add(g, 'H', L(0, 0, 0, 7), L(5, 0, 5, 7), L(0, 3.6f, 5, 3.6f));
            Add(g, 'I', L(2.5f, 0, 2.5f, 7));
            Add(g, 'J', L(4.6f, 7, 4.6f, 1.9f, 4.0f, 0.5f, 2.7f, 0, 1.3f, 0.4f, 0.4f, 1.5f));
            Add(g, 'K', L(0, 0, 0, 7), L(4.9f, 7, 0.2f, 3.3f), L(1.7f, 4.3f, 5, 0));
            Add(g, 'L', L(0, 7, 0, 0, 4.6f, 0));
            Add(g, 'M', L(0, 0, 0, 7, 2.5f, 3.3f, 5, 7, 5, 0));
            Add(g, 'N', L(0, 0, 0, 7, 5, 0, 5, 7));
            Add(g, 'O', L(2.5f, 7, 1.1f, 6.5f, 0.3f, 5.2f, 0, 3.5f, 0.3f, 1.8f, 1.1f, 0.5f, 2.5f, 0, 3.9f, 0.5f, 4.7f, 1.8f, 5, 3.5f, 4.7f, 5.2f, 3.9f, 6.5f, 2.5f, 7));
            Add(g, 'P', L(0, 0, 0, 7, 3.2f, 7, 4.5f, 6.4f, 4.9f, 5.2f, 4.5f, 4.0f, 3.2f, 3.4f, 0, 3.4f));
            Add(g, 'Q', L(2.5f, 7, 1.1f, 6.5f, 0.3f, 5.2f, 0, 3.5f, 0.3f, 1.8f, 1.1f, 0.5f, 2.5f, 0, 3.9f, 0.5f, 4.7f, 1.8f, 5, 3.5f, 4.7f, 5.2f, 3.9f, 6.5f, 2.5f, 7), L(3.2f, 1.5f, 5, 0));
            Add(g, 'R', L(0, 0, 0, 7, 3.2f, 7, 4.5f, 6.4f, 4.9f, 5.2f, 4.5f, 4.0f, 3.2f, 3.4f, 0, 3.4f), L(2.6f, 3.4f, 5, 0));
            Add(g, 'S', L(4.8f, 5.8f, 4.0f, 6.8f, 2.6f, 7, 1.2f, 6.6f, 0.3f, 5.6f, 0.4f, 4.4f, 1.3f, 3.7f, 3.4f, 3.2f, 4.5f, 2.4f, 4.8f, 1.3f, 4.0f, 0.3f, 2.6f, 0, 1.1f, 0.3f, 0.2f, 1.2f));
            Add(g, 'T', L(0, 7, 5, 7), L(2.5f, 7, 2.5f, 0));
            Add(g, 'U', L(0, 7, 0, 1.9f, 0.8f, 0.5f, 2.5f, 0, 4.2f, 0.5f, 5, 1.9f, 5, 7));
            Add(g, 'V', L(0, 7, 2.5f, 0, 5, 7));
            Add(g, 'W', L(0, 7, 1.3f, 0, 2.5f, 4f, 3.7f, 0, 5, 7));
            Add(g, 'X', L(0, 7, 5, 0), L(5, 7, 0, 0));
            Add(g, 'Y', L(0, 7, 2.5f, 3.4f, 5, 7), L(2.5f, 3.4f, 2.5f, 0));
            Add(g, 'Z', L(0, 7, 5, 7, 0, 0, 5, 0));

            Add(g, '0', L(2.5f, 7, 1.2f, 6.5f, 0.5f, 5.2f, 0.3f, 3.5f, 0.5f, 1.8f, 1.2f, 0.5f, 2.5f, 0, 3.8f, 0.5f, 4.5f, 1.8f, 4.7f, 3.5f, 4.5f, 5.2f, 3.8f, 6.5f, 2.5f, 7));
            Add(g, '1', L(1.2f, 5.6f, 2.6f, 7, 2.6f, 0), L(0.8f, 0, 4.4f, 0));
            Add(g, '2', L(0.4f, 5.6f, 1.2f, 6.7f, 2.6f, 7, 4.0f, 6.6f, 4.6f, 5.4f, 4.2f, 4.0f, 2.9f, 2.6f, 0.2f, 0, 4.8f, 0));
            Add(g, '3', L(0.5f, 6.0f, 1.4f, 6.8f, 2.8f, 7, 4.1f, 6.5f, 4.5f, 5.4f, 4.0f, 4.2f, 2.6f, 3.7f, 1.6f, 3.7f), L(2.6f, 3.7f, 4.2f, 3.1f, 4.8f, 2.0f, 4.3f, 0.8f, 2.8f, 0, 1.2f, 0.3f, 0.3f, 1.2f));
            Add(g, '4', L(3.8f, 0, 3.8f, 7, 0.2f, 2.4f, 5, 2.4f));
            Add(g, '5', L(4.5f, 7, 0.7f, 7, 0.5f, 3.9f, 1.8f, 4.4f, 3.2f, 4.4f, 4.4f, 3.6f, 4.8f, 2.4f, 4.4f, 1.0f, 3.2f, 0.1f, 1.6f, 0, 0.4f, 0.6f));
            Add(g, '6', L(4.4f, 6.2f, 3.6f, 6.9f, 2.2f, 7, 1.0f, 6.4f, 0.2f, 5.0f, 0, 3.4f, 0.3f, 1.6f, 1.2f, 0.4f, 2.6f, 0, 3.9f, 0.4f, 4.7f, 1.5f, 4.8f, 2.8f, 4.1f, 4.0f, 2.8f, 4.5f, 1.4f, 4.2f, 0.3f, 3.2f));
            Add(g, '7', L(0.2f, 7, 4.8f, 7, 2.2f, 0));
            Add(g, '8', L(2.5f, 7, 1.3f, 6.6f, 0.8f, 5.6f, 1.2f, 4.5f, 2.5f, 4.0f, 3.8f, 4.5f, 4.2f, 5.6f, 3.7f, 6.6f, 2.5f, 7), L(2.5f, 4.0f, 0.9f, 3.5f, 0.2f, 2.4f, 0.6f, 1.0f, 2.5f, 0, 4.4f, 1.0f, 4.8f, 2.4f, 4.1f, 3.5f, 2.5f, 4.0f));
            Add(g, '9', L(0.6f, 0.8f, 1.4f, 0.1f, 2.8f, 0, 4.0f, 0.6f, 4.8f, 2.0f, 5, 3.6f, 4.7f, 5.4f, 3.8f, 6.6f, 2.4f, 7, 1.1f, 6.6f, 0.3f, 5.5f, 0.2f, 4.2f, 0.9f, 3.0f, 2.2f, 2.5f, 3.6f, 2.8f, 4.7f, 3.8f));

            Add(g, '.', new float[][] { new float[] { 2.5f, 0.25f, 2.62f, 0.25f } });
            Add(g, ',', L(2.6f, 0.7f, 2.1f, -0.5f));
            Add(g, '!', L(2.5f, 7, 2.5f, 2.0f), new float[] { 2.5f, 0.25f, 2.62f, 0.25f });
            Add(g, '?', L(0.6f, 5.6f, 1.4f, 6.7f, 2.8f, 7, 4.2f, 6.5f, 4.6f, 5.4f, 4.0f, 4.2f, 2.7f, 3.4f, 2.6f, 2.2f), new float[] { 2.5f, 0.25f, 2.62f, 0.25f });
            Add(g, ':', new float[][] { new float[] { 2.5f, 4.6f, 2.62f, 4.6f }, new float[] { 2.5f, 1.4f, 2.62f, 1.4f } });
            Add(g, ';', L(2.6f, 4.6f, 2.62f, 4.6f), L(2.6f, 1.6f, 2.1f, 0.3f));
            Add(g, '-', L(0.8f, 3.6f, 4.2f, 3.6f));
            Add(g, '+', L(2.5f, 5.2f, 2.5f, 1.6f), L(0.7f, 3.4f, 4.3f, 3.4f));
            Add(g, '/', L(0.4f, 0, 4.6f, 7));
            Add(g, '\'', L(2.6f, 7, 2.2f, 5.5f));
            Add(g, '"', L(1.8f, 7, 1.8f, 5.7f), L(3.2f, 7, 3.2f, 5.7f));
            Add(g, '(', L(3.6f, 7, 2.4f, 5.8f, 2.0f, 3.6f, 2.4f, 1.4f, 3.6f, 0));
            Add(g, ')', L(1.4f, 7, 2.6f, 5.8f, 3.0f, 3.6f, 2.6f, 1.4f, 1.4f, 0));
            Add(g, '$', L(4.6f, 5.6f, 3.8f, 6.5f, 2.6f, 6.8f, 1.3f, 6.4f, 0.5f, 5.4f, 0.6f, 4.3f, 1.4f, 3.7f, 3.4f, 3.2f, 4.4f, 2.4f, 4.6f, 1.3f, 3.8f, 0.4f, 2.6f, 0.1f, 1.2f, 0.4f, 0.4f, 1.3f), L(2.5f, 7.4f, 2.5f, -0.4f));
            Add(g, '%', L(0.6f, 0, 4.4f, 7), L(1.2f, 5.6f, 1.6f, 5.6f), L(3.4f, 1.4f, 3.8f, 1.4f));
            Add(g, '&', L(4.9f, 0.2f, 1.4f, 5.4f, 1.5f, 6.5f, 2.5f, 7, 3.5f, 6.5f, 3.6f, 5.5f, 1.3f, 3.4f, 0.4f, 2.2f, 0.5f, 0.9f, 1.6f, 0, 2.8f, 0.2f, 4.9f, 2.5f));
            Add(g, '=', L(0.7f, 4.3f, 4.3f, 4.3f), L(0.7f, 2.7f, 4.3f, 2.7f));
            Add(g, '#', L(1.5f, 7, 1.5f, 0), L(3.5f, 7, 3.5f, 0), L(0.4f, 4.8f, 4.6f, 4.8f), L(0.4f, 2.2f, 4.6f, 2.2f));
            Add(g, '@', L(3.8f, 2.3f, 3.2f, 1.2f, 2.2f, 1.0f, 1.3f, 1.6f, 1.1f, 2.8f, 1.6f, 3.6f, 2.6f, 3.6f, 3.2f, 2.8f, 3.2f, 1.4f), L(3.8f, 3.6f, 3.2f, 2.2f, 3.8f, 1.4f, 4.6f, 2.6f, 4.6f, 4.6f, 3.6f, 6.2f, 2.4f, 6.6f, 1.0f, 6.0f, 0.2f, 4.4f, 0.2f, 2.6f, 1.0f, 0.8f, 2.6f, 0f, 4.2f, 0.4f, 5.2f, 1.6f));
            Add(g, '*', L(2.5f, 7, 2.5f, 3.6f), L(1.0f, 6.3f, 4.0f, 4.3f), L(1.0f, 4.3f, 4.0f, 6.3f));

            // lowercase a-z = small-caps style (same strokes scaled 0.76, stored separately)
            var lower = new Dictionary<char, float[][]>();
            foreach (var kv in g)
            {
                char ch = kv.Key;
                if (ch >= 'A' && ch <= 'Z') lower[(char)(ch + 32)] = kv.Value;
            }
            foreach (var kv in lower) g[kv.Key] = kv.Value;
            _glyphs = g;
            return _glyphs;
        }

        private static bool IsLower(char c) { return c >= 'a' && c <= 'z'; }

        private static float AdvanceUnits(char c)
        {
            if (c == ' ' || c == ' ') return 30f;
            if (IsLower(c)) return 45f;
            switch (c)
            {
                case '.': case ',': case ':': case ';': return 24f;
                case '!': case '\'': return 26f;
                case '"': return 34f;
                case '(': case ')': return 32f;
                case '-': return 42f;
                case '/': case '*': case '@': return 46f;
                case 'I': case '1': return 34f;
                case 'M': case 'W': return 62f;
                default: return 56f;
            }
        }

        // distance from (x,y) to polyline segments; returns true if <= radius
        private static bool NearPolys(float[][] polys, float x, float y, float radius)
        {
            float r2 = radius * radius;
            for (int p = 0; p < polys.Length; p++)
            {
                float[] pts = polys[p];
                int n = pts.Length / 2;
                for (int i = 0; i < n - 1; i++)
                {
                    float ax = pts[i * 2], ay = pts[i * 2 + 1], bx = pts[(i + 1) * 2], by = pts[(i + 1) * 2 + 1];
                    float dx = bx - ax, dy = by - ay; float len2 = dx * dx + dy * dy;
                    float t = len2 <= 0.00001f ? 0f : Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / len2);
                    float px = ax + dx * t - x, py = ay + dy * t - y;
                    if (px * px + py * py <= r2) return true;
                }
            }
            return false;
        }

        // Draw one glyph into cv: glyph box width = 48*s, height = 56*s (lowercase 0.76x), baseline at baselineY.
        private static void DrawGlyph(Canvas cv, char ch, float originX, float baselineY, float s, float radius,
            Color? flatFill, Color gradBottom, Color gradTop, Color? outline, float outlineExtra)
        {
            var gdef = Glyphs();
            float[][] polys;
            if (!gdef.TryGetValue(ch, out polys)) return;
            bool lower = IsLower(ch);
            float ls = lower ? s * 0.76f : s;
            float ox = originX + (lower ? (48f * s - 48f * ls) * 0.5f : 0f);
            float ux = ox, uy = baselineY;
            float[] xs = new float[0];
            // transform polys to pixels
            var tp = new float[polys.Length][];
            float mnx = 1e9f, mny = 1e9f, mxx = -1e9f, mxy = -1e9f;
            for (int p = 0; p < polys.Length; p++)
            {
                var src = polys[p]; tp[p] = new float[src.Length];
                for (int i = 0; i < src.Length; i += 2)
                {
                    float px = ux + src[i] / 5f * 48f * ls;
                    float py = uy + src[i + 1] / 7f * 56f * ls;
                    tp[p][i] = px; tp[p][i + 1] = py;
                    mnx = Mathf.Min(mnx, px); mxx = Mathf.Max(mxx, px); mny = Mathf.Min(mny, py); mxy = Mathf.Max(mxy, py);
                }
            }
            float r = radius * (lower ? 0.86f : 1f);
            float pad = r + (outline.HasValue ? outlineExtra : 0f) + 1f;
            if (outline.HasValue)
            {
                Color oc = outline.Value;
                float ro = r + outlineExtra;
                cv.PaintBox(mnx - pad, mny - pad, mxx + pad, mxy + pad, (x, y) => NearPolys(tp, x, y, ro), oc);
            }
            cv.PaintBox(mnx - pad, mny - pad, mxx + pad, mxy + pad, (x, y) => NearPolys(tp, x, y, r), (x, y) =>
            {
                if (flatFill.HasValue) return flatFill.Value;
                float t = Mathf.InverseLerp(baselineY, baselineY + 56f * ls, y);
                return LerpC(gradBottom, gradTop, t);
            });
        }

        private static float MeasureText(string text, float s)
        {
            float w = 0f;
            foreach (char c in text) w += AdvanceUnits(c) * s * (CellW / 56f);
            return w;
        }

        private static void DrawText(Canvas cv, string text, float startX, float baselineY, float s, float radius,
            Color? flatFill, Color gradBottom, Color gradTop, Color? outline, float outlineExtra, float tracking = 0f)
        {
            float x = startX;
            foreach (char c in text)
            {
                if (c == ' ') { x += AdvanceUnits(c) * s * (CellW / 56f); continue; }
                DrawGlyph(cv, c, x, baselineY, s, radius, flatFill, gradBottom, gradTop, outline, outlineExtra);
                x += (c == 'I' || c == '1' ? AdvanceUnits(c) + 8f : AdvanceUnits(c)) * s * (CellW / 56f) + tracking * s;
            }
        }

        // ================================================================== save helpers

        private static void SaveSprite(Canvas cv, string name, bool spriteImport, Vector4 border, int maxSize = 2048)
        {
            Directory.CreateDirectory(ResDir); Directory.CreateDirectory(ArtDir);
            Texture2D t = cv.ToTexture();
            byte[] png = t.EncodeToPNG();
            Object.DestroyImmediate(t);
            foreach (string dir in new[] { ResDir, ArtDir })
            {
                string path = dir + "/" + name + ".png";
                File.WriteAllBytes(path, png);
                AssetDatabase.ImportAsset(path);
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = spriteImport ? TextureImporterType.Sprite : TextureImporterType.Default;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 100f;
                ti.spriteBorder = border;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Bilinear;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = maxSize;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }
            Debug.Log("[BrandArtBuilder] Saved " + name + " -> " + ResDir + " + " + ArtDir);
        }

        private static void SavePngTo(Canvas cv, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Texture2D t = cv.ToTexture();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        // ================================================================== font atlas

        private static string CharList()
        {
            var all = new StringBuilder();
            string up = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            string lo = "abcdefghijklmnopqrstuvwxyz";
            string dg = "0123456789";
            string pu = ".,!?:;-+/'\"()$%&=&@*#="; // dedupe later
            foreach (char c in up) all.Append(c);
            foreach (char c in lo) all.Append(c);
            foreach (char c in dg) all.Append(c);
            var seen = new HashSet<char>();
            var extra = new StringBuilder();
            foreach (char c in ".,!?:;-+/'\"()$%&=#@*")
                if (seen.Add(c)) extra.Append(c);
            return all.ToString() + extra.ToString();
        }

        [MenuItem("ChromaDemo/Art/Brand/Rebuild Font Atlas + Mapping")]
        public static void BuildFont()
        {
            var glyphs = Glyphs();
            string chars = CharList();
            // two atlases: full-colour (outline) and mono (white, no outline)
            var full = new Canvas(AtlasW, AtlasH, 2);
            var mono = new Canvas(AtlasW, AtlasH, 2);
            var meta = new StringBuilder();
            meta.Append("{\n  \"family\": \"Midnight Harvest Display\",\n  \"note\": \"Bitmap display glyphs (A-Z, a-z = small-caps, 0-9, punctuation). Sprite names equal the character. rect = pixels from bottom-left of the atlas.\",\n");
            meta.Append("  \"atlasWidth\": " + AtlasW + ", \"atlasHeight\": " + AtlasH + ", \"cellWidth\": " + CellW + ", \"cellHeight\": " + CellH + ", \"columns\": " + Cols + ", \"rows\": " + Rows + ",\n");
            meta.Append("  \"baselineY\": 8, \"capHeight\": 56, \"strokeRadius\": 3.4,\n  \"glyphs\": {\n");
            for (int i = 0; i < chars.Length; i++)
            {
                char ch = chars[i];
                if (!glyphs.ContainsKey(ch)) continue;
                int col = i % Cols, row = i / Cols;
                int cx = col * CellW, cy = AtlasH - (row + 1) * CellH; // bottom-left of cell (row 0 = top of atlas)
                // full colour: shadow + ink outline + cream->gold gradient
                var cell = new Canvas(CellW, CellH, 3);
                DrawGlyph(cell, ch, 0f, 8f, 1f, 3.4f, null, GoldMid, Cream, Ink, 2.4f);
                Blit(cell, full, cx, cy);
                var cellM = new Canvas(CellW, CellH, 3);
                DrawGlyph(cellM, ch, 0f, 8f, 1f, 3.4f, new Color(1f, 1f, 1f, 1f), Color.white, Color.white, null, 0f);
                Blit(cellM, mono, cx, cy);
                string name = ch == '"' ? "\\\"" : (ch == '\\' ? "\\\\" : ch.ToString());
                string trailing = (i < chars.Length - 1) ? "," : "";
                meta.Append("    \"" + name + "\": { \"index\": " + i + ", \"col\": " + col + ", \"row\": " + row + ", \"x\": " + cx + ", \"y\": " + cy + ", \"w\": " + CellW + ", \"h\": " + CellH + ", \"advance\": " + (AdvanceUnits(ch) * CellW / 56f).ToString("F1") + " }" + trailing + "\n");
            }
            meta.Append("  }\n}\n");
            SaveAtlas(full, "font_display_atlas");
            SaveAtlas(mono, "font_display_mono");
            foreach (string dir in new[] { ResDir, ArtDir })
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(dir + "/font_display_map.json", meta.ToString());
            }
            AssetDatabase.Refresh();
            Debug.Log("[BrandArtBuilder] Built font atlases + map (" + chars.Length + " glyphs)");

            // specimen
            var sp = new Canvas(1200, 760, 1);
            for (int i = 0; i < sp.px.Length; i++) sp.px[i] = new Color(0.07f, 0.095f, 0.16f, 1f);
            System.Action<string, float, float> fitLine = (txt, baseline, pref) =>
            {
                float w = MeasureText(txt, 1f);
                float s = Mathf.Min(pref, 1110f / Mathf.Max(1f, w));
                DrawText(sp, txt, 44f, baseline, s, 3.4f, null, GoldMid, Cream, Ink, 2.4f);
            };
            fitLine("MIDNIGHT HARVEST DISPLAY FONT", 662, 0.74f);
            fitLine("ABCDEFGHIJKLMNOPQRSTUVWXYZ", 574, 0.80f);
            fitLine("abcdefghijklmnopqrstuvwxyz", 492, 0.80f);
            fitLine("0123456789 .,!?:;-+/'\"()$%&=#@*", 410, 0.74f);
            fitLine("Mana 100/100   Day 1  03:23", 316, 0.80f);
            fitLine("SOLO  COOP  SETTINGS  QUIT", 232, 0.76f);
            fitLine("Buy  Sell  Pay  Seeds 0  Rice 0  Tax 100 (due Day 3)", 150, 0.62f);
            fitLine("FARM  CASTLE  VILLAGE  DUNGEON  SHOP", 70, 0.62f);
            SavePngTo(sp, "Screenshots/Font_Display_Specimen.png");
            SavePngTo(sp, ResDir + "/font_display_specimen.png");
            SavePngTo(sp, ArtDir + "/font_display_specimen.png");
            AssetDatabase.Refresh();
        }

        private static void Blit(Canvas src, Canvas dst, int ox, int oy)
        {
            for (int y = 0; y < src.H; y++)
                for (int x = 0; x < src.W; x++)
                {
                    Color c = src.px[y * src.W + x];
                    if (c.a <= 0.002f) continue;
                    int dx = ox + x, dy = oy + y;
                    if (dx < 0 || dy < 0 || dx >= dst.W || dy >= dst.H) continue;
                    Color d = dst.px[dy * dst.W + dx];
                    float a = c.a + d.a * (1f - c.a);
                    dst.px[dy * dst.W + dx] = new Color((c.r * c.a + d.r * d.a * (1f - c.a)) / a, (c.g * c.a + d.g * d.a * (1f - c.a)) / a, (c.b * c.a + d.b * d.a * (1f - c.a)) / a, a);
                }
        }

        private static void SaveAtlas(Canvas atlas, string name)
        {
            Directory.CreateDirectory(ResDir); Directory.CreateDirectory(ArtDir);
            Texture2D t = atlas.ToTexture();
            byte[] png = t.EncodeToPNG();
            Object.DestroyImmediate(t);
            string chars = CharList();
            foreach (string dir in new[] { ResDir, ArtDir })
            {
                string path = dir + "/" + name + ".png";
                File.WriteAllBytes(path, png);
                AssetDatabase.ImportAsset(path);
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Multiple;
                ti.spritePixelsPerUnit = 100f;
                ti.isReadable = true;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Bilinear;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.sRGBTexture = true;
                var list = new List<SpriteMetaData>();
                int idx = 0;
                foreach (char ch in chars)
                {
                    if (!Glyphs().ContainsKey(ch)) continue;
                    int col = idx % Cols, row = idx / Cols;
                    var sm = new SpriteMetaData();
                    sm.name = ch.ToString();
                    sm.rect = new Rect(col * CellW, AtlasH - (row + 1) * CellH, CellW, CellH);
                    sm.alignment = (int)SpriteAlignment.BottomCenter;
                    sm.pivot = new Vector2(0.5f, 0f);
                    list.Add(sm);
                    idx++;
                }
                ti.spritesheet = list.ToArray();
                ti.SaveAndReimport();
            }
            Debug.Log("[BrandArtBuilder] Saved sprite-sheet atlas " + name + " (" + chars.Length + " sliced sprites)");
        }

        // ================================================================== emblem

        private static void DrawStar(Canvas cv, float x, float y, float r, Color c)
        {
            float[] pts = { x, y - r, x + r * 0.32f, y - r * 0.32f, x + r, y, x + r * 0.32f, y + r * 0.32f, x, y + r, x - r * 0.32f, y + r * 0.32f, x - r, y, x - r * 0.32f, y - r * 0.32f };
            Poly(cv, pts, c);
        }

        private static void DrawEmblem(Canvas cv, float cx, float cy, float R)
        {
            float s = R / 250f;
            // outer badge: ink edge, wood ring, gold rim, inner gold hairline
            Disc(cv, cx, cy, R * 1.02f, Ink);
            DiscShade(cv, cx, cy, R, (x, y) => LerpC(C(0x4A, 0x33, 0x1E), C(0x6B, 0x4A, 0x2E), Mathf.InverseLerp(cy - R, cy + R, y)));
            DiscShade(cv, cx, cy, R * 0.91f, (x, y) => LerpC(GoldDeep, GoldLight, 0.35f + 0.5f * Mathf.Clamp01((cy + R * 0.65f - y) / (R * 1.3f))));
            // night sky disc
            float sky = R * 0.80f;
            DiscShade(cv, cx, cy, sky, (x, y) =>
            {
                float t = Mathf.InverseLerp(cy - sky, cy + sky, y);
                return LerpC(C(0x1B, 0x27, 0x44), C(0x08, 0x0B, 0x1A), t);
            });
            // stars (inside sky)
            var rng = new System.Random(7);
            for (int i = 0; i < 26; i++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float rr = sky * Mathf.Sqrt((float)rng.NextDouble()) * 0.92f;
                float x = cx + Mathf.Cos(ang) * rr, y = cy + Mathf.Sin(ang) * rr;
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > sky * sky * 0.97f * 0.97f) continue;
                if (y < cy - sky * 0.1f) continue; // keep lower part for fields
                float r = (0.9f + (float)rng.NextDouble() * 1.0f) * s * (i % 3 == 0 ? 1.9f : 1.1f);
                DrawStar(cv, x, y, r, i % 4 == 0 ? GoldLight : Cream);
            }
            // crescent moon upper right
            float mx = cx + R * 0.26f, my = cy + R * 0.34f, mr = R * 0.26f;
            cv.PaintBox(mx - mr - 4, my - mr - 4, mx + mr + 4, my + mr + 4,
                (x, y) => (x - mx) * (x - mx) + (y - my) * (y - my) <= mr * mr && (x - (mx + mr * 0.42f)) * (x - (mx + mr * 0.42f)) + (y - (my + mr * 0.18f)) * (y - (my + mr * 0.18f)) > mr * 0.86f * mr * 0.86f,
                (x, y) => LerpC(GoldMid, Cream, Mathf.InverseLerp(my - mr, my + mr, y)));

            // fields: layered hills clipped to the sky disc
            System.Func<float, float, bool> inSky = (x, y) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= sky * sky * 0.985f * 0.985f;
            // far hill (olive dark)
            cv.PaintBox(cx - sky, cy - sky, cx + sky, cy + sky, (x, y) => inSky(x, y) && y <= cy - R * 0.02f + Mathf.Sin((x - cx) / (R * 0.55f)) * R * 0.07f, C(0x2A, 0x3A, 0x1E));
            // mid hill (olive)
            cv.PaintBox(cx - sky, cy - sky, cx + sky, cy + sky, (x, y) => inSky(x, y) && y <= cy - R * 0.16f + Mathf.Sin((x - cx) / (R * 0.4f) + 1.3f) * R * 0.06f, C(0x3B, 0x4E, 0x24));
            // near field with furrows (warm olive-gold)
            cv.PaintBox(cx - sky, cy - sky, cx + sky, cy + sky, (x, y) => inSky(x, y) && y <= cy - R * 0.32f + Mathf.Sin((x - cx) / (R * 0.5f) + 2.2f) * R * 0.035f, (x, y) =>
            {
                float band = Mathf.Sin((x - cx) * 0.16f / s + (y - cy) * 0.05f / s);
                Color baseC = LerpC(Color.Lerp(C(0x4A, 0x5A, 0x26), C(0x6E, 0x7F, 0x3A), 0.45f), GoldMid, Mathf.Clamp01((cy - y) / (R * 0.5f)) * 0.35f);
                if (band > 0.72f) baseC = LerpC(baseC, GoldMid, 0.55f);
                return baseC;
            });

            // barn silhouette (left hill)
            float bx = cx - R * 0.36f, by = cy - R * 0.2f;
            Poly(cv, new[] { bx - 26 * s, by, bx + 26 * s, by, bx + 26 * s, by + 26 * s, bx, by + 46 * s, bx - 26 * s, by + 26 * s }, C(0x3A, 0x24, 0x15));
            Poly(cv, new[] { bx - 32 * s, by + 24 * s, bx, by + 50 * s, bx + 32 * s, by + 24 * s, bx + 28 * s, by + 20 * s, bx, by + 42 * s, bx - 28 * s, by + 20 * s }, C(0x8A, 0x66, 0x2E));
            // lit windows + door
            cv.PaintBox(bx - 20 * s, by - 2, bx + 20 * s, by + 24 * s, (x, y) => false, Color.black);
            DrawStar(cv, bx, by + 14 * s, 6.5f * s, GoldLight);
            DrawStar(cv, bx - 14 * s, by + 12 * s, 4.5f * s, C(0x2A, 0x1A, 0x10));
            DrawStar(cv, bx + 14 * s, by + 12 * s, 4.5f * s, C(0x2A, 0x1A, 0x10));

            // castle tower silhouette (right hill)
            float tx = cx + R * 0.40f, ty = cy - R * 0.2f;
            float tw = 13 * s, th = 40 * s;
            Poly(cv, new[] { tx - tw, ty, tx + tw, ty, tx + tw, ty + th, tx + tw * 0.5f, ty + th, tx + tw * 0.5f, ty + th + 8 * s, tx + tw * 0.18f, ty + th + 8 * s, tx + tw * 0.18f, ty + th, tx - tw * 0.18f, ty + th, tx - tw * 0.18f, ty + th + 8 * s, tx - tw * 0.5f, ty + th + 8 * s, tx - tw * 0.5f, ty + th, tx - tw, ty + th }, C(0xC9, 0xBC, 0xA0));
            Poly(cv, new[] { tx - tw, ty, tx - tw * 0.55f, ty, tx - tw * 0.55f, ty + th * 0.92f, tx - tw, ty + th * 0.92f }, C(0x9A, 0x8C, 0x72));
            // small lit slit
            DrawStar(cv, tx + 3 * s, ty + th * 0.55f, 4.5f * s, GoldLight);
            // flag
            Poly(cv, new[] { tx + tw * 0.18f, ty + th + 16 * s, tx + tw * 0.18f + 16 * s, ty + th + 20 * s, tx + tw * 0.18f, ty + th + 24 * s }, GoldMid);
            Poly(cv, new[] { tx, ty + th + 8 * s, tx, ty + th + 30 * s }, C(0x2A, 0x1C, 0x12));

            // central wheat / rice sheaf tied with a gold band
            float wx0 = cx, wy0 = cy - R * 0.42f, wy1 = cy + R * 0.14f;
            for (int i = -3; i <= 3; i++)
            {
                if (i == 0) continue;
                float bend = i * R * 0.075f;
                float topX = wx0 + bend * 1.9f, topY = wy1 - Mathf.Abs(i) * R * 0.035f;
                // stem (polyline thick)
                float[] stem = { wx0 + i * 2 * s, wy0, wx0 + i * 3 * s + bend * 0.6f, (wy0 + wy1) * 0.5f, topX, topY };
                // draw stem as series of round dots along quadratic-ish polyline
                for (int k = 0; k < 12; k++)
                {
                    float t = k / 11f;
                    float px = Mathf.Lerp(Mathf.Lerp(stem[0], stem[2], t), Mathf.Lerp(stem[2], stem[4], t), t);
                    float py = Mathf.Lerp(Mathf.Lerp(stem[1], stem[3], t), Mathf.Lerp(stem[3], stem[5], t), t);
                    Dot(cv, px, py, 3.2f * s, GoldMid);
                }
                // grain kernels along the upper third
                for (int k = 0; k < 5; k++)
                {
                    float t = 0.58f + k * 0.105f;
                    float px = Mathf.Lerp(Mathf.Lerp(stem[0], stem[2], t), Mathf.Lerp(stem[2], stem[4], t), t);
                    float py = Mathf.Lerp(Mathf.Lerp(stem[1], stem[3], t), Mathf.Lerp(stem[3], stem[5], t), t);
                    float side = (k % 2 == 0) ? 1f : -1f;
                    Ellipse(cv, px + side * 7.5f * s, py + 4 * s, 5.2f * s, 8.2f * s, C(0xF0, 0xCE, 0x6A));
                    Ellipse(cv, px - side * 7.5f * s, py + 1 * s, 5.2f * s, 8.2f * s, GoldMid);
                }
                Ellipse(cv, topX, topY + 7 * s, 4.6f * s, 9 * s, Cream);
            }
            // central straight stalk
            for (int k = 0; k < 14; k++)
            {
                float t = k / 13f;
                Dot(cv, wx0, Mathf.Lerp(wy0, wy1 + R * 0.05f, t), 3.6f * s, GoldMid);
            }
            Ellipse(cv, wx0, wy1 + R * 0.05f + 8 * s, 5.2f * s, 11 * s, Cream);
            // gold band around the sheaf
            PolyShade(cv, new[] { wx0 - R * 0.15f, wy0 + R * 0.11f, wx0 + R * 0.15f, wy0 + R * 0.11f, wx0 + R * 0.13f, wy0 + R * 0.19f, wx0 - R * 0.13f, wy0 + R * 0.19f }, (x, y) => LerpC(GoldDeep, GoldLight, Mathf.InverseLerp(wy0 + R * 0.11f, wy0 + R * 0.19f, y)));
            // inner hairline ring on top of art
            Ring(cv, cx, cy, R * 0.80f, R * 0.825f, A(Cream, 0.65f));
        }

        private static void BuildEmblem()
        {
            var cv = new Canvas(512, 512, 2);
            // soft drop shadow
            Disc(cv, 258, 250, 246, new Color(0, 0, 0, 0.28f));
            DrawEmblem(cv, 256, 256, 236);
            SaveSprite(cv, "logo_emblem", true, Vector4.zero);
            // preview on dark bg
            var pv = new Canvas(512, 512, 1);
            for (int i = 0; i < pv.px.Length; i++) pv.px[i] = new Color(0.06f, 0.08f, 0.14f, 1f);
            Blit(cv, pv, 0, 0);
            SavePngTo(pv, "Screenshots/Logo_Emblem_Preview.png");
        }

        // ================================================================== wordmark banner

        private static void BuildWordmark()
        {
            const int W = 1200, H = 420;
            var cv = new Canvas(W, H, 2);

            // layout: emblem left (R 170 at cx 200, cy 210), text right area x from 400 to 1180
            // drop shadows first
            DrawEmblemShadow(cv, 208, 202, 168);
            DrawEmblem(cv, 200, 210, 168);
            // "MIDNIGHT" big
            float s1 = 1.72f;
            float w1 = MeasureText("MIDNIGHT", s1);
            float x1 = 396f + (770f - w1) * 0.5f;
            // strong dark halo/shadow so the wordmark reads on bright lobby backgrounds too
            DrawText(cv, "MIDNIGHT", x1 + 2f, 205f, s1, 3.4f, new Color(0f, 0f, 0.02f, 0.8f), new Color(0, 0, 0, 0.8f), new Color(0, 0, 0, 0.8f), new Color(0, 0, 0, 0.8f), 5.5f);
            DrawText(cv, "MIDNIGHT", x1, 212f, s1, 3.4f, null, GoldMid, Cream, Ink, 3.8f);
            // "HARVEST" below on a navy ribbon with gold trims
            float s2 = 1.42f;
            float w2 = MeasureText("HARVEST", s2);
            float x2 = 396f + (770f - w2) * 0.5f;
            float ry0 = 64f, ry1 = 150f;
            Poly(cv, new[] { 372f, ry0 + 14f, 1188f, ry0 + 14f, 1170f, (ry0 + ry1) * 0.5f, 1188f, ry1, 372f, ry1, 390f, (ry0 + ry1) * 0.5f }, Ink);
            Poly(cv, new[] { 376f, ry0 + 18f, 1184f, ry0 + 18f, 1168f, (ry0 + ry1) * 0.5f, 1184f, ry1 - 4f, 376f, ry1 - 4f, 392f, (ry0 + ry1) * 0.5f }, Navy);
            PolyShade(cv, new[] { 380f, ry0 + 22f, 1180f, ry0 + 22f, 1166f, (ry0 + ry1) * 0.5f, 1180f, ry1 - 8f, 380f, ry1 - 8f, 395f, (ry0 + ry1) * 0.5f }, (x, y) => LerpC(Navy2, Navy, Mathf.InverseLerp(ry0, ry1, y)));
            // gold ribbon edges
            cv.PaintBox(380, ry0 + 18, 1184, ry0 + 26, (x, y) => true, GoldMid);
            cv.PaintBox(380, ry1 - 12, 1184, ry1 - 4, (x, y) => true, GoldMid);
            DrawText(cv, "HARVEST", x2 + 2f, 62f, s2, 3.4f, new Color(0f, 0f, 0.02f, 0.8f), new Color(0, 0, 0, 0.8f), new Color(0, 0, 0, 0.8f), new Color(0, 0, 0, 0.8f), 5.0f);
            DrawText(cv, "HARVEST", x2, 68f, s2, 3.4f, null, GoldMid, Cream, Ink, 3.4f);
            // decorative wheat sprigs flanking HARVEST inside ribbon ends
            DrawSprig(cv, 430f, 104f, 1f, 1f);
            DrawSprig(cv, 1130f, 104f, -1f, 1f);
            // small diamonds + line between lines
            DrawStar(cv, 396f + 385f, 168f, 8f, GoldLight);
            DrawStar(cv, 430f, 168f + 66f, 5f, GoldMid);
            SaveSprite(cv, "logo_wordmark", true, Vector4.zero);

            // text-only version (no emblem): same text layout re-centred
            var tv = new Canvas(W, 300, 2);
            float tw1 = MeasureText("MIDNIGHT", s1);
            DrawText(tv, "MIDNIGHT", (W - tw1) * 0.5f, 160f, s1 * 1.05f, 3.4f, null, GoldMid, Cream, Ink, 3.0f);
            float ts2 = s2 * 1.05f;
            float tw2 = MeasureText("HARVEST", ts2);
            float tx0 = 140f;
            Poly(tv, new[] { tx0 - 30f, 26f, W - tx0 + 30f, 26f, W - tx0 + 10f, 70f, W - tx0 + 30f, 114f, tx0 - 30f, 114f, tx0 - 10f, 70f }, Ink);
            Poly(tv, new[] { tx0 - 24f, 30f, W - tx0 + 24f, 30f, W - tx0 + 7f, 70f, W - tx0 + 24f, 110f, tx0 - 24f, 110f, tx0 - 7f, 70f }, Navy);
            tv.PaintBox(tx0 - 22, 28, W - tx0 + 24, 35, (x, y) => true, GoldMid);
            tv.PaintBox(tx0 - 22, 105, W - tx0 + 24, 112, (x, y) => true, GoldMid);
            DrawText(tv, "HARVEST", (W - tw2) * 0.5f, 32f, ts2, 3.4f, null, GoldMid, Cream, Ink, 2.6f);
            SaveSprite(tv, "logo_text", true, Vector4.zero);

            // lobby mockup: logo over LobbyBackground.jpg
            byte[] bgBytes = null;
            string bgPath = ResDir + "/LobbyBackground.jpg";
            if (File.Exists(bgPath)) bgBytes = File.ReadAllBytes(bgPath);
            if (bgBytes != null)
            {
                var mock = new Canvas(1280, 720, 1);
                var bgTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                bgTex.LoadImage(bgBytes);
                Color[] bpx = bgTex.GetPixels();
                for (int y = 0; y < 720; y++)
                    for (int x = 0; x < 1280; x++)
                    {
                        float u = x / 1279f, v = y / 719f;
                        int sx = Mathf.Clamp(Mathf.RoundToInt(u * (bgTex.width - 1)), 0, bgTex.width - 1);
                        int sy = Mathf.Clamp(Mathf.RoundToInt(v * (bgTex.height - 1)), 0, bgTex.height - 1);
                        mock.px[y * 1280 + x] = bpx[sy * bgTex.width + sx];
                    }
                Object.DestroyImmediate(bgTex);
                // darken slightly then blit logo (scaled 0.82 -> 984x344) top-centre
                float sc = 0.8f; int lw = Mathf.RoundToInt(W * sc), lh = Mathf.RoundToInt(H * sc);
                int ox = (1280 - lw) / 2, oy = 720 - lh - 40;
                for (int y = 0; y < lh; y++)
                    for (int x = 0; x < lw; x++)
                    {
                        float u = (x + 0.5f) / lw * W, v = (y + 0.5f) / lh * H;
                        int ix = Mathf.Clamp((int)u, 0, W - 1), iy = Mathf.Clamp((int)v, 0, H - 1);
                        Color c = cv.px[iy * W + ix];
                        if (c.a <= 0.002f) continue;
                        int dx = ox + x, dy = oy + y;
                        if (dx < 0 || dy < 0 || dx >= 1280 || dy >= 720) continue;
                        Color d = mock.px[dy * 1280 + dx];
                        float a = c.a + d.a * (1f - c.a);
                        mock.px[dy * 1280 + dx] = new Color((c.r * c.a + d.r * d.a * (1f - c.a)) / a, (c.g * c.a + d.g * d.a * (1f - c.a)) / a, (c.b * c.a + d.b * d.a * (1f - c.a)) / a, 1f);
                    }
                SavePngTo(mock, "Screenshots/Logo_Lobby_Mockup.png");
            }
            Debug.Log("[BrandArtBuilder] Built logo_wordmark, logo_text (+ lobby mockup)");
        }

        private static void DrawEmblemShadow(Canvas cv, float cx, float cy, float R)
        {
            Disc(cv, cx, cy, R * 1.02f, new Color(0f, 0f, 0f, 0.35f));
        }

        // small wheat sprig decorative mark (gold)
        private static void DrawSprig(Canvas cv, float x, float y, float dir, float s)
        {
            for (int k = 0; k < 5; k++)
            {
                float px = x + dir * k * 9f * s, py = y - 2f * k * s;
                Ellipse(cv, px, py + 7f * s, 4.2f * s, 7.5f * s, k % 2 == 0 ? GoldLight : GoldMid);
                Ellipse(cv, px + dir * 4f * s, py - 4f * s, 3.6f * s, 6.2f * s, GoldMid);
            }
        }

        [MenuItem("ChromaDemo/Art/Brand/Rebuild Logo + Brand Art")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(ResDir); Directory.CreateDirectory(ArtDir); Directory.CreateDirectory("Screenshots");
            AssetDatabase.Refresh();
            BuildEmblem();
            BuildWordmark();
            BuildFont();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BrandArtBuilder] Brand art done.");
        }
    }
}
