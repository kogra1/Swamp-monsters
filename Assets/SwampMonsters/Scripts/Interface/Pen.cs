using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SwampMonsters
{
    /// <summary>
    /// Letters made of straight strokes, as if cut out of card. Each is a list of lines on a grid 4 wide and 6 tall, written
    /// as pairs of digits (x then y); a semicolon lifts the pen.
    /// </summary>
    public static class Letters
    {
        static readonly Dictionary<char, string> source = new()
        {
            ['A'] = "00 04 26 44 40;02 42", ['B'] = "00 06 36 45 44 33 42 41 30 00;03 33", ['C'] = "45 36 16 05 01 10 30 41", ['D'] = "00 06 26 44 42 20 00",
            ['E'] = "46 06 00 40;03 33", ['F'] = "46 06 00;03 33", ['G'] = "45 36 16 05 01 10 30 41 43 23", ['H'] = "00 06;40 46;03 43", ['I'] = "00 06", ['J'] = "36 31 20 10 01",
            ['K'] = "00 06;46 03 40", ['L'] = "06 00 40", ['M'] = "00 06 23 46 40", ['N'] = "00 06 40 46", ['O'] = "10 01 05 16 36 45 41 30 10", ['P'] = "00 06 36 45 44 33 03",
            ['Q'] = "10 01 05 16 36 45 41 30 10;22 40", ['R'] = "00 06 36 45 44 33 03;23 40", ['S'] = "45 36 16 05 04 13 33 42 41 30 10 01", ['T'] = "06 46;26 20", ['U'] = "06 01 10 30 41 46",
            ['V'] = "06 20 46", ['W'] = "06 10 23 30 46", ['X'] = "00 46;06 40", ['Y'] = "06 23 46;23 20", ['Z'] = "06 46 00 40",
            ['É'] = "46 06 00 40;03 33;17 28", ['0'] = "10 01 05 16 26 35 31 20 10", ['1'] = "04 16 10", ['2'] = "05 16 26 35 34 00 30", ['3'] = "05 16 26 35 34 23 32 31 20 10 01;13 23",
            ['4'] = "20 26 02 32", ['5'] = "36 06 03 23 32 31 20 10 01", ['6'] = "35 26 16 05 01 10 20 31 32 23 03", ['7'] = "06 36 10", ['8'] = "13 04 05 16 26 35 34 23 13 02 01 10 20 31 32 23", ['9'] = "01 10 20 31 35 26 16 05 04 13 33",
            ['.'] = "00 00", [','] = "10 01", ['!'] = "06 02;00 00", ['?'] = "05 16 26 35 34 13 12;10 10", ['\''] = "06 05", ['-'] = "03 23", ['+'] = "03 23;14 12", ['/'] = "00 26", [':'] = "04 04;01 01", ['%'] = "00 36;05 05;31 31", ['&'] = "40 04 15 24 02 01 10 20 42", ['('] = "16 04 02 10", [')'] = "06 14 12 00", ['*'] = "01 23;03 21;13 11",
        };

        sealed class Glyph { public Vector2[][] Strokes; public float Width; }
        static readonly Dictionary<char, Glyph> cut = new();

        static Glyph Get(char c)
        {
            if (cut.TryGetValue(c, out var g)) return g;
            g = new Glyph();
            if (source.TryGetValue(c, out var s))
            {
                var strokes = s.Split(';');
                g.Strokes = new Vector2[strokes.Length][];
                for (int i = 0; i < strokes.Length; i++)
                {
                    var pts = strokes[i].Split(' ');
                    g.Strokes[i] = new Vector2[pts.Length];
                    for (int k = 0; k < pts.Length; k++) { g.Strokes[i][k] = new Vector2(pts[k][0] - '0', pts[k][1] - '0'); g.Width = Mathf.Max(g.Width, g.Strokes[i][k].x); }
                }
            }
            else { g.Strokes = new Vector2[0][]; g.Width = 1.3f; }
            return cut[c] = g;
        }

        public static bool Has(char c) => c == ' ' || source.ContainsKey(char.ToUpperInvariant(c));
        const float Gap = 1.75f;

        /// <summary>Width of a line of text for a given letter height.</summary>
        public static float Measure(string text, float height)
        {
            float w = 0;
            foreach (char c in text) w += Get(char.ToUpperInvariant(c)).Width + Gap;
            return Mathf.Max(0, w - Gap) * height / 6f;
        }

        public delegate void Stroke(Vector2 a, Vector2 b, float width);

        /// <param name="wonk">0 for neat rows, 1 for letters stuck on by hand.</param>
        public static void Draw(string text, Vector2 at, float height, float weight, float tilt, float wonk, Stroke stroke)
        {
            float s = height / 6f, x = 0, w = height * weight;
            Vector2 right = new(Mathf.Cos(tilt), Mathf.Sin(tilt)), up = new(-right.y, right.x);
            for (int i = 0; i < text.Length; i++)
            {
                var g = Get(char.ToUpperInvariant(text[i]));
                float k = Mathf.Repeat(Mathf.Sin(i * 12.99f + text[i] * 7.3f) * 437.58f, 1f) - .5f, turn = k * .16f * wonk, drop = k * height * .1f * wonk;
                float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
                Vector2 P(Vector2 p)
                {
                    float px = p.x - g.Width * .5f, py = p.y - 3;
                    var q = new Vector2(px * cos - py * sin + g.Width * .5f + x, px * sin + py * cos + 3) * s;
                    q.y += drop;
                    return at + right * q.x + up * q.y;
                }
                foreach (var line in g.Strokes)
                    for (int p = 0; p + 1 < line.Length; p++)
                    {
                        Vector2 a = P(line[p]), b = P(line[p + 1]);
                        var d = b - a;
                        // Square ends, so the corners of a letter fill in.
                        d = d.sqrMagnitude > .01f ? d.normalized : right;
                        stroke(a - d * (w * .5f), b + d * (w * .5f), w);
                    }
                x += g.Width + Gap;
            }
        }
    }

    /// <summary>
    /// Draws flat shapes and lettering onto the interface. Coordinates start at the bottom left, in units of 1/1080 of the
    /// screen height. In a narrow window the units are smaller, so that there is always room for the longest line.
    /// </summary>
    public sealed class Pen
    {
        public VertexHelper To;
        public float Scale = 1;
        public Vector2 Origin;
        /// <summary>Screen size in pen units: never less than 1080 high or 1600 wide.</summary>
        public Vector2 Size;
        public float Fade = 1;

        /// <summary>Pixels to one pen unit, in a window of this many pixels.</summary>
        public static float ScaleIn(Vector2 pixels) => Mathf.Max(.001f, Mathf.Min(pixels.y / 1080f, pixels.x / 1600f));

        /// <summary>Sets the pen up to draw on this much of the screen.</summary>
        public void Fit(Rect r) { Scale = ScaleIn(r.size); Origin = r.min; Size = r.size / Scale; Fade = 1; }

        int Vert(Vector2 p, Color32 c)
        {
            c.a = (byte)(c.a * Fade);
            To.AddVert(new Vector3(Origin.x + p.x * Scale, Origin.y + p.y * Scale, 0), c, Vector4.zero);
            return To.currentVertCount - 1;
        }

        public void Tri(Vector2 a, Vector2 b, Vector2 c, Color32 col) { int i = Vert(a, col); Vert(b, col); Vert(c, col); To.AddTriangle(i, i + 1, i + 2); }
        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col) { int i = Vert(a, col); Vert(b, col); Vert(c, col); Vert(d, col); To.AddTriangle(i, i + 1, i + 2); To.AddTriangle(i, i + 2, i + 3); }

        /// <summary>A bar leaning to the right by the given amount.</summary>
        public void Bar(Vector2 at, float w, float h, Color32 col, float lean = 0) => Quad(at, at + new Vector2(lean, h), at + new Vector2(w + lean, h), at + new Vector2(w, 0), col);

        public void Line(Vector2 a, Vector2 b, float w, Color32 col)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-6f) d = Vector2.right;
            var n = new Vector2(-d.y, d.x).normalized * (w * .5f);
            Quad(a - n, a + n, b + n, b - n, col);
        }

        /// <summary>Part of a ring. Angles are in turns, clockwise from the top.</summary>
        public void Arc(Vector2 c, float inner, float outer, float from, float to, Color32 col)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) * 40));
            for (int i = 0; i < n; i++)
            {
                Vector2 P(float t, float r) { float a = Mathf.Lerp(from, to, t) * Mathf.PI * 2; return c + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r; }
                Quad(P(i / (float)n, inner), P(i / (float)n, outer), P((i + 1f) / n, outer), P((i + 1f) / n, inner), col);
            }
        }

        public void Disc(Vector2 c, float r, Color32 col, int sides = 14, float spin = 0)
        {
            for (int i = 0; i < sides; i++)
            {
                Vector2 P(int k) { float a = (k + spin) * Mathf.PI * 2 / sides; return c + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r; }
                Tri(c, P(i), P(i + 1), col);
            }
        }

        /// <param name="align">0 starts at the point, .5 is centred on it, 1 ends there.</param>
        public float Text(string text, Vector2 at, float height, Color32 col, float align = 0, float weight = .15f, float tilt = 0, float wonk = 0)
        {
            float w = Letters.Measure(text, height);
            at -= new Vector2(Mathf.Cos(tilt), Mathf.Sin(tilt)) * (w * align);
            Letters.Draw(text, at, height, weight, tilt, wonk, (a, b, t) => Line(a, b, t, col));
            return w;
        }

        /// <summary>Lettering with a solid drop shadow, for anything that has to be read over the game.</summary>
        public float Poster(string text, Vector2 at, float height, Color32 col, Color32 shadow, float align = 0, float weight = .17f, float tilt = 0, float wonk = 0)
        {
            float d = height * .075f;
            Text(text, at + new Vector2(d, -d), height, shadow, align, weight * 1.35f, tilt, wonk);
            Text(text, at, height, shadow, align, weight * 1.5f, tilt, wonk);
            return Text(text, at, height, col, align, weight, tilt, wonk);
        }
    }

    /// <summary>The one interface element: a full-screen sheet that is redrawn every frame.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Sheet : MaskableGraphic
    {
        public System.Action<Pen> Draw;
        readonly Pen pen = new();

        public static Sheet Create(out Canvas canvas)
        {
            var go = new GameObject("Interface");
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.None;
            var child = new GameObject("Sheet");
            child.transform.SetParent(go.transform, false);
            var s = child.AddComponent<Sheet>();
            s.raycastTarget = false; s.maskable = false;
            var r = s.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return s;
        }

        void LateUpdate() => SetVerticesDirty();

        /// <summary>Turns a mouse position into pen units.</summary>
        public Vector2 Locate(Vector2 pixels) => pixels / Pen.ScaleIn(new Vector2(Screen.width, Screen.height));

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Draw == null) return;
            pen.To = vh;
            pen.Fit(rectTransform.rect);
            Draw(pen);
        }
    }
}
