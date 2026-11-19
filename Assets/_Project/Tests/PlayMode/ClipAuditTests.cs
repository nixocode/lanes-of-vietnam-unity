using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// The clip audit (W3 C; the owner, 2026-10-19: "various clipping issues soldiers have with other textures, when prone
    /// etc"; asked which, all of them): every man, alive and dead, every frame of a fight on the firebase and on Rice
    /// Fields, his bones against what he could be drawn through. Built as the motion audit is (MotionAuditTests): a played
    /// match in the real scene, so "clipping" is a number.
    ///
    ///   in the ground   a bone's skin under the ground he is on (a deck's, a trench's floor, the river's bed); not a
    ///                   man in the water
    ///   floating        lying or dead, his body more than 30 cm off the ground; on his feet or a knee and still, both
    ///                   feet more than 15 cm off it (not climbing, not up a post)
    ///   in another man  his body (a capsule from hips to head, and from hips to feet) into another's
    ///   in cover        a bone inside a drawn wall: sandbags, a bunker's walls, a trench's parapet
    ///   rifle in face   his own rifle, in his hands, through his head
    ///
    /// Each in man-seconds (a man-second counted once however many of his bones), by how the simulation has him (on his
    /// feet, on a knee, flat, dead) and by map, in Logs/clip.txt.
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testCategory Clip -testResults "$PWD/Logs/clip.xml"</code>
    /// </summary>
    public class ClipAuditTests
    {
        private static GameRoot Root => GameRoot.Instance;

        public const int Seed = 3;
        /// <summary>Three minutes of each match (a minute saw four men killed on Rice Fields), after two seconds to settle in after the fast-forward.</summary>
        public const int Frames = 60 * 180, Settle = 120;

        private static readonly string[] Kinds = { "in the ground", "floating", "in another man", "in cover", "rifle in face" };
        private static readonly string[] States = { "on his feet", "on a knee", "flat", "dead" };

        /// <summary>The skin's reach from each bone (metres): a bone further under the ground than its own half is in it.</summary>
        private static readonly (HumanBodyBones bone, float skin)[] Bones =
        {
            (HumanBodyBones.Head, 0.05f), (HumanBodyBones.Chest, 0.06f), (HumanBodyBones.Hips, 0.06f),
            (HumanBodyBones.LeftHand, 0.0f), (HumanBodyBones.RightHand, 0.0f),
            (HumanBodyBones.LeftLowerLeg, 0.02f), (HumanBodyBones.RightLowerLeg, 0.02f),
            (HumanBodyBones.LeftFoot, 0.0f), (HumanBodyBones.RightFoot, 0.0f),
        };

        [UnityTest, Category("Clip")]
        public IEnumerator Men_are_not_drawn_through_the_ground_each_other_or_cover()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var table = new float[2, Kinds.Length, States.Length];
            var seconds = new float[2, States.Length];
            var worst = new List<string>();
            // What each kind is made of: by state, the bones (or what) and how deep, and a few cases, no man twice.
            var why = new Dictionary<string, List<float>>();
            // (The worst of each man, and of them the three worst.)
            var cases = new Dictionary<string, Dictionary<int, (float depth, string at)>>();
            // (And how many men each is: a body that lies wrong from early on is many man-seconds, one man.)
            var menIn = new HashSet<(int map, int kind, int state, int man)>();
            var menSeen = new HashSet<(int map, int state, int man)>();
            void Note(string kind, int state, string what, float depth, string at, int man)
            {
                menIn.Add((at.StartsWith("rice") ? 1 : 0, System.Array.IndexOf(Kinds, kind), state, man));
                string key = $"{kind} · {States[state]} · {what}";
                if (!why.TryGetValue(key, out var l)) why[key] = l = new List<float>();
                l.Add(depth);
                string ck = $"{kind} · {States[state]} · {at.Substring(0, at.IndexOf(' '))}";
                if (!cases.TryGetValue(ck, out var c)) cases[ck] = c = new Dictionary<int, (float, string)>();
                if (!c.TryGetValue(man, out var had) || depth > had.depth) c[man] = (depth, at);
            }
            int map = 0;
            foreach (var sc in new[] { Scenarios.Firebase, Scenarios.RiceFields })
            {
                Root.NewMatch(Side.Vc, MatchLength.Standard, Seed, scenario: sc);
                var army = Root.ArmyView;
                var st = Root.Driver.State;
                st.Player = null;                       // both sides raise their own squads: a full fight
                army.StepAll = true;
                int was = Time.captureFramerate;
                Time.captureFramerate = 60;
                Root.Driver.FastForward(300);
                yield return null; yield return null;
                var g = Root.Ground;
                var coverView = Object.FindAnyObjectByType<CoverView>();
                // The drawn walls (not a bunker's roof: men stand under it), as boxes.
                var walls = new List<Bounds>();
                foreach (var c in st.Cover)
                    foreach (var r in coverView.Of(c.Id))
                        if (r.bounds.size.y < 1.6f) walls.Add(r.bounds);
                const float dt = 1f / 60f;
                var bodies = new List<(int id, Vector3 hips, Vector3 head, Vector3 feet, int state)>();
                for (int frame = -Settle; frame < Frames && !st.Over; frame++)
                {
                    yield return null;
                    if (frame < 0) continue;
                    bodies.Clear();
                    for (int i = 0; i < st.Men.Count; i++)
                    {
                        var m = st.Men[i];
                        var f = army.FigureOf(i);
                        if (f == null || f.Animator == null || !f.gameObject.activeInHierarchy) continue;
                        var a = f.Animator;
                        var hips = a.GetBoneTransform(HumanBodyBones.Hips);
                        var head = a.GetBoneTransform(HumanBodyBones.Head);
                        var lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
                        var rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
                        if (hips == null || head == null || lf == null || rf == null) continue;
                        int state = !m.Alive ? 3 : (int)m.Posture;
                        seconds[map, state] += dt;
                        menSeen.Add((map, state, i));
                        bodies.Add((i, hips.position, head.position, (lf.position + rf.position) * 0.5f, state));
                        // (In the water: a man wading, and the dead, who float in the river: RiverView, ArmyView.)
                        double wx = f.transform.position.x, wz = Coords.SimZ(f.transform.position.z), water = g.WaterAt(wx, wz);
                        bool swim = (m.Alive && Water.In(st, m)) || (!m.Alive && !double.IsNaN(water) && water - Floor(g, f.transform.position) > 0.4);
                        bool up = m.Alive && (m.High > 0 || m.Climb != 0 || m.Vault > 0);
                        // (How he is drawn: for the cases.)
                        string How() => $"down {f.Down}, frozen {f.Baked}, lift {army.LiftOf(i):F2}, root {f.transform.position.y - g.FootAt(wx, wz):F2} over its ground, hips {f.transform.InverseTransformPoint(hips.position)} in him, tilted {Vector3.Angle(Vector3.up, f.transform.up):F0}, {(a.GetCurrentAnimatorClipInfoCount(0) > 0 ? a.GetCurrentAnimatorClipInfo(0)[0].clip.name : "?")} {a.GetCurrentAnimatorStateInfo(0).normalizedTime:F2}";
                        // In the ground.
                        if (!swim && !up)
                        {
                            foreach (var (bone, skin) in Bones)
                            {
                                var t = a.GetBoneTransform(bone);
                                if (t == null) continue;
                                var p = t.position;
                                double floor = Floor(g, p);
                                if (p.y - skin < floor - 0.02)
                                {
                                    table[map, 0, state] += dt;
                                    Note(Kinds[0], state, bone.ToString(), (float)(floor - (p.y - skin)), $"{sc.Id} t{st.Tick} man {i}: {bone} {floor - (p.y - skin):F2} m under at ({p.x:F1}, {Coords.SimZ(p.z):F1}), slope {Slope(g, p.x, Coords.SimZ(p.z)):F2}; {How()}", i);
                                    break;
                                }
                            }
                        }
                        // Floating.
                        if (!swim && !up)
                        {
                            double under = Floor(g, hips.position);
                            var chest = a.GetBoneTransform(HumanBodyBones.Chest);
                            float low = Mathf.Min(hips.position.y, chest != null ? chest.position.y : hips.position.y);
                            // (Down, not on his way down: SoldierFigure.Down.)
                            bool lying = state >= 2 && f.Down;
                            bool going = state >= 2 && !lying;
                            float feetUp = Mathf.Min(lf.position.y - (float)Floor(g, lf.position), rf.position.y - (float)Floor(g, rf.position));
                            bool still = m.Alive && m.Rest > Tune.TickHz;
                            if ((lying && low - under > 0.30) || (!lying && !going && still && feetUp > 0.15f))
                            {
                                table[map, 1, state] += dt;
                                float by = lying ? (float)(low - under) : feetUp;
                                // (Lying: how high each part of him is over the ground under it, and his hips over his feet's place.)
                                string parts = "";
                                if (lying)
                                {
                                    foreach (var (bone, _) in Bones)
                                    {
                                        var t = a.GetBoneTransform(bone);
                                        if (t != null) parts += $" {bone} {t.position.y - g.FootAt(t.position.x, Coords.SimZ(t.position.z)):F2}/{(f.transform.InverseTransformPoint(t.position).y * f.transform.lossyScale.y):F2}";
                                    }
                                    parts += $"; tilted {Vector3.Angle(Vector3.up, f.transform.up):F0}";
                                }
                                var clip = a.GetCurrentAnimatorClipInfoCount(0) > 0 ? a.GetCurrentAnimatorClipInfo(0)[0].clip.name : "?";
                                Note(Kinds[1], state, lying ? "body" : "feet", by, $"{sc.Id} t{st.Tick} man {i}: {by:F2} m up at ({hips.position.x:F1}, {Coords.SimZ(hips.position.z):F1}), slope {Slope(g, hips.position.x, Coords.SimZ(hips.position.z)):F2}; down {f.Down}, frozen {f.Baked}, lift {army.LiftOf(i):F2}, root {f.transform.position.y - g.FootAt(wx, wz):F2} over its ground; hips {f.transform.InverseTransformPoint(hips.position)} in him; {clip} {a.GetCurrentAnimatorStateInfo(0).normalizedTime:F2};{parts}", i);
                            }
                        }
                        // In cover.
                        foreach (var (bone, _) in Bones)
                        {
                            var t = a.GetBoneTransform(bone);
                            if (t == null) continue;
                            bool inside = false;
                            foreach (var w in walls)
                            {
                                var shrunk = w; shrunk.Expand(-0.08f);
                                if (shrunk.Contains(t.position)) { inside = true; break; }
                            }
                            if (inside)
                            {
                                table[map, 3, state] += dt;
                                Note(Kinds[3], state, bone.ToString(), 0, $"{sc.Id} t{st.Tick} man {i}: {bone} inside a wall at ({t.position.x:F1}, {Coords.SimZ(t.position.z):F1})", i);
                                break;
                            }
                        }
                        // His rifle through his head.
                        if (m.Alive && f.Rifle != null && f.Rifle.enabled && f.Muzzle != null && f.Rifle.transform.parent != f.transform)
                        {
                            // (Butt to muzzle.)
                            Vector3 r0 = f.Rifle.transform.TransformPoint(f.HeelLocal), r1 = f.Muzzle.position;
                            if (Distance(head.position, r0, r1) < 0.09f)
                            {
                                table[map, 4, state] += dt;
                                Note(Kinds[4], state, f.Animator.GetCurrentAnimatorClipInfoCount(0) > 0 ? f.Animator.GetCurrentAnimatorClipInfo(0)[0].clip.name : "?", Distance(head.position, r0, r1), $"{sc.Id} t{st.Tick} man {i}: rifle {Distance(head.position, r0, r1):F2} m from his head's middle", i);
                            }
                        }
                    }
                    // In another man: torso against torso and legs, by capsules.
                    var into = new HashSet<int>();
                    for (int j = 0; j < bodies.Count; j++)
                        for (int k = j + 1; k < bodies.Count; k++)
                        {
                            var p = bodies[j]; var q = bodies[k];
                            if ((p.hips - q.hips).sqrMagnitude > 9f) continue;
                            float d = Mathf.Min(SegSeg(p.hips, p.head, q.hips, q.head) - 0.30f, Mathf.Min(SegSeg(p.hips, p.head, q.hips, q.feet), SegSeg(p.hips, p.feet, q.hips, q.head)) - 0.25f);
                            d = Mathf.Min(d, SegSeg(p.hips, p.feet, q.hips, q.feet) - 0.20f);
                            if (d < -0.04f)
                            {
                                if (into.Add(p.id)) table[map, 2, p.state] += dt;
                                if (into.Add(q.id)) table[map, 2, q.state] += dt;
                                Note(Kinds[2], p.state, "with " + States[q.state], -d, $"{sc.Id} t{st.Tick} man {p.id} into man {q.id} ({States[q.state]}) by {-d:F2} m at ({p.hips.x:F1}, {Coords.SimZ(p.hips.z):F1}), {Vector3.Distance(p.hips, q.hips):F2} m hips to hips", p.id);
                            }
                        }
                }
                Time.captureFramerate = was;
                map++;
            }

            var lines = new List<string> { "clip audit: man-seconds, and the share of the men in that state, seed " + Seed };
            string[] maps = { "firebase", "rice-fields" };
            for (int mp = 0; mp < 2; mp++)
            {
                lines.Add($"  {maps[mp]}: " + string.Join(", ", States.Select((s, i) => $"{s} {seconds[mp, i]:F0} ({menSeen.Count(e => e.map == mp && e.state == i)} men)")));
                for (int k = 0; k < Kinds.Length; k++)
                    lines.Add($"    {Kinds[k],-16}" + string.Join("", States.Select((s, i) => $"  {s} {table[mp, k, i],6:F1} ({100 * table[mp, k, i] / Mathf.Max(1, seconds[mp, i]),4:F1}%, {menIn.Count(e => e.map == mp && e.kind == k && e.state == i),2})")));
            }
            lines.Add("  what each is made of (man-frames, the middle depth, the worst):");
            foreach (var kv in why.OrderByDescending(k => k.Value.Count).Take(40))
            {
                var v = kv.Value.OrderBy(x => x).ToList();
                lines.Add($"    {kv.Key,-48} {v.Count,7} frames  middle {v[v.Count / 2]:F2} m  worst {v[v.Count - 1]:F2} m");
            }
            lines.Add("  cases:");
            foreach (var kv in cases.OrderBy(k => k.Key))
            {
                lines.Add($"    {kv.Key}:");
                lines.AddRange(kv.Value.Values.OrderByDescending(c => c.depth).Take(3).Select(c => "      " + c.at));
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/clip.txt", lines);
            foreach (var l in lines.Take(16)) Debug.Log("[LOV] " + l);
            Assert.Greater(seconds[0, 0] + seconds[0, 1] + seconds[0, 2], 600, "hardly anyone was watched on the firebase");
            Assert.Greater(seconds[1, 0] + seconds[1, 1] + seconds[1, 2], 600, "hardly anyone was watched on Rice Fields");
        }

        /// <summary>The ground under p: a bridge's deck if he is on it or over it, the bank or the bed if he is under it (in the river by the bridge).</summary>
        private static double Floor(Ground g, Vector3 p)
        {
            double z = Coords.SimZ(p.z), foot = g.FootAt(p.x, z), under = g.HeightAt(p.x, z);
            return foot > under + 0.3 && p.y < foot - 0.5 ? under : foot;
        }

        /// <summary>How steep the ground is at (x, z): metres up a metre, the steepest way.</summary>
        private static double Slope(Ground g, double x, double z)
        {
            double h = g.FootAt(x, z);
            return System.Math.Max(System.Math.Abs(g.FootAt(x + 0.3, z) - h), System.Math.Abs(g.FootAt(x, z + 0.3) - h)) / 0.3;
        }

        /// <summary>A point's distance to a segment.</summary>
        private static float Distance(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>The nearest two segments come to each other (sampled: good to a centimetre over a man's length).</summary>
        private static float SegSeg(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            float best = float.MaxValue;
            for (int i = 0; i <= 8; i++) best = Mathf.Min(best, Distance(Vector3.Lerp(a0, a1, i / 8f), b0, b1));
            return best;
        }
    }
}
