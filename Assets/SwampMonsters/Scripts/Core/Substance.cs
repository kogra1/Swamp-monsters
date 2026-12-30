using System;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>What a piece is made of, and so how each weapon does against it.</summary>
    [Serializable]
    public sealed class Substance
    {
        public string Name = "flesh";
        /// <summary>kg per cubic metre. Low by real standards, so that monsters fly when hit.</summary>
        public float Density = 200f;
        /// <summary>The sword gets through when (area of the cut) x resistance is within its power. Infinity: it just clangs.</summary>
        public float CutResistance = 1f;
        /// <summary>Multiplier on hammer and impact damage.</summary>
        public float Brittleness = 1f;
        public bool Hard;
        /// <summary>Boils away once it has come off, instead of sinking into the mud.</summary>
        public bool Boils;
        public Color32 Goo = new(255, 90, 110, 255);
        public CutStyle Inside = CutStyle.Default;

        public static Substance Flesh(Color32 goo, Color32 rind, Color32 marrow, float density = 200f, float resistance = 1f) => new()
        {
            Density = density, CutResistance = resistance, Goo = goo,
            Inside = new CutStyle { Rind = rind, Flesh = goo, Marrow = marrow, RindWidth = .15f, MarrowSize = .3f },
        };

        public static Substance Shell(Color32 face, float density = 260f) => new()
        {
            Name = "plate", Density = density, CutResistance = float.PositiveInfinity, Hard = true, Goo = face,
            Inside = new CutStyle { Rind = face, Flesh = Color32.Lerp(face, new Color32(30, 20, 45, 255), .45f), RindWidth = .2f },
        };

        public static readonly Substance Wood = new()
        {
            Name = "wood", Density = 260f, CutResistance = 1.3f, Hard = true, Goo = new Color32(196, 140, 84, 255),
            Inside = new CutStyle { Rind = new Color32(74, 48, 56, 255), Flesh = new Color32(214, 160, 98, 255), Marrow = new Color32(240, 200, 140, 255), RindWidth = .16f, MarrowSize = .45f },
        };
    }
}
