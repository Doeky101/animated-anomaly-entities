using UnityEngine;

namespace AnimatedEntities.Nociosphere
{
    // What the creature is doing now; each 0..1 unless said otherwise. Left and right are the model's (before mirroring).
    public struct State
    {
        // Areas of the body: a wound is in one, and a lost one's bit is set in lost.
        public const int Head = 0, ArmL = 1, ArmR = 2, HandL = 3, HandR = 4, LegL = 5, LegR = 6, Middle = 7, Tentacle = 8, Trunk = 13, Areas = 14;
        // What it strikes with: 0 left, 1 right, 2 its head, 3 the middle limb, 4 to 8 the tentacles.
        public const int Limbs = 9;

        public float phase, gait, run;   // radians, one turn a stride, by the ground covered; standing .. moving; walking .. running
        public float rage;               // an enemy near
        public float appear;             // seconds since it came out of hiding; big: long ago
        public float[] back, hit;        // by limb: drawn back; driven home
        public float[] grown;            // by limb: how much of the spike it shot has grown again
        public float flinch;
        public float huddle;             // dormant
        public float kneel;              // down on its knees, or collapsed
        public float pitch;              // degrees fallen forward from there
        public float hang;               // carried: what is slack hangs down
        public float held;               // chained down on a holding platform
        public float look;               // degrees it turns its head to the right
        public float gaze;               // at its own special doing: hypnotizing (the revenant), roaring (the chimera)
        public float dazzle;             // suffering from light (the noctol)
        public float stalk;              // stalking its prey (the chimera)
        public float activity;           // an entity's activity level
        public float open;               // how far it has opened: 0 shut .. 1, a little more just after an attack
        public float full;               // somebody in its belly
        public float jump;               // in mid-leap
        public float live, time;
        public int seed, lost;

        public static State New()
        {
            State s = new State { back = new float[Limbs], hit = new float[Limbs], grown = new float[Limbs], appear = 1000f, live = 1f };
            for (int i = 0; i < Limbs; i++)
            {
                s.grown[i] = 1f;
            }
            return s;
        }

        public float backL { get { return back[0]; } }
        public float backR { get { return back[1]; } }
        public float hitL { get { return hit[0]; } }
        public float hitR { get { return hit[1]; } }
        public float butt { get { return hit[2]; } }
        public bool noHead { get { return Gone(Head); } }
        public bool noArmL { get { return Gone(ArmL); } }
        public bool noArmR { get { return Gone(ArmR); } }
        public bool noHandL { get { return Gone(HandL); } }
        public bool noHandR { get { return Gone(HandR); } }
        public bool noLegL { get { return Gone(LegL); } }
        public bool noLegR { get { return Gone(LegR); } }

        public bool Gone(int area)
        {
            return (lost & 1 << area) != 0;
        }

        public bool LimbLost(int limb)
        {
            return limb == 0 ? noArmL || noHandL : limb == 1 ? noArmR || noHandR : limb == 3 ? Gone(Middle) : limb >= 4 && Gone(Tentacle + limb - 4);
        }

        // The limb a tool strikes with, by the name of its body part group.
        public static int LimbOf(string group, bool mirrored)
        {
            if (group.Contains("Left") || group.Contains("Right"))
            {
                return group.Contains("Left") != mirrored ? 0 : 1;
            }
            int at = System.Array.IndexOf(new[] { "FirstTentacle", "SecondTentacle", "ThirdTentacle", "FourthTentacle", "FifthTentacle" }, group);
            return at >= 0 ? 4 + at : group.StartsWith("Middle") ? 3 : 2;
        }
    }

    // How one differs from the next.
    public sealed class Build
    {
        public bool mirrored;
        public float head = 1f, handL = 1f, handR = 1f, stoop;

        public static Build Of(int seed)
        {
            return new Build
            {
                mirrored = Motion.Random(1, seed) < 0.5f, head = Mathf.Lerp(0.93f, 1.09f, Motion.Random(2, seed)), stoop = Mathf.Lerp(-3f, 5f, Motion.Random(5, seed)),
                handL = Mathf.Lerp(0.90f, 1.14f, Motion.Random(3, seed)), handR = Mathf.Lerp(0.90f, 1.14f, Motion.Random(4, seed))
            };
        }
    }
}
