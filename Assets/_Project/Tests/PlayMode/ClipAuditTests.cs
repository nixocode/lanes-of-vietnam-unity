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
    /// etc"; asked which, all of them): every man, alive and dead, every frame of a fight on the firebase, on Rice
    /// Fields and on LZ X-Ray, his bones against what he could be drawn through. Built as the motion audit is (MotionAuditTests): a played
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
        /// <summary>
        /// LOV_CLIP_SEED and LOV_CLIP_MAPS (map ids, comma-separated): another seed, some maps only, written to
        /// Logs/clip-s{seed}.txt. One seed is one course of a match, and a view change can settle one crowded place
        /// better and another worse: measure a change over several (PLAN §12.101).
        /// </summary>
        private static int RunSeed => int.TryParse(System.Environment.GetEnvironmentVariable("LOV_CLIP_SEED"), out int s) ? s : Seed;
        private static bool Runs(string map)
        {
            var only = System.Environment.GetEnvironmentVariable("LOV_CLIP_MAPS");
            return string.IsNullOrEmpty(only) || System.Array.IndexOf(only.Split(','), map) >= 0;
        }
        /// <summary>Three minutes of each match (a minute saw four men killed on Rice Fields), after two seconds to settle in after the fast-forward.</summary>
        public const int Frames = 60 * 180, Settle = 120;
        /// <summary>LOV_CLIP_SECONDS: a shorter look at each match, for trying a change.</summary>
        private static int RunFrames => int.TryParse(System.Environment.GetEnvironmentVariable("LOV_CLIP_SECONDS"), out int s) ? 60 * s : Frames;

        private static readonly string[] Maps = { "firebase", "rice-fields", "lz-x-ray" };
        private static readonly string[] Kinds = { "in the ground", "floating", "in another man", "in cover", "rifle in face" };
        private static readonly string[] States = { "on his feet", "on a knee", "flat", "dead" };

        /// <summary>The skin's reach from each bone (metres): a bone further under the ground than its own half is in it.</summary>
        private static readonly (HumanBodyBones bone, float skin)[] Bones =
        {
            (HumanBodyBones.Head, 0.05f), (HumanBodyBones.Chest, 0.06f), (HumanBodyBones.Hips, 0.06f),
            (HumanBodyBones.LeftHand, 0.0f), (HumanBodyBones.RightHand, 0.0f),
            (HumanBodyBones.LeftLowerLeg, 0.02f), (HumanBodyBones.RightLowerLeg, 0.02f),
            (HumanBodyBones.LeftFoot, 0.0f), (HumanBodyBones.RightFoot, 0.0f),
            // The owner, on LZ X-Ray (§12.46 no. 47): "Clipping shoulders". A shoulder was not among the bones watched
            // until now, so nothing here could have found it — the chest stands in the middle of him and a parapet he
            // leans his shoulder into is 30 cm to one side. The deltoid's reach from the bone, and the upper arm's.
            // (These widen the numbers below: man-seconds from here on are not comparable with §12.87's, and the
            // per-bone table says how much of each is a shoulder.)
            (HumanBodyBones.LeftShoulder, 0.07f), (HumanBodyBones.RightShoulder, 0.07f),
            (HumanBodyBones.LeftUpperArm, 0.06f), (HumanBodyBones.RightUpperArm, 0.06f),
        };

        /// <summary>Who a man is, for the cases: his side, squad, weapon, his place in cover (-1 none), and his squad's order.</summary>
        private static string Who(SimState st, int id)
        {
            var m = st.Men[id]; var q = st.Squads[m.Squad];
            return $"{m.Side} sq{m.Squad} {m.Weapon} cover {m.Cover} {q.Order}";
        }

        // (Three maps' fights drawn frame by frame: over Unity's own three minutes on the battery, 2026-12-30. Cut off, it left
        // the clock at sixty frames a second for whatever ran after it, and three tests of the soldier's view failed for that.)
        [UnityTearDown]
        public IEnumerator Clock()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest, Category("Clip"), Timeout(480000)]
        public IEnumerator Men_are_not_drawn_through_the_ground_each_other_or_cover()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var table = new float[Maps.Length, Kinds.Length, States.Length];
            var seconds = new float[Maps.Length, States.Length];
            var worst = new List<string>();
            // What each kind is made of: by state, the bones (or what) and how deep, and a few cases, no man twice.
            var why = new Dictionary<string, List<float>>();
            // (The worst of each man, and of them the three worst.)
            var cases = new Dictionary<string, Dictionary<int, (float depth, string at)>>();
            // (And how long each man was so: the case that lasts is the one seen.)
            var lasted = new Dictionary<(string, int), int>();
            // (And how many men each is: a body that lies wrong from early on is many man-seconds, one man.)
            var menIn = new HashSet<(int map, int kind, int state, int man)>();
            var menSeen = new HashSet<(int map, int state, int man)>();
            int map = 0;
            void Note(string kind, int state, string what, float depth, string at, int man)
            {
                // (The map the loop below is on. It used to be read off the front of the line — "rice" or not —
                // which gave LZ X-Ray the firebase's column the moment there were three maps.)
                menIn.Add((map, System.Array.IndexOf(Kinds, kind), state, man));
                string key = $"{kind} · {States[state]} · {what}";
                if (!why.TryGetValue(key, out var l)) why[key] = l = new List<float>();
                l.Add(depth);
                string ck = $"{kind} · {States[state]} · {at.Substring(0, at.IndexOf(' '))}";
                if (!cases.TryGetValue(ck, out var c)) cases[ck] = c = new Dictionary<int, (float, string)>();
                if (!c.TryGetValue(man, out var had) || depth > had.depth) c[man] = (depth, at);
                lasted.TryGetValue((ck, man), out int fr); lasted[(ck, man)] = fr + 1;
            }
            foreach (var sc in new[] { Scenarios.Firebase, Scenarios.RiceFields, Scenarios.LzXRay })
            {
                if (!Runs(sc.Id)) { map++; continue; }
                Root.NewMatch(Side.Vc, MatchLength.Standard, RunSeed, scenario: sc);
                var army = Root.ArmyView;
                var st = Root.Driver.State;
                st.Player = null;                       // both sides raise their own squads: a full fight
                army.StepAll = true;
                int was = Time.captureFramerate;
                Time.captureFramerate = 60;
                Time.timeScale = 1f;                         // (the world's own pace, not the game's 0.8)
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
                for (int frame = -Settle; frame < RunFrames && !st.Over; frame++)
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
                            // Every bone of his that is in it, not just the first one the list comes to. It used to
                            // stop at the first, and the list is read in order with the shoulders at the end of it,
                            // so "no shoulder is ever in the ground" would have been a fact about the order of an
                            // array and nothing else (§12.46 no. 47). The man-second is still counted once.
                            bool counted = false;
                            foreach (var (bone, skin) in Bones)
                            {
                                var t = a.GetBoneTransform(bone);
                                if (t == null) continue;
                                var p = t.position;
                                double floor = Floor(g, p);
                                if (p.y - skin < floor - 0.02)
                                {
                                    if (!counted) { table[map, 0, state] += dt; counted = true; }
                                    Note(Kinds[0], state, bone.ToString(), (float)(floor - (p.y - skin)), $"{sc.Id} t{st.Tick} man {i}: {bone} {floor - (p.y - skin):F2} m under at ({p.x:F1}, {Coords.SimZ(p.z):F1}), slope {Slope(g, p.x, Coords.SimZ(p.z)):F2}; {How()}", i);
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
                                Note(Kinds[1], state, lying ? "body" : "feet", by, $"{sc.Id} t{st.Tick} man {i} ({Who(st, i)}): {by:F2} m up at ({hips.position.x:F1}, {Coords.SimZ(hips.position.z):F1}), slope {Slope(g, hips.position.x, Coords.SimZ(hips.position.z)):F2}; down {f.Down}, frozen {f.Baked}, laid {army.LyingOf(i)}, slid {army.Laid(i) - Vector3.up * army.LiftOf(i)}, lift {army.LiftOf(i):F2}, needs {army.NeedOf(f, g):F2}, root {f.transform.position.y - g.FootAt(wx, wz):F2} over its ground; hips {f.transform.InverseTransformPoint(hips.position)} in him; {clip} {a.GetCurrentAnimatorStateInfo(0).normalizedTime:F2};{parts}", i);
                            }
                        }
                        // In cover.
                        // (Again every bone that is inside, not the first: a shoulder put into a parapet is the
                        // owner's no. 47 and the chest would have hidden it.)
                        bool inWall = false;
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
                                if (!inWall) { table[map, 3, state] += dt; inWall = true; }
                                Note(Kinds[3], state, bone.ToString(), 0, $"{sc.Id} t{st.Tick} man {i}: {bone} inside a wall at ({t.position.x:F1}, {Coords.SimZ(t.position.z):F1})", i);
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
                                Note(Kinds[2], p.state, "with " + States[q.state], -d, $"{sc.Id} t{st.Tick} man {p.id} into man {q.id} ({States[q.state]}) by {-d:F2} m at ({p.hips.x:F1}, {Coords.SimZ(p.hips.z):F1}), {Vector3.Distance(p.hips, q.hips):F2} m hips to hips; {Who(st, p.id)} / {Who(st, q.id)}", p.id);
                            }
                        }
                }
                Time.captureFramerate = was;
                map++;
            }

            var lines = new List<string> { "clip audit: man-seconds, and the share of the men in that state, seed " + RunSeed };
            var maps = Maps;
            for (int mp = 0; mp < Maps.Length; mp++)
            {
                lines.Add($"  {maps[mp]}: " + string.Join(", ", States.Select((s, i) => $"{s} {seconds[mp, i]:F0} ({menSeen.Count(e => e.map == mp && e.state == i)} men)")));
                for (int k = 0; k < Kinds.Length; k++)
                    lines.Add($"    {Kinds[k],-16}" + string.Join("", States.Select((s, i) => $"  {s} {table[mp, k, i],6:F1} ({100 * table[mp, k, i] / Mathf.Max(1, seconds[mp, i]),4:F1}%, {menIn.Count(e => e.map == mp && e.kind == k && e.state == i),2})")));
            }
            lines.Add($"  what each is made of, all {why.Count} of them (man-frames, the middle depth, the worst):");
            foreach (var kv in why.OrderByDescending(k => k.Value.Count))
            {
                var v = kv.Value.OrderBy(x => x).ToList();
                lines.Add($"    {kv.Key,-48} {v.Count,7} frames  middle {v[v.Count / 2]:F2} m  worst {v[v.Count - 1]:F2} m");
            }
            lines.Add("  cases:");
            foreach (var kv in cases.OrderBy(k => k.Key))
            {
                lines.Add($"    {kv.Key}:");
                lines.AddRange(kv.Value.Values.OrderByDescending(c => c.depth).Take(3).Select(c => "      " + c.at));
                // (The longest, with how long, man by man.)
                var longest = kv.Value.OrderByDescending(c => lasted[(kv.Key, c.Key)]).Take(4).ToList();
                lines.Add("      longest: " + string.Join(", ", longest.Select(c => $"man {c.Key} {lasted[(kv.Key, c.Key)] / 60f:F1} s")));
                foreach (var c in longest.Take(2)) if (lasted[(kv.Key, c.Key)] > 120) lines.Add($"      ({lasted[(kv.Key, c.Key)] / 60f:F1} s) " + c.Value.at);
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllLines(System.Environment.GetEnvironmentVariable("LOV_CLIP_SEED") != null ? $"Logs/clip-s{RunSeed}.txt" : "Logs/clip.txt", lines);
            foreach (var l in lines.Take(16)) Debug.Log("[LOV] " + l);
            for (int mp = 0; mp < Maps.Length; mp++)
                if (Runs(Maps[mp])) Assert.Greater(seconds[mp, 0] + seconds[mp, 1] + seconds[mp, 2], 600f * RunFrames / Frames, $"hardly anyone was watched on {Maps[mp]}");
        }


        /// <summary>
        /// §12.46 no. 46, "Clipping heli": the owner, on LZ X-Ray, 2026-10-13 — "A helicopter goes through something."
        /// His two pictures never reached a session, so this looks for it instead of waiting for them.
        ///
        /// A medevac is called down onto five places on LZ X-Ray — the steepest ground in each lane, and one flat
        /// place as a control — and the helicopter is watched through the whole of its arc: in from 170 m behind its
        /// own side and 42 m up, settling onto its skids, seven seconds on the ground, and away. Every frame it is
        /// drawn, the lowest and the outermost of its own mesh (its skids above all) are put against the ground under
        /// each of them, which is not the same as the ground under the place it was called to.
        ///
        /// Two ways it can be in the ground, and the log tells them apart by how high it is over its landing place:
        /// **standing** (it sets down level on ground that is not, so the uphill skid is buried and the other hangs),
        /// and **coming** (the last stretch of the approach is low — 3 m up at 7 m out — so a rise between it and
        /// the place it is called to is flown through).
        ///
        /// In metres and in seconds, in Logs/clip-heli.txt.
        ///
        /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testCategory Clip -testResults "$PWD/Logs/clip.xml"</code>
        /// </summary>
        [UnityTest, Category("Clip")]
        public IEnumerator The_helicopter_is_not_drawn_through_the_ground()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var combat = Object.FindAnyObjectByType<CombatView>();
            Assert.IsNotNull(combat, "no CombatView in the scene");
            Assert.IsNotNull(combat.Huey, "the scene has no helicopter (tools/blender/aircraft_import.py, then SceneBuilder)");
            // A mesh that is not readable hands back no vertices at all, and this would then measure the eight corners
            // of its box and call the result clean. Said here rather than found in the numbers.
            Assert.Greater(Hull(combat.Huey).Length, 50, "the helicopter's mesh gives no vertices: it is not readable (Read/Write on aircraft.fbx)");
            {
                // The geometry CombatView.Skids was measured from. Said here so that a new aircraft.fbx moves the
                // number in a log rather than silently putting the helicopter back in the ground.
                var feet = combat.Huey.vertices.Where(v => v.y < 0.15f).ToArray();
                Debug.Log($"[LOV] the helicopter's mesh: {combat.Huey.vertexCount} vertices, lowest y {Hull(combat.Huey).Min(v => v.y):F3}, " +
                          $"its skids x {feet.Min(v => v.x):F2}..{feet.Max(v => v.x):F2}, z {feet.Min(v => v.z):F2}..{feet.Max(v => v.z):F2} " +
                          $"(CombatView.Skids: x -4.92..-1.92, z -1.21..1.21)");
            }
            Root.NewMatch(Side.Us, MatchLength.Standard, Seed, scenario: Scenarios.LzXRay);
            var st = Root.Driver.State;
            var g = Root.Ground;
            Assert.IsTrue(st.Inbound, "the match plays without call-ins inbound: no helicopter comes");

            // Where to call it. The medevac lands where it is called, so the places are chosen by the ground: the
            // steepest metre in each lane, and the flattest, which is the control — a helicopter that is in the
            // ground there is in it everywhere, and one that is not tells the slope apart from the rest.
            var places = new List<(string why, int lane, double x, double z)>();
            {
                var lanes = Coords.Lanes;
                for (int lane = 0; lane < lanes.Length; lane++)
                {
                    double z = lanes[lane];
                    double steepX = 0, flatX = 0;
                    double steep = -1, flat = 9;
                    for (double x = -Tune.HalfLength + 20; x <= Tune.HalfLength - 20; x += 2)
                    {
                        double s = Slope(g, x, z);
                        if (s > steep) { steep = s; steepX = x; }
                        if (s < flat) { flat = s; flatX = x; }
                    }
                    places.Add(($"lane {lane}, the steepest (grade {steep:F2})", lane, steepX, z));
                    if (lane == 0) places.Add(($"lane {lane}, the flattest (grade {flat:F2}) — the control", lane, flatX, z));
                }
            }

            const float dt = 1f / 60f, Tol = 0.10f;
            // The whole arc: the simulation's wait for it, then down, standing and away, and a second over.
            float arc = (float)(Tune.DustoffWait * Tune.Dt) + CombatView.DustoffDown + CombatView.DustoffAway + 2f;
            int wasFps = Time.captureFramerate;
            Time.captureFramerate = 60;
            Time.timeScale = 1f;                         // (the world's own pace, not the game's 0.8)
            float seen = 0f, inGround = 0f, worstEver = 0f;
            var lines = new List<string> { $"the helicopter against the ground, LZ X-Ray, seed {Seed}: {places.Count} medevacs, each watched through its whole arc" };
            var byPhase = new Dictionary<string, (float secs, float worst)>();
            foreach (var (why, lane, x, z) in places)
            {
                st.Cp[(int)Side.Us] = 1000;
                // One medevac follows another here faster than a player could call them: its own cooldown is 24 s and
                // its arc is about that, so the second call would be refused and the place never looked at.
                st.CardCooldown[(int)Side.Us][Deck.Find(Side.Us, "us-medevac").Index] = 0;
                Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-medevac", lane, x));
                yield return null; yield return null;
                float ground = (float)g.HeightAt(x, z);
                float here = 0f, worst = 0f; string worstAt = null; float hereIn = 0f;
                for (float t = 0; t < arc; t += dt)
                {
                    yield return null;
                    if (!combat.HueySeen || combat.HueyAt == null) continue;
                    here += dt; seen += dt;
                    float deep = 0f; string what = null;
                    foreach (var mf in combat.HueyAt.GetComponentsInChildren<MeshFilter>())
                    {
                        // Its own airframe and rotor, not its crew: the men aboard are parented to it, and asking a
                        // soldier's rifle for its vertices is both beside the point and an error (the rifles are
                        // imported without Read/Write, as they should be — nothing reads them at runtime).
                        if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                        if (mf.GetComponentInParent<SoldierFigure>() != null) continue;
                        foreach (var lp in Hull(mf.sharedMesh))
                        {
                            var p = mf.transform.TransformPoint(lp);
                            float under = (float)g.HeightAt(p.x, Coords.SimZ(p.z));
                            if (under - p.y > deep) { deep = under - p.y; what = $"{mf.name} at its own ({lp.x:F1}, {lp.y:F1}, {lp.z:F1})"; }
                        }
                    }
                    if (deep > Tol)
                    {
                        hereIn += dt; inGround += dt;
                        // Standing, or still coming: how high it is over the place it was called to.
                        float up = combat.HueyAt.position.y - ground;
                        string phase = up < 0.5f ? "standing on it" : "in the air";
                        byPhase.TryGetValue(phase, out var had);
                        byPhase[phase] = (had.secs + dt, Mathf.Max(had.worst, deep));
                        if (deep > worst) { worst = deep; worstAt = $"{what} {deep:F2} m under, the helicopter {up:F1} m over its landing place, at ({combat.HueyAt.position.x:F1}, {Coords.SimZ(combat.HueyAt.position.z):F1})"; }
                    }
                }
                worstEver = Mathf.Max(worstEver, worst);
                // (A call that was refused, or one whose helicopter was shot down on its way in, is said so rather
                // than quietly read as a place with nothing wrong with it.)
                lines.Add($"  {why} at ({x:F0}, {z:F0}), ground {ground:F1} m: " + (here < 1f ? "no helicopter came" :
                          $"drawn {here:F1} s, in the ground {hereIn:F1} s, worst {worst:F2} m" + (worstAt != null ? $" — {worstAt}" : "")));
            }
            Time.captureFramerate = wasFps;
            lines.Add($"  all of them: drawn {seen:F1} s, in the ground {inGround:F1} s ({100 * inGround / Mathf.Max(0.01f, seen):F0}%), worst {worstEver:F2} m (over {Tol:F2} m counts)");
            foreach (var kv in byPhase.OrderByDescending(k => k.Value.secs))
                lines.Add($"    {kv.Key,-16} {kv.Value.secs,5:F1} s, worst {kv.Value.worst:F2} m");
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/clip-heli.txt", lines);
            foreach (var l in lines) Debug.Log("[LOV] " + l);

            // The instrument has a real zero: a helicopter that was never drawn cannot be found in the ground.
            Assert.Greater(seen, 40f, "the helicopter was hardly drawn: nothing was measured");
        }

        /// <summary>
        /// The points of a mesh worth putting against the ground: its lowest 400 vertices (the skids and the belly,
        /// which touch it) and 600 more spread evenly through the rest (the nose, the tail boom and the rotor, which
        /// meet a hillside). Cached: the helicopter's mesh does not change and this runs every frame.
        ///
        /// **Only the mesh's own vertices.** The first form of this added the eight corners of the mesh's bounding
        /// box, and they are not the helicopter: the box is 15.8 units long by 3.9 high to hold a thin tail boom that
        /// runs 9.5 units back at the height of the cabin roof, so its bottom-rear corner is empty air under the
        /// tail. That phantom corner was what read 1.68 m "under" flat ground — a fault in the instrument, measured
        /// and thrown out before any of it was believed (2026-12-02).
        /// </summary>
        private static readonly Dictionary<Mesh, Vector3[]> Hulls = new Dictionary<Mesh, Vector3[]>();

        private static Vector3[] Hull(Mesh m)
        {
            if (Hulls.TryGetValue(m, out var had)) return had;
            var v = m.vertices;
            var pts = new List<Vector3>(v.OrderBy(p => p.y).Take(400));
            int stride = Mathf.Max(1, v.Length / 600);
            for (int i = 0; i < v.Length; i += stride) pts.Add(v[i]);
            return Hulls[m] = pts.ToArray();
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
