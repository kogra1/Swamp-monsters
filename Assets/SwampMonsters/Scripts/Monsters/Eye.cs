using UnityEngine;

namespace SwampMonsters
{
    /// <summary>A cartoon eyeball that follows the player, blinks, goes wide when stunned and turns to an X when dead.</summary>
    public sealed class Eye : MonoBehaviour
    {
        static Mesh open, dead;
        static readonly Color32 White = Paint.Hex(0xFFF6D8), Pupil = Paint.Hex(0x1A1024), Dull = Paint.Hex(0xC9BFA6);

        public bool Dead;
        Chunk on;
        Vector3 outward;
        float size, nextBlink, blink, born;
        MeshFilter filter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => open = dead = null;

        public static Eye Add(Chunk on, Vector3 at, Vector3 outward, float size)
        {
            var go = new GameObject("Eye") { layer = on.gameObject.layer };
            go.transform.SetParent(on.transform, false);
            go.transform.localPosition = at;
            var e = go.AddComponent<Eye>();
            e.on = on; e.outward = outward.normalized; e.size = size;
            e.filter = go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterial = Look.Toon;
            e.filter.sharedMesh = Open;
            e.nextBlink = Time.time + Random.Range(1f, 4f);
            e.born = Time.time;
            go.transform.localRotation = Quaternion.LookRotation(e.outward, Mathf.Abs(e.outward.y) > .9f ? Vector3.forward : Vector3.up);
            go.transform.localScale = Vector3.one * size;
            on.Trimmings.Add(go.transform);
            return e;
        }

        static Mesh Open => open ? open : open = Build(false);
        static Mesh Crossed => dead ? dead : dead = Build(true);

        static Mesh Build(bool crossed)
        {
            var m = new MeshPaint();
            m.Solid(Hull.FromPoints(Shapes.Rock(Vector3.one * .5f, 26, 4, .04f), Paint.Plain(crossed ? Dull : White, .02f)), Vector3.zero, Quaternion.identity, 1, 0);
            const float z = .47f;
            if (crossed)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 a = new(-.2f, -.2f * s, z), b = new(.2f, .2f * s, z), w = new(.055f * s, -.055f, 0);
                    m.Quad(a - w, b - w, b + w, a + w, Pupil, 0);
                    m.Quad(a + w, b + w, b - w, a - w, Pupil, 0);
                }
            else
                for (int i = 0; i < 7; i++)
                {
                    Vector3 P(int k, float r) => new(Mathf.Cos(k * Mathf.PI * 2 / 7) * r, Mathf.Sin(k * Mathf.PI * 2 / 7) * r * 1.25f, z + .03f);
                    m.Tri(new Vector3(0, 0, z + .03f), P(i, .2f), P(i + 1, .2f), Pupil, 0);
                }
            return m.Build("Eye");
        }

        // Eyes that grow in mid-fight arrive with a bounce.
        static float Pop(float age) => age > .45f ? 1f : 1f - Mathf.Exp(-age * 11f) * Mathf.Cos(age * 22f);

        void LateUpdate()
        {
            if (Dead) { filter.sharedMesh = Crossed; transform.localScale = Vector3.one * size; enabled = false; return; }
            on = transform.parent ? transform.parent.GetComponent<Chunk>() : null;
            if (!on) return;
            var rest = on.transform.TransformDirection(outward);
            var look = rest;
            if (Prey.Current != null) look = Vector3.RotateTowards(rest, Prey.Current.Position + Vector3.up * .5f - transform.position, 1.05f, 0);
            var up = Mathf.Abs(look.normalized.y) > .95f ? on.transform.forward : Vector3.up;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look, up), Maths.Damp(14f, Time.deltaTime));

            if (Time.time > nextBlink) { blink = 1f; nextBlink = Time.time + Random.Range(1.5f, 5f); }
            blink = Mathf.Max(0, blink - Time.deltaTime * 7f);
            bool scared = on.Owner && on.Owner.Stunned > 0;
            float wide = scared ? 1.35f : 1f;
            transform.localScale = new Vector3(wide, wide * (1f - .9f * Mathf.Sin(blink * Mathf.PI)), wide) * (size * Pop(Time.time - born));
        }
    }
}
