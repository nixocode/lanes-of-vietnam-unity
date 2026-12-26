using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The belts laid across the lanes, seen (Belts, PLAN §12.180): wire as two rows of coils, cut in the middle once it is
    /// open; stakes as sharpened bamboo in the grass. The enemy's stakes are not shown until a man has walked onto them.
    /// </summary>
    public sealed class BeltView : MonoBehaviour
    {
        private GameRoot _root;
        private SimState _of;
        private sealed class Seen { public readonly List<Renderer> Whole = new List<Renderer>(), Gap = new List<Renderer>(); public GameObject At; public int State = -1; }
        private readonly List<Seen> _belts = new List<Seen>();

        public void Attach(GameRoot root) => _root = root;

        public void Clear()
        {
            foreach (var s in _belts) if (s.At != null) Destroy(s.At);
            _belts.Clear();
            foreach (var m in _made) if (m != null) Destroy(m);
            _made.Clear();
            _of = null;
        }

        private void LateUpdate()
        {
            var st = _root != null && _root.Driver != null ? _root.Driver.State : null;
            if (st == null || _root.Ground == null) return;
            if (!ReferenceEquals(st, _of))
            {
                Clear();
                _of = st;
                foreach (var b in st.Belts) _belts.Add(Make(b));
            }
            // (Laid in the battle.)
            while (_belts.Count < st.Belts.Count) _belts.Add(Make(st.Belts[_belts.Count]));
            for (int i = 0; i < _belts.Count && i < st.Belts.Count; i++)
            {
                var b = st.Belts[i];
                bool hidden = b.Kind == WorkKind.Punji && b.Side != _root.PlayerSide && b.Worn == 0;
                int state = hidden ? 0 : b.Open ? 1 : 2;
                if (_belts[i].State == state) continue;
                _belts[i].State = state;
                foreach (var r in _belts[i].Whole) if (r != null) r.enabled = state > 0;
                foreach (var r in _belts[i].Gap) if (r != null) r.enabled = state == 2;
            }
        }

        private Seen Make(Belt b)
        {
            var seen = new Seen { At = new GameObject($"belt {b.Id}") };
            seen.At.transform.SetParent(transform, false);
            Model(b, seen.At, seen.Whole, seen.Gap, _made);
            return seen;
        }

        /// <summary>A belt's model under an object: what of it stands whole, what goes when it is opened, and the meshes made for it, whoever asks freeing them.</summary>
        public void Model(Belt b, GameObject at, List<Renderer> whole, List<Renderer> gap, List<Mesh> made, bool earth = true)
        {
            if (_root.CoverView == null || !_root.CoverView.Structures.Ready) return;
            // The ground under it trampled by the men who laid it, and the coils' feet in it.
            if (earth)
            {
                var r = Footing.Lay(at.transform, _root.CoverView.Earth, _root.Ground, b.X, b.Z - Tune.BeltHalf, b.X, b.Z + Tune.BeltHalf, Footing.Belt, b.Id, out var mesh);
                if (r != null) { whole.Add(r); made.Add(mesh); }
            }
            if (b.Kind == WorkKind.Wire) Wire(b, _root.CoverView.Structures, at.transform, whole, gap); else Stakes(b, at.transform, whole, gap, made);
        }

        /// <summary>Two rows, three short coils to a row; the middle one of each goes when the wire is cut.</summary>
        private void Wire(Belt b, StructureSet set, Transform at, List<Renderer> whole, List<Renderer> gap)
        {
            if (set.Of("wire_coil_short") == null) return;
            var g = _root.Ground;
            double each = 2 * Tune.BeltHalf / 3;
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 3; k++)
                {
                    double x = b.X + (row == 0 ? -0.4 : 0.4), z0 = b.Z - Tune.BeltHalf + k * each, z1 = z0 + each;
                    var p0 = Coords.World(x, z0, (float)g.HeightAt(x, z0));
                    var p1 = Coords.World(x, z1, (float)g.HeightAt(x, z1));
                    var mid = (p0 + p1) * 0.5f;
                    mid.y = Mathf.Min(mid.y, (float)g.HeightAt(x, (z0 + z1) * 0.5)) - 0.09f;
                    var along = p1 - p0;
                    float size = 0.86f + 0.05f * ((row * 3 + k + b.Id) % 3);
                    // (A coil is modelled 2.4 m long along x, and 7 cm of it past each end.)
                    set.Place(at, k == 1 ? gap : whole, "wire_coil_short", mid, 0f,
                        new Vector3(along.magnitude / 2.54f, size, size), Quaternion.FromToRotation(Vector3.right, along.normalized));
                }
        }

        /// <summary>
        /// Ragged rows of sharpened bamboo leaning toward the enemy, one mesh for those at the sides and one for the middle
        /// ones, which are down once they are trodden flat.
        /// </summary>
        private void Stakes(Belt b, Transform at, List<Renderer> whole, List<Renderer> gap, List<Mesh> made)
        {
            const int rows = 5, across = 16;
            float lean = -(float)Combat.Advance(_root.Driver.State, b.Side) * 20f;
            var sides = new MeshParts(); var middle = new MeshParts();
            for (int row = 0; row < rows; row++)
                for (int k = 0; k < across; k++)
                {
                    int n = row * across + k + b.Id * 7;
                    double x = b.X - Tune.BeltDeep + row * Tune.BeltDeep * 2 / (rows - 1) + (n * 37 % 11 - 5) * 0.025;
                    double z = b.Z - Tune.BeltHalf + (k + 0.3 + row % 2 * 0.4) * (2 * Tune.BeltHalf / across) + (n * 53 % 13 - 6) * 0.025;
                    var foot = Coords.World(x, z, (float)_root.Ground.HeightAt(x, z) - 0.06f);
                    var turn = Quaternion.Euler((n * 29 % 9 - 4) * 3f, 0, lean + (n * 17 % 7 - 3) * 3f) * Quaternion.Euler(0, n * 71 % 360, 0);
                    Stake(k >= 6 && k <= 9 ? middle : sides, foot, turn, 0.36f + 0.035f * (n * 13 % 6), 0.014f + 0.001f * (n % 5));
                }
            Add(sides, "stakes", at, whole, made);
            Add(middle, "stakes, middle", at, gap, made);
        }

        private sealed class MeshParts { public readonly List<Vector3> At = new List<Vector3>(); public readonly List<int> Tris = new List<int>(); }

        /// <summary>One stake: a thin six-sided cane cut slantwise to a point.</summary>
        private static void Stake(MeshParts to, Vector3 foot, Quaternion turn, float tall, float r)
        {
            const int sides = 6;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                var p0 = new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r); var p1 = new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                // (Cut across at a slant: high on one side, a hand lower on the other.)
                var t0 = p0 + Vector3.up * (tall - (1 - Mathf.Cos(a0)) * 0.05f); var t1 = p1 + Vector3.up * (tall - (1 - Mathf.Cos(a1)) * 0.05f);
                int n = to.At.Count;
                foreach (var p in new[] { p0, t0, t1, p1 }) to.At.Add(foot + turn * p);
                to.Tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                n = to.At.Count;
                foreach (var p in new[] { new Vector3(0, tall - 0.05f, 0), t1, t0 }) to.At.Add(foot + turn * p);
                to.Tris.AddRange(new[] { n, n + 1, n + 2 });
            }
        }

        private Material _cane;
        private void Add(MeshParts parts, string name, Transform at, List<Renderer> list, List<Mesh> made)
        {
            if (_cane == null) _cane = new Material(_root.CoverView.TimberMaterial) { name = "Cane", color = new Color(0.52f, 0.45f, 0.27f) };
            var mesh = new Mesh { name = name };
            mesh.SetVertices(parts.At); mesh.SetTriangles(parts.Tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            made.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(at, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _cane;
            list.Add(r);
        }

        /// <summary>The meshes made for the belts there are: not freed with their objects.</summary>
        private readonly List<Mesh> _made = new List<Mesh>();
        private void OnDestroy()
        {
            foreach (var m in _made) if (m != null) Destroy(m);
            if (_cane != null) Destroy(_cane);
        }
    }
}
