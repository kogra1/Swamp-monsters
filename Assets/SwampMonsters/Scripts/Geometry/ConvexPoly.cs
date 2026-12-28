using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    public enum FaceKind : byte { Skin, Cap }

    /// <summary>One flat face. The loop is wound so that Cross(v1-v0, v2-v0) points out of the solid.</summary>
    public struct PolyFace
    {
        public int[] Loop;
        public Color32 Color;
        public FaceKind Kind;
    }

    /// <summary>What the inside of something looks like once it has been cut: rings from the outside in.</summary>
    [Serializable]
    public struct CutStyle
    {
        public Color32 Rind, Flesh, Marrow;
        [Range(0, .5f)] public float RindWidth;
        [Range(0, .9f)] public float MarrowSize;

        public static CutStyle Default => new()
        {
            Rind = new Color32(60, 20, 50, 255), Flesh = new Color32(255, 90, 110, 255), Marrow = new Color32(255, 235, 190, 255),
            RindWidth = .14f, MarrowSize = .3f,
        };
    }

    /// <summary>
    /// An immutable convex solid that can be cut by a plane. Everything in the game that can be sliced or smashed is made
    /// of these: convex shapes stay convex when cut, so every piece can keep a cheap, exact physics collider.
    /// </summary>
    public sealed class ConvexPoly
    {
        public readonly Vector3[] Verts;
        public readonly PolyFace[] Faces;
        public readonly float Volume;
        public readonly Vector3 Centroid;
        public readonly Bounds Bounds;

        /// <summary>A cut that would leave less than this share of the volume on one side is treated as a miss.</summary>
        const float MinShare = .004f;

        public ConvexPoly(Vector3[] verts, PolyFace[] faces)
        {
            Verts = verts;
            Faces = faces;
            if (verts.Length == 0) return;
            Bounds = new Bounds(verts[0], Vector3.zero);
            foreach (var v in verts) Bounds.Encapsulate(v);

            Vector3 origin = Bounds.center, moment = Vector3.zero;
            float volume = 0;
            foreach (var f in faces)
            {
                var a = verts[f.Loop[0]] - origin;
                for (int i = 1; i + 1 < f.Loop.Length; i++)
                {
                    Vector3 b = verts[f.Loop[i]] - origin, c = verts[f.Loop[i + 1]] - origin;
                    float t = Vector3.Dot(a, Vector3.Cross(b, c)) / 6f;
                    volume += t;
                    moment += (a + b + c) * (t * .25f);
                }
            }
            Volume = volume;
            Centroid = volume > 1e-9f ? origin + moment / volume : origin;
        }

        public Vector3 FaceNormal(int face)
        {
            // Newell's method: stable even when some corners are nearly collinear.
            var loop = Faces[face].Loop;
            var n = Vector3.zero;
            var o = Verts[loop[0]];
            for (int i = 1; i + 1 < loop.Length; i++) n += Vector3.Cross(Verts[loop[i]] - o, Verts[loop[i + 1]] - o);
            return n.normalized;
        }

        public Vector3 FaceCentre(int face)
        {
            var c = Vector3.zero;
            foreach (int i in Faces[face].Loop) c += Verts[i];
            return c / Faces[face].Loop.Length;
        }

        /// <summary>
        /// Area of the slice where the plane dot(n, x) = d passes through the solid, or 0 where <see cref="Split"/> would call it
        /// a miss. Optionally returns its outline.
        /// </summary>
        public float CrossSection(Vector3 n, float d, List<Vector3> outline = null)
        {
            var side = SignedDistances(n, d, out bool above, out bool below);
            var rim = new List<Vector3>();
            if (above && below)
            {
                var seen = new HashSet<long>();
                foreach (var f in Faces)
                    for (int i = 0; i < f.Loop.Length; i++)
                    {
                        int a = f.Loop[i], b = f.Loop[(i + 1) % f.Loop.Length];
                        if (side[a] == 0 && seen.Add(EdgeKey(a, a))) rim.Add(Verts[a]);
                        if (side[a] * side[b] < 0 && seen.Add(EdgeKey(a, b))) rim.Add(Vector3.Lerp(Verts[a], Verts[b], side[a] / (side[a] - side[b])));
                    }
            }
            outline?.Clear();
            if (rim.Count < 3) return 0f;
            float share = VolumeAbove(side, rim[0]) / Volume;
            if (share < MinShare || share > 1f - MinShare) return 0f;
            var order = SortAround(rim, n);
            var sum = Vector3.zero;
            for (int i = 1; i + 1 < order.Length; i++) sum += Vector3.Cross(rim[order[i]] - rim[order[0]], rim[order[i + 1]] - rim[order[0]]);
            if (outline != null) foreach (int i in order) outline.Add(rim[i]);
            return sum.magnitude * .5f;
        }

        /// <summary>Cuts along dot(n, x) = d. Both halves stay in this solid's coordinates, so joints and patterns still line up.</summary>
        public bool Split(Vector3 n, float d, out ConvexPoly above, out ConvexPoly below)
        {
            above = below = null;
            var side = SignedDistances(n, d, out bool anyAbove, out bool anyBelow);
            if (!anyAbove || !anyBelow) return false;
            above = Clip(side, 1f, n);
            below = Clip(side, -1f, n);
            if (above == null || below == null || above.Volume < Volume * MinShare || below.Volume < Volume * MinShare)
            {
                above = below = null;
                return false;
            }
            return true;
        }

        /// <summary>Volume on the upper side of a cut. Measured from a point on the cut, so that the cut face adds nothing to it.</summary>
        float VolumeAbove(float[] side, Vector3 origin)
        {
            float volume = 0;
            foreach (var f in Faces)
            {
                Vector3 first = default, last = default;
                int n = 0;
                for (int i = 0; i < f.Loop.Length; i++)
                {
                    int a = f.Loop[i], b = f.Loop[(i + 1) % f.Loop.Length];
                    if (side[a] >= 0) Corner(Verts[a]);
                    if (side[a] * side[b] < 0) Corner(Vector3.Lerp(Verts[a], Verts[b], side[a] / (side[a] - side[b])));
                }

                void Corner(Vector3 p)
                {
                    p -= origin;
                    if (n == 0) first = p; else if (n > 1) volume += Vector3.Dot(first, Vector3.Cross(last, p)) / 6f;
                    last = p; n++;
                }
            }
            return volume;
        }

        float[] SignedDistances(Vector3 n, float d, out bool above, out bool below)
        {
            var s = new float[Verts.Length];
            float eps = Mathf.Max(Bounds.size.magnitude * 1e-4f, 1e-6f);
            above = below = false;
            for (int i = 0; i < s.Length; i++)
            {
                float x = Vector3.Dot(n, Verts[i]) - d;
                if (Mathf.Abs(x) < eps) x = 0;   // corners this close count as lying on the plane, which avoids slivers
                s[i] = x;
                above |= x > 0;
                below |= x < 0;
            }
            return s;
        }

        ConvexPoly Clip(float[] side, float keep, Vector3 n)
        {
            var verts = new List<Vector3>();
            var map = new Dictionary<long, int>();
            var rim = new List<int>();
            var faces = new List<PolyFace>();
            var loop = new List<int>();

            int Corner(int a)
            {
                long key = EdgeKey(a, a);
                if (map.TryGetValue(key, out int i)) return i;
                map[key] = i = verts.Count;
                verts.Add(Verts[a]);
                if (side[a] == 0) rim.Add(i);
                return i;
            }

            int Crossing(int a, int b)
            {
                long key = EdgeKey(a, b);
                if (map.TryGetValue(key, out int i)) return i;
                if (a > b) (a, b) = (b, a);      // same arithmetic from both faces, so they share the exact point
                map[key] = i = verts.Count;
                verts.Add(Vector3.Lerp(Verts[a], Verts[b], side[a] / (side[a] - side[b])));
                rim.Add(i);
                return i;
            }

            foreach (var f in Faces)
            {
                loop.Clear();
                bool solid = false;
                foreach (int v in f.Loop) solid |= side[v] * keep > 0;
                if (!solid) continue;            // only touches the plane from the other side
                for (int i = 0; i < f.Loop.Length; i++)
                {
                    int a = f.Loop[i], b = f.Loop[(i + 1) % f.Loop.Length];
                    if (side[a] * keep >= 0) loop.Add(Corner(a));
                    if (side[a] * side[b] < 0) loop.Add(Crossing(a, b));
                }
                if (loop.Count >= 3) faces.Add(new PolyFace { Loop = loop.ToArray(), Color = f.Color, Kind = f.Kind });
            }
            if (rim.Count < 3 || faces.Count < 3) return null;

            var points = new List<Vector3>(rim.Count);
            foreach (int i in rim) points.Add(verts[i]);
            var order = SortAround(points, -keep * n);
            var cap = new int[order.Length];
            for (int i = 0; i < cap.Length; i++) cap[i] = rim[order[i]];
            faces.Add(new PolyFace { Loop = cap, Color = new Color32(255, 255, 255, 255), Kind = FaceKind.Cap });
            return new ConvexPoly(verts.ToArray(), faces.ToArray());
        }

        static long EdgeKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        /// <summary>Orders coplanar points into a loop whose normal is <paramref name="n"/>.</summary>
        internal static int[] SortAround(IReadOnlyList<Vector3> pts, Vector3 n)
        {
            var c = Vector3.zero;
            foreach (var p in pts) c += p;
            c /= pts.Count;
            var u = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
            var v = Vector3.Cross(n, u);
            var order = new int[pts.Count];
            var angle = new float[pts.Count];
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = i;
                angle[i] = Mathf.Atan2(Vector3.Dot(pts[i] - c, v), Vector3.Dot(pts[i] - c, u));
            }
            Array.Sort(angle, order);
            return order;
        }

        /// <summary>
        /// Flat-shaded mesh for the toon shader. Vertex colour is the paint (alpha = glow); uv.x says how much surface
        /// grime to draw (none on fresh cuts) and uv.y is a random number per face.
        /// </summary>
        public Mesh ToRenderMesh(CutStyle style)
        {
            var b = new MeshPaint();
            for (int i = 0; i < Faces.Length; i++)
            {
                var f = Faces[i];
                var n = FaceNormal(i);
                if (f.Kind == FaceKind.Skin) { b.Fan(this, f.Loop, n, f.Color, 1f); continue; }
                var c = FaceCentre(i);
                float inner = 1f - style.RindWidth;
                if (style.RindWidth > 0) b.Ring(this, f.Loop, c, n, 1f, inner, style.Rind);
                if (style.MarrowSize > 0)
                {
                    b.Ring(this, f.Loop, c, n, inner, style.MarrowSize, style.Flesh);
                    b.Disc(this, f.Loop, c, n, style.MarrowSize, style.Marrow);
                }
                else b.Disc(this, f.Loop, c, n, inner, style.Flesh);
            }
            return b.Build();
        }

        public Mesh ToColliderMesh()
        {
            var tris = new List<int>();
            foreach (var f in Faces)
                for (int i = 1; i + 1 < f.Loop.Length; i++) { tris.Add(f.Loop[0]); tris.Add(f.Loop[i]); tris.Add(f.Loop[i + 1]); }
            var m = new Mesh { name = "Collider" };
            m.SetVertices(Verts);
            m.SetTriangles(tris, 0);
            return m;
        }
    }

    /// <summary>Collects flat polygons into one vertex-coloured mesh.</summary>
    public sealed class MeshPaint
    {
        readonly List<Vector3> verts = new(), normals = new();
        readonly List<Color32> colors = new();
        readonly List<Vector2> uvs = new();
        readonly List<Vector4> anchors = new();
        readonly List<int> tris = new();

        /// <summary>Centre of the object being drawn, for scenery baked into a shared mesh. Fog and wind treat it as one thing.</summary>
        public Vector3? Anchor;

        void Vert(Vector3 p, Vector3 n, Color32 c, float grime, float rnd)
        {
            verts.Add(p); normals.Add(n); colors.Add(c); uvs.Add(new Vector2(grime, rnd));
            anchors.Add(Anchor is { } a ? new Vector4(a.x, a.y, a.z, 1) : default);
        }

        static float Hash(Vector3 p) => Mathf.Repeat(Mathf.Sin(Vector3.Dot(p, new Vector3(12.9898f, 78.233f, 37.719f))) * 43758.547f, 1f);

        public void Fan(ConvexPoly poly, int[] loop, Vector3 n, Color32 color, float grime)
        {
            int first = verts.Count;
            float rnd = Hash(poly.Verts[loop[0]] + n);
            foreach (int i in loop) Vert(poly.Verts[i], n, color, grime, rnd);
            for (int i = 1; i + 1 < loop.Length; i++) { tris.Add(first); tris.Add(first + i); tris.Add(first + i + 1); }
        }

        public void Ring(ConvexPoly poly, int[] loop, Vector3 c, Vector3 n, float outer, float inner, Color32 color)
        {
            int first = verts.Count, k = loop.Length;
            foreach (int i in loop)
            {
                Vert(Vector3.LerpUnclamped(c, poly.Verts[i], outer), n, color, 0, 0);
                Vert(Vector3.LerpUnclamped(c, poly.Verts[i], inner), n, color, 0, 0);
            }
            for (int i = 0; i < k; i++)
            {
                int o0 = first + i * 2, i0 = o0 + 1, o1 = first + (i + 1) % k * 2, i1 = o1 + 1;
                tris.Add(o0); tris.Add(o1); tris.Add(i1);
                tris.Add(o0); tris.Add(i1); tris.Add(i0);
            }
        }

        public void Disc(ConvexPoly poly, int[] loop, Vector3 c, Vector3 n, float scale, Color32 color)
        {
            int first = verts.Count;
            foreach (int i in loop) Vert(Vector3.LerpUnclamped(c, poly.Verts[i], scale), n, color, 0, 0);
            for (int i = 1; i + 1 < loop.Length; i++) { tris.Add(first); tris.Add(first + i); tris.Add(first + i + 1); }
        }

        /// <summary>Adds a triangle, computing its flat normal.</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 color, float grime = 1f)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int first = verts.Count;
            float rnd = Hash(a + b + c);
            Vert(a, n, color, grime, rnd); Vert(b, n, color, grime, rnd); Vert(c, n, color, grime, rnd);
            tris.Add(first); tris.Add(first + 1); tris.Add(first + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, float grime = 1f)
        {
            Tri(a, b, c, color, grime); Tri(a, c, d, color, grime);
        }

        /// <summary>Bakes a whole solid in, moved and turned. Used to merge scenery into few draw calls.</summary>
        public void Solid(ConvexPoly poly, Vector3 at, Quaternion turn, float scale = 1f, float grime = 1f)
        {
            for (int f = 0; f < poly.Faces.Length; f++)
            {
                var loop = poly.Faces[f].Loop;
                var n = turn * poly.FaceNormal(f);
                int first = verts.Count;
                float rnd = Hash(at + n);
                foreach (int i in loop) Vert(at + turn * (poly.Verts[i] * scale), n, poly.Faces[f].Color, grime, rnd);
                for (int i = 1; i + 1 < loop.Length; i++) { tris.Add(first); tris.Add(first + i); tris.Add(first + i + 1); }
            }
        }

        public Mesh Build(string name = "Poly")
        {
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts); m.SetNormals(normals); m.SetColors(colors); m.SetUVs(0, uvs); m.SetUVs(1, anchors); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
