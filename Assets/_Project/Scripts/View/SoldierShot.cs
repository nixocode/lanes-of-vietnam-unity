using System;
using LanesOfVietnam.Sim;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The soldier's view's arithmetic (<see cref="SoldierView"/>): where the camera stands over a man's shoulder, how it
    /// turns after him, and which man it is on. The owner, 2026-12-07: "i also want to add a soldiers view if possible
    /// (like a gta perspective)". No engine types here, so the EditMode suite tests it as the simulation is tested, and a
    /// cloud session can run those tests without Unity.
    ///
    /// World coordinates throughout, as the scene has them (<see cref="Coords"/>): x along the line, y up, z the sim's z
    /// turned round. A yaw is degrees about the vertical, 0 looking along +z (away from the battle view's lens, toward the
    /// treeline), 90 along +x; a pitch is degrees below level, as a camera's Euler x is.
    ///
    /// It reads the simulation and never writes to it: the camera is the view's alone.
    /// </summary>
    public static class SoldierShot
    {
        /// <summary>How far behind his shoulder the camera stands, metres, at first; and the nearest and furthest the wheel takes it.</summary>
        public const double Back = 3.2, NearBack = 1.4, FarBack = 9.0;
        /// <summary>How far to his right the camera stands, and over his shoulder: the man left of the middle, his line of sight clear.</summary>
        public const double Right = 0.6, Over = 0.3;
        /// <summary>The point the camera looks at, metres ahead of him along the way he faces, and how far below level it looks there.</summary>
        public const double Ahead = 20, Down = 3;
        /// <summary>The most the player's own look tilts the camera up over him (degrees), and down toward level.</summary>
        public const double MaxTilt = 40, MinTilt = -8;
        /// <summary>The camera is never nearer the ground than this, metres; nor is any point on its line to his shoulder.</summary>
        public const double Clear = 0.45;
        /// <summary>
        /// The camera's near plane, metres (CameraRig), and how far it reaches to each side at the owner's screen (50 degrees
        /// high, 2592 x 1370: 0.5 tan 25 x 1.89). Ground within that, ahead of the lens, is cut away by the plane and shows the
        /// sky under it (a trench's side, 2026-12-20, PLAN §12.161).
        /// </summary>
        public const double NearPlane = 0.5, NearSide = 0.45;
        /// <summary>The ways to his right the camera is tried at, the first first: in a trench 1.3 m wide his own 0.6 put the lens against its side.</summary>
        private static readonly double[] Rights = { Right, Right * 0.5, 0.0 };
        /// <summary>The lens, vertical degrees: a man's eye, more or less, where the battle view's is a long lens from far back.</summary>
        public const double Lens = 50;
        /// <summary>How quickly the camera turns after him (per second, of what is left of the turn): he twitches between threats, it does not.</summary>
        public const double TurnRate = 2.5;
        /// <summary>Seconds the camera stays on a man who has fallen before it goes to another of his squad: his fall is seen.</summary>
        public const double DeadHold = 2.5;
        /// <summary>Seconds after the player last turned the camera himself before it settles back behind the man, and how quickly.</summary>
        public const double SettleAfter = 2.5, SettleRate = 1.5;
        /// <summary>Degrees the camera turns for a pixel of drag, at 1080 pixels high.</summary>
        public const double DegreesPerPixel = 0.22;

        /// <summary>Where his shoulder is over his feet, by posture, metres (a standing man's chest is at 1.25: Commander.Chest).</summary>
        public static double ShoulderOf(Posture p) => p == Posture.Prone ? 0.45 : p == Posture.Crouched ? 1.0 : 1.45;

        /// <summary>An angle in (-180, 180].</summary>
        public static double Wrap(double deg)
        {
            deg %= 360;
            if (deg > 180) deg -= 360;
            else if (deg <= -180) deg += 360;
            return deg;
        }

        /// <summary>
        /// A turn from one heading toward another the short way round, by the share of what is left that <paramref name="rate"/>
        /// takes in <paramref name="dt"/> seconds: never past it, and the same in any frame rate.
        /// </summary>
        public static double Turn(double from, double to, double dt, double rate)
            => Wrap(from + Wrap(to - from) * (1 - Math.Exp(-Math.Max(0, dt) * rate)));

        /// <summary>The yaw of a direction on the ground (world x and z).</summary>
        public static double YawOf(double dx, double dz) => Math.Atan2(dx, dz) * 180 / Math.PI;

        /// <summary>
        /// The heading a man is looked along when his figure says nothing (no 3D man, or one lying with no way to face):
        /// toward the enemy's end of the map. The Americans hold the west end unless the map has them in the east.
        /// </summary>
        public static double TowardEnemy(Side side, bool usEast) => (side == Side.Us) != usEast ? 90 : -90;

        /// <summary>Where the camera is and which way it looks.</summary>
        public struct Eye
        {
            public double X, Y, Z;
            /// <summary>Degrees about the vertical, and below level.</summary>
            public double Yaw, Pitch;
            /// <summary>How far back it stands in the end, metres: less than asked where the ground behind him is in the way.</summary>
            public double Back;
            /// <summary>How far it was raised for the ground just ahead of the lens (<see cref="NearPlane"/>), metres.</summary>
            public double Lifted;
        }

        /// <summary>
        /// The camera over a shoulder at (<paramref name="px"/>, <paramref name="py"/>, <paramref name="pz"/>), looking along
        /// <paramref name="yaw"/>; raised round him by <paramref name="tilt"/> degrees and <paramref name="back"/> metres behind.
        /// <paramref name="ground"/> is the ground's height at a world x and z: where it rises between him and the camera (a
        /// bank behind him, the side of a trench), the camera is brought in along its line to him rather than put in the
        /// earth; and it is never under <see cref="Clear"/> over the ground where it stands. It looks at a point ahead of him,
        /// nearer him the higher it is raised, so he stays in the picture.
        /// </summary>
        public static Eye Place(double px, double py, double pz, double yaw, double tilt, double back, Func<double, double, double> ground)
        {
            tilt = Math.Max(MinTilt, Math.Min(MaxTilt, tilt));
            // (Where the line back to the camera is stopped close behind him (a wall, a bank, the side of his hole), the camera
            // goes up rather than in: brought in, his back was the whole picture (the owner's Chrome, 2026-12-11). Raised a step
            // at a time, to the first height whose line is clear far enough back, or as high as it goes.)
            // (At each height, nearer his shoulder where the ground just ahead of the lens would have to raise it: in a trench
            // the lens goes down its middle, under its lip, rather than up over it; on a slope, where every way is raised
            // alike, it stays to his right.)
            double asked = back;
            for (double up = tilt; up < MaxTilt; up += 8)
            {
                Eye? first = null;
                foreach (double right in Rights)
                {
                    var tried = PlaceAt(px, py, pz, yaw, up, asked, ground, right);
                    if (tried.Back < Math.Min(asked, NearBack) - 1e-6) continue;
                    if (tried.Lifted < 0.05) return tried;
                    if (first == null) first = tried;
                }
                if (first != null) return first.Value;
            }
            return PlaceAt(px, py, pz, yaw, MaxTilt, asked, ground, Right);
        }

        private static Eye PlaceAt(double px, double py, double pz, double yaw, double tilt, double back, Func<double, double, double> ground, double right)
        {
            back = Math.Max(NearBack, Math.Min(FarBack, back));
            double r = yaw * Math.PI / 180, t = tilt * Math.PI / 180;
            double fx = Math.Sin(r), fz = Math.Cos(r);          // forward
            double rx = Math.Cos(r), rz = -Math.Sin(r);         // right
            double ct = Math.Cos(t), st = Math.Sin(t);

            // From his shoulder: back and up by the tilt, to his right, and a little over him.
            double ox = -fx * ct, oy = st, oz = -fz * ct;
            double cx = 0, cy = 0, cz = 0;
            void At(double b)
            {
                cx = px + ox * b + rx * right;
                cy = py + oy * b + Over;
                cz = pz + oz * b + rz * right;
            }
            At(back);
            // The line from his shoulder to the camera, walked out: the first point under the ground brings the camera in to
            // the last that was clear (and never nearer him than half the nearest the wheel goes).
            const int steps = 12;
            for (int i = 1; i <= steps; i++)
            {
                double f = (double)i / steps;
                double x = px + (cx - px) * f, y = py + (cy - py) * f, z = pz + (cz - pz) * f;
                if (y < ground(x, z) + Clear * f)
                {
                    back = Math.Max(NearBack * 0.5, back * (i - 1) / steps);
                    At(back);
                    break;
                }
            }
            cy = Math.Max(cy, ground(cx, cz) + Clear);
            // The near plane: no ground ahead of the lens within it, across its width, or the plane cuts the ground away.
            double plane = double.NegativeInfinity;
            for (int a = -1; a <= 1; a++)
            {
                plane = Math.Max(plane, ground(cx + fx * NearPlane + rx * NearSide * a, cz + fz * NearPlane + rz * NearSide * a));
                plane = Math.Max(plane, ground(cx + fx * NearPlane * 0.5 + rx * NearSide * a, cz + fz * NearPlane * 0.5 + rz * NearSide * a));
            }
            double lifted = Math.Max(0, plane + 0.1 - cy);
            cy += lifted;

            // What it looks at: ahead of him, a little below level from his shoulder; nearer him as the camera is raised.
            double ahead = Ahead * (1 - 0.75 * Math.Max(0, tilt) / MaxTilt);
            double tx = px + fx * ahead, tz = pz + fz * ahead;
            double ty = py - ahead * Math.Tan(Down * Math.PI / 180);
            double dx = tx - cx, dy = ty - cy, dz = tz - cz;
            return new Eye
            {
                X = cx, Y = cy, Z = cz, Back = back, Lifted = lifted,
                Yaw = YawOf(dx, dz),
                Pitch = -Math.Atan2(dy, Math.Sqrt(dx * dx + dz * dz)) * 180 / Math.PI,
            };
        }

        /// <summary>
        /// The man the camera is on: <paramref name="current"/> while he lives and is one of <paramref name="side"/>'s (and of
        /// <paramref name="squad"/>, if one is asked for); else that squad's leader, or its lead man (the lowest rank), or the
        /// lowest number; with no squad, or nobody left in it, the side's man nearest <paramref name="nearX"/> along the line.
        /// -1 when the side has nobody alive. Only the side's own: the view is the player's eyes among his men, not a look at
        /// where the enemy is hiding.
        /// </summary>
        public static int Choose(SimState st, Side side, int squad, int current, double nearX)
        {
            if (st == null) return -1;
            if (current >= 0 && current < st.Men.Count)
            {
                var c = st.Men[current];
                if (c.Alive && c.Side == side && (squad < 0 || c.Squad == squad)) return current;
            }
            int best = -1;
            if (squad >= 0)
            {
                foreach (var m in st.Men)
                {
                    if (!m.Alive || m.Side != side || m.Squad != squad) continue;
                    if (best < 0 || Before(m, st.Men[best])) best = m.Id;
                }
                if (best >= 0) return best;
            }
            double bestD = double.MaxValue;
            foreach (var m in st.Men)
            {
                if (!m.Alive || m.Side != side) continue;
                double d = Math.Abs(m.X - nearX);
                if (d < bestD) { bestD = d; best = m.Id; }
            }
            return best;
        }

        // The leader first, then the lead man, then the lower number.
        private static bool Before(Man a, Man b)
            => a.Leader != b.Leader ? a.Leader : a.Rank != b.Rank ? a.Rank < b.Rank : a.Id < b.Id;

        /// <summary>
        /// The next man alive of <paramref name="current"/>'s squad, along it by number (<paramref name="dir"/> -1, the one
        /// before), round from the last to the first; <paramref name="current"/> himself when he is the only one, and -1 if
        /// there is nobody.
        /// </summary>
        public static int Next(SimState st, int current, int dir)
        {
            if (st == null || current < 0 || current >= st.Men.Count) return -1;
            var me = st.Men[current];
            int first = -1, last = -1, after = -1, before = -1;
            foreach (var m in st.Men)
            {
                if (!m.Alive || m.Side != me.Side || m.Squad != me.Squad) continue;
                if (first < 0) first = m.Id;
                last = m.Id;
                if (m.Id > current && after < 0) after = m.Id;
                if (m.Id < current) before = m.Id;
            }
            if (first < 0) return -1;
            if (dir >= 0) return after >= 0 ? after : first;
            return before >= 0 ? before : last;
        }
    }
}
