using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SwampMonsters
{
    /// <summary>One lighting scheme. The whole look of a wave comes from swapping these.</summary>
    [Serializable]
    public struct Mood
    {
        public Color Shade, Mid, Lit, Sky;          // the three bands of light, plus what shadows pick up from above
        public Color FogNear, FogFar;               // near fog tints, far fog is the horizon
        public Color SkyMid, SkyTop, Sun;
        public float FogStart, FogEnd, SunSize, SunHeight, SunYaw, Stars, Clouds, Trees;

        static Color C(int rgb, float k = 1f) { var c = (Color)Paint.Hex(rgb); return new Color(c.r * k, c.g * k, c.b * k); }

        /// <summary>Mustard evening, the opening look.</summary>
        public static readonly Mood Dusk = new()
        {
            Shade = C(0x4A3A6B), Mid = C(0xC9A98A), Lit = C(0xFFF0B8, 1.08f), Sky = C(0x3A4A55, .55f), FogNear = C(0x4F6B5E), FogFar = C(0xE8A845), SkyMid = C(0xD9793F), SkyTop = C(0x5B3A63), Sun = C(0xFFF2B0),
            FogStart = 9, FogEnd = 78, SunSize = .11f, SunHeight = 19, SunYaw = 28, Stars = 0, Clouds = 1f, Trees = .3f,
        };
        /// <summary>Sour green haze.</summary>
        public static readonly Mood Murk = new()
        {
            Shade = C(0x2B4152), Mid = C(0xA9B07C), Lit = C(0xF4FFB0, 1.05f), Sky = C(0x3F5A4A, .5f), FogNear = C(0x3E6B5B), FogFar = C(0xB9C75A), SkyMid = C(0x7FA05A), SkyTop = C(0x2F5560), Sun = C(0xF8FFC2),
            FogStart = 6, FogEnd = 62, SunSize = .085f, SunHeight = 33, SunYaw = 70, Stars = 0, Clouds = 1.15f, Trees = .3f,
        };
        /// <summary>Teal night under a fat moon.</summary>
        public static readonly Mood Night = new()
        {
            Shade = C(0x241F4D), Mid = C(0x5E7FA6), Lit = C(0xBDE8E0), Sky = C(0x2A3A66, .5f), FogNear = C(0x20405C), FogFar = C(0x3F8C8C), SkyMid = C(0x24486B), SkyTop = C(0x140F33), Sun = C(0xE9FBE0),
            FogStart = 6, FogEnd = 66, SunSize = .13f, SunHeight = 30, SunYaw = -40, Stars = 1, Clouds = .7f, Trees = .3f,
        };
        /// <summary>For the boss.</summary>
        public static readonly Mood Blood = new()
        {
            Shade = C(0x2E1440), Mid = C(0xB0506A), Lit = C(0xFFC48A, 1.05f), Sky = C(0x4A1F4F, .55f), FogNear = C(0x5A1F45), FogFar = C(0xE0442F), SkyMid = C(0x9E1F3D), SkyTop = C(0x230B2B), Sun = C(0xFFE39A),
            FogStart = 10, FogEnd = 90, SunSize = .17f, SunHeight = 17, SunYaw = 10, Stars = .6f, Clouds = 1f, Trees = .32f,
        };

        /// <summary>First light over the wall. The clearest of them, because there is more to see.</summary>
        public static readonly Mood Dawn = new()
        {
            Shade = C(0x3F4468), Mid = C(0xC4A08C), Lit = C(0xFFEFC4, 1.08f), Sky = C(0x46566B, .55f), FogNear = C(0x5F7A80), FogFar = C(0xF2C98A), SkyMid = C(0xE79A6B), SkyTop = C(0x4F6E94), Sun = C(0xFFF6C8),
            FogStart = 34, FogEnd = 195, SunSize = .12f, SunHeight = 14, SunYaw = 28, Stars = 0, Clouds = 1f, Trees = .28f,
        };

        /// <summary>A clear day over the town.</summary>
        public static readonly Mood Noon = new()
        {
            Shade = C(0x35507A), Mid = C(0xB9B498), Lit = C(0xFFFBE0, 1.06f), Sky = C(0x4A6A86, .55f), FogNear = C(0x5E8A92), FogFar = C(0xC4E4D2), SkyMid = C(0x74C2C8), SkyTop = C(0x2C6FA0), Sun = C(0xFFFFE8),
            FogStart = 42, FogEnd = 215, SunSize = .09f, SunHeight = 36, SunYaw = 28, Stars = 0, Clouds = 1.2f, Trees = .28f,
        };
        /// <summary>Dust and smoke over it.</summary>
        public static readonly Mood Brass = new()
        {
            Shade = C(0x4A3350), Mid = C(0xC98F5E), Lit = C(0xFFE3A6, 1.06f), Sky = C(0x5A4658, .55f), FogNear = C(0x7A5A52), FogFar = C(0xE8A054), SkyMid = C(0xC96A3E), SkyTop = C(0x6B3F4F), Sun = C(0xFFEBB0),
            FogStart = 30, FogEnd = 178, SunSize = .12f, SunHeight = 24, SunYaw = 28, Stars = 0, Clouds = 1.3f, Trees = .3f,
        };
        /// <summary>A clear night in the breach.</summary>
        public static readonly Mood Moon = new()
        {
            Shade = C(0x231F54), Mid = C(0x6286B0), Lit = C(0xC8F0E6), Sky = C(0x2C3F70, .5f), FogNear = C(0x244A66), FogFar = C(0x54A09C), SkyMid = C(0x28527A), SkyTop = C(0x120F35), Sun = C(0xECFBE4),
            FogStart = 32, FogEnd = 185, SunSize = .14f, SunHeight = 27, SunYaw = 28, Stars = 1, Clouds = .7f, Trees = .3f,
        };
        /// <summary>The last of the light, for the tallest of them to stand in front of.</summary>
        public static readonly Mood Ember = new()
        {
            Shade = C(0x35163F), Mid = C(0xB8566A), Lit = C(0xFFCB8C, 1.06f), Sky = C(0x4F2350, .55f), FogNear = C(0x6A2A48), FogFar = C(0xEC5A34), SkyMid = C(0xB02C3C), SkyTop = C(0x2C0F33), Sun = C(0xFFE9A6),
            FogStart = 32, FogEnd = 190, SunSize = .17f, SunHeight = 16, SunYaw = 28, Stars = .5f, Clouds = 1f, Trees = .3f,
        };

        /// <summary>How much of something this far away is lost in the mist, from 0 to 1.</summary>
        public float Mist(float distance) { float f = 1 - Mathf.InverseLerp(FogStart, FogEnd, distance); return 1 - f * f; }

        public static Mood Blend(in Mood a, in Mood b, float t) => new()
        {
            Shade = Color.Lerp(a.Shade, b.Shade, t), Mid = Color.Lerp(a.Mid, b.Mid, t), Lit = Color.LerpUnclamped(a.Lit, b.Lit, t), Sky = Color.Lerp(a.Sky, b.Sky, t),
            FogNear = Color.Lerp(a.FogNear, b.FogNear, t), FogFar = Color.Lerp(a.FogFar, b.FogFar, t), SkyMid = Color.Lerp(a.SkyMid, b.SkyMid, t), SkyTop = Color.Lerp(a.SkyTop, b.SkyTop, t), Sun = Color.Lerp(a.Sun, b.Sun, t),
            FogStart = Mathf.Lerp(a.FogStart, b.FogStart, t), FogEnd = Mathf.Lerp(a.FogEnd, b.FogEnd, t), SunSize = Mathf.Lerp(a.SunSize, b.SunSize, t),
            SunHeight = Mathf.Lerp(a.SunHeight, b.SunHeight, t), SunYaw = Mathf.LerpAngle(a.SunYaw, b.SunYaw, t), Stars = Mathf.Lerp(a.Stars, b.Stars, t), Clouds = Mathf.Lerp(a.Clouds, b.Clouds, t), Trees = Mathf.Lerp(a.Trees, b.Trees, t),
        };
    }

    /// <summary>Owns the sun, the sky and the post-processing, and fades between moods.</summary>
    public sealed class Atmosphere : MonoBehaviour
    {
        public static Atmosphere Current { get; private set; }

        Mood from = Mood.Dusk, to = Mood.Dusk;
        float fade = 1, fadeTime = 1;
        Light sun;
        VolumeProfile profile;
        ChromaticAberration fringe;
        Material sky;
        float fringeKick;

        void Awake()
        {
            Current = this;
            sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(transform);
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1;
            sun.intensity = 1;                       // the shader uses the bands above, not this
            RenderSettings.sun = sun;
            RenderSettings.skybox = sky = Look.Make("Sky");
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.None;   // keep the flat colours as painted
            var bloom = profile.Add<Bloom>(true); bloom.threshold.value = 1.05f; bloom.intensity.value = .55f; bloom.scatter.value = .6f;
            var grade = profile.Add<ColorAdjustments>(true); grade.contrast.value = 6; grade.saturation.value = 8; grade.postExposure.value = 0; grade.hueShift.value = 0; grade.colorFilter.value = Color.white;
            fringe = profile.Add<ChromaticAberration>(true); fringe.intensity.value = 0;
            var vig = profile.Add<Vignette>(true); vig.intensity.value = 0;
            var blur = profile.Add<MotionBlur>(true); blur.intensity.value = 0;
            var dof = profile.Add<DepthOfField>(true); dof.mode.value = DepthOfFieldMode.Off;
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100;
            volume.sharedProfile = profile;
            Apply(to);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            Destroy(profile);
            Destroy(sky);
        }

        public void Set(Mood mood, float seconds)
        {
            from = Mood.Blend(from, to, Mathf.SmoothStep(0, 1, fade));
            to = mood; fade = seconds <= 0 ? 1 : 0; fadeTime = Mathf.Max(.01f, seconds);
            Apply(Mood.Blend(from, to, fade));
        }

        public void Kick(float amount) => fringeKick = Mathf.Max(fringeKick, amount);

        void Update()
        {
            fringeKick = Mathf.MoveTowards(fringeKick, 0, Time.unscaledDeltaTime * 2.5f);
            fringe.intensity.value = fringeKick;
            if (fade >= 1) return;
            fade = Mathf.Min(1, fade + Time.deltaTime / fadeTime);
            Apply(Mood.Blend(from, to, Mathf.SmoothStep(0, 1, fade)));
        }

        void Apply(in Mood m)
        {
            sun.transform.rotation = Quaternion.Euler(m.SunHeight, m.SunYaw + 180f, 0);
            // Shadows come from a bit higher than the painted sun, or everything would be a silhouette.
            var painted = Quaternion.Euler(m.SunHeight, m.SunYaw + 180f, 0) * Vector3.back;
            sun.transform.rotation = Quaternion.Euler(Mathf.Max(m.SunHeight + 17f, 38f), m.SunYaw + 180f + 24f, 0);
            Set("_SwampShade", m.Shade); Set("_SwampMid", m.Mid); Set("_SwampLit", m.Lit); Set("_SwampSky", m.Sky);
            Set("_SwampFogNear", m.FogNear); Set("_SwampFogFar", m.FogFar);
            Set("_SwampSkyMid", m.SkyMid); Set("_SwampSkyTop", m.SkyTop); Set("_SwampSunColor", m.Sun);
            Shader.SetGlobalVector("_SwampFogRange", new Vector4(m.FogStart, m.FogEnd, 11, 1.1f));
            Shader.SetGlobalVector("_SwampSunDir", new Vector4(painted.x, painted.y, painted.z, m.SunSize));
            Shader.SetGlobalVector("_SwampSkyDetail", new Vector4(m.Stars, m.Clouds, m.Trees, 0));
        }

        static void Set(string name, Color c)
        {
            var l = new Vector4(Mathf.GammaToLinearSpace(Mathf.Min(1, c.r)), Mathf.GammaToLinearSpace(Mathf.Min(1, c.g)), Mathf.GammaToLinearSpace(Mathf.Min(1, c.b)), 1);
            Shader.SetGlobalVector(name, l * Mathf.Max(1, c.maxColorComponent));
        }
    }
}
