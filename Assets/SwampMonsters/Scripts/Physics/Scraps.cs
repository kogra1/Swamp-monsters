using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Loose bits lie about for a while, then the mud takes them.</summary>
    public sealed class Scraps : MonoBehaviour
    {
        const int MaxPieces = 110;
        const float SinkTime = 2.6f;

        struct Piece { public Chunk Chunk; public float Dies; public bool Sinking; public Vector3 Middle; }

        static Scraps instance;
        readonly List<Piece> pieces = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => instance = null;

        public static int Count => instance ? instance.pieces.Count : 0;

        public static void Add(Chunk c, float life = 0)
        {
            if (!instance) instance = new GameObject("Scraps").AddComponent<Scraps>();
            c.Owner = null;
            c.Role = Role.Scrap;
            c.gameObject.layer = Layers.Scrap;
            c.Body.excludeLayers = 0;
            c.Body.solverIterations = 6;
            c.Body.solverVelocityIterations = 1;
            instance.pieces.Add(new Piece { Chunk = c, Dies = Time.time + (life > 0 ? life : Random.Range(9f, 15f)) });
        }

        public static void Clear()
        {
            if (!instance) return;
            foreach (var p in instance.pieces) if (p.Chunk) Destroy(p.Chunk.gameObject);
            instance.pieces.Clear();
        }

        void FixedUpdate()
        {
            int excess = pieces.Count - MaxPieces;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                if (!p.Chunk) { pieces.RemoveAt(i); continue; }
                if (p.Chunk.transform.position.y < -40f) { Destroy(p.Chunk.gameObject); pieces.RemoveAt(i); continue; }
                if (!p.Sinking)
                {
                    if (Time.time < p.Dies && i >= excess) continue;
                    foreach (var b in p.Chunk.Bonds.ToArray()) b.Break();
                    p.Chunk.Body.isKinematic = true;
                    p.Chunk.Shell.enabled = false;
                    p.Sinking = true;
                    p.Dies = Time.time + SinkTime;
                    p.Middle = p.Chunk.transform.TransformPoint(p.Chunk.Poly.Bounds.center);
                    pieces[i] = p;
                }
                else if (Time.time > p.Dies) { Destroy(p.Chunk.gameObject); pieces.RemoveAt(i); }
                else if (p.Chunk.Made.Boils) Boil(p);
                else p.Chunk.transform.position += Vector3.down * (Mathf.Max(.45f, p.Chunk.Poly.Bounds.extents.magnitude * 1.6f / SinkTime) * Time.fixedDeltaTime);
            }
        }

        // A leg as long as a bus does not sink into the mud. It goes up in steam, and shrinks to nothing about its own middle.
        static void Boil(in Piece p)
        {
            var t = p.Chunk.transform;
            var box = p.Chunk.Poly.Bounds;
            float left = Mathf.Clamp01((p.Dies - Time.time) / SinkTime), size = box.extents.magnitude;
            t.localScale = Vector3.one * Mathf.Max(.01f, Mathf.Sqrt(left));
            t.position = p.Middle - t.TransformVector(box.center) + Vector3.down * (box.extents.y * .2f * (1f - left));
            if (Random.value < Mathf.Min(.5f, size * .16f)) Fx.Puff(p.Middle + Random.insideUnitSphere * (size * .6f * left), Vector3.up * Random.Range(1.5f, 4f), Mathf.Clamp(size * .2f, .12f, 1.1f), .8f);
        }
    }
}
