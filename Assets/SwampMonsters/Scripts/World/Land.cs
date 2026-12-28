using System;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>A square grid of heights centred on the origin, split into triangles whose diagonals are flipped at random.</summary>
    public sealed class Land
    {
        public readonly int Cells;
        public readonly float Cell;
        public float Size => Cells * Cell;
        readonly float[] heights;
        readonly float half;

        public Land(int cells, float cell, Func<float, float, float> shape)
        {
            Cells = cells; Cell = cell; half = cells * cell * .5f;
            heights = new float[(cells + 1) * (cells + 1)];
            for (int j = 0; j <= cells; j++)
                for (int i = 0; i <= cells; i++) heights[j * (cells + 1) + i] = shape(i * cell - half, j * cell - half);
        }

        float H(int i, int j) => heights[j * (Cells + 1) + i];
        static bool Flipped(int i, int j) => ((i * 73856093 ^ j * 19349663) >> 4 & 1) == 0;

        /// <summary>Exact height of the drawn surface.</summary>
        public float At(float x, float z)
        {
            float fx = Mathf.Clamp((x + half) / Cell, 0, Cells), fz = Mathf.Clamp((z + half) / Cell, 0, Cells);
            int i = Mathf.Min((int)fx, Cells - 1), j = Mathf.Min((int)fz, Cells - 1);
            float u = fx - i, v = fz - j, a = H(i, j), b = H(i, j + 1), c = H(i + 1, j + 1), d = H(i + 1, j);
            if (Flipped(i, j)) return u + v < 1 ? a + u * (d - a) + v * (b - a) : c + (1 - u) * (b - c) + (1 - v) * (d - c);
            return v > u ? a + u * (c - b) + v * (b - a) : a + u * (d - a) + v * (c - d);
        }

        /// <param name="paint">Colour from a triangle's centre and normal.</param>
        public Mesh ToMesh(Func<Vector3, Vector3, Color32> paint)
        {
            var m = new MeshPaint();
            Vector3 P(int i, int j) => new(i * Cell - half, H(i, j), j * Cell - half);
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                var centre = (a + b + c) / 3f;
                m.Anchor = centre;
                m.Tri(a, b, c, paint(centre, Vector3.Cross(b - a, c - a).normalized));
            }
            for (int j = 0; j < Cells; j++)
                for (int i = 0; i < Cells; i++)
                {
                    Vector3 a = P(i, j), b = P(i, j + 1), c = P(i + 1, j + 1), d = P(i + 1, j);
                    if (Flipped(i, j)) { Tri(a, b, d); Tri(b, c, d); }
                    else { Tri(a, b, c); Tri(a, c, d); }
                }
            return m.Build("Land");
        }

        /// <summary>The same heights as a texture, so the water shader knows how deep it is.</summary>
        public Texture2D ToTexture(out Vector4 rect)
        {
            int n = Cells + 1;
            var t = new Texture2D(n, n, TextureFormat.RFloat, false, true) { name = "LandHeights", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixelData(heights, 0);
            t.Apply(false, true);
            rect = new Vector4(-half - Cell * .5f, -half - Cell * .5f, n * Cell, 0);
            return t;
        }
    }
}
