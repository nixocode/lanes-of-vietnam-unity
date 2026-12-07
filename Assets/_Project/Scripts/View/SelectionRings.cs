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

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            var probe = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _quad = probe.GetComponent<MeshFilter>().sharedMesh;
            Destroy(probe);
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
