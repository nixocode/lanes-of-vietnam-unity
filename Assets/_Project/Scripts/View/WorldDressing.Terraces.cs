using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The Razorback's works, as the simulation has them (PLAN §12.151, stage 3): on a map with terraces, the log revetment
    /// along each wall between two lanes and the log stairs through it; the same along the steps where the lanes climb, with
    /// treads where a trail goes up; the boulders and the bamboo that break each lane's sight (MapDef.Screens), each where the
    /// simulation's box is; the karst cliff behind the back lane with the PAVN's cave mouths in it, and the cellar cave in the
    /// wall behind the far lane (MapDef.Caves); and the banyan over the bunker in the middle. Built from the map's data alone,
    /// so it does nothing on a map without it. Every piece is the dressing's (merged by material with the rest).
    /// </summary>
    public sealed partial class WorldDressing
    {
        /// <summary>A log of the revetments: how thick, and how far one log's middle is above the last's (less than its thickness, so the courses close: at 0.25 the earth showed between them, the owner's screenshots of 2026-12-16).</summary>
        public const float LogThick = 0.26f, LogPitch = 0.22f;
        /// <summary>How far the revetments run along the lanes, either way past the middle (past it the ground is the outer world's).</summary>
        public const double WorksReach = 58;
        /// <summary>The cliff behind the back lane: its foot's z (sim), and how far it runs along the line either way.</summary>
        public const double CliffFootZ = -21.6, CliffReach = 80;

        private Material _limestone, _boulder, _caveDark, _charred, _ash, _earth;

        /// <summary>How far either side of a lane's middle the bamboo is kept off its trail, metres (the files reach 1.9 m, so past them; the third captures, 2026-12-16: at 1.4 the culms filled a walking man's view).</summary>
        public const double TrailClear = 2.1;

        private int NearestLane(double z)
        {
            int best = 0;
            for (int i = 1; i < _map.Lanes.Length; i++) if (System.Math.Abs(z - _map.Lanes[i]) < System.Math.Abs(z - _map.Lanes[best])) best = i;
            return best;
        }

        /// <summary>A plant of one of the species, rooted at a height of its own (on the cliff, not the ground); false if none is baked.</summary>
        private bool PlantUp(double x, double z, float y, float height, params string[] choices)
        {
            var avail = new List<PlantSpecies>();
            foreach (var c in choices) { var sp0 = Species(c); if (sp0 != null) avail.Add(sp0); }
            if (avail.Count == 0) return false;
            var sp = avail[_plantRng.Int(0, avail.Count)];
            int vi = _plantRng.Int(0, sp.Variants.Length);
            float scale = height / Mathf.Max(0.05f, sp.Variants[vi].Height);
            float bright = (float)_plantRng.Range(0.8, 1.0);
            _plants.Add(sp, vi, Coords.World(x, z, y), scale, _plantRng.Next() < 0.5, new Color(bright, bright, bright * 0.95f), (float)_plantRng.Next());
            return true;
        }

        private void Terraces(Ground g, IReadOnlyList<Cover> cover, Rng rng)
        {
            // (A map whose only screens are belts, PLAN §12.190, is no ridge: its belts alone, planted after every other plant so
            // that none of them moves.)
            if (_map.Walls.Length == 0 && _map.Caves.Length == 0 && !System.Array.Exists(_map.Screens, k => !k.Belt))
            {
                int belts = BeltsDrawn(g, rng.Fork("belts"));
                if (belts > 0) Debug.Log($"[LOV] belts: {belts} plants across the lanes");
                return;
            }
            RockMaterials();
            int logs = _built.Count;
            Revetments(g, rng.Fork("revetments"));
            StepFaces(g, rng.Fork("steps"));
            logs = _built.Count - logs;
            int screens = ScreensDrawn(g, rng.Fork("screens"));
            if (_map.Caves.Length > 0 || _map.Walls.Length > 0) Cliff(g, rng.Fork("cliff"));
            Cellars(g);
            BurntHut(g, rng.Fork("hut"));
            // The banyan: the great tree in the middle, over the far lane's bunker (MapPiece at x 0), its trunk against the wall
            // behind it. A canopy tree, its crown high: the ficus's leaves hung to the ground, and at the eye of a man on the far
            // lane (the second captures, 2026-12-16: the soldier's view under it was black, L* p50 3).
            Plant(g, 1.2, _map.Lanes.Length > 1 && _map.Walls.Length > 1 ? _map.Walls[1].Z + 1.0 : -9.5, 19f, "jungle_tree", "island_tree");
            Debug.Log($"[LOV] terraces: {logs} logs and posts, {screens} screens, {_map.Caves.Length} caves");
        }

        /// <summary>The cliff's grey limestone and the dark of a cave's inside: plain lit colours (a copy of URP's Lit).</summary>
        private void RockMaterials()
        {
            if (_limestone != null) return;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;
            Material Plain(string name, Color c, float smooth)
            {
                var m = new Material(lit) { name = name };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                return m;
            }
            // Karst limestone, weathered grey with the green-black of the wet on it (by eye, the owner's pictures of 2026-12-12).
            // (0.40 grey at first: in the mist the east end was flat grey, its brightest L* 55. Darker and greener, with the moss.)
            _limestone = Plain("Limestone", new Color(0.29f, 0.31f, 0.25f), 0.06f);
            // Its face: one made texture, the grey rock mottled with moss and streaked down with the wet (the third captures,
            // 2026-12-16: a plain colour read as grey card, the blocks as low-poly plastic). Tinted white, so the texture's
            // own colours are the rock's.
            var face = LimestoneFace();
            if (face != null && _limestone.HasProperty("_BaseMap"))
            {
                _limestone.SetTexture("_BaseMap", face);
                // (0.92 at first; 0.8 once the mist's ambient was doubled, MistAmbient: the face had gone pale as paper.)
                _limestone.SetColor("_BaseColor", new Color(0.80f, 0.80f, 0.75f));
            }
            // The fallen blocks: the same rock, darker and wetter where it lies in the leaves (the eighth captures, 2026-12-16:
            // of the cliff's own tint, in the mist, a boulder was the brightest thing in the battle view, a white egg).
            _boulder = new Material(_limestone) { name = "Limestone Boulder" };
            if (_boulder.HasProperty("_BaseColor")) _boulder.SetColor("_BaseColor", new Color(0.58f, 0.60f, 0.54f));
            if (_boulder.HasProperty("_Smoothness")) _boulder.SetFloat("_Smoothness", 0.14f);
            // The burnt hamlet: timber charred black and split, and the ash and cinders where the roof came down.
            _charred = Plain("Charred Timber", new Color(0.055f, 0.048f, 0.042f), 0.12f);
            _ash = Plain("Ash", new Color(0.19f, 0.18f, 0.17f), 0.02f);
            // The packed earth behind a revetment's logs, in their shadow: what shows between two courses.
            _earth = Plain("Revetment Earth", new Color(0.075f, 0.062f, 0.05f), 0.04f);
            _caveDark = Plain("Cave Dark", new Color(0.025f, 0.024f, 0.022f), 0f);
        }

        /// <summary>
        /// The limestone's face, 256 square and tiling: a grey of a few octaves of noise, patches of moss where a second noise is
        /// high, and dark streaks running down it (v is up the rock) where the wet has stained it. Made once, in code, from a
        /// fixed seed: no download.
        /// </summary>
        private static Texture2D LimestoneFace()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "limestone face", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[n * n];
            float Tile(float x, float y, float f, float o)
            {
                // Perlin noise made to tile over the square: four samples blended across it.
                float u = x / n, v = y / n, s = n * f / n;
                float a = Mathf.PerlinNoise(u * s * 8 + o, v * s * 8 + o), b = Mathf.PerlinNoise((u - 1) * s * 8 + o, v * s * 8 + o);
                float c = Mathf.PerlinNoise(u * s * 8 + o, (v - 1) * s * 8 + o), d = Mathf.PerlinNoise((u - 1) * s * 8 + o, (v - 1) * s * 8 + o);
                return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
            }
            var rock = new Color(0.47f, 0.47f, 0.42f); var pale = new Color(0.62f, 0.61f, 0.55f);
            var moss = new Color(0.20f, 0.27f, 0.11f); var stain = new Color(0.08f, 0.085f, 0.075f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float g = 0.55f * Tile(x, y, 1, 3.1f) + 0.3f * Tile(x, y, 2, 7.7f) + 0.15f * Tile(x, y, 4, 1.3f);
                    var c = Color.Lerp(rock, pale, Mathf.Clamp01((g - 0.35f) * 2.2f));
                    // Streaks: noise drawn out up the rock (fine across it, coarse along it).
                    float st = Tile(x, y * 0.125f, 6, 11.9f) * Tile(x, y, 1, 5.5f);
                    c = Color.Lerp(c, stain, Mathf.Clamp01((st - 0.30f) * 2.6f) * 0.85f);
                    float m = Tile(x, y, 1.5f, 19.4f) * 0.7f + Tile(x, y, 6, 23.1f) * 0.3f;
                    // (A soft edge to the moss, and a third noise through it: at a hard edge it read as a stencil.)
                    float m2 = m + 0.25f * (Tile(x, y, 12, 31.7f) - 0.5f);
                    c = Color.Lerp(c, moss * (0.8f + 0.4f * g), Mathf.Clamp01((m2 - 0.48f) * 2.2f) * 0.9f);
                    px[y * n + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>
        /// A log lying along x from x0 to x1, its middle at (z, y): the bunker's beam (a 2.4 m log 0.2 thick on the weathered
        /// timber, tools/blender/firebase_mesh.py), drawn out to the length and the thickness; a cylinder of the timber
        /// without it. (The first captures, 2026-12-16, had the cylinders: flat, untextured.)
        /// </summary>
        private void LogAlongX(double x0, double x1, double z, float y, float thick, Rng rng)
        {
            float len = (float)(x1 - x0);
            if (len < 0.3f) return;
            if (Beam(Coords.World(0.5 * (x0 + x1), z, y), 0f, len, thick, rng)) return;
            var t = Prim(PrimitiveType.Cylinder, Coords.World(0.5 * (x0 + x1), z, y), new Vector3(thick, len * 0.5f, thick), Timber, "revetment log");
            if (t != null) t.rotation = Quaternion.Euler((float)rng.Range(-2, 2), 0, 90f + (float)rng.Range(-1.5, 1.5));
        }

        /// <summary>A log lying across the lanes (along z) from z0 to z1, its middle at (x, y).</summary>
        private void LogAlongZ(double z0, double z1, double x, float y, float thick, Rng rng)
        {
            float len = (float)System.Math.Abs(z1 - z0);
            if (len < 0.3f) return;
            if (Beam(Coords.World(x, 0.5 * (z0 + z1), y), 90f, len, thick, rng)) return;
            var t = Prim(PrimitiveType.Cylinder, Coords.World(x, 0.5 * (z0 + z1), y), new Vector3(thick, len * 0.5f, thick), Timber, "step log");
            if (t != null) t.rotation = Quaternion.Euler(90f + (float)rng.Range(-1.5, 1.5), (float)rng.Range(-2, 2), 0);
        }

        /// <summary>A post standing from y0 to y1 at (x, z).</summary>
        private void Upright(double x, double z, float y0, float y1, float thick)
        {
            if (y1 - y0 < 0.1f) return;
            // The bunker's post: 2.45 m from its foot, 0.25 m of it under the ground, 0.22 thick.
            if (Structures.Ready && Structures.Of("bunker_post") != null)
            {
                float sy = (y1 - y0) / 2.45f;
                if (Structures.Place(transform, _built, "bunker_post", Coords.World(x, z, y0 + 0.25f * sy), (float)(x * 37 % 360),
                                     new Vector3(thick / 0.22f, sy, thick / 0.22f)) != null) return;
            }
            Prim(PrimitiveType.Cylinder, Coords.World(x, z, 0.5f * (y0 + y1)), new Vector3(thick, (y1 - y0) * 0.5f, thick), Timber, "revetment post");
        }

        /// <summary>The bunker's beam at a place, turned (0: along x), drawn out to a length and a thickness. False without it.</summary>
        private bool Beam(Vector3 at, float yaw, float len, float thick, Rng rng)
        {
            if (!Structures.Ready || Structures.Of("bunker_beam") == null) return false;
            float s = thick / 0.2f;
            var tilt = Quaternion.Euler((float)rng.Range(-1.5, 1.5), 0, (float)rng.Range(-1.2, 1.2));
            // (Turned end for end at random, so the same knot does not come round on every log.)
            return Structures.Place(transform, _built, "bunker_beam", at, yaw + (rng.Next() < 0.5 ? 180f : 0f), new Vector3(len / 2.4f, s, s), tilt) != null;
        }

        /// <summary>The x where a wall's logs break: either side of each stair, and at each step along the lanes.</summary>
        private List<(double a, double b)> Runs(double[] stairs, double gapHalf, double from, double to)
        {
            var cuts = new List<(double a, double b)>();
            foreach (var s in stairs) cuts.Add((s - gapHalf, s + gapHalf));
            foreach (var sx in _ground.Params.TerraceStepX) cuts.Add((sx - 0.35, sx + 0.35));
            foreach (var k in _map.Caves) if (k.Lane < _map.Lanes.Length - 1) cuts.Add((k.X - 1.1, k.X + 1.1));
            cuts.Sort((p, q) => p.a.CompareTo(q.a));
            var runs = new List<(double a, double b)>();
            double at = from;
            foreach (var (a, b) in cuts)
            {
                if (a > at) runs.Add((at, System.Math.Min(a, to)));
                at = System.Math.Max(at, b);
                if (at >= to) break;
            }
            if (at < to) runs.Add((at, to));
            return runs;
        }

        /// <summary>
        /// Each wall between two lanes faced with logs on its lower side, laid along it in stacks to its top, with posts
        /// holding them at every joint; and at each stair, log treads set into the slope where the face is laid back.
        /// </summary>
        private void Revetments(Ground g, Rng rng)
        {
            for (int i = 0; i < _map.Walls.Length && i + 1 < _map.Lanes.Length; i++)
            {
                var w = _map.Walls[i];
                double wz = w.Z;
                double side = _map.Lanes[i] > wz ? 1 : -1;     // toward the lower lane
                double faceZ = wz + side * 0.2, postZ = wz + side * 0.38;
                foreach (var (a, b) in Runs(w.Stairs, Tune.StairHalf + 0.5, -WorksReach, WorksReach))
                {
                    double x = a;
                    while (x < b - 0.3)
                    {
                        double x1 = System.Math.Min(b, x + rng.Range(2.3, 3.4));
                        if (b - x1 < 0.8) x1 = b;
                        double mid = 0.5 * (x + x1);
                        float lo = (float)g.HeightAt(mid, wz + side * 1.3), hi = (float)g.HeightAt(mid, wz - side * 1.5);
                        int n = Mathf.Max(1, Mathf.RoundToInt((hi - lo + 0.15f) / LogPitch));
                        for (int k = 0; k < n; k++)
                        {
                            // (Each course a little shorter or longer than the last, so the joints do not line up.)
                            double j = k % 2 == 0 ? 0 : rng.Range(-0.25, 0.25);
                            LogAlongX(System.Math.Max(a, x + j), System.Math.Min(b, x1 + j), faceZ + side * (k == 0 ? 0.04 : 0),
                                      lo + 0.08f + k * LogPitch, LogThick * (float)rng.Range(0.88, 1.08), rng);
                        }
                        // The earth they hold back, dark behind them, so no gap shows the lit bank through.
                        if (_earth != null)
                            Prim(PrimitiveType.Cube, Coords.World(mid, faceZ - side * 0.16, 0.5f * (lo + lo + 0.08f + n * LogPitch)),
                                 new Vector3((float)(x1 - x) + 0.05f, n * LogPitch + 0.08f, 0.12f), _earth, "revetment earth");
                        float topLog = lo + 0.08f + (n - 1) * LogPitch + LogThick * 0.5f;
                        Upright(x, postZ, lo - 0.15f, topLog + 0.06f, 0.16f);
                        x = x1;
                    }
                    Upright(b, postZ, (float)g.HeightAt(b, wz + side * 1.3) - 0.15f, (float)g.HeightAt(b, wz - side * 1.5) + 0.08f, 0.16f);
                }
                foreach (var s in w.Stairs) Stair(g, rng, s, wz, side);
            }
        }

        /// <summary>A stair through a wall: treads across it at the x of the stair, from the lower terrace to the upper.</summary>
        private void Stair(Ground g, Rng rng, double sx, double wz, double side)
        {
            const int treads = 7;
            double z0 = wz + side * 1.4, z1 = wz - side * 1.3;
            double half = Tune.StairHalf - 0.15;
            for (int k = 0; k < treads; k++)
            {
                double z = z0 + (z1 - z0) * (k + 0.5) / treads;
                // (Half sunk in the slope, as a tread is dug in: at 0.02 they stood in front of it, the owner's screenshots.)
                float y = (float)g.HeightAt(sx, z) - 0.07f;
                LogAlongX(sx - half, sx + half, z, y, 0.17f, rng);
            }
            // A post either side at the top, where a man coming up takes hold.
            float top = (float)g.HeightAt(sx, z1);
            Upright(sx - half - 0.15, z1, top - 0.3f, top + 0.9f, 0.13f);
            Upright(sx + half + 0.15, z1, top - 0.3f, top + 0.9f, 0.13f);
        }

        /// <summary>
        /// The steps where the lanes climb toward the caves: each face a revetment of logs laid across the lanes, between the
        /// walls; and where each trail goes up it, treads along it instead.
        /// </summary>
        private void StepFaces(Ground g, Rng rng)
        {
            var p = _ground.Params;
            if (p.TerraceStepX.Length == 0) return;
            // The terraces' edges across the lanes: from the front of the near one to the cliff, broken at each wall.
            var edges = new List<double> { _map.Lanes[0] + 7 };
            foreach (var w in _map.Walls) edges.Add(w.Z);
            edges.Add(CliffFootZ);
            foreach (var sx in p.TerraceStepX)
            {
                double fx = sx - 0.32;                       // the lower (west) side of the face
                for (int t = 0; t + 1 < edges.Count; t++)
                {
                    double za = edges[t], zb = edges[t + 1];
                    double hiZ = System.Math.Max(za, zb) - (t == 0 ? 0 : 0.9), loZ = System.Math.Min(za, zb) + (t + 1 == edges.Count - 1 ? 0.3 : 0.9);
                    double lane = t < _map.Lanes.Length ? _map.Lanes[t] : double.NaN;
                    var parts = new List<(double, double)>();
                    if (!double.IsNaN(lane) && lane < hiZ && lane > loZ) { parts.Add((lane + 1.3, hiZ)); parts.Add((loZ, lane - 1.3)); }
                    else parts.Add((loZ, hiZ));
                    foreach (var (z0, z1) in parts)
                    {
                        if (z1 - z0 < 0.4) continue;
                        double z = z0;
                        while (z < z1 - 0.3)
                        {
                            double zz = System.Math.Min(z1, z + rng.Range(2.4, 3.4));
                            if (z1 - zz < 0.8) zz = z1;
                            double mid = 0.5 * (z + zz);
                            float lo = (float)g.HeightAt(sx - 1.2, mid), hi = (float)g.HeightAt(sx + 1.2, mid);
                            int n = Mathf.Max(1, Mathf.RoundToInt((hi - lo + 0.15f) / LogPitch));
                            for (int k = 0; k < n; k++)
                                LogAlongZ(z, zz, fx, lo + 0.08f + k * LogPitch, LogThick * (float)rng.Range(0.88, 1.08), rng);
                            if (_earth != null)
                                Prim(PrimitiveType.Cube, Coords.World(fx + 0.16, mid, 0.5f * (lo + lo + 0.08f + n * LogPitch)),
                                     new Vector3(0.12f, n * LogPitch + 0.08f, (float)(zz - z) + 0.05f), _earth, "step earth");
                            Upright(fx - 0.18, z, lo - 0.15f, lo + 0.08f + (n - 1) * LogPitch + LogThick * 0.5f + 0.06f, 0.16f);
                            z = zz;
                        }
                    }
                    // The trail's treads up the step.
                    if (!double.IsNaN(lane) && lane < hiZ && lane > loZ)
                        for (int k = 0; k < 4; k++)
                        {
                            double x = sx - 0.75 + 1.5 * (k + 0.5) / 4;
                            LogAlongZ(lane - 1.2, lane + 1.2, x, (float)g.HeightAt(x, lane) - 0.07f, 0.17f, rng);
                        }
                }
            }
        }

        /// <summary>
        /// The screens where the simulation has them: a boulder (or two) filling each rock's box, standing higher than a man,
        /// and bamboo clumps filling each stand's.
        /// </summary>
        private int ScreensDrawn(Ground g, Rng rng)
        {
            int n = 0;
            foreach (var k in _map.Screens)
            {
                if (k.Belt) continue;   // (BeltsDrawn's)
                double cx = 0.5 * (k.X0 + k.X1), cz = 0.5 * (k.Z0 + k.Z1), lx = k.X1 - k.X0, lz = k.Z1 - k.Z0;
                if (k.Rock)
                {
                    // (Sunk 0.45 m, bedded in the ground it fell on.)
                    float y = Mathf.Min((float)g.HeightAt(k.X0, cz), (float)g.HeightAt(k.X1, cz)) - 0.45f;
                    // A block of the karst fallen from the cliff, the box's length and depth and 2.1 m high, angular and
                    // fissured (KarstBlock); a smaller one leaning on it. (The first captures, 2026-12-16: the photoscanned
                    // boulder drawn out to the box was a smooth grey egg.)
                    if (_limestone != null)
                    {
                        Block(KarstBlock(rng, (float)lx * 1.05f, 2.1f, (float)lz * 1.3f), Coords.World(cx, cz, y), (float)rng.Range(-6, 6));
                        Block(KarstBlock(rng, 1.3f, 1.1f, 1.0f), Coords.World(cx + lx * 0.42, cz + lz * 0.35, y), (float)rng.Range(0, 360));
                    }
                    // Ferns and grass grown up round its foot.
                    for (int f = 0; f < 9; f++)
                    {
                        double a = rng.Range(0, 2 * System.Math.PI);
                        double fx = cx + System.Math.Cos(a) * (0.55 * lx + rng.Range(0, 0.4)), fz = cz + System.Math.Sin(a) * (0.6 * lz + rng.Range(0, 0.35));
                        double laneZ = _map.Lanes[NearestLane(fz)];
                        if (System.Math.Abs(fz - laneZ) < 1.3) continue;
                        PlantUp(fx, fz, (float)g.HeightAt(fx, fz) - 0.05f, (float)rng.Range(0.5, 1.2), "fern", "understory", "calathea", "grass_tuft");
                    }
                    _strewn.Add((cx, cz, 0.5 * System.Math.Max(lx, lz)));
                }
                else
                {
                    int clumps = Mathf.Max(3, Mathf.RoundToInt((float)(lx * lz / 2.2)));
                    // (A stand on a trail is drawn either side of it: the trail goes through the stand, its culms close on
                    // both hands. Clumps on the trail itself put a man's eye in the leaves in the soldier's view.)
                    double lane = _map.Lanes[NearestLane(cz)];
                    for (int c = 0; c < clumps; c++)
                    {
                        double x = rng.Range(k.X0 + 0.3, k.X1 - 0.3), z = rng.Range(k.Z0 + 0.3, k.Z1 - 0.3);
                        // (And on its far side alone, the side away from the lens: the soldier's view sits behind its man on
                        // the near side, and clumps there stood at the camera, the fourth captures, 2026-12-16.)
                        if (z > lane - TrailClear) z = lane - TrailClear - rng.Range(0, 0.8);
                        if (!Plant(g, x, z, (float)rng.Range(5.5, 7.5), "bamboo"))
                        {
                            // (No bamboo baked: culms of the foliage's green.)
                            for (int s = 0; s < 6; s++)
                            {
                                double bx = x + rng.Range(-0.5, 0.5), bz = z + rng.Range(-0.5, 0.5);
                                float bh = (float)rng.Range(5, 9), by = (float)g.HeightAt(bx, bz);
                                Prim(PrimitiveType.Cylinder, Coords.World(bx, bz, by + bh * 0.5f), new Vector3(0.1f, bh * 0.5f, 0.1f), Foliage, "bamboo");
                            }
                        }
                    }
                }
                n++;
            }
            return n;
        }

        /// <summary>How far past a lane's line each of a belt's two rows reaches, metres: so that no line along the lane goes
        /// through neither (PLAN §12.190).</summary>
        public const double BeltOverlap = 1.2;

        /// <summary>
        /// The belts (MapDef.Screens marked Belt, PLAN §12.190; the owner, 2026-12-25: "You also shouldnt be able to see enemies
        /// from spawn of eacother ... use bushes, jungle and terrain"): the jungle's edge across a lane, which hides each end of
        /// the map from the other, as Senses.Sees has it. Two rows, staggered: the first, the belt's west half, from the belt's
        /// edge on one side to BeltOverlap past the lane's line; the second, its east half, from BeltOverlap short of the line to
        /// its edge on the other side. No straight line along the lane misses both, and the trail bends between them. Tall
        /// grass, bush and young bamboo about half a metre apart. Unverified until the Mac builds and looks at it.
        /// </summary>
        private int BeltsDrawn(Ground g, Rng rng)
        {
            int n = 0;
            foreach (var k in _map.Screens)
            {
                if (!k.Belt) continue;
                double lane = _map.Lanes[NearestLane(0.5 * (k.Z0 + k.Z1))], mid = 0.5 * (k.X0 + k.X1);
                for (int row = 0; row < 2; row++)
                {
                    double x0 = row == 0 ? k.X0 : mid, x1 = row == 0 ? mid : k.X1;
                    double z0 = row == 0 ? k.Z0 : lane - BeltOverlap, z1 = row == 0 ? lane + BeltOverlap : k.Z1;
                    for (double z = z0 + 0.25; z < z1; z += 0.55)
                        for (double x = x0 + 0.2; x < x1; x += 0.5)
                        {
                            double px = x + rng.Range(-0.18, 0.18), pz = z + rng.Range(-0.2, 0.2), pick = rng.Next();
                            float h = (float)(pick < 0.5 ? rng.Range(2.0, 3.0) : pick < 0.8 ? rng.Range(1.3, 2.1) : rng.Range(3.0, 4.5));
                            bool planted = pick < 0.5 ? Plant(g, px, pz, h, "elephant_grass")
                                : pick < 0.8 ? Plant(g, px, pz, h, "understory", "calathea", "fern", "aroid")
                                : Plant(g, px, pz, h, "bamboo", "elephant_grass");
                            // (Nothing of the kind baked: a stem of the foliage's green, as ScreensDrawn's bamboo.)
                            if (!planted)
                                Prim(PrimitiveType.Cylinder, Coords.World(px, pz, (float)g.HeightAt(px, pz) + h * 0.5f),
                                     new Vector3(0.12f, h * 0.5f, 0.12f), Foliage, "belt");
                            n++;
                        }
                }
            }
            return n;
        }

        /// <summary>A rock's mesh placed on the map, of the limestone.</summary>
        private void Block(Mesh mesh, Vector3 at, float yaw)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _boulder ?? _limestone;
            _built.Add(r);
        }

        /// <summary>
        /// A block of limestone, size x by y by z (metres), its foot at the origin: a sphere of 10 by 7 faces pushed into
        /// a box's shape, its corners knocked off, its faces at random a little in or out, flat-shaded, so it reads as broken
        /// rock and not a pebble.
        /// </summary>
        private static Mesh KarstBlock(Rng rng, float sx, float sy, float sz)
        {
            // (26 by 15 faces, knocked about by a smooth noise and a little at random: at 10 by 7, each face its own random,
            // the boulders read as low-poly plastic in the battle view, the eighth captures, 2026-12-16.)
            const int around = 26, up = 15;
            var ring = new Vector3[(up + 1) * around];
            float n0 = (float)rng.Range(0, 100), n1 = (float)rng.Range(0, 100);
            for (int j = 0; j <= up; j++)
            {
                float v = j / (float)up, lat = Mathf.Lerp(-0.5f, 0.5f, v) * Mathf.PI;
                for (int i = 0; i < around; i++)
                {
                    float lon = (i + (j % 2) * 0.5f) / around * Mathf.PI * 2;
                    var d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    // Toward a box (the larger of a direction's parts pushed out), then knocked about.
                    float m = Mathf.Max(Mathf.Abs(d.x), Mathf.Max(Mathf.Abs(d.y), Mathf.Abs(d.z)));
                    float lump = Mathf.PerlinNoise(d.x * 1.6f + d.y * 0.7f + n0, d.z * 1.6f - d.y * 0.9f + n1) - 0.5f;
                    float crack = Mathf.PerlinNoise(d.x * 4.5f + n1, d.z * 4.5f + d.y * 3f + n0) - 0.5f;
                    // (Pushed most of the way to the box, for its edges; a crack noise quantised into ledges and joints, so its faces break
                    // in planes, not as a blob.)
                    float joint = Mathf.Round(crack * 5f) / 5f;
                    var b = Vector3.Lerp(d, d / Mathf.Max(0.35f, m), 0.78f) * (0.95f + 0.24f * lump + 0.16f * joint + (float)rng.Range(-0.02, 0.02));
                    ring[j * around + i] = new Vector3(b.x * sx * 0.5f, (Mathf.Max(-0.92f, b.y) + 0.92f) * sy * 0.52f, b.z * sz * 0.5f);
                }
            }
            var verts = new List<Vector3>(); var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int n = verts.Count; verts.Add(a); verts.Add(b); verts.Add(c); tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); }
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int i1 = (i + 1) % around;
                    var a = ring[j * around + i]; var b = ring[j * around + i1];
                    var c = ring[(j + 1) * around + i]; var d = ring[(j + 1) * around + i1];
                    Tri(a, c, b); Tri(b, c, d);
                }
            // Its texture laid on each face from the side the face looks to most (a box's projection), up the rock as v.
            var uv = new List<Vector2>(verts.Count);
            for (int t = 0; t < verts.Count; t += 3)
            {
                var nrm = Vector3.Cross(verts[t + 1] - verts[t], verts[t + 2] - verts[t]);
                float ax = Mathf.Abs(nrm.x), ay = Mathf.Abs(nrm.y), az = Mathf.Abs(nrm.z);
                for (int q = 0; q < 3; q++)
                {
                    var p = verts[t + q];
                    uv.Add((ay > ax && ay > az ? new Vector2(p.x, p.z) : ax > az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) * 0.9f);
                }
            }
            var mesh = new Mesh { name = "karst block" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// The karst behind the back lane: a face of grey limestone from its foot at CliffFootZ, leaning back as it climbs 14 to
        /// 24 m, folded and fluted as limestone weathers, with a top running back into the jungle; and in it, at each cave on
        /// the back lane, a mouth cut back into the rock and dark inside.
        /// </summary>
        private void Cliff(Ground g, Rng rng)
        {
            if (_limestone == null) return;
            const double dx = 0.5, dy = 0.7;
            int nx = (int)(2 * CliffReach / dx) + 1, ny = 34;
            var verts = new List<Vector3>(nx * (ny + 2));
            var tris = new List<int>();
            var uv = new List<Vector2>();
            int back = _map.Lanes.Length - 1;
            // Its height along the line, and its folds, from the cliff's own seed (smooth noise of a few octaves).
            double seedA = rng.Range(0, 1000), seedB = rng.Range(0, 1000);
            double Noise(double x, double y, double s) => Mathf.PerlinNoise((float)(x * s + seedA), (float)(y * s + seedB)) - 0.5;
            for (int i = 0; i < nx; i++)
            {
                double x = -CliffReach + i * dx;
                double foot = g.HeightAt(x, CliffFootZ + 0.5) - 0.6;
                double height = 19 + 9 * Noise(x, 0, 0.035) + 4 * Noise(x, 7, 0.11);
                for (int j = 0; j <= ny; j++)
                {
                    double v = j / (double)ny;
                    double y = v * height;
                    // Leaning back, steeper at the foot; fluted down its face; a bulge here and there.
                    // (And its beds: every 2.6 to 3.6 m up, a ledge where the rock steps back 0.6 m under the bed above, so the
                    // face reads as strata and not a painted wall, the owner's screenshots of 2026-12-16; the folds deeper.)
                    double bed = 3.1 + 0.5 * Noise(x, 3, 0.05);
                    double inBed = y / bed - System.Math.Floor(y / bed);
                    double ledge = 0.6 * Mathf.SmoothStep(0, 1, (float)((inBed - 0.72) / 0.28)) * (0.6 + 0.8 * (Noise(x, System.Math.Floor(y / bed), 0.15) + 0.5));
                    double z = CliffFootZ - 0.18 * y - 0.012 * y * y
                               + 2.3 * Noise(x, y, 0.09) + 0.8 * Noise(x * 3, y * 0.5, 0.25) + 0.45 * System.Math.Sin(x * 1.7 + Noise(x, y, 0.2) * 4)
                               - (y > 1.5 ? ledge : 0);
                    foreach (var k in _map.Caves)
                    {
                        if (k.Lane != back) continue;
                        // The mouth: an arch 4.4 m wide and 3.6 m high, cut 3 m back into the rock.
                        double ax = (x - k.X) / 2.2, ay = y / 3.6;
                        double inside = 1 - (ax * ax + ay * ay * (ay > 0 ? 1 : 0));
                        if (inside > 0) z -= 3.0 * System.Math.Min(1, inside * 3);
                    }
                    verts.Add(Coords.World(x, z, (float)(foot + y)));
                    // (A tile to 8 m, not 4: at 4 its streaks stood in rows across the battle view, the eighth captures.)
                    // (Warped by a slow noise, so no two tiles of it lie alike.)
                    uv.Add(new Vector2((float)(x * 0.125 + 0.9 * Noise(x, y, 0.04)), (float)(y * 0.125 + 0.6 * Noise(x + 50, y, 0.05))));
                }
                // The top, run back into the jungle on the ridge.
                double topZ = CliffFootZ - 0.18 * height - 0.012 * height * height;
                verts.Add(Coords.World(x, topZ - 14, (float)(foot + height + 3)));
                uv.Add(new Vector2((float)x * 0.125f, (float)(height + 14) * 0.125f));
            }
            int row = ny + 2;
            for (int i = 0; i + 1 < nx; i++)
                for (int j = 0; j + 1 < row; j++)
                {
                    int a = i * row + j, b = a + 1, c = a + row, d = c + 1;
                    // Facing the lens (toward +sim z, -world z).
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            var mesh = new Mesh { name = "karst cliff", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("karst cliff");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _limestone;
            _built.Add(r);
            // Life on it: shrubs and ferns on its ledges (where the face leans back most), trees along its top, so the karst
            // reads as the jungle's, not a grey wall.
            int grown = 0;
            for (int i = 0; i < nx; i += 3)
            {
                double x = -CliffReach + i * dx;
                if (System.Math.Abs(x) > CliffReach - 4) continue;
                int col = i * row;
                // The top: a tree a little back from the edge.
                var top = verts[col + ny];
                if (i % 6 == 0 && rng.Next() < 0.55 && PlantUp(x + rng.Range(-1, 1), Coords.SimZ(top.z) - rng.Range(1.5, 5), top.y - 0.3f, (float)rng.Range(9, 16), "jungle_tree", "island_tree", "pachira")) grown++;
                // A ledge: the row at which the face steps back furthest between two rows.
                for (int j = 3; j < ny - 3; j += 3)
                {
                    var a = verts[col + j]; var b = verts[col + j + 1];
                    // (Only where it truly steps back, and rooted half a metre into the rock: on a step of 0.22 m the third
                    // captures, 2026-12-16, had a fern standing off the face in the air.)
                    if (Mathf.Abs(a.z - b.z) < 0.45f || rng.Next() < 0.35) continue;
                    if (PlantUp(x, Coords.SimZ(b.z) - 0.5, b.y - 0.3f, (float)rng.Range(1.2, 3.2), "fern", "understory", "aroid", "elephant_grass")) grown++;
                }
            }
            // Ferns and understory along its foot.
            for (double x = -CliffReach + 4; x < CliffReach - 4; x += rng.Range(2.5, 5))
            {
                bool cave = false;
                foreach (var k in _map.Caves) cave |= k.Lane == back && System.Math.Abs(x - k.X) < 3.2;
                if (cave) continue;
                if (PlantUp(x, CliffFootZ + rng.Range(0.1, 0.8), (float)g.HeightAt(x, CliffFootZ + 0.5) - 0.05f, (float)rng.Range(1.0, 2.6), "fern", "understory", "calathea", "aroid")) grown++;
            }
            Debug.Log($"[LOV] cliff: {grown} plants on it");
            // The dark inside each mouth.
            foreach (var k in _map.Caves)
            {
                if (k.Lane != back) continue;
                float y = (float)g.HeightAt(k.X, CliffFootZ + 0.5) - 0.6f;
                Prim(PrimitiveType.Cube, Coords.World(k.X, CliffFootZ - 3.1, y + 1.6f), new Vector3(4.2f, 3.4f, 0.3f), _caveDark, "cave dark");
                // A lintel of logs over it, the way the PAVN shored their mouths.
                LogAlongX(k.X - 2.4, k.X + 2.4, CliffFootZ - 0.6, y + 3.3f, 0.3f, rng);
                Upright(k.X - 2.1, CliffFootZ - 0.4, y, y + 3.3f, 0.24f);
                Upright(k.X + 2.1, CliffFootZ - 0.4, y, y + 3.3f, 0.24f);
            }
        }

        /// <summary>
        /// The burnt hamlet's hut on the far lane (the rice sacks at x -18, PLAN §12.151): behind its wall of sacks, what is
        /// left of a hut of posts and thatch after the fire, its posts burnt off at every height, two of its roof's beams
        /// fallen across the floor, and the ash and cinders of the roof on the ground. Off the trail, on its far side.
        /// </summary>
        private void BurntHut(Ground g, Rng rng)
        {
            if (_charred == null) return;
            foreach (var piece in _map.Pieces)
            {
                if (piece.Kind != CoverKind.Sandbag || piece.Lane != Map.Far || System.Math.Abs(piece.X + 18) > 0.5) continue;
                double lane = _map.Lanes[piece.Lane];
                double cx = piece.X, cz = lane - 4.6;          // its middle, 4.6 m past the trail toward the wall
                const double hx = 2.0, hz = 1.6;
                // The floor of ash, a little proud of the ground, and the cinders round its edge.
                float fy = (float)g.HeightAt(cx, cz);
                var floor = Prim(PrimitiveType.Cylinder, Coords.World(cx, cz, fy + 0.015f), new Vector3(5.2f, 0.02f, 4.0f), _ash, "hut ash");
                if (floor != null) floor.rotation = Quaternion.Euler(0, (float)rng.Range(-8, 8), 0);
                for (int c = 0; c < 14; c++)
                {
                    double a = rng.Range(0, 2 * System.Math.PI), r = rng.Range(0.6, 1.0);
                    double x = cx + System.Math.Cos(a) * hx * 1.25 * r, z = cz + System.Math.Sin(a) * hz * 1.25 * r;
                    var t = Prim(PrimitiveType.Cube, Coords.World(x, z, (float)g.HeightAt(x, z) + 0.04f),
                                 new Vector3((float)rng.Range(0.15, 0.5), 0.07f, (float)rng.Range(0.08, 0.2)), _charred, "hut cinder");
                    if (t != null) t.rotation = Quaternion.Euler((float)rng.Range(-10, 10), (float)rng.Range(0, 180), (float)rng.Range(-10, 10));
                }
                // The posts: at the corners and the middle of each long side, burnt off between knee and roof height.
                var posts = new[] { (-hx, -hz), (0.0, -hz), (hx, -hz), (-hx, hz), (0.0, hz), (hx, hz) };
                foreach (var (px, pz) in posts)
                {
                    double x = cx + px + rng.Range(-0.1, 0.1), z = cz + pz + rng.Range(-0.1, 0.1);
                    float y = (float)g.HeightAt(x, z), h = (float)rng.Range(0.5, 2.3);
                    var t = Prim(PrimitiveType.Cylinder, Coords.World(x, z, y + h * 0.5f - 0.1f), new Vector3(0.15f, h * 0.5f + 0.1f, 0.15f), _charred, "hut post");
                    if (t != null) t.rotation = Quaternion.Euler((float)rng.Range(-6, 6), 0, (float)rng.Range(-6, 6));
                }
                // The ridge beam and a rafter, come down across the floor, one end on a stump.
                for (int b = 0; b < 2; b++)
                {
                    double x = cx + rng.Range(-0.6, 0.6), z = cz + (b == 0 ? -0.3 : 0.5);
                    float y = (float)g.HeightAt(x, z) + 0.35f;
                    float len = b == 0 ? 4.4f : 3.1f;
                    var t = Prim(PrimitiveType.Cylinder, Coords.World(x, z, y), new Vector3(0.17f, len * 0.5f, 0.17f), _charred, "hut beam");
                    if (t != null) t.rotation = Quaternion.Euler(0, (float)rng.Range(-25, 25) + (b == 0 ? 0 : 70), 90f - (b == 0 ? 8f : -11f));
                }
                // A cooking pot, and the stones of its hearth.
                double hxp = cx + 0.9, hzp = cz - 0.4;
                float hy = (float)g.HeightAt(hxp, hzp);
                for (int k = 0; k < 4; k++)
                {
                    double a = k * System.Math.PI / 2 + 0.3;
                    Block(KarstBlock(rng, 0.22f, 0.16f, 0.2f), Coords.World(hxp + System.Math.Cos(a) * 0.26, hzp + System.Math.Sin(a) * 0.26, hy - 0.02f), (float)rng.Range(0, 360));
                }
                Prim(PrimitiveType.Sphere, Coords.World(hxp, hzp, hy + 0.17f), new Vector3(0.34f, 0.24f, 0.34f), _charred, "hut pot");
            }
        }

        /// <summary>A cave in a wall between two lanes (the cellar, behind the far lane): a dark mouth in the revetment, framed in logs.</summary>
        private void Cellars(Ground g)
        {
            if (_caveDark == null) return;
            var rng = new Rng(7).Fork("cellars");
            foreach (var k in _map.Caves)
            {
                if (k.Lane >= _map.Lanes.Length - 1 || k.Lane >= _map.Walls.Length) continue;
                double wz = _map.Walls[k.Lane].Z;
                double side = _map.Lanes[k.Lane] > wz ? 1 : -1;
                float lo = (float)g.HeightAt(k.X, wz + side * 1.3), hi = (float)g.HeightAt(k.X, wz - side * 1.5);
                Prim(PrimitiveType.Cube, Coords.World(k.X, wz - side * 0.1, lo + 0.6f), new Vector3(1.8f, 1.3f, 0.7f), _caveDark, "cellar dark");
                Upright(k.X - 1.0, wz + side * 0.3, lo - 0.1f, hi + 0.2f, 0.2f);
                Upright(k.X + 1.0, wz + side * 0.3, lo - 0.1f, hi + 0.2f, 0.2f);
                LogAlongX(k.X - 1.3, k.X + 1.3, wz + side * 0.3, lo + 1.35f, 0.24f, rng);
            }
        }
    }
}
