using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace AnimatedEntities
{
    // What the settings say of one kind of entity.
    public sealed class EntityLook : IExposable
    {
        public bool shown = true;       // off: IsoRim's own model
        public float size = 1f, detail = 1f;

        public void ExposeData()
        {
            Scribe_Values.Look(ref shown, "shown", true);
            Scribe_Values.Look(ref size, "size", 1f);
            Scribe_Values.Look(ref detail, "detail", 1f);
        }
    }

    public sealed class EntitiesSettings : ModSettings
    {
        public bool wounds = true, farModels = true, ragdolls = true;
        // With IsoRimZ. The last two count only while the first is on.
        public bool floorCombat = true, floorTeleport = true, floorLeap = false;

        // By Entities.Kinds; never replaced, as the figures hold on to their own.
        public readonly EntityLook[] looks = new EntityLook[Entities.Kinds.Length];

        public EntitiesSettings()
        {
            for (int i = 0; i < looks.Length; i++)
            {
                looks[i] = new EntityLook();
            }
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref wounds, "wounds", true);
            Scribe_Values.Look(ref farModels, "farModels", true);
            Scribe_Values.Look(ref ragdolls, "ragdolls", true);
            Scribe_Values.Look(ref floorCombat, "floorCombat", true);
            Scribe_Values.Look(ref floorTeleport, "floorTeleport", true);
            Scribe_Values.Look(ref floorLeap, "floorLeap", false);
            for (int i = 0; i < looks.Length; i++)
            {
                if (Scribe.EnterNode(Entities.Kinds[i].defName))
                {
                    try
                    {
                        looks[i].ExposeData();
                    }
                    finally
                    {
                        Scribe.ExitNode();
                    }
                }
            }
        }

        public void Reset()
        {
            wounds = farModels = ragdolls = floorCombat = floorTeleport = true;
            floorLeap = false;
            for (int i = 0; i < looks.Length; i++)
            {
                looks[i].shown = true;
                looks[i].size = looks[i].detail = 1f;
            }
        }
    }

    public sealed class EntitiesMod : Mod
    {
        public static EntitiesSettings Settings;
        public static ModContentPack Pack;

        private const float Row = 30f, Box = 24f, Gap = 14f, ScrollBar = 18f;
        private Vector2 scroll;
        private float height = 900f;

        public EntitiesMod(ModContentPack content) : base(content)
        {
            Pack = content;
            Settings = GetSettings<EntitiesSettings>();
        }

        public override string SettingsCategory()
        {
            return "AnimatedEntities.Title".Translate();
        }

        public override void DoSettingsWindowContents(Rect rect)
        {
            Rect inner = new Rect(0f, 0f, rect.width - ScrollBar, height);
            Widgets.BeginScrollView(rect, ref scroll, inner);
            float y = 0f;
            Buttons(inner.width, ref y);
            Looks(inner.width, ref y);
            y += Gap;
            Tick(inner.width, ref y, 0f, "Wounds", ref Settings.wounds, true);
            Tick(inner.width, ref y, 0f, "FarModels", ref Settings.farModels, true);
            Tick(inner.width, ref y, 0f, "Ragdolls", ref Settings.ragdolls, true);
            y += Gap;
            Floors(inner.width, ref y);
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.EndScrollView();
            height = y;
        }

        private static void Buttons(float width, ref float y)
        {
            const float Wide = 130f;
            if (Widgets.ButtonText(new Rect(0f, y, Wide, Row), "AnimatedEntities.All".Translate()))
            {
                Show(true);
            }
            if (Widgets.ButtonText(new Rect(Wide + 8f, y, Wide, Row), "AnimatedEntities.None".Translate()))
            {
                Show(false);
            }
            if (Widgets.ButtonText(new Rect(width - Wide, y, Wide, Row), "AnimatedEntities.Reset".Translate()))
            {
                Settings.Reset();
            }
            y += Row + 6f;
        }

        private static void Show(bool on)
        {
            for (int i = 0; i < Settings.looks.Length; i++)
            {
                Settings.looks[i].shown = on;
            }
        }

        // One row each: its box (hold the mouse button and go over several to set them alike), and its sliders beside it while it
        // is ticked. The rows keep their height, so that nothing moves under the mouse meanwhile.
        private static void Looks(float width, ref float y)
        {
            float name = Mathf.Min(250f, width * 0.32f), slider = (width - name - 2f * Gap) / 2f;
            float first = name + Gap, second = first + slider + Gap;
            Text.Anchor = TextAnchor.LowerLeft;
            Caption(new Rect(0f, y, name, Row), "Shown");
            Caption(new Rect(first, y, slider, Row), "Size");
            Caption(new Rect(second, y, slider, Row), "Detail");
            Text.Anchor = TextAnchor.UpperLeft;
            y += Row + 2f;
            Widgets.DrawLineHorizontal(0f, y - 1f, width);
            for (int i = 0; i < Settings.looks.Length; i++)
            {
                EntityLook look = Settings.looks[i];
                Rect row = new Rect(0f, y, width, Row);
                if (i % 2 == 1)
                {
                    Widgets.DrawLightHighlight(row);
                }
                Widgets.CheckboxLabeled(new Rect(0f, y, name, Row), Entities.Kinds[i].Label, ref look.shown, placeCheckboxNearText: false, paintable: true);
                if (look.shown)
                {
                    look.size = Slider(new Rect(first, y, slider, Row), look.size, 0.6f, 1.5f, 0.05f);
                    look.detail = Slider(new Rect(second, y, slider, Row), look.detail, 0.4f, 2.5f, 0.1f);
                }
                y += Row;
            }
        }

        private static void Caption(Rect rect, string key)
        {
            Widgets.Label(rect, ("AnimatedEntities." + key).Translate());
            TooltipHandler.TipRegion(rect, ("AnimatedEntities." + key + ".Tip").Translate());
        }

        private static float Slider(Rect rect, float value, float from, float to, float step)
        {
            const float Number = 50f;
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(rect.xMax - Number, rect.y, Number, rect.height), value.ToStringPercent());
            Text.Anchor = TextAnchor.UpperLeft;
            return Widgets.HorizontalSlider(new Rect(rect.x, rect.y, rect.width - Number - 6f, rect.height), value, from, to, middleAlignment: true, roundTo: step);
        }

        private static void Floors(float width, ref float y)
        {
            Widgets.Label(new Rect(0f, y, width, Row), (AnimatedEntities.Floors.Found ? "AnimatedEntities.Floors" : "AnimatedEntities.FloorsMissing").Translate());
            y += Row;
            Widgets.DrawLineHorizontal(0f, y - 3f, width);
            bool can = AnimatedEntities.Floors.Found, too = can && Settings.floorCombat;
            Tick(width, ref y, 0f, "FloorCombat", ref Settings.floorCombat, can);
            Tick(width, ref y, 24f, "FloorTeleport", ref Settings.floorTeleport, too);
            Tick(width, ref y, 24f, "FloorLeap", ref Settings.floorLeap, too);
        }

        private static void Tick(float width, ref float y, float indent, string key, ref bool on, bool can)
        {
            Rect rect = new Rect(indent, y, Mathf.Min(width, 620f) - indent, Row);
            Widgets.DrawHighlightIfMouseover(rect);
            TooltipHandler.TipRegion(rect, ("AnimatedEntities." + key + ".Tip").Translate());
            Widgets.CheckboxLabeled(rect, ("AnimatedEntities." + key).Translate(), ref on, disabled: !can, paintable: true);
            y += Row;
        }
    }
}
