using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    // The drowned town, where the giants come. A square with a fire on it, two rings of houses and old trees with streets a giant can
    // walk down, and round a third of it a great wall with a hole in it.
    public sealed partial class SwampWorld
    {
        const float TownRadius = 78f;
        /// <summary>Behind the wall the land goes on for a bit. That is as far as it goes.</summary>
        const float Shore = 104f;
        /// <summary>Which way the breach is from the square, in degrees. The sun comes up in it.</summary>
        const float Breach = 28f;
        const float TreeScale = 1.5f, Aloft = 20f;

        static Vector2 Compass(float yaw, float d) => new(Mathf.Sin(yaw * Mathf.Deg2Rad) * d, Mathf.Cos(yaw * Mathf.Deg2Rad) * d);
        /// <summary>How far round from the breach something is, in degrees.</summary>
        static float Off(Vector2 p) => Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg, Breach));
        /// <summary>From 0 behind the wall to 1 where there is none, and the bog begins.</summary>
        static float Open(Vector2 p) => Ease(66f, 82f, Off(p));
        static float TownEdge(Vector2 p) => Mathf.Lerp(Shore, TownRadius, Open(p));
        static float Ease(float from, float to, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, x));

        enum Lot : byte { House, Ruin, Tree, Church }
        readonly List<(Lot what, Vector2 at, float yaw, float ground)> lots = new();

        void Town()
        {
            StakeOutTown();
            Lay(112, 2.4f, TownShape, TownPaint);
            BuildWater();
            Fire();
            var p = Compass(Breach + 180f, 9.5f);
            Start = (new Vector3(p.x, Land.At(p.x, p.y), p.y), Breach);

            Ruins.Wall(this, rng, Breach);
            foreach (var (what, at, yaw, _) in lots)
            {
                var here = new Vector3(at.x, Land.At(at.x, at.y), at.y);
                if (what == Lot.House) Ruins.House(this, rng, here, yaw + R(-7f, 7f) + (rng.Next(4) == 0 ? 90f : 0), R(9.5f, 12.5f), R(7f, 8.2f));
                else if (what == Lot.Ruin) Ruins.Wreck(this, rng, here, yaw + R(-9f, 9f), R(9.5f, 11.5f), R(7f, 8f));
                else if (what == Lot.Church) Ruins.Church(this, rng, here, yaw);
            }
            Grove();
            Masts();
            Bones();
            Leavings();
            paths = new Paths(this);
        }

        // ---- the plan ----

        void StakeOutTown()
        {
            taken.Add((Vector2.zero, 15f));
            // The street from the breach to the square stays open for whatever comes down it.
            for (float d = 18f; d < 100f; d += 6f) taken.Add((Compass(Breach, d), 8f));
            // Round the square: the church on one side of the street, a tree on the other, and then houses and trees by turns.
            int church = rng.Next(2) * 6;
            for (int i = 0; i < 7; i++) Claim(i == church ? Lot.Church : i % 2 == 0 ? Lot.Tree : Lot.House, Breach + 36f + i * 48f + R(-3f, 3f), R(27f, 29.5f));
            int tree = rng.Next(3), first = rng.Next(12), second = (first + rng.Next(4, 8)) % 12;
            for (int i = 0; i < 12; i++) Claim(i % 3 == tree ? Lot.Tree : i == first || i == second ? Lot.Ruin : Lot.House, Breach + 19f + i * 29.3f + R(-2.5f, 2.5f), R(49.5f, 53f));
            // And where there is no wall, some more of the trees, with room between them to wade in.
            for (int i = 0; i < 5; i++) Claim(Lot.Tree, Breach + 88f + i * 46f + R(-5f, 5f), R(65f, 70f));

            void Claim(Lot what, float yaw, float d)
            {
                var at = Compass(yaw, d);
                lots.Add((what, at, yaw, Mathf.Clamp(RawTown(at.x, at.y), .4f, 1f)));
                taken.Add((at, what == Lot.Tree ? 7f : 8.5f));
                if (what == Lot.Church) taken.Add((Compass(yaw, d + 9f), 7f));
            }
        }

        float RawTown(float x, float z)
        {
            float broad = Mathf.PerlinNoise(x * .022f + noise.x, z * .022f + noise.y), fine = Mathf.PerlinNoise(x * .1f + noise.y, z * .1f + noise.z);
            float land = Mathf.Clamp(.55f + (broad - .42f) * 2.4f, -.1f, 1.3f) + (fine - .5f) * .5f;
            // The canals have long since stopped keeping to their beds.
            float canal = Mathf.Abs(Mathf.PerlinNoise(x * .016f + noise.z, z * .016f + noise.x) - .5f) * 2f;
            return Mathf.Lerp(-.8f, land, Ease(.03f, .14f, canal));
        }

        float TownShape(float x, float z)
        {
            var here = new Vector2(x, z);
            float r = here.magnitude, h = RawTown(x, z), fine = (Mathf.PerlinNoise(x * .1f + noise.y, z * .1f + noise.z) - .5f) * .2f, off = Off(here);
            h = Mathf.Lerp(.7f + fine, h, Ease(14f, 21f, r));
            if (off < 60f) h = Mathf.Lerp(.55f + fine, h, Ease(6f, 12f, r * Mathf.Sin(off * Mathf.Deg2Rad)));
            foreach (var (what, at, _, ground) in lots)
            {
                float d = Vector2.Distance(at, here), flat = what == Lot.Tree ? 4f : 7.5f;
                if (d < flat + 6f) h = Mathf.Lerp(ground, h, Ease(flat, flat + 6f, d));
            }
            float shore = Mathf.Lerp(Shore, TownRadius - 5f, Open(here));
            h = Mathf.Lerp(h, -2.3f, Ease(shore, shore + 14f, r));
            return h + Mathf.Max(0, Mathf.PerlinNoise(x * .04f + noise.z, z * .04f + noise.y) - .55f) * 13f * Mathf.InverseLerp(shore + 20f, shore + 32f, r);
        }

        Color32 TownPaint(Vector3 c, Vector3 n)
        {
            var here = new Vector2(c.x, c.z);
            float patch = Mathf.PerlinNoise(c.x * .07f + 40, c.z * .07f + 80), r = here.magnitude, beside = Off(here) < 60f ? r * Mathf.Sin(Off(here) * Mathf.Deg2Rad) : 99f;
            bool paved = r < 14f + patch * 5f || (beside < 4.5f + patch * 3.5f && r < 88f) || (Mathf.Abs(r - 40f) < 3.4f && patch > .4f);
            Color32 col;
            if (c.y < -.05f) col = Paint.Hex(0x47495C);
            else if (c.y < .18f) col = Paint.Hex(0x77656C);
            else if (paved) col = Mathf.Repeat(c.x * .37f + c.z * .61f, 1f) < .5f ? Paint.Hex(0xBFA48C) : Paint.Hex(0xAE9082);
            else if (n.y < .86f) col = Paint.Hex(0x9A6A4E);
            else col = patch < .38f ? Paint.Hex(0x6F8A54) : patch < .6f ? Paint.Hex(0x8FA04E) : Paint.Hex(0x5F7F5A);
            return Paint.Vary(col, c, .09f);
        }

        // ---- what grows there ----

        void Grove()
        {
            var plain = new List<Stamp>();
            var decks = new List<(Vector3 at, float trunk, List<float> ways, bool hut)>();
            int n = 0;
            foreach (var (what, at, _, _) in lots)
            {
                if (what != Lot.Tree) continue;
                int i = n++;
                var foot = new Vector3(at.x, Land.At(at.x, at.y), at.y);
                // Every tree near the square, and every second one further out, has somebody's boards round it.
                bool built = i < 3 || i % 2 == 0;
                float scale = built ? TreeScale : R(1.35f, 1.6f), keep = built ? (Aloft - foot.y) / scale : 0;
                Stamp s;
                if (built || plain.Count < 3) s = Giant(i + 20, keep, 7.5f); else s = plain[rng.Next(plain.Count)];
                if (!built && !plain.Contains(s)) plain.Add(s);
                var turn = Plant(s, foot, scale, true);
                if (!built) continue;
                var (c, trunk) = s.TrunkAt(keep);
                decks.Add((foot + turn * c * scale, trunk * scale, new List<float>(), i > 2 && i % 4 == 0));
            }
            // From tree to tree, wherever two of them are near enough and nothing stands in between.
            for (int i = 0; i < decks.Count; i++)
                for (int k = i + 1; k < decks.Count; k++)
                {
                    var (a, ra, wa, ha) = decks[i];
                    var (b, rb, wb, hb) = decks[k];
                    if (ha || hb || wa.Count > 1 || wb.Count > 1 || Maths.FlatDistance(a, b) > 40f || Crowded(a, b)) continue;
                    var way = (b - a).Flat().normalized;
                    Heights.Bridge(this, rng, a + way * (ra + 2.1f), b - way * (rb + 2.1f));
                    wa.Add(Mathf.Atan2(way.z, way.x));
                    wb.Add(Mathf.Atan2(-way.z, -way.x));
                }
            foreach (var (at, trunk, ways, hut) in decks)
                if (hut) Heights.House(this, rng, at, trunk); else Heights.Platform(this, rng, at, trunk, trunk + 2.2f, ways.ToArray());
            // More of them out in the mist.
            for (int i = 0; i < 16; i++)
            {
                var p = Compass(Breach + 74f + (i + R(.1f, .9f)) * 212f / 16f, R(94f, 116f));
                Plant(plain[rng.Next(plain.Count)], new Vector3(p.x, Mathf.Max(-.5f, Land.At(p.x, p.y)), p.y), R(1.3f, 1.9f), false);
            }

            bool Crowded(Vector3 a, Vector3 b)
            {
                Vector2 p = new(a.x, a.z), d = new Vector2(b.x, b.z) - p;
                foreach (var (what, at, _, _) in lots)
                {
                    float t = Vector2.Dot(at - p, d) / d.sqrMagnitude;
                    if (t is > .08f and < .92f && what is Lot.Tree or Lot.Church && Vector2.Distance(p + d * t, at) < 9f) return true;
                }
                return p.magnitude < 14f || Vector2.Distance(p + d * Mathf.Clamp01(-Vector2.Dot(p, d) / d.sqrMagnitude), Vector2.zero) < 15f;      // nothing over the square
            }
        }

        // The harbour was somewhere here once.
        void Masts()
        {
            var tall = new List<Vector2>();
            var beside = new List<Vector2>();
            foreach (var (what, at, yaw, _) in lots)
            {
                if (what == Lot.Tree) tall.Add(at);
                if (what is not (Lot.House or Lot.Ruin) || at.magnitude < 40f) continue;
                foreach (float side in new[] { -78f, 78f })
                    if (at + Compass(yaw + side, 8f) is var p && Vector2.Distance(p, Compass(Breach, p.magnitude)) > 11f) beside.Add(p);
            }
            // All round the square, where the lanes between the houses come out.
            for (int i = 0; i < 6; i++) Put(Compass(Breach + 60f + i * 48f + R(-4f, 4f), R(17f, 18.5f)), 0);
            // And a few further out, each where there is the least to swing from so far.
            for (int i = 0; i < 5; i++)
            {
                Vector2 best = default;
                float most = 0;
                foreach (var p in beside)
                {
                    float near = 999f;
                    foreach (var t in tall) near = Mathf.Min(near, Vector2.Distance(t, p));
                    if (near > most) { most = near; best = p; }
                }
                Put(best, 90f);      // with its yards along the lane, and not over the roof next door
            }

            void Put(Vector2 p, float turn)
            {
                tall.Add(p);
                taken.Add((p, 1.5f));
                Ruins.Mast(this, rng, new Vector3(p.x, Land.At(p.x, p.y), p.y), Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg + turn + R(-25f, 25f), R(25f, 31f));
            }
        }

        // Somebody bigger got this far once, from the side where there is no wall.
        void Bones()
        {
            for (int i = 0; i < 60; i++)
            {
                var p = Compass(Breach + R(88f, 272f), R(55f, 68f));
                float h = Land.At(p.x, p.y);
                if (h is < -.8f or > 3f || !Free(p, 8.5f)) continue;
                taken.Add((p, 8.5f));
                Heights.Bones(this, rng, new Vector3(p.x, h, p.y), R(0, 360f));
                return;
            }
        }

        void Leavings()
        {
            for (int i = 0; i < 12; i++) if (Spot(i < 4 ? 15f : 22f, i < 4 ? 20f : TownRadius - 10f, 1.2f, .2f, 3f, out var p)) Lantern.Build(this, Sector(p).solid, p, R(0, 360));
            var dead = new[] { Flora.Dead(Seed + 11), Flora.Dead(Seed + 12) };
            for (int i = 0; i < 6; i++) if (Spot(60f, TownRadius - 2f, 1.8f, -.7f, 3f, out var p)) Plant(dead[rng.Next(dead.Length)], p, R(.9f, 1.3f), true);
            for (int i = 0; i < 16; i++) if (Spot(16f, TownRadius - 6f, 1.6f, .1f, 3f, out var p)) Ruins.Goods(this, rng, p);
            var small = new[] { Flora.Cypress(Seed + 1, Paint.Hex(0x7F9B4A), Paint.Hex(0x46675A)), Flora.Cypress(Seed + 2, Paint.Hex(0xC98A35), Paint.Hex(0x8A4F3A)), Flora.Cypress(Seed + 3, Paint.Hex(0x5F8F62), Paint.Hex(0x35564F)) };
            for (int i = 0; i < 46; i++)
            {
                var p = Compass(Breach + 72f + R(0, 216f), R(TownRadius + 6f, 112f));
                Plant(small[rng.Next(small.Length)], new Vector3(p.x, Mathf.Max(-.5f, Land.At(p.x, p.y)), p.y), R(1.1f, 1.9f), false);
            }
            for (int i = 0; i < 260; i++)
            {
                var p = Compass(R(0, 360f), R(17f, TownRadius + 10f));
                float h = Land.At(p.x, p.y);
                if (h is < -.8f or > .35f || !Free(p, 0)) continue;
                Flora.Reeds(Sector(new Vector3(p.x, 0, p.y)).soft, new Vector3(p.x, h, p.y), rng, R(.9f, 1.6f));
            }
            for (int i = 0; i < 120; i++)
            {
                var p = Compass(R(0, 360f), R(20f, TownRadius + 16f));
                if (Land.At(p.x, p.y) < -.25f) Flora.LilyPad(Sector(new Vector3(p.x, 0, p.y)).solid, new Vector3(p.x, WaterLevel + .025f, p.y), R(.35f, .9f), rng);
            }
        }

        // ---- who comes ----

        /// <summary>
        /// Where a giant sets out from: behind the wall, or a long way out in the mist. Never near the player, nor where they can
        /// see it, which rules out behind the wall for somebody who is up on it.
        /// </summary>
        public Vector3 Approach(Vector3 player, System.Random r, float girth)
        {
            float U(float a, float b) => Mathf.Lerp(a, b, (float)r.NextDouble());
            Vector3 best = default;
            float score = -999f;
            bool gap = r.NextDouble() < .5;
            for (int i = 0, found = 0; i < 120 && found < 8; i++)
            {
                // Beside the hole, not in it, or it could be seen from the square. If the one way in will not do, there is the other.
                var q = gap ^ i >= 60 ? Compass(Breach + U(11f, 22f) * (r.Next(2) * 2 - 1), U(88f, 98f)) : Compass(Breach + U(92f, 268f), U(118f, 127f));
                var p = new Vector3(q.x, Land.At(q.x, q.y), q.y);
                float far = Maths.FlatDistance(p, player);
                if (!paths.Roomy(p, girth) || Taken(p, girth * 2.4f)) continue;
                if (Physics.CheckSphere(p + Vector3.up * (girth * 4f), girth, Layers.Scenery, QueryTriggerInteraction.Ignore)) continue;      // that is where its hips will be
                if (far < 45f || (far < 110f && (Seen(girth * 4f) || Seen(girth * 7f)))) continue;
                bool Seen(float up) => !Physics.Linecast(player + Vector3.up * 1.6f, p + Vector3.up * up, Layers.WorldMask, QueryTriggerInteraction.Ignore);
                found++;
                float s = Mathf.Min(far, 120f) + U(0, 25f);
                if (s > score) { score = s; best = p; }
            }
            if (score < 0) { var q = Compass(Breach + 180f, 122f); best = new Vector3(q.x, Land.At(q.x, q.y), q.y); }
            return best;
        }
    }
}
