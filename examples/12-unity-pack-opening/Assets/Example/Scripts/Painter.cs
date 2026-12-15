using System;
using System.Collections.Generic;
using UnityEngine;

namespace PackOpening
{
    /// <summary>
    /// Paints every texture in the example from code: card faces, the card back, pack art, scenery
    /// and particles. Shapes are signed distance functions, so everything is antialiased and no art
    /// asset ships with the example.
    /// </summary>
    /// <remarks>
    /// Coordinates inside a painting run x right and y up, centred, with the painting's height as 1.
    /// Pixel rectangles on the card are given top-down, the way a layout reads.
    /// </remarks>
    public static class Painter
    {
        public const int CardWidth = 512;
        public const int CardHeight = 716;

        private delegate float Sdf(float x, float y);

        // ---------------------------------------------------------------- canvas

        private sealed class Canvas
        {
            public readonly int W;
            public readonly int H;
            public readonly Color[] Px;

            public Canvas(int w, int h, Color fill)
            {
                W = w;
                H = h;
                Px = new Color[w * h];
                for (var i = 0; i < Px.Length; i++)
                {
                    Px[i] = fill;
                }
            }

            /// <summary>Calls <paramref name="paint"/> for each pixel of a top-down rectangle.</summary>
            public void Each(int x0, int y0, int x1, int y1, Func<int, int, Color, Color> paint)
            {
                for (var y = Math.Max(0, y0); y < Math.Min(H, y1); y++)
                {
                    for (var x = Math.Max(0, x0); x < Math.Min(W, x1); x++)
                    {
                        var i = (H - 1 - y) * W + x;
                        Px[i] = paint(x, y, Px[i]);
                    }
                }
            }

            public Texture2D ToTexture(string name, bool linear = false)
            {
                var texture = new Texture2D(W, H, TextureFormat.RGBA32, true, linear)
                {
                    name = name,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 8,
                    filterMode = FilterMode.Trilinear,
                };
                texture.SetPixels(Px);
                texture.Apply(true, true);
                return texture;
            }
        }

        // ---------------------------------------------------------------- shapes

        private static float Circle(float x, float y, float cx, float cy, float r) =>
            Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        private static float Ring(float x, float y, float cx, float cy, float r, float t) =>
            Mathf.Abs(Circle(x, y, cx, cy, r)) - t;

        private static float Ellipse(float x, float y, float cx, float cy, float rx, float ry, float degrees = 0)
        {
            Rotate(ref x, ref y, cx, cy, degrees);
            var dx = (x - cx) / rx;
            var dy = (y - cy) / ry;
            return (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * Mathf.Min(rx, ry);
        }

        private static float Box(float x, float y, float cx, float cy, float hx, float hy, float degrees = 0, float round = 0)
        {
            Rotate(ref x, ref y, cx, cy, degrees);
            var qx = Mathf.Abs(x - cx) - hx + round;
            var qy = Mathf.Abs(y - cy) - hy + round;
            var outside = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0));
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0) - round;
        }

        private static float Segment(float x, float y, float ax, float ay, float bx, float by, float t)
        {
            float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
            var h = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
            px -= dx * h;
            py -= dy * h;
            return Mathf.Sqrt(px * px + py * py) - t;
        }

        private static float Triangle(float x, float y, float ax, float ay, float bx, float by, float cx, float cy)
        {
            var d = Mathf.Min(Segment(x, y, ax, ay, bx, by, 0),
                Mathf.Min(Segment(x, y, bx, by, cx, cy, 0), Segment(x, y, cx, cy, ax, ay, 0)));
            var s1 = (bx - ax) * (y - ay) - (by - ay) * (x - ax);
            var s2 = (cx - bx) * (y - by) - (cy - by) * (x - bx);
            var s3 = (ax - cx) * (y - cy) - (ay - cy) * (x - cx);
            var inside = (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
            return inside ? -d : d;
        }

        private static void Rotate(ref float x, ref float y, float cx, float cy, float degrees)
        {
            if (degrees == 0)
            {
                return;
            }

            var r = -degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r), dx = x - cx, dy = y - cy;
            x = cx + dx * c - dy * s;
            y = cy + dx * s + dy * c;
        }

        private static float Union(params float[] d)
        {
            var m = d[0];
            for (var i = 1; i < d.Length; i++)
            {
                m = Mathf.Min(m, d[i]);
            }

            return m;
        }

        // ---------------------------------------------------------------- scene

        /// <summary>An ordered list of fills and glows, evaluated per pixel.</summary>
        private sealed class Scene
        {
            private readonly List<(Sdf Shape, Color Color, float Glow)> _layers = new List<(Sdf, Color, float)>();

            public Scene Fill(Sdf shape, Color color)
            {
                _layers.Add((shape, color, 0f));
                return this;
            }

            /// <summary>Additive light falling off over <paramref name="radius"/> outside the shape.</summary>
            public Scene Glow(Sdf shape, Color color, float radius)
            {
                _layers.Add((shape, color, radius));
                return this;
            }

            public Color Shade(float x, float y, Color background, float aa)
            {
                var c = background;
                foreach (var (shape, color, glow) in _layers)
                {
                    var d = shape(x, y);
                    if (glow > 0)
                    {
                        var k = d <= 0 ? 1f : Mathf.Exp(-d / glow);
                        c += color * (k * color.a);
                    }
                    else
                    {
                        var cover = Mathf.Clamp01(0.5f - d / aa) * color.a;
                        c = Color.Lerp(c, new Color(color.r, color.g, color.b, 1f), cover);
                    }
                }

                return c;
            }
        }

        private static float Hash(float x, float y)
        {
            var h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        private static float Noise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx),
                Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
        }

        private static float Fbm(float x, float y)
        {
            float v = 0, a = 0.5f;
            for (var i = 0; i < 4; i++)
            {
                v += a * Noise(x, y);
                x *= 2.03f;
                y *= 2.03f;
                a *= 0.5f;
            }

            return v;
        }

        private static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        private static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        // ---------------------------------------------------------------- paintings

        /// <summary>The background of a painting: a forest at dusk or an open sky.</summary>
        private static Color Backdrop(float x, float y, CardDesign d, bool gloomwood, float seed)
        {
            var t = Mathf.Clamp01(y + 0.5f);
            Color c;
            if (d.Night)
            {
                c = Color.Lerp(Mul(d.Sky, 0.6f), Color.Lerp(d.Sky, Hex(0x3b2a6b), 0.6f), 1 - t);
                var star = Hash(Mathf.Floor(x * 90), Mathf.Floor(y * 90) + seed);
                if (star > 0.985f)
                {
                    c += Color.white * ((star - 0.985f) * 50f);
                }

                c += Hex(0x8070ff) * (Fbm(x * 3 + seed, y * 5) * 0.25f * t);
            }
            else if (gloomwood)
            {
                c = Color.Lerp(Mul(d.Sky, 1.5f), Mul(d.Sky, 0.35f), t);
                c += new Color(0.3f, 0.45f, 0.4f) * (Fbm(x * 4 + seed, y * 2) * 0.35f * (1 - t));
            }
            else
            {
                c = Color.Lerp(Color.Lerp(d.Sky, Hex(0xfff0d0), 0.55f), d.Sky, Mathf.Pow(t, 0.8f));
                var cloud = Fbm(x * 3 + seed, y * 6);
                c = Color.Lerp(c, Color.white, Mathf.Clamp01((cloud - 0.55f) * 3f) * 0.5f);
            }

            return c;
        }

        /// <summary>Ground, trees or cloud banks, painted after the backdrop and before the subject.</summary>
        private static void Scenery(Scene s, CardDesign d, bool gloomwood, float seed)
        {
            if (d.Night)
            {
                s.Glow((x, y) => Circle(x, y, -0.38f, 0.26f, 0.14f), Mul(d.Accent, 0.35f), 0.12f);
                s.Fill((x, y) => Circle(x, y, -0.38f, 0.26f, 0.14f), Color.Lerp(d.Accent, Color.white, 0.7f));
                s.Fill((x, y) => Circle(x, y, -0.33f, 0.29f, 0.12f), Color.Lerp(d.Sky, d.Accent, 0.15f));
            }

            if (gloomwood)
            {
                var far = Mul(d.Sky, 0.55f);
                var near = Mul(d.Sky, 0.18f);
                s.Fill((x, y) => y - (-0.22f + 0.05f * Mathf.Sin(x * 6 + seed) + 0.03f * Mathf.Sin(x * 17)), far);
                for (var i = 0; i < 6; i++)
                {
                    var tx = -0.7f + i * 0.28f + (Hash(i, seed) - 0.5f) * 0.1f;
                    var h = 0.25f + Hash(seed, i) * 0.2f;
                    s.Fill((x, y) => Triangle(x, y, tx - 0.09f, -0.25f, tx + 0.09f, -0.25f, tx, -0.25f + h), far);
                }

                s.Fill((x, y) => Union(Box(x, y, -0.62f, 0f, 0.05f, 0.6f), Box(x, y, 0.64f, 0f, 0.06f, 0.6f)), near);
                s.Fill((x, y) => y - (-0.38f + 0.04f * Mathf.Sin(x * 9 + seed * 2)), near);
                for (var i = 0; i < 9; i++)
                {
                    float fx = (Hash(i, seed * 3) - 0.5f) * 1.3f, fy = (Hash(seed * 5, i) - 0.4f) * 0.8f;
                    s.Glow((x, y) => Circle(x, y, fx, fy, 0.004f), Mul(d.Accent, 0.5f), 0.015f);
                }
            }
            else
            {
                var back = d.Night ? Hex(0x2a2f5a) : Hex(0xffffff, 0.75f);
                var front = d.Night ? Hex(0x1c1f40) : Hex(0xf4f7ff);
                s.Fill((x, y) => Union(Circle(x, y, -0.55f, -0.42f, 0.16f), Circle(x, y, -0.3f, -0.45f, 0.13f),
                    Circle(x, y, 0.45f, -0.4f, 0.18f), Circle(x, y, 0.2f, -0.5f, 0.15f), Box(x, y, 0, -0.55f, 0.8f, 0.07f)), back);
                s.Fill((x, y) => Union(Circle(x, y, -0.42f, -0.55f, 0.12f), Circle(x, y, 0.62f, -0.55f, 0.14f),
                    Circle(x, y, 0.05f, -0.6f, 0.1f), Box(x, y, 0, -0.62f, 0.8f, 0.04f)), front);
                if (!d.Night)
                {
                    s.Glow((x, y) => Circle(x, y, 0.45f, 0.3f, 0.05f), Hex(0xfff2c0, 0.5f), 0.1f);
                }
            }
        }

        private static Sdf Bolt(float x0, float y0, float x1, float y1, int seed)
        {
            var pts = new List<Vector2> { new Vector2(x0, y0) };
            for (var i = 1; i < 6; i++)
            {
                var t = i / 6f;
                pts.Add(new Vector2(Mathf.Lerp(x0, x1, t) + (Hash(i, seed) - 0.5f) * 0.12f, Mathf.Lerp(y0, y1, t)));
            }

            pts.Add(new Vector2(x1, y1));
            return (x, y) =>
            {
                var m = 9f;
                for (var i = 0; i + 1 < pts.Count; i++)
                {
                    m = Mathf.Min(m, Segment(x, y, pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, 0.004f));
                }

                return m;
            };
        }

        /// <summary>The subject of a painting.</summary>
        private static void Subject(Scene s, CardDesign d, bool gloomwood)
        {
            var a = d.Accent;
            var dark = gloomwood ? Hex(0x14120f) : Hex(0x33405a);
            var pale = Hex(0xe8f0ff);

            switch (d.Motif)
            {
                case Motif.Moth:
                {
                    var wing = Hex(0x6b4a7a);
                    s.Glow((x, y) => Circle(x, y, 0, -0.2f, 0.02f), Mul(a, 0.8f), 0.08f);
                    s.Fill((x, y) => Union(Ellipse(x, y, -0.17f, 0.1f, 0.17f, 0.1f, 25), Ellipse(x, y, 0.17f, 0.1f, 0.17f, 0.1f, -25)), wing);
                    s.Fill((x, y) => Union(Ellipse(x, y, -0.12f, -0.06f, 0.1f, 0.07f, -25), Ellipse(x, y, 0.12f, -0.06f, 0.1f, 0.07f, 25)), Mul(wing, 0.75f));
                    s.Glow((x, y) => Union(Circle(x, y, -0.2f, 0.12f, 0.03f), Circle(x, y, 0.2f, 0.12f, 0.03f)), a, 0.02f);
                    s.Fill((x, y) => Ellipse(x, y, 0, 0.02f, 0.035f, 0.14f), dark);
                    s.Fill((x, y) => Union(Segment(x, y, 0, 0.15f, -0.08f, 0.28f, 0.006f), Segment(x, y, 0, 0.15f, 0.08f, 0.28f, 0.006f)), dark);
                    s.Fill((x, y) => Circle(x, y, 0, -0.2f, 0.025f), Color.Lerp(a, Color.white, 0.6f));
                    break;
                }

                case Motif.Toad:
                {
                    var skin = Hex(0x4f6b35);
                    s.Fill((x, y) => Union(Ellipse(x, y, 0, -0.15f, 0.36f, 0.18f), Ellipse(x, y, 0, -0.02f, 0.22f, 0.12f)), skin);
                    s.Fill((x, y) => Ellipse(x, y, 0, -0.22f, 0.3f, 0.08f), Hex(0xa8b070));
                    for (var i = 0; i < 7; i++)
                    {
                        float mx = -0.25f + i * 0.08f, mh = 0.05f + Hash(i, 3) * 0.07f;
                        s.Fill((x, y) => Box(x, y, mx, 0.05f + mh * 0.5f, 0.008f, mh * 0.5f), Hex(0xd8d0b0));
                        s.Fill((x, y) => Ellipse(x, y, mx, 0.05f + mh, 0.03f, 0.018f), i % 2 == 0 ? Hex(0xc84a3a) : Hex(0x7fd0a0));
                    }

                    s.Fill((x, y) => Union(Circle(x, y, -0.15f, -0.03f, 0.055f), Circle(x, y, 0.15f, -0.03f, 0.055f)), Hex(0xe8c440));
                    s.Glow((x, y) => Union(Circle(x, y, -0.15f, -0.03f, 0.05f), Circle(x, y, 0.15f, -0.03f, 0.05f)), Mul(a, 0.25f), 0.03f);
                    s.Fill((x, y) => Union(Box(x, y, -0.15f, -0.03f, 0.04f, 0.012f), Box(x, y, 0.15f, -0.03f, 0.04f, 0.012f)), dark);
                    break;
                }

                case Motif.Mushroom:
                case Motif.Bell:
                {
                    var bell = d.Motif == Motif.Bell;
                    s.Glow((x, y) => Ellipse(x, y, 0, -0.25f, 0.3f, 0.05f), Mul(a, 0.35f), 0.06f);
                    s.Fill((x, y) => Box(x, y, 0, -0.14f, 0.05f, 0.13f, 0, 0.03f), Hex(0xe6dcc0));
                    if (bell)
                    {
                        s.Fill((x, y) => Union(Circle(x, y, 0, 0.14f, 0.14f), Triangle(x, y, -0.22f, -0.05f, 0.22f, -0.05f, 0, 0.2f)), Hex(0xb08a3a));
                        s.Fill((x, y) => Circle(x, y, 0, -0.07f, 0.04f), Hex(0x5a4420));
                        s.Fill((x, y) => Ellipse(x, y, -0.05f, 0.17f, 0.03f, 0.08f, -20), Hex(0xf0d890));
                    }

                    var cap = bell ? Hex(0x7a5aa0) : Hex(0xc8442e);
                    var cy = bell ? 0.3f : 0.03f;
                    var cr = bell ? 0.12f : 0.24f;
                    s.Fill((x, y) => Mathf.Max(Ellipse(x, y, 0, cy, cr, cr * 0.6f), cy - 0.01f - y), cap);
                    for (var i = 0; i < 5; i++)
                    {
                        float sx = (i - 2) * cr * 0.38f, sy = cy + 0.03f + (i % 2) * cr * 0.2f;
                        s.Fill((x, y) => Circle(x, y, sx, sy, cr * 0.09f), Hex(0xf4ead0));
                    }

                    for (var i = 0; i < 2; i++)
                    {
                        var side = i == 0 ? -1 : 1;
                        s.Fill((x, y) => Box(x, y, side * 0.38f, -0.22f, 0.015f, 0.05f), Hex(0xe6dcc0));
                        s.Fill((x, y) => Mathf.Max(Ellipse(x, y, side * 0.38f, -0.17f, 0.07f, 0.045f), -0.17f - y), Mul(cap, 0.8f));
                    }

                    s.Glow((x, y) => Union(Circle(x, y, -0.02f, -0.1f, 0.01f), Circle(x, y, 0.025f, -0.1f, 0.01f)), a, 0.01f);
                    break;
                }

                case Motif.Fox:
                {
                    var spirit = Color.Lerp(a, Color.white, 0.3f);
                    for (var i = 0; i < 14; i++)
                    {
                        var t = i / 13f;
                        float ang = t * 4.2f, rad = 0.06f + t * 0.24f, px = 0.12f + Mathf.Cos(ang) * rad, py = -0.02f + Mathf.Sin(ang) * rad * 0.8f;
                        s.Glow((x, y) => Circle(x, y, px, py, 0.03f * (1 - t * 0.6f)), Mul(a, 0.3f), 0.03f);
                    }

                    s.Fill((x, y) => Ellipse(x, y, -0.05f, -0.12f, 0.17f, 0.1f), Mul(spirit, 0.6f));
                    s.Fill((x, y) => Circle(x, y, -0.2f, 0.03f, 0.09f), Mul(spirit, 0.7f));
                    s.Fill((x, y) => Union(Triangle(x, y, -0.28f, 0.06f, -0.22f, 0.1f, -0.27f, 0.2f), Triangle(x, y, -0.17f, 0.1f, -0.11f, 0.06f, -0.12f, 0.2f)), Mul(spirit, 0.7f));
                    s.Fill((x, y) => Triangle(x, y, -0.27f, 0.0f, -0.13f, 0.0f, -0.2f, -0.08f), Mul(spirit, 0.9f));
                    s.Glow((x, y) => Union(Circle(x, y, -0.24f, 0.04f, 0.012f), Circle(x, y, -0.16f, 0.04f, 0.012f)), a, 0.015f);
                    break;
                }

                case Motif.Stag:
                {
                    var body = Mul(d.Sky, 0.5f);
                    s.Fill((x, y) => Union(Ellipse(x, y, 0, -0.25f, 0.14f, 0.15f), Box(x, y, 0, -0.06f, 0.06f, 0.12f, 0, 0.04f)), body);
                    s.Fill((x, y) => Ellipse(x, y, 0, 0.08f, 0.07f, 0.11f), body);
                    for (var side = -1; side <= 1; side += 2)
                    {
                        var k = side;
                        s.Fill((x, y) => Union(
                            Segment(x, y, k * 0.04f, 0.16f, k * 0.14f, 0.34f, 0.01f),
                            Segment(x, y, k * 0.14f, 0.34f, k * 0.12f, 0.46f, 0.008f),
                            Segment(x, y, k * 0.09f, 0.25f, k * 0.22f, 0.3f, 0.008f),
                            Segment(x, y, k * 0.14f, 0.34f, k * 0.27f, 0.42f, 0.008f),
                            Segment(x, y, k * 0.12f, 0.31f, k * 0.04f, 0.42f, 0.007f)), Hex(0xd8d0c0));
                    }

                    s.Glow((x, y) => Circle(x, y, 0, -0.2f, 0.035f), a, 0.06f);
                    s.Fill((x, y) => Circle(x, y, 0, -0.2f, 0.02f), Color.Lerp(a, Color.white, 0.7f));
                    s.Glow((x, y) => Union(Circle(x, y, -0.03f, 0.1f, 0.008f), Circle(x, y, 0.03f, 0.1f, 0.008f)), a, 0.01f);
                    break;
                }

                case Motif.Spider:
                {
                    var silk = Hex(0xd0e8ff, 0.7f);
                    s.Fill((x, y) =>
                    {
                        var m = 9f;
                        for (var i = 0; i < 10; i++)
                        {
                            var ang = i * Mathf.PI / 5;
                            m = Mathf.Min(m, Segment(x, y, 0, 0.02f, Mathf.Cos(ang) * 0.7f, 0.02f + Mathf.Sin(ang) * 0.7f, 0.002f));
                        }

                        for (var r = 1; r <= 5; r++)
                        {
                            m = Mathf.Min(m, Ring(x, y, 0, 0.02f, r * 0.085f, 0.002f));
                        }

                        return m;
                    }, silk);
                    s.Glow((x, y) => Ring(x, y, 0, 0.02f, 0.255f, 0.001f), Mul(a, 0.25f), 0.01f);
                    for (var i = 0; i < 8; i++)
                    {
                        var side = i < 4 ? -1 : 1;
                        float ang = (i % 4 - 1.5f) * 0.45f, ex = side * Mathf.Cos(ang) * 0.16f, ey = 0.02f + Mathf.Sin(ang) * 0.16f;
                        s.Fill((x, y) => Union(Segment(x, y, 0, 0.02f, ex * 0.6f, ey + 0.06f, 0.006f), Segment(x, y, ex * 0.6f, ey + 0.06f, ex, ey - 0.05f, 0.005f)), dark);
                    }

                    s.Fill((x, y) => Union(Circle(x, y, 0, 0.0f, 0.06f), Circle(x, y, 0, 0.08f, 0.035f)), dark);
                    s.Glow((x, y) => Union(Circle(x, y, -0.012f, 0.09f, 0.006f), Circle(x, y, 0.012f, 0.09f, 0.006f), Circle(x, y, 0, 0.1f, 0.004f)), a, 0.008f);
                    break;
                }

                case Motif.Tree:
                {
                    var bark = Hex(0x3d2e20);
                    var leaf = Hex(0x2f5a2a);
                    s.Fill((x, y) => Union(
                        Segment(x, y, 0, -0.3f, -0.28f, -0.45f, 0.02f), Segment(x, y, 0, -0.3f, 0.3f, -0.46f, 0.02f),
                        Segment(x, y, 0, -0.3f, -0.14f, -0.5f, 0.015f), Segment(x, y, 0, -0.3f, 0.16f, -0.5f, 0.015f)), bark);
                    s.Fill((x, y) => Union(Box(x, y, 0, -0.1f, 0.08f, 0.22f, 0, 0.03f), Triangle(x, y, -0.14f, -0.33f, 0.14f, -0.33f, 0, -0.05f)), bark);
                    s.Fill((x, y) => Union(Circle(x, y, -0.18f, 0.2f, 0.16f), Circle(x, y, 0.18f, 0.22f, 0.15f), Circle(x, y, 0, 0.3f, 0.18f), Circle(x, y, -0.3f, 0.08f, 0.1f), Circle(x, y, 0.3f, 0.1f, 0.1f)), leaf);
                    s.Fill((x, y) => Union(Circle(x, y, -0.1f, 0.32f, 0.07f), Circle(x, y, 0.2f, 0.28f, 0.06f)), Hex(0x4a7a3a));
                    s.Glow((x, y) => Union(Ellipse(x, y, -0.035f, -0.05f, 0.02f, 0.01f), Ellipse(x, y, 0.035f, -0.05f, 0.02f, 0.01f)), a, 0.02f);
                    for (var i = 0; i < 6; i++)
                    {
                        float bx = -0.3f + i * 0.12f, by = 0.1f + Hash(i, 9) * 0.25f;
                        s.Glow((x, y) => Circle(x, y, bx, by, 0.006f), Mul(a, 0.6f), 0.012f);
                    }

                    break;
                }

                case Motif.Owl:
                {
                    var feather = d.Night ? Hex(0x9aa8e0) : Hex(0x6a5038);
                    var belly = d.Night ? Hex(0xd0d8ff) : Hex(0xb8986a);
                    s.Fill((x, y) => Box(x, y, 0, -0.33f, 0.45f, 0.025f, -4, 0.02f), Hex(0x3a2a1a));
                    s.Fill((x, y) => Union(Ellipse(x, y, 0, -0.1f, 0.19f, 0.25f), Ellipse(x, y, 0, 0.12f, 0.17f, 0.13f)), feather);
                    s.Fill((x, y) => Union(Triangle(x, y, -0.17f, 0.16f, -0.08f, 0.22f, -0.18f, 0.32f), Triangle(x, y, 0.17f, 0.16f, 0.08f, 0.22f, 0.18f, 0.32f)), feather);
                    s.Fill((x, y) => Ellipse(x, y, 0, -0.14f, 0.12f, 0.17f), belly);
                    for (var i = 0; i < 4; i++)
                    {
                        var vy = -0.05f - i * 0.06f;
                        s.Fill((x, y) => Mathf.Max(Ring(x, y, 0, vy + 0.05f, 0.05f, 0.004f), y - vy - 0.03f), Mul(feather, 0.8f));
                    }

                    s.Fill((x, y) => Union(Ellipse(x, y, -0.2f, -0.08f, 0.06f, 0.18f, -12), Ellipse(x, y, 0.2f, -0.08f, 0.06f, 0.18f, 12)), Mul(feather, 0.8f));
                    s.Glow((x, y) => Union(Circle(x, y, -0.075f, 0.12f, 0.055f), Circle(x, y, 0.075f, 0.12f, 0.055f)), Mul(a, 0.5f), 0.04f);
                    s.Fill((x, y) => Union(Circle(x, y, -0.075f, 0.12f, 0.055f), Circle(x, y, 0.075f, 0.12f, 0.055f)), Color.Lerp(a, Color.white, 0.25f));
                    s.Fill((x, y) => Union(Circle(x, y, -0.075f, 0.12f, 0.025f), Circle(x, y, 0.075f, 0.12f, 0.025f)), Hex(0x101010));
                    s.Fill((x, y) => Triangle(x, y, -0.02f, 0.08f, 0.02f, 0.08f, 0, 0.03f), Hex(0xd0a040));
                    if (d.Night)
                    {
                        s.Glow((x, y) => Ring(x, y, 0, 0.05f, 0.34f, 0.002f), Mul(a, 0.4f), 0.02f);
                    }

                    break;
                }

                case Motif.Lantern:
                {
                    s.Fill((x, y) => Ring(x, y, 0, 0.24f, 0.07f, 0.01f), Hex(0x8a7040));
                    s.Glow((x, y) => Ellipse(x, y, 0, -0.02f, 0.08f, 0.13f), a, 0.12f);
                    s.Fill((x, y) => Ellipse(x, y, 0, -0.02f, 0.08f, 0.13f), Color.Lerp(a, Color.white, 0.6f));
                    s.Fill((x, y) => Union(Box(x, y, 0, 0.14f, 0.12f, 0.025f, 0, 0.01f), Box(x, y, 0, -0.18f, 0.12f, 0.025f, 0, 0.01f),
                        Box(x, y, -0.1f, -0.02f, 0.008f, 0.14f), Box(x, y, 0.1f, -0.02f, 0.008f, 0.14f)), Hex(0x5a4a2a));
                    break;
                }

                case Motif.Kite:
                {
                    var red = Hex(0xd84a30);
                    s.Fill((x, y) =>
                    {
                        var m = 9f;
                        for (var i = 0; i < 6; i++)
                        {
                            float t0 = i / 6f, t1 = (i + 1) / 6f;
                            m = Mathf.Min(m, Segment(x, y, -0.05f - t0 * 0.4f, -0.12f - Mathf.Sin(t0 * 9) * 0.06f - t0 * 0.2f,
                                -0.05f - t1 * 0.4f, -0.12f - Mathf.Sin(t1 * 9) * 0.06f - t1 * 0.2f, 0.004f));
                        }

                        return m;
                    }, Hex(0xf0e0c0));
                    for (var i = 1; i <= 3; i++)
                    {
                        var t = i / 4f;
                        float bx = -0.05f - t * 0.4f, by = -0.12f - Mathf.Sin(t * 9) * 0.06f - t * 0.2f;
                        s.Fill((x, y) => Union(Triangle(x, y, bx, by, bx - 0.04f, by + 0.03f, bx - 0.04f, by - 0.03f), Triangle(x, y, bx, by, bx + 0.04f, by + 0.03f, bx + 0.04f, by - 0.03f)), i % 2 == 0 ? red : Hex(0xf0c040));
                    }

                    s.Fill((x, y) => Union(Triangle(x, y, 0.1f, 0.35f, -0.12f, 0.08f, 0.32f, 0.08f), Triangle(x, y, -0.12f, 0.08f, 0.32f, 0.08f, 0.05f, -0.15f)), red);
                    s.Fill((x, y) => Union(Triangle(x, y, 0.1f, 0.35f, 0.1f, 0.08f, 0.32f, 0.08f), Triangle(x, y, -0.12f, 0.08f, 0.1f, 0.08f, 0.05f, -0.15f)), Hex(0xf0c040));
                    s.Fill((x, y) => Union(Segment(x, y, 0.1f, 0.35f, 0.05f, -0.15f, 0.004f), Segment(x, y, -0.12f, 0.08f, 0.32f, 0.08f, 0.004f)), Hex(0x6a3020));
                    s.Glow((x, y) => Circle(x, y, 0.14f, 0.18f, 0.012f), a, 0.015f);
                    break;
                }

                case Motif.Ram:
                {
                    s.Fill((x, y) => Union(Circle(x, y, -0.15f, -0.05f, 0.14f), Circle(x, y, 0.05f, 0.0f, 0.16f), Circle(x, y, 0.22f, -0.08f, 0.12f), Circle(x, y, -0.02f, -0.15f, 0.14f)), Hex(0xfafcff));
                    s.Fill((x, y) => Union(Circle(x, y, -0.1f, 0.02f, 0.08f), Circle(x, y, 0.12f, 0.06f, 0.07f)), Hex(0xe2e8f4));
                    s.Fill((x, y) => Union(Box(x, y, -0.12f, -0.3f, 0.02f, 0.07f), Box(x, y, 0.12f, -0.3f, 0.02f, 0.07f)), Hex(0x404858));
                    s.Fill((x, y) => Ellipse(x, y, -0.3f, 0.03f, 0.07f, 0.1f, 15), Hex(0x404858));
                    s.Fill((x, y) => Mathf.Max(Ring(x, y, -0.27f, 0.08f, 0.07f, 0.018f), -(x + 0.27f)), Hex(0xd8b060));
                    s.Glow((x, y) => Circle(x, y, -0.32f, 0.04f, 0.01f), a, 0.01f);
                    s.Glow((x, y) => Union(Segment(x, y, 0.0f, -0.32f, -0.03f, -0.42f, 0.002f), Segment(x, y, 0.1f, -0.33f, 0.08f, -0.44f, 0.002f)), Hex(0x80b0ff, 0.6f), 0.006f);
                    break;
                }

                case Motif.Skiff:
                case Motif.Balloon:
                {
                    var skiff = d.Motif == Motif.Skiff;
                    var envelope = skiff ? Hex(0xe8c050) : Hex(0xd04a50);
                    var by = skiff ? 0.25f : 0.15f;
                    var br = skiff ? 0.14f : 0.2f;
                    s.Fill((x, y) =>
                    {
                        var ang = Mathf.Atan2(y - by, x);
                        return Mathf.Max(Ellipse(x, y, 0, by, br, br * 1.1f), Mathf.Sin(ang * 8) > 0 ? -1 : 1);
                    }, Mul(envelope, 0.8f));
                    s.Fill((x, y) => Mathf.Max(Ellipse(x, y, 0, by, br, br * 1.1f), -Mathf.Sin(Mathf.Atan2(y - by, x) * 8)), envelope);
                    var basketY = skiff ? -0.12f : -0.22f;
                    s.Fill((x, y) => Union(Segment(x, y, -br * 0.7f, by - br * 0.7f, -0.06f, basketY + 0.04f, 0.003f), Segment(x, y, br * 0.7f, by - br * 0.7f, 0.06f, basketY + 0.04f, 0.003f)), Hex(0x5a4030));
                    if (skiff)
                    {
                        s.Fill((x, y) => Triangle(x, y, 0.02f, 0.0f, 0.02f, 0.2f, 0.18f, 0.0f), Hex(0xf4ecd8));
                        s.Fill((x, y) => Mathf.Max(Ellipse(x, y, 0, -0.05f, 0.3f, 0.12f), y + 0.05f), Hex(0x7a5030));
                        s.Fill((x, y) => Box(x, y, 0.0f, 0.05f, 0.006f, 0.1f), Hex(0x5a4030));
                    }
                    else
                    {
                        s.Fill((x, y) => Box(x, y, 0, basketY, 0.07f, 0.05f, 0, 0.01f), Hex(0x8a6030));
                        s.Fill((x, y) => Circle(x, y, 0.0f, basketY + 0.08f, 0.035f), Hex(0xf0c8a0));
                        s.Fill((x, y) => Triangle(x, y, -0.035f, basketY + 0.1f, 0.035f, basketY + 0.1f, 0, basketY + 0.18f), Hex(0x3060c0));
                    }

                    s.Glow((x, y) => Circle(x, y, 0, by - br * 0.95f, 0.01f), a, 0.03f);
                    break;
                }

                case Motif.Gull:
                case Motif.Roc:
                {
                    var roc = d.Motif == Motif.Roc;
                    var body = roc ? Hex(0x30364a) : Hex(0xc89040);
                    var wing = roc ? Hex(0x48506a) : Hex(0xe0b060);
                    if (roc)
                    {
                        s.Glow(Bolt(-0.5f, 0.5f, -0.25f, -0.5f, 3), Mul(a, 0.6f), 0.02f);
                        s.Glow(Bolt(0.45f, 0.5f, 0.3f, -0.45f, 7), Mul(a, 0.6f), 0.02f);
                    }

                    s.Fill((x, y) => Union(Triangle(x, y, -0.05f, 0.02f, -0.55f, 0.28f, -0.3f, -0.02f), Triangle(x, y, 0.05f, 0.02f, 0.55f, 0.28f, 0.3f, -0.02f)), wing);
                    s.Fill((x, y) => Union(Triangle(x, y, -0.3f, -0.02f, -0.55f, 0.28f, -0.45f, 0.05f), Triangle(x, y, 0.3f, -0.02f, 0.55f, 0.28f, 0.45f, 0.05f)), Mul(wing, 0.75f));
                    s.Fill((x, y) => Union(Ellipse(x, y, 0, -0.02f, 0.07f, 0.16f), Circle(x, y, 0, 0.14f, 0.06f), Triangle(x, y, -0.06f, -0.15f, 0.06f, -0.15f, 0, -0.28f)), body);
                    s.Fill((x, y) => Triangle(x, y, -0.02f, 0.13f, 0.02f, 0.13f, 0, 0.06f), Hex(0xe0a030));
                    if (!roc)
                    {
                        s.Fill((x, y) => Ring(x, y, 0, -0.03f, 0.04f, 0.008f), Hex(0x8a5a20));
                    }

                    s.Glow((x, y) => Union(Circle(x, y, -0.025f, 0.16f, 0.008f), Circle(x, y, 0.025f, 0.16f, 0.008f)), a, 0.012f);
                    break;
                }

                case Motif.Windmill:
                {
                    s.Fill((x, y) => Union(Triangle(x, y, -0.13f, -0.4f, 0.13f, -0.4f, 0, 0.12f), Box(x, y, 0, -0.32f, 0.12f, 0.08f)), Hex(0x9a7a5a));
                    s.Fill((x, y) => Union(Box(x, y, -0.07f, -0.45f, 0.025f, 0.06f), Box(x, y, 0.07f, -0.45f, 0.025f, 0.06f), Segment(x, y, -0.1f, -0.15f, -0.24f, -0.28f, 0.02f), Segment(x, y, 0.1f, -0.15f, 0.24f, -0.28f, 0.02f)), Hex(0x6a5038));
                    for (var i = 0; i < 4; i++)
                    {
                        var ang = 20 + i * 90;
                        float rx = Mathf.Cos(ang * Mathf.Deg2Rad) * 0.17f, ry = Mathf.Sin(ang * Mathf.Deg2Rad) * 0.17f;
                        s.Fill((x, y) => Box(x, y, rx, 0.1f + ry, 0.15f, 0.04f, ang), Hex(0xf0e8d0));
                        s.Fill((x, y) => Box(x, y, rx, 0.1f + ry, 0.15f, 0.005f, ang), Hex(0x6a5038));
                    }

                    s.Fill((x, y) => Circle(x, y, 0, 0.1f, 0.03f), Hex(0x5a4030));
                    s.Glow((x, y) => Union(Circle(x, y, -0.04f, -0.05f, 0.012f), Circle(x, y, 0.04f, -0.05f, 0.012f)), a, 0.015f);
                    break;
                }

                case Motif.Airship:
                {
                    var hull = Hex(0x4a4e5e);
                    s.Glow((x, y) => Triangle(x, y, -0.3f, -0.12f, -0.6f, -0.5f, -0.1f, -0.5f), Hex(0xfff0c0, 0.08f), 0.05f);
                    s.Fill((x, y) => Union(Triangle(x, y, 0.38f, 0.0f, 0.55f, 0.12f, 0.52f, 0.0f), Triangle(x, y, 0.38f, 0.0f, 0.55f, -0.12f, 0.52f, 0.0f)), Mul(hull, 0.8f));
                    s.Fill((x, y) => Ellipse(x, y, 0, 0.02f, 0.45f, 0.14f), hull);
                    s.Fill((x, y) => Ellipse(x, y, -0.05f, 0.06f, 0.38f, 0.05f), Hex(0x6a7080));
                    s.Fill((x, y) => Box(x, y, -0.05f, -0.16f, 0.16f, 0.04f, 0, 0.015f), Hex(0x6a4a30));
                    for (var i = 0; i < 6; i++)
                    {
                        var wx = -0.22f + i * 0.07f;
                        s.Glow((x, y) => Circle(x, y, wx, -0.16f, 0.008f), a, 0.01f);
                    }

                    s.Glow((x, y) => Circle(x, y, -0.3f, -0.12f, 0.012f), Hex(0xfff0c0), 0.02f);
                    break;
                }

                case Motif.Whale:
                {
                    var skin = d.Night ? Hex(0x3a3a7a) : Hex(0x4a6a9a);
                    if (d.Night)
                    {
                        s.Glow(Bolt(-0.2f, 0.5f, -0.05f, 0.1f, 5), a, 0.025f);
                        s.Glow(Bolt(0.35f, 0.5f, 0.5f, 0.0f, 11), Mul(a, 0.7f), 0.02f);
                    }

                    s.Fill((x, y) => Union(Triangle(x, y, 0.36f, 0.0f, 0.55f, 0.12f, 0.5f, -0.02f), Triangle(x, y, 0.36f, 0.0f, 0.58f, -0.1f, 0.5f, 0.02f)), skin);
                    s.Fill((x, y) => Ellipse(x, y, -0.02f, -0.02f, 0.42f, 0.15f, -4), skin);
                    s.Fill((x, y) => Mathf.Max(Ellipse(x, y, -0.06f, -0.06f, 0.36f, 0.1f, -4), y + 0.06f), d.Night ? Hex(0x8a8ad0) : Hex(0xc8d8ec));
                    for (var i = 0; i < 6; i++)
                    {
                        var gx = -0.3f + i * 0.04f;
                        s.Fill((x, y) => Segment(x, y, gx, -0.1f, gx + 0.03f, -0.13f, 0.003f), Mul(skin, 0.8f));
                    }

                    for (var i = 0; i < 5; i++)
                    {
                        float hx = -0.12f + i * 0.07f, hy = 0.12f + Mathf.Sin(i) * 0.01f;
                        s.Fill((x, y) => Union(Box(x, y, hx, hy, 0.02f, 0.018f), Triangle(x, y, hx - 0.026f, hy + 0.016f, hx + 0.026f, hy + 0.016f, hx, hy + 0.045f)), i % 2 == 0 ? Hex(0xf0e0c0) : Hex(0xd8c8a8));
                        s.Glow((x, y) => Box(x, y, hx, hy, 0.006f, 0.006f), Mul(a, 0.6f), 0.008f);
                    }

                    s.Glow((x, y) => Circle(x, y, -0.32f, 0.0f, 0.012f), a, 0.015f);
                    break;
                }
            }
        }

        /// <summary>Paints a scene into a top-down pixel rectangle of the canvas.</summary>
        private static void Paint(Canvas canvas, int x0, int y0, int x1, int y1, CardDesign d, bool gloomwood, float seed, float holo)
        {
            var scene = new Scene();
            Scenery(scene, d, gloomwood, seed);
            Subject(scene, d, gloomwood);
            float h = y1 - y0, w = x1 - x0, aa = 1.5f / h;
            canvas.Each(x0, y0, x1, y1, (px, py, _) =>
            {
                float x = (px - x0 - w * 0.5f) / h, y = (h * 0.5f - (py - y0)) / h;
                var c = scene.Shade(x, y, Backdrop(x, y, d, gloomwood, seed), aa);
                c.a = holo;
                return c;
            });
        }

        // ---------------------------------------------------------------- cards

        public static Color RarityColor(int rank) => rank switch
        {
            0 => new Color(0.72f, 0.75f, 0.78f),
            1 => new Color(0.55f, 0.78f, 0.95f),
            2 => new Color(1.00f, 0.76f, 0.30f),
            3 => new Color(1.00f, 0.42f, 0.18f),
            _ => new Color(0.95f, 0.45f, 1.00f),
        };

        private static void Plate(Canvas c, int x0, int y0, int x1, int y1, Color fill, Color line, float holo)
        {
            c.Each(x0, y0, x1, y1, (x, y, _) =>
            {
                var edge = Mathf.Min(Mathf.Min(x - x0, x1 - 1 - x), Mathf.Min(y - y0, y1 - 1 - y));
                var shade = 1f - 0.25f * (y - y0) / (y1 - y0);
                var col = edge < 2 ? line : Mul(fill, shade);
                col.a = holo;
                return col;
            });
        }

        /// <summary>A card face: frame by rarity, painting by design. Alpha is the holo mask.</summary>
        public static Texture2D CardFace(string id, CardDesign d, int rank, bool foil, bool gloomwood)
        {
            var metal = RarityColor(rank);
            var c = new Canvas(CardWidth, CardHeight, Color.black);
            var seed = id.Length * 3.7f + id[0];
            var frameHolo = rank >= 2 || foil ? 1f : 0.35f;

            c.Each(0, 0, CardWidth, CardHeight, (x, y, _) =>
            {
                var g = 0.55f + 0.45f * Mathf.Sin((x + y) * 0.035f) * 0.3f + 0.25f * (1 - y / (float)CardHeight);
                var col = Mul(Color.Lerp(metal, Color.white, 0.15f), g);
                if (rank >= 4)
                {
                    col = Color.Lerp(col, Color.HSVToRGB(Mathf.Repeat((x + y) / 700f, 1f), 0.35f, 1f), 0.5f);
                }

                var border = Mathf.Min(Mathf.Min(x, CardWidth - 1 - x), Mathf.Min(y, CardHeight - 1 - y));
                if (border < 10)
                {
                    col = Mul(col, 0.25f + border * 0.05f);
                }
                else if (border >= 15 && border < 17)
                {
                    col = Mul(col, 0.45f);
                }

                col.a = frameHolo;
                return col;
            });

            var plate = gloomwood ? Hex(0x16201c) : Hex(0x1a2440);
            var line = Color.Lerp(metal, Color.white, 0.4f);
            Plate(c, 26, 26, 486, 84, plate, line, 0.15f);
            Plate(c, 32, 92, 480, 414, Color.black, line, 0.15f);
            Paint(c, 34, 94, 478, 412, d, gloomwood, seed, foil || rank >= 4 ? 1f : 0f);
            Plate(c, 26, 422, 486, 464, plate, line, 0.15f);
            Plate(c, 34, 472, 478, 650, gloomwood ? Hex(0x2a2a20) : Hex(0x283048), Mul(line, 0.7f), 0.08f);

            // Rarity gem in the type bar.
            c.Each(446, 427, 480, 461, (x, y, prev) =>
            {
                var r = Mathf.Sqrt((x - 463) * (x - 463) + (y - 444) * (y - 444));
                if (r > 13)
                {
                    return prev;
                }

                var col = rank >= 4 ? Color.HSVToRGB(Mathf.Repeat(Mathf.Atan2(y - 444, x - 463) / 6.28f, 1f), 0.6f, 1f) : metal;
                col = Color.Lerp(col, Color.white, Mathf.Clamp01(1 - Mathf.Sqrt((x - 459) * (x - 459) + (y - 439) * (y - 439)) / 6f));
                col = r > 11 ? Mul(col, 0.4f) : col;
                col.a = 1f;
                return col;
            });

            return c.ToTexture(id);
        }

        /// <summary>The one card back every printing shares.</summary>
        public static Texture2D CardBack()
        {
            var c = new Canvas(CardWidth, CardHeight, Color.black);
            var gold = Hex(0xd8b060);
            c.Each(0, 0, CardWidth, CardHeight, (px, py, _) =>
            {
                float x = (px - CardWidth * 0.5f) / CardHeight, y = (CardHeight * 0.5f - py) / CardHeight;
                var r = Mathf.Sqrt(x * x + y * y);
                var ang = Mathf.Atan2(y, x);
                var col = Color.Lerp(Hex(0x2a1a5a), Hex(0x0a0a20), r * 1.6f);
                var guilloche = Mathf.Abs(Mathf.Sin(ang * 12 + Mathf.Sin(r * 40) * 1.5f));
                col += Hex(0x4040a0) * (Mathf.Pow(1 - guilloche, 12) * 0.5f * (1 - r));
                float holo = 0.4f;

                var star = r - (0.11f + 0.05f * Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 4)), 6));
                var ring = Mathf.Abs(r - 0.2f) - 0.006f;
                var ring2 = Mathf.Abs(r - 0.23f) - 0.002f;
                var shape = Mathf.Min(star, Mathf.Min(ring, ring2));
                var cover = Mathf.Clamp01(0.5f - shape * CardHeight / 1.5f);
                col = Color.Lerp(col, Color.Lerp(gold, Color.white, Mathf.Clamp01(0.15f - star * 4)), cover);
                holo = Mathf.Lerp(holo, 1f, cover);

                var border = Mathf.Min(Mathf.Min(px, CardWidth - 1 - px), Mathf.Min(py, CardHeight - 1 - py));
                if (border < 22)
                {
                    col = Mul(gold, 0.35f + 0.5f * Mathf.Sin(border * 0.3f) * 0.5f + 0.25f);
                    holo = 1f;
                }
                else if (border < 26 || (border >= 34 && border < 36))
                {
                    col = gold;
                    holo = 1f;
                }

                col.a = holo;
                return col;
            });
            return c.ToTexture("card-back");
        }

        /// <summary>The printed wrapper of a booster. Alpha drives the foil's rainbow.</summary>
        public static Texture2D PackArt(bool gloomwood)
        {
            const int w = 512, h = 768;
            var c = new Canvas(w, h, Color.black);
            var main = gloomwood ? Hex(0x1d4a3a) : Hex(0x2d5aa8);
            var deep = gloomwood ? Hex(0x081a14) : Hex(0x0c1c48);
            var trim = gloomwood ? Hex(0xd8b060) : Hex(0xf0d890);
            c.Each(0, 0, w, h, (px, py, _) =>
            {
                float x = (px - w * 0.5f) / h, y = (h * 0.45f - py) / h;
                var r = Mathf.Sqrt(x * x + y * y);
                var col = Color.Lerp(main, deep, r * 1.8f);
                var rays = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.Atan2(y, x) * 14)), 30);
                col += Mul(main, rays * 0.6f);
                var holo = 0.55f + rays * 0.45f;

                if (py < 40 || py > h - 40)
                {
                    var crimp = Mathf.Abs(Mathf.Repeat(px * 0.25f, 2f) - 1f);
                    col = Mul(Color.Lerp(trim, Color.white, 0.2f), 0.5f + crimp * 0.5f);
                    holo = 1f;
                }
                else if (py < 46 || py > h - 46)
                {
                    col = trim;
                }

                col.a = holo;
                return col;
            });

            var design = gloomwood ? CardDesigns.For("morrowgaze") : CardDesigns.For("zephyra");
            var window = new Canvas(300, 300, Color.clear);
            Paint(window, 0, 0, 300, 300, design, gloomwood, 4f, 0.6f);
            c.Each(106, 180, 406, 480, (px, py, prev) =>
            {
                float dx = px - 256, dy = py - 330, r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 150)
                {
                    return prev;
                }

                if (r > 140)
                {
                    var t = trim;
                    t.a = 1f;
                    return t;
                }

                return window.Px[(299 - (py - 180)) * 300 + (px - 106)];
            });

            return c.ToTexture(gloomwood ? "pack-gloomwood" : "pack-skyreach");
        }

        // ---------------------------------------------------------------- scenery & particles

        /// <summary>A soft round particle.</summary>
        public static Texture2D Dot()
        {
            const int s = 64;
            var c = new Canvas(s, s, Color.clear);
            c.Each(0, 0, s, s, (x, y, _) =>
            {
                float dx = (x - 31.5f) / 32f, dy = (y - 31.5f) / 32f;
                var k = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
                return new Color(1, 1, 1, k * k * (0.6f + 0.4f * k));
            });
            return c.ToTexture("dot");
        }

        /// <summary>A four-pointed glint for sparks.</summary>
        public static Texture2D Glint()
        {
            const int s = 64;
            var c = new Canvas(s, s, Color.clear);
            c.Each(0, 0, s, s, (x, y, _) =>
            {
                float dx = Mathf.Abs(x - 31.5f) / 32f, dy = Mathf.Abs(y - 31.5f) / 32f;
                var cross = Mathf.Clamp01(1 - dx * 6) * Mathf.Clamp01(1 - dy) + Mathf.Clamp01(1 - dy * 6) * Mathf.Clamp01(1 - dx);
                var core = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy) * 3);
                return new Color(1, 1, 1, Mathf.Clamp01(cross * cross + core));
            });
            return c.ToTexture("glint");
        }

        /// <summary>A wide silhouette strip: a treeline for Gloomwood, a cloud bank for Skyreach.</summary>
        public static Texture2D Horizon(bool gloomwood, int layer)
        {
            const int w = 1024, h = 256;
            var c = new Canvas(w, h, Color.clear);
            var seed = layer * 17.3f + (gloomwood ? 0 : 50);
            c.Each(0, 0, w, h, (px, py, _) =>
            {
                float x = px / (float)w, y = 1f - py / (float)h;
                float a;
                if (gloomwood)
                {
                    var ridge = 0.22f + 0.1f * Fbm(x * 5 + seed, seed);
                    a = Mathf.Clamp01((ridge - y) * 300f);
                    var cells = 10 + layer * 5;
                    var cell = x * cells;
                    for (var k = -1; k <= 1; k++)
                    {
                        var index = Mathf.Floor(cell) + k;
                        var centre = index + 0.5f + (Hash(index, seed + 1) - 0.5f) * 0.5f;
                        var height = 0.5f + 0.42f * Hash(index, seed);
                        var local = Mathf.Abs(cell - centre);
                        var down = height - y;
                        if (down < 0)
                        {
                            continue;
                        }

                        // Tiers: the outline widens down each tier, then steps back in.
                        var tiers = 5f / height;
                        var saw = down * tiers - Mathf.Floor(down * tiers);
                        var half = down / height * 0.55f * (0.55f + 0.45f * saw);
                        var trunk = local < 0.05f && down > height * 0.6f ? 1f : 0f;
                        a = Mathf.Max(a, Mathf.Max(Mathf.Clamp01((half - local) * 60f), trunk));
                    }
                }
                else
                {
                    var top = 0.35f + 0.3f * Fbm(x * 5 + seed, seed) + 0.1f * Mathf.Sin(x * 6.28f * 3 + seed);
                    a = Mathf.Clamp01((top - y) * 14f);
                    a *= 0.75f + 0.25f * Fbm(x * 20, y * 8 + seed);
                }

                var shade = gloomwood ? 1f : 0.75f + 0.25f * y;
                return new Color(shade, shade, shade, a);
            });

            var texture = c.ToTexture($"horizon-{layer}");
            texture.wrapModeU = TextureWrapMode.Repeat;
            texture.wrapModeV = TextureWrapMode.Clamp;
            return texture;
        }
    }
}
