using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>What flying looks and sounds like.</summary>
    public class FlightTests : Playground
    {
        static Color32[] Picture(Camera cam)
        {
            var to = RenderTexture.GetTemporary(640, 360, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = to;
            cam.Render();
            RenderTexture.active = to;
            var t = new Texture2D(640, 360, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
            var all = t.GetPixels32();
            RenderTexture.active = null; cam.targetTexture = null;
            Object.Destroy(t); RenderTexture.ReleaseTemporary(to);
            return all;
        }

        /// <summary>What share of the pixels differ, between two distances from the middle. The top and bottom edges are at 1.</summary>
        static float Changed(Color32[] a, Color32[] b, float inner, float outer)
        {
            int all = 0, changed = 0;
            for (int i = 0; i < a.Length; i++)
            {
                float r = new Vector2(i % 640 - 319.5f, i / 640 - 179.5f).magnitude / 180f;
                if (r < inner || r > outer) continue;
                all++;
                if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 24) changed++;
            }
            return changed / (float)all;
        }

        [UnityTest]
        public IEnumerator Speed_draws_strokes_at_the_edge_and_none_where_you_look()
        {
            var cam = new GameObject("Eye").AddComponent<Camera>();
            cam.transform.position = new Vector3(0, 2, -5);
            var ink = cam.gameObject.AddComponent<InkCamera>();
            yield return null;
            var still = Picture(cam);
            Assert.AreEqual(0, Changed(still, Picture(cam), 0, 3), "the same picture twice");
            foreach (var way in new[] { Vector3.forward, Vector3.back, Vector3.right, new Vector3(1, .3f, 1), Vector3.down })
            {
                ink.Rush = 1; ink.Way = way;
                var fast = Picture(cam);
                float middle = Changed(still, fast, 0, .5f), edge = Changed(still, fast, 1.1f, 3f);
                Debug.Log($"heading {way}: {middle:P1} of the middle, {edge:P1} of the edge");
                Assert.AreEqual(0, middle); Assert.That(edge, Is.InRange(.03f, .5f));
            }
            ink.Rush = 0;
            Assert.AreEqual(0, Changed(still, Picture(cam), 0, 3), "gone again");
        }

        [UnityTest]
        public IEnumerator They_are_for_flying_fast_and_for_nothing_else()
        {
            yield return Arm(0, Vector3.zero);
            me.Controls.Move = Vector2.up; me.Controls.Sprint = true;
            yield return Simulate(1f);
            Assert.Greater(me.FlatSpeed, 8f); Assert.AreEqual(0, me.Ink.Rush, "running");
            me.Controls.Move = Vector2.zero; me.Controls.Sprint = false;
            float shaky = Feel.Shakiness;
            foreach (float shake in new[] { .7f, 0f })
            {
                Feel.Shakiness = shake;
                me.Body.position = new Vector3(0, 40, 0); me.Body.linearVelocity = new Vector3(0, 0, 27);
                yield return Simulate(.4f);
                if (shake > 0) Assert.Greater(me.Ink.Rush, .5f, "flying"); else Assert.AreEqual(0, me.Ink.Rush, "for somebody who wants the camera to keep still");
            }
            Feel.Shakiness = shaky;
        }

        static float Loudness(Sound s) => GameObject.Find("Sounds").GetComponentsInChildren<AudioSource>().Where(v => v.clip && v.clip.name == s.ToString()).Select(v => v.volume).DefaultIfEmpty(0).Max();

        IEnumerator Ready()
        {
            Sfx.Warm();
            Sfx.Volume = .8f;
            for (int i = 0; i < 400; i++) { Sfx.Play(Sound.Tick, Vector3.zero); if (Loudness(Sound.Tick) > 0) yield break; yield return new WaitForSecondsRealtime(.02f); }
            Assert.Fail("no sound");
        }

        [UnityTest]
        public IEnumerator You_hear_the_gas_while_it_burns_and_the_wind_while_you_fly()
        {
            Block(new Vector3(0, 22, 30), Vector3.one * 5);
            yield return Ready();
            yield return Arm(0, Vector3.zero);
            Assert.AreEqual(0, Loudness(Sound.Wind)); Assert.AreEqual(0, Loudness(Sound.Jet));
            me.Controls.Sprint = true;
            yield return Haul(new Vector3(0, 21, 28), .7f);
            Assert.IsTrue(me.Gas.Burning); Assert.Greater(Loudness(Sound.Jet), .05f); Assert.Greater(Loudness(Sound.Wind), .05f);
            me.Controls.CastHeld = me.Controls.Sprint = false;
            yield return Simulate(3f);
            Assert.IsTrue(me.Grounded);
            float when = Time.realtimeSinceStartup;
            while ((Loudness(Sound.Jet) > 0 || Loudness(Sound.Wind) > 0) && Time.realtimeSinceStartup - when < 2) yield return null;
            Assert.AreEqual(0, Loudness(Sound.Wind)); Assert.AreEqual(0, Loudness(Sound.Jet));
        }

        [UnityTest]
        public IEnumerator Leaves_rustle_when_you_go_through_them()
        {
            var crown = Block(new Vector3(0, 9, 0), new Vector3(3, 2, 3));
            crown.layer = Layers.Leaves;
            yield return Ready();
            yield return Arm(0, new Vector3(6, 0, 0));
            Assert.AreEqual(0, Loudness(Sound.Rustle));
            me.Body.position = new Vector3(-7, 9.3f, 0); me.Body.linearVelocity = new Vector3(16, 3, 0);
            yield return Simulate(.6f);
            Assert.Greater(me.Position.x, 1.5f); Assert.Greater(Loudness(Sound.Rustle), .05f);
        }

        [UnityTest]
        public IEnumerator The_hook_sits_on_the_drum_until_it_is_shot()
        {
            Block(new Vector3(0, 12, 14), Vector3.one * 4);
            yield return Arm(1, Vector3.zero);
            bool Loaded() => me.GetComponentsInChildren<Transform>(true).Concat(me.Eye.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Loaded hook").gameObject.activeInHierarchy;
            Assert.IsTrue(Loaded());
            yield return Haul(new Vector3(0, 12, 12), .2f);
            Assert.IsFalse(Loaded());
            me.Controls.CastHeld = false;
            yield return Simulate(.2f);
            Assert.IsTrue(Loaded());
        }

        // Flying at twenty metres a second, wire left hanging where the hand was would trail off behind you.
        [UnityTest]
        public IEnumerator The_wire_runs_straight_from_the_hand_to_the_flying_hook()
        {
            Block(new Vector3(0, 10, 30), new Vector3(60, 4, 4));
            yield return Arm(0, Vector3.zero);
            me.Body.position = new Vector3(-8, 9, 0); me.Body.linearVelocity = new Vector3(20, 3, 0);
            yield return Simulate(.05f);
            LookAt(new Vector3(4, 10, 28)); yield return Simulate(.05f);
            me.Controls.Cast = me.Controls.CastHeld = true;
            float strays = 0, off = 0; int flying = 0, hauled = 0;
            for (int i = 0; i < 40 && hauled < 4; i++)
            {
                yield return Simulate(1f / 60f);
                var line = me.Arsenal.Line;
                if (!line) continue;
                if (line.Latched) hauled++; else flying++;
                Vector3 hand = me.Arsenal.Hand(), hook = line.Hook.World;
                foreach (var p in line.GetComponent<MeshFilter>().sharedMesh.vertices) { WireSolver.ClosestSegments(p, p, hand, hook, out _, out _, out var a, out var b); strays = Mathf.Max(strays, (a - b).magnitude); }
                off = Mathf.Max(off, Vector3.Angle(line.Bend - me.Position, hook - me.Position));
            }
            Debug.Log($"{flying} frames in flight, {hauled} on the hook: the wire strays {strays:0.00} m, what it hangs from is {off:0.0} degrees off");
            Assert.Greater(flying, 8); Assert.AreEqual(4, hauled); Assert.Less(strays, .8f); Assert.Less(off, 4f);
        }

        [UnityTest]
        public IEnumerator With_a_monster_on_it_the_hand_knows_which_way_the_wire_goes()
        {
            var slab = Creature.Spawn<Slab>(new Vector3(0, 0, 11f));
            yield return Arm(0, Vector3.zero);
            yield return Throw(slab.Position);
            me.Controls.CastHeld = true;
            yield return Simulate(.4f);
            var line = me.Arsenal.Line;
            Assert.IsTrue(line && line.Latched && !line.Hauling);
            Assert.Less(Vector3.Angle(line.Bend - me.Arsenal.Hand(), line.Hook.World - me.Arsenal.Hand()), 15f);
            // Round a corner it goes to the corner.
            me.Controls.CastHeld = false;
            Block(new Vector3(3.2f, 1, 5), new Vector3(4, 4, 1));
            me.Body.position = new Vector3(5, .95f, 0);
            yield return Simulate(.6f);
            Assert.IsTrue(me.Arsenal.Line == line);
            Debug.Log($"hand {me.Arsenal.Hand()}, wire goes to {line.Bend}, hook at {line.Hook.World}");
            Assert.Less((line.Bend - me.Arsenal.Hand()).magnitude, 3f); Assert.Greater((line.Bend - me.Arsenal.Hand()).magnitude, .4f);
        }

        // The hand with the drum follows the wire round, as far as an arm goes.
        [UnityTest]
        public IEnumerator The_left_hand_points_at_what_it_hangs_from()
        {
            Block(new Vector3(0, 12, 14), Vector3.one * 4);
            yield return Arm(0, Vector3.zero);
            yield return Haul(new Vector3(0, 12, 12), .35f);
            Vector3 Out() { var s = me.Eye.GetComponentsInChildren<Transform>().First(t => t.name == "Spool"); return me.Eye.transform.InverseTransformDirection(s.forward); }
            var ahead = Out();
            var to = me.Arsenal.Line.Bend - me.Eye.transform.position;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            me.Face(yaw + 60, 0); yield return Simulate(.25f);
            var left = Out();
            me.Face(yaw - 60, 0); yield return Simulate(.25f);
            var right = Out();
            Debug.Log($"ahead {ahead}, left {left}, right {right}");
            Assert.Less(left.x, ahead.x - .2f); Assert.Greater(right.x, ahead.x + .2f);
        }
    }
}
