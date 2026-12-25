using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The watchtowers put up in a battle (Sim.Towers, PLAN §12.182): the firebase tower's own members, less its cabin and its
    /// roof, drawn to the height the simulation has its men stand at, with bags round three sides of the deck. One brought
    /// down goes over as that tower does (TowerView.Fall, the same fall its dust and its sound are worked out from), whole.
    /// </summary>
    public sealed class TowersView : MonoBehaviour
    {
        /// <summary>How wide it is against the firebase's.</summary>
        public const float Wide = 0.85f;
        private static readonly string[] Members = { "tower_legs", "tower_braces", "tower_deck", "tower_ladder" };

        private GameRoot _root;
        private SimState _of;
        private Ground _ground;
        private int _events;
        private sealed class Seen { public Post Post; public GameObject At; public bool Down; public TowerView.Fall Fall; public int Tick; }
        private readonly List<Seen> _towers = new List<Seen>();

        public void Attach(GameRoot root) => _root = root;

        /// <summary>The middle of its foot, on the ground.</summary>
        public static Vector3 Foot(GameRoot root, double x, double z)
        {
            double mz = z - StructureSet.TowerBehind * Wide;
            return Coords.World(x, mz, (float)root.Ground.HeightAt(x, mz));
        }

        /// <summary>The foot of the tower an event is about (its post's id), whoever built it; false if there is none drawn.</summary>
        public static bool FootOf(GameRoot root, SimEvent e, out Vector3 foot)
        {
            foot = default;
            var posts = root.Driver.State.Posts;
            if (e.Id >= 0 && e.Id < posts.Count && posts[e.Id].Built) { foot = Foot(root, posts[e.Id].X, posts[e.Id].Z); return true; }
            if (root.Dressing == null || root.Dressing.Tower == null) return false;
            foot = root.Dressing.TowerFoot;
            return true;
        }

        /// <summary>The fall an event has a tower make, whoever built it.</summary>
        public static TowerView.Fall FallOf(GameRoot root, SimEvent e)
        {
            var posts = root.Driver.State.Posts;
            if (e.Id >= 0 && e.Id < posts.Count && posts[e.Id].Built)
                return new TowerView.Fall(e, Foot(root, posts[e.Id].X, posts[e.Id].Z), root.Ground, root.Dressing != null ? root.Dressing.Parked : null, false, (float)posts[e.Id].Height);
            return new TowerView.Fall(e, root.Dressing, root.Ground);
        }

        /// <summary>
        /// Its model under an object that stands at the world's origin, up to a part of the work: its legs, its bracing, its
        /// deck, its ladder and last the bags, in the order they go up. Also what the build preview shows.
        /// </summary>
        public static void Model(GameRoot root, double x, double z, GameObject at, List<Renderer> parts, float part = 1f)
        {
            var set = root.CoverView.Structures;
            if (!set.Ready) return;
            var foot = Foot(root, x, z);
            float deck = set.TowerDeck > 0 ? set.TowerDeck : WorldDressing.TowerDeck, tall = (float)Tune.TowerHeight;
            for (int k = 0; k < Members.Length; k++)
                if (k == 0 || part * (Members.Length + 1) >= k + 1)
                    set.Place(at.transform, parts, (set.TowerPrefix ?? "") + Members[k], foot, 0f, new Vector3(Wide, tall / deck, Wide));
            if (part < 0.999f || !root.CoverView.Bags.Ready) return;
            double mz = z - StructureSet.TowerBehind * Wide, w = 1.5 * Wide;
            float level = foot.y + tall;
            root.CoverView.Bags.Wall(at.transform, parts, root.Ground, x - w, mz - w, x + w, mz - w, 0.5f, true, 2101, level: level);
            root.CoverView.Bags.Wall(at.transform, parts, root.Ground, x - w, mz - w + 0.2, x - w, mz + w, 0.5f, true, 2102, level: level);
            root.CoverView.Bags.Wall(at.transform, parts, root.Ground, x + w, mz - w + 0.2, x + w, mz + w, 0.5f, true, 2103, level: level);
        }

        /// <summary>Something the world has standing where a tower would (a parked truck): why it cannot go there, or null.</summary>
        public static string InTheWay(GameRoot root, double x, double z)
        {
            if (root.Dressing == null) return null;
            var foot = Foot(root, x, z);
            foreach (var v in root.Dressing.Parked)
            {
                var d = foot - v.at;
                if (Mathf.Abs(Vector3.Dot(d, v.along)) < v.length * 0.5f + 1.6f && Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, v.along))) < v.width * 0.5f + 1.6f) return "a truck is in the way";
            }
            return null;
        }

        public void Clear()
        {
            foreach (var t in _towers) if (t.At != null) Destroy(t.At);
            _towers.Clear(); _events = 0; _of = null;
        }

        private void LateUpdate()
        {
            if (_root == null || _root.Driver == null || _root.Ground == null) return;
            var st = _root.Driver.State;
            if (!ReferenceEquals(st, _of) || !ReferenceEquals(_ground, _root.Ground) || _events > st.Events.Count) { Clear(); _of = st; _ground = _root.Ground; }
            for (int i = 0; i < st.Posts.Count; i++)
            {
                var p = st.Posts[i];
                if (!p.Built || _towers.Exists(t => t.Post == p)) continue;
                var seen = new Seen { Post = p, At = new GameObject($"built tower {p.Id}") };
                seen.At.transform.SetParent(transform, false);
                Model(_root, p.X, p.Z, seen.At, new List<Renderer>());
                _towers.Add(seen);
            }
            if (_towers.Count == 0) { _events = st.Events.Count; return; }
            for (; _events < st.Events.Count; _events++)
            {
                var e = st.Events[_events];
                if (e.Kind != EventKind.Collapsed) continue;
                foreach (var t in _towers) if (t.Post.Id == e.Id) { t.Down = true; t.Tick = e.Tick; t.Fall = FallOf(_root, e); }
            }
            float now = (float)((st.Tick - 1 + _root.Driver.Alpha) * Tune.Dt);
            foreach (var t in _towers)
            {
                if (!t.Down) continue;
                float angle = t.Fall.Angle(Mathf.Max(0f, now - (float)(t.Tick * Tune.Dt)), out _);
                var turn = t.Fall.Turn(angle);
                t.At.transform.SetPositionAndRotation(t.Fall.Place(turn, angle), turn);
            }
        }
    }
}
