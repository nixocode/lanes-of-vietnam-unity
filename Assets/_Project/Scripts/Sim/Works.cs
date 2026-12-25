using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>What a side can build (MatchOptions.Works). Appended to, never reordered: the number is hashed and saved.</summary>
    public enum WorkKind { None, Position, Trench, Bunker, Wire, Punji, Tower }

    /// <summary>One thing built: what, by whom, in which lane, where along it, how long. Plain data: a campaign keeps it (Sim.Campaign).</summary>
    [Serializable]
    public sealed class Work
    {
        public WorkKind Kind;
        public Side Side;
        public int Lane;
        public double X, Length;
        /// <summary>A bomb wrecked it (a campaign's: it does not stand, and is cheaper to put back).</summary>
        public bool Ruined;
        public Work Clone() => (Work)MemberwiseClone();
    }

    /// <summary>A place on a map where something can be built: over a position that is there (Cover, its id), or in a gap (-1).</summary>
    public sealed class WorkSite
    {
        public int Lane, Cover = -1;
        public double X, Z, Length;
        /// <summary>What is there now (a gap: null).</summary>
        public CoverKind? Is;
    }

    /// <summary>
    /// Works (Part 2, behind <see cref="MatchOptions.Works"/>): what a side builds. The owner, 2026-12-22: "Plan to add
    /// building blocks, building trenches, towers, etc that can be built. For longer campaign games."
    ///
    ///   what       a position (sandbags on a shell hole or a bank, or in a gap), a trench, a bunker (a roof over a short
    ///              position). Each is cover of the kind the game has (CoverSpec), so everything that knows a trench knows
    ///              one that was dug
    ///   where      on the side's own half of the map: over a position that is there, if what is built is better than what
    ///              it is, or in a gap of a lane GapLeast long or more. On the firebase three quarters of every lane is
    ///              cover already, so most of what is built is something made better
    ///   when       before the match (MatchOptions.Built: a campaign's works). A position's id is what it was; a new one's
    ///              comes after the map's own, so an assault's ground is where it was
    ///
    ///   the mind   a squad weighs a work as the ground it was dug in (Cover.Lay), either side's: a man in it has all its
    ///              shelter, but it draws nobody. Weighed at its full worth, three works forward on The Wire pulled the
    ///              Americans up out of their line and gave the VC somewhere to come on to: 104 of 192 with them, 120
    ///              without, 100 with the works on HOLD; weighed as the ground, 130 (PLAN §12.180)
    ///
    ///   its men    use it as they used the ground it was dug in: as wide, two abreast, and gone from as soon (Fieldcraft.Dug)
    ///   heart      a side loses heart less for each work of its own that stands, three at most (Steady)
    ///
    /// No random draws, no transcendentals. Off, or with nothing built, the match is what it was to the bit.
    /// </summary>
    public static class Works
    {
        public static CoverKind KindOf(WorkKind k) => k == WorkKind.Trench ? CoverKind.Trench : k == WorkKind.Bunker ? CoverKind.Bunker : CoverKind.Sandbag;

        /// <summary>How built up a kind of cover is: what is built has to be more so than what is there.</summary>
        private static int Rank(CoverKind k) => k switch { CoverKind.Bunker => 3, CoverKind.Trench => 2, CoverKind.Sandbag => 1, _ => 0 };

        /// <summary>Where side can build, on this ground: its half, lane by lane, from its own end on.</summary>
        public static List<WorkSite> Sites(IReadOnlyList<Cover> cover, double[] lanes, double half, double usSign, Side side)
        {
            var outv = new List<WorkSite>();
            // Toward the enemy: its own half is where along x this way is not past the middle.
            double dir = (side == Side.Us ? 1 : -1) * usSign;
            var inLane = new List<Cover>();
            for (int lane = 0; lane < lanes.Length; lane++)
            {
                inLane.Clear();
                for (int i = 0; i < cover.Count; i++) if (Math.Abs(cover[i].Z - lanes[lane]) <= 4.5) inLane.Add(cover[i]);
                inLane.Sort((a, b) => a.X != b.X ? (a.X * dir).CompareTo(b.X * dir) : a.Id.CompareTo(b.Id));
                double edge = -half;
                for (int i = 0; i <= inLane.Count; i++)
                {
                    var c = i < inLane.Count ? inLane[i] : null;
                    double next = c != null ? c.X * dir - c.Length * 0.5 : half;
                    double gap = next - edge, mid = (next + edge) * 0.5;
                    if (gap >= Tune.WorkGapLeast)
                    {
                        // (A gap that runs over the middle is built in as far as the middle.)
                        double to = Math.Min(next, 0);
                        gap = to - edge; mid = (to + edge) * 0.5;
                        if (gap >= Tune.WorkGapLeast)
                            outv.Add(new WorkSite { Lane = lane, X = mid * dir, Z = lanes[lane], Length = Math.Min(Tune.WorkLongest, gap - 1) });
                    }
                    if (c == null) break;
                    edge = Math.Max(edge, c.X * dir + c.Length * 0.5);
                    if (c.X * dir <= 0) outv.Add(new WorkSite { Lane = lane, X = c.X, Z = c.Z, Length = c.Length, Cover = c.Id, Is = c.Kind });
                }
            }
            return outv;
        }

        public static List<WorkSite> Sites(MapDef map, Side side) => Sites(map, null, side);
        /// <summary>The same with these built on it.</summary>
        public static List<WorkSite> Sites(MapDef map, IReadOnlyList<Work> built, Side side) => Sites(On(map, built), map.Lanes, map.HalfLength, map.UsEast ? -1 : 1, side);
        public static List<WorkSite> Sites(SimState st, Side side) => Sites(st.Cover, st.Lanes, st.HalfLength, st.UsSign, side);

        /// <summary>Why this cannot be built at this place, or null if it can.</summary>
        public static string Blocked(WorkSite at, WorkKind kind)
        {
            if (at == null || kind == WorkKind.None) return "nothing to build";
            if (Belts.Is(kind)) return null;
            if (at.Is.HasValue && Rank(KindOf(kind)) <= Rank(at.Is.Value)) return "as good already";
            // (A trench is dug from open ground, not under a wall of bags.)
            if (kind == WorkKind.Trench && at.Is == CoverKind.Sandbag) return "sandbagged already";
            if (kind == WorkKind.Bunker && (!at.Is.HasValue || at.Is == CoverKind.Trench)) return "a bunker goes over a position";
            if (kind == WorkKind.Bunker && at.Length > Tune.WorkRoofMost) return "too long to roof";
            return null;
        }

        /// <summary>The place a work belongs at among these: the nearest in its lane, within a pace of it; null if none is.</summary>
        public static WorkSite At(IReadOnlyList<WorkSite> sites, int lane, double x)
        {
            WorkSite best = null;
            double near = Tune.WorkNear;
            for (int i = 0; i < sites.Count; i++)
            {
                if (sites[i].Lane != lane) continue;
                double d = Math.Abs(sites[i].X - x);
                if (d <= near) { near = d; best = sites[i]; }
            }
            return best;
        }

        /// <summary>
        /// It is built: the position there made better, or a new one in the gap. Null if it cannot be (the place is not
        /// the side's, or is as good already).
        /// </summary>
        public static Cover Raise(SimState st, Work w)
        {
            if (!st.Works || w.Ruined || Belts.Is(w.Kind)) return null;
            if (Towers.Is(w.Kind)) { Towers.Put(st, w.Side, w.Lane, w.X); return null; }
            if (w.Lane < 0 || w.Lane >= st.Lanes.Length) return null;
            // (A work a campaign kept goes back where it was: in a gap, wherever it fits, for what stood beside it and
            // made that gap's middle may be gone.)
            var at = At(Sites(st, w.Side), w.Lane, w.X);
            if ((at == null || at.Cover < 0) && w.Length > 0 && Fits(st, w)) at = new WorkSite { Lane = w.Lane, X = w.X, Z = st.Lanes[w.Lane], Length = w.Length };
            if (Blocked(at, w.Kind) != null) return null;
            return Put(st, at, w.Kind, w.Side, w.Length);
        }

        /// <summary>A work, finished, at this place, whoever may build there: before a match (Raise) or dug in it (Digging).</summary>
        internal static Cover Put(SimState st, WorkSite at, WorkKind work, Side side, double length)
        {
            var kind = KindOf(work);
            var spec = CoverSpec.For(kind);
            Cover c;
            if (at.Cover >= 0) c = st.Cover[at.Cover];
            else
            {
                c = new Cover { Id = st.Cover.Count, X = at.X, Z = at.Z, Length = length > 0 ? Math.Min(length, at.Length) : at.Length };
                st.Cover.Add(c);
            }
            // (What was there, for the mind: Mind.Add. A work over a work keeps the ground's own.)
            if (c.Work == WorkKind.None) c.Was = at.Cover >= 0 ? c.Kind : CoverKind.Crater;
            if (c.Work == WorkKind.None) c.Lay = at.Cover >= 0 ? c.Quality : (CoverSpec.For(CoverKind.Crater).qLo + CoverSpec.For(CoverKind.Crater).qHi) * 0.5;
            c.Kind = kind;
            c.Quality = (spec.qLo + spec.qHi) * 0.5;
            c.Capacity = Math.Max(2, (int)JsMath.Round(c.Length / spec.metresPerMan));
            c.Wrecked = false; c.Breached = 0;
            c.Work = work; c.BuiltBy = side;
            st.Events.Add(new SimEvent { Kind = EventKind.WorkBuilt, Tick = st.Tick, Side = side, Id = c.Id, X = c.X, Z = c.Z, Rounds = (int)work });
            return c;
        }

        /// <summary>
        /// Is a man at z, in a trench that was built, beside its hole, on the earth thrown up round it? It shelters him there
        /// too: men use what they dug as they used the ground it was dug in (Fieldcraft.Dug). Only the climb asks: he
        /// climbs where the hole is, 0.9 m either side of its line.
        /// </summary>
        public static bool Brink(double z, Cover c) => c.Work != WorkKind.None && c.Kind == CoverKind.Trench && Math.Abs(z - c.Z) > 0.9;

        /// <summary>
        /// A side that is dug in is steadier: what it loses heart by, less WorkSteady for each work of its own that stands
        /// and is not in the enemy's hands, up to WorkSteadyMost of them. The one thing a work does for its side wherever the
        /// fight is, an attack's as well, which leaves its works behind it. 1 with nothing built.
        /// </summary>
        public static double Steady(SimState st, Side side)
        {
            if (!st.Works) return 1;
            int n = 0;
            for (int i = 0; i < st.Cover.Count && n < Tune.WorkSteadyMost; i++)
            {
                var c = st.Cover[i];
                if (c.Work != WorkKind.None && c.BuiltBy == side && !c.Wrecked && !(c.HeldBy.HasValue && c.HeldBy != side)) n++;
            }
            return n == 0 ? 1 : 1 - Tune.WorkSteady * n;
        }

        /// <summary>A map's cover with these built on it, as a match given them begins (MatchOptions.Built): for the view, which builds its world from it.</summary>
        public static List<Cover> On(MapDef map, IReadOnlyList<Work> built)
        {
            var st = new SimState { Works = true, Lanes = map.Lanes, HalfLength = map.HalfLength, UsSign = map.UsEast ? -1 : 1 };
            st.Cover.AddRange(map.Cover());
            if (built != null) for (int i = 0; i < built.Count; i++) Raise(st, built[i]);
            return st.Cover;
        }

        /// <summary>Works as one line of text, to tell one set of them from another and to give them to a tool: `us:Trench:1:-25`, comma between.</summary>
        public static string Write(IReadOnlyList<Work> built)
        {
            if (built == null) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < built.Count; i++)
            {
                var w = built[i];
                if (w.Ruined) continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(w.Side == Side.Us ? "us:" : "vc:").Append(w.Kind).Append(':').Append(w.Lane).Append(':').Append(w.X.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                if (w.Length > 0) sb.Append(':').Append(w.Length.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>The line Write writes, read back. What it cannot read it leaves out.</summary>
        public static List<Work> Read(string text)
        {
            var outv = new List<Work>();
            foreach (var one in (text ?? "").Split(','))
            {
                var p = one.Split(':');
                var inv = System.Globalization.CultureInfo.InvariantCulture; var num = System.Globalization.NumberStyles.Float;
                if (p.Length < 4 || !Enum.TryParse(p[1], true, out WorkKind kind) || !int.TryParse(p[2], out int lane) || !double.TryParse(p[3], num, inv, out double x)) continue;
                double length = 0;
                if (p.Length > 4) double.TryParse(p[4], num, inv, out length);
                outv.Add(new Work { Side = p[0] == "vc" ? Side.Vc : Side.Us, Kind = kind, Lane = lane, X = x, Length = length });
            }
            return outv;
        }

        /// <summary>Is the ground open where this work was, on its side's half?</summary>
        private static bool Fits(SimState st, Work w)
        {
            double dir = Combat.Advance(st, w.Side);
            return w.Length <= Tune.WorkLongest && w.X * dir <= 0 && Open(st, w);
        }

        /// <summary>Is the ground open there, whosever half it is on?</summary>
        public static bool Open(SimState st, Work w)
        {
            double half = w.Length * 0.5;
            if (Math.Abs(w.X) + half > st.HalfLength) return false;
            for (int i = 0; i < st.Cover.Count; i++)
            {
                var c = st.Cover[i];
                if (Math.Abs(c.Z - st.Lanes[w.Lane]) <= 4.5 && Math.Abs(c.X - w.X) < half + c.Length * 0.5) return false;
            }
            return true;
        }

        /// <summary>What has been built, as the match has it, what a bomb wrecked marked Ruined: what a campaign keeps.</summary>
        public static List<Work> Standing(SimState st)
        {
            var outv = new List<Work>();
            foreach (var c in st.Cover)
            {
                if (c.Work == WorkKind.None || !c.BuiltBy.HasValue) continue;
                int lane = 0;
                for (int l = 1; l < st.Lanes.Length; l++) if (Math.Abs(st.Lanes[l] - c.Z) < Math.Abs(st.Lanes[lane] - c.Z)) lane = l;
                outv.Add(new Work { Kind = c.Work, Side = c.BuiltBy.Value, Lane = lane, X = c.X, Length = c.Length, Ruined = c.Wrecked });
            }
            foreach (var b in st.Belts) outv.Add(new Work { Kind = b.Kind, Side = b.Side, Lane = b.Lane, X = b.X, Ruined = b.Open });
            foreach (var p in st.Posts) if (p.Built) outv.Add(new Work { Kind = WorkKind.Tower, Side = p.Side, Lane = p.Lane, X = p.X, Ruined = p.Fallen });
            return outv;
        }
    }
}
