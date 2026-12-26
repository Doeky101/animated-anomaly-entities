using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using UnityEngine;
using Verse;

namespace AnimatedEntities
{
    // Every kind of entity this mod draws, and who draws it.
    internal static class Entities
    {
        internal delegate bool Drawer(Pawn pawn, Vector3 loc, float flash, FigureDrawContext ctx);

        internal sealed class Kind
        {
            public readonly string defName;
            public readonly Action<string, EntityLook> start;
            public readonly Func<Drawer> drawer;        // (a method that names IsoRim's types is only touched once IsoRim is known to be there)
            public Drawer draw;                         // null: not to be drawn (any more)
            public EntityLook look;

            public Kind(string defName, Action<string, EntityLook> start, Func<Drawer> drawer)
            {
                this.defName = defName;
                this.start = start;
                this.drawer = drawer;
            }

            public string Label
            {
                get
                {
                    ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                    return def != null ? def.LabelCap.Resolve() : GenText.SplitCamelCase(defName);
                }
            }
        }

        // In the order the settings list them.
        internal static readonly Kind[] Kinds =
        {
            new Kind("Fingerspike", (folder, look) => { Fingerspike.SpikeFigure.Look = look; Fingerspike.SpikeFigure.Start(folder); }, () => Fingerspike.SpikeFigure.Draw),
            new Kind("Toughspike", (folder, look) => { Toughspike.Figure.Look = look; Toughspike.Figure.Start(folder); }, () => Toughspike.Figure.Draw),
            new Kind("Trispike", (folder, look) => { Trispike.Figure.Look = look; Trispike.Figure.Start(folder); }, () => Trispike.Figure.Draw),
            new Kind("Bulbfreak", (folder, look) => { Bulbfreak.Figure.Look = look; Bulbfreak.Figure.Start(folder); }, () => Bulbfreak.Figure.Draw),
            new Kind("Dreadmeld", (folder, look) => { Dreadmeld.Figure.Look = look; Dreadmeld.Figure.Start(folder); }, () => Dreadmeld.Figure.Draw),
            new Kind("FleshmassNucleus", (folder, look) => { FleshmassNucleus.Figure.Look = look; FleshmassNucleus.Figure.Start(folder); }, () => FleshmassNucleus.Figure.Draw),
            new Kind("Gorehulk", (folder, look) => { Gorehulk.HulkFigure.Look = look; Gorehulk.HulkFigure.Start(folder); }, () => Gorehulk.HulkFigure.Draw),
            new Kind("Sightstealer", (folder, look) => { Sightstealer.Figure.Look = look; Sightstealer.Figure.Start(folder); }, () => Sightstealer.Figure.Draw),
            new Kind("Noctol", (folder, look) => { Noctol.Figure.Look = look; Noctol.Figure.Start(folder); }, () => Noctol.Figure.Draw),
            new Kind("Chimera", (folder, look) => { Chimera.Figure.Look = look; Chimera.Figure.Start(folder); }, () => Chimera.Figure.Draw),
            new Kind("Devourer", (folder, look) => { Devourer.Figure.Look = look; Devourer.Figure.Start(folder); }, () => Devourer.Figure.Draw),
            new Kind("Metalhorror", (folder, look) => { Metalhorror.Figure.Look = look; Metalhorror.Figure.Start(folder); }, () => Metalhorror.Figure.Draw),
            new Kind("Revenant", (folder, look) => { Revenant.Figure.Look = look; Revenant.Figure.Start(folder); }, () => Revenant.Figure.Draw),
            new Kind("Nociosphere", (folder, look) => { Nociosphere.Figure.Look = look; Nociosphere.Figure.Start(folder); }, () => Nociosphere.Figure.Draw),
        };

        private static readonly Dictionary<ThingDef, Kind> byDef = new Dictionary<ThingDef, Kind>();

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Register()
        {
            if (Api.Version < 62)
            {
                Log.Warning("[Animated Entities] This needs a newer IsoRim Waylith (its Api 62; this is " + Api.Version + "). The entities keep their usual look.");
                return;
            }
            for (int i = 0; i < Kinds.Length; i++)
            {
                Kind kind = Kinds[i];
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(kind.defName);
                if (def == null)
                {
                    continue;       // no Anomaly
                }
                try
                {
                    kind.look = EntitiesMod.Settings.looks[i];
                    kind.start(Path.Combine(EntitiesMod.Pack.RootDir, "Models", kind.defName), kind.look);
                    kind.draw = kind.drawer();
                    byDef[def] = kind;
                }
                catch (Exception e)
                {
                    Log.Warning("[Animated Entities] The " + kind.defName + "'s model could not be read, so it keeps its usual look: " + e.Message);
                }
            }
            if (byDef.Count == 0)
            {
                return;
            }
            Api.AddFigureDrawer(Draw, FigureKinds.Animals);     // (IsoRim offers entities as animals)
            CarriedHook.Install();
            Blows.Install();
            Revenant.Dying.Install();
        }

        private static bool Draw(FigureDrawContext ctx)
        {
            return Draw(ctx.Pawn, ctx.DrawLoc, ctx.Flash, ctx);
        }

        // True: drawn. If drawing one kind fails, only that kind goes back to IsoRim's model.
        internal static bool Draw(Pawn pawn, Vector3 loc, float flash, FigureDrawContext ctx)
        {
            Kind kind;
            if (pawn == null || !byDef.TryGetValue(pawn.def, out kind) || kind.draw == null || !kind.look.shown)
            {
                return false;
            }
            try
            {
                return kind.draw(pawn, loc, flash, ctx);
            }
            catch (Exception e)
            {
                kind.draw = null;
                Log.Warning("[Animated Entities] Drawing a " + kind.defName + " failed; these keep IsoRim's own look from now on: " + e);
                return false;
            }
        }

        internal static bool Drawn(Pawn pawn)
        {
            Kind kind;
            return byDef.TryGetValue(pawn.def, out kind) && kind.draw != null && kind.look.shown;
        }
    }

    [StaticConstructorOnStartup]
    public static class Startup
    {
        static Startup()
        {
            Floors.Install();
            try
            {
                Entities.Register();
            }
            catch (Exception e)
            {
                Log.Warning("[Animated Entities] IsoRim Waylith was not found or is too old, so the entities keep their usual look: " + e.Message);
            }
        }
    }

    // IsoRim asks no drawer about a figure that is drawn from inside another drawer. So with M3AT, which draws the carrier, a
    // carried entity would get IsoRim's own model back. This answers for it then; everything else goes its usual way.
    internal static class CarriedHook
    {
        internal static void Install()
        {
            try
            {
                MethodInfo offer = AccessTools.Method(AccessTools.TypeByName("IsoRim.FigureDrawers"), "Offer");
                new Harmony("animatedentities.isorim").Patch(offer, prefix: new HarmonyMethod(typeof(CarriedHook), nameof(Prefix)));
            }
            catch (Exception e)
            {
                Log.Warning("[Animated Entities] While carried they keep IsoRim's own look; this IsoRim is not as expected: " + e.Message);
            }
        }

        private static bool Prefix(Pawn pawn, Vector3 drawLoc, bool ___busy, ref bool __result)
        {
            if (!___busy || pawn == null || !Entities.Drawn(pawn) || Carrier(pawn) == null || !Entities.Draw(pawn, drawLoc, 0f, null))
            {
                return true;
            }
            __result = true;
            return false;
        }

        // Who carries it (or its body); null: nobody.
        internal static Pawn Carrier(Pawn pawn)
        {
            Pawn by = pawn.CarriedBy;
            if (by == null && pawn.Dead && pawn.Corpse != null)
            {
                Pawn_CarryTracker hands = pawn.Corpse.ParentHolder as Pawn_CarryTracker;
                by = hands != null ? hands.pawn : null;
            }
            return by;
        }
    }
}
