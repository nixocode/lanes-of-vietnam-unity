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

        /// <summary>Was the world's ground dug in the match being shown? (A new match needs it as it was: GameRoot.NewMatch.)</summary>
        public bool Changed { get; private set; }

        public void Attach(GameRoot root) => _root = root;

        /// <summary>The world built afresh: nothing dug in it, every plant standing.</summary>
        public void Clear()
        {
            _of = null; _events = 0; _bares = 0; Changed = false;
            _shown.Clear();
            Shader.SetGlobalFloat(DugCountId, 0);
        }

        private void OnDestroy() => Shader.SetGlobalFloat(DugCountId, 0);

        private void LateUpdate()
        {
            var st = _root != null && _root.Driver != null ? _root.Driver.State : null;
            if (st == null || !st.Works || _root.Ground == null) return;
            if (!ReferenceEquals(st, _of)) { _of = st; _events = 0; _shown.Clear(); }
            if (_events > st.Events.Count) _events = 0;
            for (int i = 0; i < st.Digs.Count; i++)
            {
                var d = st.Digs[i];
                if (d.Kind != WorkKind.Trench || d.Done <= 0) continue;
                int step = d.Done * Steps / Digging.Whole;
                if (_shown.TryGetValue(d, out int was) && was == step) continue;
                if (!_shown.ContainsKey(d)) Bare(d.X, d.Z, d.Length);
                _shown[d] = step;
                Redraw(st, d.X, d.Z, d.Length);
            }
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
