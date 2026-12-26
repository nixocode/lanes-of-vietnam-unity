using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The cover, built from the same list the simulation shelters men with.
    ///
    /// PLAN §3.3: what you see must be what shelters you. In the three.js
    /// build the simulation generated sixteen to twenty-two pieces of cover a
    /// match and none was ever drawn. Craters, banks and trenches are in the
    /// ground itself (<see cref="Map"/> hands them to <see cref="Ground"/>);
    /// what is built here is what stands on it: sandbag walls, the bunker, and
    /// the parapet along each trench.
    ///
    /// The walls are sandbags (<see cref="BagSet"/>); without them, and for
    /// the bunker's roof timbers, boxes.
    /// </summary>
    public sealed class CoverView : MonoBehaviour
    {
        public Material SandbagMaterial;
        public Material TimberMaterial;
        /// <summary>What the earth at the foot of a wall is drawn in: the ground's own (Footing; set by GameRoot). Not set: none is thrown up.</summary>
        public Material Earth;
        /// <summary>The sandbag walls' meshes (sandbag_mesh.py); not set: boxes.</summary>
        public BagSet Bags;
        /// <summary>The timbers of a bunker's roof (firebase_mesh.py); not set: a box.</summary>
        public StructureSet Structures;

        /// <summary>
        /// A landing zone's (MapDef.Base off, LZ X-Ray): its positions are what the ground had, not what was built. A
        /// sandbag wall is a termite mound, the bunker the big termite hill the command post was behind, and a trench
        /// a foxhole or the dry creek bed with its earth thrown up in front of it, not bags.
        /// </summary>
        public bool LandingZone;

        public readonly List<Renderer> Built = new List<Renderer>();
        /// <summary>
        /// The walls standing on the ground (sandbags, a bunker's, a trench's parapet), where a man is not to be drawn
        /// (W3 C; ArmyView keeps the men out of them): from x0 to x1 along a line at z, half as deep as they are.
        /// </summary>
        public readonly List<(double x0, double x1, double z, double half)> Walls = new List<(double, double, double, double)>();

        public void Build(IReadOnlyList<Cover> cover, Ground g)
        {
            foreach (Transform c in transform) Destroy(c.gameObject);
            Free();
            Built.Clear();
            Walls.Clear();
            _pieces.Clear();
            _wrecked.Clear();
            _wallsOf.Clear();
            foreach (var c in cover) Raise(c, g);
        }

        /// <summary>A position made another in a battle (DigView): what stood there gone, and what it is now put up.</summary>
        public void Rebuild(Cover c, Ground g)
        {
            Show(c.Id, false);
            if (_wallsOf.TryGetValue(c.Id, out var old))
                for (int k = old.from; k < old.to; k++) Walls[k] = (0, 0, Gone, 0);
            _wrecked.Remove(c.Id);
            Raise(c, g);
        }

        /// <summary>The meshes made here (the earth at the walls' feet): not freed with their objects.</summary>
        private readonly List<Mesh> _made = new List<Mesh>();
        private void Free()
        {
            foreach (var m in _made) if (m != null) Destroy(m);
            _made.Clear();
        }
        private void OnDestroy() => Free();

        /// <summary>The earth thrown up along a wall.</summary>
        private void Foot(Ground g, double x0, double x1, double z, in Footing.Shape shape, int seed)
        {
            var r = Footing.Lay(transform, Earth, g, x0, z, x1, z, shape, seed, out var mesh);
            if (r == null) return;
            Built.Add(r);
            _made.Add(mesh);
        }

        /// <summary>Where a wall is drawn for a position (its line, sim z): behind its men, and clear of the lane's files.</summary>
        public static double WallLine(Cover c) => c.Kind == CoverKind.Trench ? c.Z - 1.05 : System.Math.Min(c.Z - 1.3, LaneOf(c) - WallBehind);

        /// <summary>Where a wall that is no more is put, out of everyone's way (its place in the list kept, for the others').</summary>
        private const double Gone = 1e6;
        private readonly Dictionary<int, (int from, int to)> _wallsOf = new Dictionary<int, (int, int)>();

        private void Raise(Cover c, Ground g)
        {
            int from = Built.Count, walls = Walls.Count;
            One(c, g);
            _pieces[c.Id] = (from, Built.Count);
            _wallsOf[c.Id] = (walls, Walls.Count);
        }

        /// <summary>One position's walls, by its kind.</summary>
        private void One(Cover c, Ground g)
        {
            if (LandingZone && Structures.Ready && Structures.Of("termite_a") != null && Grown(g, c)) return;
            if (Bags.Ready && c.Kind != CoverKind.Crater && c.Kind != CoverKind.Berm)
            {
                // The walls as sandbags; the bunker keeps its timber roof.
                double w = c.X - c.Length / 2, e = c.X + c.Length / 2;
                // A wall stands behind the men it shelters, as the lens sees them, and behind where
                // the lane's files walk too: the three files of a lane march in a band 1.9 m either
                // side of its middle, and a wall drawn 1.3 m behind its own cover stood in that band
                // (the owner, playtest 6: "soldiers clipping next to the US spawn (sandbags)"; the
                // third squad into a lane walked the length of the perimeter wall inside it).
                double wall = System.Math.Min(c.Z - 1.3, LaneOf(c) - WallBehind);
                Foot(g, w, e, WallLine(c), c.Kind == CoverKind.Trench ? Footing.Parapet : Footing.TallWall, c.Id);
                switch (c.Kind)
                {
                    case CoverKind.Sandbag: Bags.Wall(transform, Built, g, w, wall, e, wall, 0.95f, false, c.Id); Walls.Add((w, e, wall, TallHalf)); break;
                    case CoverKind.Bunker:
                        Bags.Wall(transform, Built, g, w, wall, e, wall, 1.45f, false, c.Id);
                        Walls.Add((w, e, wall, TallHalf));
                        // Timbers across on posts, and bags on top of them: overhead cover a man can stand under.
                        if (Structures.Ready) { Roof(g, c, w, e, wall); break; }
                        float depth = (float)(c.Z + 0.9 - wall) + 0.4f;
                        double mid = (c.Z + 0.9 + wall) * 0.5 - 0.2;
                        Box(g, c.X, mid, (float)c.Length + 0.6f, 0.2f, depth, TimberMaterial, $"bunker roof {c.Id}", lift: 2.05f);
                        foreach (double px in new[] { w - 0.1, e + 0.1 })
                            Box(g, px, c.Z + 0.9, 0.18f, 2.05f, 0.18f, TimberMaterial, $"bunker post {c.Id}", lift: 0.1f);
                        Bags.Wall(transform, Built, g, w - 0.2, c.Z + 0.6, e + 0.2, c.Z + 0.6, 0.45f, true, c.Id + 7, lift: 2.23f);
                        break;
                    case CoverKind.Trench: Bags.Wall(transform, Built, g, w, c.Z - 1.05, e, c.Z - 1.05, 0.45f, true, c.Id); Walls.Add((w, e, c.Z - 1.05, LowHalf)); break;
                }
                return;
            }
            switch (c.Kind)
            {
                case CoverKind.Sandbag:
                    // The wall on the far side of the position: men crouch in
                    // front of it, where the camera can see them.
                    Box(g, c.X, c.Z - 1.3, (float)c.Length, 0.95f, 0.75f, SandbagMaterial, $"sandbags {c.Id}");
                    Walls.Add((c.X - c.Length * 0.5, c.X + c.Length * 0.5, c.Z - 1.3, 0.375));
                    Box(g, c.X - c.Length * 0.5, c.Z - 0.4, 0.7f, 0.8f, 1.8f, SandbagMaterial, $"sandbag return {c.Id}");
                    Box(g, c.X + c.Length * 0.5, c.Z - 0.4, 0.7f, 0.8f, 1.8f, SandbagMaterial, $"sandbag return {c.Id}");
                    break;
                case CoverKind.Bunker:
                    Box(g, c.X, c.Z - 1.2, (float)c.Length, 1.25f, 1.1f, SandbagMaterial, $"bunker wall {c.Id}");
                    Walls.Add((c.X - c.Length * 0.5, c.X + c.Length * 0.5, c.Z - 1.2, 0.55));
                    Box(g, c.X, c.Z - 0.4, (float)c.Length + 0.6f, 0.35f, 2.6f, TimberMaterial, $"bunker roof {c.Id}", lift: 1.45f);
                    break;
                case CoverKind.Trench:
                    Box(g, c.X, c.Z - 1.05, (float)c.Length, 0.45f, 0.6f, SandbagMaterial, $"trench parapet {c.Id}");
                    Walls.Add((c.X - c.Length * 0.5, c.X + c.Length * 0.5, c.Z - 1.05, 0.3));
                    break;
            }
        }

        /// <summary>Which of <see cref="Built"/> each position is (its first and one past its last), by its id.</summary>
        private readonly Dictionary<int, (int from, int to)> _pieces = new Dictionary<int, (int, int)>();
        private readonly HashSet<int> _wrecked = new HashSet<int>();
        private SimState _of;

        /// <summary>
        /// A position a bomb has wrecked (MatchOptions.Strike) is gone: its walls, its roof, its parapet. (It goes under
        /// the bomb's own burst; what is left is the crater the burst leaves on the ground.)
        /// </summary>
        private void Update()
        {
            var root = GameRoot.Instance;
            var st = root != null && root.Driver != null ? root.Driver.State : null;
            if (st == null || !st.Strike) return;
            if (!ReferenceEquals(st, _of))
            {
                // A new match: what the last one wrecked stands again.
                _of = st;
                foreach (int id in _wrecked) Show(id, true);
                _wrecked.Clear();
            }
            for (int i = 0; i < st.Cover.Count; i++)
                if (st.Cover[i].Wrecked && _wrecked.Add(st.Cover[i].Id)) Show(st.Cover[i].Id, false);
        }

        /// <summary>Is position <paramref name="id"/> drawn wrecked (for the tests)?</summary>
        public bool IsWrecked(int id) => _wrecked.Contains(id);

        private void Show(int id, bool on)
        {
            if (!_pieces.TryGetValue(id, out var r)) return;
            for (int k = r.from; k < r.to && k < Built.Count; k++) if (Built[k] != null) Built[k].enabled = on;
        }

        /// <summary>
        /// A landing zone's position (<see cref="LandingZone"/>), drawn: a termite mound where a sandbag wall stood, behind
        /// the men as the lens sees them, the bunker's the command post's big one; along a trench, the earth thrown up in
        /// front of it in runs laid end to end. False for what it does not draw (a crater, a berm: the ground's).
        /// </summary>
        private bool Grown(Ground g, Cover c)
        {
            double w = c.X - c.Length / 2, e = c.X + c.Length / 2;
            double wall = System.Math.Min(c.Z - 1.3, LaneOf(c) - WallBehind);
            switch (c.Kind)
            {
                case CoverKind.Sandbag:
                case CoverKind.Bunker:
                {
                    bool big = c.Kind == CoverKind.Bunker;
                    string name = big ? "termite_c" : c.Id % 2 == 0 ? "termite_a" : "termite_b";
                    float built = big ? MoundLength[2] : c.Id % 2 == 0 ? MoundLength[0] : MoundLength[1];
                    // As long as the position, about; as high as that makes it, a little less deep (the files walk in front).
                    float s = Mathf.Clamp((float)c.Length * 0.95f / built, 0.75f, 1.3f);
                    double z = wall - 0.15;
                    // On a slope it stands on the lowest of the ground under it, its foot sunk into the rest.
                    float foot = Mathf.Min((float)g.HeightAt(w, z), Mathf.Min((float)g.HeightAt(e, z), (float)g.HeightAt(c.X, z)));
                    Structures.Place(transform, Built, name, Coords.World(c.X, z, foot), c.Id % 3 == 0 ? 180f : 0f, new Vector3(s, s, Mathf.Min(s, 1f)));
                    Walls.Add((w, e, z, (big ? 1.0 : 0.7) * Mathf.Min(s, 1f)));
                    return true;
                }
                case CoverKind.Trench:
                {
                    double z = c.Z - 1.05;
                    int runs = Mathf.Max(1, Mathf.RoundToInt((float)c.Length / SpoilRun));
                    float each = (float)c.Length / runs;
                    for (int k = 0; k < runs; k++)
                    {
                        double x0 = w + each * k, x1 = x0 + each, mx = (x0 + x1) * 0.5;
                        float h0 = (float)g.HeightAt(x0, z), h1 = (float)g.HeightAt(x1, z);
                        // Lying along the slope, as earth thrown on it does.
                        var tilt = Quaternion.FromToRotation(Vector3.up, new Vector3(-(h1 - h0) / each, 1f, 0f).normalized);
                        // (World x is sim x: Coords.World. The run is built along Blender's x, the game's -x: turned or not, it lies along the line.)
                        Structures.Place(transform, Built, "spoil_run", Coords.World(mx, z, (h0 + h1) * 0.5f), (k + c.Id) % 2 == 0 ? 0f : 180f,
                                         new Vector3(each / SpoilRun, 1f, 1f), tilt);
                    }
                    Walls.Add((w, e, z, LowHalf));
                    return true;
                }
            }
            return false;
        }

        /// <summary>The termite mounds' lengths as landing_zone_mesh.py builds them (a, b, c), and a run of spoil's, metres.</summary>
        private static readonly float[] MoundLength = { 3.72f, 2.36f, 6.08f };
        private const float SpoilRun = 2.4f;

        /// <summary>How high a bunker's posts stand, metres: its roof's logs lie on the beams across their tops.</summary>
        public const float RoofHeight = 2.15f;

        /// <summary>
        /// A bunker's roof, built: a row of posts before the men and a row behind them against the wall, a
        /// beam along the top of each row, logs laid side by side across the two beams, and a course of bags
        /// on the logs. It was one cube stretched to the bunker's size, brown, on two square sticks: "the
        /// shed" of the owner's note of 2026-10-12. The roof is level, a man's height and a bit over the
        /// ground the men stand on; each post is as long as the ground under it asks.
        /// </summary>
        private void Roof(Ground g, Cover c, double w, double e, double wall)
        {
            // Over the men, not over the whole of the ground back to the lane's wall: that may stand four
            // metres behind them, and a roof that deep was a barn.
            double front = c.Z + 0.9, back = System.Math.Max(wall + 0.5, c.Z - 1.7), mid = (front + back) * 0.5;
            double x0 = w - 0.1, x1 = e + 0.1;
            float top = (float)g.HeightAt(c.X, c.Z) + RoofHeight;
            int bays = Mathf.Max(1, Mathf.RoundToInt((float)(x1 - x0) / 2.8f));
            for (int k = 0; k <= bays; k++)
            {
                double px = x0 + (x1 - x0) * k / bays;
                foreach (double pz in new[] { front, back })
                {
                    float foot = (float)g.HeightAt(px, pz);
                    Structures.Place(transform, Built, "bunker_post", Coords.World(px, pz, foot), 53f * (k + c.Id) + (pz == front ? 0f : 140f),
                                     new Vector3(1f, (top - foot) / RoofHeight, 1f));
                }
            }
            // The beams and the logs come in runs, laid end to end and drawn out to the bunker's length.
            float length = (float)(x1 - x0) + 0.5f;
            int runs = Mathf.Max(1, Mathf.RoundToInt(length / StructureSet.Run));
            float each = length / runs, deep = (float)(front - back) + 0.6f;
            for (int k = 0; k < runs; k++)
            {
                double rx = (x0 + x1) * 0.5 - length * 0.5 + each * (k + 0.5);
                bool turned = (k + c.Id) % 2 == 1;
                foreach (double bz in new[] { front, back })
                    Structures.Place(transform, Built, "bunker_beam", Coords.World(rx, bz, top - 0.05f), turned ? 180f : 0f, new Vector3(each / StructureSet.Run, 1f, 1f));
                Structures.Place(transform, Built, "bunker_roof", Coords.World(rx, mid, top + 0.04f), turned ? 180f : 0f,
                                 new Vector3(each / StructureSet.Run, 1f, deep / StructureSet.LogDepth));
            }
            // Bags on the logs, along the front and a second row behind it.
            Bags.Wall(transform, Built, g, w - 0.2, front - 0.15, e + 0.2, front - 0.15, 0.45f, true, c.Id + 7, level: top + 0.2f);
            Bags.Wall(transform, Built, g, w + 0.1, mid - 0.1, e - 0.1, mid - 0.1, 0.45f, true, c.Id + 11, level: top + 0.2f);
        }

        /// <summary>How far behind a lane's middle its walls are drawn: clear of the files, which reach 1.9 m from it.</summary>
        public const double WallBehind = 2.75;
        /// <summary>Half the depth of a wall of bags, tall and low (BagSet's courses: a bag and a half deep).</summary>
        public const double TallHalf = 0.36, LowHalf = 0.3;

        /// <summary>What is drawn of a piece of cover (its walls, parapets, roof; not the earth at their foot, which men stand on), by its id: for the clip audit.</summary>
        public IEnumerable<Renderer> Of(int cover)
        {
            if (!_pieces.TryGetValue(cover, out var range)) yield break;
            for (int i = range.Item1; i < range.Item2 && i < Built.Count; i++) if (Built[i] != null && Built[i].name != Footing.Name) yield return Built[i];
        }

        /// <summary>The middle of the lane a piece of cover is in.</summary>
        private static double LaneOf(Cover c)
        {
            double best = Coords.Lanes[0];
            foreach (double z in Coords.Lanes) if (System.Math.Abs(z - c.Z) < System.Math.Abs(best - c.Z)) best = z;
            return best;
        }

        private void Box(Ground g, double simX, double simZ, float length, float height, float depth,
                         Material mat, string name, float lift = 0)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(transform, false);
            float y = (float)g.HeightAt(simX, simZ);
            go.transform.position = Coords.World(simX, simZ, y + lift + height * 0.5f - 0.1f);
            go.transform.localScale = new Vector3(length, height, depth);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            Built.Add(r);
        }
    }
}
