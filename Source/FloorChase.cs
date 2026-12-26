using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace AnimatedEntities
{
    // With IsoRimZ: entities go after people on other floors, up or down the stairs. IsoRimZ finds the way for anybody, but it picks
    // targets on other floors only for who has a ranged attack, and the game looks for somebody to walk to on its own floor alone.
    // So one that finds nobody on its floor is offered the nearest on another that it can walk to. Nothing of this is saved.
    internal static class FloorChase
    {
        private static readonly HashSet<string> walkers = new HashSet<string>
        {
            "Fingerspike", "Toughspike", "Trispike", "Bulbfreak", "Dreadmeld", Shooter, "Sightstealer", "Noctol", "Chimera", "Devourer", "Metalhorror"
        };
        private const string Shooter = "Gorehulk";      // only ever fights from afar: it is walked closer
        private const int Wait = 90;                    // ticks before it looks again after finding nobody
        private const int MaxTries = 8;                 // enemies tried each time, the nearest first
        private const float MetalhorrorSight = 29.9f;   // MetalhorrorUtility.FindTarget
        private const int CrowdSize = 5;                // RevenantUtility.ScanForTarget: it keeps away from so many together
        private const float CrowdRadius = 12f;

        private static readonly Dictionary<int, int> next = new Dictionary<int, int>();
        private static readonly List<KeyValuePair<float, Pawn>> near = new List<KeyValuePair<float, Pawn>>();
        private static readonly List<Pawn> prey = new List<Pawn>();
        private static AccessTools.FieldRef<JobGiver_AIFightEnemy, float> fightRadius;
        private static AccessTools.FieldRef<JobGiver_SightstealerAttack, int> stealerRadius;
        private static bool found;

        internal static void Install()
        {
            try
            {
                fightRadius = AccessTools.FieldRefAccess<JobGiver_AIFightEnemy, float>("targetAcquireRadius");
                stealerRadius = AccessTools.FieldRefAccess<JobGiver_SightstealerAttack, int>("targetAcquireRadius");
                Harmony harmony = new Harmony("animatedentities.isorim.chase");
                harmony.Patch(AccessTools.Method(typeof(JobGiver_SightstealerAttack), "FindPawnTarget"), postfix: new HarmonyMethod(typeof(FloorChase), nameof(Sightstealer)));
                harmony.Patch(AccessTools.Method(typeof(MetalhorrorUtility), "FindTarget"), postfix: new HarmonyMethod(typeof(FloorChase), nameof(Metalhorror)));
                harmony.Patch(AccessTools.Method(typeof(RevenantUtility), "ScanForTarget"), postfix: new HarmonyMethod(typeof(FloorChase), nameof(Revenant)));
                harmony.Patch(AccessTools.Method(typeof(JobGiver_AIAbilityFight), "TryGiveJob"), postfix: new HarmonyMethod(typeof(FloorChase), nameof(Closer)));
                found = true;
            }
            catch (Exception e)
            {
                found = false;
                Log.Warning("[Animated Entities] Entities don't take the stairs after people; this game or IsoRimZ is not as expected: " + e.Message);
            }
        }

        private static void Fail(Exception e)
        {
            found = false;
            Log.Warning("[Animated Entities] Going after people on other floors failed; entities keep to their own floor from now on: " + e);
        }

        private static bool On(Pawn pawn)
        {
            return found && Floors.Found && EntitiesMod.Settings.floorCombat && pawn != null && pawn.Spawned && Floors.hasFloors(pawn.Map);
        }

        // ---- who looks for somebody

        // From JobGiver_AIFightEnemy.FindAttackTarget (Floors), when nobody is on its floor and its ability reaches nobody on another.
        internal static Thing For(JobGiver_AIFightEnemy giver, Pawn pawn, Func<JobGiver_AIFightEnemy, Pawn, Thing, bool> suits)
        {
            // (what fights with an ability alone would be sent to somebody it can't hit)
            if (!On(pawn) || !walkers.Contains(pawn.def.defName) || giver is JobGiver_AIAbilityFight && pawn.def.defName != Shooter)
            {
                return null;
            }
            try
            {
                return Nearest(pawn, fightRadius(giver), t => suits(giver, pawn, t));
            }
            catch (Exception e)
            {
                Fail(e);
                return null;
            }
        }

        private static void Sightstealer(JobGiver_SightstealerAttack __instance, Pawn pawn, ref Pawn __result)
        {
            if (__result != null || !On(pawn))
            {
                return;
            }
            try
            {
                int radius = stealerRadius(__instance);
                __result = Nearest(pawn, radius > 0 ? radius : float.MaxValue, t => t.def.race.intelligence >= Intelligence.ToolUser);
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private static void Metalhorror(object[] __args, ref Thing __result)
        {
            Pawn pawn = __args.Length > 0 ? __args[0] as Pawn : null;
            if (__result != null || !On(pawn))
            {
                return;
            }
            try
            {
                __result = Nearest(pawn, MetalhorrorSight, null);
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        // The revenant takes anybody it can get to, however far, but nobody in company.
        private static void Revenant(object[] __args, ref Pawn __result)
        {
            Pawn pawn = __args.Length > 0 ? __args[0] as Pawn : null;
            if (__result != null || !On(pawn) || Waiting(pawn))
            {
                return;
            }
            try
            {
                bool any = __args.Length > 1 && __args[1] is bool forced && forced;
                Map map = pawn.Map;
                TraverseParms doors = TraverseParms.For(TraverseMode.PassDoors, Danger.Deadly);
                prey.Clear();
                IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < all.Count; i++)
                {
                    Pawn p = all[i];
                    if (Floors.apart(pawn.Position, p.Position, map) && RevenantUtility.ValidTarget(p) && (any || RevenantUtility.NearbyHumanlikePawnCount(p.Position, map, CrowdRadius) < CrowdSize))
                    {
                        prey.Add(p);
                    }
                }
                prey.Shuffle();
                for (int i = 0; i < prey.Count && i < MaxTries && __result == null; i++)
                {
                    if (map.reachability.CanReach(pawn.Position, prey[i], PathEndMode.Touch, doors))
                    {
                        __result = prey[i];
                    }
                }
                prey.Clear();
                if (__result == null)
                {
                    next[pawn.thingIDNumber] = Find.TickManager.TicksGame + Wait;
                }
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        // A shooter with somebody on another floor and no place to hit them from yet: toward them.
        private static void Closer(Pawn pawn, ref Job __result)
        {
            if (__result != null || pawn == null || pawn.def.defName != Shooter || !On(pawn))
            {
                return;
            }
            try
            {
                Thing enemy = pawn.mindState != null ? pawn.mindState.enemyTarget : null;
                if (enemy == null || !enemy.Spawned || enemy.Map != pawn.Map || !Floors.apart(pawn.Position, enemy.Position, pawn.Map) || !pawn.CanReach(enemy, PathEndMode.Touch, Danger.Deadly))
                {
                    return;
                }
                __result = JobMaker.MakeJob(JobDefOf.Goto, enemy);
                __result.expiryInterval = 120;
                __result.checkOverrideOnExpire = true;
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        // ---- whom

        private static bool Waiting(Pawn pawn)
        {
            if (next.Count > 500)
            {
                next.Clear();
            }
            int now = Find.TickManager.TicksGame, until;
            return next.TryGetValue(pawn.thingIDNumber, out until) && now < until && until - now <= Wait;
        }

        private static Pawn Nearest(Pawn pawn, float radius, Predicate<Thing> suits)
        {
            Map map = pawn.Map;
            // Still after somebody on its own floor: it doesn't leave them for one upstairs because they went round a corner.
            Pawn old = pawn.mindState != null ? pawn.mindState.enemyTarget as Pawn : null;
            if (Waiting(pawn) || old != null && old.Spawned && old.Map == map && !old.DeadOrDowned && !Floors.apart(pawn.Position, old.Position, map))
            {
                return null;
            }
            Lord lord = pawn.GetLord();
            near.Clear();
            List<IAttackTarget> all = map.attackTargetsCache.GetPotentialTargetsFor(pawn);
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i].Thing as Pawn;
                if (p == null || p == pawn || !p.Spawned || p.Map != map || !Floors.apart(pawn.Position, p.Position, map))
                {
                    continue;
                }
                float far = Floors.distance(pawn.Position, p.Position, map);
                if (far > radius || !pawn.HostileTo(p) || all[i].ThreatDisabled(pawn) || !AttackTargetFinder.IsAutoTargetable(all[i]) || lord != null && !lord.LordJob.ValidateAttackTarget(pawn, p) || suits != null && !suits(p))
                {
                    continue;
                }
                near.Add(new KeyValuePair<float, Pawn>(far, p));
            }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            Pawn best = null;
            for (int i = 0; i < near.Count && i < MaxTries && best == null; i++)
            {
                if (pawn.CanReach(near[i].Value, PathEndMode.Touch, Danger.Deadly))
                {
                    best = near[i].Value;
                }
            }
            near.Clear();
            if (best == null)
            {
                next[pawn.thingIDNumber] = Find.TickManager.TicksGame + Wait;
            }
            return best;
        }
    }
}
