using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SwampMonsters
{
    /// <summary>Flat shapes drawn straight into the world: cut guides, slashes, sparks. Rebuilt whenever something changes.</summary>
    public sealed class LineArt : MonoBehaviour
    {
        readonly List<Vector3> verts = new();
        readonly List<Color32> colors = new();
        readonly List<int> tris = new();
        Mesh mesh;
        bool empty = true;

        public static LineArt Make(string name, Material mat)
        {
            var go = new GameObject(name);
            var a = go.AddComponent<LineArt>();
            a.mesh = new Mesh { name = name };
            a.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = a.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return a;
        }

        void OnDestroy() => Destroy(mesh);

        public void Clear()
        {
            verts.Clear(); colors.Clear(); tris.Clear();
            if (!empty) { mesh.Clear(); empty = true; }
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 col) => Tri(a, b, c, col, col, col);
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 ca, Color32 cb, Color32 cc)
        {
            int k = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            colors.Add(ca); colors.Add(cb); colors.Add(cc);
            tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
        }

        /// <summary>A line that always shows its full width to the camera. Widths are half-widths, in metres.</summary>
        public void Line(Vector3 a, Vector3 b, float wa, float wb, Color32 col)
        {
            var cam = Player.Current ? Player.Current.Eye.transform.position : Vector3.zero;
            var side = Vector3.Cross(b - a, a - cam).normalized;
            if (side == Vector3.zero) return;
            int k = verts.Count;
            verts.Add(a - side * wa); verts.Add(a + side * wa); verts.Add(b + side * wb); verts.Add(b - side * wb);
            for (int i = 0; i < 4; i++) colors.Add(col);
            tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
        }

        public void Line(Vector3 a, Vector3 b, float w, Color32 col) => Line(a, b, w, w, col);

        public void Commit()
        {
            if (verts.Count == 0) { if (!empty) { mesh.Clear(); empty = true; } return; }
            mesh.Clear();
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetColors(colors); mesh.SetTriangles(tris, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000);
            empty = false;
        }
    }
}
