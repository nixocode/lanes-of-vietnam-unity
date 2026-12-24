using System;
using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The terrain, built at load from <see cref="Ground.HeightAt"/> — the same
    /// function anything standing on the ground asks. No mesh is shipped: the
    /// ground is a few hundred lines of maths and costs nothing to download.
    ///
    /// Chunked along x so the camera's pan culls what it cannot see, and in
    /// three resolutions by distance: the playfield is 0.4 m, fine enough for
    /// crater lips and trench edges to hold their silhouette at 40 m; beyond
    /// the far lane it coarsens, because a camera looking along the ground at
    /// a fraction of a degree sees depth foreshortened to almost nothing.
    ///
    /// Vertex colour carries the ground's own masks for the shader — r is the
    /// track, g is disturbed earth (crater bowls, trench cuts, banks), b is
    /// wet low ground — computed from the same features the heights are, so
    /// the dirt is where the track is.
    /// </summary>
    public sealed class GroundView : MonoBehaviour
    {
        public Material Material;

        /// <summary>(near sim z, far sim z, metres per vertex).</summary>
        private static readonly (double near, double far, double step)[] Bands =
        {
            (32, -22, 0.4),
            (-22, -64, 1.0),
            (-64, -170, 2.5),
        };

        public const double XMin = -170, XMax = 170, ChunkWidth = 34;
        /// <summary>The ground's near and far edges (sim z): the first band's near and the last band's far (OuterWorld goes on from them).</summary>
        public const double NearZ = 32, FarZ = -170;
        private const float Skirt = 0.6f;

        public int Vertices { get; private set; }
        public int Triangles { get; private set; }

        public void Build(Ground g)
        {
            var t0 = Time.realtimeSinceStartupAsDouble;
            foreach (Transform c in transform) Destroy(c.gameObject);
            Vertices = Triangles = 0;
            _near.Clear();
            int chunks = (int)Math.Ceiling((XMax - XMin) / ChunkWidth);
            foreach (var band in Bands)
            {
                for (int i = 0; i < chunks; i++)
                {
                    double x0 = XMin + i * ChunkWidth;
                    BuildChunk(g, x0, Math.Min(XMax, x0 + ChunkWidth), band.near, band.far, band.step);
                }
            }
            Debug.Log($"[LOV] ground: {Vertices:N0} vertices, {Triangles:N0} triangles, "
                      + $"{(Time.realtimeSinceStartupAsDouble - t0) * 1000:F0} ms");
        }

        private void BuildChunk(Ground g, double x0, double x1, double zNear, double zFar, double step)
        {
            int nx = (int)Math.Round((x1 - x0) / step) + 1;
            int nz = (int)Math.Round((zNear - zFar) / step) + 1;
            double dx = (x1 - x0) / (nx - 1), dz = (zNear - zFar) / (nz - 1);

            // Heights with a one-cell border, so normals at the chunk's edge
            // come from real neighbours and adjacent chunks agree.
            var h = new float[(nx + 2) * (nz + 2)];
            for (int j = -1; j <= nz; j++)
            {
                double z = zNear - j * dz;
                for (int i = -1; i <= nx; i++)
                {
                    h[(j + 1) * (nx + 2) + (i + 1)] = (float)g.HeightAt(x0 + i * dx, z);
                }
            }
            float H(int i, int j) => h[(j + 1) * (nx + 2) + (i + 1)];

            int skirtVerts = 2 * (nx + nz) * 2;
            int count = nx * nz + skirtVerts;
            var pos = new Vector3[count];
            var nrm = new Vector3[count];
            var col = new Color32[count];
            var uv = new Vector2[count];
            var idx = new List<int>((nx - 1) * (nz - 1) * 6 + skirtVerts * 6);

            for (int j = 0; j < nz; j++)
            {
                double z = zNear - j * dz;
                for (int i = 0; i < nx; i++)
                {
                    double x = x0 + i * dx;
                    int v = j * nx + i;
                    pos[v] = Coords.World(x, z, H(i, j));
                    // World z is -sim z, so d/dworldz = -d/dsimz.
                    float gx = (H(i + 1, j) - H(i - 1, j)) / (float)(2 * dx);
                    float gzSim = (H(i, j - 1) - H(i, j + 1)) / (float)(2 * dz);
                    nrm[v] = new Vector3(-gx, 1f, gzSim).normalized;
                    col[v] = Masks(g, x, z);
                    uv[v] = new Vector2((float)x, (float)-z);
                }
            }
            for (int j = 0; j < nz - 1; j++)
            {
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    // Wound for Unity's left-handed, clockwise-front convention
                    // as seen from above.
                    idx.Add(a); idx.Add(c); idx.Add(b);
                    idx.Add(b); idx.Add(c); idx.Add(d);
                }
            }

            // Skirts: a strip hanging down from every edge, so the seams
            // between bands of different resolution never show sky. Both
            // windings, so which way an edge faces never needs working out.
            int s = nx * nz;
            void SkirtEdge(int from, int stride, int n)
            {
                for (int k = 0; k < n; k++)
                {
                    int src = from + k * stride;
                    pos[s + 2 * k] = pos[src];
                    pos[s + 2 * k + 1] = pos[src] - new Vector3(0, Skirt, 0);
                    nrm[s + 2 * k] = nrm[s + 2 * k + 1] = nrm[src];
                    col[s + 2 * k] = col[s + 2 * k + 1] = col[src];
                    uv[s + 2 * k] = uv[s + 2 * k + 1] = uv[src];
                }
                for (int k = 0; k < n - 1; k++)
                {
                    int a = s + 2 * k, b = a + 1, c = a + 2, d = a + 3;
                    idx.Add(a); idx.Add(c); idx.Add(b); idx.Add(b); idx.Add(c); idx.Add(d);
                    idx.Add(a); idx.Add(b); idx.Add(c); idx.Add(b); idx.Add(d); idx.Add(c);
                }
                s += 2 * n;
            }
            SkirtEdge(0, 1, nx);                 // near edge
            SkirtEdge((nz - 1) * nx, 1, nx);     // far edge
            SkirtEdge(0, nx, nz);                // west edge
            SkirtEdge(nx - 1, nx, nz);           // east edge

            var mesh = new Mesh { name = $"ground {x0:F0}..{x1:F0} z{zNear:F0}..{zFar:F0}" };
            mesh.indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetColors(col);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            // (The playfield's chunks stay readable: a trench dug in a battle changes them, Redig. The rest are the card's alone.)
            bool play = zNear == Bands[0].near && x1 > -Coords.HalfLength - 6 && x0 < Coords.HalfLength + 6;
            if (play) _near.Add(new Chunk { Mesh = mesh, X0 = x0, ZNear = zNear, Dx = dx, Dz = dz, Nx = nx, Nz = nz });
            mesh.UploadMeshData(!play);

            var go = new GameObject(mesh.name);
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Material;
            // The ground receives shadows and casts none: in this light a berm's
            // shadow on the ground behind it is invisible, and the shadow map's
            // fill is better spent on men and plants.
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            Vertices += count;
            Triangles += idx.Count / 3;
        }

        private sealed class Chunk
        {
            public Mesh Mesh;
            public double X0, ZNear, Dx, Dz;
            public int Nx, Nz;
        }
        private readonly List<Chunk> _near = new List<Chunk>();
        private readonly List<Vector3> _pos = new List<Vector3>(), _nrm = new List<Vector3>();
        private readonly List<Color32> _col = new List<Color32>();

        /// <summary>
        /// The ground drawn again between x0 and x1, z0 and z1 (the simulation's), after it was dug (MapDef.Reshape): only the
        /// vertices there worked out again, a few hundred, and the one or two chunks they are in sent to the card.
        /// </summary>
        public void Redig(Ground g, double x0, double x1, double z0, double z1)
        {
            foreach (var c in _near)
            {
                int i0 = Math.Max(0, (int)Math.Floor((x0 - c.X0) / c.Dx)), i1 = Math.Min(c.Nx - 1, (int)Math.Ceiling((x1 - c.X0) / c.Dx));
                int j0 = Math.Max(0, (int)Math.Floor((c.ZNear - z1) / c.Dz)), j1 = Math.Min(c.Nz - 1, (int)Math.Ceiling((c.ZNear - z0) / c.Dz));
                if (i0 > i1 || j0 > j1) continue;
                c.Mesh.GetVertices(_pos); c.Mesh.GetNormals(_nrm); c.Mesh.GetColors(_col);
                int skirts = c.Nx * c.Nz + 4 * c.Nx;
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        double x = c.X0 + i * c.Dx, z = c.ZNear - j * c.Dz;
                        int k = j * c.Nx + i;
                        _pos[k] = Coords.World(x, z, (float)g.HeightAt(x, z));
                        float gx = (float)((g.HeightAt(x + c.Dx, z) - g.HeightAt(x - c.Dx, z)) / (2 * c.Dx));
                        float gz = (float)((g.HeightAt(x, z + c.Dz) - g.HeightAt(x, z - c.Dz)) / (2 * c.Dz));
                        _nrm[k] = new Vector3(-gx, 1f, gz).normalized;
                        _col[k] = Masks(g, x, z);
                        // The skirt down the chunk's west or east edge goes down with it, or it stands across the trench.
                        // (BuildChunk's order: near and far edges, then west, then east, two vertices each.)
                        if (i != 0 && i != c.Nx - 1) continue;
                        int s = skirts + 2 * ((i == 0 ? 0 : c.Nz) + j);
                        _pos[s] = _pos[k]; _pos[s + 1] = _pos[k] - new Vector3(0, Skirt, 0);
                        _nrm[s] = _nrm[s + 1] = _nrm[k];
                        _col[s] = _col[s + 1] = _col[k];
                    }
                c.Mesh.SetVertices(_pos); c.Mesh.SetNormals(_nrm); c.Mesh.SetColors(_col);
            }
        }

        /// <summary>The ground's material masks at a point. See the class comment.</summary>
        public static Color32 Masks(Ground g, double x, double z)
        {
            double track = g.TrackMask(x, z) * g.Params.TrackPaint;
            double disturbed = 0, cut = 0;
            foreach (var c in g.Craters)
            {
                double d = JsMath.Hypot(x - c.X, z - c.Z) / c.R;
                if (d < 1.6) disturbed = Math.Max(disturbed, 1 - Math.Max(0, d - 0.9) / 0.7);
            }
            foreach (var t in g.Trenches)
            {
                if (Math.Abs(x - t.X) > t.Length * 0.5 + 1) continue;
                double d = Math.Abs(z - t.Z) / t.Width;
                // The cut and the spoil thrown up behind it are bare earth.
                if (d < 2.2) disturbed = Math.Max(disturbed, 1 - Math.Max(0, d - 1.2));
                if (d < 2.4) cut = 1;
            }
            foreach (var m in g.Mounds)
            {
                if (Math.Abs(x - m.X) > m.Length * 0.5) continue;
                double d = Math.Abs(z - m.Z) / m.Width;
                if (d < 1.2) disturbed = Math.Max(disturbed, 0.55 * (1 - d / 1.2));
            }
            // Wet where the track is lowest: the ruts hold water.
            double wet = track * Math.Max(0, Math.Min(1, (0.1 - g.HeightAt(x, z) + g.HeightAt(x, z + 3)) * 2));
            // Rice Fields: under the water, a paddy's floor and the river's bed and banks, wet earth: mud, not grass.
            double water = g.WaterAt(x, z);
            if (!double.IsNaN(water))
            {
                double under = Math.Max(0, Math.Min(1, (water - g.HeightAt(x, z) + 0.06) / 0.16));
                disturbed = Math.Max(disturbed, under);
                wet = Math.Max(wet, under);
            }
            // A worn ground (GroundParams.Wear: LZ X-Ray): trodden paths, leaf litter, churned mud and standing water.
            if (g.Params.Wear > 0) Worn(g, x, z, cut > 0, ref track, ref disturbed, ref wet);
            return new Color32((byte)(Math.Min(1, track) * 255), (byte)(Math.Min(1, disturbed) * 255), (byte)(Math.Min(1, Math.Max(0, wet)) * 255), 255);
        }

        /// <summary>
        /// The masks of a worn ground (the owner, 2026-11-26: "make it come to life"). In the track's channel, the paths men
        /// have trodden to bare earth along the lanes (wandering, wider and narrower), and the forest floor's leaf litter in
        /// patches through the grass (a little of the track's weight, which the shader draws as its verge); in the earth's,
        /// mud where they have churned it; in the wet, puddles standing in the mud and the paths, and in every hollow.
        /// </summary>
        private static void Worn(Ground g, double x, double z, bool trench, ref double track, ref double disturbed, ref double wet)
        {
            double wear = g.Params.Wear;
            double path = 0;
            foreach (double pz in g.Params.PathZ)
            {
                double centre = pz + 0.9 * Math.Sin(x * 0.17 + pz) + 0.5 * Math.Sin(x * 0.051 + 1.7);
                double half = 0.9 + 0.7 * Noise(x * 0.21 + pz * 3.1, 4.2);
                double d = Math.Abs(z - centre);
                path = Math.Max(path, Smooth(half + 0.9, half - 0.3, d));
            }
            double litter = Smooth(0.3, 0.58, Noise(x / 5.5, z / 5.5));
            double mud = Smooth(0.6, 0.74, Noise(x / 8.0 + 31.7, z / 8.0 + 17.3)) * 0.9;
            // A path is trodden to mud, dark and churned, not the track's dry earth; broken here and there by the leaf
            // litter at its edges.
            mud = Math.Max(mud, path * (0.62 + 0.3 * Noise(x / 3.0 + 9.1, z / 3.0 + 2.3)));
            // (Most of what is not grass is mud, dark and wet; the leaf litter's lighter floor only at the patches' edges.)
            mud = Math.Max(mud, litter * 0.62);
            track = Math.Max(track, wear * Math.Max(path * 0.28, litter * (1 - litter) * 0.9));
            disturbed = Math.Max(disturbed, wear * mud);
            // Puddles: blobs in the mud and the paths, and wherever the ground is lower than round about it.
            double blob = Smooth(0.6, 0.72, Noise(x / 2.1 + 7.7, z / 2.1 + 3.3));
            double h = g.HeightAt(x, z);
            double hollow = (g.HeightAt(x + 1.5, z) + g.HeightAt(x - 1.5, z) + g.HeightAt(x, z + 1.5) + g.HeightAt(x, z - 1.5)) * 0.25 - h;
            // (Not at the foot of a terrace's wall or step, which is a hollow by that sum and stood water all along every one
            // of The Razorback's faces, shining like glass: a hillside's terraces drain down it.)
            if (g.Params.TerraceLaneZ.Length > 0) hollow = 0;
            double pool = Math.Max(blob * Math.Max(mud, path * 0.8), Smooth(0.04, 0.12, hollow) * Math.Max(mud, 0.5));
            // (Not in a trench or its spoil: a fighting position is dug where it drains, and its floor is dry earth.)
            // (On terraced ground none at all: a hillside's terraces drain down it, and the second captures, 2026-12-16, still
            // had glossy water on the treads. Its mud only damp.)
            bool terraced = g.Params.TerraceLaneZ.Length > 0;
            if (!trench && !terraced) wet = Math.Max(wet, wear * pool);
            // The mud damp all through: darker, and a little of the sky's light on it.
            wet = Math.Max(wet, wear * mud * (terraced ? 0.25 : 0.62));
        }

        private static double Smooth(double e0, double e1, double v)
        {
            double t = Math.Max(0, Math.Min(1, (v - e0) / (e1 - e0)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>Value noise on a hashed lattice, smooth-stepped, 0 to 1 (as the ground shader's own).</summary>
        private static double Noise(double x, double z)
        {
            double ix = Math.Floor(x), iz = Math.Floor(z), fx = x - ix, fz = z - iz;
            double ux = fx * fx * (3 - 2 * fx), uz = fz * fz * (3 - 2 * fz);
            double a = Hash(ix, iz), b = Hash(ix + 1, iz), c = Hash(ix, iz + 1), d = Hash(ix + 1, iz + 1);
            return (a + (b - a) * ux) + ((c + (d - c) * ux) - (a + (b - a) * ux)) * uz;
        }

        private static double Hash(double x, double z)
        {
            double h = Math.Sin(x * 127.1 + z * 311.7) * 43758.5453;
            return h - Math.Floor(h);
        }
    }
}
