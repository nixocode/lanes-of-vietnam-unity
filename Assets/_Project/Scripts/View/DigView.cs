using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// A work dug in a battle, seen (Digging, PLAN §12.180): the ground goes down as the squad digs, a step at a time, its
    /// grass gone from the first; and when it is done its parapet, or a roof, is there. The ground everything stands on is
    /// the one that is dug (Ground.Reshape), so the men go down with it.
    /// </summary>
    public sealed class DigView : MonoBehaviour
    {
        /// <summary>How many steps a trench goes down in: each a few hundred vertices and a chunk of ground to the card.</summary>
        public const int Steps = 12;
        /// <summary>How far past a work's ends, and either side of its middle, the ground is drawn again (metres): its spoil, and a hole's lip.</summary>
        private const double Past = 3.2, Side_ = 3.6;
        /// <summary>LOV/Foliage's (its array is this long): the stretches no plant stands in.</summary>
        private const int DugMost = 12;

        private GameRoot _root;
        private SimState _of;
        private int _events;
        private readonly Dictionary<DigWork, int> _shown = new Dictionary<DigWork, int>();
        private readonly Vector4[] _bare = new Vector4[DugMost];
        private int _bares;
        private static readonly int DugId = Shader.PropertyToID("_LOV_Dug"), DugCountId = Shader.PropertyToID("_LOV_DugCount");

        /// <summary>Sandbags, a bunker or a belt going up: the object it is under, and how far it was drawn.</summary>
        private sealed class Rising { public GameObject At; public int Step = -1; public readonly List<Renderer> Parts = new List<Renderer>(); public readonly List<Mesh> Made = new List<Mesh>(); }
        private readonly Dictionary<DigWork, Rising> _rising = new Dictionary<DigWork, Rising>();
        private readonly List<DigWork> _done = new List<DigWork>();
        private const int Courses = 6;

        /// <summary>Was the world's ground dug in the match being shown? (A new match needs it as it was: GameRoot.NewMatch.)</summary>
        public bool Changed { get; private set; }

        public void Attach(GameRoot root) => _root = root;

        /// <summary>The world built afresh: nothing dug in it, every plant standing.</summary>
        public void Clear()
        {
            _of = null; _events = 0; _bares = 0; Changed = false;
            _shown.Clear(); Fell(true);
            Shader.SetGlobalFloat(DugCountId, 0);
        }

        private void OnDestroy() => Shader.SetGlobalFloat(DugCountId, 0);

        private void LateUpdate()
        {
            var st = _root != null && _root.Driver != null ? _root.Driver.State : null;
            if (st == null || !st.Works || _root.Ground == null) return;
            if (!ReferenceEquals(st, _of)) { _of = st; _events = 0; _shown.Clear(); Fell(true); }
            if (_events > st.Events.Count) _events = 0;
            for (int i = 0; i < st.Digs.Count; i++)
            {
                var d = st.Digs[i];
                if (d.Done <= 0) continue;
                if (d.Kind != WorkKind.Trench) { Raise(d); continue; }
                int step = d.Done * Steps / Digging.Whole(d.Kind);
                if (_shown.TryGetValue(d, out int was) && was == step) continue;
                if (!_shown.ContainsKey(d)) Bare(d.X, d.Z, d.Length);
                _shown[d] = step;
                Redraw(st, d.X, d.Z, d.Length);
            }
            Fell(false);
            for (; _events < st.Events.Count; _events++)
            {
                var e = st.Events[_events];
                // (What was built before the match the world was built with.)
                if (e.Kind != EventKind.WorkBuilt || e.Tick <= 0 || e.Id < 0 || e.Id >= st.Cover.Count) continue;
                var c = st.Cover[e.Id];
                if (c.Kind == CoverKind.Trench) Redraw(st, c.X, c.Z, c.Length);
                _root.CoverView.Rebuild(c, _root.Ground);
                Changed = true;
            }
        }

        /// <summary>What stands on the ground goes up a course at a time; a belt, a length at a time.</summary>
        private void Raise(DigWork d)
        {
            // (The enemy's stakes are not seen going in.)
            if (d.Kind == WorkKind.Punji && d.Side != _root.PlayerSide) return;
            int step = Mathf.Clamp(d.Done * Courses / Digging.Whole(d.Kind) + 1, 1, Courses);
            if (!_rising.TryGetValue(d, out var r))
            {
                _rising[d] = r = new Rising { At = new GameObject($"going up: {d.Kind}") };
                r.At.transform.SetParent(transform, false);
                if (Belts.Is(d.Kind))
                    _root.Belts.Model(new Belt { Id = _root.Driver.State.Belts.Count, Kind = d.Kind, Side = d.Side, Lane = d.Lane, X = d.X, Z = d.Z }, r.At, r.Parts, r.Parts, r.Made);
                else { Bare(d.X, d.Z, d.Length); Changed = true; }
            }
            if (r.Step == step) return;
            r.Step = step;
            if (Belts.Is(d.Kind)) { for (int i = 0; i < r.Parts.Count; i++) if (r.Parts[i] != null) r.Parts[i].enabled = i * Courses < step * r.Parts.Count; }
            else if (Towers.Is(d.Kind))
            {
                foreach (var p in r.Parts) if (p != null) Destroy(p.gameObject);
                r.Parts.Clear();
                TowersView.Model(_root, d.X, d.Z, r.At, r.Parts, step / (float)(Courses + 1));
            }
            else BuildMode.Model(_root, new BuildSite { Kind = d.Kind, Lane = d.Lane, Cover = d.Cover, X = d.X, Z = d.Z, Length = d.Length },
                                 d.Cover >= 0 ? d.Cover : _root.Driver.State.Cover.Count, r.At, step / (float)Courses, earth: true);
        }

        /// <summary>What was going up and is finished (or all of it) is taken away: the thing itself is there now.</summary>
        private void Fell(bool all)
        {
            if (_rising.Count == 0) return;
            _done.Clear();
            foreach (var d in _rising.Keys) if (all || !_of.Digs.Contains(d)) _done.Add(d);
            foreach (var d in _done)
            {
                Destroy(_rising[d].At);
                foreach (var m in _rising[d].Made) Destroy(m);
                _rising.Remove(d);
            }
        }

        private void Redraw(SimState st, double x, double z, double length)
        {
            _root.WorldMap.Reshape(_root.Ground, st.Cover, st.Digs);
            _root.GroundView.Redig(_root.Ground, x - length * 0.5 - Past, x + length * 0.5 + Past, z - Side_, z + Side_);
            Changed = true;
        }

        /// <summary>No plant between a work's ends (in the world's x and z, as the shader has them).</summary>
        private void Bare(double x, double z, double length)
        {
            _bare[_bares % DugMost] = new Vector4((float)(x - length * 0.5 - 0.3), (float)(x + length * 0.5 + 0.3), Coords.WorldZ(z + 1.3), Coords.WorldZ(z - 1.5));
            _bares++;
            Shader.SetGlobalVectorArray(DugId, _bare);
            Shader.SetGlobalFloat(DugCountId, Mathf.Min(_bares, DugMost));
        }
    }
}
