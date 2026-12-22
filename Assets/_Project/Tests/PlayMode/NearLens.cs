using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.View;
using UnityEngine;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// The soldiers nearest the lens when a test takes a picture, by name, with what each is doing: for a picture with someone
    /// odd in it (PLAN §12.163: a PAVN with his arms straight out a metre before the Razorback's sights, round 17, never seen
    /// again in five runs). Every figure in the scene is looked at, the army's and anyone else's (a helicopter's crew), not only
    /// those whose box the middle of the picture meets: a man a metre away holds the lens in his box, and a probe by boxes
    /// passes over him.
    /// <code>NearLens.Log(cam, "back x 5 standing");</code>
    /// </summary>
    public static class NearLens
    {
        /// <summary>How far from the lens a figure is reported (metres), and how many at most.</summary>
        public const float Reach = 4f;
        public const int Most = 4;

        public static void Log(Camera cam, string what)
        {
            if (cam == null) return;
            var eye = cam.transform.position;
            var root = GameRoot.Instance;
            var st = root != null && root.Driver != null ? root.Driver.State : null;
            // (Which man each of the army's figures is, by the army's own list.)
            var ids = new Dictionary<SoldierFigure, int>();
            if (st != null && root.ArmyView != null)
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var f = root.ArmyView.FigureOf(st.Men[i].Id);
                    if (f != null) ids[f] = i;
                }
            var near = new List<(float d, string line)>();
            foreach (var f in Object.FindObjectsByType<SoldierFigure>(FindObjectsSortMode.None))
            {
                if (f == null || !f.gameObject.activeInHierarchy) continue;
                var at = f.Head != null ? f.Head.position : f.transform.position + Vector3.up;
                float d = Vector3.Distance(at, eye);
                if (d > Reach) continue;
                // Drawn or not: the soldier's view hides men inside 2 m of the lens.
                bool drawn = f.Body != null && f.Body.enabled && !f.Body.forceRenderingOff;
                var local = cam.transform.InverseTransformPoint(at);
                string who = "not the army's";
                if (ids.TryGetValue(f, out int i))
                {
                    var m = st.Men[i];
                    who = $"man {m.Id} {m.Side} squad {m.Squad} {(m.Alive ? "alive" : "dead")}{(m.Held ? " held" : "")} {m.Weapon} {m.Posture} climb {m.Climb} vault {m.Vault} high {m.High:F2}";
                }
                // His hands against his shoulders, along his own right and up, over his size: about 0.5 out and 0 up both sides
                // is a man with his arms straight out.
                string arms = "-";
                var an = f.Animator;
                if (an != null && an.isHuman)
                {
                    var sl = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); var hl = an.GetBoneTransform(HumanBodyBones.LeftHand);
                    var sr = an.GetBoneTransform(HumanBodyBones.RightUpperArm); var hr = an.GetBoneTransform(HumanBodyBones.RightHand);
                    if (sl != null && hl != null && sr != null && hr != null)
                    {
                        float sc = Mathf.Max(0.01f, f.transform.lossyScale.x);
                        var side = f.transform.right;
                        arms = $"out {Vector3.Dot(hl.position - sl.position, -side) / sc:F2}/{Vector3.Dot(hr.position - sr.position, side) / sc:F2} "
                             + $"up {(hl.position.y - sl.position.y) / sc:F2}/{(hr.position.y - sr.position.y) / sc:F2}";
                    }
                }
                near.Add((d, $"{d:F1} m '{f.name}' ({f.Kind ?? "-"}, under {(f.transform.parent ? f.transform.parent.name : "-")}) {who}; "
                           + $"{(drawn ? "drawn" : "hidden")}, {(local.z > 0 ? "before" : "behind")} the lens at {local.x:F1},{local.y:F1},{local.z:F1}; "
                           + $"state {f.State}, doing {f.Doing ?? "-"}, held {f.Holding}, aim {f.AimWeight:F2}{(f.Baked ? ", baked" : "")}; arms {arms}"));
            }
            Debug.Log($"[LOV] near the lens {what}: " + (near.Count == 0 ? $"no soldier within {Reach:F0} m"
                      : string.Join(" | ", near.OrderBy(n => n.d).Take(Most).Select(n => n.line))));
        }
    }
}
