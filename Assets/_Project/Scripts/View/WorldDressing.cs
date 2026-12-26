using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// What bounds the lanes, so a player can point at the screen and say which
    /// lane a man is in (PLAN §3.2). In the three.js build the two lanes were a
    /// z value and nothing else.
    ///
    /// <list type="bullet">
    /// <item>The <b>near lane</b> is the firebase's ground: its revetment line
    /// runs behind it and the wire runs in front of it along the bank, with
    /// gaps where the bank is cut — the crossings.</item>
    /// <item>The <b>track</b> is bare dirt (the ground shader's own mask).</item>
    /// <item>The <b>far lane</b> ends at the treeline's edge: clumps, never a
    /// wall — the three.js build's most repeated mistake.</item>
    /// <item>Beyond: ridges, hazed by distance.</item>
    /// </list>
    ///
    /// Grey-box: boxes and cylinders in flat colours. The art pass replaces
    /// every piece and keeps the placement rules, which are the point.
    /// Placement is seeded (the view's own fork), so the dressing is the same
    /// on every load and never moves the simulation's stream.
    /// </summary>
    public sealed partial class WorldDressing : MonoBehaviour
    {
        public Material Foliage;
        public Material FoliageDark;
        public Material Wire;
        public Material Timber;
        public Material Sandbag;
        public Material Vehicle;
        /// <summary>Baked plants (tools/blender/plant_bake.py). A species that is missing falls back to its grey-box shape.</summary>
        public PlantSet[] Plants;
        /// <summary>Baked props placed by name (the firebase's tower and vehicles). Missing: grey boxes.</summary>
        public PlantSet[] Props;

        /// <summary>
        /// The treeline begins here (sim z), 68 m from the lens. Derived from
        /// TARGET.jpg rather than chosen: its treeline band tops out about 3
        /// degrees above the horizon, and atan((H - 5.1) / D) = 3 degrees puts
        /// 10-12 m crowns at 80-120 m. At -13.5 the first version filled the
        /// frame with trees, because the whole frame is 19 m tall at 57 m.
        /// </summary>
        public double TreelineZ = -24;

        /// <summary>Scrub between the far lane and the treeline: bushes and grass, knee to head high.</summary>
        public double ScrubNearZ = -10.5, ScrubFarZ = -22;

        /// <summary>How far behind the hindmost lane the treeline's front edge stays, metres: its bushes reach 2.5 m forward of it.</summary>
        public const double BackLaneClear = 4.5;

        /// <summary>The wire runs along the bank between the near lane and the track.</summary>
        public double WireZ = 3.9;

        /// <summary>The firebase compound's east edge (sim x): it holds the west end of the map.</summary>
        public double FirebaseEastX = -21;
        /// <summary>Half the width of the gap left in a wall that a lane runs through: its files and a man's length each side.</summary>
        public double LaneGate = 3.4;

        private readonly List<Renderer> _built = new List<Renderer>();
        private Transform _tower;
        /// <summary>The watchtower's group (its members and its deck's bags), and the middle of its foot: for TowerView.</summary>
        public Transform Tower => _tower;
        public Vector3 TowerFoot { get; private set; }
        /// <summary>Its legs are cut through at its girts, so that it can break there (TowerView.Fall's buckle) and come apart.</summary>
        public bool TowerBreaks { get; private set; }
        /// <summary>
        /// The vehicles parked in the firebase, and the sourced stores and tents set down after them: where (the world's),
        /// which way their length runs, how long, wide and tall (a tower falling on one rests on it; on a tent, on what is
        /// left of it).
        /// </summary>
        public readonly List<(Vector3 at, Vector3 along, float length, float width, float height)> Parked = new List<(Vector3, Vector3, float, float, float)>();

        /// <summary>A set of renderers merged into one mesh a material under a parent (in its space), the parts let go.</summary>
        private static void Merge(Transform parent, List<Renderer> parts, string name)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            foreach (var r in parts)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                if (!groups.TryGetValue(r.sharedMaterial, out var list)) groups[r.sharedMaterial] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = parent.worldToLocalMatrix * r.transform.localToWorldMatrix });
            }
            foreach (var r in parts) Destroy(r.gameObject);
            foreach (var kv in groups)
            {
                var mesh = new Mesh { name = $"{name} {kv.Key.name}", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                var go = new GameObject(mesh.name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
            }
        }
        public IReadOnlyList<Renderer> Built => _built;

        /// <summary>The bag walls the dressing stood up (not the tower's), in the simulation's x and z, and how high: the soldier's
        /// camera does not go behind one (SoldierView.Over).</summary>
        public readonly List<(double x0, double z0, double x1, double z1, float h)> Walls = new List<(double, double, double, double, float)>();

        private Dictionary<string, PlantSpecies> _species;
        private PlantBatch _plants;

        public void Build(Ground g, IReadOnlyList<Cover> cover, int seed, MapDef map = null)
        {
            // Rice Fields (PLAN, Rice Fields): the Americans' base at the east end, the firebase's compound turned end
            // for end; no plant in the river or the paddies' water, but the rice; the forest at the VC's end.
            _map = map ?? Maps.Firebase;
            _east = _map.UsEast;
            _lowlands = !double.IsNaN(g.Params.RiverX0) || !double.IsNaN(g.Params.PaddyX0);
            _ground = g;
            foreach (Transform c in transform) Destroy(c.gameObject);
            _built.Clear();
            _tower = null;
            TowerBreaks = false;
            Parked.Clear();
            _species = new Dictionary<string, PlantSpecies>();
            foreach (var p in (Plants ?? System.Array.Empty<PlantSet>()).Concat(Props ?? System.Array.Empty<PlantSet>()))
                if (p.Layout != null && p.Material != null) _species[p.Name] = new PlantSpecies(p);
            _plants = new PlantBatch();
            var rng = new Rng(seed).Fork("dressing");
            // Which plant stands where draws from its own fork, so the layout —
            // every position the rules chose — is the grey box's exactly.
            _plantRng = rng.Fork("plants");
            // (The rocks and logs first, from their own fork, so that no plant grows up through one: Plant keeps off them.)
            _strewn.Clear();
            Strewn(g, cover, rng.Fork("strewn"));
            Treeline(g, cover, rng.Fork("treeline"));
            Scrub(g, cover, rng.Fork("scrub"));
            Foreground(g, cover, rng.Fork("foreground"));
            Grass(g, cover, rng.Fork("grass"));
            if (_lowlands)
            {
                Forest(g, cover, rng.Fork("forest"));
                Reeds(g, cover, rng.Fork("reeds"));
                Rice(g, cover);
                Lowland(g);
            }
            // LZ X-Ray (PLAN §12.85): the forest up the mountain's foot at the North Vietnamese end.
            else if (_map.Forests.Length > 0) Forest(g, cover, rng.Fork("forest"));
            // (A landing zone has no base: no compound, no wire, no trucks, no tower.)
            if (_map.Base)
            {
                WireLine(g, rng.Fork("wire"));
                Firebase(g);
            }
            // (The Razorback has no landing zone's termite mounds: its own works instead, WorldDressing.Terraces.cs.)
            else if (_map.Walls.Length == 0) LandingZone(g, cover, rng.Fork("landing zone"));
            Terraces(g, cover, rng.Fork("terraces"));
            Weeds(g, cover, rng.Fork("weeds"));
            CombineByMaterial();
            _built.AddRange(_plants.Build(transform));
            if (_plants.Count > 0) Debug.Log($"[LOV] plants: {_plants.Count:N0} of {_species.Count} species");
        }

        private Rng _plantRng;
        /// <summary>Where a landing zone's clearing ends, from the Americans' end (LZ X-Ray: at the knoll's back slope).</summary>
        private const double ClearingEdge = -34;
        private MapDef _map;
        /// <summary>The lanes of the map being dressed (its own; the firebase's two without one).</summary>
        private double[] Lanes => _map != null ? _map.Lanes : Tune.Lanes;
        private Ground _ground;
        private bool _east, _lowlands, _planting;

        /// <summary>x as the firebase has it: the base at the west end (on a map with the Americans in the east, turned).</summary>
        private double F(double x) => _east ? -x : x;

        /// <summary>The base's edge toward the fighting, as the firebase has it (FirebaseEastX); in the lowlands, the top paddy's.</summary>
        private double BaseEdge => _lowlands && !double.IsNaN(_ground.Params.PaddyX1) ? -(_ground.Params.PaddyX1 - 1.0) * (_east ? 1 : -1) : FirebaseEastX;

        /// <summary>In the lowlands: is (x, z) under water, the river's or a paddy's (where only the rice grows)?</summary>
        private bool Wet(double x, double z)
        {
            if (!_lowlands || _planting) return false;
            var g = _ground;
            double w = g.WaterAt(x, z);
            // (In the paddies, all of a step's floor is the rice's, mud and water alike; the dikes are the grass's.)
            return !double.IsNaN(w) && g.HeightAt(x, z) < w + (g.InRiver(x, z) || w == g.Params.RiverWater ? 0.06 : 0.16);
        }

        private PlantSpecies Species(string name) => _species.TryGetValue(name, out var s) ? s : null;

        /// <summary>Place a baked prop by its variant name, at the size it was built. False if it was not baked.</summary>
        private bool Prop(Ground g, string species, string key, double x, double z, bool mirror = false)
        {
            var sp = Species(species);
            int vi = sp == null ? -1 : System.Array.IndexOf(sp.Keys, key);
            if (vi < 0) return false;
            _plants.Add(sp, vi, Coords.World(x, z, (float)g.HeightAt(x, z) - 0.03f), 1f, mirror, Color.white, 0f);
            return true;
        }

        /// <summary>
        /// Place one of several species at a point, at a height (metres), if any
        /// of them has been baked. Returns false when none has, so the caller can
        /// fall back to the grey box.
        /// </summary>
        private bool Plant(Ground g, double x, double z, float height, params string[] choices)
        {
            if (Wet(x, z)) return true;
            var avail = new List<PlantSpecies>();
            foreach (var c in choices) { var s = Species(c); if (s != null) avail.Add(s); }
            if (avail.Count == 0) return false;
            var sp = avail[_plantRng.Int(0, avail.Count)];
            int vi = _plantRng.Int(0, sp.Variants.Length);
            float scale = height / Mathf.Max(0.05f, sp.Variants[vi].Height);
            // A little of each plant's own colour: a leaf's green varies a few
            // percent in brightness and toward yellow or blue.
            float bright = (float)_plantRng.Range(0.86, 1.08);
            float warm = (float)_plantRng.Range(-0.05, 0.05);
            var tint = new Color(bright * (1 + warm), bright, bright * (1 - warm * 1.4f));
            var root = Coords.World(x, z, (float)g.HeightAt(x, z) - 0.03f);
            bool mirror = _plantRng.Next() < 0.5;
            float phase = (float)_plantRng.Next();
            // (Not up through a rock or a log, Strewn's; drawn for all the same, so every other plant stands where it stood.)
            if (OnStrewn(x, z)) return true;
            _plants.Add(sp, vi, root, scale, mirror, tint, phase);
            return true;
        }

        /// <summary>
        /// Merge every piece into one mesh per material. Hundreds of grey-box
        /// primitives are hundreds of draw calls, and PLAN §2 allows 400 for the
        /// whole frame; merged, the dressing costs one per material.
        /// </summary>
        private void CombineByMaterial()
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var shadowless = new HashSet<Material>();
            foreach (var r in _built)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (!groups.TryGetValue(r.sharedMaterial, out var list)) groups[r.sharedMaterial] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = r.transform.localToWorldMatrix });
                if (r.shadowCastingMode == ShadowCastingMode.Off) shadowless.Add(r.sharedMaterial);
            }
            foreach (var r in _built) Destroy(r.gameObject);
            _built.Clear();
            foreach (var kv in groups)
            {
                var mesh = new Mesh { name = $"dressing {kv.Key.name}", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key;
                mr.shadowCastingMode = shadowless.Contains(kv.Key) ? ShadowCastingMode.Off : ShadowCastingMode.On;
                _built.Add(mr);
            }
        }

        private static bool NearCover(IReadOnlyList<Cover> cover, double x, double z, double margin)
        {
            foreach (var c in cover)
            {
                if (System.Math.Abs(x - c.X) < c.Length * 0.5 + margin && System.Math.Abs(z - c.Z) < 2.5 + margin) return true;
            }
            return false;
        }

        /// <summary>
        /// Clumps, in depth: a ragged front edge of shrubs and bamboo, then
        /// crowns of mixed height behind it, thinning to a dark mass. Gaps are
        /// left on purpose so it never reads as a hedge.
        /// </summary>
        private void Treeline(Ground g, IReadOnlyList<Cover> cover, Rng rng)
        {
            for (double x = -150; x < 150; x += rng.Range(2.5, 5.5))
            {
                // The ragged edge: how far forward this stretch of jungle comes.
                double edge = TreelineZ - rng.Range(0, 4) + System.Math.Sin(x * 0.07) * 2.0;
                // (Never forward onto a lane behind the far one: the firebase's back lane, 5 m short of the treeline, PLAN
                // §12.124. Its bushes and their clumps reach 2.5 m forward of the edge.)
                edge = System.Math.Min(edge, Lanes[Lanes.Length - 1] - BackLaneClear);
                if (NearCover(cover, x, edge, 1.5)) continue;
                int depth = rng.Int(2, 6);
                for (int k = 0; k < depth; k++)
                {
                    double z = edge - k * rng.Range(6, 12) - rng.Range(0, 4);
                    double xx = x + rng.Range(-2, 2);
                    float y = (float)g.HeightAt(xx, z);
                    var mat = k == 0 ? Foliage : FoliageDark;
                    if (k == 0)
                    {
                        // The front edge: bushes and understory, head to twice head high.
                        float h = (float)rng.Range(2.5, 5.5), w = (float)rng.Range(2, 4);
                        if (Plant(g, xx, z, h, "pachira", "ficus", "banana"))
                        {
                            // A clump, not a specimen: lower plants around its foot.
                            int n = _plantRng.Int(1, 4);
                            for (int j = 0; j < n; j++)
                                Plant(g, xx + _plantRng.Range(-w * 0.6, w * 0.6), z + _plantRng.Range(-1.0, 1.5),
                                      (float)_plantRng.Range(0.7, 2.0), "anthurium", "fern", "calathea", "understory", "understory");
                        }
                        else Prim(PrimitiveType.Sphere, Coords.World(xx, z, y + h * 0.45f), new Vector3(w, h, w * 0.8f), mat, "bush");
                        continue;
                    }
                    // Crown tops from the reference's own angle: its treeline tops
                    // out about 3.5 degrees above the horizon, so a crown's top is
                    // the lens height plus distance x tan(3.5 deg), give or take.
                    double dist = Coords.Camera.SimZ - z;
                    float top = (float)(Coords.Camera.Height + dist * 0.061 + rng.Range(-1.5, 2.0));
                    float cw = (float)rng.Range(5, 10);
                    float ch = cw * (float)rng.Range(0.28, 0.42);    // broad, umbrella-flat
                    float groundTop = top - y;
                    // The canopy: the broad umbrella crowns, with the smaller
                    // trees as the lower storey, and never a bare trunk on a lawn:
                    // the jungle's undergrowth closes up to the crowns.
                    if (Plant(g, xx, z, groundTop, "jacaranda", "jacaranda", "island_tree", "island_tree", "jungle_tree", "jungle_tree"))
                    {
                        Undergrowth(g, xx, z, groundTop);
                        continue;
                    }
                    Prim(PrimitiveType.Cylinder, Coords.World(xx, z, y + (groundTop - ch) * 0.5f),
                         new Vector3(0.35f, (groundTop - ch) * 0.5f, 0.35f), Timber, "trunk");
                    Prim(PrimitiveType.Sphere, Coords.World(xx, z, top - ch * 0.5f), new Vector3(cw, ch, cw), mat, "crown");
                }
                // A palm now and then, standing out of the canopy as in the
                // reference: a tall bare trunk and a small crown.
                if (rng.Next() < 0.12)
                {
                    double px = x + rng.Range(-2, 2), pz = edge - rng.Range(2, 25);
                    float ph = (float)rng.Range(14, 20);
                    float py = (float)g.HeightAt(px, pz);
                    // 10-14 m to the crown's top: the reference frames its palms
                    // whole; at the grey box's 17-23 m the crowns left the frame.
                    if (!Plant(g, px, pz, (float)_plantRng.Range(10, 14), "coconut_palm", "palm", "palm"))
                    {
                        Prim(PrimitiveType.Cylinder, Coords.World(px, pz, py + ph * 0.5f), new Vector3(0.3f, ph * 0.5f, 0.3f), Timber, "palm trunk");
                        Prim(PrimitiveType.Sphere, Coords.World(px, pz, py + ph), new Vector3(5.5f, 1.8f, 5.5f), Foliage, "palm crown");
                    }
                }
                // Bamboo at the edge now and then: tall thin culms in a clump.
                if (rng.Next() < 0.18)
                {
                    // The same draws as the grey box's culms, so the layout after
                    // this point is unchanged; one baked clump stands for them.
                    int culms = rng.Int(5, 11);
                    var stems = new List<(double x, double z, float h)>();
                    for (int c = 0; c < culms; c++)
                        stems.Add((x + rng.Range(-1.2, 1.2), edge + rng.Range(-1.5, 0.5), (float)rng.Range(6, 11)));
                    float tallest = 0;
                    foreach (var st in stems) tallest = Mathf.Max(tallest, st.h);
                    if (!Plant(g, x, edge - 0.5, tallest + 1.5f, "bamboo"))
                        foreach (var (bx, bz, bh) in stems)
                        {
                            float by = (float)g.HeightAt(bx, bz);
                            Prim(PrimitiveType.Cylinder, Coords.World(bx, bz, by + bh * 0.5f), new Vector3(0.12f, bh * 0.5f, 0.12f), Foliage, "bamboo");
                        }
                }
                // Thickets toward the firebase end, as in the reference: bamboo
                // walls the camp's side of the clearing.
                if (x < 0 && _plantRng.Next() < 0.22 + 0.25 * Mathf.Clamp01((float)(-x / 60)))
                    Plant(g, x + _plantRng.Range(-1.5, 1.5), edge + _plantRng.Range(-2.0, 1.0), (float)_plantRng.Range(8, 12.5), "bamboo");
            }
        }

        /// <summary>
        /// What fills the space under a canopy tree: saplings and a lower storey
        /// up to about half its height, then plants at their feet, spread across
        /// the crown's width and a little in front of it.
        /// </summary>
        private void Undergrowth(Ground g, double x, double z, float treeHeight)
        {
            if (Species("pachira") == null && Species("ficus") == null && Species("island_tree") == null) return;
            float spread = treeHeight * 0.45f;
            int mid = _plantRng.Int(2, 5);
            for (int j = 0; j < mid; j++)
                Plant(g, x + _plantRng.Range(-spread, spread), z + _plantRng.Range(-3.0, 2.0),
                      (float)_plantRng.Range(treeHeight * 0.25, treeHeight * 0.55), "island_tree", "pachira", "ficus", "banana");
            int low = _plantRng.Int(3, 7);
            for (int j = 0; j < low; j++)
                Plant(g, x + _plantRng.Range(-spread * 1.2, spread * 1.2), z + _plantRng.Range(-2.0, 3.0),
                      (float)_plantRng.Range(0.8, 2.4), "anthurium", "fern", "calathea", "pachira", "understory", "understory");
        }

        /// <summary>
        /// Knee- to head-high scrub between the far lane and the treeline, so the
        /// far lane sits in front of something rather than on a lawn, and never
        /// on cover.
        /// </summary>
        private void Scrub(Ground g, IReadOnlyList<Cover> cover, Rng rng)
        {
            for (int i = 0; i < 140; i++)
            {
                double x = rng.Range(-150, 150), z = rng.Range(ScrubFarZ, ScrubNearZ);
                if (NearCover(cover, x, z, 1.0)) continue;
                float h = (float)rng.Range(0.8, 2.6), w = (float)rng.Range(0.8, 2.4);
                // (Off a lane that runs through the scrub, the firebase's back lane, PLAN §12.124; after the draws, so every
                // other bush stands where it stood.)
                if (Coords.LaneDistance(z, Lanes) < 2.2 + w * 0.5) continue;
                float y = (float)g.HeightAt(x, z);
                // The aroid is a cultivated, variegated form: an occasional one only.
                bool placed = h > 1.7f
                    ? Plant(g, x, z, h, "pachira", "ficus", "banana")
                    : Plant(g, x, z, h, rng.Next() < 0.12 ? "aroid" : "anthurium", "anthurium", "fern", "calathea", "understory");
                if (!placed) Prim(PrimitiveType.Sphere, Coords.World(x, z, y + h * 0.35f), new Vector3(w, h, w * 0.8f), Foliage, "scrub");
            }
        }

        /// <summary>
        /// Low plants between the lens and the near lane, as in the reference's
        /// foreground: under 1.4 m, so a sight line to a man in the near lane
        /// (about 2 m up where it crosses this band) passes over them. In
        /// clumps, by a slow noise, never a carpet. Not in front of the firebase,
        /// which has its own cleared ground.
        /// </summary>
        private void Foreground(Ground g, IReadOnlyList<Cover> cover, Rng rng)
        {
            if (_species.Count == 0) return;
            for (int i = 0; i < 420; i++)
            {
                double x = rng.Range(-150, 150), z = rng.Range(11.5, 22);
                if (F(x) < BaseEdge + 1 || NearCover(cover, x, z, 1.0)) continue;
                double clump = System.Math.Sin(x * 0.11 + 1.3) * System.Math.Sin(x * 0.037 + z * 0.21);
                if (rng.Next() > 0.25 + clump * 0.6) continue;
                Plant(g, x, z, (float)rng.Range(0.45, 1.35), "fern", "calathea", "anthurium", "understory");
            }
        }

        /// <summary>
        /// Grass over the whole field, as in the reference, where men stand
        /// waist-deep in it: tufts everywhere the ground is not bare, shorter
        /// in the lanes where men have trodden it; elephant grass, two to three
        /// metres, in clumps in the scrub and along the treeline, never in
        /// front of the near lane where it would hide the fight. Never on the
        /// track, in fresh earth or on cover. By a jittered grid and a slow
        /// noise, so it grows in patches rather than as a carpet.
        /// </summary>
        private void Grass(Ground g, IReadOnlyList<Cover> cover, Rng rng)
        {
            if (Species("grass_tuft") == null && Species("elephant_grass") == null) return;
            const double cell = 0.8;
            // Where grass is refused and why, per band: the log line below.
            var why = new int[4, 4];   // band x (placed, track, earth, density)
            for (double x = -150; x < 150; x += cell)
            {
                for (double z = -40; z < 23; z += cell)
                {
                    double px = x + rng.Range(0, cell), pz = z + rng.Range(0, cell);
                    // (The Razorback's terraces: the tufts thrown further off their cells, so they do not stand in the rows
                    // the battle view looks along, the owner's screenshots of 2026-12-16. Drawn from the plants' own stream,
                    // and only on a map with terraces, so every other map's grass stands where it stood.)
                    bool terraced = _map.Walls.Length > 0;
                    if (terraced) { px += _plantRng.Range(-0.75, 0.75); pz += _plantRng.Range(-0.75, 0.75); }
                    var m = GroundView.Masks(g, px, pz);
                    int bandI = pz > 11 ? 0 : Coords.LaneDistance(pz, Lanes) < 3.5 ? 1 : pz > -10.5 ? 2 : 3;
                    // (A worn ground's mud is mostly patches the plants grow through: only its deepest, the paths' middles,
                    // standing water and the dug earth by the positions are bare.)
                    bool worn = g.Params.Wear > 0;
                    if (m.r > 90) { why[bandI, 1]++; continue; }             // the track
                    if (m.g > (worn ? 200 : 100) || (worn && m.b > 110)) { why[bandI, 2]++; continue; }   // fresh earth
                    if (NearCover(cover, px, pz, 0.6)) continue;
                    double patch = 0.5 + 0.5 * System.Math.Sin(px * 0.13 + System.Math.Sin(pz * 0.29) * 2.1)
                                             * System.Math.Cos(pz * 0.17 - px * 0.05);
                    bool firebase = _map.Base && F(px) < BaseEdge && pz > 0;
                    // (LZ X-Ray: the clearing the Hueys land in, short grass flattened by their rotors, PLAN §12.85.)
                    bool clearing = !_map.Base && F(px) < ClearingEdge;
                    double lane = Coords.LaneDistance(pz, Lanes);
                    double density;
                    float lo, hi;
                    // Dense everywhere men are not standing on bare earth: the
                    // reference's lanes are grass and fern with dark gaps, not
                    // lawn. Measured: the bare ground between tufts was what
                    // held the lane bands L* 12-17 over TARGET.jpg's.
                    if (pz > 11) { density = 0.95; lo = 0.6f; hi = 1.2f; }                 // foreground
                    else if (lane < 3.5) { density = 1.0; lo = 0.4f; hi = 0.85f; }        // the lanes: knee-high, as the reference's men stand in
                    else if (pz > -10.5) { density = 0.95; lo = 0.45f; hi = 1.0f; }       // between
                    else { density = 0.9; lo = 0.7f; hi = 1.25f; }                       // scrub, treeline edge
                    if (firebase) density *= 0.2;
                    // (Lowlands: on the paddies' dikes and their base's step, short grass and not much of it: a dike is a
                    // path between flooded fields, trodden.)
                    bool dikes = _lowlands && !double.IsNaN(g.Params.PaddyX0) && g.Terrace(px, pz) >= 0 && px < g.Params.PaddyX1
                                 && System.Math.Abs(pz - g.Params.PaddyMidZ) < g.Params.PaddyHalfZ + 1.5;
                    if (dikes) { density *= 0.3; hi = Mathf.Min(hi, 0.55f); lo = Mathf.Min(lo, 0.3f); }
                    // (A worn ground, GroundParams.Wear: LZ X-Ray since the owner's pictures of 2026-11-26. Its grass is thinner
                    // and the broad leaves take its place, below; nothing flattened by the rotors.)
                    bool lush = g.Params.Wear > 0;
                    if (clearing && !lush) { hi = Mathf.Min(hi, 0.5f); lo = Mathf.Min(lo, 0.25f); }
                    // (In front, where the broad leaves are fewest, the grass is most of what grows: it costs little.)
                    if (lush) density *= pz > 11 ? 0.9 : 0.6;
                    density *= 0.45 + 0.9 * patch;
                    // (And in clumps and clearings of their own, by a second, finer noise: wild ground, not a sown field.)
                    if (terraced)
                    {
                        double clump = Mathf.PerlinNoise((float)(px * 0.31 + 17.3), (float)(pz * 0.31 + 4.1));
                        density *= Mathf.Clamp01((float)(clump * 1.9 - 0.25));
                    }
                    // Lush: the broad leaves, most of what grows, knee to waist high, waist to chest away from the lanes
                    // (between them, where nobody's sight line runs low), and the odd aroid; whether or not grass is here.
                    // (Measured, PLAN §12.86: at the owner's screen they were most of a frame's drawing, the nearest the
                    // most, a leaf near the lens covering the most of the screen; so fewer in front, and none higher
                    // than a man's chest.)
                    if (lush && _plantRng.Next() < (pz > 11 ? 0.16 + 0.12 * patch : 0.32 + 0.24 * patch))
                    {
                        float top = pz > 11 ? 0.9f : lane < 2.2 ? 0.8f : lane < 4.2 ? 1.1f : 1.35f;
                        Plant(g, px + _plantRng.Range(-0.3, 0.3), pz + _plantRng.Range(-0.3, 0.3), (float)_plantRng.Range(0.45, top),
                              "fern", "fern", "calathea", "anthurium", _plantRng.Next() < 0.15 ? "aroid" : "calathea");
                    }
                    if (rng.Next() > density) { why[bandI, 3]++; continue; }
                    why[bandI, 0]++;
                    bool tall = pz < -10.5 && !clearing && rng.Next() < 0.1 + 0.25 * patch;
                    // (Not on a lane that runs through the scrub: the firebase's back lane, PLAN §12.124. A tuft in its place.)
                    if (tall && lane < 3.5) tall = false;
                    if (tall) Plant(g, px, pz, (float)rng.Range(2.0, 3.2), "elephant_grass");
                    else if (terraced && _plantRng.Next() < 0.22) Plant(g, px, pz, (float)_plantRng.Range(lo * 0.8, hi * 1.3), "fern", "understory", "elephant_grass");
                    else Plant(g, px, pz, (float)rng.Range(lo, hi) * (terraced ? (float)_plantRng.Range(0.7, 1.35) : 1f), "grass_tuft");
                    // Low broadleaf through the grass, under knee height: never
                    // above the sight lines the simulation assumes.
                    if (!tall && !lush && pz < 11 && _plantRng.Next() < 0.14 + 0.12 * patch)
                        Plant(g, px + _plantRng.Range(-0.3, 0.3), pz + _plantRng.Range(-0.3, 0.3),
                              (float)_plantRng.Range(0.35, 0.75), "fern", "calathea", "anthurium");
                }
            }
            string[] bands = { "foreground", "lanes", "between", "scrub" };
            var sb = new System.Text.StringBuilder("[LOV] grass placed / refused (track, earth, density):");
            for (int b = 0; b < 4; b++) sb.Append($" {bands[b]} {why[b, 0]} ({why[b, 1]}, {why[b, 2]}, {why[b, 3]})");
            Debug.Log(sb.ToString());
        }

        /// <summary>
        /// The lowlands: the forest the VC come out of, at their end of the map, closing up to the river's west bank.
        /// Canopy trees with their undergrowth on a jittered grid, thick behind the far lane, thinner between the lanes,
        /// a bamboo clump and a palm here and there; the lanes left open, as paths, and nothing tall in front of the near
        /// lane, where it would hide the fight from the lens (the foreground's own low plants are there).
        /// </summary>
        private void Forest(Ground g, IReadOnlyList<Cover> cover, Rng rng)
        {
            var p = g.Params;
            // The VC's end (the west, with the Americans in the east), and how far from the middle the forest begins.
            double sign = _east ? -1 : 1;
            const double cell = 4.2;
            for (double d0 = 4; d0 < 95; d0 += cell)
                for (double z = -46; z < 10.5; z += cell)
                {
                    double d = d0 + rng.Range(-1.6, 1.6), pz = z + rng.Range(-1.6, 1.6), x = sign * d;
                    // Its ragged edge toward the river; and nothing tall between the lens and the near lane.
                    // (Without a river, from where the map's forest begins: LZ X-Ray's, past the knoll.)
                    double open = _map.Forests.Length > 0 ? (sign > 0 ? _map.Forests[0].X0 : -_map.Forests[0].X1) - 6.5 : 12.0;
                    var (r0, r1) = double.IsNaN(p.RiverX0) ? (-open, open) : g.RiverAt(pz);
                    double edge = (sign < 0 ? -(r0 - 6.5) : r1 + 6.5) + System.Math.Sin(pz * 0.21) * 2.2 + rng.Range(-2, 2);
                    if (d < edge || pz > Lanes[0] - 3.4) continue;
                    double lane = Coords.LaneDistance(pz, Lanes);
                    if (lane < 3.4 || NearCover(cover, x, pz, 1.2)) continue;
                    bool between = pz > Lanes[Lanes.Length - 1] && pz < Lanes[0];
                    // (Between the lanes thinner where there is no river to keep the trees back: LZ X-Ray's far lane in sight.)
                    if (rng.Next() > (between ? (double.IsNaN(p.RiverX0) ? 0.12 : 0.45) : 0.92)) continue;
                    double roll = rng.Next();
                    if (roll < 0.12) { Plant(g, x, pz, (float)rng.Range(8, 12.5), "bamboo"); continue; }
                    if (roll < 0.2 && !between) { Plant(g, x, pz, (float)rng.Range(11, 15), "coconut_palm", "palm", "palm"); continue; }
                    float h = (float)(between ? rng.Range(6, 10) : rng.Range(10, 18));
                    if (Plant(g, x, pz, h, "jacaranda", "island_tree", "ficus", "island_tree", "jungle_tree", "jungle_tree"))
                        Undergrowth(g, x, pz, h);
                }
        }

        /// <summary>
        /// The lowlands' things (tools/blender/lowlands_mesh.py): sluice gates in the paddies' dikes beside the lanes (one
        /// where the simulation's far lane has its sluice gate, at the second step's foot), sunk into the dike, spanning
        /// it; and an ox cart left on the west bank behind the far lane, the VC's side, out of the way of the lens.
        /// </summary>
        /// <summary>How many of the lowlands' things (sluice gates, the cart) the dressing set out (merged into its meshes after).</summary>
        public int LowlandThings { get; private set; }

        private void Lowland(Ground g)
        {
            LowlandThings = 0;
            if (!Structures.Ready || Structures.Lowlands == null || double.IsNaN(g.Params.PaddyX0)) return;
            var gates = new List<(int, double)> { (1, Lanes[1] - 2.6), (2, Lanes[0] + 3.2), (0, Lanes[1] - 9.0), (3, Lanes[0] - 3.4) };
            // (Beside a third lane too, if there is one, behind it.)
            if (Lanes.Length > 2) gates.Add((2, Lanes[2] - 2.6));
            foreach (var (step, z) in gates)
            {
                double x = g.Boundary(step, z);
                float y = (float)g.HeightAt(x, z) - 0.32f;
                // (The dike runs across the lanes, near enough along z: the gate spans it, turned a quarter.)
                if (Structures.Place(transform, _built, "sluice_gate", Coords.World(x, z, y), 90f + (float)(_plantRng.Range(-6, 6))) != null) LowlandThings++;
            }
            if (!double.IsNaN(g.Params.RiverX0))
            {
                double cz = Lanes[1] - 6.5;
                double cx = g.RiverAt(cz).x0 - 7.5;
                if (Structures.Park(transform, _built, g, "ox_cart", cx, cz, 205f, 4.6f, 1.7f) != null) LowlandThings++;
            }
        }

        /// <summary>Reeds along the river's banks, at the water's edge: tall grass in clumps, off the lanes and the bridge.</summary>
        private void Reeds(Ground g, IReadOnlyList<Cover> cover, Rng rng)
        {
            var p = g.Params;
            if (double.IsNaN(p.RiverX0)) return;
            _planting = true;
            for (int side = 0; side < 2; side++)
                for (double z = -60; z < 24; z += rng.Range(0.7, 1.5))
                {
                    double lane = Coords.LaneDistance(z, Lanes);
                    if (lane < 2.6) continue;
                    // Out to where the water is a hand deep, and up the bank a little.
                    var (r0, r1) = g.RiverAt(z);
                    double bank = side == 0 ? r0 : r1;
                    double x = bank + (side == 0 ? -1 : 1) * rng.Range(-0.4, 1.8);
                    if (System.Math.Abs(g.HeightAt(x, z) - p.RiverWater) > 0.6) continue;
                    if (rng.Next() < 0.35 + 0.3 * System.Math.Sin(z * 0.23)) continue;
                    Plant(g, x, z, (float)rng.Range(1.4, 2.6), "elephant_grass");
                }
            _planting = false;
        }

        /// <summary>
        /// The rice: young plants in rows across each flooded step, a hand and a half apart, standing out of the water;
        /// not on the dikes, the path or cover, and kept out of the lanes' middle, where men have trodden it down.
        /// (Young rice, baked in Blender: tools/blender/plant_bake.py rice_grass, PLAN §12.59.)
        /// </summary>
        private void Rice(Ground g, IReadOnlyList<Cover> cover)
        {
            var p = g.Params;
            // (The rice baked for it, tools/blender/plant_bake.py rice_grass; grass tufts where it has not been.)
            string rice = Species("rice_grass") != null ? "rice_grass" : "grass_tuft";
            if (double.IsNaN(p.PaddyX0) || Species(rice) == null) return;
            _planting = true;
            int steps = g.FloodedSteps, n = 0;
            const double row = 0.5;
            for (double x = p.PaddyX0 - p.PaddyWave; x < p.PaddyX1 + p.PaddyWave; x += row)
                for (double z = p.PaddyMidZ - p.PaddyHalfZ + 0.6; z < p.PaddyMidZ + p.PaddyHalfZ - 0.6; z += row)
                {
                    int k = g.Terrace(x, z);
                    if (k < 0 || k >= steps) continue;
                    // Clear of the step's own dike and of the next one's face.
                    if (x < g.Boundary(k, z) + 0.8 || x > g.Boundary(k + 1, z) - 0.8) continue;
                    double lane = Coords.LaneDistance(z, Lanes);
                    if (lane < 1.3 || NearCover(cover, x, z, 0.3)) continue;
                    double px = x + _plantRng.Range(-0.08, 0.08), pz = z + _plantRng.Range(-0.08, 0.08);
                    // Only in the water: not up on the bank between the lanes or the path.
                    double water = g.TerraceLevel(k) + p.PaddyFlood;
                    if (g.HeightAt(px, pz) > water + 0.1) continue;
                    Plant(g, px, pz, (float)_plantRng.Range(0.5, 0.72), rice);
                    n++;
                }
            _planting = false;
            Debug.Log($"[LOV] rice: {n} plants on {steps} steps");
        }

        /// <summary>
        /// Concertina along the bank, broken where the bank is cut: the gaps are
        /// the crossings, which is where the brief says men cross.
        /// </summary>
        private void WireLine(Ground g, Rng rng)
        {
            var ring = Ring(0.45f, 0.022f, 20, 5);
            // In front of the firebase, where it was strung, and a few broken
            // runs further out that the fighting has left.
            var runs = new List<(double from, double to)> { (-52, -17) };
            for (int i = 0; i < 4; i++)
            {
                double a = rng.Range(-8, 34);
                runs.Add((a, a + rng.Range(3, 7)));
            }
            // (The lowlands: strung in front of the base alone, not across the paddies.)
            if (_lowlands) { runs.Clear(); runs.Add((-52, BaseEdge - 1)); }
            // The concertina, where it was built (clutter_mesh.py): each stretch of a run between the gaps a coil or
            // more, drawn out or squeezed to the stretch's length as concertina is, between its pickets.
            if (Structures.Clutter != null && Structures.Of("wire_coil") is Mesh coil)
            {
                foreach (var (from, to) in runs) Coils(g, rng, from, to, coil, Structures.Of("wire_coil_short"));
                return;
            }
            foreach (var (from, to) in runs)
            {
                for (double fx = from; fx < to; fx += 0.55)
                {
                    double x = F(fx);
                    // A gap where the bank is cut through: the crossings.
                    if (g.BermGate(x) < 0.35) continue;
                    double z = WireZ + System.Math.Sin(x * 0.3) * 0.25;
                    float y = (float)g.HeightAt(x, z);
                    var go = new GameObject("concertina");
                    go.transform.SetParent(transform, false);
                    go.transform.SetPositionAndRotation(Coords.World(x, z, y + 0.42f),
                        Quaternion.Euler((float)rng.Range(-8, 8), 90 + (float)rng.Range(-12, 12), 0));
                    go.AddComponent<MeshFilter>().sharedMesh = ring;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = Wire;
                    _built.Add(r);
                }
            }
        }

        /// <summary>A run of the wire as coils: broken where the bank is cut, each stretch in lengths of about one coil.</summary>
        private void Coils(Ground g, Rng rng, double from, double to, Mesh coil, Mesh shortCoil)
        {
            const double step = 0.25;
            var stretches = new List<(double start, double end)>();
            double start = double.NaN;
            int steps = (int)System.Math.Floor((to - from) / step);
            for (int i = 0; i <= steps + 1; i++)
            {
                double fx = System.Math.Min(to, from + i * step);
                bool open = i <= steps && g.BermGate(F(fx)) >= 0.35;
                if (open && double.IsNaN(start)) start = fx;
                if (open || double.IsNaN(start)) continue;
                stretches.Add((start, fx));
                start = double.NaN;
            }
            foreach (var (s0, end) in stretches)
            {
                double len = end - s0;
                if (len < 1.2) continue;
                bool brief = len < 3.6 && shortCoil != null;
                var mesh = brief ? shortCoil : coil;
                float built = brief ? 2.4f : 4.8f;
                int n = System.Math.Max(1, (int)System.Math.Round(len / built));
                for (int k = 0; k < n; k++)
                {
                    double a = end - len + len * k / n, b = end - len + len * (k + 1) / n;
                    double xa = F(a + 0.1), xb = F(b - 0.1);
                    double za = WireZ + System.Math.Sin(xa * 0.3) * 0.25, zb = WireZ + System.Math.Sin(xb * 0.3) * 0.25;
                    var pa = Coords.World(xa, za, (float)g.HeightAt(xa, za));
                    var pb = Coords.World(xb, zb, (float)g.HeightAt(xb, zb));
                    double xm = (xa + xb) * 0.5, zm = (za + zb) * 0.5;
                    var mid = (pa + pb) * 0.5f;
                    mid.y = Mathf.Min(mid.y, (float)g.HeightAt(xm, zm)) - 0.04f;
                    var along = pb - pa;
                    // (A little its own: each coil sits a hair higher or lower and leans a degree or two.)
                    float size = (float)rng.Range(0.92, 1.06);
                    var tilt = Quaternion.FromToRotation(Vector3.right, along.normalized) * Quaternion.Euler((float)rng.Range(-4, 4), 0, 0);
                    Structures.Place(transform, _built, mesh.name, mid, 0f, new Vector3(along.magnitude / (built + 0.14f), size, size), tilt);
                }
            }
        }

        /// <summary>
        /// A landing zone's ground between its positions (LZ X-Ray; the owner's pictures, 2026-11-26): the clearing's
        /// termite mounds of red laterite standing about, off the lanes and clear of the positions, some higher than a
        /// man; ammunition cans, crates and jerrycans behind the Americans' positions, where they were brought up; and the
        /// odd pile of sandbags. Placement from its own fork, so the plants stand where they stood.
        /// </summary>
        private void LandingZone(Ground g, IReadOnlyList<Cover> cover, Rng rng)
        {
            if (!Structures.Ready) return;
            int mounds = 0, stores = 0;
            var taken = new List<(double x, double z)>();
            if (Structures.Of("termite_a") != null)
            {
                var names = new[] { "termite_a", "termite_b", "termite_a", "termite_c" };
                for (int i = 0; i < 60 && mounds < 16; i++)
                {
                    double x = rng.Range(-44, 34), z = rng.Range(-17, 16);
                    if (Coords.LaneDistance(z, Lanes) < 3.6 || NearCover(cover, x, z, 2.2)) continue;
                    // (Not in front of the near lane, where the biggest would stand between the lens and the fight.)
                    string name = names[rng.Int(0, z > Lanes[0] ? 2 : names.Length)];
                    float s = (float)rng.Range(0.7, z > Lanes[0] ? 0.9 : 1.2);
                    float y = Mathf.Min((float)g.HeightAt(x - 1, z), (float)g.HeightAt(x + 1, z)) - 0.1f;
                    if (Structures.Place(transform, _built, name, Coords.World(x, z, y), (float)rng.Range(0, 360), new Vector3(s, s, s)) != null)
                    {
                        mounds++;
                        taken.Add((x, z));
                    }
                }
            }
            if (Structures.Clutter != null)
            {
                var kinds = new (string key, float length, float width)[]
                {
                    ("clutter_cans", 1.26f, 0.49f), ("clutter_crates", 2.25f, 1.28f), ("clutter_jerrycans", 1.17f, 0.76f), ("clutter_cans", 1.26f, 0.49f),
                };
                // (Which way is the Americans' end: the west, or the east where a map has them there.)
                double us = _east ? 1 : -1;
                foreach (var c in cover)
                {
                    // Behind the Americans' positions: the half of the map that is theirs.
                    if (c.X * us < 4) continue;
                    var (key, length, width) = kinds[rng.Int(0, kinds.Length)];
                    double x = c.X + us * (c.Length * 0.5 + rng.Range(1.2, 2.8)), z = c.Z + (rng.Next() < 0.5 ? -1 : 1) * rng.Range(2.4, 3.6);
                    if (Coords.LaneDistance(z, Lanes) < 2.0 || NearCover(cover, x, z, 0.3)) continue;
                    if (Structures.Park(transform, _built, g, key, x, z, (float)rng.Range(0, 360), length, width) != null) stores++;
                    taken.Add((x, z));
                }
            }
            // The sourced ones (dressing_import.py), from a fork of their own so that everything above stands where it
            // stood: the scanned mound, tall and spired, among the built ones (never in front, where it would stand between
            // the lens and the fight); and ammunition crates stacked and jerrycans by the Americans' positions.
            int scanned = 0, brought = 0;
            if (Structures.Dressing != null && Structures.Of("dress_termite") != null)
            {
                var more = rng.Fork("sourced");
                bool Free(double x, double z, double r)
                {
                    foreach (var (tx, tz) in taken) if ((x - tx) * (x - tx) + (z - tz) * (z - tz) < r * r) return false;
                    return true;
                }
                for (int i = 0; i < 60 && scanned < 6; i++)
                {
                    double x = more.Range(-44, 34), z = more.Range(-17, Lanes[0]);
                    if (Coords.LaneDistance(z, Lanes) < 3.6 || NearCover(cover, x, z, 2.2) || !Free(x, z, 4.0)) continue;
                    float s = (float)more.Range(0.6, 1.0);
                    float y = Mathf.Min((float)g.HeightAt(x - 0.8, z), (float)g.HeightAt(x + 0.8, z)) - 0.12f;
                    if (Structures.Place(transform, _built, "dress_termite", Coords.World(x, z, y), (float)more.Range(0, 360), new Vector3(s, s, s)) == null) continue;
                    taken.Add((x, z));
                    scanned++;
                }
                double us = _east ? 1 : -1;
                foreach (var c in cover)
                {
                    if (c.X * us < 4 || more.Next() < 0.5) continue;
                    bool crates = more.Next() < 0.6;
                    double x = c.X + us * (c.Length * 0.5 + more.Range(1.0, 2.4)), z = c.Z + (more.Next() < 0.5 ? -1 : 1) * more.Range(2.4, 3.4);
                    float yaw = (float)more.Range(0, 360);
                    if (Coords.LaneDistance(z, Lanes) < 2.0 || NearCover(cover, x, z, 0.3) || !Free(x, z, 1.6)) continue;
                    if (crates ? CrateStack(g, x, z, yaw) : Structures.Park(transform, _built, g, "dress_jerrycans", x, z, yaw, 0.34f, 1.11f) != null)
                    {
                        taken.Add((x, z));
                        brought++;
                    }
                }
            }
            Debug.Log($"[LOV] landing zone: {mounds} termite mounds and {scanned} scanned, {stores} stores and {brought} sourced");
        }

        /// <summary>
        /// The stores lying about a base (clutter_mesh.py): ammunition cans, crates, jerrycans and drums by the trucks
        /// and round the tower's foot, and a pile of sandbags or two. A place is used only if nothing else stands there:
        /// no vehicle, not the tower's legs, not a lane (men form up in them), not water, and inside the wall.
        /// </summary>
        private void Stores(Ground g, double tx, double tz)
        {
            var spots = new (double x, double z, float yaw, string key, float length, float width)[]
            {
                (-39.8, 0.9, 20f, "clutter_cans", 1.26f, 0.49f), (-41.6, -0.4, -8f, "clutter_crates", 2.25f, 1.28f),
                (-47.8, 0.7, 85f, "clutter_jerrycans", 1.17f, 0.76f), (-49.8, -2.0, 0f, "clutter_drums", 1.23f, 1.36f),
                (-30.6, 1.3, 172f, "clutter_jerrycans", 1.17f, 0.76f), (-22.8, -2.6, 64f, "clutter_cans", 1.26f, 0.49f),
                (-35.4, -12.6, 95f, "clutter_crates", 2.25f, 1.28f), (-42.6, -10.4, 160f, "clutter_cans", 1.26f, 0.49f),
                (-44.8, -13.2, 30f, "clutter_drums", 1.23f, 1.36f), (-37.2, -9.8, -20f, "clutter_jerrycans", 1.17f, 0.76f),
                (-50.2, -11.0, 110f, "clutter_crates", 2.25f, 1.28f), (-27.8, -11.8, 12f, "clutter_drums", 1.23f, 1.36f),
            };
            int placed = 0;
            foreach (var (fx, z, fyaw, key, length, width) in spots)
            {
                if (fx > BaseEdge - 4.0) continue;
                double x = F(fx);
                if (!Clear(g, x, z, 0.5 * Mathf.Max(length, width) + 0.3, tx, tz)) continue;
                float yaw = _east ? 180f - fyaw : fyaw;
                if (Structures.Park(transform, _built, g, key, x, z, yaw, length, width) != null) placed++;
            }
            // The sourced stores (dressing_import.py): crates and drums under a tarpaulin, a row of jerrycans, ammunition crates
            // stacked; and a squad tent or two at the back of the base, where there is room for one, on ground level enough.
            if (Structures.Dressing != null)
            {
                foreach (var (fx, z0, fyaw, key, length, width) in new (double, double, float, string, float, float)[]
                {
                    (-33.0, -16.4, 8f, "dress_stores", 1.92f, 3.82f), (-26.6, -15.8, 84f, "dress_jerrycans", 0.34f, 1.11f),
                    (-39.2, -15.6, 72f, "crate stack", 1.0f, 0.7f), (-51.6, 1.2, 15f, "crate stack", 1.0f, 0.7f),
                    (-29.8, 1.6, 0f, "dress_jerrycans", 0.34f, 1.11f), (-47.0, -16.6, 100f, "dress_stores", 1.92f, 3.82f),
                })
                {
                    // (The firebase's back lane, PLAN §12.124, runs past the base's rear at z -19: the stores at its back are
                    // brought 3 m in from it, inside the wall's end, rather than left off by Clear. The crate stack by the tower
                    // stays where it was, clear of both; the stores at x -47 would stand on the drums there, and are left off.)
                    double z = !_lowlands && Lanes.Length > 2 && z0 < -15.7 && fx > -40 ? z0 + 3.0 : z0;
                    if (fx > BaseEdge - 4.0) continue;
                    double x = F(fx);
                    if (!Clear(g, x, z, 0.5 * Mathf.Max(length, width) + 0.3, tx, tz)) continue;
                    float yaw = _east ? 180f - fyaw : fyaw;
                    if (key == "crate stack" ? CrateStack(g, x, z, yaw) : Structures.Park(transform, _built, g, key, x, z, yaw, length, width) != null)
                    {
                        float tall = key == "dress_stores" ? 0.9f : key == "dress_jerrycans" ? 0.47f : 0.74f;
                        Parked.Add((Coords.World(x, z, (float)g.HeightAt(x, z)), Quaternion.Euler(0, yaw, 0) * Vector3.right, length, width, tall));
                        placed++;
                    }
                }
                int tents = 0;
                foreach (var (fx, z, fyaw) in new[] { (-42.0, -21.0, 0f), (-55.0, -20.0, 90f), (-31.0, -21.5, 0f), (-57.5, 0.6, 90f) })
                {
                    if (tents == 2) break;
                    double x = F(fx);
                    if (fx > BaseEdge - 6.0 || !Clear(g, x, z, 3.4, tx, tz) || !Level(g, x, z, 2.4, 0.35)) continue;
                    float yaw = _east ? 180f - fyaw : fyaw;
                    if (Structures.Park(transform, _built, g, "dress_tent", x, z, yaw, 4.67f, 4.65f) == null) continue;
                    Parked.Add((Coords.World(x, z, (float)g.HeightAt(x, z)), Quaternion.Euler(0, yaw, 0) * Vector3.right, 4.67f, 4.65f, 1.0f));
                    tents++;
                    placed++;
                }
            }
            // Sandbags piled ready to be filled into a wall: two short low runs, one on the other.
            if (Bags.Ready)
                foreach (var (fx, z, along) in new[] { (-46.6, -10.2, 0.0), (-24.6, 0.6, 1.0) })
                {
                    double x = F(fx);
                    if (fx > BaseEdge - 4.0 || !Clear(g, x, z, 1.4, tx, tz)) continue;
                    double dx = along > 0.5 ? 0 : 0.9, dz = along > 0.5 ? 0.9 : 0;
                    Bags.Wall(transform, _built, g, x - dx, z - dz, x + dx, z + dz, 0.32f, true, 3000 + placed);
                    Bags.Wall(transform, _built, g, x - dx * 0.6, z - dz * 0.6, x + dx * 0.6, z + dz * 0.6, 0.3f, true, 3101 + placed, 0.26f);
                    placed++;
                }
            Debug.Log($"[LOV] stores: {placed} placed");
        }

        /// <summary>
        /// Ammunition crates as they are left by a position (dressing_import.py's dress_ammocrate): two side by side and one
        /// across them, a little askew. False if the crate was not brought in.
        /// </summary>
        private bool CrateStack(Ground g, double x, double z, float yaw)
        {
            if (Structures.Of("dress_ammocrate") == null) return false;
            var turn = Quaternion.Euler(0, yaw, 0);
            float y = Mathf.Min((float)g.HeightAt(x, z), Mathf.Min((float)g.HeightAt(x + 0.4, z), (float)g.HeightAt(x - 0.4, z))) - 0.02f;
            foreach (var (along, across, up, twist) in new[] { (0f, -0.18f, 0f, 0f), (0.03f, 0.18f, 0f, 3f), (0f, 0f, 0.37f, 84f) })
            {
                var at = Coords.World(x, z, y) + turn * new Vector3(along, up, across);
                Structures.Place(transform, _built, "dress_ammocrate", at, yaw + twist);
            }
            return true;
        }

        /// <summary>Is the ground within that radius of a point level to within that rise (metres)?</summary>
        private static bool Level(Ground g, double x, double z, double r, double rise)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            for (int i = 0; i < 9; i++)
            {
                double a = i * System.Math.PI / 4, d = i == 8 ? 0 : r;
                double h = g.HeightAt(x + d * System.Math.Cos(a), z + d * System.Math.Sin(a));
                lo = System.Math.Min(lo, h); hi = System.Math.Max(hi, h);
            }
            return hi - lo <= rise;
        }

        /// <summary>
        /// What lies about the field, on every map (dressing_import.py, the Sketchfab models the owner approved on
        /// 2026-12-06): mossy boulders and fallen trunks. None of them is cover, which the simulation does not know of, so
        /// none lies where a man might be taken to be using it: never in a lane, never by a position; nor on the track, in
        /// dug earth or in water, nor in a base or a landing zone's clearing. In front of the near lane only small ones,
        /// below the sight lines (under 0.65 m). From its own fork, drawn last, so everything else stands where it stood.
        /// </summary>
        private void Strewn(Ground g, IReadOnlyList<Cover> cover, Rng rng)
        {
            if (!Structures.Ready || Structures.Dressing == null || Structures.Of("dress_boulder") == null) return;
            double near = Lanes.Max();
            bool worn = g.Params.Wear > 0;
            int rocks = 0, logs = 0;
            for (int i = 0; i < 500 && rocks + logs < 28; i++)
            {
                // Nearly half in front of the near lane, where they are seen whole: behind the far lane the elephant grass
                // stands higher than a boulder, and between the lanes the firebase has its track.
                // (In front, no nearer than the bottom of the battle view's picture. Behind, a boulder big enough to stand
                // in its own clearing of the elephant grass; a log there would be lost in it.)
                double x = rng.Range(-80, 80), z = rng.Next() < 0.45 ? rng.Range(near + 3.6, near + 6.5) : rng.Range(-24, near);
                bool front = z > near, scrub = z < ScrubNearZ;
                bool log = !scrub && rng.Next() < 0.5;
                float s = (float)(front ? rng.Range(0.45, 0.7) : log ? rng.Range(0.7, 1.1) : scrub ? rng.Range(1.0, 1.5) : rng.Range(0.8, 1.3));
                double r = (log ? 1.3 : 1.2) * s;
                float yaw = (float)rng.Range(0, 360);
                if (Coords.LaneDistance(z, Lanes) < 3.2 + r || NearCover(cover, x, z, 1.2 + r)) continue;
                if (_map.Base ? F(x) < BaseEdge + 4 : F(x) < ClearingEdge) continue;
                if (Wet(x, z) || Wet(x + r, z) || Wet(x - r, z) || Wet(x, z + r) || Wet(x, z - r)) continue;
                var m = GroundView.Masks(g, x, z);
                if (m.r > 90 || m.g > (worn ? 200 : 100) || (worn && m.b > 110)) continue;
                // Bedded in: on the lowest of the ground under it, and a little into it.
                float y = Mathf.Min(Mathf.Min((float)g.HeightAt(x + r, z), (float)g.HeightAt(x - r, z)),
                                    Mathf.Min((float)g.HeightAt(x, z + r), (float)g.HeightAt(x, z - r))) - 0.08f * s;
                if (Structures.Place(transform, _built, log ? "dress_log" : "dress_boulder", Coords.World(x, z, y), yaw, new Vector3(s, s, s)) == null) continue;
                // (A boulder is round, a log long: what keeps the grass off it is a little short of either's reach, so that
                // the grass grows up round its edges.)
                _strewn.Add((x, z, r * (log ? 0.6 : scrub ? 1.25 : 0.85)));
                if (log) logs++; else rocks++;
            }
            Debug.Log($"[LOV] strewn: {rocks} boulders, {logs} logs ({string.Join(", ", _strewn.Take(40).Select(t => $"{t.x:F0},{t.z:F0}"))})");
        }

        /// <summary>Where a rock or a log lies (Strewn): its middle and the radius nothing grows in.</summary>
        private readonly List<(double x, double z, double r)> _strewn = new List<(double, double, double)>();

        private bool OnStrewn(double x, double z)
        {
            foreach (var (sx, sz, r) in _strewn)
                if ((x - sx) * (x - sx) + (z - sz) * (z - sz) < r * r) return true;
            return false;
        }

        /// <summary>Is a round place of that radius free of vehicles, the tower's legs, the lanes and water?</summary>
        private bool Clear(Ground g, double x, double z, double r, double tx, double tz)
        {
            if (Coords.LaneDistance(z, Lanes) < 2.6 + r) return false;
            if (System.Math.Sqrt((x - tx) * (x - tx) + (z - tz) * (z - tz)) < 2.8 + r) return false;
            if (Wet(x, z) || Wet(x + r, z) || Wet(x - r, z) || Wet(x, z + r) || Wet(x, z - r)) return false;
            var p = Coords.World(x, z, 0f);
            foreach (var (at, along, length, width, _) in Parked)
            {
                var d = p - at;
                d.y = 0;
                var a = new Vector3(along.x, 0, along.z).normalized;
                var across = Vector3.Cross(Vector3.up, a);
                if (Mathf.Abs(Vector3.Dot(d, a)) < length * 0.5f + r + 0.3f && Mathf.Abs(Vector3.Dot(d, across)) < width * 0.5f + r + 0.3f) return false;
            }
            return true;
        }

        /// <summary>A thin torus: one loop of a concertina coil.</summary>
        private static Mesh Ring(float radius, float tube, int segments, int sides)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                var centre = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0);
                var outward = centre.normalized;
                for (int j = 0; j <= sides; j++)
                {
                    float b = j * Mathf.PI * 2 / sides;
                    var n = outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    verts.Add(centre + n * tube);
                    norms.Add(n);
                }
            }
            for (int i = 0; i < segments; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = i * (sides + 1) + j, b = a + sides + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            }
            var m = new Mesh { name = "concertina loop" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0);
            return m;
        }

        /// <summary>
        /// The firebase compound, at the west end and in the middle distance —
        /// as in TARGET.jpg, where the near lane's men stand in front of the
        /// trucks and the tower stands behind them. The first grey-box put it
        /// between the near lane and the lens, and a truck filled the frame.
        /// Its sandbagged front edge and the wire before it are the near lane's
        /// far boundary here.
        /// </summary>
        private void Firebase(Ground g)
        {
            // Perimeter revetment: the front facing the near lane, and the east
            // side facing the track.
            for (double x = -52; x < BaseEdge - 3; x += 2.6)
                Wall(g, F(x), 2.6, 2.6, 1.1, 0.9);
            // (With a gate in it where the far lane runs out through the wire: the wall used to stand
            // across the lane, and every squad raised there walked through it.)
            for (double z = -14.6; z < 2.6; z += 2.6)
                if (Coords.LaneDistance(z, Lanes) > LaneGate) Wall(g, F(BaseEdge - 3.5), z, 0.9, 1.1, 2.6);

            // The watchtower: real elevation for whoever holds it. Its top sits
            // about 7 degrees above the horizon, as the reference's does.
            // (Behind the far lane, not astride it: its legs stood where that lane's squads form up.)
            double tx = _map.Posts.Length > 0 ? _map.Posts[0].X : Map.TowerX, tz = _map.Posts.Length > 0 ? _map.Posts[0].Z : Map.TowerZ;
            float ty = (float)g.HeightAt(tx, tz);
            if (Structures.Ready)
            {
                // Built, and in members (they come apart when it is brought down). Its middle stands behind
                // where its men stand, so that they are half a metre inside its front rail and the ladder
                // they climb comes up through the deck before them.
                double mz = tz - StructureSet.TowerBehind;
                float foot = (float)g.HeightAt(tx, mz);
                // In a group of its own, not merged into the dressing's meshes: it can lean, fall and come apart
                // (MatchOptions.Destruction, TowerView).
                _tower = new GameObject("watchtower").transform;
                _tower.SetParent(transform, false);
                TowerFoot = Coords.World(tx, mz, foot);
                var members = new List<Renderer>();
                foreach (string member in StructureSet.TowerMembers)
                {
                    // (The set's own tower, the bamboo one on Rice Fields, by the timber tower's names: it comes apart the same way.)
                    var placed = Structures.Place(_tower, members, (Structures.TowerPrefix ?? "") + member, TowerFoot, 0f);
                    if (placed != null) placed.name = member;
                }
                // In the pieces it comes apart into when it is brought down (TowerView): its bracing in panels, its
                // legs cut at its girts, a timber a leg a bay; its deck in three, its cabin a side at a time, its roof
                // a sheet at a time with the rafters under it, its ladder in two.
                Renderer Member(string name) => members.Find(r => r != null && r.name == name);
                if (Member("tower_braces") is Renderer braces) Panels(braces, DeckHeight);
                if (Member("tower_legs") is Renderer legs) TowerBreaks = Cut(legs, new[] { BreakHeight, 2f * BreakHeight }, true);
                if (Member("tower_ladder") is Renderer ladder) Cut(ladder, new[] { DeckHeight * 0.5f }, false);
                // (Its planks lie in rows across z, its roof's sheets side by side along x: the script's y and x.)
                if (Member("tower_deck") is Renderer deck) Split(deck, c => Band(c.z, 3));
                if (Member("tower_roof") is Renderer roof) Split(roof, c => Band(c.x, 3));
                if (Member("tower_cabin") is Renderer cabin) Split(cabin, c => Mathf.Abs(c.x) >= Mathf.Abs(c.z) ? (c.x >= 0 ? 0 : 2) : (c.z >= 0 ? 1 : 3));
                if (Bags.Ready)
                {
                    // Bags waist-high round three sides of the deck; the side the ladder comes up is the rail alone.
                    // (A wall to a mesh: each comes off on its own.)
                    float deckAt = foot + DeckHeight;
                    var walls = new[] { (tx - 1.55, mz - 1.5, tx + 1.55, mz - 1.5), (tx - 1.5, mz - 1.3, tx - 1.5, mz + 1.6), (tx + 1.5, mz - 1.3, tx + 1.5, mz + 1.6) };
                    for (int k = 0; k < walls.Length; k++)
                    {
                        var bags = new List<Renderer>();
                        var (x0, z0, x1, z1) = walls[k];
                        Bags.Wall(_tower, bags, g, x0, z0, x1, z1, 0.5f, true, 2001 + k, level: deckAt);
                        Merge(_tower, bags, $"tower bags {k}");
                    }
                }
            }
            else
            {
                for (int i = 0; i < 4; i++)
                {
                    double lx = tx + (i % 2 == 0 ? -1.3 : 1.3), lz = tz + (i < 2 ? -1.3 : 1.3);
                    Prim(PrimitiveType.Cube, Coords.World(lx, lz, ty + 4.2f), new Vector3(0.28f, 8.4f, 0.28f), Timber, "tower leg");
                }
                Prim(PrimitiveType.Cube, Coords.World(tx, tz, ty + 9.0f), new Vector3(3.4f, 1.3f, 3.4f), Timber, "tower cabin");
                Prim(PrimitiveType.Cube, Coords.World(tx, tz, ty + 10.2f), new Vector3(4.0f, 0.22f, 4.0f), Timber, "tower roof");
            }

            // The vehicle park inside the wire: two M35s and the jeep, each on its wheels on the ground under it,
            // and not in a row: one truck nose to the gate, one backed in, the jeep left where it stopped.
            var park = new[] { (-34.3, -1.6, 176f, 7.0f, 2.4f, 2.9f, "m35_covered"), (-26.2, -0.9, 3f, 7.0f, 2.4f, 2.9f, "m35_open"),
                               (-45.0, -1.2, 152f, 3.6f, 1.7f, 1.8f, "jeep") };
            // (The lowlands' base is smaller: its trucks further back, on its own step.)
            if (_lowlands) park = new[] { (-37.5, -1.6, 176f, 7.0f, 2.4f, 2.9f, "m35_covered"), (-44.5, -0.9, 3f, 7.0f, 2.4f, 2.9f, "m35_open"),
                                          (-50.0, -1.2, 152f, 3.6f, 1.7f, 1.8f, "jeep") };
            foreach (var (fx, vz, fyaw, len, wide, h, key) in park)
            {
                double vx = F(fx);
                float yaw = _east ? 180f - fyaw : fyaw;
                float vy = (float)g.HeightAt(vx, vz);
                Parked.Add((Coords.World(vx, vz, vy), Quaternion.Euler(0, yaw, 0) * Vector3.right, len, wide, h));
                if (Structures.Ready && Structures.Park(transform, _built, g, key, vx, vz, yaw, len, wide) != null) continue;
                Prim(PrimitiveType.Cube, Coords.World(vx, vz, vy + h * 0.5f), new Vector3(len, h, wide), Vehicle, "vehicle");
            }
            if (Structures.Ready && Structures.Clutter != null) Stores(g, tx, tz);
        }

        /// <summary>The bays of the tower's bracing, one above the other between its girts, on each of its faces.</summary>
        public const int TowerBays = 3;

        /// <summary>
        /// The tower's bracing cut into its panels: a face's crossed braces in one bay, with the girt above them and
        /// their bolt, a mesh each, named "tower_braces {face} {bay}" (faces 0 to 3 are +x, +z, -x, -z; bays from the
        /// ground up). A hit takes one panel off, not the whole of the bracing (TowerView). Left whole if its mesh
        /// cannot be read.
        /// </summary>
        private static void Panels(Renderer braces, float deck)
        {
            var mesh = braces.GetComponent<MeshFilter>().sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var v = mesh.vertices;
            var n = mesh.normals;
            var uv = mesh.uv;
            var tan = mesh.tangents;
            float bay = deck / TowerBays;
            for (int face = 0; face < 4; face++)
                for (int b = 0; b < TowerBays; b++)
                {
                    var map = new Dictionary<int, int>();
                    var pv = new List<Vector3>(); var pn = new List<Vector3>(); var puv = new List<Vector2>(); var pt = new List<Vector4>();
                    var tris = new List<int>[mesh.subMeshCount];
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        tris[s] = new List<int>();
                        var t = mesh.GetTriangles(s);
                        for (int k = 0; k < t.Length; k += 3)
                        {
                            var c = (v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f;
                            int f = Mathf.Abs(c.x) >= Mathf.Abs(c.z) ? (c.x >= 0 ? 0 : 2) : (c.z >= 0 ? 1 : 3);
                            if (f != face || Mathf.Clamp(Mathf.FloorToInt(c.y / bay), 0, TowerBays - 1) != b) continue;
                            for (int j = 0; j < 3; j++)
                            {
                                int o = t[k + j];
                                if (!map.TryGetValue(o, out int m))
                                {
                                    map[o] = m = pv.Count;
                                    pv.Add(v[o]);
                                    if (n.Length > 0) pn.Add(n[o]);
                                    if (uv.Length > 0) puv.Add(uv[o]);
                                    if (tan.Length > 0) pt.Add(tan[o]);
                                }
                                tris[s].Add(m);
                            }
                        }
                    }
                    if (pv.Count == 0) continue;
                    var part = new Mesh { name = $"tower_braces {face} {b}" };
                    part.SetVertices(pv);
                    if (pn.Count > 0) part.SetNormals(pn);
                    if (puv.Count > 0) part.SetUVs(0, puv);
                    if (pt.Count > 0) part.SetTangents(pt);
                    part.subMeshCount = tris.Length;
                    for (int s = 0; s < tris.Length; s++) part.SetTriangles(tris[s], s);
                    part.RecalculateBounds();
                    var go = new GameObject(part.name);
                    go.transform.SetParent(braces.transform.parent, false);
                    go.transform.SetLocalPositionAndRotation(braces.transform.localPosition, braces.transform.localRotation);
                    go.AddComponent<MeshFilter>().sharedMesh = part;
                    go.AddComponent<MeshRenderer>().sharedMaterials = braces.sharedMaterials;
                }
            Destroy(braces.gameObject);
        }

        /// <summary>A point of a mesh with what it carries, to cut a mesh through.</summary>
        private struct Vtx
        {
            public Vector3 P, N;
            public Vector2 U;
            public Vector4 T;
            public static Vtx Lerp(Vtx a, Vtx b, float k)
                => new Vtx { P = Vector3.Lerp(a.P, b.P, k), N = Vector3.Lerp(a.N, b.N, k).normalized, U = Vector2.Lerp(a.U, b.U, k), T = Vector4.Lerp(a.T, b.T, k) };
        }

        /// <summary>What of a polygon is above a height (or below it); the points made on the cut are added to a list.</summary>
        private static List<Vtx> Clip(List<Vtx> poly, float y, bool above, List<Vtx> cut)
        {
            var o = new List<Vtx>();
            for (int i = 0; i < poly.Count; i++)
            {
                Vtx a = poly[i], b = poly[(i + 1) % poly.Count];
                bool ina = above ? a.P.y >= y : a.P.y <= y, inb = above ? b.P.y >= y : b.P.y <= y;
                if (ina) o.Add(a);
                if (ina != inb)
                {
                    var c = Vtx.Lerp(a, b, (y - a.P.y) / (b.P.y - a.P.y));
                    o.Add(c);
                    cut.Add(c);
                }
            }
            return o;
        }

        /// <summary>Where the tower breaks when it buckles, metres above its foot: its first girt (tools/blender/firebase_mesh.py, DECK / 3).</summary>
        public const float TowerBreak = 2.8f;

        /// <summary>
        /// A member of the tower cut through at heights, a mesh a section, and (by quadrants) a mesh a leg: named
        /// "{its name} {section}" or "{its name} {section} {leg}", from the ground up (legs 0 to 3 by the quadrant of the
        /// plan they stand in). Each broken end is closed with a splintered point, so that a timber is not seen to be
        /// hollow. True if it was cut; left whole if its mesh cannot be read.
        /// </summary>
        private static bool Cut(Renderer whole, float[] heights, bool quadrants)
        {
            var mesh = whole.GetComponent<MeshFilter>().sharedMesh;
            if (mesh == null || !mesh.isReadable) return false;
            var v = mesh.vertices;
            var n = mesh.normals;
            var uv = mesh.uv;
            var tan = mesh.tangents;
            Vtx At(int i) => new Vtx { P = v[i], N = n.Length > i ? n[i] : Vector3.up, U = uv.Length > i ? uv[i] : Vector2.zero, T = tan.Length > i ? tan[i] : Vector4.zero };
            int Leg(Vector3 c) => quadrants ? (c.x >= 0 ? 1 : 0) + (c.z >= 0 ? 2 : 0) : 0;
            for (int b = 0; b <= heights.Length; b++)
            {
                float lo = b > 0 ? heights[b - 1] : float.NegativeInfinity, hi = b < heights.Length ? heights[b] : float.PositiveInfinity;
                for (int leg = 0; leg < (quadrants ? 4 : 1); leg++)
                {
                    var pv = new List<Vector3>(); var pn = new List<Vector3>(); var puv = new List<Vector2>(); var pt = new List<Vector4>();
                    var tris = new List<int>[mesh.subMeshCount];
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        tris[s] = new List<int>();
                        var t = mesh.GetTriangles(s);
                        var under = new List<Vtx>();
                        var over = new List<Vtx>();
                        for (int k = 0; k < t.Length; k += 3)
                        {
                            if (Leg((v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f) != leg) continue;
                            var poly = new List<Vtx> { At(t[k]), At(t[k + 1]), At(t[k + 2]) };
                            if (b > 0) poly = Clip(poly, lo, true, under);
                            if (b < heights.Length && poly.Count >= 3) poly = Clip(poly, hi, false, over);
                            if (poly.Count < 3) continue;
                            int first = pv.Count;
                            foreach (var q in poly) { pv.Add(q.P); pn.Add(q.N); puv.Add(q.U); pt.Add(q.T); }
                            for (int j = 1; j + 1 < poly.Count; j++) { tris[s].Add(first); tris[s].Add(first + j); tris[s].Add(first + j + 1); }
                        }
                        // Its broken ends closed: the end it was cut from below (facing down), and from above (facing up).
                        Caps(under, Vector3.down, pv, pn, puv, pt, tris[s]);
                        Caps(over, Vector3.up, pv, pn, puv, pt, tris[s]);
                    }
                    if (pv.Count == 0) continue;
                    string name = quadrants ? $"{whole.name} {b} {leg}" : $"{whole.name} {b}";
                    Piece(whole, name, pv, pn, puv, pt, tris, n.Length > 0, uv.Length > 0, tan.Length > 0);
                }
            }
            Destroy(whole.gameObject);
            return true;
        }

        /// <summary>
        /// The ends a cut left, closed: the points made on it gathered into the ends they ring (each within 0.35 m of
        /// another of its own), each closed round its middle with a splinter standing out of it the way it faces.
        /// </summary>
        private static void Caps(List<Vtx> cut, Vector3 face, List<Vector3> pv, List<Vector3> pn, List<Vector2> puv, List<Vector4> pt, List<int> tris)
        {
            var rings = new List<List<Vtx>>();
            foreach (var c in cut)
            {
                var ring = rings.Find(r => r.Exists(o => (o.P - c.P).sqrMagnitude < 0.35f * 0.35f));
                if (ring == null) rings.Add(ring = new List<Vtx>());
                if (!ring.Exists(o => (o.P - c.P).sqrMagnitude < 1e-6f)) ring.Add(c);
            }
            for (int r = 0; r < rings.Count; r++)
            {
                var ring = rings[r];
                if (ring.Count < 3) continue;
                var mid = Vector3.zero;
                foreach (var c in ring) mid += c.P;
                mid /= ring.Count;
                ring.Sort((x, y) => Mathf.Atan2(x.P.z - mid.z, x.P.x - mid.x).CompareTo(Mathf.Atan2(y.P.z - mid.z, y.P.x - mid.x)));
                float spread = 0f;
                foreach (var c in ring) spread = Mathf.Max(spread, (c.P - mid).magnitude);
                var tip = mid + face * (0.2f + 0.25f * ((r * 7 + ring.Count) % 4) / 3f) * spread * 2f
                          + new Vector3(r % 2 == 0 ? 0.25f : -0.25f, 0f, r % 3 == 0 ? 0.2f : -0.2f) * spread;
                int c0 = pv.Count;
                pv.Add(tip); pn.Add(face); puv.Add(ring[0].U); pt.Add(ring[0].T);
                foreach (var c in ring) { pv.Add(c.P); pn.Add(face); puv.Add(c.U); pt.Add(c.T); }
                for (int j = 0; j < ring.Count; j++)
                {
                    int a = c0 + 1 + j, z = c0 + 1 + (j + 1) % ring.Count;
                    // (Unity's front faces turn clockwise as seen: from above, the ring sorted by its angle turns the other way.)
                    if (face.y < 0) { tris.Add(c0); tris.Add(a); tris.Add(z); }
                    else { tris.Add(c0); tris.Add(z); tris.Add(a); }
                }
            }
        }

        /// <summary>
        /// A member of the tower split into pieces whole timber by whole timber (and sheet by sheet): each part of its
        /// mesh that holds together, put in the piece its middle says, named "{its name} {piece}". Left whole if its
        /// mesh cannot be read.
        /// </summary>
        private static void Split(Renderer whole, System.Func<Vector3, int> piece)
        {
            var mesh = whole.GetComponent<MeshFilter>().sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var v = mesh.vertices;
            var n = mesh.normals;
            var uv = mesh.uv;
            var tan = mesh.tangents;
            // The parts that hold together: the vertices joined by a triangle, and those at the same place.
            var root = new int[v.Length];
            for (int i = 0; i < root.Length; i++) root[i] = i;
            int Find(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
            void Join(int a, int b) { a = Find(a); b = Find(b); if (a != b) root[a] = b; }
            var same = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * 1000f);
                if (same.TryGetValue(key, out int o)) Join(i, o); else same[key] = i;
            }
            var all = new List<int[]>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s);
                all.Add(t);
                for (int k = 0; k < t.Length; k += 3) { Join(t[k], t[k + 1]); Join(t[k], t[k + 2]); }
            }
            var sum = new Dictionary<int, Vector3>();
            var count = new Dictionary<int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                int r = Find(i);
                sum[r] = sum.TryGetValue(r, out var s0) ? s0 + v[i] : v[i];
                count[r] = count.TryGetValue(r, out int c0) ? c0 + 1 : 1;
            }
            var of = new Dictionary<int, int>();
            foreach (var kv in sum) of[kv.Key] = piece(kv.Value / count[kv.Key]);
            var pieces = new SortedSet<int>(of.Values);
            foreach (int k in pieces)
            {
                var map = new Dictionary<int, int>();
                var pv = new List<Vector3>(); var pn = new List<Vector3>(); var puv = new List<Vector2>(); var pt = new List<Vector4>();
                var tris = new List<int>[mesh.subMeshCount];
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    tris[s] = new List<int>();
                    var t = all[s];
                    for (int j = 0; j < t.Length; j += 3)
                    {
                        if (of[Find(t[j])] != k) continue;
                        for (int q = 0; q < 3; q++)
                        {
                            int o = t[j + q];
                            if (!map.TryGetValue(o, out int m))
                            {
                                map[o] = m = pv.Count;
                                pv.Add(v[o]);
                                if (n.Length > 0) pn.Add(n[o]);
                                if (uv.Length > 0) puv.Add(uv[o]);
                                if (tan.Length > 0) pt.Add(tan[o]);
                            }
                            tris[s].Add(m);
                        }
                    }
                }
                if (pv.Count > 0) Piece(whole, $"{whole.name} {k}", pv, pn, puv, pt, tris, pn.Count > 0, puv.Count > 0, pt.Count > 0);
            }
            Destroy(whole.gameObject);
        }

        /// <summary>Which of a number of bands across the tower's top (4.4 m) a distance from its middle is in.</summary>
        private static int Band(float u, int bands) => Mathf.Clamp(Mathf.FloorToInt((u + 2.2f) / 4.4f * bands), 0, bands - 1);

        /// <summary>A piece of a member: a mesh of its own beside it, with its materials.</summary>
        private static void Piece(Renderer whole, string name, List<Vector3> pv, List<Vector3> pn, List<Vector2> puv, List<Vector4> pt, List<int>[] tris, bool normals, bool uvs, bool tangents)
        {
            var part = new Mesh { name = name };
            part.SetVertices(pv);
            if (normals) part.SetNormals(pn);
            if (uvs) part.SetUVs(0, puv);
            if (tangents) part.SetTangents(pt);
            part.subMeshCount = tris.Length;
            for (int s = 0; s < tris.Length; s++) part.SetTriangles(tris[s], s);
            part.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(whole.transform.parent, false);
            go.transform.SetLocalPositionAndRotation(whole.transform.localPosition, whole.transform.localRotation);
            go.AddComponent<MeshFilter>().sharedMesh = part;
            go.AddComponent<MeshRenderer>().sharedMaterials = whole.sharedMaterials;
        }

        /// <summary>How high the tower's deck is above its foot, metres: where the simulation's men stand on it (Maps.Firebase, the post's Height).</summary>
        public const float TowerDeck = 8.45f;
        /// <summary>The deck of the tower this world has (its structure set's: the bamboo tower's on Rice Fields), and where it breaks (its first girt).</summary>
        public float DeckHeight => Structures.TowerDeck > 0 ? Structures.TowerDeck : TowerDeck;
        public float BreakHeight => TowerBreak * DeckHeight / TowerDeck;
        /// <summary>The firebase's built things (set by GameRoot from CoverView's); not set: boxes.</summary>
        public StructureSet Structures;

        /// <summary>The sandbag walls' meshes for the revetments (set by GameRoot from CoverView's); not set: boxes.</summary>
        public BagSet Bags;
        /// <summary>The ground's material, for the earth at the foot of a wall (Footing; set by GameRoot); not set: none.</summary>
        public Material Earth;
        private int _wallSeed;

        private void Foot(Ground g, double x0, double z0, double x1, double z1, in Footing.Shape shape, int seed)
        {
            var r = Footing.Lay(transform, Earth, g, x0, z0, x1, z1, shape, seed, out _);
            if (r != null) _built.Add(r);
        }

        /// <summary>
        /// Weeds and short grass up against the positions' walls, along both sides and at the ends, in clumps with gaps
        /// between: nothing grows within a stride of a position otherwise (NearCover), and a wall on a clean lawn looked laid
        /// on it. None on a trench's own side. No higher than the lower bags, so nobody's sight line is grown over.
        /// </summary>
        private void Weeds(Ground g, IReadOnlyList<Cover> cover, Rng rng)
        {
            if (!Bags.Ready || Species("grass_tuft") == null) return;
            foreach (var c in cover)
            {
                if (c.Kind != CoverKind.Sandbag && c.Kind != CoverKind.Bunker && c.Kind != CoverKind.Trench) continue;
                double line = CoverView.WallLine(c), half = c.Length * 0.5;
                foreach (int side in new[] { 1, -1 })
                {
                    if (side > 0 && c.Kind == CoverKind.Trench) continue;
                    for (double u = -half - 0.7; u < half + 0.7; u += 0.3)
                    {
                        double x = c.X + u + rng.Range(-0.15, 0.15), out_ = 0.34 + rng.Next() * rng.Next() * 1.1;
                        bool end = System.Math.Abs(u) > half - 0.3;
                        // (Its own slow noise: a clump, a gap, a clump; thicker at the ends, where nobody treads.)
                        double clump = Mathf.PerlinNoise((float)x * 0.8f + 11.3f, (float)line * 0.8f + side * 3.7f);
                        double roll = rng.Next(), tall = rng.Range(0.2, 0.42);
                        if (roll > (end ? 0.75 : clump * 1.7 - 0.45)) continue;
                        if (System.Math.Abs(u) > half + 0.15) out_ -= 0.34;
                        double z = line + side * out_;
                        if (GroundView.Masks(g, x, z).r > 170) continue;   // the track's middle, driven over
                        Plant(g, x, z, (float)(end ? tall * 1.25 : tall), "grass_tuft", "grass_tuft", "grass_tuft", "fern");
                    }
                }
            }
        }

        private void Wall(Ground g, double x, double z, double lenX, double h, double lenZ)
        {
            if (Bags.Ready)
            {
                // Along whichever way it is longer: the east wall runs away from the lens.
                double dx = lenX >= lenZ ? lenX / 2 : 0, dz = lenX >= lenZ ? 0 : lenZ / 2;
                Bags.Wall(transform, _built, g, x - dx, z - dz, x + dx, z + dz, (float)h, false, 1000 + _wallSeed++);
                Foot(g, x - dx, z - dz, x + dx, z + dz, Footing.TallWall, 1000 + _wallSeed);
                Walls.Add((x - dx, z - dz, x + dx, z + dz, (float)h));
                return;
            }
            float y = (float)g.HeightAt(x, z);
            Prim(PrimitiveType.Cube, Coords.World(x, z, y + (float)h * 0.5f - 0.1f),
                 new Vector3((float)lenX, (float)h, (float)lenZ), Sandbag, "revetment");
        }

        private Transform Prim(PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, string name)
        {
            if (Wet(pos.x, Coords.SimZ(pos.z))) return null;
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            _built.Add(r);
            return go.transform;
        }
    }
}
