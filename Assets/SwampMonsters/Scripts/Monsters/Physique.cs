using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// How a giant is built: its proportions, and from those the shape and the paint of every part. All lengths in here are
    /// shares of its height, so one set of numbers does for something the size of a house and something the size of a tower.
    /// </summary>
    public sealed class Physique
    {
        public enum Mane { Bald, Moss, Wisps, Crest, Flames }

        public string Name;
        public float Height = 11f;
        /// <summary>What sets one kind apart from the next. 1 is ordinary.</summary>
        public float Legs = 1f, Arms = 1f, Torso = 1f, Skull = 1f, Hands = 1f, Girth = 1f, Belly = 1f, Chest = 1f, Shoulders = 1f;
        public Color32 Skin, Shade, Cloth, Hair, Mouth = Paint.Hex(0x4A1226), Tooth = Paint.Hex(0xF6E7BE), Iris = Paint.Hex(0xFFF6D8);
        public Mane Top;
        /// <summary>How many teeth it shows, and whether it grins from ear to ear.</summary>
        public int Teeth = 8;
        public bool Grins;
        /// <summary>No skin: bare muscle, in stripes.</summary>
        public bool Flayed;
        /// <summary>Bone over the nape and the shins.</summary>
        public bool Plated;
        public Substance Flesh, Sinew;

        static readonly Color32 Goo = Paint.Hex(0xFF4458), Rind = Paint.Hex(0x7A2338), Marrow = Paint.Hex(0xFFE9B8);
        /// <summary>What it dies of losing.</summary>
        public static readonly Color32 Glow = Paint.Hex(0xFFC22E, .92f);
        public static readonly Substance Weak = new() { Name = "nape", Density = 60f, CutResistance = .2f, Boils = true, Goo = Paint.Hex(0xFFC22E, .7f), Inside = new CutStyle { Rind = Paint.Hex(0xFF7A2E, .8f), Flesh = Paint.Hex(0xFFD94A, .8f), Marrow = Paint.Hex(0xFFF6D8, .8f), RindWidth = .16f, MarrowSize = .4f } };
        public static readonly Substance Bone = Bony();
        static Substance Bony() { var s = Substance.Shell(Paint.Hex(0xE9DDB8), 90f); s.Boils = true; return s; }

        static Substance Meat(float density, float resistance) { var s = Substance.Flesh(Goo, Rind, Marrow, density, resistance); s.Boils = true; return s; }

        static readonly Dictionary<Beast, Physique> kinds = new()
        {
            [Beast.Gawper] = new()
            {
                Name = "gawper", Height = 11f, Belly = 1.55f, Skull = 1.12f, Hands = 1.1f, Skin = Paint.Hex(0xE59A62), Shade = Paint.Hex(0xAF5F45), Cloth = Paint.Hex(0x4F6B3C), Hair = Paint.Hex(0x93A63A), Top = Mane.Moss,
                Flesh = Meat(28f, .32f), Sinew = Meat(110f, .32f),
            },
            [Beast.Bolter] = new()
            {
                Name = "bolter", Height = 7.6f, Legs = 1.12f, Arms = 1.24f, Torso = .95f, Girth = .78f, Skull = 1.22f, Hands = 1.35f, Chest = .84f, Shoulders = .92f, Skin = Paint.Hex(0xC9D3A4), Shade = Paint.Hex(0x7F9478), Cloth = Paint.Hex(0x5A3F63), Hair = Paint.Hex(0x3A2748),
                Top = Mane.Wisps, Teeth = 14, Grins = true, Flesh = Meat(30f, .36f), Sinew = Meat(120f, .36f),
            },
            [Beast.Bulwark] = new()
            {
                Name = "bulwark", Height = 15f, Legs = .92f, Arms = 1.12f, Girth = 1.32f, Skull = .84f, Hands = 1.2f, Belly = 1.15f, Chest = 1.24f, Shoulders = 1.2f, Skin = Paint.Hex(0x8C76B4), Shade = Paint.Hex(0x54477F), Cloth = Paint.Hex(0x7A3B3B), Hair = Paint.Hex(0xE9DDB8),
                Top = Mane.Crest, Plated = true, Flesh = Meat(26f, .3f), Sinew = Meat(100f, .3f),
            },
            [Beast.Steeplejack] = new()
            {
                Name = "steeplejack", Height = 30f, Skull = .8f, Torso = 1.06f, Arms = 1.1f, Girth = 1.05f, Chest = 1.08f, Shoulders = 1.08f, Skin = Paint.Hex(0xD0453B), Shade = Paint.Hex(0x7E1F35), Cloth = Paint.Hex(0x33264D), Hair = Paint.Hex(0xFF8A2A, .8f), Iris = Paint.Hex(0xFFE27A, .8f),
                Top = Mane.Flames, Teeth = 12, Grins = true, Flayed = true, Flesh = Meat(22f, .22f), Sinew = Meat(80f, .22f),
            },
        };

        public static Physique Of(Beast kind) => kinds[kind];

        // ---- proportions, in metres ----

        /// <summary>Metres to one share.</summary>
        public float U => Height / (AnkleShare + HipShare * Legs + .095f + .235f * Torso + .045f + .185f * Skull);
        const float AnkleShare = .035f, HipShare = .39f;

        public float Thigh => .235f * Legs * U;
        public float Shin => .215f * Legs * U;
        public float Ankle => AnkleShare * U;
        /// <summary>How high its middle is when it stands at its ease, with its knees a little bent.</summary>
        public float Stand => (AnkleShare + HipShare * Legs + .025f) * U;
        public float UpperArm => .185f * Arms * U;
        public float Forearm => .175f * Arms * U;
        /// <summary>From the shoulder to the middle of the palm.</summary>
        public float ArmReach => UpperArm + Forearm + .035f * U * Hands;

        public Vector3 HipAt(int side) => new Vector3(side * .056f * Mathf.Lerp(1, Girth, .6f), -.025f, 0) * U;
        public Vector3 WaistAt => new Vector3(0, .07f, 0) * U;
        public Vector3 ShoulderAt(int side) => new Vector3(side * .12f * Shoulders, .185f * Torso, -.004f) * U;
        public Vector3 NeckAt => new Vector3(0, .222f * Torso, -.008f) * U;
        public Vector3 HeadAt => new Vector3(0, .045f, 0) * U;
        public Vector3 JawAt => new Vector3(0, .036f, -.004f) * (U * Skull);
        public Vector3 NapeAt => new Vector3(0, .006f, -.026f * Mathf.Lerp(1, Girth, .5f)) * U;
        public Vector3 KnuckleAt(int finger) => new Vector3((finger - 1) * .0225f, -.056f, 0) * (U * Hands);
        public Vector3 ThumbAt(int side) => new Vector3(-side * .032f, -.016f, -.006f) * (U * Hands);
        /// <summary>The middle of the palm, on the side the fingers close on.</summary>
        public Vector3 HollowAt => new Vector3(0, -.05f, -.03f) * (U * Hands);
        /// <summary>Between the lips.</summary>
        public Vector3 LipsAt => new Vector3(0, .034f, .085f) * (U * Skull);

        Vector3 P(float x, float y, float z, float k = 1f) => new Vector3(x, y, z) * (U * k);
        Ring R(float y, float rx, float rz, float cz = 0, float k = 1f, float twist = 0) => new(new Vector3(0, y, cz) * (U * k), rx * U * k, rz * U * k, twist);

        // ---- paint ----

        /// <summary>Its skin, darker underneath. Without a skin, stripes of muscle and sinew running down.</summary>
        Color32 Hide(Vector3 n, Vector3 p, float dirt = 0)
        {
            if (Flayed)
            {
                int stripe = Mathf.FloorToInt((Mathf.Atan2(n.z, n.x) / (2 * Mathf.PI) + .5f) * 9f + p.y / U * 4f);
                return Paint.Vary(stripe % 3 == 0 ? Shade : stripe % 5 == 1 ? Paint.Hex(0xF0B48C) : Skin, p, .08f);
            }
            return Paint.Vary(n.y < -.35f || dirt > 0 ? Color32.Lerp(Skin, Shade, Mathf.Max(dirt, n.y < -.35f ? 1f : 0)) : Skin, p, .06f);
        }

        // ---- parts ----

        Mold Make(string part, Substance of, Func<Vector3, Vector3, Color32> paint, Func<List<Vector3>> shape) => Molds.Get(Name + "." + part, of, () => paint, shape);

        public Mold Hips => Make("hips", Flesh, (n, p) => p.y < .012f * U ? Paint.Vary(Cloth, p, .1f) : Hide(n, p), () =>
        {
            float w = Mathf.Lerp(1, Girth, .6f), out_ = .03f * (Belly - 1f);
            return Shapes.Loft(9, R(-.075f, .05f * w, .045f), R(-.03f, .094f * w, .07f), R(.012f, .1f * w, .078f), R(.045f, .1f * w * Mathf.Lerp(1, Belly, .4f), .078f * Belly, out_), R(.098f, .086f * Chest, .062f * Mathf.Lerp(1, Belly, .5f), out_ * .5f));
        });

        public Mold Ribs => Make("chest", Flesh, (n, p) => Hide(n, p, p.y > .19f * Torso * U && n.y > .4f ? .25f : 0), () => Shapes.Loft(9,
            R(-.024f, .076f * Chest, .06f * Mathf.Lerp(1, Belly, .5f), .008f * Belly), R(.06f * Torso, .1f * Chest, .076f * Chest, .006f), R(.165f * Torso, .122f * Shoulders, .078f * Chest), R(.212f * Torso, .104f * Shoulders, .056f * Chest, -.004f), R(.238f * Torso, .05f, .042f, -.008f)));

        public Mold Neck => Make("neck", Sinew, (n, p) => Hide(n, p, .2f), () => Shapes.Loft(7, R(-.026f, .042f * Mathf.Lerp(1, Girth, .5f), .042f), R(.06f, .034f * Mathf.Lerp(1, Girth, .5f), .036f)));

        /// <summary>The bright wedge that keeps it alive. It stands out behind the neck, between the shoulders and the hair.</summary>
        public Mold Nape => Make("nape", Weak, (n, p) => Paint.Vary(Glow, p, .1f), () => new List<Vector3>
        {
            P(-.036f, -.034f, .014f), P(.036f, -.034f, .014f), P(-.034f, .05f, .014f), P(.034f, .05f, .014f), P(-.024f, -.03f, -.03f), P(.024f, -.03f, -.03f), P(-.022f, .044f, -.026f), P(.022f, .044f, -.026f), P(0, -.012f, -.044f), P(0, .03f, -.04f),
        });

        /// <summary>Bone over the nape, for those that have it.</summary>
        public Mold Collar => Make("collar", Bone, (n, p) => Paint.Vary(n.z < -.5f ? Paint.Hex(0xF4EBCB, .3f) : Paint.Hex(0xC9B98F, .3f), p, .08f), () => new List<Vector3>
        {
            P(-.05f, -.05f, .0f), P(.05f, -.05f, .0f), P(-.046f, .05f, .0f), P(.046f, .05f, .0f), P(-.036f, -.046f, -.05f), P(.036f, -.046f, -.05f), P(-.03f, .046f, -.046f), P(.03f, .046f, -.046f), P(0, -.03f, -.066f), P(0, .034f, -.06f),
        });

        public Mold Greave => Make("greave", Bone, (n, p) => Paint.Vary(n.z > .5f ? Paint.Hex(0xF4EBCB) : Paint.Hex(0xC9B98F), p, .08f), () => Shapes.Loft(7, R(-.012f, .03f * Girth, .034f * Girth, .008f), R(-.05f, .046f * Girth, .05f * Girth, .006f), R(-.13f * Legs, .042f * Girth, .044f * Girth, .004f), R(-.185f * Legs, .028f * Girth, .03f * Girth, .004f)));

        public Mold Head => Make("head", Flesh, (n, p) => n.y < -.55f ? Paint.Vary(Mouth, p, .08f) : Hide(n, p), () =>
        {
            var pts = Shapes.Loft(9, R(.092f, .066f, .074f, .008f, Skull), R(.13f, .062f, .072f, .008f, Skull), R(.165f, .044f, .05f, 0, Skull), R(.182f, .018f, .022f, -.004f, Skull));
            // The palate slopes up from the neck to the front teeth and leaves room for the jaw.
            foreach (int s in new[] { -1, 1 })
            {
                pts.Add(P(s * .028f, -.004f, -.038f, Skull)); pts.Add(P(s * .046f, .004f, -.01f, Skull)); pts.Add(P(s * .052f, .04f, .03f, Skull)); pts.Add(P(s * .03f, .046f, .074f, Skull));
            }
            return pts;
        });

        public Mold Jaw => Make("jaw", Flesh, (n, p) => n.y > .6f ? Paint.Vary(Mouth, p, .08f) : Hide(n, p, .12f), () =>
        {
            var pts = new List<Vector3>();
            float wide = Grins ? 1.12f : 1f;
            foreach (int s in new[] { -1, 1 })
            {
                pts.Add(P(s * .05f * wide, 0, .002f, Skull)); pts.Add(P(s * .044f, -.034f, .004f, Skull)); pts.Add(P(s * .054f * wide, .002f, .036f, Skull)); pts.Add(P(s * .042f, -.04f, .038f, Skull)); pts.Add(P(s * .031f * wide, .006f, .08f, Skull)); pts.Add(P(s * .022f, -.036f, .078f, Skull));
            }
            return pts;
        });

        public Mold Arm => Make("arm", Flesh, (n, p) => Hide(n, p), () => Shapes.Loft(7, R(.032f, .02f * Girth, .022f * Girth), R(.004f, .04f * Girth, .042f * Girth), R(-.075f * Arms, .034f * Girth, .037f * Girth, -.003f), R(-.185f * Arms, .025f * Girth, .025f * Girth)));
        public Mold Fore => Make("fore", Flesh, (n, p) => Hide(n, p, p.y < -.1f * Arms * U ? .45f : 0), () => Shapes.Loft(7, R(.018f, .02f * Girth, .02f * Girth), R(-.008f, .028f * Girth, .029f * Girth), R(-.055f * Arms, .033f * Girth, .031f * Girth), R(-.12f * Arms, .025f * Girth, .023f * Girth), R(-.175f * Arms, .0185f * Girth, .0165f * Girth)));
        public Mold Palm => Make("palm", Flesh, (n, p) => Hide(n, p, n.z < -.4f ? .15f : .55f), () =>
        {
            var pts = new List<Vector3>();
            foreach (int s in new[] { -1, 1 })
                foreach (int f in new[] { -1, 1 }) { pts.Add(P(s * .019f, .01f, f * .012f, Hands)); pts.Add(P(s * .034f, -.018f, f * .0145f, Hands)); pts.Add(P(s * .035f, -.058f, f * .012f, Hands)); }
            return pts;
        });
        public Mold Finger => Make("finger", Flesh, (n, p) => Hide(n, p, p.y < -.042f * Hands * U ? 1f : .5f), () => Shapes.Loft(5, R(.008f, .0085f, .0085f, 0, Hands), R(-.018f, .0108f, .0112f, 0, Hands), R(-.046f, .0098f, .01f, 0, Hands), R(-.064f, .006f, .006f, -.002f, Hands)));
        public Mold Thumb => Make("thumb", Flesh, (n, p) => Hide(n, p, p.y < -.034f * Hands * U ? 1f : .5f), () => Shapes.Loft(5, R(.008f, .01f, .01f, 0, Hands), R(-.016f, .0125f, .0125f, 0, Hands), R(-.05f, .0075f, .0075f, 0, Hands)));

        public Mold Ham => Make("thigh", Flesh, (n, p) => Hide(n, p), () => Shapes.Loft(8, R(.034f, .034f * Girth, .036f * Girth), R(-.012f, .056f * Girth, .062f * Girth), R(-.09f * Legs, .053f * Girth, .06f * Girth, .003f), R(-.235f * Legs, .034f * Girth, .036f * Girth)));
        public Mold Calf => Make("shin", Flesh, (n, p) => Hide(n, p, p.y < -.13f * Legs * U ? .5f : 0), () => Shapes.Loft(8, R(.022f, .024f * Girth, .026f * Girth, .003f), R(-.01f, .036f * Girth, .038f * Girth, .002f), R(-.062f * Legs, .04f * Girth, .044f * Girth, -.007f), R(-.14f * Legs, .028f * Girth, .03f * Girth, -.003f), R(-.215f * Legs, .0215f * Girth, .0225f * Girth)));
        /// <summary>Made round the ankle, with the sole flat on the ground and the toes to the front.</summary>
        public Mold Foot => Make("foot", Flesh, (n, p) => Hide(n, p, .65f), () =>
        {
            var pts = new List<Vector3>();
            float w = Mathf.Lerp(1, Girth, .6f);
            foreach (int s in new[] { -1, 1 })
            {
                pts.Add(P(s * .017f * w, .016f, -.014f)); pts.Add(P(s * .019f * w, .014f, .016f)); pts.Add(P(s * .024f * w, -AnkleShare, -.034f)); pts.Add(P(s * .02f * w, -.012f, -.036f));
                pts.Add(P(s * .038f * w, -AnkleShare, .07f)); pts.Add(P(s * .034f * w, -.019f, .066f)); pts.Add(P(s * .026f * w, -AnkleShare, .092f)); pts.Add(P(s * .024f * w, -.022f, .088f));
            }
            return pts;
        });

        // ---- things that are only stuck on ----

        static readonly Dictionary<string, Mesh> drawn = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => drawn.Clear();

        /// <summary>Puts a mesh on a part. It goes with whichever half it is on when the part is cut.</summary>
        void Stick(Chunk on, string name, Vector3 at, Action<MeshPaint> draw)
        {
            if (!drawn.TryGetValue(Name + "." + name, out var mesh) || !mesh)
            {
                var m = new MeshPaint();
                draw(m);
                drawn[Name + "." + name] = mesh = m.Build(name);
            }
            var go = new GameObject(name) { layer = on.gameObject.layer };
            go.transform.SetParent(on.transform, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Look.Toon;
            on.Trimmings.Add(go.transform);
        }

        static ConvexPoly Lump(List<Vector3> pts, Color32 c, float vary = .08f) => Hull.FromPoints(pts, Paint.Plain(c, vary));

        /// <summary>Everything on a head that is not head. Positions are the head's own; meshes are drawn round where they are stuck.</summary>
        public void Face(Chunk head, Chunk jaw)
        {
            float k = Skull;
            var dark = Color32.Lerp(Shade, new Color32(30, 14, 34, 255), Flayed ? .5f : .3f);
            var mid = P(0, .1f, .05f, k);
            Stick(head, "face", mid, m =>
            {
                foreach (int s in new[] { -1, 1 })
                {
                    m.Solid(Lump(Shapes.Rock(P(.0275f, .026f, .013f, k), 16, 3, .05f), dark, .04f), P(s * .031f, .104f, .071f, k) - mid, Quaternion.Euler(0, s * 22, 0), 1, .5f);
                    // Brows, tilted up in the middle: it looks more lost than angry. The grinning ones have none to lose.
                    if (!Flayed) m.Solid(Lump(Shapes.Box(P(.044f, .009f, .014f, k), .8f, .2f, 5), Color32.Lerp(Hair, Shade, .35f)), P(s * .032f, .135f, .075f, k) - mid, Quaternion.Euler(0, s * 20, s * (Grins ? 14 : -13)), 1, .5f);
                    m.Solid(Lump(new List<Vector3> { P(0, .02f, -.004f, k), P(0, -.024f, 0, k), P(s * .006f, .024f, -.018f, k), P(s * .016f, .012f, -.024f, k), P(s * .012f, -.012f, -.016f, k), P(s * .004f, -.018f, -.016f, k), P(s * -.006f, 0, -.012f, k) }, Flayed ? Shade : Color32.Lerp(Skin, Shade, .35f)), P(s * .064f, .09f, .006f, k) - mid, Quaternion.identity, 1, .5f);
                }
                if (Flayed) m.Solid(Lump(new List<Vector3> { P(-.01f, .062f, .084f, k) - mid, P(.01f, .062f, .084f, k) - mid, P(0, .092f, .085f, k) - mid, P(0, .066f, .078f, k) - mid }, dark), Vector3.zero, Quaternion.identity, 1, 0);
                else m.Solid(Lump(new List<Vector3> { P(-.007f, .112f, .076f, k), P(.007f, .112f, .076f, k), P(-.015f, .066f, .076f, k), P(.015f, .066f, .076f, k), P(0, .068f, .108f, k), P(0, .078f, .106f, k) }.Moved(-mid), Color32.Lerp(Skin, Shade, .22f)), Vector3.zero, Quaternion.identity, 1, .5f);
            });
            for (int s = -1; s <= 1; s += 2) Eye.Add(head, P(s * .031f, .104f, .069f, k), new Vector3(s * .22f, 0, 1f), .042f * U * k);

            float spread = Grins ? 84f : 58f;
            Row(head, "uppers", .046f, .037f, -1);
            Row(jaw, "lowers", -.002f, .03f, 1);
            void Row(Chunk on, string name, float y, float back, int up)
            {
                var root = P(0, y, .05f, k);
                Stick(on, name, root, m =>
                {
                    float w = 2f * spread / Teeth;
                    for (int i = 0; i < Teeth; i++)
                    {
                        float a = -spread + (i + .5f) * w, r = a * Mathf.Deg2Rad;
                        float wide = (Grins ? .056f : .046f) * w * Mathf.Deg2Rad * .94f, tall = (Grins ? .017f : .014f) * (1f - .25f * Mathf.Abs(a) / spread) * (i % 3 == 1 ? 1.12f : 1f);
                        var at = P(Mathf.Sin(r) * (Grins ? .054f : .043f), y - up * -tall * .5f, .031f + Mathf.Cos(r) * .049f, k);
                        m.Solid(Lump(Shapes.Box(P(wide, tall, .009f, k), up > 0 ? .82f : 1f, .12f, i), Tooth, .05f), at - root, Quaternion.Euler(up < 0 ? 180 : 0, a, 0), 1, 0);
                    }
                });
            }
            Mop(head);
        }

        void Mop(Chunk head)
        {
            float k = Skull;
            var crown = P(0, .15f, -.006f, k);
            if (Top == Mane.Bald) return;
            Stick(head, "mane", crown, m =>
            {
                void Strand(float angle, float y0, float r0, float y1, float r1, float w, Color32 c)
                {
                    float a = angle * Mathf.Deg2Rad;
                    Vector3 o = new(Mathf.Sin(a), 0, Mathf.Cos(a)), side = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)) * (w * U * k);
                    Vector3 p = P(o.x * r0, y0, o.z * r0 * 1.12f, k) - crown, q = P(o.x * r1, y1, o.z * r1 * 1.12f, k) - crown;
                    m.Quad(p - side, q - side * .4f, q + side * .4f, p + side, c, .4f); m.Quad(p + side, q + side * .4f, q - side * .4f, p - side, c, .4f);
                }
                switch (Top)
                {
                    case Mane.Moss:
                        m.Solid(Lump(Shapes.Loft(8, R(-.026f, .07f, .078f, .002f, k), R(.006f, .062f, .068f, .002f, k), R(.032f, .036f, .04f, -.004f, k)), Hair, .16f), Vector3.zero, Quaternion.identity);
                        for (int i = 0; i < 17; i++) { float a = 62f + i * 14.75f; Strand(a, .138f, .067f, .045f + .03f * Mathf.Repeat(i * .618f, 1f), .078f, .011f, Paint.Vary(Hair, new Vector3(i, 2, 0), .18f)); }
                        break;
                    case Mane.Wisps:
                        for (int i = 0; i < 15; i++) { float a = 74f + i * 15.2f; Strand(a, .158f, .05f, .01f + .05f * Mathf.Repeat(i * .618f, 1f), .078f, .0065f, Paint.Vary(Hair, new Vector3(i, 2, 0), .2f)); }
                        m.Solid(Lump(Shapes.Loft(7, R(.0f, .054f, .062f, -.004f, k), R(.036f, .024f, .03f, -.006f, k)), Hair, .16f), Vector3.zero, Quaternion.identity);
                        break;
                    case Mane.Crest:
                        for (int i = 0; i < 5; i++)
                        {
                            float a = -24f + i * 34f;
                            var root = P(0, .13f + Mathf.Cos(a * Mathf.Deg2Rad) * .034f, -.004f - Mathf.Sin(a * Mathf.Deg2Rad) * .052f, k) - crown;
                            m.Solid(Lump(Shapes.Loft(4, R(-.012f, .02f, .02f, 0, k), R(.034f, .008f, .009f, 0, k), R(.052f, 0, 0, 0, k)), Hair, .1f), root, Quaternion.Euler(-a, 0, 0));
                        }
                        break;
                    case Mane.Flames:
                        for (int i = 0; i < 12; i++)
                        {
                            float a = i * 30f, lean = 26f + 22f * Mathf.Repeat(i * .618f, 1f);
                            m.Solid(Lump(Shapes.Loft(4, R(0, .012f, .012f, 0, k), R(.026f, .013f, .013f, 0, k), R(.075f, 0, 0, 0, k)), i % 3 == 0 ? Paint.Hex(0xFFD94A, .85f) : Hair, .1f), P(Mathf.Sin(a * Mathf.Deg2Rad) * .036f, .012f, Mathf.Cos(a * Mathf.Deg2Rad) * .04f, k), Quaternion.Euler(0, a, 0) * Quaternion.Euler(lean, 0, 0));
                        }
                        break;
                }
            });
        }

        /// <summary>Rags round the hips, long ones in front and behind.</summary>
        public void Rags(Chunk hips)
        {
            float w = Mathf.Lerp(1, Girth, .6f);
            Stick(hips, "rags", P(0, 0, 0), m =>
            {
                var belt = Color32.Lerp(Cloth, new Color32(20, 14, 30, 255), .35f);
                m.Solid(Lump(Shapes.Loft(9, R(-.004f, .103f * w, .082f), R(.02f, .104f * w, .083f)), belt, .1f), Vector3.zero, Quaternion.identity);
                // A good thick apron, wide enough to cover the tops of its legs, before and behind.
                foreach (int s in new[] { -1, 1 })
                    m.Solid(Lump(new List<Vector3>
                    {
                        P(-.062f * w, .012f, s * .066f), P(.062f * w, .012f, s * .066f), P(-.05f * w, .008f, s * .088f), P(.05f * w, .008f, s * .088f),
                        P(-.074f * w, -.075f, s * .098f), P(.074f * w, -.078f, s * .098f), P(-.05f * w, -.128f, s * .1f), P(.012f * w, -.142f, s * .102f), P(.058f * w, -.118f, s * .1f), P(-.05f * w, -.12f, s * .09f), P(.058f * w, -.11f, s * .09f),
                    }, Cloth, .14f), Vector3.zero, Quaternion.identity);
                const int n = 18;
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2f * Mathf.PI / n, front = Mathf.Abs(Mathf.Cos(a));
                    Vector3 o = new(Mathf.Sin(a), 0, Mathf.Cos(a)), side = new Vector3(Mathf.Cos(a) * w, 0, -Mathf.Sin(a)) * (.0205f * U);
                    float len = .045f + .075f * front * front + .025f * Mathf.Repeat(i * .618f, 1f);
                    Vector3 p = P(o.x * .101f * w, 0, o.z * .08f), q = P(o.x * .112f * w, -len, o.z * .092f);
                    var c = Paint.Vary(i % 4 == 1 ? Hair : Cloth, new Vector3(i, 1, 0), .16f); c.a = 255;
                    m.Quad(p - side, q - side * .7f, q + side * .35f, p + side, c); m.Quad(p + side, q + side * .35f, q - side * .7f, p - side, c);
                }
            });
        }

        /// <summary>It has been lying in a bog for a long time.</summary>
        public void Growth(Chunk chest)
        {
            if (Flayed) return;
            Stick(chest, "growth", P(0, .19f * Torso, -.02f), m =>
            {
                var rng = new System.Random(Name.Length * 31);
                float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
                var green = Paint.Hex(0x7E9A35);
                for (int i = 0; i < 6; i++)
                {
                    int s = i % 2 * 2 - 1;
                    var at = P(s * F(.05f, .1f) * Shoulders, F(.006f, .022f), F(-.03f, .016f));
                    m.Solid(Lump(Shapes.Rock(P(F(.024f, .042f), F(.009f, .015f), F(.022f, .036f)), 11, i, .2f), green, .2f), at, Quaternion.Euler(0, 0, -s * 24));
                }
            });
        }

        /// <summary>Toes, and the nails on them.</summary>
        public void Toes(Chunk foot, int side)
        {
            float w = Mathf.Lerp(1, Girth, .6f);
            Stick(foot, side < 0 ? "toesL" : "toesR", P(0, -.028f, .09f), m =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float big = i == 0 ? 1.35f : 1f - i * .08f, x = -side * (.022f - i * .0165f) * w;
                    var at = P(x, .001f * big, -.0f - i * .004f);
                    m.Solid(Lump(Shapes.Box(P(.0135f * big, .013f * big, .024f * big), .85f, .1f, i), Color32.Lerp(Skin, Shade, .5f)), at, Quaternion.identity);
                    m.Solid(Lump(Shapes.Box(P(.009f * big, .004f * big, .009f * big), .8f), Color32.Lerp(Tooth, Shade, .3f)), at + P(0, .0065f * big, .008f * big), Quaternion.identity);
                }
            });
        }
    }
}
