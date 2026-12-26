using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace AnimatedEntities
{
    // With IsoRimZ: entities shoot (or leap) at enemies on other floors. IsoRimZ already carries such an attack from one floor to
    // another, but it only picks targets there for who holds a gun, and theirs are abilities. So when one finds nobody on its own
    // floor, it is offered somebody on another whom its ability can reach. Nothing of this is saved. (The nociosphere, which
    // fights its own way: NociosphereFloors. Who has to walk there: FloorChase.)
    internal static class Floors
    {
        // Whose attack this is for, and the ability it attacks with.
        private static readonly Dictionary<string, string> attacks = new Dictionary<string, string>
        {
            { "Fingerspike", "SpikeLaunch_Fingerspike" },
            { "Toughspike", "SpikeLaunch_Toughspike" },
            { "Trispike", "SpikeLaunch_Toughspike" },
            { "Gorehulk", "SpineLaunch_Gorehulk" },
            { Leaper, "ConsumeLeap_Devourer" }
        };
        private const string Leaper = "Devourer";
        private const int Wait = 45;            // ticks before it looks again after finding nobody
        private const int MaxTries = 12;        // enemies tried each time, the nearest first

        private static readonly Dictionary<int, int> next = new Dictionary<int, int>();
        private static readonly List<KeyValuePair<float, Thing>> near = new List<KeyValuePair<float, Thing>>();
        private static Func<JobGiver_AIFightEnemy, Pawn, Thing, bool> extra;

        internal static void Install()
        {
            try
            {
                if (!Look())
                {
                    return;
                }
                extra = AccessTools.MethodDelegate<Func<JobGiver_AIFightEnemy, Pawn, Thing, bool>>(AccessTools.Method(typeof(JobGiver_AIFightEnemy), "ExtraTargetValidator"));
                new Harmony("animatedentities.isorim.floors").Patch(AccessTools.Method(typeof(JobGiver_AIFightEnemy), "FindAttackTarget"), postfix: new HarmonyMethod(typeof(Floors), nameof(Postfix)));
                Found = true;
                NociosphereFloors.Install();
                FloorChase.Install();
            }
            catch (Exception e)
            {
                Found = false;
                Log.Warning("[Animated Entities] Entities keep to their own floor; this IsoRimZ is not as expected: " + e.Message);
            }
        }

        private static void Postfix(JobGiver_AIFightEnemy __instance, Pawn pawn, ref Thing __result)
        {
            if (__result != null)
            {
                return;
            }
            try
            {
                __result = On(pawn) ? Find(__instance, pawn) : null;
                if (__result == null)
                {
                    __result = FloorChase.For(__instance, pawn, extra);
                }
            }
            catch (Exception e)
            {
                Found = false;
                Log.Warning("[Animated Entities] Looking for enemies on other floors failed; entities keep to their own floor from now on: " + e);
            }
        }

        private static Thing Find(JobGiver_AIFightEnemy giver, Pawn pawn)
        {
            Ability ability = AbilityOf(pawn);
            // (from this very cell, or the game would send it to fight hand to hand with somebody it can't walk to)
            if (ability == null || !ability.CanCast || !pawn.Position.WalkableBy(pawn.Map, pawn) || !pawn.Map.pawnDestinationReservationManager.CanReserve(pawn.Position, pawn, pawn.Drafted))
            {
                return null;
            }
            int now = Verse.Find.TickManager.TicksGame, id = pawn.thingIDNumber;
            if (next.TryGetValue(id, out int until) && now < until && until - now <= Wait)
            {
                return null;
            }
            if (next.Count > 500)
            {
                next.Clear();
            }
            Verb verb = ability.verb;
            Map map = pawn.Map;
            float reach = verb.EffectiveRange + floors;
            Lord lord = pawn.GetLord();
            near.Clear();
            List<IAttackTarget> all = map.attackTargetsCache.GetPotentialTargetsFor(pawn);
            for (int i = 0; i < all.Count; i++)
            {
                Thing t = all[i].Thing;
                if (t == null || t == pawn || !t.Spawned || t.Map != map || !(t is Pawn) || !apart(pawn.Position, t.Position, map))
                {
                    continue;
                }
                float far = distance(pawn.Position, t.Position, map);
                if (far > reach || !pawn.HostileTo(t) || all[i].ThreatDisabled(pawn) || !AttackTargetFinder.IsAutoTargetable(all[i]) || lord != null && !lord.LordJob.ValidateAttackTarget(pawn, t))
                {
                    continue;
                }
                near.Add(new KeyValuePair<float, Thing>(far, t));
            }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            Thing found = null;
            for (int i = 0; i < near.Count && i < MaxTries && found == null; i++)
            {
                Thing t = near[i].Value;
                if (extra(giver, pawn, t) && ability.AICanTargetNow(t) && verb.CanHitTarget(t))
                {
                    found = t;
                }
            }
            near.Clear();
            if (found == null)
            {
                next[id] = now + Wait;
            }
            return found;
        }

        private const float floors = 14f;       // (shooting down reaches a cell further for each floor)

        private static Ability AbilityOf(Pawn pawn)
        {
            string attack;
            if (!attacks.TryGetValue(pawn.def.defName, out attack))
            {
                return null;
            }
            List<Ability> all = pawn.abilities != null ? pawn.abilities.AllAbilitiesForReading : null;
            for (int i = 0; all != null && i < all.Count; i++)
            {
                if (all[i].def.defName == attack)
                {
                    return all[i];
                }
            }
            return null;
        }

        // ---- IsoRimZ (ProjectZ.Api, looked up by name so that the mod also works without it). Its floors lie on one map, each
        // a block of rows; its rules for range, sight and the flight of a shot between them are asked, never copied.
        internal static bool Found;
        internal static Func<Map, bool> hasFloors;
        internal static Func<IntVec3, IntVec3, Map, bool> apart;
        internal static Func<IntVec3, Map, int> floorOf;
        internal static Func<IntVec3, Map, IntVec3> groundOf;
        internal static Func<IntVec3, int, Map, IntVec3> onFloor;
        internal static Func<IntVec3, IntVec3, Map, float> distance;
        internal static Func<IntVec3, int, Map, bool> built;

        private static T Get<T>(Type api, string name, params Type[] args) where T : Delegate
        {
            MethodInfo m = AccessTools.Method(api, name, args);
            if (m == null)
            {
                throw new MissingMethodException("ProjectZ.Api." + name);
            }
            return (T)Delegate.CreateDelegate(typeof(T), m);
        }

        private static bool Look()
        {
            Type api = AccessTools.TypeByName("ProjectZ.Api");
            if (api == null)
            {
                return false;
            }
            Type cell = typeof(IntVec3), map = typeof(Map), number = typeof(int);
            hasFloors = Get<Func<Map, bool>>(api, "HasFloors", map);
            apart = Get<Func<IntVec3, IntVec3, Map, bool>>(api, "OnDifferentFloors", cell, cell, map);
            floorOf = Get<Func<IntVec3, Map, int>>(api, "FloorOf", cell, map);
            groundOf = Get<Func<IntVec3, Map, IntVec3>>(api, "GroundCellOf", cell, map);
            onFloor = Get<Func<IntVec3, int, Map, IntVec3>>(api, "CellOnFloor", cell, number, map);
            distance = Get<Func<IntVec3, IntVec3, Map, float>>(api, "Distance3D", cell, cell, map);
            built = Get<Func<IntVec3, int, Map, bool>>(api, "HasFloorAt", cell, number, map);
            return true;
        }

        // Whether this one may look for enemies on other floors now.
        private static bool On(Pawn pawn)
        {
            return Found && EntitiesMod.Settings.floorCombat && pawn != null && pawn.Spawned && attacks.ContainsKey(pawn.def.defName)
                && (EntitiesMod.Settings.floorLeap || pawn.def.defName != Leaper) && hasFloors(pawn.Map);
        }

        // Which way a target is, over the ground, whatever floor it is on.
        internal static Vector3 Toward(Pawn pawn, LocalTargetInfo target)
        {
            Vector3 to = target.CenterVector3 - pawn.Position.ToVector3Shifted();
            if (Found && pawn.Spawned && target.Cell.InBounds(pawn.Map) && apart(pawn.Position, target.Cell, pawn.Map))
            {
                IntVec3 here = onFloor(groundOf(target.Cell, pawn.Map), floorOf(pawn.Position, pawn.Map), pawn.Map);
                if (here.IsValid)
                {
                    to += (here - target.Cell).ToVector3();
                }
            }
            return to;
        }
    }
}
