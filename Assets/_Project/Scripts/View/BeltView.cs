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
            if (_root.CoverView == null || !_root.CoverView.Structures.Ready) return seen;
            var set = _root.CoverView.Structures;
            if (b.Kind == WorkKind.Wire) Wire(b, set, seen); else Stakes(b, set, seen);
            return seen;
        }

        /// <summary>Two rows, three short coils to a row; the middle one of each goes when the wire is cut.</summary>
        private void Wire(Belt b, StructureSet set, Seen seen)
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
                    mid.y = Mathf.Min(mid.y, (float)g.HeightAt(x, (z0 + z1) * 0.5)) - 0.04f;
                    var along = p1 - p0;
                    float size = 0.86f + 0.05f * ((row * 3 + k + b.Id) % 3);
                    // (A coil is modelled 2.4 m long along x, and 7 cm of it past each end.)
                    set.Place(seen.At.transform, k == 1 ? seen.Gap : seen.Whole, "wire_coil_short", mid, 0f,
                        new Vector3(along.magnitude / 2.54f, size, size), Quaternion.FromToRotation(Vector3.right, along.normalized));
                }
        }

        /// <summary>Four ragged rows of stakes leaning toward the enemy; the middle ones are down once they are trodden flat.</summary>
        private void Stakes(Belt b, StructureSet set, Seen seen)
        {
            var post = set.Of("bunker_post");
            if (post == null) return;
            var g = _root.Ground;
            var size = post.bounds.size;
            float lean = (float)Combat.Advance(_root.Driver.State, b.Side) * 24f;
            for (int row = 0; row < 4; row++)
                for (int k = 0; k < 9; k++)
                {
                    int n = row * 9 + k + b.Id * 7;
                    double x = b.X - Tune.BeltDeep + row * Tune.BeltDeep * 2 / 3 + (n * 37 % 11 - 5) * 0.03;
                    double z = b.Z - Tune.BeltHalf + (k + 0.5 + (row % 2) * 0.4) * (2 * Tune.BeltHalf / 9.5) + (n * 53 % 13 - 6) * 0.03;
                    float tall = 0.42f + 0.03f * (n % 5);
                    var s = new Vector3(0.035f / Mathf.Max(0.01f, size.x), tall / Mathf.Max(0.01f, size.y), 0.035f / Mathf.Max(0.01f, size.z));
                    var tilt = Quaternion.Euler((n * 29 % 9 - 4) * 2f, 0, -lean);
                    var foot = Coords.World(x, z, (float)g.HeightAt(x, z) - 0.06f);
                    // (Its foot in the ground, whatever its mesh's own middle.)
                    set.Place(seen.At.transform, k >= 3 && k <= 5 ? seen.Gap : seen.Whole, "bunker_post", foot - tilt * new Vector3(0, post.bounds.min.y * s.y, 0), 0f, s, tilt);
                }
        }
    }
}
