using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AnimatedEntities
{
    // With IsoRimZ: shoots at and skips to people on other floors. The game measures flat over the map, where another floor lies
    // far away, so it never found anybody there (and with nobody left on its own floor it only hopped toward the map's edge).
    // On its own floor all stays the game's. Nothing of this is saved.
    internal static class NociosphereFloors
    {
        private const float Sight = 24.9f;                      // NociosphereUtility.NociosphereLOS
        private const float Near = 6f, Far = 19.9f, Hop = 14f;  // JobGiver_NociosphereSkip: MinJumpDist, MaxJumpDist, RandomJumpRadius
        private const int Clear = 3;                            // and PawnClearDistanceTiles
        private const int Down = 14;                            // (shooting down reaches a cell further for each floor)

        private static readonly List<Thing> seen = new List<Thing>();
        private static readonly List<IntVec3> spots = new List<IntVec3>();

        internal static void Install()
        {
            try
            {
                Harmony harmony = new Harmony("animatedentities.isorim.nociosphere");
                harmony.Patch(AccessTools.Method(typeof(NociosphereUtility), "FindTarget"), postfix: new HarmonyMethod(typeof(NociosphereFloors), nameof(Target)));
                harmony.Patch(AccessTools.Method(typeof(JobGiver_NociosphereSkip), "TryGiveJob"), prefix: new HarmonyMethod(typeof(NociosphereFloors), nameof(Skip)));
                found = true;
            }
            catch (Exception e)
            {
                found = false;
                Log.Warning("[Animated Entities] The nociosphere keeps to its own floor; this IsoRimZ is not as expected: " + e.Message);
            }
        }

        private static void Fail(Exception e)
        {
            found = false;
            Log.Warning("[Animated Entities] The nociosphere could not attack other floors; it keeps to its own floor from now on: " + e);
        }

        // ---- shooting

        private static void Target(ref Thing __result, object[] __args)
        {
            Pawn pawn = __args.Length > 0 ? __args[0] as Pawn : null;
            // Somebody on its own floor comes first; a wall or a plant there does not.
            if (__result is Pawn || !On(pawn))
            {
                return;
            }
            try
            {
                Map map = pawn.Map;
                seen.Clear();
                IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < all.Count; i++)
                {
                    Pawn p = all[i];
                    if (p == pawn || p.DeadOrDowned || p.def == pawn.def || !apart(pawn.Position, p.Position, map) || distance(pawn.Position, p.Position, map) > Sight + Down)
                    {
                        continue;
                    }
                    if (CanHit(pawn, p))
                    {
                        seen.Add(p);
                    }
                }
                if (seen.Count > 0)
                {
                    __result = seen.RandomElement();
                }
                seen.Clear();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        // With one of the attacks the game lets it choose from.
        private static bool CanHit(Pawn pawn, Pawn target)
        {
            CompNociosphere comp = pawn.TryGetComp<CompNociosphere>();
            if (comp == null || pawn.abilities == null)
            {
                return false;
            }
            foreach (CompProperties_Nociosphere.AttackDetails attack in comp.Props.attacks)
            {
                Ability a = pawn.abilities.GetAbility(attack.ability);
                if (a != null && a.CanCast && a.verb.CanHitTarget(target))
                {
                    return true;
                }
            }
            return false;
        }

        // ---- skipping

        private static bool Skip(Pawn pawn, ref Job __result)
        {
            if (!On(pawn) || !EntitiesMod.Settings.floorTeleport)
            {
                return true;
            }
            try
            {
                Ability skip = pawn.abilities != null ? pawn.abilities.GetAbility(AbilityDefOf.EntitySkip) : null;
                if (skip == null || !skip.CanCast || pawn.CurJob != null && pawn.CurJob.def == skip.def.jobDef)
                {
                    return true;        // (the game gives nothing then either)
                }
                if (!Where(pawn, out IntVec3 to))
                {
                    return true;
                }
                __result = skip.GetJob(pawn, to);
                return false;
            }
            catch (Exception e)
            {
                Fail(e);
                return true;
            }
        }

        // Only while the game would look past its own floor: nobody there to skip to, and somebody on another.
        private static bool Where(Pawn pawn, out IntVec3 to)
        {
            to = IntVec3.Invalid;
            Map map = pawn.Map;
            IntVec3 at = pawn.Position;
            Pawn prey = null;
            float least = float.MaxValue;
            bool beside = false;
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                // (whom the game skips to: JobGiver_NociosphereSkip.GetIdealTarget)
                if (p == pawn || p.DeadOrDowned || !pawn.HostileTo(p) || p.Faction == null && p.RaceProps.intelligence < Intelligence.ToolUser)
                {
                    continue;
                }
                if (!apart(at, p.Position, map))
                {
                    if (!at.InHorDistOf(p.Position, Near))
                    {
                        return false;
                    }
                    beside = true;
                    continue;
                }
                float d = floorOf(p.Position, map) < 0 ? float.MaxValue : distance(at, p.Position, map);
                if (d < least)
                {
                    least = d;
                    prey = p;
                }
            }
            if (prey == null)
            {
                return false;
            }
            if (beside)
            {
                return Spot(pawn, at, floorOf(at, map), 0f, Hop, out to);      // busy with who is right beside it: the game's own hop
            }
            IntVec3 under = onFloor(groundOf(prey.Position, map), floorOf(at, map), map);
            if (under.IsValid && !at.InHorDistOf(under, Far))
            {
                // Still far off: closer first, over its own floor.
                Vector3 way = (under - at).ToVector3();
                IntVec3 step = at + (way.normalized * (Far * 0.7f)).ToIntVec3();
                if (Spot(pawn, step, floorOf(at, map), 0f, 7f, out to) && (under - to).LengthHorizontalSquared < (under - at).LengthHorizontalSquared)
                {
                    return true;
                }
            }
            return Spot(pawn, prey.Position, floorOf(prey.Position, map), 4f, 13f, out to) || Spot(pawn, prey.Position, floorOf(prey.Position, map), 3f, 25f, out to)
                || Spot(pawn, at, floorOf(at, map), 0f, Hop, out to);
        }

        // A place it fits, on that floor, between so near and so far from a cell.
        private static bool Spot(Pawn pawn, IntVec3 about, int floor, float from, float upTo, out IntVec3 found)
        {
            found = IntVec3.Invalid;
            spots.Clear();
            for (int i = GenRadial.NumCellsInRadius(from); i < GenRadial.NumCellsInRadius(upTo); i++)
            {
                spots.Add(about + GenRadial.RadialPattern[i]);
            }
            spots.Shuffle();
            for (int i = 0; i < spots.Count && !found.IsValid; i++)
            {
                if (spots[i] != pawn.Position && Fits(pawn, spots[i], floor))
                {
                    found = spots[i];
                }
            }
            spots.Clear();
            return found.IsValid;
        }

        private static bool Fits(Pawn pawn, IntVec3 c, int floor)
        {
            Map map = pawn.Map;
            if (!c.InBounds(map, 2) || c.Fogged(map))
            {
                return false;
            }
            foreach (IntVec3 part in GenAdj.OccupiedRect(c, pawn.Rotation, pawn.def.size))
            {
                if (!part.InBounds(map) || floorOf(part, map) != floor || !part.Walkable(map) || floor > 0 && !built(groundOf(part, map), floor, map))
                {
                    return false;
                }
            }
            int n = GenRadial.NumCellsInRadius(Clear);
            for (int i = 0; i < n; i++)
            {
                IntVec3 k = c + GenRadial.RadialPattern[i];
                if (k.InBounds(map) && floorOf(k, map) == floor && k.GetFirstPawn(map) != null)
                {
                    return false;
                }
            }
            return true;
        }

        // ---- IsoRimZ's rules (Floors)
        private static bool found;

        private static bool apart(IntVec3 a, IntVec3 b, Map map) => Floors.apart(a, b, map);
        private static float distance(IntVec3 a, IntVec3 b, Map map) => Floors.distance(a, b, map);
        private static int floorOf(IntVec3 c, Map map) => Floors.floorOf(c, map);
        private static IntVec3 groundOf(IntVec3 c, Map map) => Floors.groundOf(c, map);
        private static IntVec3 onFloor(IntVec3 c, int floor, Map map) => Floors.onFloor(c, floor, map);
        private static bool built(IntVec3 c, int floor, Map map) => Floors.built(c, floor, map);

        private static bool On(Pawn pawn)
        {
            return found && Floors.Found && EntitiesMod.Settings.floorCombat && pawn != null && pawn.Spawned && pawn.def.defName == "Nociosphere" && Floors.hasFloors(pawn.Map);
        }
    }
}
