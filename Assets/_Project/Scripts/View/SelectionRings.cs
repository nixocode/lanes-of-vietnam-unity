using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// Rings on the selected squad's men, at chest height and facing the lens.
    ///
    /// The colour carries PLAN §5.1's distinction between the squad's state
    /// and the click history: amber when the player has given the order it is
    /// following, pale when the plan decided it. A squad the plan sent to
    /// ground and one the player ordered there look different.
    /// </summary>
    public sealed class SelectionRings : MonoBehaviour
    {
        public Commander Commander;
        public Material RingMaterial;

        public static readonly Color PlayerOrdered = new Color(1.0f, 0.74f, 0.26f, 0.95f);
        public static readonly Color PlanDecided = new Color(0.92f, 0.94f, 0.86f, 0.75f);

        /// <summary>Ring diameter at the man's distance, in metres: readable, not a hula hoop.</summary>
        public float Diameter = 1.05f;
        /// <summary>Over a man's shoulder: the ring on the ground at his feet, this wide, this far up, and none nearer the lens than this (m).</summary>
        public float GroundDiameter = 0.9f, GroundLift = 0.12f, NearestOnGround = 3f;

        private readonly List<Transform> _rings = new List<Transform>();
        private readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();
        private MaterialPropertyBlock _mpb;
        private Mesh _quad;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>How many rings were drawn last frame. UIAudit reads it.</summary>
        public int Shown { get; private set; }
        public Color ShownColor { get; private set; }

        // --- Where the squad was sent (the audit's item 8) ------------------------------------------------------
        /// <summary>The mark where the selected squad means to be: this wide on the ground (m), and the lean it is never seen flatter than, so a camera near the ground does not see it edge on (PLAN §5.1's lesson).</summary>
        public float GoalDiameter = 2.4f, GoalLeanAtLeast = 0.3f;
        /// <summary>It fades out as the squad's anchor comes within this of it (m), and is gone within the second.</summary>
        public float GoalArrive = 3f, GoalGone = 1.2f;
        /// <summary>When the place changes, a ring goes out from it this many times its width, over this long (s).</summary>
        public float PingGrow = 1.8f, PingTime = 0.7f;
        /// <summary>Whether the mark was drawn last frame, and where (world). UIAudit can read them.</summary>
        public bool GoalShown { get; private set; }
        public Vector3 GoalAt { get; private set; }
        private Transform _goal, _ping;
        private MeshRenderer _goalR, _pingR;
        private MaterialPropertyBlock _goalMpb;
        private int _goalSquad = -1;
        private double _goalX = double.NaN, _goalZ = double.NaN;
        private float _pingAt = -10f;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _goalMpb = new MaterialPropertyBlock();
            // (Not CreatePrimitive: it adds a MeshCollider, and the build has no physics, so it logged an error on every load.)
            _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        }

        private void LateUpdate()
        {
            Shown = 0;
            var root = Commander.Root;
            int squad = Commander.Selected;
            if (squad >= 0 && root.Driver != null && squad < root.Driver.State.Squads.Count)
            {
                var st = root.Driver.State;
                var sq = st.Squads[squad];
                var color = sq.PlayerOrder.HasValue ? PlayerOrdered : PlanDecided;
                ShownColor = color;
                _mpb.SetColor(ColorId, color);
                var camRot = root.CameraRig.Camera.transform.rotation;
                var camPos = root.CameraRig.Camera.transform.position;
                // Over a man's shoulder a ring at the chest, facing the lens, is a hoop round the man in front of it, a
                // metre and more across the picture (PLAN §12.109). There it lies on the ground at each man's feet, a
                // little smaller, as a mark painted on the ground would; none on the man the camera is over (the HUD
                // names his squad), and none on a man so near the lens that it would fill the picture.
                bool ground = root.CameraRig.Soldier.On;
                int eye = ground ? root.CameraRig.Soldier.Man : -1;
                var flat = Quaternion.Euler(90f, 0f, 0f);
                // The squad's living men, in the simulation's own order (by id).
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    if (m.Squad != squad || !m.Alive) continue;
                    Vector3 at = Commander.ChestOf(m.Id);
                    if (ground)
                    {
                        if (m.Id == eye) continue;
                        var (gx, gz) = root.ArmyView.Where(root.Driver, m.Id);
                        at = Coords.World(gx, gz, (float)root.Ground.HeightAt(gx, gz) + (float)m.High + GroundLift);
                        if ((at - camPos).sqrMagnitude < NearestOnGround * NearestOnGround) continue;
                    }
                    int k = Shown++;
                    var t = Ring(k);
                    t.SetPositionAndRotation(at, ground ? flat : camRot);
                    t.localScale = Vector3.one * (ground ? GroundDiameter : Diameter);
                    _renderers[k].SetPropertyBlock(_mpb);
                    if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                }
            }
            for (int i = Shown; i < _rings.Count; i++) if (_rings[i].gameObject.activeSelf) _rings[i].gameObject.SetActive(false);
            Goal();
        }

        /// <summary>
        /// The audit's item 8: where an order sends a squad was seen only in the HUD's text. The mark stands on the
        /// ground at the place the squad means to be (the mind's goal, <see cref="Squad.GoalX"/>; without the mind, the
        /// cover it is making for), in the rings' colours: amber for an order the player gave, pale for the plan's. It
        /// fades as the squad gets there, and when the place changes a ring goes out from it once, so a click is
        /// answered where it lands.
        ///
        /// The camera sits 5 m up and 44 m back: a ring lying on the ground is seen nearly edge on there and
        /// vanishes (PLAN §5.1). So it is the same camera-facing ring as the men's, squashed into the ellipse a ring on
        /// the ground would make, never flatter than <see cref="GoalLeanAtLeast"/>, standing with its middle on the
        /// ground. Over a man's shoulder it is not drawn: the rings on the ground say enough there.
        /// </summary>
        private void Goal()
        {
            GoalShown = false;
            var root = Commander.Root;
            int squad = Commander.Selected;
            bool ok = squad >= 0 && root.Driver != null && squad < root.Driver.State.Squads.Count && !root.CameraRig.Soldier.On;
            double gx = 0, gz = 0;
            Squad sq = null;
            if (ok)
            {
                var st = root.Driver.State;
                sq = st.Squads[squad];
                if (sq.GoalSince != Senses.Never) { gx = sq.GoalX; gz = sq.GoalZ; }
                else if (sq.Target >= 0 && sq.Target < st.Cover.Count) { gx = st.Cover[sq.Target].X; gz = st.Cover[sq.Target].Z; }
                else ok = false;
                if (ok && Squads.Roster(st, squad).Count == 0) ok = false;
            }
            if (!ok)
            {
                if (_goal != null && _goal.gameObject.activeSelf) _goal.gameObject.SetActive(false);
                if (_ping != null && _ping.gameObject.activeSelf) _ping.gameObject.SetActive(false);
                _goalSquad = -1;
                return;
            }

            float now = Time.unscaledTime;
            // A new place: a new squad chosen is not a click, so it shows without the ring going out.
            bool moved = squad == _goalSquad && (System.Math.Abs(gx - _goalX) > 0.5 || System.Math.Abs(gz - _goalZ) > 0.5);
            if (moved) _pingAt = now;
            if (squad != _goalSquad) _pingAt = -10f;
            _goalSquad = squad; _goalX = gx; _goalZ = gz;

            var cam = root.CameraRig.Camera.transform;
            var at = Coords.World((float)gx, (float)gz, (float)root.Ground.HeightAt(gx, gz) + 0.05f);
            var to = at - cam.position;
            float lean = Mathf.Max(GoalLeanAtLeast, to.sqrMagnitude > 1e-4f ? Mathf.Abs(to.normalized.y) : 1f);

            // Arriving: gone as the anchor comes within GoalArrive, over the last GoalGone of it.
            double d = System.Math.Sqrt((sq.AnchorX - gx) * (sq.AnchorX - gx) + (sq.AnchorZ - gz) * (sq.AnchorZ - gz));
            float fade = Mathf.Clamp01((float)(d - (GoalArrive - GoalGone)) / GoalGone);
            if (now - _pingAt < PingTime) fade = 1f;
            var color = sq.PlayerOrder.HasValue ? PlayerOrdered : PlanDecided;

            _goal ??= Mark("goal", out _goalR);
            _ping ??= Mark("goal ping", out _pingR);
            if (fade > 0.01f)
            {
                var c = color; c.a *= fade;
                _goalMpb.SetColor(ColorId, c);
                _goalR.SetPropertyBlock(_goalMpb);
                _goal.SetPositionAndRotation(at, cam.rotation);
                _goal.localScale = new Vector3(GoalDiameter, GoalDiameter * lean, 1f);
                if (!_goal.gameObject.activeSelf) _goal.gameObject.SetActive(true);
                GoalShown = true; GoalAt = at;
            }
            else if (_goal.gameObject.activeSelf) _goal.gameObject.SetActive(false);

            float p = (now - _pingAt) / PingTime;
            if (p >= 0f && p < 1f)
            {
                float grow = Mathf.Lerp(1f, PingGrow, 1f - (1f - p) * (1f - p));
                var c = color; c.a *= 1f - p;
                _goalMpb.SetColor(ColorId, c);
                _pingR.SetPropertyBlock(_goalMpb);
                _ping.SetPositionAndRotation(at, cam.rotation);
                _ping.localScale = new Vector3(GoalDiameter * grow, GoalDiameter * grow * lean, 1f);
                if (!_ping.gameObject.activeSelf) _ping.gameObject.SetActive(true);
            }
            else if (_ping.gameObject.activeSelf) _ping.gameObject.SetActive(false);
        }

        private Transform Mark(string name, out MeshRenderer mr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = RingMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        private Transform Ring(int i)
        {
            while (_rings.Count <= i)
            {
                var go = new GameObject("ring");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = RingMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _rings.Add(go.transform);
                _renderers.Add(mr);
            }
            return _rings[i];
        }
    }
}
