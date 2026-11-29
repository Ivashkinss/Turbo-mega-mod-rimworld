using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public sealed class FactionRansomOverride : IExposable
    {
        public Faction faction;
        public int chance = 50;

        public FactionRansomOverride() { }

        public FactionRansomOverride(Faction faction, int chance)
        {
            this.faction = faction;
            this.chance = Mathf.Clamp(chance, 0, 100);
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref faction, "faction");
            Scribe_Values.Look(ref chance, "chance", 50);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                chance = Mathf.Clamp(chance, 0, 100);
            }
        }
    }
}
