using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// A hill on a map: a round rise of ground, Height metres at its top at (X, Z), going down to nothing HalfX metres from
    /// it along the lanes and HalfZ across them (LZ X-Ray, PLAN §12.85). The ground the view draws and the height the
    /// simulation knows are both <see cref="Slopes.At"/>, so a man stands where the simulation puts him.
    /// </summary>
    public sealed class Hill
    {
        public double X, Z, Height, HalfX, HalfZ;
        public Hill Clone() => (Hill)MemberwiseClone();
    }

    /// <summary>
    /// Part 2 rule (MatchOptions.Slopes): a hill is climbed, seen from and fought over (LZ X-Ray, PLAN §12.85).
    ///
    /// The owner, 2026-11-26: "make that new map ... focusing on elevation (maybe a hill), where you can climb". The hill's
    /// height is the ground's (Heights takes it into the higher ground's rule: shooting up hits less often, down a little
    /// more); this rule is what else a hill does:
    ///
    ///   climbing     a man going up it goes slower, the steeper the slower (Climb a unit of slope, never under ClimbFloor
    ///                of his pace); going down, as on the flat
    ///   the top      a man higher than another sees him from further off, SightPerMetre a metre of the difference
    ///   the crest    a man does not see another when the hill's ground stands between their eyes: the far side of a
    ///                hill is out of sight of its foot. Its top sees men coming up either slope but, a hill being round,
    ///                not the ground at its foot: the positions part way down its front slope see that
    ///
    /// A map without hills (the firebase, Rice Fields) has nothing for it to do: nothing changes there, to the bit. Its
    /// sums are plain arithmetic (no Exp, no Sin), so the same on every machine.
    /// </summary>
    public static class Slopes
    {
        /// <summary>How high the hills raise the ground at (x, z): each a smooth round rise, flat at its top and at its foot.</summary>
        public static double At(IReadOnlyList<Hill> hills, double x, double z)
        {
            double h = 0;
            for (int i = 0; i < hills.Count; i++)
            {
                var k = hills[i];
                double ux = (x - k.X) / k.HalfX, uz = (z - k.Z) / k.HalfZ;
                double u = ux * ux + uz * uz;
                if (u >= 1) continue;
                double t = 1 - u;
                h += k.Height * t * t * (3 - 2 * t);
            }
            return h;
        }

        /// <summary>The slope going (ux, uz) from (x, z), metres up a metre along (down is negative).</summary>
        public static double Grade(IReadOnlyList<Hill> hills, double x, double z, double ux, double uz)
            => At(hills, x + ux * 0.5, z + uz * 0.5) - At(hills, x - ux * 0.5, z - uz * 0.5);

        /// <summary>What a man's pace is multiplied by going (ux, uz) from (x, z): less uphill, as it was downhill.</summary>
        public static double Pace(IReadOnlyList<Hill> hills, double x, double z, double ux, double uz)
        {
            double g = Grade(hills, x, z, ux, uz);
            return g <= 0 ? 1 : Math.Max(Tune.ClimbFloor, 1 - Tune.Climb * g);
        }

        /// <summary>How much further a man sees one lower than him (nothing for one level with him or higher).</summary>
        public static double Reach(SimState st, Man observer, Man target)
        {
            double up = At(st.Hills, observer.X, observer.Z) - At(st.Hills, target.X, target.Z);
            return up > 0 ? up * Tune.SightPerMetre : 0;
        }

        /// <summary>Does the hill's ground stand between his eyes and the other man (the crest between them)?</summary>
        public static bool Crest(SimState st, Man a, Man b)
        {
            double ga = At(st.Hills, a.X, a.Z), gb = At(st.Hills, b.X, b.Z);
            double eyes = ga + Gunnery.Eyes(a.Posture) + a.High, top = gb + Gunnery.Top(b.Posture) + b.High;
            for (int k = 1; k < CrestSamples; k++)
            {
                double t = (double)k / CrestSamples;
                double g = At(st.Hills, a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);
                if (g > eyes + (top - eyes) * t) return true;
            }
            return false;
        }

        /// <summary>How many places along a line of sight the crest is looked for at (every few metres of a lane).</summary>
        public const int CrestSamples = 12;
    }
}
