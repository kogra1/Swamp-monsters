using UnityEngine;

namespace SwampMonsters
{
    /// <summary>The handful of materials the whole game shares. Colour lives in the vertices.</summary>
    public static class Look
    {
        static Material toon, leaves, held, flat, overlay;
        public static Material Toon => toon ? toon : toon = Make("Toon");

        /// <summary>Unlit colour with transparency, for effects.</summary>
        public static Material Flat => flat ? flat : flat = Make("Flat");

        /// <summary>The same, but seen through everything.</summary>
        public static Material Overlay
        {
            get
            {
                if (overlay) return overlay;
                overlay = Make("Flat");
                overlay.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
                return overlay;
            }
        }

        /// <summary>Toon, drawn in front of the world, for what the player is holding.</summary>
        public static Material Held
        {
            get
            {
                if (held) return held;
                held = Make("Toon");
                held.SetFloat("_ViewModel", 1);
                return held;
            }
        }

        /// <summary>Toon, but two-sided and moved by the wind.</summary>
        public static Material Leaves
        {
            get
            {
                if (leaves) return leaves;
                leaves = Make("Toon");
                leaves.SetFloat("_Cull", 0);
                leaves.SetFloat("_Sway", 1);
                return leaves;
            }
        }

        public static Material Make(string shader)
        {
            var s = Resources.Load<Shader>("Shaders/" + shader);
            if (!s) { Debug.LogError("Missing shader " + shader); s = Shader.Find("Universal Render Pipeline/Unlit"); }
            return new Material(s) { name = shader, hideFlags = HideFlags.DontSave };
        }
    }
}
