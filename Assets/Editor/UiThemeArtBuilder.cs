using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Procedural UI art for the Midnight Harvest game UI theme (warm rustic parchment + midnight
    /// navy + straw/gold accent + olive green). Generates PNG sprites into Assets/Resources/UI/
    /// (loadable with Resources.Load&lt;Sprite&gt;("UI/&lt;name&gt;")) and configures them as UI sprites:
    ///   panels (9-slice): panel_parchment (96, border 26), panel_wood (96, border 26), panel_slot (48, border 12)
    ///   buttons (9-slice, 64, border 20): button_normal / button_hover / button_pressed / button_disabled
    ///   bars (9-slice, 32x24, border 8): bar_bg, bar_fill (neutral, tint with Image.color)
    ///   icons (64x64, transparent): icon_mana, icon_stamina, icon_hp, icon_weight, icon_coin,
    ///     icon_special, icon_rice, icon_seeds, icon_potion, icon_bag, icon_floor, icon_clock,
    ///     icon_sun, icon_moon
    /// Re-runnable (idempotent). No external assets, default font only.
    /// </summary>
    public static class UiThemeArtBuilder
    {
        public const string OutDir = "Assets/Resources/UI";
        public const string ArtDir = "Assets/Art/UI/Theme";

        // ---- palette (Midnight Harvest) ----
        static readonly Color Navy = C(0x13, 0x1A, 0x29);
        static readonly Color Navy2 = C(0x1B, 0x24, 0x38);
        static readonly Color Parch = C(0xEA, 0xD9, 0xB8);
        static readonly Color ParchDark = C(0xC9, 0xAC, 0x7C);
        static readonly Color ParchEdge = C(0x8C, 0x6E, 0x46);
        static readonly Color Wood = C(0x6B, 0x4A, 0x2E);
        static readonly Color WoodDark = C(0x3E, 0x2A, 0x1A);
        static readonly Color WoodDeep = C(0x2A, 0x1C, 0x12);
        static readonly Color Gold = C(0xD9, 0xA4, 0x41);
        static readonly Color GoldLight = C(0xF0, 0xC5, 0x66);
        static readonly Color GoldPale = C(0xF8, 0xE3, 0xA0);
        static readonly Color Olive = C(0x6E, 0x7F, 0x3A);
        static readonly Color OliveLight = C(0x8E, 0xA4, 0x4C);
        static readonly Color Red = C(0xC4, 0x47, 0x3A);
        static readonly Color RedLight = C(0xF0, 0x8A, 0x7A);
        static readonly Color Blue = C(0x3E, 0x7F, 0xD6);
        static readonly Color BlueLight = C(0x9C, 0xC6, 0xF2);
        static readonly Color Ink = C(0x24, 0x1A, 0x12);
        static readonly Color Iron = C(0x7C, 0x87, 0x94);
        static readonly Color IronLight = C(0xB4, 0xBE, 0xC9);
        static readonly Color Stone = C(0x5C, 0x64, 0x70);
        static readonly Color StoneLight = C(0x8E, 0x97, 0xA4);
        static readonly Color Cream = C(0xF2, 0xEA, 0xD8);
        static readonly Color Brown = C(0x8B, 0x5E, 0x34);

        private static Color C(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }
        private static Color A(Color c, float a) { c.a = a; return c; }
        private static Color Mul(Color c, float k) { return new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a); }
        private static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777216f;
        }

        // ------------------------------------------------------------------ raster canvas (supersampled)

        private sealed class Canvas
        {
            public readonly int W, H, S;
            private readonly Color[] _px; // in target resolution

            public Canvas(int w, int h, int ss = 2)
            {
                W = w; H = h; S = ss;
                _px = new Color[w * h];
                for (int i = 0; i < _px.Length; i++) _px[i] = new Color(0, 0, 0, 0);
            }

            private void Blend(int x, int y, Color c)
            {
                if (x < 0 || y < 0 || x >= W || y >= H || c.a <= 0f) return;
                int i = y * W + x;
                Color d = _px[i];
                float a = c.a + d.a * (1f - c.a);
                if (a <= 0.0001f) { _px[i] = new Color(0, 0, 0, 0); return; }
                _px[i] = new Color(
                    (c.r * c.a + d.r * d.a * (1f - c.a)) / a,
                    (c.g * c.a + d.g * d.a * (1f - c.a)) / a,
                    (c.b * c.a + d.b * d.a * (1f - c.a)) / a, a);
            }

            // Evaluates coverage fn in sub-pixel supersampling: fn(x,y in 0..W, 0..H) -> true = paint
            public void Paint(System.Func<float, float, bool> inside, Color c)
            {
                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        int hits = 0;
                        for (int sy = 0; sy < S; sy++)
                            for (int sx = 0; sx < S; sx++)
                            {
                                float fx = x + (sx + 0.5f) / S, fy = y + (sy + 0.5f) / S;
                                if (inside(fx, fy)) hits++;
                            }
                        if (hits == 0) continue;
                        Color cc = c; cc.a = c.a * hits / (S * S);
                        Blend(x, y, cc);
                    }
                }
            }

            public void PaintShade(System.Func<float, float, bool> inside, System.Func<float, float, Color> shade)
            {
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float rr = 0, gg = 0, bb = 0, aa = 0;
                        int hits = 0;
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
                        if (a <= 0.0001f) continue;
                        Color cc = new Color((rr / hits) / a, (gg / hits) / a, (bb / hits) / a, a);
                        Blend(x, y, cc);
                    }
            }

            public Texture2D ToTexture()
            {
                var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
                t.SetPixels(_px); t.Apply();
                return t;
            }
        }

        // ---- shape helpers (coordinates in pixels, origin bottom-left) ----

        private static bool InRoundRect(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            if (x < x0 || x > x1 || y < y0 || y > y1) return false;
            float cx = Mathf.Clamp(x, x0 + r, x1 - r), cy = Mathf.Clamp(y, y0 + r, y1 - r);
            float dx = x - cx, dy = y - cy;
            return dx * dx + dy * dy <= r * r;
        }
        private static bool InCircle(float x, float y, float cx, float cy, float r)
        {
            float dx = x - cx, dy = y - cy; return dx * dx + dy * dy <= r * r;
        }
        private static bool InRing(float x, float y, float cx, float cy, float r0, float r1)
        {
            float dx = x - cx, dy = y - cy; float d = dx * dx + dy * dy; return d >= r0 * r0 && d <= r1 * r1;
        }
        private static bool InPoly(float x, float y, params float[] pts)
        {
            bool inside = false;
            int n = pts.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = pts[i * 2], yi = pts[i * 2 + 1], xj = pts[j * 2], yj = pts[j * 2 + 1];
                if (((yi > y) != (yj > y)) && (x < (xj - xi) * (y - yi) / (yj - yi) + xi)) inside = !inside;
            }
            return inside;
        }
        private static bool InCapsule(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float dx = x1 - x0, dy = y1 - y0; float l2 = dx * dx + dy * dy;
            float t = l2 <= 0.0001f ? 0f : Mathf.Clamp01(((x - x0) * dx + (y - y0) * dy) / l2);
            float px = x0 + dx * t, py = y0 + dy * t;
            float ex = x - px, ey = y - py; return ex * ex + ey * ey <= r * r;
        }

        private static void RRect(Canvas cv, float x0, float y0, float x1, float y1, float r, Color c) => cv.Paint((x, y) => InRoundRect(x, y, x0, y0, x1, y1, r), c);
        private static void RRectStroke(Canvas cv, float x0, float y0, float x1, float y1, float r, float t, Color c)
            => cv.Paint((x, y) => InRoundRect(x, y, x0, y0, x1, y1, r) && !InRoundRect(x, y, x0 + t, y0 + t, x1 - t, y1 - t, Mathf.Max(0f, r - t)), c);
        private static void Disc(Canvas cv, float cx, float cy, float r, Color c) => cv.Paint((x, y) => InCircle(x, y, cx, cy, r), c);
        private static void Ring(Canvas cv, float cx, float cy, float r0, float r1, Color c) => cv.Paint((x, y) => InRing(x, y, cx, cy, r0, r1), c);
        private static void Poly(Canvas cv, Color c, params float[] pts) => cv.Paint((x, y) => InPoly(x, y, pts), c);
        private static void Capsule(Canvas cv, float x0, float y0, float x1, float y1, float r, Color c) => cv.Paint((x, y) => InCapsule(x, y, x0, y0, x1, y1, r), c);

        // ------------------------------------------------------------------ panels & buttons & bars

        private static void BuildPanelParchment()
        {
            var cv = new Canvas(96, 96, 2);
            cv.PaintShade((x, y) => InRoundRect(x, y, 1, 1, 95, 95, 12), (x, y) =>
            {
                float edge = Mathf.Min(Mathf.Min(x - 1, 95 - x), Mathf.Min(y - 1, 95 - y));
                float n = (Hash((int)(x * 0.7f), (int)(y * 0.7f), 5) - 0.5f) * 0.06f + (Hash((int)(x * 0.25f), (int)(y * 1.6f), 9) - 0.5f) * 0.05f;
                float k = 1f + n;
                if (edge < 3f) k *= 0.72f; else if (edge < 6f) k *= 0.9f; else if (edge < 9f) k *= 1.03f;
                return Mul(Parch, k);
            });
            RRectStroke(cv, 6.5f, 6.5f, 89.5f, 89.5f, 7f, 1.6f, A(ParchEdge, 0.55f));
            // stitched inner line
            cv.Paint((x, y) =>
            {
                bool on = InRoundRect(x, y, 10, 10, 86, 86, 5) && !InRoundRect(x, y, 11.4f, 11.4f, 84.6f, 84.6f, 4f);
                if (!on) return false;
                int t = (int)((x + y) / 4f);
                return (t % 2) == 0;
            }, A(ParchEdge, 0.65f));
            // corner brass rivets
            foreach (var p in new[] { new Vector2(18, 18), new Vector2(78, 18), new Vector2(18, 78), new Vector2(78, 78) })
            {
                Disc(cv, p.x, p.y, 3.2f, WoodDark);
                Disc(cv, p.x - 0.6f, p.y + 0.6f, 2.2f, Gold);
                Disc(cv, p.x - 1f, p.y + 1f, 0.9f, GoldPale);
            }
            Save(cv, "panel_parchment", new Vector4(26, 26, 26, 26));
        }

        private static void BuildPanelWood()
        {
            var cv = new Canvas(96, 96, 2);
            cv.PaintShade((x, y) => InRoundRect(x, y, 1, 1, 95, 95, 10), (x, y) =>
            {
                float edge = Mathf.Min(Mathf.Min(x - 1, 95 - x), Mathf.Min(y - 1, 95 - y));
                float grain = (Hash((int)(x * 0.35f), (int)(y * 2.2f), 13) - 0.5f) * 0.22f;
                // horizontal plank seams every 16 px
                float fy = Mathf.Abs((y % 16f) - 8f);
                float seam = fy > 7.2f ? 0.45f : (fy > 6.4f ? 0.85f : 1f);
                float k = 1f + grain;
                if (edge < 4f) k *= 0.62f; else if (edge < 7f) k *= 0.92f; else if (edge < 10f) k *= 1.08f;
                return Mul(Wood, k * seam);
            });
            RRectStroke(cv, 4.5f, 4.5f, 91.5f, 91.5f, 7f, 2f, A(WoodDeep, 0.9f));
            RRectStroke(cv, 8.5f, 8.5f, 87.5f, 87.5f, 5f, 1.2f, A(Gold, 0.5f));
            foreach (var p in new[] { new Vector2(14, 14), new Vector2(82, 14), new Vector2(14, 82), new Vector2(82, 82) })
            {
                Disc(cv, p.x, p.y, 3.6f, WoodDeep);
                Disc(cv, p.x, p.y, 2.6f, C(0x8A, 0x8F, 0x99));
                Disc(cv, p.x - 0.7f, p.y + 0.7f, 1.1f, IronLight);
            }
            Save(cv, "panel_wood", new Vector4(26, 26, 26, 26));
        }

        private static void BuildPanelSlot()
        {
            var cv = new Canvas(48, 48, 2);
            cv.PaintShade((x, y) => InRoundRect(x, y, 1, 1, 47, 47, 7), (x, y) =>
            {
                float edge = Mathf.Min(Mathf.Min(x - 1, 47 - x), Mathf.Min(y - 1, 47 - y));
                float k = 1f;
                if (edge < 3f) k = 0.55f; else if (edge < 5f) k = 1.25f;
                return Mul(Navy2, k);
            });
            RRect(cv, 4, 4, 44, 44, 4, A(Navy, 0.85f));
            cv.Paint((x, y) => InRoundRect(x, y, 4, 4, 44, 44, 4) && !InRoundRect(x, y, 5.4f, 5.4f, 42.6f, 42.6f, 3f), A(Gold, 0.35f));
            RRectStroke(cv, 1.5f, 1.5f, 46.5f, 46.5f, 6f, 1.6f, WoodDark);
            Save(cv, "panel_slot", new Vector4(12, 12, 12, 12));
        }

        private static void BuildButton(string name, Color top, Color bottom, Color rim, Color glow, bool inset)
        {
            var cv = new Canvas(64, 64, 2);
            var pts = new Vector4(26, 26, 38, 38); // x0,y0,x1,y1 -> mapped for 64 canvas inset 2..62
            cv.PaintShade((x, y) => InRoundRect(x, y, 2, 2, 62, 62, 10), (x, y) =>
            {
                float t = Mathf.InverseLerp(2f, 62f, y);
                Color c = Color.Lerp(bottom, top, inset ? 1f - t : t);
                float edge = Mathf.Min(Mathf.Min(x - 2, 62 - x), Mathf.Min(y - 2, 62 - y));
                float k = 1f + (Hash((int)x, (int)(y * 1.5f), 21) - 0.5f) * 0.08f;
                if (edge < 2.2f) k *= 0.72f; else if (edge < 4f) k *= 1.05f;
                return Mul(c, k);
            });
            RRectStroke(cv, 2.5f, 2.5f, 61.5f, 61.5f, 9.5f, 2.4f, rim);
            // top highlight line (normal/hover) or inner shadow (pressed/disabled)
            if (!inset && glow.a > 0f)
            {
                cv.Paint((x, y) => InRoundRect(x, y, 6, 55, 58, 58.5f, 3f), glow);
            }
            else
            {
                cv.Paint((x, y) => InRoundRect(x, y, 5, 5, 59, 10, 4f), A(Color.black, 0.22f));
            }
            RRectStroke(cv, 5.5f, 5.5f, 58.5f, 58.5f, 7f, 1.2f, A(GoldPale, inset ? 0.15f : 0.35f));
            Save(cv, name, new Vector4(20, 20, 20, 20));
        }

        private static void BuildBarBg()
        {
            var cv = new Canvas(32, 24, 2);
            cv.PaintShade((x, y) => InRoundRect(x, y, 1, 1, 31, 23, 6), (x, y) =>
            {
                float t = Mathf.InverseLerp(1f, 23f, y);
                Color c = Color.Lerp(Navy2, Navy, t);
                float edge = Mathf.Min(Mathf.Min(x - 1, 31 - x), Mathf.Min(y - 1, 23 - y));
                if (edge < 2f) c = Mul(c, 0.7f);
                return c;
            });
            RRectStroke(cv, 1.5f, 1.5f, 30.5f, 22.5f, 5.5f, 2f, WoodDark);
            RRectStroke(cv, 3f, 3f, 29f, 21f, 4.2f, 1f, A(Gold, 0.28f));
            Save(cv, "bar_bg", new Vector4(8, 8, 8, 8));
        }

        private static void BuildBarFill()
        {
            var cv = new Canvas(32, 24, 2);
            cv.PaintShade((x, y) => InRoundRect(x, y, 2, 2, 30, 22, 5), (x, y) =>
            {
                float t = Mathf.InverseLerp(2f, 22f, y);
                float k = Mathf.Lerp(0.78f, 1.0f, t);
                return new Color(k, k, k, 1f);
            });
            cv.Paint((x, y) => InRoundRect(x, y, 5, 16.5f, 27, 19.5f, 1.5f), new Color(1, 1, 1, 0.35f));
            Save(cv, "bar_fill", new Vector4(8, 8, 8, 8));
        }

        // ------------------------------------------------------------------ icons (64x64, transparent)

        private static void InkRRect(Canvas cv, float x0, float y0, float x1, float y1, float r, float o = 2f)
            => RRect(cv, x0 - o, y0 - o, x1 + o, y1 + o, r + o, Ink);
        private static void InkDisc(Canvas cv, float cx, float cy, float r, float o = 2f) => Disc(cv, cx, cy, r + o, Ink);
        private static void InkPoly(Canvas cv, float o, params float[] pts)
        {
            // draw ink by stroking segments thick + join
            int n = pts.Length / 2;
            for (int i = 0; i < n; i++)
            {
                float x0 = pts[i * 2], y0 = pts[i * 2 + 1], x1 = pts[(i + 1) % n * 2], y1 = pts[(i + 1) % n * 2 + 1];
                Capsule(cv, x0, y0, x1, y1, o, Ink);
            }
            Poly(cv, Ink, pts);
        }

        private static void IconHeart()
        {
            var cv = new Canvas(64, 64, 3);
            InkDisc(cv, 23, 39, 11.5f); InkDisc(cv, 41, 39, 11.5f);
            InkPoly(cv, 2.2f, 11.5f, 37f, 52.5f, 37f, 32f, 11f, 32f, 11f);
            Disc(cv, 23, 39, 11.5f, Red); Disc(cv, 41, 39, 11.5f, Red);
            Poly(cv, Red, 11.5f, 37f, 52.5f, 37f, 32f, 11f);
            RRect(cv, 11, 20, 52, 38, 2, Red);
            Disc(cv, 23, 43, 4.5f, A(RedLight, 0.8f));
            Disc(cv, 20.5f, 45f, 2f, A(Color.white, 0.65f));
            SaveIcon(cv, "icon_hp");
        }

        private static void IconMana()
        {
            var cv = new Canvas(64, 64, 3);
            // teardrop: circle + triangle
            InkDisc(cv, 32, 36, 15f); InkPoly(cv, 2.2f, 32f, 57f, 15.5f, 36f, 48.5f, 36f);
            Disc(cv, 32, 36, 15f, Blue);
            Poly(cv, Blue, 32f, 57f, 15.5f, 36f, 48.5f, 36f);
            Disc(cv, 26, 42, 4.5f, A(BlueLight, 0.85f));
            Disc(cv, 24, 44, 2f, A(Color.white, 0.7f));
            Disc(cv, 38, 28, 2.2f, A(BlueLight, 0.6f));
            SaveIcon(cv, "icon_mana");
        }

        private static void IconStamina()
        {
            var cv = new Canvas(64, 64, 3);
            float[] bolt = { 37, 8, 18, 35, 29, 35, 25, 56, 46, 27, 34, 27 };
            InkPoly(cv, 2.2f, bolt);
            Poly(cv, GoldLight, bolt);
            Poly(cv, A(GoldPale, 0.8f), 36, 12, 23, 31, 30, 31, 25, 42);
            SaveIcon(cv, "icon_stamina");
        }

        private static void IconWeight()
        {
            var cv = new Canvas(64, 64, 3);
            InkDisc(cv, 32, 38, 16f);
            Ring(cv, 32, 20, 5f, 10f, Ink);
            Ring(cv, 32, 20, 7f, 10f, Iron);
            Disc(cv, 32, 38, 16f, Iron);
            InkRRect(cv, 18, 8, 46, 14, 3f, 2f);
            RRect(cv, 18, 8, 46, 14, 3f, Mul(Iron, 0.85f));
            // highlight
            cv.Paint((x, y) => InCircle(x, y, 32, 38, 12.5f) && !InCircle(x, y, 34.5f, 40.5f, 12f), A(IronLight, 0.9f));
            Disc(cv, 26, 44, 2.4f, A(Color.white, 0.55f));
            SaveIcon(cv, "icon_weight");
        }

        private static void IconCoin()
        {
            var cv = new Canvas(64, 64, 3);
            InkDisc(cv, 32, 32, 22f, 2.4f);
            Disc(cv, 32, 32, 22f, Gold);
            Disc(cv, 32, 32, 17f, Mul(Gold, 0.86f));
            Ring(cv, 32, 32, 16.2f, 17.8f, A(GoldLight, 0.9f));
            // simple rice/star mark: 4-point star
            float[] star = { 32, 43, 35.5f, 35.5f, 43, 32, 35.5f, 28.5f, 32, 21, 28.5f, 28.5f, 21, 32, 28.5f, 35.5f };
            Poly(cv, GoldPale, star);
            cv.Paint((x, y) => InCircle(x, y, 32, 32, 21f) && !InCircle(x, y, 33.5f, 33.5f, 20.5f), A(GoldLight, 0.75f));
            Disc(cv, 24, 42, 2.2f, A(Color.white, 0.6f));
            SaveIcon(cv, "icon_coin");
        }

        private static void IconSpecial()
        {
            var cv = new Canvas(64, 64, 3);
            float[] gem = { 32, 54, 52, 32, 32, 10, 12, 32 };
            InkPoly(cv, 2.4f, gem);
            Poly(cv, Gold, gem);
            // facets
            Poly(cv, GoldPale, 32, 54, 42, 33, 22, 33);
            Poly(cv, Mul(Gold, 0.78f), 32, 10, 42, 33, 22, 33);
            Poly(cv, Mul(Gold, 0.9f), 32, 54, 52, 32, 42, 33);
            Poly(cv, Mul(Gold, 0.66f), 32, 10, 52, 32, 42, 33);
            Poly(cv, GoldPale, 32, 54, 12, 32, 22, 33);
            Poly(cv, Mul(Gold, 0.7f), 32, 10, 12, 32, 22, 33);
            Poly(cv, A(Color.white, 0.75f), 32, 54, 42, 33, 32, 33);
            Disc(cv, 46, 46, 1.8f, A(GoldPale, 0.95f));
            Disc(cv, 17, 44, 1.5f, A(GoldPale, 0.9f));
            SaveIcon(cv, "icon_special");
        }

        private static void IconRice()
        {
            var cv = new Canvas(64, 64, 3);
            // bowl (half-round) + rice mound
            InkRRect(cv, 10, 14, 54, 34, 10f, 2.2f);
            RRect(cv, 14, 16, 50, 34, 8f, Brown);
            RRect(cv, 14, 16, 50, 21, 5f, Mul(Brown, 0.8f));
            RRect(cv, 20, 20, 44, 24, 2f, Mul(Gold, 0.85f));
            InkDisc(cv, 32, 37, 15f);
            Disc(cv, 32, 37, 15f, Cream);
            // clip lower half of rice above the bowl rim: redraw bowl top lip over it
            RRect(cv, 13, 33, 51, 37, 3f, Brown);
            cv.Paint((x, y) => InRoundRect(x, y, 13, 33, 51, 37, 3) && !InRoundRect(x, y, 15, 34.2f, 49, 36.5f, 2f), Ink);
            // rice grains
            Disc(cv, 26, 42, 2f, Mul(Cream, 0.82f)); Disc(cv, 36, 44, 2f, Mul(Cream, 0.82f)); Disc(cv, 32, 39, 1.8f, Mul(Cream, 0.8f));
            SaveIcon(cv, "icon_rice");
        }

        private static void IconSeeds()
        {
            var cv = new Canvas(64, 64, 3);
            // sprout: stem + two leaves + seed base
            Capsule(cv, 32, 14, 32, 34, 2.6f, Ink);
            Capsule(cv, 32, 14, 32, 34, 1.6f, Olive);
            float[] leafL = { 32, 30, 14, 40, 10, 26, 24, 22 };
            float[] leafR = { 32, 32, 50, 42, 54, 28, 40, 24 };
            InkPoly(cv, 2f, leafL); Poly(cv, OliveLight, leafL);
            InkPoly(cv, 2f, leafR); Poly(cv, Olive, leafR);
            Poly(cv, A(OliveLight, 0.7f), 32, 30, 18, 36, 16, 30, 26, 26);
            InkDisc(cv, 32, 15, 6.5f);
            Disc(cv, 32, 15, 6.5f, Brown);
            Disc(cv, 30, 17, 2f, A(GoldPale, 0.7f));
            SaveIcon(cv, "icon_seeds");
        }

        private static void IconPotion()
        {
            var cv = new Canvas(64, 64, 3);
            // flask: round body + neck + cork
            InkDisc(cv, 32, 30, 16.5f);
            InkRRect(cv, 26, 42, 38, 52, 2f, 2f);
            InkRRect(cv, 24, 50, 40, 57, 3f, 2f);
            Disc(cv, 32, 30, 16.5f, C(0xD6, 0xE6, 0xF0));
            RRect(cv, 27, 44, 37, 52, 1.5f, C(0xD6, 0xE6, 0xF0));
            // liquid lower 60%
            cv.Paint((x, y) => InCircle(x, y, 32, 30, 15f) && y < 31f, Blue);
            cv.Paint((x, y) => InCircle(x, y, 32, 30, 15f) && y < 31f && y > 28.5f, A(BlueLight, 0.8f));
            RRect(cv, 24.5f, 51, 39.5f, 57, 2.5f, Brown);
            RRect(cv, 24.5f, 53, 39.5f, 55, 1f, Mul(Gold, 0.85f));
            Disc(cv, 32, 30, 16.5f, A(C(0xD6, 0xE6, 0xF0), 0.25f));
            cv.Paint((x, y) => InCircle(x, y, 32, 30, 16.5f) && !InCircle(x, y, 32, 30, 16.5f - 1.8f), Ink);
            Disc(cv, 25, 37, 2.6f, A(Color.white, 0.8f));
            SaveIcon(cv, "icon_potion");
        }

        private static void IconBag()
        {
            var cv = new Canvas(64, 64, 3);
            // handle
            Ring(cv, 32, 47, 7f, 11f, Ink);
            Ring(cv, 32, 47, 8.2f, 10.2f, Brown);
            InkRRect(cv, 12, 10, 52, 46, 7f, 2.2f);
            RRect(cv, 12, 10, 52, 46, 7f, Brown);
            // flap
            InkRRect(cv, 12, 30, 52, 46, 6f, 0.6f);
            RRect(cv, 13.2f, 30, 50.8f, 44.8f, 5f, Mul(Brown, 0.72f));
            // buckle
            InkRRect(cv, 28, 24, 36, 33, 2f, 1.6f);
            RRect(cv, 28, 24, 36, 33, 2f, Gold);
            RRect(cv, 30.2f, 26.2f, 33.8f, 30.8f, 1f, Mul(Brown, 0.6f));
            // stitch
            cv.Paint((x, y) => InRoundRect(x, y, 15, 13, 49, 15.2f, 1f), A(GoldPale, 0.5f));
            SaveIcon(cv, "icon_bag");
        }

        private static void IconFloor()
        {
            var cv = new Canvas(64, 64, 3);
            // dungeon stone arch + stairs inside
            InkRRect(cv, 10, 8, 54, 54, 5f, 2.4f);
            RRect(cv, 10, 8, 54, 54, 5f, Stone);
            // inner arch
            cv.Paint((x, y) => InRoundRect(x, y, 18, 12, 46, 46, 14), Ink);
            cv.Paint((x, y) => InRoundRect(x, y, 18, 12, 46, 46, 14), Navy);
            // stairs rising to the right
            RRect(cv, 21, 14, 43, 20, 1.5f, StoneLight);
            RRect(cv, 26, 20, 43, 27, 1.5f, Mul(StoneLight, 0.9f));
            RRect(cv, 31, 27, 43, 35, 1.5f, Mul(StoneLight, 0.8f));
            RRect(cv, 36, 35, 43, 43, 1.5f, Mul(StoneLight, 0.7f));
            // stone blocks highlight
            RRect(cv, 12, 49, 52, 52, 1.5f, A(StoneLight, 0.5f));
            RRect(cv, 12, 10, 16, 50, 1.5f, A(StoneLight, 0.25f));
            SaveIcon(cv, "icon_floor");
        }

        private static void IconClock()
        {
            var cv = new Canvas(64, 64, 3);
            // top crown
            InkRRect(cv, 27, 54, 37, 60, 2f, 0f);
            RRect(cv, 27, 55, 37, 59, 2f, Gold);
            InkDisc(cv, 32, 30, 22f, 2.4f);
            Disc(cv, 32, 30, 22f, Gold);
            Disc(cv, 32, 30, 16.5f, Cream);
            Ring(cv, 32, 30, 16.2f, 17.6f, Mul(Gold, 0.8f));
            // ticks
            for (int i = 0; i < 4; i++)
            {
                float ang = i * Mathf.PI * 0.5f;
                Disc(cv, 32 + Mathf.Sin(ang) * 13f, 30 + Mathf.Cos(ang) * 13f, 1.4f, Ink);
            }
            // hands
            Capsule(cv, 32, 30, 32, 41, 2.1f, Ink);
            Capsule(cv, 32, 30, 41.5f, 26, 1.8f, Ink);
            Disc(cv, 32, 30, 2.8f, Red);
            Disc(cv, 24, 40, 1.8f, A(Color.white, 0.6f));
            SaveIcon(cv, "icon_clock");
        }

        private static void IconSun()
        {
            var cv = new Canvas(64, 64, 3);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI / 4f;
                float x0 = 32 + Mathf.Sin(ang) * 15f, y0 = 32 + Mathf.Cos(ang) * 15f;
                float x1 = 32 + Mathf.Sin(ang) * 24f, y1 = 32 + Mathf.Cos(ang) * 24f;
                Capsule(cv, x0, y0, x1, y1, 3.6f, Ink);
            }
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI / 4f;
                float x0 = 32 + Mathf.Sin(ang) * 16f, y0 = 32 + Mathf.Cos(ang) * 16f;
                float x1 = 32 + Mathf.Sin(ang) * 23f, y1 = 32 + Mathf.Cos(ang) * 23f;
                Capsule(cv, x0, y0, x1, y1, 1.8f, GoldLight);
            }
            InkDisc(cv, 32, 32, 14f, 2.2f);
            Disc(cv, 32, 32, 14f, GoldLight);
            Disc(cv, 27, 37, 4f, GoldPale);
            SaveIcon(cv, "icon_sun");
        }

        private static void IconMoon()
        {
            var cv = new Canvas(64, 64, 3);
            // crescent = big disc minus offset disc; ink via bigger crescent strokes
            System.Func<float, float, bool> crescent = (x, y) => InCircle(x, y, 32, 32, 20f) && !InCircle(x, y, 43, 39, 17f);
            System.Func<float, float, bool> crescentInk = (x, y) => (InCircle(x, y, 32, 32, 22.2f) && !InCircle(x, y, 43, 39, 19.2f));
            cv.Paint(crescentInk, Ink);
            cv.Paint(crescent, GoldPale);
            cv.Paint((x, y) => crescent(x, y) && !InCircle(x, y, 28, 31, 16f), A(GoldLight, 0.8f));
            Disc(cv, 50, 18, 2f, A(GoldPale, 0.95f));
            Disc(cv, 56, 28, 1.5f, A(GoldPale, 0.9f));
            SaveIcon(cv, "icon_moon");
        }

        // ------------------------------------------------------------------ save + importer

        private static void SaveIcon(Canvas cv, string name) => Save(cv, name, Vector4.zero);

        private static void Save(Canvas cv, string name, Vector4 border)
        {
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(ArtDir);
            Texture2D t = cv.ToTexture();
            byte[] png = t.EncodeToPNG();
            Object.DestroyImmediate(t);
            // Canonical runtime copy (Resources.Load<Sprite>("UI/<name>")) + art-folder copy; both
            // imported as Sprite (2D and UI) with the same 9-slice border.
            foreach (string dir in new[] { OutDir, ArtDir })
            {
                string path = dir + "/" + name + ".png";
                File.WriteAllBytes(path, png);
                AssetDatabase.ImportAsset(path);
                ConfigureSprite(path, border);
            }
        }

        private static void ConfigureSprite(string path, Vector4 border)
        {
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogError("[UiThemeArtBuilder] No importer for " + path); return; }
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100f;
            ti.spriteBorder = border;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 256;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.sRGBTexture = true;
            ti.SaveAndReimport();
        }

        [MenuItem("ChromaDemo/Art/UI/Reimport UI Theme Sprites (Sprite 2D/UI + 9-slice)")]
        public static void ReimportExisting()
        {
            string[] names = {
                "panel_parchment", "panel_wood", "panel_slot",
                "button_normal", "button_hover", "button_pressed", "button_disabled",
                "bar_bg", "bar_fill",
                "icon_mana", "icon_stamina", "icon_hp", "icon_weight", "icon_coin", "icon_special",
                "icon_rice", "icon_seeds", "icon_potion", "icon_bag", "icon_floor", "icon_clock", "icon_sun", "icon_moon" };
            foreach (string n in names)
            {
                Vector4 b = Vector4.zero;
                if (n == "panel_parchment" || n == "panel_wood") b = new Vector4(26, 26, 26, 26);
                else if (n == "panel_slot") b = new Vector4(12, 12, 12, 12);
                else if (n.StartsWith("button_")) b = new Vector4(20, 20, 20, 20);
                else if (n == "bar_bg" || n == "bar_fill") b = new Vector4(8, 8, 8, 8);
                foreach (string dir in new[] { OutDir, ArtDir })
                {
                    string p = dir + "/" + n + ".png";
                    if (File.Exists(p)) ConfigureSprite(p, b);
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[UiThemeArtBuilder] Reimported UI theme sprites as Sprite (2D and UI) + 9-slice borders.");
        }

        [MenuItem("ChromaDemo/Art/UI/Rebuild Midnight Harvest UI Sprites")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(OutDir);
            BuildPanelParchment();
            BuildPanelWood();
            BuildPanelSlot();
            BuildButton("button_normal", GoldLight, C(0xC8, 0x92, 0x2F), WoodDark, A(GoldPale, 0.55f), false);
            BuildButton("button_hover", C(0xFB, 0xDB, 0x86), C(0xE0, 0xAC, 0x44), WoodDark, A(Color.white, 0.65f), false);
            BuildButton("button_pressed", C(0xA9, 0x77, 0x24), C(0x7C, 0x55, 0x1A), WoodDeep, A(Color.black, 0f), true);
            BuildButton("button_disabled", C(0x9A, 0x92, 0x84), C(0x74, 0x6D, 0x62), C(0x3A, 0x35, 0x30), A(Color.black, 0f), true);
            BuildBarBg();
            BuildBarFill();
            IconMana(); IconStamina(); IconHeart(); IconWeight(); IconCoin(); IconSpecial();
            IconRice(); IconSeeds(); IconPotion(); IconBag(); IconFloor(); IconClock(); IconSun(); IconMoon();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[UiThemeArtBuilder] Built UI theme sprites in " + OutDir);
        }
    }
}
