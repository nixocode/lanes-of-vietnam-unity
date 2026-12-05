using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The carriers (MatchOptions.Armour, PLAN §12.102): each M113 the simulation has, drawn where it is, on its tracks on
    /// the ground under it and tipped to the slope there, its nose toward the enemy's end; its .50 turned toward what its
    /// gunner last fired at, or ahead; stopped where it was stopped; and burnt out, blackened, where it burned. Its gunner
    /// is the army's (ArmyView), drawn standing in its hatch from what this says of where the hatch is.
    ///
    /// The meshes are tools/blender/armour_mesh.py's (StructureSet: m113_hull, m113_gun, on the Armour atlas); without
    /// them a carrier is two boxes. Its smoke and its fire are CombatView's (Carriers), from what this says of it.
    /// It reads the simulation and decides nothing in the match.
    /// </summary>
    public sealed class ArmourView : MonoBehaviour
    {
        /// <summary>Not drawn at all (the frame-time probe's off=armour).</summary>
        public bool Off;

        /// <summary>
        /// The gun's ring on the hull, in the hull's own space (armour_mesh.py's RING, Blender's (x, y, z) as the game
        /// has them: (-x, z, -y)); where its gunner stands, in the gun's own space, which turns with it: behind the pintle
        /// in his hatch, which turns with it (the barrel is the gun's -x); and how far below the roof he has his feet, so that his chest and head
        /// are out of the hatch (seen in a capture: standing on the ring itself, the pintle, receiver and shield hid him).
        /// </summary>
        public static readonly Vector3 Ring = new Vector3(-0.05f, 1.85f, 0.42f);
        public static readonly Vector3 Grips = new Vector3(0.72f, 0f, 0f);
        /// <summary>The middle of each spade grip in the gun's own space (armour_mesh.py: the grips at x -0.36 to -0.40, y ±0.07,
        /// 0.55 to 0.62 up; the gun's right is the game's +z).</summary>
        public static readonly Vector3 SpadeL = new Vector3(0.38f, 0.585f, -0.07f), SpadeR = new Vector3(0.38f, 0.585f, 0.07f);
        public const float HatchSink = 0.78f;
        /// <summary>How fast the gun is traversed onto what its gunner fires at, degrees a second; how long it stays there after.</summary>
        public const float Traverse = 140f, HoldsOn = 3f;
        /// <summary>The hull's half length and half width, metres (the script's measurements), for laying it on the ground.</summary>
        public const float HalfLength = 2.43f, HalfWidth = 1.35f;

        private sealed class Carrier
        {
            public Transform Body, Gun;
            public Renderer[] Renderers;
            public double PrevX, CurX;
            public int SeenTick = -1;
            public float GunYaw;
            public int Target = -1, FiredTick = -100000;
            public float DisabledAt = -1f, BurntAt = -1f;
            public bool Tinted;
        }

        private GameRoot _root;
        private readonly List<Carrier> _carriers = new List<Carrier>();
        private SimState _of;
        private int _cursor;
        private MaterialPropertyBlock _burnt;
        private Material _boxes;
        private int _synced = -1;

        /// <summary>The carriers drawn (for the tests).</summary>
        public int Count => _carriers.Count;

        /// <summary>Carrier id's hull, if it is drawn (for CombatView's smoke and fire).</summary>
        public Transform Body(int id) => id >= 0 && id < _carriers.Count ? _carriers[id].Body : null;

        /// <summary>Seconds of the match at which carrier id was stopped, and at which it burned (negative: not yet).</summary>
        public float DisabledAt(int id) => id >= 0 && id < _carriers.Count ? _carriers[id].DisabledAt : -1f;
        public float BurntAt(int id) => id >= 0 && id < _carriers.Count ? _carriers[id].BurntAt : -1f;

        /// <summary>
        /// Is this man a carrier's gunner, standing in its hatch? Where his feet are, then, and the way he faces (the
        /// army's yaw: 0 is +z, 90 is +x), which is his gun's.
        /// </summary>
        public bool Hatch(SimState st, int man, out Vector3 at, out float yaw) => Hatch(st, man, out at, out yaw, out _, out _);

        /// <summary>The same, and where his hands go: the .50's two spade grips.</summary>
        public bool Hatch(SimState st, int man, out Vector3 at, out float yaw, out Vector3 gripL, out Vector3 gripR)
        {
            at = default; yaw = 0f; gripL = gripR = default;
            Sync();
            if (Off || st == null || !st.Armour || !ReferenceEquals(st, _of)) return false;
            for (int i = 0; i < st.Vehicles.Count && i < _carriers.Count; i++)
            {
                var v = st.Vehicles[i];
                if (v.Gunner != man || v.Destroyed) continue;
                var c = _carriers[i];
                if (c.Body == null) return false;
                at = (c.Gun != null ? c.Gun.TransformPoint(Grips) : c.Body.TransformPoint(Ring)) + c.Body.up * -HatchSink;
                var ahead = (c.Gun != null ? c.Gun : c.Body).TransformDirection(Vector3.left);
                yaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
                var hold = c.Gun != null ? c.Gun : c.Body;
                gripL = hold.TransformPoint(c.Gun != null ? SpadeL : Ring + SpadeL);
                gripR = hold.TransformPoint(c.Gun != null ? SpadeR : Ring + SpadeR);
                return true;
            }
            return false;
        }

        /// <summary>The .50's muzzle, if this man is in a carrier's hatch: his rounds leave the carrier's gun.</summary>
        public bool Muzzle(SimState st, int man, out Vector3 p)
        {
            p = default;
            Sync();
            if (Off || st == null || !st.Armour || !ReferenceEquals(st, _of)) return false;
            for (int i = 0; i < st.Vehicles.Count && i < _carriers.Count; i++)
            {
                var v = st.Vehicles[i];
                if (v.Gunner != man || v.Destroyed || _carriers[i].Gun == null) continue;
                p = _carriers[i].Gun.TransformPoint(GunMuzzle);
                return true;
            }
            return false;
        }

        /// <summary>The muzzle in the gun's own space (armour_mesh.py: the barrel to 1.33 m along it, 0.57 m up).</summary>
        public static readonly Vector3 GunMuzzle = new Vector3(-1.33f, 0.57f, 0f);

        private void LateUpdate() => Sync();

        /// <summary>
        /// The carriers put where they are this frame, once a frame: by whichever comes first, the army asking where a
        /// hatch is (it draws its men in GameRoot's Update) or this LateUpdate. (Placed in LateUpdate alone, a gunner's
        /// first frame came before his carrier's: he was settled on his knee, as the simulation has him, and a capture,
        /// which stops the clock, kept him there, under the roof.)
        /// </summary>
        private void Sync()
        {
            if (_synced == Time.frameCount) return;
            _synced = Time.frameCount;
            _root ??= GameRoot.Instance;
            var d = _root != null ? _root.Driver : null;
            if (d == null) return;
            var st = d.State;
            if (!ReferenceEquals(st, _of)) Clear(st);
            Read(st);
            if (Off || !st.Armour) { foreach (var c in _carriers) if (c.Body != null) c.Body.gameObject.SetActive(false); return; }
            var g = _root.Ground;
            float dt = Time.deltaTime;
            for (int i = 0; i < st.Vehicles.Count; i++)
            {
                var v = st.Vehicles[i];
                while (_carriers.Count <= i) _carriers.Add(new Carrier());
                var c = _carriers[i];
                if (c.Body == null && !Build(c, i)) continue;
                c.Body.gameObject.SetActive(true);
                // Between the last two ticks, as the men are.
                if (c.SeenTick != st.Tick)
                {
                    c.PrevX = c.SeenTick < 0 ? v.X : c.CurX;
                    c.CurX = v.X;
                    c.SeenTick = st.Tick;
                }
                double x = c.PrevX + (c.CurX - c.PrevX) * d.Alpha;
                double z = v.Z;
                // Its nose toward the enemy's end (the mesh's front is the world's -x).
                float yaw = Combat.Advance(st, v.Side) > 0 ? 180f : 0f;
                var turn = Quaternion.Euler(0f, yaw, 0f);
                // On the ground under its two ends and its two sides, tipped to it.
                Vector3 along = turn * Vector3.left * HalfLength, across = turn * Vector3.forward * HalfWidth;
                float H(Vector3 off) => g != null ? (float)g.HeightAt(x + off.x, z - off.z) : 0f;
                float front = H(along), back = H(-along), left = H(across), right = H(-across);
                var up = Vector3.Cross(across * 2f + Vector3.up * (left - right), along * 2f + Vector3.up * (front - back)).normalized;
                if (up.y < 0f) up = -up;
                var mid = Coords.World(x, z, (front + back + left + right) * 0.25f);
                c.Body.SetPositionAndRotation(mid, Quaternion.FromToRotation(Vector3.up, up) * turn);
                // Its gun: onto what its gunner fired at last, for a while; else ahead. Burnt, it stays as it was.
                if (!v.Destroyed && c.Gun != null)
                {
                    float want = 0f;
                    if (c.Target >= 0 && c.Target < st.Men.Count && (st.Tick - c.FiredTick) * Tune.Dt < HoldsOn)
                    {
                        var t = st.Men[c.Target];
                        var to = Coords.World(t.X, t.Z, 0f) - c.Body.position;
                        to = Quaternion.Inverse(c.Body.rotation) * to;
                        // (The barrel is the mesh's -x: the angle from there to the target, about the hull's up.)
                        want = Mathf.Atan2(to.z, -to.x) * Mathf.Rad2Deg;
                    }
                    c.GunYaw = Mathf.MoveTowardsAngle(c.GunYaw, want, Traverse * dt);
                    c.Gun.localRotation = Quaternion.Euler(0f, c.GunYaw, 0f);
                }
                Tint(c, v.Destroyed);
            }
            for (int i = st.Vehicles.Count; i < _carriers.Count; i++) if (_carriers[i].Body != null) _carriers[i].Body.gameObject.SetActive(false);
        }

        /// <summary>A new match: the last one's carriers are taken away.</summary>
        private void Clear(SimState st)
        {
            foreach (var c in _carriers) if (c.Body != null) Destroy(c.Body.gameObject);
            _carriers.Clear();
            _of = st;
            _cursor = 0;
        }

        /// <summary>What the log says of the carriers since it was last read: what the gun fired at, when one stopped and burned.</summary>
        private void Read(SimState st)
        {
            if (_cursor > st.Events.Count) _cursor = 0;
            for (; _cursor < st.Events.Count; _cursor++)
            {
                var e = st.Events[_cursor];
                switch (e.Kind)
                {
                    case EventKind.Fire:
                        if (!st.Armour || e.Target == null) break;
                        for (int i = 0; i < st.Vehicles.Count; i++)
                            if (st.Vehicles[i].Gunner == e.Id) { var c = Get(i); c.Target = e.Target.Value; c.FiredTick = e.Tick; }
                        break;
                    case EventKind.VehicleDisabled: Get(e.Id).DisabledAt = (float)(e.Tick * Tune.Dt); break;
                    case EventKind.VehicleDestroyed: Get(e.Id).BurntAt = (float)(e.Tick * Tune.Dt); break;
                }
            }
        }

        private Carrier Get(int id)
        {
            while (_carriers.Count <= id) _carriers.Add(new Carrier());
            return _carriers[id];
        }

        private bool Build(Carrier c, int id)
        {
            var set = _root.CoverView != null ? _root.CoverView.Structures : default;
            var body = new GameObject($"m113 {id}").transform;
            body.SetParent(transform, false);
            Mesh hull = set.Armour != null ? set.Of("m113_hull") : null, gun = set.Armour != null ? set.Of("m113_gun") : null;
            if (hull != null && gun != null)
            {
                Part(body, "hull", hull, set.Armour, Vector3.zero, Vector3.one);
                c.Gun = Part(body, "gun", gun, set.Armour, Ring, Vector3.one).transform;
            }
            else
            {
                // (No meshes: two boxes in the carrier's measure, the gun's on its ring.)
                _boxes ??= new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.22f, 0.25f, 0.17f) };
                Part(body, "hull", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), _boxes, new Vector3(0f, 1.15f, 0f), new Vector3(4.86f, 1.4f, 2.69f));
                c.Gun = new GameObject("gun").transform;
                c.Gun.SetParent(body, false);
                c.Gun.localPosition = Ring;
                Part(c.Gun, "barrel", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), _boxes, new Vector3(-0.7f, 0.57f, 0f), new Vector3(1.3f, 0.06f, 0.06f));
            }
            c.Body = body;
            c.Renderers = body.GetComponentsInChildren<Renderer>(true);
            return true;
        }

        private static Renderer Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        /// <summary>Burnt out: blackened, as the helicopter wrecks are.</summary>
        private void Tint(Carrier c, bool burnt)
        {
            if (burnt == c.Tinted || c.Renderers == null) return;
            c.Tinted = burnt;
            _burnt ??= new MaterialPropertyBlock();
            _burnt.SetColor("_BaseColor", new Color(0.2f, 0.19f, 0.18f));
            foreach (var r in c.Renderers) r.SetPropertyBlock(burnt ? _burnt : null);
        }
    }
}
