using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace AnimatedEntities
{
    // One pawn's doll: made as it goes down, moved while it falls, let go of as it gets up or is picked up.
    internal sealed class Limp
    {
        // A doll started from how it is posed now, or (standing) from how one just stands there. going: cells a second, in the model's space.
        internal delegate Doll Start(bool standing, Vector3 going);

        private struct Lying
        {
            public Doll doll;
            public IntVec3 cell;
        }

        private const float Farthest = 1.15f;       // cells it may come to lie from its cell's middle

        // How the bodies seen this game lie, by pawn, so that one looks the same when it comes into view again. Not saved: after loading
        // it lies in another way, but always the same one.
        private static readonly Dictionary<int, Lying> lying = new Dictionary<int, Lying>();
        private static Game lyingGame;

        public Doll doll;           // null: it holds itself up
        public float shows;         // how much of the doll shows, the rest being its own pose: 1 .. 0 as it gets up
        private Vector3 place, going;

        // Of a pawn that was not drawn for a while.
        public static Limp Of(Pawn pawn)
        {
            Limp l = new Limp();
            Lying old;
            if (lyingGame == Current.Game && lying.TryGetValue(pawn.thingIDNumber, out old) && old.cell == pawn.PositionHeld)
            {
                l.doll = old.doll;
                l.shows = 1f;
            }
            return l;
        }

        public bool Asleep
        {
            get { return doll != null && doll.Asleep; }
        }

        // Where most of it is, for what is shown round and under it. place: from the model's space (mirrored already) to the map.
        public Vector3 Lies(Matrix4x4 place, Vector3 position, bool mirrored)
        {
            if (doll == null)
            {
                return position;
            }
            Vector3 off = doll.Middle * shows;
            return place.MultiplyPoint3x4(new Vector3(mirrored ? -off.x : off.x, 0f, off.z));
        }

        // Once a frame. on: the map, for one the game has taken off it. limp: it can't hold itself up (and isn't chained down). size: of the model, in cells.
        public void Update(Pawn pawn, Vector3 loc, float yaw, float size, bool limp, bool fresh, bool carried, bool mirrored, Start start, Map on = null)
        {
            float dt = Find.TickManager.Paused ? 0f : Mathf.Min(Time.deltaTime, 0.1f);
            Vector3 went = loc - place;
            went.y = 0f;
            going = fresh || limp || went.sqrMagnitude > 1f ? Vector3.zero : dt > 0f ? Vector3.Lerp(going, went / dt, 0.4f) : going;
            place = loc;
            if (!EntitiesMod.Settings.ragdolls || carried)
            {
                doll = null;
                shows = 0f;
                return;
            }
            if (!limp)
            {
                shows = fresh ? 0f : Mathf.MoveTowards(shows, 0f, 2.4f * dt);
                if (shows <= 0f)
                {
                    doll = null;
                }
                return;
            }
            int id = pawn.thingIDNumber;
            Blows.Blow blow;
            bool hit = Blows.Last(pawn, out blow) && Find.TickManager.TicksGame - blow.tick < 20;
            if (doll == null || shows < 1f && !fresh)
            {
                bool before = fresh && !hit;        // it went down when nobody looked
                doll = start(before, ToModel(going, yaw, size, mirrored));
                doll.yaw = yaw;
                doll.farthest = Farthest / size;
                if (before)
                {
                    doll.Push(Quaternion.AngleAxis(Doll.Random(21, id) * 360f, Vector3.up) * Vector3.forward, Mathf.Lerp(0.6f, 2f, Doll.Random(22, id)), 0f, false, id);
                    doll.Finish();
                }
                if (lyingGame != Current.Game || lying.Count > 400)
                {
                    lying.Clear();
                    lyingGame = Current.Game;
                }
                lying[id] = new Lying { doll = doll, cell = pawn.PositionHeld };
            }
            shows = 1f;
            if (hit && blow.tick > doll.hitTick)
            {
                bool again = doll.hitTick > 0;
                doll.hitTick = blow.tick;
                Vector3 way = blow.way == Vector3.zero ? Quaternion.AngleAxis(Doll.Random(blow.tick & 1023, id) * 360f, Vector3.up) * Vector3.forward : ToModel(blow.way, doll.yaw, 1f, mirrored);
                float hard = again && !blow.blast ? 0.45f : 1f;
                doll.Push(way, blow.speed * hard / size, blow.up * hard / size, blow.blast, id ^ blow.tick);
            }
            if (!doll.Asleep)
            {
                Map map = pawn.MapHeld ?? on;
                float turned = doll.yaw;
                doll.Advance(dt, middle => Stopped(map, loc, middle, turned, size, mirrored));
            }
        }

        // Over the map to the model's own way round.
        private static Vector3 ToModel(Vector3 v, float yaw, float size, bool mirrored)
        {
            v = Quaternion.AngleAxis(-yaw, Vector3.up) * v / size;
            return new Vector3(mirrored ? -v.x : v.x, v.y, v.z);
        }

        // A wall is in its way.
        private static bool Stopped(Map map, Vector3 loc, Vector3 middle, float yaw, float size, bool mirrored)
        {
            Vector3 off = Quaternion.AngleAxis(yaw, Vector3.up) * new Vector3(mirrored ? -middle.x : middle.x, 0f, middle.z) * size;
            IntVec3 cell = (loc + off).ToIntVec3();
            return map != null && cell != loc.ToIntVec3() && (!cell.InBounds(map) || !cell.Walkable(map) || cell.GetDoor(map) != null);
        }
    }
}
