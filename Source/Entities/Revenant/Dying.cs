using System;
using System.Collections.Generic;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimatedEntities.Revenant
{
    // A revenant leaves no corpse: the game puts a DyingRevenant in its place, which shows a flat picture dissolving, and then its spine.
    // In the 3D view its own body stays instead, falls, and melts off the spine; the spine then drags itself to where the game puts it.
    internal static class Dying
    {
        internal sealed class One
        {
            public Pawn pawn;
            public DyingRevenant thing;
            public Map map;
            public Vector3 loc;         // where it stood
            public int from, until;     // ticks
            public Vector3 lies;        // where its body is by now
            public float yaw;           // the way its spine will lie

            // How far gone its flesh is, 0 .. 1: it lies there for a moment first.
            public float Done
            {
                get { return Mathf.Clamp01(((float)(Find.TickManager.TicksGame - from) / Mathf.Max(1, until - from) - 0.30f) / 0.68f); }
            }
        }

        private static readonly List<One> all = new List<One>();
        private static readonly Dictionary<long, float> yaws = new Dictionary<long, float>();      // of the spines left this game, by place
        private const float Units = 3f;     // cells to a unit of the spine's model
        private static ModelHandle spine;
        private static readonly List<FigureMeshPart> parts = new List<FigureMeshPart>();
        private static bool failed;

        internal static void Install()
        {
            try
            {
                Harmony harmony = new Harmony("animatedentities.isorim.revenant");
                harmony.Patch(AccessTools.Method(typeof(DyingRevenant), nameof(DyingRevenant.InitWith)), prefix: new HarmonyMethod(typeof(Dying), nameof(Begins)));
                harmony.Patch(AccessTools.Method(typeof(FleckManager), nameof(FleckManager.CreateFleck)), prefix: new HarmonyMethod(typeof(Dying), nameof(Fleck)) { priority = Priority.First });
                harmony.Patch(AccessTools.Method(typeof(MapComponentUtility), nameof(MapComponentUtility.MapComponentUpdate)), postfix: new HarmonyMethod(typeof(Dying), nameof(Draw)));
            }
            catch (Exception e)
            {
                failed = true;
                Log.Warning("[Animated Entities] A dying revenant keeps the game's own look; this game is not as expected: " + e.Message);
            }
            spine = Api.LoadModel(EntitiesMod.Pack, "Models/Items/revenant_spine.obj");
            if (spine != null)
            {
                Api.AddGroundModelRule(Lying);
            }
        }

        // The one this pawn is dying as; null: it isn't.
        internal static One Of(Pawn pawn)
        {
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].pawn == pawn)
                {
                    return all[i];
                }
            }
            return null;
        }

        private static bool Shows
        {
            get { return !failed && Figure.Look != null && Figure.Look.shown && Api.ViewReady && Api.ModelsOn; }
        }

        private static void Begins(DyingRevenant __instance, Pawn __0)
        {
            if (failed || __0 == null || !__instance.Spawned || !Entities.Drawn(__0))
            {
                return;
            }
            try
            {
                Vector3 cell = __instance.Position.ToVector3Shifted(), loc = cell;
                if (__0.Drawer != null && __0.Drawer.tweener != null)
                {
                    Vector3 last = __0.Drawer.tweener.TweenedPos;       // it may have been between two cells
                    last.y = cell.y;
                    loc = (last - cell).sqrMagnitude < 1.2f ? last : cell;
                }
                int now = Find.TickManager.TicksGame;
                all.RemoveAll(o => o.thing == null || o.thing.Destroyed || o.map == null || !Find.Maps.Contains(o.map));
                all.Add(new One { pawn = __0, thing = __instance, map = __instance.Map, loc = loc, lies = loc, from = now, until = now + Mathf.Max(60, EffecterDefOf.RevenantDeath.maintainTicks), yaw = Doll.Random(31, __0.thingIDNumber ^ now) * 360f });
            }
            catch (Exception e)
            {
                Fails(e);
            }
        }

        // The flat body and what drips from it are left out; the pool under it goes where the body lies.
        private static bool Fleck(ref FleckCreationData __0)
        {
            if (all.Count == 0 || __0.def == null || !__0.def.defName.StartsWith("RevenantDeath") || !Shows)
            {
                return true;
            }
            for (int i = 0; i < all.Count; i++)
            {
                One o = all[i];
                Vector3 to = __0.spawnPosition - o.thing.TrueCenter();
                if (o.thing.Destroyed || to.x * to.x + to.z * to.z > 4f)
                {
                    continue;
                }
                if (__0.def.defName != "RevenantDeathPuddle")
                {
                    return false;
                }
                __0.spawnPosition.x = o.lies.x;
                __0.spawnPosition.z = o.lies.z;
            }
            return true;
        }

        private static void Draw(Map __0)
        {
            if (all.Count == 0 || __0 != Find.CurrentMap || !Shows)
            {
                return;
            }
            try
            {
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    One o = all[i];
                    if (o.thing.Destroyed || !Find.Maps.Contains(o.map))
                    {
                        all.RemoveAt(i);
                    }
                    else if (o.map == __0)
                    {
                        Entities.Draw(o.pawn, o.loc, 0f, null);
                    }
                }
            }
            catch (Exception e)
            {
                Fails(e);
            }
        }

        private static void Fails(Exception e)
        {
            failed = true;
            all.Clear();
            Log.Warning("[Animated Entities] Drawing a dying revenant failed; these keep the game's own look from now on: " + e);
        }

        // ---- the spine

        // Its spine as the flesh runs off it. low, high: the ends of its trunk, on the map. Gives how far it has dragged itself.
        internal static Vector3 Spine(One o, Vector3 low, Vector3 high, float floor)
        {
            float done = o.Done, size = Figure.Look.size;
            Vector3 middle = (low + high) * 0.5f, along = high - low, home = o.thing.Position.ToVector3Shifted();
            middle.y = home.y = along.y = 0f;
            float crawl = Mathf.SmoothStep(0f, 1f, (done - 0.62f) / 0.36f), jerks = crawl + 0.035f * Mathf.Sin(crawl * 6f * Mathf.PI);
            Vector3 went = (home - middle) * jerks;
            o.lies = middle + went;
            yaws[Key(o.map, o.thing.Position)] = o.yaw;
            if (spine == null || done <= 0.08f)
            {
                return went;
            }
            float yaw = along.sqrMagnitude > 1e-4f ? Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg : 0f;
            yaw = Mathf.LerpAngle(yaw, o.yaw, crawl) + 13f * Mathf.Sin(crawl * 5f * Mathf.PI) * (1f - crawl);
            // Small enough at first to be inside it.
            float grown = Mathf.SmoothStep(0f, 1f, (done - 0.08f) / 0.42f), wide = size * Mathf.Lerp(0.45f, 1f, grown), high1 = size * Mathf.Lerp(0.35f, 1f, grown);
            high1 *= 1f + 0.12f * Mathf.Abs(Mathf.Sin(crawl * 5f * Mathf.PI)) * (1f - crawl);
Matrix4x4 place = Matrix4x4.TRS(new Vector3(o.lies.x, floor, o.lies.z), Quaternion.AngleAxis(yaw, Vector3.up), new Vector3(wide, high1, size * Mathf.Lerp(0.72f, 1f, grown)) * Units);
            Api.ModelParts(spine, Color.white, null, parts);
            for (int i = 0; i < parts.Count; i++)
            {
                if (!parts[i].Outline)
                {
                    Api.SubmitFigureMesh(parts[i].Mesh, parts[i].Material, place, null, FigureMeshFlags.LightPass | FigureMeshFlags.NoCull, 0, 0f);
                }
            }
            return went;
        }

        private static long Key(Map map, IntVec3 cell)
        {
            return ((long)map.uniqueID << 40) ^ ((long)cell.x << 20) ^ cell.z;
        }

        // The spine as an item: it lies as it came to lie, or, once moved, always the same way in a place.
        private static GroundModel? Lying(GroundModelContext c)
        {
            if (c.Thing == null || c.Thing.def.defName != "RevenantSpine" || !Figure.Look.shown)
            {
                return null;
            }
            float yaw;
            if (c.Thing.MapHeld == null || !yaws.TryGetValue(Key(c.Thing.MapHeld, c.Thing.PositionHeld), out yaw))
            {
                yaw = Doll.Random(32, c.Thing.thingIDNumber) * 360f;
            }
            return new GroundModel { Model = spine, Scale = Figure.Look.size * Units, Yaw = yaw, Tint = Color.white };
        }
    }
}
