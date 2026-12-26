using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace AnimatedEntities
{
    // The last blow each entity that goes limp (Doll) was dealt: which way it came and how hard. Only watched, for the drawing.
    internal static class Blows
    {
        internal struct Blow
        {
            public int tick;
            public Vector3 way;         // level, over the map; zero: nobody knows
            public float speed, up;     // cells a second
            public bool blast;
        }

        private static readonly HashSet<string> dolls = new HashSet<string> { "Sightstealer", "Revenant", "Toughspike", "Gorehulk", "Noctol" };
        private static readonly Dictionary<int, Blow> last = new Dictionary<int, Blow>();
        private static bool failed;

        internal static void Install()
        {
            try
            {
                new Harmony("animatedentities.isorim.blows").Patch(AccessTools.Method(typeof(Pawn), nameof(Pawn.PreApplyDamage)), postfix: new HarmonyMethod(typeof(Blows), nameof(Postfix)));
            }
            catch (Exception e)
            {
                Log.Warning("[Animated Entities] Bodies fall without being pushed by the blow; this game is not as expected: " + e.Message);
            }
        }

        internal static bool Last(Pawn pawn, out Blow blow)
        {
            return last.TryGetValue(pawn.thingIDNumber, out blow);
        }

        private static void Postfix(Pawn __instance, ref DamageInfo __0)
        {
            if (failed || !dolls.Contains(__instance.def.defName) || __0.Amount <= 0f || !__0.Def.harmsHealth)
            {
                return;
            }
            try
            {
                Note(__instance, __0);
            }
            catch (Exception e)
            {
                failed = true;
                Log.Warning("[Animated Entities] Watching for blows failed; bodies fall without being pushed from now on: " + e);
            }
        }

        private static void Note(Pawn pawn, DamageInfo hit)
        {
            if (last.Count > 400)
            {
                last.Clear();
            }
            int now = Find.TickManager.TicksGame;
            Blow b = new Blow { tick = now, blast = hit.Def.isExplosive };
            Thing by = hit.Instigator;
            if (hit.Angle >= 0f)
            {
                b.way = Quaternion.AngleAxis(hit.Angle, Vector3.up) * Vector3.forward;
            }
            else if (by != null && by.Spawned && pawn.Spawned && by.Map == pawn.Map && by.Position != pawn.Position)
            {
                b.way = (pawn.Position - by.Position).ToVector3().normalized;
            }
            b.speed = b.blast ? Mathf.Clamp(1.4f + hit.Amount * 0.02f, 1.6f, 2.6f) : Mathf.Clamp(0.9f + hit.Amount * 0.07f, 1f, 3f);
            b.up = b.blast ? Mathf.Clamp(2f + hit.Amount * 0.03f, 2.4f, 3.8f) : 0.35f;
            Blow old;
            if (last.TryGetValue(pawn.thingIDNumber, out old) && old.tick == now && old.speed + old.up > b.speed + b.up)
            {
                return;         // several at once (a blast, pellets): the hardest counts
            }
            last[pawn.thingIDNumber] = b;
        }
    }
}
