using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>One piece of a map's cover: what it is, its lane, where along it, how far off the lane's middle, how long.</summary>
    public readonly struct MapPiece
    {
        public readonly CoverKind Kind;
        public readonly int Lane;
        public readonly double X, Dz, Length;
        public MapPiece(CoverKind k, int lane, double x, double dz, double length)
        { Kind = k; Lane = lane; X = x; Dz = dz; Length = length; }
    }

    /// <summary>A bridge (Rice Fields): the lane it carries over the river, from X0 to X1, and how wide its deck is.</summary>
    public sealed class Bridge
    {
        public int Lane;
        public double X0, X1, Width = 3.4;
    }

    /// <summary>Where a lane steps up (MatchOptions.Heights): from X on along it, the ground is Rise metres higher.</summary>
    public sealed class Step
    {
        public int Lane;
        public double X, Rise;
    }

    /// <summary>Where a lane crosses a river (MatchOptions.Water): from X0 to X1 a man on it is in water deep enough to swim.</summary>
    public sealed class Ford
    {
        public int Lane;
        public double X0, X1;
    }

    /// <summary>
    /// Where a map's trees stand thick enough to hide a man (MatchOptions.Strike: the Americans' napalm on the forest):
    /// x0 to x1 along the lanes, z0 to z1 across them.
    /// </summary>
    public sealed class Forest
    {
        public double X0, X1, Z0, Z1;
    }

    /// <summary>What of a forest has burned (MatchOptions.Strike): x0 to x1 of it, z0 to z1, from tick Lit on.</summary>
    public sealed class Burn
    {
        public double X0, X1, Z0, Z1;
        public int Lit;
    }

    /// <summary>A bridge as it stands in a match (MatchOptions.Water): its strength, fallen or not, and its rebuilding.</summary>
    public sealed class BridgeState
    {
        public int Id, Lane;
        public double X0, X1, Strength = Tune.BridgeStrength;
        public bool Fallen;
        /// <summary>Ticks of work done putting it back, and the squad doing it (-1: nobody).</summary>
        public int Work, Builder = -1;
    }

    /// <summary>
    /// A map, as data (PLAN §12.27, S1): where its cover is, the shape of
    /// the ground under it, the old shell holes away from the lanes, and the
    /// places up high a squad can be posted on.
    ///
    /// The firebase was the one map, written into <see cref="Map"/> as code.
    /// A second map needs it to be a thing that can be handed over: the
    /// simulation takes its cover, its bank and its posts from here, the
    /// ground takes its craters and banks, and the scene is built from the
    /// same. Its lanes are its own (<see cref="Lanes"/>: the firebase's two,
    /// <see cref="Tune.Lanes"/>, unless it says otherwise); the half-length is
    /// still the project's (<see cref="Tune.HalfLength"/>).
    /// </summary>
    public sealed class MapDef
    {
        public string Id, Name;
        /// <summary>Where each of its lanes runs across it (z), nearest the lens first: the firebase's two unless it has more (W2: Rice Fields' three).</summary>
        public double[] Lanes = Tune.Lanes;
        /// <summary>The theatre it is fought in (the view's art and rules for a country): the firebase's is the Central Highlands.</summary>
        public string Theatre = "highlands";
        public MapPiece[] Pieces = new MapPiece[0];
        /// <summary>The ground's shape: its folds, its track, the bank between the lanes.</summary>
        public GroundParams GroundShape = new GroundParams();
        /// <summary>The seed its crater holes are drawn from, and the old shell holes away from the lanes: how many, and the lines across the map they lie along.</summary>
        public int CraterSeed = 20260929;
        public int OldCraters = 9;
        public double[] OldCraterBandsZ = { 12.5, -12.5, -17.0 };
        public Post[] Posts = new Post[0];
        /// <summary>The Americans start at the east end and advance west (and the VC the other way): Rice Fields. False, as on the firebase: the west.</summary>
        public bool UsEast;
        /// <summary>Its bank's gaps are where its ground's would be turned end for end (Maps.Mirrored): sin(-x k + p) is sin(x k + pi - p).</summary>
        public bool BankMirrored;
        /// <summary>Its bridges (Rice Fields): none on the firebase.</summary>
        public Bridge[] Bridges = new Bridge[0];
        /// <summary>Where its lanes cross a river, measured from its ground (`simcs ground`): none on the firebase.</summary>
        public Ford[] Fords = new Ford[0];
        /// <summary>Where its lanes step up (its terraces, where their feet cross each lane): none on the firebase.</summary>
        public Step[] Steps = new Step[0];
        /// <summary>Its forests (MatchOptions.Strike's napalm on the forest): none on the firebase, where the jungle is behind the lanes.</summary>
        public Forest[] Forests = new Forest[0];
        /// <summary>Its hills (LZ X-Ray, PLAN §12.85): the simulation's heights (Heights, Slopes); the ground draws GroundShape's, the same unless the map is turned end for end. None on the firebase.</summary>
        public Hill[] Hills = new Hill[0];
        /// <summary>The Americans' base at their end, its compound, its wire and its trucks (the firebase, Rice Fields); none at a landing zone.</summary>
        public bool Base = true;
        /// <summary>
        /// The view's, for a map whose ground climbs (Rice Fields): the camera rises and falls with the lanes' ground as
        /// it pans, so high ground is framed as low ground is; and it looks CameraDrop degrees further down, the lanes
        /// higher in the frame, clear of the cards along the bottom (the owner, 2026-10-15: "the lanes are too close to
        /// the HUD ... giving proper space where needed").
        /// </summary>
        public bool CameraRides;
        public double CameraDrop;
        /// <summary>
        /// The view's: metres the battle view's eye is raised over the authored one, looking down by as much more as keeps
        /// the lanes where they were in the picture. A hill between the near lane and the far one hides the far lane from
        /// a camera five metres up (LZ X-Ray: the owner, 2026-12-04, "we cant really see the line, so elevate it more to
        /// get that perspective"). 0: the authored height.
        /// </summary>
        public double CameraLift;
        /// <summary>
        /// The view's: metres the battle view's eye stands further back than the authored one, with CameraLift. A higher eye
        /// sees the near lane and the far one further apart in the picture, and on a hill they no longer fit between the
        /// cards and the top bar (HudTests' rule of the lanes); a little further back they do. 0: the authored distance.
        /// </summary>
        public double CameraBack;
        /// <summary>
        /// The view's, for a map with a hill on its lanes (LZ X-Ray): the camera rides at the middle of the lowest ground of
        /// the near lane and the highest of the back lane in the picture, not at their average, so a hill's foot and its
        /// top are both clear of the bars from wherever it is looked at (HudTests' rule of the lanes; the average rode up
        /// the knoll and its foot went under the cards).
        /// </summary>
        public bool CameraFits;
        /// <summary>Where its helicopters set down (x), the landing zone (MatchOptions.AirCav: LZ X-Ray); NaN: it has none, and its squads walk on.</summary>
        public double Lz = double.NaN;
        /// <summary>How far it runs each way along x from its middle (The Razorback's 34, PLAN §12.151; every other map the project's 45).</summary>
        public double HalfLength = Tune.HalfLength;
        /// <summary>MatchOptions.Terraces: each lane's height over the lowest (null: all level), and the walls between them.</summary>
        public double[] LaneRise;
        public TerraceWall[] Walls = new TerraceWall[0];
        /// <summary>MatchOptions.Screens: its rocks and bamboo stands.</summary>
        public SightScreen[] Screens = new SightScreen[0];
        /// <summary>MatchOptions.Rally: squads muster at the ground their side holds (true: The Razorback), and at these caves.</summary>
        public bool Rally;
        public Cave[] Caves = new Cave[0];

        /// <summary>
        /// The map's cover, in order from the Americans' end (x order on the firebase), ids assigned. A fresh copy each
        /// call. (From their end so that a map turned end for end gives each piece the id it had: where two choices tie,
        /// the lower id is taken, and that should not depend on which end a side starts from.)
        /// </summary>
        public List<Cover> Cover()
        {
            var list = new List<Cover>(Pieces.Length);
            foreach (var p in Pieces)
            {
                var spec = CoverSpec.For(p.Kind);
                list.Add(new Cover
                {
                    Kind = p.Kind,
                    X = p.X,
                    Z = Lanes[p.Lane] + p.Dz,
                    Length = p.Length,
                    Capacity = Math.Max(2, (int)JsMath.Round(p.Length / spec.metresPerMan)),
                    // Mid-range for the kind: a fixed map has no roll to make.
                    Quality = (spec.qLo + spec.qHi) * 0.5,
                });
            }
            if (UsEast) list.Sort((a, b) => b.X.CompareTo(a.X));
            else list.Sort((a, b) => a.X.CompareTo(b.X));
            for (int i = 0; i < list.Count; i++) list[i].Id = i;
            return list;
        }

        /// <summary>The places up high a squad can be posted on (MatchOptions.Vantage). A fresh copy each call.</summary>
        public List<Post> PostList()
        {
            var list = new List<Post>(Posts.Length);
            foreach (var p in Posts) list.Add(p.Clone());
            return list;
        }

        /// <summary>
        /// Every crater in the ground: the crater cover's own holes, strung
        /// along each piece's length, plus a scatter of old ones away from the
        /// lanes so the shelling reads as having happened to the whole valley
        /// and not only where men happen to fight.
        /// </summary>
        public List<Crater> Craters() => Craters(null);

        /// <summary>The same with the cover as it stands (Works.On: what a side built is no shell hole now). The rest lie where they lay.</summary>
        private List<Crater> Craters(IReadOnlyList<Cover> stands)
        {
            var outv = new List<Crater>();
            var rng = new Rng(CraterSeed).Fork("craters");
            foreach (var c in Cover())
            {
                if (c.Kind != CoverKind.Crater) continue;
                int n = Math.Max(1, (int)Math.Ceiling(c.Length / 3.2));
                for (int i = 0; i < n; i++)
                {
                    double t = n == 1 ? 0.5 : (double)i / (n - 1);
                    double r = rng.Range(1.5, 2.2);
                    var hole = new Crater
                    {
                        X = c.X - c.Length * 0.5 + r + t * (c.Length - 2 * r),
                        Z = c.Z + rng.Range(-0.6, 0.6),
                        R = r,
                        Depth = r * rng.Range(0.26, 0.34),
                    };
                    if (stands == null || stands[c.Id].Kind == CoverKind.Crater) outv.Add(hole);
                }
            }
            // Old shell holes out of the way of the lanes: behind the near lane,
            // on the track shoulders, and in the scrub before the treeline.
            for (int i = 0; i < OldCraters && OldCraterBandsZ.Length > 0; i++)
            {
                double z = OldCraterBandsZ[i % OldCraterBandsZ.Length] + rng.Range(-1.5, 1.5);
                double r = rng.Range(1.2, 2.6);
                outv.Add(new Crater
                {
                    X = rng.Range(-60, 60), Z = z, R = r, Depth = r * rng.Range(0.18, 0.28),
                });
            }
            return outv;
        }

        /// <summary>
        /// Earth banks the ground raises for berm cover: long low mounds along
        /// the lane, so a man told to get behind a berm has one to get behind.
        /// </summary>
        public List<Mound> Mounds() => Mounds(Cover());

        private static List<Mound> Mounds(IReadOnlyList<Cover> stands)
        {
            var outv = new List<Mound>();
            foreach (var c in stands)
            {
                if (c.Kind != CoverKind.Berm) continue;
                outv.Add(new Mound { X = c.X, Z = c.Z - 1.1, Length = c.Length, Height = 0.75, Width = 1.4 });
            }
            return outv;
        }

        /// <summary>The trench cover, dug into the ground: deep enough that a standing man shows from the chest up.</summary>
        public List<Trench> Trenches() => Trenches(Cover());

        private static List<Trench> Trenches(IReadOnlyList<Cover> stands)
        {
            var outv = new List<Trench>();
            foreach (var c in stands)
            {
                if (c.Kind != CoverKind.Trench) continue;
                outv.Add(new Trench { X = c.X, Z = c.Z, Length = c.Length, Depth = 1.05, Width = 1.3 });
            }
            return outv;
        }

        public Ground Ground() => new Ground(GroundShape, Craters(), Mounds(), Trenches(), Decks());

        /// <summary>The ground with its cover as it stands (Works.On): what was built on it dug into it.</summary>
        public Ground Ground(IReadOnlyList<Cover> stands) => new Ground(GroundShape, Craters(stands), Mounds(stands), Trenches(stands), Decks());

        /// <summary>
        /// The ground made what a match has made of it: its cover as it stands, and the works being dug as far as they are, the
        /// hole or the bank a trench is dug through going as the trench comes. (A roof digs nothing.)
        /// </summary>
        public void Reshape(Ground g, IReadOnlyList<Cover> stands, IReadOnlyList<DigWork> digs)
        {
            var trenches = Trenches(stands);
            // (A position's holes and its bank are found again by where they lie: Craters, Mounds.)
            var craters = Craters(stands);
            var mounds = Mounds(stands);
            foreach (var d in digs)
            {
                if (d.Kind != WorkKind.Trench || d.Done <= 0) continue;
                double part = Math.Min(1, (double)d.Done / Digging.Whole(d.Kind));
                for (int i = 0; i < craters.Count; i++)
                {
                    var c = craters[i];
                    if (d.Cover < 0 || Math.Abs(c.X - d.X) > d.Length * 0.5 || Math.Abs(c.Z - d.Z) > 0.61) continue;
                    c.Depth *= 1 - part; craters[i] = c;
                }
                for (int i = 0; i < mounds.Count; i++)
                {
                    var b = mounds[i];
                    if (d.Cover < 0 || b.X != d.X || Math.Abs(b.Z + 1.1 - d.Z) > 1e-6) continue;
                    b.Height *= 1 - part; mounds[i] = b;
                }
                trenches.Add(new Trench { X = d.X, Z = d.Z, Length = d.Length, Depth = 1.05 * part, Width = 1.3 });
            }
            g.Reshape(craters, mounds, trenches);
        }

        /// <summary>Its bridges' decks, for whoever walks on them.</summary>
        public List<BridgeDeck> Decks()
        {
            var outv = new List<BridgeDeck>();
            foreach (var b in Bridges) outv.Add(new BridgeDeck { X0 = b.X0, X1 = b.X1, Z = Lanes[b.Lane], Width = b.Width });
            return outv;
        }

        /// <summary>
        /// The bank between the lanes, as the simulation needs it (Gunnery): where it runs, how high, and
        /// where along it its gaps fall. The same bank the ground is built with: its offset is the fifth draw
        /// of the ground's own stream.
        /// </summary>
        public (double z, double height, double phase) Bank()
        {
            double o = BankOffset();
            return (GroundShape.BermZ, GroundShape.BermHeight, BankMirrored ? Math.PI - o : o);
        }

        /// <summary>The banks between its lanes beyond the first (GroundParams.MoreBermZ), as the simulation needs them: none on the firebase.</summary>
        public (double Z, double Height, double Phase)[] MoreBanks()
        {
            var more = GroundShape.MoreBermZ;
            var outv = new (double, double, double)[more.Length];
            double o = BankOffset();
            for (int i = 0; i < more.Length; i++)
            {
                double ph = o + GroundParams.MoreBermShift * (i + 1);
                outv[i] = (more[i], GroundShape.BermHeight, BankMirrored ? Math.PI - ph : ph);
            }
            return outv;
        }

        /// <summary>The ground's offset for its banks' gaps: the fifth draw of its own stream.</summary>
        private double BankOffset()
        {
            var rng = new Rng(GroundShape.Seed);
            double o = 0;
            for (int i = 0; i < 5; i++) o = rng.Range(-800, 800);
            return o;
        }
    }

    /// <summary>The maps there are: the firebase, and Rice Fields (being built, PLAN Rice Fields).</summary>
    public static class Maps
    {
        /// <summary>
        /// The firebase as it was until PLAN §12.124, with two lanes: the ground every pinned `hash ... map` line was
        /// recorded on (Map.Cover() and the rest read it), and the map a match without one falls back to. Nobody plays it.
        /// The firebase in the Central Highlands, 1965. Authored, not rolled per seed: the brief asks for "one
        /// map, built as well as a map can be built", and a map can only be built (lit, planted, dressed) if it
        /// holds still. The two lanes are meant to play differently, and the list says why: the near lane is the
        /// firebase's own ground, dug in and built up; the far lane is the track verge and the treeline edge,
        /// where the only cover is what the fighting left. West is the firebase (US, advancing +x); east, the jungle.
        /// </summary>
        public static readonly MapDef FirebaseTwoLanes = new MapDef
        {
            Id = "firebase-two", Name = "THE FIREBASE",
            // The near lane's ground was at the cards' top edge, and under it at the lane's ends (PLAN §12.84: 11% of the
            // screen up at its lowest, the cards' bar 14 to 14.5%): looking 1.4 degrees further down puts it 3.8% clear.
            CameraDrop = 3.5,
            // The fight framed nearer and from higher (audit item 1, PLAN §12.105): 8 m in, 4 m up, and 3.5 degrees down in
            // place of 1.4. A standing man at x 0 on the near lane 116 px tall at 1843 x 1000 and on the far lane 86 became
            // 140 and 98; the jungle a band over the lanes, not four fifths of the picture. The near lane's end at x 51 is
            // then 3.9% of the screen over the cards at 2592 x 1370 (HudTests' rule: 3%).
            CameraBack = -8, CameraLift = 4,
            Pieces = new[]
            {
            // --- near lane: the firebase and the ground in front of it --------
            new MapPiece(CoverKind.Sandbag, Map.Near, -39.0, 0.8, 7.0),    // perimeter revetment
            new MapPiece(CoverKind.Bunker, Map.Near, -31.5, 1.2, 4.0),     // the firebase bunker
            new MapPiece(CoverKind.Trench, Map.Near, -23.0, 0.4, 12.0),    // forward trench
            new MapPiece(CoverKind.Sandbag, Map.Near, -13.5, -0.6, 6.0),   // listening post
            new MapPiece(CoverKind.Berm, Map.Near, -3.5, 0.9, 9.0),
            new MapPiece(CoverKind.Crater, Map.Near, 6.5, -0.8, 6.0),
            new MapPiece(CoverKind.Trench, Map.Near, 16.0, 0.6, 8.0),      // an old line, half fallen in
            new MapPiece(CoverKind.Berm, Map.Near, 26.5, -0.4, 9.0),
            new MapPiece(CoverKind.Crater, Map.Near, 36.5, 0.5, 6.0),

            // --- far lane: the track verge and the treeline edge ---------------
            new MapPiece(CoverKind.Berm, Map.Far, -36.0, 0.6, 12.0),
            new MapPiece(CoverKind.Crater, Map.Far, -25.0, -0.5, 6.0),
            new MapPiece(CoverKind.Berm, Map.Far, -13.0, 0.8, 11.0),
            new MapPiece(CoverKind.Crater, Map.Far, -2.0, -0.7, 7.0),
            new MapPiece(CoverKind.Berm, Map.Far, 9.0, 0.3, 10.0),
            new MapPiece(CoverKind.Crater, Map.Far, 19.5, -0.4, 5.0),
            new MapPiece(CoverKind.Trench, Map.Far, 29.0, 0.7, 8.0),       // VC-dug fighting positions
            new MapPiece(CoverKind.Berm, Map.Far, 39.0, -0.2, 10.0),
        },
            // The watchtower: inside the wire behind the far lane, its platform 8.45 m up and its ladder up the
            // front (where WorldDressing stands it, and as tools/blender/plant_bake.py builds it). The Americans'.
            Posts = new[]
            {
                new Post { Id = 0, Name = "WATCHTOWER", Side = Side.Us, X = Map.TowerX, Z = Map.TowerZ, Height = 8.45, FootX = Map.TowerX, FootZ = Map.TowerZ + 0.45, Lane = Map.Far },
            },
        };

        /// <summary>
        /// The firebase, with its third lane (PLAN §12.68, §12.124; the owner, 2026-10-22: "add a third lane to the first
        /// map"): the two lanes it always had, and a back lane 13 m behind the far one, as on Rice Fields, with a bank
        /// between them. The back lane runs past the base's rear, outside its wall, and along the scrub under the treeline
        /// to the VC's end: the base's mortar pit and its rear trench at the Americans' end, a spoil bank, then what the
        /// shelling and the jungle left (shell holes, fallen trees), and the VC's spider holes dug in at the treeline.
        /// </summary>
        public static readonly MapDef Firebase = new MapDef
        {
            Id = "firebase", Name = "THE FIREBASE",
            CameraDrop = FirebaseTwoLanes.CameraDrop, CameraBack = FirebaseTwoLanes.CameraBack, CameraLift = FirebaseTwoLanes.CameraLift,
            Lanes = new[] { 7.0, -6.0, -19.0 },
            Pieces = Join(FirebaseTwoLanes.Pieces, new[]
            {
                // --- back lane: behind the base, and along the treeline (§12.124) ---
                new MapPiece(CoverKind.Sandbag, Map.Back, -37.5, 0.6, 6.0),    // the base's mortar pit, sandbagged
                new MapPiece(CoverKind.Trench, Map.Back, -27.0, 0.4, 9.0),     // the rear trench
                new MapPiece(CoverKind.Berm, Map.Back, -16.0, 0.7, 9.0),       // the spoil bank, from digging it
                new MapPiece(CoverKind.Crater, Map.Back, -5.5, -0.5, 6.0),     // shell holes
                new MapPiece(CoverKind.Berm, Map.Back, 5.0, -0.6, 10.0),       // fallen trees in the scrub
                new MapPiece(CoverKind.Crater, Map.Back, 15.5, 0.4, 5.0),
                new MapPiece(CoverKind.Berm, Map.Back, 24.5, -0.4, 9.0),       // logs and brush at the treeline's edge
                new MapPiece(CoverKind.Trench, Map.Back, 34.0, -0.5, 8.0),     // VC spider holes, dug in under the trees
            }),
            // (The bank behind the far lane, as the first is behind the near one, and as on Rice Fields; the old shell holes
            // that lay along the back lane's line moved back into the jungle's edge.)
            GroundShape = new GroundParams { MoreBermZ = new[] { -9.6 } },
            OldCraterBandsZ = new[] { 12.5, -12.5, -27.0 },
            Posts = FirebaseTwoLanes.Posts,
        };

        private static MapPiece[] Join(MapPiece[] a, MapPiece[] b)
        {
            var outv = new MapPiece[a.Length + b.Length];
            a.CopyTo(outv, 0);
            b.CopyTo(outv, a.Length);
            return outv;
        }

        /// <summary>
        /// Rice Fields, the lowlands, 1966 (the owner, 2026-10-15; PLAN, Rice Fields): the VC come out of the forest in the
        /// west; in the middle a river crosses both lanes, the near lane over a timber bridge and the far lane through the
        /// water; east of it the paddies step up, dike by dike, to an American base on the top step. The near lane is the
        /// bridge's: a VC position at the forest's edge and another at the west bank, the bridgehead on the east bank, the
        /// paddies, the base. The far lane fords: a VC trench in the treeline, the reeds on the west bank, the east bank's
        /// dike, a sluice gate, the base's wall, and the base's watchtower behind it. The back lane (W2, 2026-10-19), 13 m
        /// behind the far one with a bank between them, has the second bridge: a VC position and fallen trees in the forest,
        /// a trench short of the bridge, the second bridgehead on the first step, a sluice gate, shell holes, a dike, the
        /// base's south wall and its back trench.
        /// </summary>
        public static readonly MapDef RiceFields = new MapDef
        {
            Id = "ricefields", Name = "RICE FIELDS", Theatre = "lowlands", UsEast = true, CameraRides = true,
            // (3.6 until PLAN §12.84, which took the lanes' rule at 16:9 with the camera every 2 m: on the terraces, the
            // camera risen with them, the lower paddies at the view's left edge were 4.0% of the screen under the cards at
            // 2592 x 1370, and 1.5% at 1920 x 1080. At 5.1 they are 3.9% and 6.3% over them.)
            CameraDrop = 5.45,
            // Nearer (audit item 1, PLAN §12.105): 5 m in and 5.45 degrees down. A standing man at x 0 on the three lanes
            // 113, 85 and 68 px tall at 1843 x 1000 became 130, 94 and 73. What holds it: the back lane on the top step at
            // x 34 is 3.4% of the screen under the top bar at 2592 x 1370, the near lane at x 13 3.6% over the cards.
            CameraBack = -5, CameraLift = 0,
            // Three lanes (W2, the owner 2026-10-17: "a third lane for this map ... behind, second bridge"): the near lane over
            // the first bridge, the far lane through the water, and the back lane, 13 m behind it, over a second bridge.
            Lanes = new[] { 7.0, -6.0, -19.0 },
            Pieces = new[]
            {
                // --- near lane: over the bridge, and up the steps -------------------
                new MapPiece(CoverKind.Trench, Map.Near, -36.0, 0.5, 9.0),     // a VC position of logs and earth in the forest
                new MapPiece(CoverKind.Berm, Map.Near, -25.0, 0.8, 8.0),       // fallen trees at the forest's edge
                new MapPiece(CoverKind.Trench, Map.Near, -19.0, 0.4, 6.0),     // dug in short of the bridge's ramp
                new MapPiece(CoverKind.Sandbag, Map.Near, 12.3, -0.6, 4.4),    // the bridgehead, behind the first step's dike
                new MapPiece(CoverKind.Berm, Map.Near, 16.6, 0.9, 2.8),        // the second step's dike
                new MapPiece(CoverKind.Crater, Map.Near, 23.6, -0.5, 4.0),     // shell holes, full of water
                new MapPiece(CoverKind.Sandbag, Map.Near, 29.3, 0.8, 4.4),     // bags along the fourth step's dike
                new MapPiece(CoverKind.Sandbag, Map.Near, 35.0, 0.8, 4.0),     // the base's revetment, at the top
                new MapPiece(CoverKind.Bunker, Map.Near, 40.5, 1.2, 4.0),      // the base's bunker

                // --- far lane: through the water, and up the steps ------------------
                new MapPiece(CoverKind.Berm, Map.Far, -34.0, 0.6, 10.0),       // logs in the forest
                new MapPiece(CoverKind.Trench, Map.Far, -22.0, 0.7, 9.0),      // a VC trench at the treeline
                new MapPiece(CoverKind.Berm, Map.Far, -12.5, -0.4, 5.0),       // the reeds and the west bank
                new MapPiece(CoverKind.Berm, Map.Far, 8.4, 0.5, 3.2),          // the first step's dike, over the east bank
                new MapPiece(CoverKind.Sandbag, Map.Far, 17.6, -0.6, 3.6),     // the sluice gate
                new MapPiece(CoverKind.Crater, Map.Far, 24.7, 0.4, 3.0),
                new MapPiece(CoverKind.Sandbag, Map.Far, 29.4, -0.3, 4.4),     // bags along the fourth step's dike
                new MapPiece(CoverKind.Sandbag, Map.Far, 35.0, -0.3, 4.0),     // the base's wall

                // --- back lane: over the second bridge, and up the steps (W2) --------
                new MapPiece(CoverKind.Trench, Map.Back, -37.0, 0.4, 8.0),     // a VC position in the forest
                new MapPiece(CoverKind.Berm, Map.Back, -28.0, 0.7, 7.0),       // fallen trees at the forest's edge
                new MapPiece(CoverKind.Trench, Map.Back, -21.0, 0.4, 6.0),     // dug in short of the second bridge's ramp
                new MapPiece(CoverKind.Sandbag, Map.Back, 10.6, -0.5, 4.0),    // the second bridgehead, on the first step
                new MapPiece(CoverKind.Sandbag, Map.Back, 16.0, -0.4, 3.0),    // a sluice gate behind the second step's dike
                new MapPiece(CoverKind.Crater, Map.Back, 24.5, 0.4, 3.0),      // shell holes in the third step
                new MapPiece(CoverKind.Berm, Map.Back, 29.8, 0.6, 3.0),        // the fourth step's dike
                new MapPiece(CoverKind.Sandbag, Map.Back, 35.8, 0.6, 4.0),     // the base's south wall
                new MapPiece(CoverKind.Trench, Map.Back, 41.0, 0.3, 6.0),      // the base's back trench
            },
            // The river between x -7 and 3, cut deep (its water 1.25 m under its banks); the paddies' four steps from 8 to
            // 34, each 1.1 m over the last, their edges winding; the base on the top step, 5.5 m up. Flatter ground than
            // the highlands', and a raised path along it where the firebase has its track. (The steps' feet at the near
            // lane: 9.7, 15.1, 20.6, 26.8 and 32.9; at the far lane 6.4, 15.6, 22.8, 26.6 and 32.9: the cover is on them.)
            GroundShape = new GroundParams
            {
                Seed = 20261015, FoldHeight = 0.5, TrackCut = -0.16, RutDepth = 0.04, TrackWander = 1.6, BermHeight = 0.7,
                FarRise = 3.2, FarRiseScale = 48,
                RiverX0 = -7, RiverX1 = 3, RiverWater = -1.25, RiverBed = -2.3,
                PaddyX0 = 8, PaddyX1 = 34, PaddyStep = 6.5, PaddyRise = 1.1, PaddyWave = 2.2, PaddyFlood = 0.16,
                DeckRise = 0.9, RampLength = 5,
                // (The bank behind the far lane, as the first is behind the near one; the paddies wide enough for the back lane.)
                MoreBermZ = new[] { -9.6 }, PaddyMidZ = -4.5, PaddyHalfZ = 22,
            },
            OldCraters = 4, OldCraterBandsZ = new[] { 13.5, -28.0 },
            Bridges = new[] { new Bridge { Lane = Map.Near, X0 = -9.4, X1 = 5.4 }, new Bridge { Lane = Map.Back, X0 = -11.2, X1 = 3.6 } },
            // Where its water is half a metre deep or more on each lane (`simcs ground ricefields`, 2026-10-16).
            Fords = new[] { new Ford { Lane = Map.Near, X0 = -5.75, X1 = 1.75 }, new Ford { Lane = Map.Far, X0 = -7.0, X1 = 0.5 }, new Ford { Lane = Map.Back, X0 = -7.75, X1 = -0.25 } },
            // The VC's forest, west of the river (WorldDressing.Forest plants it from the bank 6.5 m back): both lanes run
            // out of it.
            Forests = new[] { new Forest { X0 = -45, X1 = -14, Z0 = -26, Z1 = 12 } },
            // The paddies' steps, each 1.1 m, where their feet cross the lanes (GroundShape's PaddyX0, PaddyStep, PaddyWave).
            Steps = new[]
            {
                new Step { Lane = Map.Near, X = 9.69, Rise = 1.1 }, new Step { Lane = Map.Near, X = 15.11, Rise = 1.1 }, new Step { Lane = Map.Near, X = 20.64, Rise = 1.1 },
                new Step { Lane = Map.Near, X = 26.76, Rise = 1.1 }, new Step { Lane = Map.Near, X = 32.91, Rise = 1.1 },
                new Step { Lane = Map.Far, X = 6.36, Rise = 1.1 }, new Step { Lane = Map.Far, X = 15.63, Rise = 1.1 }, new Step { Lane = Map.Far, X = 22.82, Rise = 1.1 },
                new Step { Lane = Map.Far, X = 26.6, Rise = 1.1 }, new Step { Lane = Map.Far, X = 32.87, Rise = 1.1 },
                new Step { Lane = Map.Back, X = 7.30, Rise = 1.1 }, new Step { Lane = Map.Back, X = 13.69, Rise = 1.1 }, new Step { Lane = Map.Back, X = 20.95, Rise = 1.1 },
                new Step { Lane = Map.Back, X = 29.44, Rise = 1.1 }, new Step { Lane = Map.Back, X = 34.24, Rise = 1.1 },
            },
            Posts = new[]
            {
                // (Bamboo, its deck 6.03 m up, not the timber tower's 8.45: the base stands 5.5 m over the river already, and its
                // men stay clear of the minimap. tools/blender/lowlands_mesh.py.)
                new Post { Id = 0, Name = "WATCHTOWER", Side = Side.Us, X = -Map.TowerX, Z = Map.TowerZ, Height = 6.03, FootX = -Map.TowerX, FootZ = Map.TowerZ + 0.45, Lane = Map.Far },
            },
        };

        /// <summary>
        /// LZ X-Ray's hills: the knoll, 5 m high, its crest at x -20 where the Americans open, the far lane over its top and
        /// the near lane over its shoulder (4.2 m), falling away toward the lens so the ground in front of the near lane does
        /// not stand up in front of the lanes; and the foot of the Chu Pong massif rising out of the map at the North
        /// Vietnamese end, 7 m up at its edge, 3.7 where they open. Between them the creek bed and a saddle. The same arrays
        /// are the ground's.
        /// (The crest was first at x 6, then at -6: each time the North Vietnamese, who open 27 m from the middle as the
        /// Americans do, came onto it first, and shot down at the Americans on its slope: 50, then 24 of 192. The knoll was
        /// 6 m and the mountain 11 m and 60 to its foot: with the knoll's foot and its top in one picture, or the saddle and
        /// the mountain's slope, one of them was under the cards or the top bar however the camera rode, HudTests' rule of
        /// the lanes. 5 m is what the picture holds with the lanes clear of both.)
        /// <summary>LZ X-Ray's battle view, raised so the far lane is seen over the knoll, and back so both lanes fit (MapDef.CameraLift, CameraBack).</summary>
        /// (PLAN §12.105 tried it nearer, for bigger men: 4 m in, the back lane over the knoll, seen from x -16, was 0.9% of
        /// the screen under the top bar at 2592 x 1370, and looking less far down to clear it puts the near lane on the
        /// cards. It holds no nearer than this.)
        private const double LzXRayLift = 12.0, LzXRayBack = 10.0;

        private static readonly Hill[] XRayHills =
        {
            new Hill { X = -20, Z = -4, Height = 5.0, HalfX = 22, HalfZ = 22 },
            new Hill { X = 95, Z = -20, Height = 9, HalfX = 100, HalfZ = 120 },
        };

        /// <summary>
        /// LZ X-Ray, the Ia Drang valley, 14 November 1965 (PLAN §12.85; the owner, 2026-11-26: "focusing on elevation
        /// (maybe a hill), where you can climb"). The Americans hold the knoll, six metres up, with the landing zone's
        /// clearing behind it at their end (short grass, the command post's termite hill): foxholes and termite mounds on
        /// its back slope, its crest and its front slope. The crest sees both ways and hides each side's foot from the
        /// other. At its foot the dry creek bed crosses both lanes, the line between them. Past it a saddle, and the North
        /// Vietnamese end climbing the foot of Chu Pong into the forest, their fighting holes and logs on the slope. No
        /// base: a landing zone. The near lane is C Company's side, the south; the far lane B Company's and A Company's.
        /// </summary>
        public static readonly MapDef LzXRay = new MapDef
        {
            Id = "lzxray", Name = "LZ X-RAY", Base = false, CameraRides = true, CameraFits = true, CameraDrop = 5.8, CameraLift = LzXRayLift, CameraBack = LzXRayBack,
            // The clearing the Hueys set down in, between the command post's termite hill and the knoll's back slope.
            Lz = -34,
            Pieces = new[]
            {
                // --- near lane: C Company's side, the south --------------------------
                new MapPiece(CoverKind.Bunker, Map.Near, -40.0, 1.0, 4.0),     // the command post's termite hill, in the clearing
                new MapPiece(CoverKind.Sandbag, Map.Near, -30.0, -0.6, 3.6),   // a termite mound on the knoll's back slope
                new MapPiece(CoverKind.Trench, Map.Near, -21.0, 0.4, 7.0),     // foxholes on the crest
                new MapPiece(CoverKind.Sandbag, Map.Near, -12.0, 0.6, 3.6),    // a termite mound on the front slope
                new MapPiece(CoverKind.Trench, Map.Near, -2.0, 0.4, 9.0),      // the dry creek bed, at the knoll's foot
                new MapPiece(CoverKind.Berm, Map.Near, 9.0, -0.4, 8.0),        // a fallen tree in the saddle
                new MapPiece(CoverKind.Sandbag, Map.Near, 18.0, 0.6, 3.6),     // a termite mound on the mountain's foot
                new MapPiece(CoverKind.Trench, Map.Near, 28.0, 0.6, 8.0),      // fighting holes at the treeline
                new MapPiece(CoverKind.Berm, Map.Near, 38.0, 0.3, 9.0),        // logs in the forest, up the slope

                // --- far lane: B Company's side, the north, and A Company along the creek bed
                new MapPiece(CoverKind.Trench, Map.Far, -38.0, 0.6, 8.0),      // the recon platoon's foxholes, in the clearing
                new MapPiece(CoverKind.Trench, Map.Far, -28.0, 0.5, 6.0),      // B Company's foxholes on the back slope
                new MapPiece(CoverKind.Sandbag, Map.Far, -19.0, -0.4, 4.4),    // the big termite mound on the crest
                new MapPiece(CoverKind.Trench, Map.Far, -10.0, 0.5, 6.0),      // foxholes on the front slope
                new MapPiece(CoverKind.Trench, Map.Far, 0.0, 0.4, 9.0),        // the dry creek bed, A Company's line
                new MapPiece(CoverKind.Sandbag, Map.Far, 10.0, 0.6, 3.6),      // a termite mound in the saddle
                new MapPiece(CoverKind.Berm, Map.Far, 20.0, 0.7, 8.0),         // a fallen tree on the mountain's foot
                new MapPiece(CoverKind.Trench, Map.Far, 30.0, 0.7, 8.0),       // fighting holes at the treeline
                new MapPiece(CoverKind.Berm, Map.Far, 40.0, -0.2, 10.0),       // logs in the forest
            },
            // The highlands' ground, quieter in the clearing (flattened by the rotors) and without the firebase's track.
            GroundShape = new GroundParams
            {
                Seed = 19651114, FoldHeight = 0.7, TrackCut = 0, TrackPaint = 0, RutDepth = 0, TrackWander = 1.0, BermHeight = 0.7,
                FarRise = 2.0, FarRiseScale = 60, Hills = XRayHills,
                // Worn: paths trodden to mud along the lanes, leaf litter, mud and puddles (the view's).
                Wear = 1, PathZ = Tune.Lanes,
            },
            Hills = XRayHills,
            OldCraters = 5, OldCraterBandsZ = new[] { 13.5, -14.0 },
            // The forest at the North Vietnamese end, up the mountain's foot (Strike's napalm can burn it).
            Forests = new[] { new Forest { X0 = 16, X1 = 45, Z0 = -26, Z1 = 12 } },
        };

        /// <summary>
        /// The Razorback's gully: a dry cut across the near lane at x 9.5, 1.5 m deep and 7 m across, a hollow where a hill
        /// would be a rise (Slopes.At sums it). The far and back lanes cross it on bridges, the footbridge and the rope
        /// bridge, which the simulation has as level ground (the view draws the cut under them).
        /// </summary>
        private static readonly Hill[] RazorbackHills =
        {
            new Hill { X = 9.5, Z = 6, Height = -1.5, HalfX = 3.5, HalfZ = 9 },
        };

        /// <summary>
        /// The Razorback, Quang Tri, September 1966 (PLAN §12.151; the owner, 2026-12-12: "a new map with more hills ... with
        /// the new 3d player view in mind ... faster action, cant see players from miles away, closer quarters combat,
        /// quicker respawns"). A karst ridge with caves held by the PAVN, its slope cut into terraces, a lane on each: the
        /// near lane the paddy trail at the foot (0 m), the far lane the trench terrace (1.6 m), the back lane the cliff path
        /// under the rock (3.2 m), with a wall of earth and logs between each two and log stairs through it. Along the lanes
        /// the ground steps up four times, 1.1 m each, from the Marines' end in the west to the caves in the east. 68 m long,
        /// not 90.
        ///
        /// Six parts, west to east: the paddy foot (the Marines' end), the lower steps (a burnt hamlet), the banyan (the
        /// bunker under the tree, the middle), the gully (down and up on the near lane; the footbridge on the far, the rope
        /// bridge on the back), the works (two PAVN lines, the second behind a step), and the karst (the cliff, its three
        /// cave mouths, an L-bunker, the cave HQ and a bamboo watchtower).
        ///
        /// Each lane's sight is broken every 15 to 20 m: bamboo stands on the trail (sight only), boulders beside it (sight
        /// and rounds), the walls between the lanes. Squads muster at the ground their side holds (Rally), and the PAVN from
        /// their caves.
        /// </summary>
        public static readonly MapDef Razorback = new MapDef
        {
            Id = "razorback", Name = "THE RAZORBACK", Theatre = "highlands", Base = false, HalfLength = 34,
            CameraRides = true, CameraFits = true, CameraDrop = 5.8, CameraLift = 6, CameraBack = 2,
            Lanes = new[] { 6.0, -5.0, -16.0 },
            LaneRise = new[] { 0.0, 1.6, 3.2 },
            Walls = new[]
            {
                new TerraceWall { Z = 0.5, Stairs = new[] { -24.0, -11.0, 2.0, 18.0 } },
                new TerraceWall { Z = -10.5, Stairs = new[] { -20.0, -6.0, 4.0, 24.0 } },
            },
            Pieces = new[]
            {
                // --- near lane: the paddy trail, at the foot ------------------------
                new MapPiece(CoverKind.Sandbag, Map.Near, -29.0, 0.6, 4.0),    // rice sacks at the paddy's edge
                new MapPiece(CoverKind.Berm, Map.Near, -21.0, 0.8, 6.0),       // a paddy dike
                new MapPiece(CoverKind.Crater, Map.Near, -13.0, -0.5, 5.0),    // shell holes
                new MapPiece(CoverKind.Trench, Map.Near, -3.0, 0.5, 8.0),      // a zigzag trench under the banyan
                new MapPiece(CoverKind.Berm, Map.Near, 12.5, 0.6, 3.0),        // the gully's east lip
                new MapPiece(CoverKind.Trench, Map.Near, 16.0, 0.5, 5.0),      // spider holes on the flank
                new MapPiece(CoverKind.Berm, Map.Near, 22.0, 0.7, 6.0),        // a log revetment
                new MapPiece(CoverKind.Bunker, Map.Near, 29.0, 1.0, 4.0),      // an L-bunker at the cliff's foot

                // --- far lane: the trench terrace -----------------------------------
                new MapPiece(CoverKind.Trench, Map.Far, -28.0, 0.5, 6.0),      // the Marines' foxholes
                new MapPiece(CoverKind.Sandbag, Map.Far, -18.0, -0.5, 4.0),    // the burnt hamlet's hut, a wall of rice sacks
                new MapPiece(CoverKind.Berm, Map.Far, -9.0, 0.6, 6.0),         // a log revetment
                new MapPiece(CoverKind.Bunker, Map.Far, 0.0, 1.0, 5.0),        // the banyan bunker: roots over a log roof
                new MapPiece(CoverKind.Berm, Map.Far, 6.0, 0.6, 3.0),          // logs at the footbridge's west end
                new MapPiece(CoverKind.Bunker, Map.Far, 15.0, 1.0, 4.0),       // the first PAVN line: an L-bunker
                new MapPiece(CoverKind.Trench, Map.Far, 22.0, 0.5, 7.0),       // the second line, behind the step
                new MapPiece(CoverKind.Trench, Map.Far, 30.0, 0.5, 6.0),       // the works at the cellar cave

                // --- back lane: the cliff path --------------------------------------
                new MapPiece(CoverKind.Berm, Map.Back, -28.0, 0.6, 6.0),       // fallen boulders
                new MapPiece(CoverKind.Trench, Map.Back, -19.0, 0.4, 6.0),     // an old terrace ditch
                new MapPiece(CoverKind.Sandbag, Map.Back, -8.0, 0.6, 4.0),     // a rock shelf
                new MapPiece(CoverKind.Trench, Map.Back, 1.0, 0.4, 6.0),       // foxholes along the cliff
                new MapPiece(CoverKind.Berm, Map.Back, 13.0, 0.6, 3.0),        // rocks at the rope bridge's east end
                new MapPiece(CoverKind.Sandbag, Map.Back, 17.0, 0.6, 4.0),     // a rock outcrop by the side cave
                new MapPiece(CoverKind.Trench, Map.Back, 23.0, 0.4, 6.0),      // the second line
                new MapPiece(CoverKind.Bunker, Map.Back, 30.0, 1.0, 4.0),      // the cave HQ
            },
            // Four steps along every lane, 1.1 m each, toward the caves.
            Steps = new[]
            {
                new Step { Lane = Map.Near, X = -16, Rise = 1.1 }, new Step { Lane = Map.Near, X = -5, Rise = 1.1 }, new Step { Lane = Map.Near, X = 13.5, Rise = 1.1 }, new Step { Lane = Map.Near, X = 20, Rise = 1.1 },
                new Step { Lane = Map.Far, X = -16, Rise = 1.1 }, new Step { Lane = Map.Far, X = -5, Rise = 1.1 }, new Step { Lane = Map.Far, X = 13.5, Rise = 1.1 }, new Step { Lane = Map.Far, X = 20, Rise = 1.1 },
                new Step { Lane = Map.Back, X = -16, Rise = 1.1 }, new Step { Lane = Map.Back, X = -5, Rise = 1.1 }, new Step { Lane = Map.Back, X = 13.5, Rise = 1.1 }, new Step { Lane = Map.Back, X = 20, Rise = 1.1 },
            },
            Hills = RazorbackHills,
            // Boulders beside the trails (sight and rounds), and bamboo beside them on the side away from the valley (sight), where
            // the view draws it: a stand across a trail hid every man along it and halved the walked man's shots (PLAN §12.156).
            Screens = new[]
            {
                new SightScreen { Rock = true, X0 = -25.5, X1 = -22.5, Z0 = -13.6, Z1 = -12.2 },   // back lane, the paddy foot
                new SightScreen { Rock = true, X0 = -15.5, X1 = -12.5, Z0 = -2.9, Z1 = -1.5 },     // far lane, the lower steps
                new SightScreen { Rock = true, X0 = 17.5, X1 = 20.5, Z0 = -19.4, Z1 = -18.0 },     // back lane, under the side cave
                new SightScreen { Rock = true, X0 = 22.5, X1 = 25.5, Z0 = 8.0, Z1 = 9.4 },         // near lane, the works
                new SightScreen { X0 = -18.5, X1 = -15.5, Z0 = 2.5, Z1 = 4.0 },                    // near lane, the lower steps
                new SightScreen { X0 = -7.5, X1 = -4.5, Z0 = 2.5, Z1 = 4.0 },                      // near lane, short of the banyan
                new SightScreen { X0 = 2.5, X1 = 5.5, Z0 = 2.5, Z1 = 4.0 },                        // near lane, past the banyan
                new SightScreen { X0 = -24.5, X1 = -21.5, Z0 = -8.5, Z1 = -7.0 },                  // far lane, the paddy foot
                new SightScreen { X0 = 8.5, X1 = 11.0, Z0 = -8.5, Z1 = -7.0 },                     // far lane, over the footbridge's far end
                new SightScreen { X0 = 18.0, X1 = 20.5, Z0 = -8.5, Z1 = -7.0 },                    // far lane, between the PAVN lines
                new SightScreen { X0 = -14.0, X1 = -11.0, Z0 = -19.5, Z1 = -18.0 },                // back lane, the lower steps
                new SightScreen { X0 = -3.0, X1 = -0.5, Z0 = -19.5, Z1 = -18.0 },                  // back lane, the banyan
                new SightScreen { X0 = 25.5, X1 = 27.5, Z0 = -19.5, Z1 = -18.0 },                  // back lane, short of the cave HQ
            },
            Rally = true,
            Caves = new[]
            {
                new Cave { Side = Side.Vc, Lane = Map.Back, X = 31, Z = -22.0 },     // the main cave, its mouth in the cliff
                new Cave { Side = Side.Vc, Lane = Map.Far, X = 26, Z = -10.2 },      // the cellar, in the wall behind the far lane
                new Cave { Side = Side.Vc, Lane = Map.Back, X = 17, Z = -22.0 },     // the side cave
            },
            Posts = new[]
            {
                // The PAVN's bamboo watchtower under the cliff, Rice Fields' tower (6.03 m), over the back lane.
                new Post { Id = 0, Name = "WATCHTOWER", Side = Side.Vc, X = 27, Z = -20, Height = 6.03, FootX = 27, FootZ = -19.55, Lane = Map.Back },
            },
            // The jungle on the ridge's end, over the works and the caves (napalm can burn it).
            Forests = new[] { new Forest { X0 = 14, X1 = 34, Z0 = -24, Z1 = 12 } },
            // The highlands' ground, quiet: no track, no bank (the walls are the banks), the folds small on a cut hillside.
            GroundShape = new GroundParams
            {
                Seed = 19660927, FoldHeight = 0.35, TrackCut = 0, TrackPaint = 0, RutDepth = 0, TrackWander = 1.0, BermHeight = 0,
                FarRise = 0, Hills = RazorbackHills, Wear = 0.6, PathZ = new[] { 6.0, -5.0, -16.0 },
                // (The terraces as the view draws them: the same as LaneRise, Walls and Steps below.)
                TerraceLaneZ = new[] { 6.0, -5.0, -16.0 }, TerraceRise = new[] { 0.0, 1.6, 3.2 }, TerraceWallZ = new[] { 0.5, -10.5 },
                TerraceStairs = new[] { new[] { -24.0, -11.0, 2.0, 18.0 }, new[] { -20.0, -6.0, 4.0, 24.0 } },
                TerraceStepX = new[] { -16.0, -5.0, 13.5, 20.0 },
            },
            OldCraters = 4, OldCraterBandsZ = new[] { 10.5, -20.5 },
        };

        public static readonly MapDef[] All = { Firebase, RiceFields, LzXRay, Razorback, FirebaseTwoLanes };

        /// <summary>
        /// A map turned end for end: its cover and its posts at the other ends, and the Americans starting where the VC
        /// did (MapDef.UsEast). Not a map anyone plays: it measures that nothing about a side depends on which end of the
        /// map it starts from (PLAN, Rice Fields R1). Its ground is drawn as the map's own, unturned; the bank between the
        /// lanes, which is all of the ground the simulation reads, is turned with it (its gaps).
        /// </summary>
        public static MapDef Mirrored(MapDef m)
        {
            var pieces = new MapPiece[m.Pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = m.Pieces[i];
                pieces[i] = new MapPiece(p.Kind, p.Lane, -p.X, p.Dz, p.Length);
            }
            var posts = new Post[m.Posts.Length];
            for (int i = 0; i < posts.Length; i++)
            {
                posts[i] = m.Posts[i].Clone();
                posts[i].X = -posts[i].X;
                posts[i].FootX = -posts[i].FootX;
            }
            var bridges = new Bridge[m.Bridges.Length];
            for (int i = 0; i < bridges.Length; i++) bridges[i] = new Bridge { Lane = m.Bridges[i].Lane, X0 = -m.Bridges[i].X1, X1 = -m.Bridges[i].X0, Width = m.Bridges[i].Width };
            var steps = new Step[m.Steps.Length];
            for (int i = 0; i < steps.Length; i++) steps[i] = new Step { Lane = m.Steps[i].Lane, X = -m.Steps[i].X, Rise = -m.Steps[i].Rise };
            var fords = new Ford[m.Fords.Length];
            for (int i = 0; i < fords.Length; i++) fords[i] = new Ford { Lane = m.Fords[i].Lane, X0 = -m.Fords[i].X1, X1 = -m.Fords[i].X0 };
            var hills = new Hill[m.Hills.Length];
            for (int i = 0; i < hills.Length; i++) { hills[i] = m.Hills[i].Clone(); hills[i].X = -hills[i].X; }
            var forests = new Forest[m.Forests.Length];
            for (int i = 0; i < forests.Length; i++) forests[i] = new Forest { X0 = -m.Forests[i].X1, X1 = -m.Forests[i].X0, Z0 = m.Forests[i].Z0, Z1 = m.Forests[i].Z1 };
            var walls = new TerraceWall[m.Walls.Length];
            for (int i = 0; i < walls.Length; i++) { walls[i] = m.Walls[i].Clone(); for (int j = 0; j < walls[i].Stairs.Length; j++) walls[i].Stairs[j] = -walls[i].Stairs[j]; }
            var screens = new SightScreen[m.Screens.Length];
            for (int i = 0; i < screens.Length; i++) { screens[i] = m.Screens[i].Clone(); screens[i].X0 = -m.Screens[i].X1; screens[i].X1 = -m.Screens[i].X0; }
            var caves = new Cave[m.Caves.Length];
            for (int i = 0; i < caves.Length; i++) { caves[i] = m.Caves[i].Clone(); caves[i].X = -caves[i].X; }
            return new MapDef
            {
                HalfLength = m.HalfLength, LaneRise = m.LaneRise, Walls = walls, Screens = screens, Rally = m.Rally, Caves = caves,
                Id = m.Id + "-mirrored", Name = m.Name, Theatre = m.Theatre, Pieces = pieces, GroundShape = m.GroundShape, Lanes = m.Lanes,
                CraterSeed = m.CraterSeed, OldCraters = m.OldCraters, OldCraterBandsZ = m.OldCraterBandsZ, Posts = posts, UsEast = !m.UsEast,
                BankMirrored = !m.BankMirrored, Bridges = bridges, Fords = fords, Steps = steps, Forests = forests, Hills = hills, Base = m.Base,
                Lz = -m.Lz,
            };
        }

        /// <summary>The map of that name, or null.</summary>
        public static MapDef ById(string id)
        {
            foreach (var m in All) if (m.Id == id) return m;
            return null;
        }
    }
}
