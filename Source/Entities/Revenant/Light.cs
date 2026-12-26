using RimWorld;
using UnityEngine;
using Verse;

namespace AnimatedEntities.Revenant
{
    // The game's own light over the revenant's eyes and its victim's face while it hypnotizes (AnimationWorker_RevenantHypnotise),
    // which has no place in the 3D view: here on its great eye, and on the victim's head.
    public static partial class Figure
    {
        private const float AtEye = 0.85f, AtVictim = 1.7f;     // how wide, in cells
        private const float Beat = 30f;                         // ticks from one pulse to the next
        private static Material flare;
        private static MaterialPropertyBlock block;

        static partial void Extras(Pawn pawn, State s, Matrix4x4 place, Vector3 mark, float size)
        {
            if (s.gaze <= 0.02f || !Look.shown)
            {
                return;
            }
            if (flare == null)
            {
                flare = MaterialPool.MatFrom("Things/Pawn/Revenant/Revenant_LensFlare", ShaderDatabase.MoteGlow);
                block = new MaterialPropertyBlock();
            }
            float beat = 0.5f + 0.5f * Mathf.Cos(Find.TickManager.TicksGame % Beat / Beat * 2f * Mathf.PI), bright = s.gaze * Mathf.Lerp(0.30f, 0.85f, beat);
            Card(place.MultiplyPoint3x4(mark), AtEye * size, bright);

            Pawn victim = s.gaze > 0.5f && pawn.mindState != null ? pawn.mindState.enemyTarget as Pawn : null;
            if (victim != null && victim.Spawned && victim.Map == pawn.Map)
            {
                Vector3 at = victim.DrawPos;
                float grown = IsoRim.Api.FigureSizeFor(victim.ageTracker != null && victim.ageTracker.CurLifeStage != null ? victim.ageTracker.CurLifeStage.bodySizeFactor : 1f);
                bool stands = victim.GetPosture() == PawnPosture.Standing;
                Card(new Vector3(at.x, stands ? 1.08f * grown : 0.25f, at.z), AtVictim, bright * 0.8f);
            }
        }

        // A light facing the camera, a little nearer to it than its place. at: true cells, y over the floor.
        private static void Card(Vector3 at, float wide, float bright)
        {
            float squash = IsoRim.Api.HeightSquash;
            Quaternion facing = Quaternion.Euler(IsoRim.Api.ViewPitch - 90f, IsoRim.Api.ViewYaw, 0f);
            at += facing * Vector3.up * 0.10f;
            Matrix4x4 m = Matrix4x4.Translate(new Vector3(at.x, at.y / squash, at.z)) * Matrix4x4.Scale(new Vector3(1f, 1f / squash, 1f)) * Matrix4x4.Rotate(facing) * Matrix4x4.Scale(new Vector3(wide, 1f, wide));
            block.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1f, 1f, bright));
            Graphics.DrawMesh(MeshPool.plane10, IsoRim.Api.DrawnMatrix(m), flare, 0, null, 0, block);
        }
    }
}
