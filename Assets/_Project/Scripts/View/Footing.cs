using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The earth at the foot of what is built (the owner, 2026-12-25, of a wall of bags on clean grass: "still looks quite
    /// bad, needs to blend in more"): thrown up against it, heaped at its ends, and trodden out into the grass round about.
    ///
    /// It is a piece of the ground itself, in the ground's own material and by the ground's own masks (GroundView.Masks), so
    /// at its edge it is the ground it lies on, a little under it, and there is no line where it stops. Toward the wall it
    /// turns to dug earth, damp at the foot, and rises.
    /// </summary>
    public static class Footing
    {
        /// <summary>How the earth lies along something.</summary>
        public struct Shape
        {
            /// <summary>Half as deep as what stands there: the earth is full height as far as this from its middle line.</summary>
            public float Half;
            /// <summary>How high it is thrown against it, metres, about; and at its two ends.</summary>
            public float Height, EndHeight;
            /// <summary>How far out it is heaped, and how far the ground is trodden bare in patches: to the lens's side, and away from it.</summary>
            public float Heap, Near, Far;
            /// <summary>How bare the trodden ground is, 0 to 1.</summary>
            public float Bare;
        }

        public static readonly Shape TallWall = new Shape { Half = 0.26f, Height = 0.15f, EndHeight = 0.3f, Heap = 0.7f, Near = 1.7f, Far = 1.3f, Bare = 0.95f };
        /// <summary>A trench's parapet: only a little on the trench's own side, or it would hang over the cut.</summary>
        public static readonly Shape Parapet = new Shape { Half = 0.22f, Height = 0.1f, EndHeight = 0.2f, Heap = 0.5f, Near = 0.35f, Far = 1.3f, Bare = 0.95f };
        /// <summary>Under a belt of wire or stakes: hardly raised, trampled by the men who laid it.</summary>
        public static readonly Shape Belt = new Shape { Half = 0.5f, Height = 0.03f, EndHeight = 0.03f, Heap = 0.6f, Near = 0.8f, Far = 0.8f, Bare = 0.7f };

        /// <summary>The steps of its mesh, metres.</summary>
        private const float Along = 0.3f, Across = 0.2f;
        /// <summary>How far over the ground it lies where it is only trodden (the ground's own mesh is flat between points 0.4 m apart), and under it at its edge.</summary>
        private const float Over = 0.022f, Under = 0.05f;

        /// <summary>The earth along a line from (x0, z0) to (x1, z1), the simulation's; its vertices from `origin`.</summary>
        public static Mesh Make(Ground g, double x0, double z0, double x1, double z1, in Shape s, int seed, Vector3 origin)
        {
            float length = (float)System.Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
            if (length < 0.01f) return null;
            double ax = (x1 - x0) / length, az = (z1 - z0) / length;
            // Across the line, the lens's side first (sim +z; for a line running away from the lens, either).
            double cx = -az, cz = ax;
            if (cz < 0) { cx = -cx; cz = -cz; }
            float end = Mathf.Max(s.Far, s.Heap);
            float near = s.Half + s.Near, far = s.Half + s.Far;
            int cols = Mathf.CeilToInt((length + 2 * end) / Along), rows = Mathf.CeilToInt((near + far) / Across);
            var at = new Vector3[(cols + 1) * (rows + 1)];
            var col = new Color32[at.Length];
            var tris = new int[cols * rows * 6];
            for (int i = 0, t = 0; i <= cols; i++)
                for (int j = 0; j <= rows; j++)
                {
                    float u = -end + (length + 2 * end) * i / cols, v = -far + (near + far) * j / rows;
                    double x = x0 + ax * u + cx * v, z = z0 + az * u + cz * v;
                    // How far out from what stands there, and that as a part of how far it goes on this side.
                    float du = Mathf.Max(0, Mathf.Max(-u, u - length)), dv = Mathf.Max(0, Mathf.Abs(v) - s.Half);
                    float reach = v > 0 ? s.Near : s.Far;
                    float outward = Mathf.Sqrt(du * du / (end * end) + dv * dv / (reach * reach));
                    float metres = Mathf.Sqrt(du * du + dv * dv);
                    float coarse = Mathf.PerlinNoise((float)x * 0.55f + seed * 1.7f + 100, (float)z * 0.55f + 100);
                    float fine = Mathf.PerlinNoise((float)x * 2.1f + 57, (float)z * 2.1f + seed * 2.3f + 57);
                    // Heaped: highest at the foot, falling away as loose earth does, here more and there less.
                    float heap = Mathf.Clamp01(1 - metres / (Mathf.Min(s.Heap, Mathf.Max(reach, 0.01f)) * (0.55f + 0.9f * coarse)));
                    float ends = Mathf.Clamp01(1 - Mathf.Min(Mathf.Max(0, u), Mathf.Max(0, length - u)) / 0.9f);
                    float high = Mathf.Lerp(s.Height, s.EndHeight, ends) * (0.45f + 0.8f * coarse + 0.35f * (fine - 0.5f)) * heap * heap * (3 - 2 * heap);
                    // Trodden: bare at the foot, broken into patches further out, none at the edge.
                    float bare = Mathf.Clamp01((1 - outward) * 1.7f + (coarse - 0.5f) * 0.9f + (fine - 0.5f) * 0.6f - 0.25f)
                               * Mathf.Clamp01((1 - outward) * 3f) * s.Bare;
                    bare = Mathf.Max(bare, Mathf.Clamp01(heap * 1.6f) * s.Bare);

                    double here = g.HeightAt(x, z);
                    float steep = (float)System.Math.Max(System.Math.Abs(g.HeightAt(x + 0.2, z) - g.HeightAt(x - 0.2, z)),
                                                         System.Math.Abs(g.HeightAt(x, z + 0.2) - g.HeightAt(x, z - 0.2))) / 0.4f;
                    // (Not hung on a wall of earth, a trench's cut or a bank's face: under it there.)
                    float lie = Mathf.Lerp(-Under, Over, Mathf.Clamp01((1 - outward) * 5f)) - Mathf.Clamp01((steep - 0.7f) * 3f) * 0.25f;
                    int a = i * (rows + 1) + j;
                    at[a] = Coords.World(x, z, (float)here + lie + high) - origin;
                    var m = GroundView.Masks(g, x, z);
                    // Damp where it lies against the foot: darker, as the shade there is.
                    float damp = heap * heap * 0.5f;
                    col[a] = new Color32(m.r, (byte)Mathf.Max(m.g, bare * 255), (byte)Mathf.Max(m.b, damp * 255), 255);
                    if (i == cols || j == rows) continue;
                    int b = a + rows + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = a + 1; tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                }
            if (Vector3.Cross(at[rows + 1] - at[0], at[1] - at[0]).y < 0)
                for (int i = 0; i < tris.Length; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
            var mesh = new Mesh { name = "footing", vertices = at, colors32 = col, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The same, laid under an object in the ground's material. The mesh is the caller's to free.</summary>
        public static MeshRenderer Lay(Transform parent, Material ground, Ground g, double x0, double z0, double x1, double z1, in Shape s, int seed, out Mesh mesh)
        {
            mesh = null;
            if (ground == null) return null;
            double mx = (x0 + x1) * 0.5, mz = (z0 + z1) * 0.5;
            var origin = Coords.World(mx, mz, (float)g.HeightAt(mx, mz));
            mesh = Make(g, x0, z0, x1, z1, s, seed, origin);
            if (mesh == null) return null;
            var go = new GameObject(Name);
            go.transform.SetParent(parent, false);
            go.transform.position = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = ground;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        /// <summary>What such an object is called.</summary>
        public const string Name = "footing";
    }
}
