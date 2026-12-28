using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Colour choices for faces. Alpha is how normally a face is lit: 255 ordinary, 0 glowing.</summary>
    public static class Paint
    {
        public static Color32 Hex(int rgb, float glow = 0) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)(255 * (1 - glow)));

        /// <summary>The same colour in linear space, for handing straight to a shader.</summary>
        public static Vector4 Lin(int rgb, float k = 1) { var c = ((Color)Hex(rgb)).linear; return new Vector4(c.r * k, c.g * k, c.b * k, 1); }

        static float Hash(Vector3 p) => Mathf.Repeat(Mathf.Sin(Vector3.Dot(p, new Vector3(127.1f, 311.7f, 74.7f))) * 43758.547f, 1f);

        public static Color32 Vary(Color32 c, Vector3 at, float amount)
        {
            float k = 1f + (Hash(at) - .5f) * 2f * amount;
            return new Color32((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), c.a);
        }

        public static Func<Vector3, Vector3, Color32> Plain(Color32 c, float vary = .07f) => (_, p) => Vary(c, p, vary);

        /// <summary>Different paint for the back, the flanks and the belly.</summary>
        public static Func<Vector3, Vector3, Color32> Beast(Color32 back, Color32 flank, Color32 belly, float vary = .07f) =>
            (n, p) => Vary(n.y > .5f ? back : n.y < -.4f ? belly : flank, p, vary);

        /// <summary>Changes colour part-way down a limb, like a sock.</summary>
        public static Func<Vector3, Vector3, Color32> Sock(Color32 leg, Color32 sock, float belowY, float vary = .06f) =>
            (_, p) => Vary(p.y < belowY ? sock : leg, p, vary);
    }

    /// <summary>Shapes shared by every monster of a kind.</summary>
    public static class Molds
    {
        static readonly Dictionary<string, Mold> made = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => made.Clear();

        public static Mold Get(string name, Substance of, Func<Func<Vector3, Vector3, Color32>> paint, Func<List<Vector3>> shape)
        {
            if (!made.TryGetValue(name, out var m)) made[name] = m = new Mold(Hull.FromPoints(shape(), paint()), of.Inside);
            return m;
        }

        /// <summary>A leg segment hanging along -Y: knobbly at the joint, thin in the shaft. The sock is the part below <paramref name="sock"/> (0 to 1).</summary>
        public static List<Vector3> Segment(float length, float top, float bottom, int sides = 5, float sock = .7f)
        {
            float mid = Mathf.Lerp(top, bottom, sock) * 1.16f;   // a slight bulge, so the sock gets faces of its own
            return Shapes.Loft(sides,
                new Ring(top * .6f, top * .55f), new Ring(-top * .4f, top), new Ring(-length * sock, mid), new Ring(-length, bottom));
        }
    }
}
