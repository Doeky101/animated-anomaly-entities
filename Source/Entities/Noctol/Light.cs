using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimatedEntities.Noctol
{
    // Its eyes shine in the dark, and go dull in light, as the game has it (CompNoctolEyes). The game's own shine is a flat picture
    // over its flat head; while this model is drawn that one is hidden, and the light is put on the model's eyes.
    public static partial class Figure
    {
        private static Material shine;
        private static MaterialPropertyBlock block;
        private static bool tried;
        private static AccessTools.FieldRef<CompNoctolEyes, Mote> moteOf;

        static partial void Extras(Pawn pawn, State s, Matrix4x4 place, Vector3 mark, Quaternion turned, float size)
        {
            if (!tried)
            {
                tried = true;
                try
                {
                    moteOf = AccessTools.FieldRefAccess<CompNoctolEyes, Mote>("mote");
                    new Harmony("animatedentities.isorim.eyes").Patch(AccessTools.Method(typeof(CompNoctolEyes), nameof(CompNoctolEyes.CompTick)), postfix: new HarmonyMethod(typeof(Figure), nameof(HideFlatEyes)));
                }
                catch (System.Exception e)
                {
                    Log.Warning("[Animated Entities] The game's own eye shine stays as well: " + e.Message);
                }
                shine = MaterialPool.MatFrom("Things/Mote/FireGlow", ShaderDatabase.MoteGlow);
                block = new MaterialPropertyBlock();
            }
            float bright = s.live * (1f - s.kneel) * (1f - Mathf.Clamp01(s.dazzle)) * (1f - 0.7f * s.huddle);
            if (bright < 0.03f || pawn.Downed)
            {
                return;
            }
            Quaternion facing = Quaternion.Euler(IsoRim.Api.ViewPitch - 90f, IsoRim.Api.ViewYaw, 0f), head = place.rotation * turned;
            Vector3 viewer = facing * Vector3.up, at = place.MultiplyPoint3x4(mark);
            float squash = IsoRim.Api.HeightSquash;
            for (int i = 0; i < 4; i++)
            {
                // Two lights a side, seen only from that side.
                float o = (i & 1) == 0 ? -1f : 1f;
                float seen = Mathf.Clamp01(0.25f + Vector3.Dot(head * new Vector3(o * 0.72f, 0.52f, 0.46f), viewer) * 1.6f);
                if (seen <= 0f)
                {
                    continue;
                }
                Vector3 eye = at + head * new Vector3(o * 0.047f, 0f, i < 2 ? 0.035f : -0.06f) * size + viewer * 0.05f;
                float wide = (i < 2 ? 0.27f : 0.19f) * size;
                Matrix4x4 m = Matrix4x4.Translate(new Vector3(eye.x, eye.y / squash, eye.z)) * Matrix4x4.Scale(new Vector3(1f, 1f / squash, 1f)) * Matrix4x4.Rotate(facing) * Matrix4x4.Scale(new Vector3(wide, 1f, wide));
                block.SetColor(ShaderPropertyIDs.Color, new Color(0.86f, 0.95f, 0.70f, 0.62f * bright * seen));
                Graphics.DrawMesh(MeshPool.plane10, IsoRim.Api.DrawnMatrix(m), shine, 0, null, 0, block);
            }
        }

        private static void HideFlatEyes(CompNoctolEyes __instance)
        {
            One me;
            if (__instance.parent != null && ones.TryGetValue(__instance.parent.thingIDNumber, out me) && Time.frameCount - me.frame < 5)
            {
                Mote mote = moteOf(__instance);
                if (mote != null)
                {
                    mote.instanceColor.a = 0f;
                }
            }
        }
    }
}
