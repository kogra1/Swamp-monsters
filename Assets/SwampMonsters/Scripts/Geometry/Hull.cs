using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Wraps a convex solid around a handful of points and paints each face.</summary>
    public static class Hull
    {
        /// <param name="paint">Given a face's outward normal and centre, returns its colour (alpha = glow).</param>
        public static ConvexPoly FromPoints(IReadOnlyList<Vector3> points, Func<Vector3, Vector3, Color32> paint)
        {
            var tris = Triangulate(points);
            var loops = MergeFlat(points, tris);

            var used = new Dictionary<int, int>();
            var verts = new List<Vector3>();
            var faces = new PolyFace[loops.Count];
            for (int f = 0; f < loops.Count; f++)
            {
                var loop = loops[f];
                Vector3 c = Vector3.zero, n = Vector3.zero, o = points[loop[0]];
                for (int i = 0; i < loop.Length; i++)
                {
                    c += points[loop[i]];
                    if (i > 0 && i + 1 < loop.Length) n += Vector3.Cross(points[loop[i]] - o, points[loop[i + 1]] - o);
                }
                for (int i = 0; i < loop.Length; i++)
                {
                    if (!used.TryGetValue(loop[i], out int v)) { used[loop[i]] = v = verts.Count; verts.Add(points[loop[i]]); }
                    loop[i] = v;
                }
                faces[f] = new PolyFace { Loop = loop, Color = paint(n.normalized, c / loop.Length), Kind = FaceKind.Skin };
            }
            return new ConvexPoly(verts.ToArray(), faces);
        }

        // Tries every triple of points as a face. Cubic, but shapes here have a few dozen points and most triples are
        // rejected after looking at three or four others. The points are nudged first so that no four lie on one plane:
        // every "which side?" question then has a definite answer, and the triangles always close up.
        static List<(int a, int b, int c)> Triangulate(IReadOnlyList<Vector3> points)
        {
            int count = points.Count;
            var size = new Bounds(points[0], Vector3.zero);
            foreach (var q in points) size.Encapsulate(q);
            double nudge = size.size.magnitude * 2e-5;
            var rng = new System.Random(count * 7919);
            var x = new double[count]; var y = new double[count]; var z = new double[count];
            for (int i = 0; i < count; i++)
            {
                x[i] = points[i].x + (rng.NextDouble() - .5) * nudge;
                y[i] = points[i].y + (rng.NextDouble() - .5) * nudge;
                z[i] = points[i].z + (rng.NextDouble() - .5) * nudge;
            }
            var tris = new List<(int, int, int)>();
            for (int i = 0; i < count; i++)
            for (int j = i + 1; j < count; j++)
            {
                double ux = x[j] - x[i], uy = y[j] - y[i], uz = z[j] - z[i];
                for (int k = j + 1; k < count; k++)
                {
                    double vx = x[k] - x[i], vy = y[k] - y[i], vz = z[k] - z[i];
                    double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                    bool above = false, below = false;
                    for (int m = 0; m < count && !(above && below); m++)
                    {
                        if (m == i || m == j || m == k) continue;
                        double s = nx * (x[m] - x[i]) + ny * (y[m] - y[i]) + nz * (z[m] - z[i]);
                        if (s > 0) above = true; else below = true;
                    }
                    if (above != below) tris.Add(above ? (i, k, j) : (i, j, k));
                }
            }
            return tris;
        }

        // Joins neighbouring triangles that lie in one plane into a single polygon.
        static List<int[]> MergeFlat(IReadOnlyList<Vector3> p, List<(int a, int b, int c)> tris)
        {
            var owner = new Dictionary<(int, int), int>();
            var normal = new Vector3[tris.Count];
            var area = new float[tris.Count];
            var order = new int[tris.Count];
            float largest = 0;
            for (int t = 0; t < tris.Count; t++)
            {
                var (a, b, c) = tris[t];
                owner[(a, b)] = owner[(b, c)] = owner[(c, a)] = t;
                var n = Vector3.Cross(p[b] - p[a], p[c] - p[a]);
                area[t] = -n.magnitude;                 // negative so the sort below puts the largest first
                normal[t] = n.normalized;
                order[t] = t;
                largest = Mathf.Max(largest, -area[t]);
            }
            Array.Sort((float[])area.Clone(), order);

            var patch = new int[tris.Count];
            var loops = new List<int[]>();
            var stack = new Stack<int>();
            var members = new List<int>();
            var next = new Dictionary<int, int>();
            int id = 0;
            foreach (int seed in order)
            {
                if (patch[seed] != 0) continue;
                patch[seed] = ++id;
                members.Clear();
                stack.Push(seed);
                while (stack.Count > 0)
                {
                    int t = stack.Pop();
                    members.Add(t);
                    var (a, b, c) = tris[t];
                    foreach (var e in new[] { (b, a), (c, b), (a, c) })
                    {
                        if (!owner.TryGetValue(e, out int o) || patch[o] != 0) continue;
                        bool sliver = -area[o] < largest * 1e-4f;
                        if (!sliver && Vector3.Dot(normal[o], normal[seed]) < .9996f) continue;
                        patch[o] = id;
                        stack.Push(o);
                    }
                }

                next.Clear();
                bool simple = true;
                int start = -1;
                foreach (int t in members)
                {
                    var (a, b, c) = tris[t];
                    foreach (var (u, v) in new[] { (a, b), (b, c), (c, a) })
                    {
                        if (owner.TryGetValue((v, u), out int o) && patch[o] == id) continue;
                        simple &= next.TryAdd(u, v);
                        start = u;
                    }
                }
                var loop = new List<int>();
                for (int at = start; simple && loop.Count <= next.Count;)
                {
                    loop.Add(at);
                    if (!next.TryGetValue(at, out at)) { simple = false; break; }
                    if (at == start) break;
                }
                if (simple && loop.Count == next.Count) loops.Add(loop.ToArray());
                else foreach (int t in members) loops.Add(new[] { tris[t].a, tris[t].b, tris[t].c });
            }
            return loops;
        }
    }

    public struct Ring
    {
        public Vector3 Centre;
        public float Rx, Rz, Twist;
        public Ring(float y, float r) : this(new Vector3(0, y, 0), r, r) { }
        public Ring(float y, float rx, float rz) : this(new Vector3(0, y, 0), rx, rz) { }
        public Ring(Vector3 centre, float rx, float rz, float twist = 0) { Centre = centre; Rx = rx; Rz = rz; Twist = twist; }
    }

    /// <summary>Point clouds to hand to <see cref="Hull"/>.</summary>
    public static class Shapes
    {
        /// <summary>A lumpy ellipsoid.</summary>
        public static List<Vector3> Rock(Vector3 radii, int points, int seed, float roughness = .22f)
        {
            var rng = new System.Random(seed);
            var list = new List<Vector3>(points);
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f)), spin = (float)rng.NextDouble() * 6.28f;
            for (int i = 0; i < points; i++)
            {
                float y = 1f - (i + .5f) * 2f / points, r = Mathf.Sqrt(1f - y * y);
                float a = golden * i + spin + ((float)rng.NextDouble() - .5f) * roughness * 2.4f;
                float k = 1f - (float)rng.NextDouble() * roughness;
                list.Add(Vector3.Scale(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) * k, radii));
            }
            return list;
        }

        /// <summary>Stacks polygon rings along Y: limbs, trunks, bodies.</summary>
        public static List<Vector3> Loft(int sides, params Ring[] rings)
        {
            var list = new List<Vector3>(sides * rings.Length);
            foreach (var r in rings)
            {
                if (r.Rx < 1e-4f && r.Rz < 1e-4f) { list.Add(r.Centre); continue; }
                for (int i = 0; i < sides; i++)
                {
                    float a = (i + .5f) * Mathf.PI * 2f / sides + r.Twist;
                    list.Add(r.Centre + new Vector3(Mathf.Cos(a) * r.Rx, 0, Mathf.Sin(a) * r.Rz));
                }
            }
            return list;
        }

        /// <summary>A box whose top can be narrower than its base, with optional wonky corners.</summary>
        public static List<Vector3> Box(Vector3 size, float topScale = 1f, float wonk = 0f, int seed = 0)
        {
            var rng = new System.Random(seed);
            var list = new List<Vector3>(8);
            for (int i = 0; i < 8; i++)
            {
                float top = (i & 2) != 0 ? topScale : 1f;
                var p = new Vector3(((i & 1) != 0 ? .5f : -.5f) * top, (i & 2) != 0 ? .5f : -.5f, ((i & 4) != 0 ? .5f : -.5f) * top);
                p += new Vector3((float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f) * wonk;
                list.Add(Vector3.Scale(p, size));
            }
            return list;
        }

        public static List<Vector3> Moved(this List<Vector3> pts, Vector3 by) { for (int i = 0; i < pts.Count; i++) pts[i] += by; return pts; }
        public static List<Vector3> Turned(this List<Vector3> pts, Quaternion by) { for (int i = 0; i < pts.Count; i++) pts[i] = by * pts[i]; return pts; }
        public static List<Vector3> Turned(this List<Vector3> pts, float x, float y, float z) => pts.Turned(Quaternion.Euler(x, y, z));
    }
}
