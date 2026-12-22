using System;
using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The country past the play area, seen from a man (PLAN §12.133; the owner, 2026-12-08: "map ends at certain points
    /// we need to add some depth of field with new textures etc and build on top of the maps").
    ///
    /// The ground was built for the battle view's lens: 340 m wide, from 12 m behind the camera's foot to 200 m past the
    /// far lane, and the hills in that lens's wedge alone. Over a man's shoulder the view turns all the way round, and
    /// three quarters of the way round the world stopped: a grass plain running to a white sky. So, round it on every side:
    /// - the ground carried on for a quarter of a kilometre, from the ground's own heights and masks (its track runs on as
    ///   a road, Rice Fields' river runs on in its bed) settling into a gentle roll;
    /// - a jungle edge all the way round, the theatre's own trees as cards, broken where the road and the river go through;
    /// - hills behind it on every side, from 200 m to 5 km, forested and hazed as the Chu Pong massif is (LOV/Mountain), and
    ///   low in the massif's own wedge so as not to stand in front of it;
    /// - and what people build there: hamlets in clearings, paddies with their dikes and water on the lowlands, a bunker
    ///   line behind the base on the highlands, a burned-out truck on the road.
    /// None of it is the simulation's (no cover, no sight line, nothing a man stands on): it stands outside the ground the
    /// simulation knows, and it is drawn in the soldier's view alone (<see cref="CameraRig.SoldierWeight"/>), so the battle
    /// view is the picture it was, pixel for pixel.
    /// </summary>
    public sealed class OuterWorld : MonoBehaviour
    {
        public CameraRig Rig;

        /// <summary>Where the polar rings are centred (sim x, z): the middle of the ground GroundView builds.</summary>
        public const double CX = 0, CZ = (GroundView.NearZ + GroundView.FarZ) * 0.5;
        /// <summary>How far past the ground's edge the ground goes on (m), and the hills (m).</summary>
        public const double NearReach = 260, HillsFrom = 200, FarReach = 5000;
        /// <summary>The ring's columns: the near ground's (half a degree) and the hills' (a degree).</summary>
        public const int NearColumns = 720, FarColumns = 360;

        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Material> _materials = new List<Material>();
        private GameObject _root;
        private Ground _g;
        private bool _lowlands, _river;
        private double _roll;
        private readonly List<(double x, double z, double r)> _clearings = new List<(double, double, double)>();
        private readonly List<(double x, double z, double r)> _paddyAreas = new List<(double, double, double)>();
        /// <summary>The hamlets' clearings and the paddy fields (sim x, z, radius m), for a test to stand a man by.</summary>
        public IReadOnlyList<(double x, double z, double r)> Hamlets => _clearings;
        public IReadOnlyList<(double x, double z, double r)> Paddies => _paddyAreas;

        public int Trees { get; private set; }
        public int Triangles { get; private set; }

        private void LateUpdate()
        {
            if (_root == null) return;
            bool on = !Off && (Warming || Rig != null && Rig.SoldierWeight > 0.001f);
            if (_root.activeSelf != on)
            {
                float t0 = Time.realtimeSinceStartup;
                _root.SetActive(on);
                if (SoldierLook.Trace) Debug.Log($"[LOV] trace: the outer world {(on ? "on" : "off")} in {1000f * (Time.realtimeSinceStartup - t0):F1} ms");
            }
            if (NoRice != _riceOff && _root != null)
            {
                _riceOff = NoRice;
                foreach (var r in _root.GetComponentsInChildren<Renderer>(true)) if (r.name.Contains("rice_grass")) r.enabled = !NoRice;
            }
        }

        public void Teardown()
        {
            if (_root != null) Destroy(_root);
            _root = null;
            foreach (var m in _meshes) if (m != null) Destroy(m);
            foreach (var m in _materials) if (m != null) Destroy(m);
            _meshes.Clear();
            _materials.Clear();
            _clearings.Clear();
            _paddyAreas.Clear();
            Chimneys.Clear();
            Rice = 0;
        }

        public void Build(Ground g, MapDef map, Theatre th, int seed)
        {
            var t0 = Time.realtimeSinceStartupAsDouble;
            Teardown();
            if (g == null || th == null) return;
            _g = g;
            _lowlands = map.Theatre == "lowlands";
            _river = !double.IsNaN(g.Params.RiverX0);
            // The roll of the land away from the ground: the lowlands flat (a paddy is level), the highlands rolling.
            _roll = _lowlands ? 1.2 : 4.5;
            _root = new GameObject("outer world");
            _root.transform.SetParent(transform, false);
            var rng = new Rng(seed).Fork("outer");
            Triangles = 0;

            Settlements(map, th, rng.Fork("settle"));
            NearGround(th.Ground);
            Hills(th.Mountains);
            if (_river) RiverOn(th.RiverWater);
            _batch = new PlantBatch(160f);
            Jungle(th, rng.Fork("trees"));
            BuildPieces(th, map, rng.Fork("built"));
            foreach (var r in _batch.Build(_root.transform))
            {
                // (Too far for a shadow worth its cost.)
                r.shadowCastingMode = ShadowCastingMode.Off;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null) { _meshes.Add(mf.sharedMesh); Triangles += mf.sharedMesh.vertexCount / 2; }
            }
            _batch = null;

            _root.SetActive(Rig != null && Rig.SoldierWeight > 0.001f);
            Builds++;
            Debug.Log($"[LOV] outer world: {Trees:N0} trees, {Triangles:N0} triangles, {_clearings.Count} hamlets, "
                      + $"{_paddyAreas.Count} paddy fields, {Rice:N0} rice, {Chimneys.Count} fires, {(Time.realtimeSinceStartupAsDouble - t0) * 1000:F0} ms");
        }

        // ---- where things are --------------------------------------------------------------------------------------

        /// <summary>How far from the centre along (dx, dz) (a unit vector, sim) the ground GroundView builds ends.</summary>
        public static double EdgeAlong(double dx, double dz)
        {
            double tx = dx > 1e-9 ? (GroundView.XMax - CX) / dx : dx < -1e-9 ? (GroundView.XMin - CX) / dx : double.PositiveInfinity;
            double tz = dz > 1e-9 ? (GroundView.NearZ - CZ) / dz : dz < -1e-9 ? (GroundView.FarZ - CZ) / dz : double.PositiveInfinity;
            return Math.Min(tx, tz);
        }

        /// <summary>How far outside the built ground a point is (m; negative inside it).</summary>
        public static double Outside(double x, double z)
        {
            double ox = Math.Max(GroundView.XMin - x, x - GroundView.XMax);
            double oz = Math.Max(GroundView.FarZ - z, z - GroundView.NearZ);
            if (ox <= 0 && oz <= 0) return Math.Max(ox, oz);
            return Math.Sqrt(Math.Max(0, ox) * Math.Max(0, ox) + Math.Max(0, oz) * Math.Max(0, oz));
        }

        private static double Smooth(double e0, double e1, double v)
        {
            double t = Math.Max(0, Math.Min(1, (v - e0) / (e1 - e0)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>1 in Rice Fields' river and on its banks, fading to 0 a little way off them; 0 on a map without one.</summary>
        private double RiverNear(double x, double z, double margin = 8)
        {
            if (!_river) return 0;
            var (x0, x1) = _g.RiverAt(z);
            double bank = _g.Params.RiverBank;
            double d = Math.Max(x0 - bank - x, x - x1 - bank);
            return 1 - Smooth(0, margin, d);
        }

        /// <summary>The ground out here: the ground's own heights, with the land's roll growing in away from the edge.</summary>
        public double HeightAt(double x, double z)
        {
            double h = _g.HeightAt(x, z);
            double s = Outside(x, z);
            if (s <= 0) return h;
            double roll = Noise.Fbm2D(x * 0.006 + 13.1, z * 0.006 - 7.7, 3, 2.1, 0.5) * _roll
                        + Noise.Value2D(x * 0.031 + 3.3, z * 0.031 + 9.1) * 0.35;
            // (Not into the river's bed: it runs on in it.)
            return h + roll * Smooth(6, 140, s) * (1 - RiverNear(x, z, 14));
        }

        private bool InClearing(double x, double z, double pad)
        {
            foreach (var (cx, cz, r) in _clearings) { double dx = x - cx, dz = z - cz; if (dx * dx + dz * dz < (r + pad) * (r + pad)) return true; }
            return false;
        }

        private bool InPaddies(double x, double z, double pad)
        {
            foreach (var (cx, cz, r) in _paddyAreas) { double dx = x - cx, dz = z - cz; if (dx * dx + dz * dz < (r + pad) * (r + pad)) return true; }
            return false;
        }

        private bool OnRoad(double x, double z, double pad) => Math.Abs(z - _g.TrackCentre(x)) < 6 + pad;

        // ---- the ground ------------------------------------------------------------------------------------------------

        private void NearGround(Material mat)
        {
            if (mat == null) return;
            // Rows by distance past the edge: just inside it and under the ground (no seam to see), then a metre apart,
            // then growing a tenth each.
            var rows = new List<double> { -5, 0 };
            double sx = 0;
            while (sx < NearReach) { sx += Math.Max(1.0, sx * 0.1); rows.Add(Math.Min(sx, NearReach)); }
            int R = rows.Count, W = NearColumns + 1;
            var pos = new Vector3[R * W];
            var col = new Color32[R * W];
            for (int c = 0; c < W; c++)
            {
                double phi = 2 * Math.PI * c / NearColumns;
                double dx = Math.Sin(phi), dz = -Math.Cos(phi);
                double r0 = EdgeAlong(dx, dz);
                for (int r = 0; r < R; r++)
                {
                    double s = rows[r];
                    double x = CX + dx * (r0 + s), z = CZ + dz * (r0 + s);
                    float y = (float)HeightAt(x, z);
                    if (s < 0) y -= 0.35f; else if (s == 0) y -= 0.05f;
                    pos[r * W + c] = Coords.World(x, z, y);
                    var m = GroundView.Masks(_g, x, z);
                    // (The road runs on; the earth of a crater or a trench does not, and in the paddies the floor is wet.)
                    if (InPaddies(x, z, 0)) m.b = 255;
                    col[r * W + c] = m;
                }
            }
            var mesh = Grid("outer ground", pos, R, W);
            mesh.SetColors(col);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            Add("outer ground", mesh, mat, false, true);
        }

        private void Hills(Material source)
        {
            if (source == null) return;
            // Its own air: the massif's is for 1 to 22 km; these hills are a fifth of a kilometre to five.
            var mat = new Material(source) { name = "Outer Hills" };
            if (mat.HasProperty("_Haze")) mat.SetVector("_Haze", new Vector4(2400f, 160f, 0, 0));
            _materials.Add(mat);
            var rows = new List<double>();
            const int N = 40;
            for (int k = 0; k < N; k++) rows.Add(HillsFrom * Math.Pow(FarReach / HillsFrom, k / (double)(N - 1)));
            int R = rows.Count, W = FarColumns + 1;
            var pos = new Vector3[R * W];
            double amp0 = _lowlands ? 35 : 55, amp1 = _lowlands ? 110 : 190;
            for (int c = 0; c < W; c++)
            {
                double phi = 2 * Math.PI * c / FarColumns;
                double dx = Math.Sin(phi), dz = -Math.Cos(phi);
                double r0 = EdgeAlong(dx, dz);
                // How high the hills stand this way round: a slow swell round the horizon.
                double around = 0.5 + 0.5 * Noise.Fbm2D(Math.Cos(phi) * 1.7 + 5.2, Math.Sin(phi) * 1.7 - 2.4, 3, 2.0, 0.5);
                double amp = amp0 + (amp1 - amp0) * around;
                double baseY = HeightAt(CX + dx * (r0 + NearReach), CZ + dz * (r0 + NearReach)) - 1.2;
                for (int r = 0; r < R; r++)
                {
                    double s = rows[r];
                    double x = CX + dx * (r0 + s), z = CZ + dz * (r0 + s);
                    // Low where the Chu Pong massif is (MountainView's wedge from the battle camera, and its skirt), so it is
                    // that seen there; and low along Rice Fields' river, which runs out between them.
                    double az = Math.Abs(Math.Atan2(x, Coords.Camera.SimZ - z) * 180.0 / Math.PI);
                    double k = Smooth(32, 56, az);
                    if (_river) { var (a, b) = _g.RiverAt(z); k *= 0.4 + 0.6 * Smooth(40, 320, Math.Abs(x - 0.5 * (a + b))); }
                    double ridge = 1 - Math.Abs(Noise.Fbm2D(x / 900.0 + 1.3, z / 900.0 + 4.1, 4, 2.0, 0.5));
                    double swell = 0.5 + 0.5 * Noise.Fbm2D(x / 2600.0 - 3.1, z / 2600.0 + 0.7, 2, 2.0, 0.5);
                    double rise = Smooth(HillsFrom + 40, 2200, s);
                    double y = baseY + (amp * (0.35 * swell + 0.65 * ridge * ridge) * rise + 6 * rise) * k;
                    // (Under the near ground where the two overlap, and the far edge sunk out of sight.)
                    if (s < NearReach) y = Math.Min(y, baseY);
                    if (r == R - 1) y -= 80;
                    pos[r * W + c] = Coords.World(x, z, (float)y);
                }
            }
            var mesh = Grid("outer hills", pos, R, W);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            Add("outer hills", mesh, mat, false, false);
        }

        // A grid of R rows (outward) by W columns (round), as two triangles a cell, faced up.
        private Mesh Grid(string name, Vector3[] pos, int R, int W)
        {
            var idx = new int[(R - 1) * (W - 1) * 6];
            int k = 0;
            for (int r = 0; r < R - 1; r++)
                for (int c = 0; c < W - 1; c++)
                {
                    int a = r * W + c, b = a + 1, n = a + W, m = n + 1;
                    idx[k++] = a; idx[k++] = n; idx[k++] = b;
                    idx[k++] = b; idx[k++] = n; idx[k++] = m;
                }
            // (Faced up, whichever way the columns turn: Unity's front face is clockwise seen from above.)
            var nrm = Vector3.Cross(pos[idx[1]] - pos[idx[0]], pos[idx[2]] - pos[idx[0]]);
            if (nrm.y < 0) for (int i = 0; i < idx.Length; i += 3) (idx[i + 1], idx[i + 2]) = (idx[i + 2], idx[i + 1]);
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(pos);
            mesh.SetTriangles(idx, 0);
            Triangles += idx.Length / 3;
            return mesh;
        }

        /// <summary>Rice Fields' river, on past the ground's ends in its own bed: the river's water as RiverView lays it.</summary>
        private void RiverOn(Material water)
        {
            if (water == null) return;
            var p = _g.Params;
            const int across = 6;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Stretch(double from, double to)
            {
                int start = verts.Count, rows = 0;
                for (double z = from; z <= to + 1e-6; z += 2.0, rows++)
                {
                    var (x0, x1) = _g.RiverAt(z);
                    double a = x0 - p.RiverBank, b = x1 + p.RiverBank;
                    for (int i = 0; i <= across; i++) verts.Add(Coords.World(a + (b - a) * i / across, z, (float)p.RiverWater));
                }
                for (int j = 0; j + 1 < rows; j++)
                    for (int i = 0; i < across; i++)
                    {
                        int q = start + j * (across + 1) + i, r = q + 1, s = q + across + 1, t = s + 1;
                        tris.Add(q); tris.Add(s); tris.Add(r);
                        tris.Add(r); tris.Add(s); tris.Add(t);
                    }
            }
            // (RiverView's sheet runs z -150 to 46; on from a little inside each end, under it.)
            Stretch(44, GroundView.NearZ + NearReach);
            Stretch(GroundView.FarZ - NearReach, -148);
            var mesh = new Mesh { name = "outer river", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            var n = Vector3.Cross(verts[tris[1]] - verts[tris[0]], verts[tris[2]] - verts[tris[0]]);
            if (n.y < 0) for (int i = 0; i < tris.Count; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
            mesh.SetTriangles(tris, 0);
            var norms = new Vector3[verts.Count];
            var uv = new Vector2[verts.Count];
            for (int i = 0; i < norms.Length; i++) { norms[i] = Vector3.up; uv[i] = new Vector2(verts[i].x * 0.1f, verts[i].z * 0.1f); }
            mesh.normals = norms; mesh.uv = uv;
            mesh.RecalculateBounds();
            Triangles += tris.Count / 3;
            Add("outer river", mesh, water, false, false);
        }

        // ---- the jungle ----------------------------------------------------------------------------------------------

        private Dictionary<string, PlantSpecies> _species;
        private PlantBatch _batch;
        /// <summary>For the frame-time probe (PerfProbe off=outer, off=rice): the whole of it not drawn, or its rice alone.</summary>
        public static bool Off, NoRice;

        /// <summary>Built this many times: SoldierLook draws each new build once, unseen, before it is first looked at.</summary>
        public int Builds { get; private set; }

        /// <summary>Drawn whatever the view, for SoldierLook's warm-up (it sets the root on itself while it renders).</summary>
        public bool Warming;
        public GameObject Root => _root;
        private bool _riceOff;

        /// <summary>Where the hamlets' cooking fires smoke (the top of a roof, and a seed for each): CombatView draws it.</summary>
        public readonly List<(Vector3 at, float seed)> Chimneys = new List<(Vector3, float)>();
        public int Rice { get; private set; }

        private PlantSpecies Pick(Rng rng, params string[] names)
        {
            var avail = new List<PlantSpecies>();
            foreach (var n in names) if (_species.TryGetValue(n, out var s)) avail.Add(s);
            return avail.Count == 0 ? null : avail[rng.Int(0, avail.Count)];
        }

        private void Jungle(Theatre th, Rng rng)
        {
            _species = new Dictionary<string, PlantSpecies>();
            foreach (var p in th.Plants ?? Array.Empty<PlantSet>())
                if (p.Layout != null && p.Material != null) _species[p.Name] = new PlantSpecies(p);
            if (_species.Count == 0) return;
            var batch = _batch;
            Trees = 0;
            // The jungle's edge, how far out it comes this way round: near on the highlands, past the paddies on the lowlands.
            double EdgeAt(double phi) => (_lowlands ? 120 : 26) + (_lowlands ? 45 : 30) * (0.5 + 0.5 * Noise.Value2D(Math.Cos(phi) * 3.1 + 7.7, Math.Sin(phi) * 3.1 + 1.9));
            const double depth = 150, rowGap = 6.5, along = 5.5;
            for (double row = 0; row < depth; row += rowGap)
            {
                double phi = 0;
                while (phi < 2 * Math.PI)
                {
                    double dx = Math.Sin(phi), dz = -Math.Cos(phi);
                    double r0 = EdgeAlong(dx, dz);
                    double s = EdgeAt(phi) + row + rng.Range(-2.5, 2.5);
                    double rr = r0 + s;
                    double x = CX + dx * rr, z = CZ + dz * rr;
                    phi += (along + rng.Range(-1.5, 1.5)) / rr;
                    // Thinner toward the front, a closed canopy behind; nothing on the road or the river or in a clearing.
                    if (rng.Next() < (row < rowGap ? 0.25 : 0.06)) continue;
                    if (OnRoad(x, z, 2 + row * 0.02) || RiverNear(x, z, 10) > 0.05 || InClearing(x, z, 6) || InPaddies(x, z, 4)) continue;
                    float y = (float)HeightAt(x, z) - 0.05f;
                    PlantSpecies sp;
                    float h;
                    double palm = _lowlands ? 0.22 : 0.08;
                    if (rng.Next() < palm) { sp = Pick(rng, "coconut_palm", "palm"); h = (float)rng.Range(11, 17); }
                    else if (row < rowGap * 2) { sp = Pick(rng, "pachira", "ficus", "banana", "bamboo", "island_tree"); h = (float)rng.Range(5, 11); }
                    else if (_lowlands && rng.Next() < 0.3) { sp = Pick(rng, "bamboo", "banana"); h = (float)rng.Range(7, 12); }
                    else { sp = Pick(rng, "jacaranda", "island_tree", "jungle_tree", "jungle_tree"); h = (float)(rng.Range(13, 21) + row * 0.03); }
                    if (sp == null) continue;
                    int vi = rng.Int(0, sp.Variants.Length);
                    float scale = h / Mathf.Max(0.05f, sp.Variants[vi].Height);
                    // Darker in the depths of the canopy, as the treeline's back storeys are (FoliageDark).
                    // The canopy layered as it goes back, each row a little darker than the one before it (a canopy's depths are
                    // in its own shade), and each tree a little its own green: some toward yellow, some toward blue.
                    float bright = (float)rng.Range(0.8, 1.0) * (row < rowGap * 2 ? 0.95f : 0.82f - 0.2f * (float)(row / depth));
                    float warm = (float)rng.Range(-0.09, 0.07);
                    batch.Add(sp, vi, Coords.World(x, z, y), scale, rng.Next() < 0.5, new Color(bright * (1 + warm), bright, bright * (1 - warm * 1.4f)), (float)rng.Next());
                    Trees++;
                }
            }
            // The jungle's edge is not a row of trunks: a bank of undergrowth along its foot, head high to twice that.
            for (double phi = 0; phi < 2 * Math.PI;)
            {
                double dx = Math.Sin(phi), dz = -Math.Cos(phi);
                double r0 = EdgeAlong(dx, dz);
                double rr = r0 + EdgeAt(phi) + rng.Range(-3.0, 4.0);
                phi += rng.Range(2.0, 3.6) / rr;
                double x = CX + dx * rr, z = CZ + dz * rr;
                if (OnRoad(x, z, 2) || RiverNear(x, z, 10) > 0.05 || InClearing(x, z, 6) || InPaddies(x, z, 4)) continue;
                var sp = Pick(rng, "pachira", "ficus", "banana", "understory", "understory", "calathea");
                if (sp == null) continue;
                int vi = rng.Int(0, sp.Variants.Length);
                float h = sp.Name == "understory" || sp.Name == "calathea" ? (float)rng.Range(1.2, 2.4) : (float)rng.Range(2.5, 5.0);
                float bright = (float)rng.Range(0.82, 1.0);
                batch.Add(sp, vi, Coords.World(x, z, (float)HeightAt(x, z) - 0.05f), h / Mathf.Max(0.05f, sp.Variants[vi].Height), rng.Next() < 0.5, new Color(bright, bright, bright), (float)rng.Next());
                Trees++;
            }
            // Palms and bamboo round each hamlet, and a banana or two: what is planted where people live.
            foreach (var (cx, cz, cr) in _clearings)
            {
                int n = rng.Int(6, 12);
                for (int i = 0; i < n; i++)
                {
                    double a = rng.Range(0, 2 * Math.PI), d = cr * rng.Range(0.75, 1.15);
                    double x = cx + Math.Cos(a) * d, z = cz + Math.Sin(a) * d;
                    if (Outside(x, z) < 3 || OnRoad(x, z, 0)) continue;
                    var sp = Pick(rng, "coconut_palm", "palm", "banana", "bamboo");
                    if (sp == null) continue;
                    int vi = rng.Int(0, sp.Variants.Length);
                    float h = sp.Name == "banana" ? (float)rng.Range(3, 5) : (float)rng.Range(8, 15);
                    batch.Add(sp, vi, Coords.World(x, z, (float)HeightAt(x, z) - 0.05f), h / Mathf.Max(0.05f, sp.Variants[vi].Height), rng.Next() < 0.5, Color.white, (float)rng.Next());
                    Trees++;
                }
            }
        }

        // ---- what people built -----------------------------------------------------------------------------------

        /// <summary>Where the hamlets and the paddy fields are: chosen first, so the jungle leaves room for them.</summary>
        private void Settlements(MapDef map, Theatre th, Rng rng)
        {
            int want = _lowlands ? 5 : 4;
            for (int tries = 0; tries < 400 && _clearings.Count < want; tries++)
            {
                double phi = rng.Range(0, 2 * Math.PI);
                double dx = Math.Sin(phi), dz = -Math.Cos(phi);
                double s = _lowlands ? rng.Range(40, 100) : rng.Range(30, 70);
                double rr = EdgeAlong(dx, dz) + s, x = CX + dx * rr, z = CZ + dz * rr;
                double radius = rng.Range(16, 26);
                if (Outside(x, z) < radius + 4 || OnRoad(x, z, radius) || RiverNear(x, z, radius + 10) > 0) continue;
                bool apart = true;
                foreach (var (cx, cz, _) in _clearings) if ((cx - x) * (cx - x) + (cz - z) * (cz - z) < 140 * 140) apart = false;
                if (!apart) continue;
                _clearings.Add((x, z, radius));
            }
            if (!_lowlands)
            {
                // The highlands' paddies (PLAN §12.137): a field beside each hamlet, terraced down its slope as a valley's are.
                foreach (var (hx, hz, hr) in _clearings.ToArray())
                {
                    double ox = hx - CX, oz = hz - CZ, ol = Math.Sqrt(ox * ox + oz * oz);
                    for (int k = 0; k < 6; k++)
                    {
                        double turn = (k % 2 == 0 ? 1 : -1) * (0.5 + 0.25 * (k / 2)), radius = rng.Range(20, 30);
                        double c = Math.Cos(turn), sn = Math.Sin(turn);
                        double ux = (ox * c - oz * sn) / ol, uz = (ox * sn + oz * c) / ol;
                        double x = hx + ux * (hr + radius + 4), z = hz + uz * (hr + radius + 4);
                        if (Outside(x, z) < radius * 0.6 || OnRoad(x, z, 6) || RiverNear(x, z, radius + 6) > 0) continue;
                        _paddyAreas.Add((x, z, radius));
                        break;
                    }
                }
                return;
            }
            // Paddies all round the lowlands' ground, out to the jungle: fields of them, each its own square of dikes.
            for (int tries = 0; tries < 600 && _paddyAreas.Count < 14; tries++)
            {
                double phi = rng.Range(0, 2 * Math.PI);
                double dx = Math.Sin(phi), dz = -Math.Cos(phi);
                double rr = EdgeAlong(dx, dz) + rng.Range(30, 95), x = CX + dx * rr, z = CZ + dz * rr;
                double radius = rng.Range(28, 48);
                if (Outside(x, z) < radius * 0.6 || OnRoad(x, z, 6) || RiverNear(x, z, radius + 6) > 0 || InClearing(x, z, radius + 4)) continue;
                _paddyAreas.Add((x, z, radius));
            }
        }

        private void BuildPieces(Theatre th, MapDef map, Rng rng)
        {
            var timber = th.Timber;
            // (Woven bamboo walls and old thatch: lighter than the bunkers' timber, which their material is made from.)
            var walls = Tinted(timber, "Outer Walls", new Color(0.47f, 0.39f, 0.28f), set: true);
            var thatch = Tinted(timber, "Outer Thatch", new Color(0.5f, 0.41f, 0.27f), set: true);
            var sandbag = th.Sandbag;
            var clay = Tinted(timber, "Outer Clay", new Color(0.5f, 0.33f, 0.22f), set: true);
            var wall = new Pieces(); var roof = new Pieces(); var bags = new Pieces(); var dikes = new Pieces(); var water = new Pieces();
            var pots = new Pieces();
            var life = rng.Fork("life");
            var s = th.Structures;
            var parked = new List<Renderer>();

            // Hamlets: houses round a clearing, the lowlands' on the ground, the highlands' long houses up on posts.
            foreach (var (cx, cz, cr) in _clearings)
            {
                int n = rng.Int(4, 8);
                for (int i = 0; i < n; i++)
                {
                    double a = rng.Range(0, 2 * Math.PI), d = cr * rng.Range(0.15, 0.7);
                    double x = cx + Math.Cos(a) * d, z = cz + Math.Sin(a) * d;
                    float yaw = (float)rng.Range(0, 180);
                    float len = _lowlands ? (float)rng.Range(5, 8) : (float)rng.Range(9, 15), wide = (float)rng.Range(3.5, 5);
                    float stilts = _lowlands ? 0.3f : (float)rng.Range(1.2, 1.8);
                    float y = (float)LowestUnder(x, z, len, wide, yaw);
                    var at = Coords.World(x, z, y);
                    var q = Quaternion.Euler(0, yaw, 0);
                    if (stilts > 0.5f)
                    {
                        // The posts, and the floor on them.
                        for (int px = -1; px <= 1; px += 2)
                            for (int pz = -1; pz <= 1; pz += 2)
                                wall.Box(at + q * new Vector3(px * len * 0.42f, stilts * 0.5f, pz * wide * 0.4f), new Vector3(0.2f, stilts + 0.4f, 0.2f), q);
                    }
                    // Low walls under a steep roof that comes down near the ground, as a thatched house's does.
                    float wallH = (float)rng.Range(1.4, 1.8);
                    wall.Box(at + q * new Vector3(0, stilts + wallH * 0.5f, 0), new Vector3(len, wallH, wide), q);
                    float rise = (float)rng.Range(2.6, 3.4);
                    roof.Gable(at + q * new Vector3(0, stilts + wallH - 0.25f, 0), len + 1.2f, wide + 2.0f, rise, q);
                    // A cooking fire in about half of them: its smoke out through the thatch near the gable's end.
                    if (life.Next() < 0.55)
                        Chimneys.Add((at + q * new Vector3(len * 0.32f, stilts + wallH + rise * 0.55f, 0), (float)life.Next()));
                    // Water jars by the door.
                    int jars = life.Int(0, 4);
                    for (int j = 0; j < jars; j++)
                    {
                        var jp = at + q * new Vector3((float)life.Range(-len * 0.4, len * 0.4), 0, -(wide * 0.5f + 1.3f + (float)life.Range(0, 0.6)));
                        jp.y = (float)HeightAt(jp.x, Coords.SimZ(jp.z)) - 0.03f;
                        float js = (float)life.Range(0.75, 1.15);
                        pots.Lathe(jp, Jar, js, 9);
                    }
                }
                // What a farm has round its houses: a fence along a yard or two, haystacks, a rack for drying rice, a cart.
                for (int f = life.Int(1, 3); f > 0; f--)
                {
                    double a = life.Range(0, 2 * Math.PI), d = cr * life.Range(0.55, 0.9);
                    double fx = cx + Math.Cos(a) * d, fz = cz + Math.Sin(a) * d;
                    float yaw = (float)(-a * 180 / Math.PI) + 90f + (float)life.Range(-15, 15);
                    var q = Quaternion.Euler(0, yaw, 0);
                    int posts = life.Int(5, 11);
                    for (int k = 0; k < posts; k++)
                    {
                        if (life.Next() < 0.12) continue;   // (a post gone)
                        var pp = Coords.World(fx, fz, 0) + q * new Vector3((k - posts * 0.5f) * 2f, 0, 0);
                        pp.y = (float)HeightAt(pp.x, Coords.SimZ(pp.z));
                        wall.Box(pp + Vector3.up * 0.55f, new Vector3(0.12f, 1.1f, 0.12f), q * Quaternion.Euler((float)life.Range(-4, 4), 0, (float)life.Range(-5, 5)));
                        if (k + 1 < posts)
                        {
                            var mid = pp + q * new Vector3(1f, 0, 0);
                            wall.Box(mid + Vector3.up * 0.85f, new Vector3(2.0f, 0.06f, 0.06f), q);
                            wall.Box(mid + Vector3.up * 0.45f, new Vector3(2.0f, 0.06f, 0.06f), q);
                        }
                    }
                }
                for (int h = life.Int(1, 4); h > 0; h--)
                {
                    double a = life.Range(0, 2 * Math.PI), d = cr * life.Range(0.4, 0.95);
                    double hx = cx + Math.Cos(a) * d, hz = cz + Math.Sin(a) * d;
                    var hp = Coords.World(hx, hz, (float)HeightAt(hx, hz) - 0.1f);
                    float hr = (float)life.Range(1.1, 1.6);
                    roof.Lathe(hp, Stack, hr, 12);
                    wall.Box(hp + Vector3.up * (1.55f * hr + 0.3f), new Vector3(0.08f, 0.8f, 0.08f), Quaternion.identity);   // (its pole)
                }
                if (life.Next() < 0.8)
                {
                    double a = life.Range(0, 2 * Math.PI), d = cr * life.Range(0.3, 0.8);
                    double rx = cx + Math.Cos(a) * d, rz = cz + Math.Sin(a) * d;
                    var q = Quaternion.Euler(0, (float)life.Range(0, 180), 0);
                    var rp = Coords.World(rx, rz, (float)HeightAt(rx, rz));
                    for (int k = -1; k <= 1; k += 2)
                        for (int m = -1; m <= 1; m += 2)
                            wall.Box(rp + q * new Vector3(k * 1.8f, 0.8f, m * 0.25f), new Vector3(0.1f, 1.6f, 0.1f), q);
                    for (int k = 0; k < 3; k++) wall.Box(rp + q * new Vector3(0, 0.6f + k * 0.4f, 0), new Vector3(3.8f, 0.05f, 0.05f), q);
                    // Sheaves hung over it to dry.
                    roof.Box(rp + q * new Vector3(0, 0.95f, 0), new Vector3(3.4f, 0.7f, 0.18f), q);
                }
                if (s.Ready && s.Of("ox_cart") != null && life.Next() < 0.7)
                {
                    double a = life.Range(0, 2 * Math.PI), d = cr * life.Range(0.4, 0.85);
                    Park(s, parked, "ox_cart", cx + Math.Cos(a) * d, cz + Math.Sin(a) * d, (float)life.Range(0, 360), 4.6f, 1.7f, null);
                }
            }

            // Paddy fields: squares of water inside their dikes, each a hand higher or lower than the next, as the land goes.
            foreach (var (cx, cz, cr) in _paddyAreas)
            {
                double size = rng.Range(14, 22), yaw = rng.Range(0, Math.PI / 2);
                double ca = Math.Cos(yaw), sa = Math.Sin(yaw);
                int n = (int)Math.Ceiling(cr / size);
                for (int i = -n; i <= n; i++)
                    for (int j = -n; j <= n; j++)
                    {
                        double u = i * size, v = j * size;
                        if (u * u + v * v > cr * cr) continue;
                        double x = cx + u * ca - v * sa, z = cz + u * sa + v * ca;
                        if (Outside(x, z) < size || OnRoad(x, z, size * 0.7) || RiverNear(x, z, size) > 0 || InClearing(x, z, size * 0.6)) continue;
                        float half = (float)size * 0.5f;
                        float lo = float.MaxValue, hi = float.MinValue;
                        for (int k = 0; k < 9; k++)
                        {
                            double ku = (k % 3 - 1) * half, kv = (k / 3 - 1) * half;
                            float hh = (float)HeightAt(x + ku * ca - kv * sa, z + ku * sa + kv * ca);
                            lo = Mathf.Min(lo, hh); hi = Mathf.Max(hi, hh);
                        }
                        float level = hi + 0.06f;
                        var q = Quaternion.Euler(0, -(float)(yaw * 180 / Math.PI), 0);
                        var at = Coords.World(x, z, level);
                        water.Quad(at, (float)size, (float)size, q);
                        // Rice in rows standing in the water, in most of them (a field left fallow is water alone).
                        if ((_species.TryGetValue("rice_grass", out var rice) || _species.TryGetValue("grass_tuft", out rice)) && life.Next() > 0.15)
                        {
                            float young = (float)life.Range(0.8, 1.15);
                            for (float lu = -half + 0.9f; lu < half - 0.6f; lu += 1.2f)
                                for (float lv = -half + 0.9f; lv < half - 0.6f; lv += 1.0f)
                                {
                                    var rp = at + q * new Vector3(lu + (float)life.Range(-0.2, 0.2), 0, lv + (float)life.Range(-0.15, 0.15));
                                    rp.y = level - 0.06f;
                                    int vi = life.Int(0, rice.Variants.Length);
                                    float th2 = young * (float)life.Range(0.75, 1.0);
                                    float b = (float)life.Range(0.88, 1.05);
                                    _batch.Add(rice, vi, rp, th2 / Mathf.Max(0.05f, rice.Variants[vi].Height), life.Next() < 0.5, new Color(b, b, b * 0.92f), (float)life.Next());
                                    Rice++;
                                }
                        }
                        // The dikes on two sides (the cell beside it brings the others); a little more round the field's edge.
                        float top = level + 0.28f, bottom = lo - 0.3f, h = top - bottom;
                        var mid = new Vector3(at.x, bottom + h * 0.5f, at.z);
                        // (Banks, sloped as earth stands, not walls: the ground's texture is laid from above, and on a sheer face it ran
                        // down in stripes like boards.)
                        var across = q * Quaternion.Euler(0, 90, 0);
                        dikes.Bank(mid + q * new Vector3(half, 0, 0), (float)size + 1.2f, 0.6f, 0.6f + 2f * h, h, across);
                        dikes.Bank(mid + q * new Vector3(0, 0, half), (float)size + 1.2f, 0.6f, 0.6f + 2f * h, h, q);
                        if (i == -n || (u - size) * (u - size) + v * v > cr * cr) dikes.Bank(mid + q * new Vector3(-half, 0, 0), (float)size + 1.2f, 0.6f, 0.6f + 2f * h, h, across);
                        if (j == -n || u * u + (v - size) * (v - size) > cr * cr) dikes.Bank(mid + q * new Vector3(0, 0, -half), (float)size + 1.2f, 0.6f, 0.6f + 2f * h, h, q);
                    }
            }

            // The highlands: a line of bunkers behind the base, and the road out guarded where it leaves the ground.
            if (!_lowlands && sandbag != null)
            {
                double from = map.UsEast ? 20 : -150, to = map.UsEast ? 150 : -20;
                for (double x = from; x <= to; x += rng.Range(18, 26))
                {
                    double z = GroundView.NearZ + rng.Range(9, 13);
                    if (OnRoad(x, z, 3)) continue;
                    float yaw = (float)rng.Range(-6, 6);
                    float y = (float)LowestUnder(x, z, 3.2f, 2.4f, yaw);
                    var q = Quaternion.Euler(0, yaw, 0);
                    var at = Coords.World(x, z, y);
                    // Walls of bags, a slot facing out, a log roof over them, earth piled over the roof.
                    bags.Box(at + q * new Vector3(0, 0.55f, -1.1f), new Vector3(3.4f, 1.1f, 0.6f), q);
                    bags.Box(at + q * new Vector3(0, 0.55f, 1.1f), new Vector3(3.4f, 0.55f, 0.6f), q);
                    bags.Box(at + q * new Vector3(0, 0.95f, 1.1f), new Vector3(1.0f, 0.3f, 0.6f), q);
                    bags.Box(at + q * new Vector3(-1.5f, 0.55f, 0), new Vector3(0.6f, 1.1f, 2.8f), q);
                    bags.Box(at + q * new Vector3(1.5f, 0.55f, 0), new Vector3(0.6f, 1.1f, 2.8f), q);
                    wall.Box(at + q * new Vector3(0, 1.22f, 0), new Vector3(3.8f, 0.24f, 3.0f), q);
                    bags.Box(at + q * new Vector3(0, 1.45f, 0), new Vector3(3.4f, 0.25f, 2.6f), q);
                }
            }

            Add("outer walls", wall.Mesh("outer walls"), walls, true, true);
            Add("outer roofs", roof.Mesh("outer roofs"), thatch, true, true);
            if (sandbag != null) Add("outer bunkers", bags.Mesh("outer bunkers"), sandbag, true, true);
            if (th.Ground != null) Add("outer dikes", dikes.Mesh("outer dikes", earth: true), th.Ground, false, true);
            // (The highlands' theatre has no paddy water of its own: the lowlands' is borrowed.)
            var paddyWater = th.PaddyWater;
            if (paddyWater == null && GameRoot.Instance != null)
                foreach (var t in GameRoot.Instance.Theatres) if (t != null && t.PaddyWater != null) { paddyWater = t.PaddyWater; break; }
            if (paddyWater != null) Add("outer paddy water", water.Mesh("outer paddy water", flat: true), paddyWater, false, false);
            Add("outer pots", pots.Mesh("outer pots"), clay, true, true);

            // A truck burned out on the road where it leaves the ground, nose in the ditch; the jeep further on, on the highlands.
            if (s.Ready)
            {
                var burned = Tinted(s.Vehicles, "Outer Wreck", new Color(0.32f, 0.29f, 0.26f));
                double side = rng.Next() < 0.5 ? -1 : 1;
                double wx = side * (GroundView.XMax + rng.Range(22, 40)), wz = _g.TrackCentre(wx) + rng.Range(2.5, 4.0);
                Park(s, parked, "m35_open", wx, wz, (float)(side > 0 ? 8 : 172) + (float)rng.Range(-14, 14), 7.0f, 2.4f, burned);
                if (!_lowlands)
                {
                    double jx = -side * (GroundView.XMax + rng.Range(30, 60)), jz = _g.TrackCentre(jx) - rng.Range(3, 5);
                    Park(s, parked, "jeep", jx, jz, (float)rng.Range(0, 360), 3.6f, 1.7f, burned);
                }
            }
        }

        private void Park(StructureSet s, List<Renderer> parked, string name, double x, double z, float yaw, float len, float wide, Material mat)
        {
            // (Structures.Park stands it on the ground's heights; here, on this ground's.)
            var turn = Quaternion.Euler(0, yaw, 0);
            Vector3 alongV = turn * Vector3.right * (len * 0.5f), across = turn * Vector3.forward * (wide * 0.5f);
            float H(Vector3 off) => (float)HeightAt(x + off.x, z - off.z);
            float front = H(alongV), back = H(-alongV), left = H(across), right = H(-across);
            var mid = Coords.World(x, z, (front + back + left + right) * 0.25f - 0.12f);
            var up = Vector3.Cross(across * 2f + Vector3.up * (left - right), alongV * 2f + Vector3.up * (front - back)).normalized;
            if (up.y < 0) up = -up;
            var r = s.Place(_root.transform, parked, name, mid, yaw, null, Quaternion.FromToRotation(Vector3.up, up));
            if (r == null) return;
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private double LowestUnder(double x, double z, float len, float wide, float yaw)
        {
            double lo = double.MaxValue;
            var q = Quaternion.Euler(0, yaw, 0);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    var o = q * new Vector3(i * len * 0.5f, 0, j * wide * 0.5f);
                    lo = Math.Min(lo, HeightAt(x + o.x, z - o.z));
                }
            return lo;
        }

        private Material Tinted(Material source, string name, Color tint, bool set = false)
        {
            if (source == null) return null;
            var m = new Material(source) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", set ? tint : m.GetColor("_BaseColor") * tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", set ? tint : m.GetColor("_Color") * tint);
            _materials.Add(m);
            return m;
        }

        private void Add(string name, Mesh mesh, Material mat, bool shadows, bool receive)
        {
            if (mesh == null || mat == null) return;
            if (!_meshes.Contains(mesh)) _meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = receive;
        }

        /// <summary>A water jar's profile (m, at its size): a narrow foot, a full belly, a short neck and a lip.</summary>
        private static readonly Vector2[] Jar =
        {
            new Vector2(0.15f, 0f), new Vector2(0.27f, 0.12f), new Vector2(0.32f, 0.3f), new Vector2(0.28f, 0.5f),
            new Vector2(0.15f, 0.62f), new Vector2(0.14f, 0.68f), new Vector2(0.17f, 0.72f), new Vector2(0f, 0.72f),
        };
        /// <summary>A haystack's (per metre of its radius): round round a pole, its top pulled in to a point.</summary>
        private static readonly Vector2[] Stack =
        {
            new Vector2(0.85f, 0f), new Vector2(1f, 0.35f), new Vector2(0.95f, 0.75f), new Vector2(0.62f, 1.15f),
            new Vector2(0.18f, 1.45f), new Vector2(0f, 1.55f),
        };

        /// <summary>Boxes, gables and level squares, gathered into one mesh, with UVs a metre to the repeat.</summary>
        private sealed class Pieces
        {
            private readonly List<Vector3> _p = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int> _t = new List<int>();

            private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u, float v)
            {
                int k = _p.Count;
                var n = Vector3.Cross(b - a, d - a).normalized;
                _p.Add(a); _p.Add(b); _p.Add(c); _p.Add(d);
                for (int i = 0; i < 4; i++) _n.Add(n);
                _uv.Add(new Vector2(0, 0)); _uv.Add(new Vector2(u, 0)); _uv.Add(new Vector2(u, v)); _uv.Add(new Vector2(0, v));
                _t.Add(k); _t.Add(k + 3); _t.Add(k + 2); _t.Add(k); _t.Add(k + 2); _t.Add(k + 1);
            }

            public void Box(Vector3 c, Vector3 size, Quaternion q)
            {
                Vector3 X = q * Vector3.right * (size.x * 0.5f), Y = Vector3.up * (size.y * 0.5f), Z = q * Vector3.forward * (size.z * 0.5f);
                Vector3 P(int i, int j, int k) => c + X * i + Y * j + Z * k;
                // Each face counter-clockwise seen from outside, which Face winds Unity's way.
                Face(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), size.y, size.x);   // -z
                Face(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), size.y, size.x);       // +z
                Face(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), size.y, size.z);   // -x
                Face(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), size.y, size.z);       // +x
                Face(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), size.z, size.x);       // top
            }

            /// <summary>A pitched roof: its eaves at c, its ridge along its length, the ends closed.</summary>
            public void Gable(Vector3 c, float len, float wide, float rise, Quaternion q)
            {
                Vector3 X = q * Vector3.right * (len * 0.5f), Z = q * Vector3.forward * (wide * 0.5f), R = Vector3.up * rise;
                float slope = Mathf.Sqrt(wide * wide * 0.25f + rise * rise);
                // The two slopes, from the eave up to the ridge.
                Face(c - X - Z, c - X + R, c + X + R, c + X - Z, slope, len);
                Face(c + X + Z, c + X + R, c - X + R, c - X + Z, slope, len);
                // The ends: a triangle each (a quad with two corners at the ridge).
                Face(c - X + Z, c - X + R, c - X + R, c - X - Z, rise, wide);
                Face(c + X - Z, c + X + R, c + X + R, c + X + Z, rise, wide);
            }

            /// <summary>A bank of earth along its length (along q's x), centred at c: so wide on top and at its foot, so high.</summary>
            public void Bank(Vector3 c, float len, float top, float foot, float high, Quaternion q)
            {
                Vector3 X = q * Vector3.right * (len * 0.5f), Zt = q * Vector3.forward * (top * 0.5f), Zf = q * Vector3.forward * (foot * 0.5f);
                Vector3 lo = c + Vector3.down * (high * 0.5f), hi = c + Vector3.up * (high * 0.5f);
                float slope = Mathf.Sqrt(high * high + (foot - top) * (foot - top) * 0.25f);
                Face(lo - X - Zf, hi - X - Zt, hi + X - Zt, lo + X - Zf, slope, len);   // the near slope
                Face(lo + X + Zf, hi + X + Zt, hi - X + Zt, lo - X + Zf, slope, len);   // the far
                Face(hi - X - Zt, hi - X + Zt, hi + X + Zt, hi + X - Zt, top, len);     // the top
            }

            /// <summary>A round thing turned on a lathe: a profile of (radius, height) from the foot up, scaled, in so many sides.</summary>
            public void Lathe(Vector3 foot, Vector2[] profile, float scale, int sides)
            {
                for (int i = 0; i + 1 < profile.Length; i++)
                {
                    Vector2 lo = profile[i] * scale, hi = profile[i + 1] * scale;
                    for (int k = 0; k < sides; k++)
                    {
                        float t0 = 2 * Mathf.PI * k / sides, t1 = 2 * Mathf.PI * (k + 1) / sides;
                        Vector3 R0 = new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)), R1 = new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1));
                        Face(foot + R0 * lo.x + Vector3.up * lo.y, foot + R0 * hi.x + Vector3.up * hi.y,
                             foot + R1 * hi.x + Vector3.up * hi.y, foot + R1 * lo.x + Vector3.up * lo.y, hi.y - lo.y, (lo.x + hi.x) * 0.5f);
                    }
                }
            }

            public void Quad(Vector3 c, float a, float b, Quaternion q)
            {
                Vector3 X = q * Vector3.right * (a * 0.5f), Z = q * Vector3.forward * (b * 0.5f);
                Face(c - X - Z, c - X + Z, c + X + Z, c + X - Z, a, b);
            }

            public Mesh Mesh(string name, bool earth = false, bool flat = false)
            {
                if (_p.Count == 0) return null;
                var m = new Mesh { name = name, indexFormat = _p.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(_p);
                m.SetNormals(_n);
                if (flat)
                {
                    // (The water's UVs from where it is, as RiverView's: its ripples run on from square to square.)
                    var uv = new Vector2[_p.Count];
                    for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(_p[i].x * 0.1f, _p[i].z * 0.1f);
                    m.uv = uv;
                }
                else m.SetUVs(0, _uv);
                // (The dikes in the ground's own material: bare earth, LOV/Ground's g mask.)
                if (earth) { var col = new Color32[_p.Count]; for (int i = 0; i < col.Length; i++) col[i] = new Color32(0, 255, 0, 0); m.colors32 = col; }
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }
    }
}
