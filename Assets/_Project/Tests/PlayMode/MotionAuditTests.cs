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
    /// The motion audit (PLAN §12.18 phase 1, §12.19): what the men's bodies do,
    /// measured frame to frame in the real scene, so "sliding" is a number.
    ///
    /// The owner, playtest 6: "lots of US soldiers sliding and not walking".
    /// Every living man, every frame of a fight, is sorted by how the sim has
    /// him (on his feet, on a knee, flat), whether he is travelling and which
    /// way against his facing, and what his Animator is playing; and the foot
    /// he has on the ground is watched. Three things come out that a still
    /// frame cannot show and that are wrong whenever they happen:
    ///
    ///   gliding        travelling on a knee or flat: there is no gait for it
    ///                  that the sim's speeds fit, so he is carried
    ///   on the spot    at rest in the sim with his legs still walking
    ///   crabbing       travelling sideways or backwards to his facing
    ///   carried        the ground he covers that his legs do not account for:
    ///                  his speed over it against the speed his gait is played
    ///                  at (none, while he is getting up or going down), summed
    ///                  as metres. A man moved at a sprint in the tenth of a
    ///                  second before his legs are under him is carried 40 cm
    ///
    /// The planted foot's travel is reported too, by the ball of the foot nearer
    /// the ground under it while that ball is on it (within 6 cm). It is a
    /// guide, not a gate: a run has no planted foot for most of its stride.
    /// (Until §12.87 the foot with the lower ankle, its ball within 6 cm of his
    /// level: on a slope with his feet on it, that is the foot below him, the
    /// one coming off the ground going up it.)
    ///
    /// And on LZ X-Ray's knoll (PLAN §12.87), where the feet are: the lower of each man's feet against the ground
    /// under it, on his feet or a knee, by how steep that ground is, with his feet left where his clip has them (the
    /// before) and put on the ground by his legs (SoldierFigure.PlaceFeet):
    ///
    ///   in it          its lowest point (the toe, or the heel a sole's depth under the ankle) more than 3 cm into the ground
    ///   above it       more than 4 cm off it while he stands still
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testCategory Motion -testResults "$PWD/Logs/motion.xml"</code>
    /// The tables are written to Logs/motion.txt and Logs/motion-lz.txt.
    /// </summary>
    public class MotionAuditTests
    {
        private static GameRoot Root => GameRoot.Instance;

        private struct Sample { public Vector3 Root, Left, Right, LeftToe, RightToe; public bool LeftDown; public float Yaw, Body, BallOver; public int Posture; }

        /// <summary>The match that is watched.</summary>
        public const int Seed = 3;

        /// <summary>Where the feet of the men on their feet or a knee were against the ground under them, by how steep it is.</summary>
        private sealed class Feet
        {
            public static readonly string[] Grounds = { "level (grade under 0.08)", "sloping (0.08 to 0.25)", "steep (0.25 and over)" };
            public readonly float[] Seconds = new float[3], In = new float[3], AtRest = new float[3], Above = new float[3];
            public readonly List<float>[] Gap = { new List<float>(), new List<float>(), new List<float>() };
            public float Watched, Placed;
            public float InShare(int k) => In[k] / Mathf.Max(1e-3f, Seconds[k]);
            public float AboveShare(int k) => Above[k] / Mathf.Max(1e-3f, AtRest[k]);
        }

        [UnityTest, Category("Motion")]
        public IEnumerator Men_walk_where_they_go_and_stand_where_they_stop()
        {
            yield return Audit(null, "Logs/motion.txt", new Feet());
        }

        /// <summary>
        /// LZ X-Ray, watched twice: the men's feet where their clips have them (ArmyView.NoFeet, as they were before
        /// §12.87), then put on the ground. On the knoll the clips' feet went into its face and stood off it.
        /// </summary>
        [UnityTest, Category("Motion")]
        public IEnumerator Men_on_the_knoll_have_their_feet_on_it()
        {
            var sc = Scenarios.ById("lz-x-ray");
            var before = new Feet();
            ArmyView.NoFeet = true;
            try { yield return Audit(sc, "Logs/motion-lz-before.txt", before, check: false); }
            finally { ArmyView.NoFeet = false; }
            var after = new Feet();
            yield return Audit(sc, "Logs/motion-lz.txt", after, glideMost: 0.025f);
            var lines = new List<string> { "  feet against the ground, before (where the clips have them) and after (put on it):" };
            for (int k = 0; k < 3; k++)
                lines.Add($"    {Feet.Grounds[k],-26} in it {100 * before.InShare(k),5:F1}% -> {100 * after.InShare(k),5:F1}%, above it at rest {100 * before.AboveShare(k),5:F1}% -> {100 * after.AboveShare(k),5:F1}%, the deepest tenth {-100 * Middle(before.Gap[k], 0.1f),4:F1} -> {-100 * Middle(after.Gap[k], 0.1f),4:F1} cm in");
            File.AppendAllLines("Logs/motion-lz.txt", lines);
            foreach (var l in lines) Debug.Log("[LOV] " + l);
            Assert.Greater(after.Seconds[2], 20f, "hardly anyone was watched on the knoll's steep ground");
            Assert.Greater(after.Placed / Mathf.Max(1, after.Watched), 0.9f, "the men's feet were not put on the ground");
            Assert.Less(after.InShare(2), before.InShare(2), "on the knoll's steep ground the feet are no less in it than the clips had them");
            // (Measured 2026-11-27, seed 3, level, sloping and steep: in it 16.6, 15.8 and 23.8% before, 0.9, 0.3 and 4.7%
            // after; off it at rest 1.1, 1.1 and 5.5% before, 0.1, 0.1 and 0.5% after; the deepest tenth on the steep 7.4 cm
            // into it before, 1.2 after. What is left is mostly a man kneeling against a trench's wall, and getting up.)
            for (int k = 0; k < 3; k++)
            {
                Assert.Less(after.InShare(k), k == 2 ? 0.08f : 0.03f, $"feet in the ground, {Feet.Grounds[k]} (see Logs/motion-lz.txt)");
                Assert.Less(after.AboveShare(k), 0.03f, $"feet standing off the ground, {Feet.Grounds[k]} (see Logs/motion-lz.txt)");
            }
            Assert.Greater(Middle(after.Gap[2], 0.1f), -0.025f, "on the knoll's steep ground a tenth of the feet are more than 2.5 cm into it (see Logs/motion-lz.txt)");
        }

        /// <summary>
        /// The Razorback, watched and reported, not held to limits yet: the owner, 2026-12-24, watching it, "lots of sliding
        /// while prone and walking sliding". Its tables say whose and where (PLAN §12.172), so the fix is measured first.
        /// </summary>
        [UnityTest, Category("Motion")]
        public IEnumerator Men_on_the_razorback_walk_where_they_go()
        {
            yield return Audit(Scenarios.ById("razorback"), "Logs/motion-razorback.txt", new Feet(), check: false);
        }

        /// <summary>
        /// One match watched (the firebase when sc is null), its tables written to log, and (check) held to the limits. A
        /// man may glide on a knee or flat for glideMost of the time men travel: LZ X-Ray's men glide 2.0% of it against
        /// the firebase's 1.7%, three in four of its seconds a man drawn sliding on, kneeling, to where the simulation has
        /// already stopped him (the drawn man follows his place; on the knoll more of them stop and go down on its slope).
        /// </summary>
        private IEnumerator Audit(Scenario sc, string log, Feet feet, bool check = true, float glideMost = 0.02f)
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            // The same match every run, so one run's numbers can be set against another's. (Made as the VC's: a player's
            // Americans open with nobody, PLAN §12.52, and here nobody plays them.)
            Root.NewMatch(Side.Vc, MatchLength.Standard, Seed, scenario: sc);
            var army = Root.ArmyView;
            var st = Root.Driver.State;
            st.Player = null;                           // both sides raise their own squads: a full fight to watch
            army.StepAll = true;
            int was = Time.captureFramerate;
            Time.captureFramerate = 60;                 // a sixtieth of a second a frame, however fast the frames come
            Time.timeScale = 1f;                         // (the world's own pace, not the game's 0.8)
            Root.Driver.FastForward(300);
            yield return null; yield return null;

            var prev = new Dictionary<int, Sample>();
            var skate = new Dictionary<string, float>(); var seconds = new Dictionary<string, float>();
            var moved = new Dictionary<string, float>(); var param = new Dictionary<string, float>();
            float manSeconds = 0, travelling = 0, gliding = 0, crabbing = 0, atRest = 0, onTheSpot = 0;
            // (The gliding, by what he was and what he was doing: which of it is worth mending first. PLAN §12.129.)
            var glideBy = new Dictionary<string, float>();
            var simWas = new Dictionary<int, Vector2>();
            var asideWas = new Dictionary<int, Vector3>(); var layWas = new Dictionary<int, Vector3>();
            var glideSim = new Dictionary<string, float>();
            // The same two, split by the posture he is in: a turn clip for a standing man mends nothing if the
            // sliding is all prone men, and a side step is a different clip standing and crouched (§12.97).
            var turnFor = new float[3]; var slideFor = new float[3]; var crabFor = new float[3];
            var crabAt = new List<float>();   // how fast he is actually going when he crabs
            float crabStepped = 0;            // and how much of it he now does on his own side step
            float crabOffered = 0, crabSharp = 0;  // what the view offered him, and how much of it is sharp enough to offer at all
            float crabNotGoing = 0; var crabRatio = new List<float>(); var crabWant = new List<float>();
            float turnShuffled = 0; var turnRate = new List<float>();   // of the turning, how much is on his own shuffle
            float turnTold = 0, turnFlagged = 0, turnHasClips = 0, turnRested = 0;   // and where it is lost, if it is
            var turnTellsAt = new List<float>(); var turnSwungAt = new List<float>();
            var turnBodyAt = new List<float>(); var turnYawAt = new List<float>();
            float inSide = 0, inProneTurn = 0, toldTurn = 0, toldAcross = 0;   // the two new states over the whole run
            float travelled = 0, carried = 0, climbing = 0;
            // Turning where he stands (his body's yaw, his aim's turn in it): seconds of it, degrees of it, and how
            // far the foot he has on the ground slides meanwhile; and drifting, travelling slower than a gait starts.
            float turning = 0, turned = 0, turnSlide = 0, drifting = 0, drift = 0, stepped = 0;
            // Where his barrel points when he fires, against the way to the man he fires at: degrees off, by posture.
            var offAim = new List<float>(); var offTurn = new List<float>(); var offLift = new List<float>();
            var offBy = new[] { new List<float>(), new List<float>(), new List<float>() };
            int fires = st.Events.Count;
            // Where a man lying flat at rest has his face: degrees above the level (below it, he is looking at the ground).
            var faceUp = new List<float>();
            // How fast each man's walk is played against the cadence it was danced at, between the march and the run,
            // where his own walk is chosen from the three on hand (SoldierFigure.Walk, PLAN §12.95). 1.00 is the clip
            // at its own speed; 0.6 is a walk in slow motion and 1.6 a man scurrying.
            var cadence = new List<float>();
            const float dt = 1f / 60f;
            // How close the men on their feet or a knee are drawn to the nearest other: man-seconds within 0.5 m and within
            // KeepApart, at rest and on the move (the owner, 2026-12-11, a squad shoulder to shoulder; PLAN §12.172 left men at
            // rest where they are, so this says whether they now stand into each other).
            float closeRest = 0, apartRest = 0, uprightRest = 0, closeGoing = 0, uprightGoing = 0;
            var upright = new List<(Vector3 at, bool rest)>();
            for (int frame = 0; frame < 60 * 75 && !st.Over; frame++)
            {
                yield return null;
                upright.Clear();
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i]; var f = army.FigureOf(i);
                    if (f == null || !m.Alive || m.Posture == Posture.Prone || m.Climb != 0 || m.High > 0) continue;
                    upright.Add((f.transform.position, f.Legs < 0.05f));
                }
                for (int j = 0; j < upright.Count; j++)
                {
                    float near = float.MaxValue;
                    for (int k = 0; k < upright.Count; k++)
                    {
                        if (k == j) continue;
                        var d = upright[k].at - upright[j].at; d.y = 0f;
                        near = Mathf.Min(near, d.magnitude);
                    }
                    if (upright[j].rest) { uprightRest += dt; if (near < 0.5f) closeRest += dt; if (near < ArmyView.KeepApart) apartRest += dt; }
                    else { uprightGoing += dt; if (near < 0.5f) closeGoing += dt; }
                }
                for (; fires < st.Events.Count; fires++)
                {
                    var e = st.Events[fires];
                    if (e.Kind != EventKind.Fire || e.Target == null || e.Id >= st.Men.Count || e.Target.Value >= st.Men.Count) continue;
                    var by = army.FigureOf(e.Id);
                    var at = st.Men[e.Target.Value];
                    if (by == null || !st.Men[e.Id].Alive) continue;
                    var (tx, tz) = army.Where(Root.Driver, at.Id);
                    float chest = at.Posture == Posture.Prone ? 0.3f : at.Posture == Posture.Crouched ? 0.95f : 1.35f;
                    Vector3 way = Coords.World(tx, tz, (float)Root.Ground.HeightAt(tx, tz) + chest + (float)at.High) - by.MuzzlePosition;
                    if (way.sqrMagnitude < 1f) continue;
                    Vector3 bore = by.Bore;
                    offAim.Add(Vector3.Angle(bore, way));
                    offBy[Mathf.Clamp((int)st.Men[e.Id].Posture, 0, 2)].Add(Vector3.Angle(bore, way));
                    offTurn.Add(Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(bore.x, bore.z) * Mathf.Rad2Deg, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg)));
                    offLift.Add(Mathf.Abs(Mathf.Asin(Mathf.Clamp(bore.y, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(way.normalized.y, -1f, 1f))) * Mathf.Rad2Deg);
                }
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    var f = army.FigureOf(i);
                    if (!m.Alive || f == null || f.Animator == null) { prev.Remove(i); continue; }
                    var a = f.Animator;
                    var lf = a.GetBoneTransform(HumanBodyBones.LeftFoot); var rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
                    if (lf == null || rf == null) continue;
                    var lt = a.GetBoneTransform(HumanBodyBones.LeftToes) ?? lf; var rt = a.GetBoneTransform(HumanBodyBones.RightToes) ?? rf;
                    // (Each ball against the ground under it: the one nearer it is the foot he stands on.)
                    float sole = f.BallSole * Mathf.Max(0.1f, f.transform.lossyScale.y);
                    float leftOver = lt.position.y - sole - army.FloorAtWorld(lt.position), rightOver = rt.position.y - sole - army.FloorAtWorld(rt.position);
                    var now = new Sample
                    {
                        Root = f.transform.position, Left = lf.position, Right = rf.position, LeftToe = lt.position, RightToe = rt.position,
                        LeftDown = leftOver <= rightOver, BallOver = Mathf.Min(leftOver, rightOver),
                        Yaw = f.transform.eulerAngles.y, Body = a.transform.eulerAngles.y, Posture = (int)m.Posture,
                    };
                    if (prev.TryGetValue(i, out var p) && p.Posture == now.Posture)
                    {
                        Vector3 step = now.Root - p.Root; step.y = 0;
                        float speed = step.magnitude / dt;
                        if (speed < 8f)                 // not a jump in time or a new match
                        {
                            float slid = 0;
                            if (now.LeftDown == p.LeftDown && now.BallOver < 0.06f && p.BallOver < 0.06f)
                            {
                                Vector3 foot = now.LeftDown ? now.LeftToe - p.LeftToe : now.RightToe - p.RightToe;
                                foot.y = 0;
                                slid = foot.magnitude;
                            }
                            float along = speed < 0.1f ? 0f : Vector3.Dot(step.normalized, Quaternion.Euler(0, now.Yaw, 0) * Vector3.forward);
                            string gait = speed < 0.1f ? "at rest" : along > 0.5f ? "forward" : along < -0.5f ? "backward" : "sideways";
                            var info = a.GetCurrentAnimatorStateInfo(0);
                            string state = a.IsInTransition(0) ? "changing state"
                                : info.IsName("Stand") ? "Stand" : info.IsName("Crouch") ? "Crouch" : info.IsName("Prone") ? "Prone"
                                : info.IsName("Side") ? "Side" : info.IsName("Prone turn") ? "Prone turn" : "between postures";
                            if (state == "Side") inSide += dt;
                            if (state == "Prone turn") inProneTurn += dt;
                            if (Mathf.Abs(f.Turning) >= SoldierFigure.ProneTurnFrom) toldTurn += dt;
                            if (f.Sideways != 0f) toldAcross += dt;
                            string key = $"{(Posture)now.Posture,-8} {gait,-8} {state}";
                            skate[key] = skate.GetValueOrDefault(key) + slid;
                            seconds[key] = seconds.GetValueOrDefault(key) + dt;
                            moved[key] = moved.GetValueOrDefault(key) + step.magnitude;
                            param[key] = param.GetValueOrDefault(key) + Mathf.Abs(a.GetFloat("Speed")) * dt;
                            manSeconds += dt;
                            // Over a parapet he is carried: that is not a gait, and not a slide. The crossing used to be
                            // a clip on the React layer and was found by its name; it is the figure's own lean and hand
                            // on the lip now (§12.89, SoldierFigure.Mantle), so ClimbAt is what says he is on it. Found
                            // by the name alone, this read 0.0 climbing man-seconds once the clip went, and the crossings
                            // fell into the gliding above instead: the knoll went from 2.0% to 2.7% on a change that
                            // never touched a man who was not crossing a trench.
                            int react = a.GetLayerIndex("React");
                            if (f.ClimbAt >= 0f || (react >= 0 && (a.GetCurrentAnimatorStateInfo(react).IsName("Climb in") || a.GetCurrentAnimatorStateInfo(react).IsName("Climb out"))))
                            {
                                climbing += dt;
                                prev[i] = now;
                                continue;
                            }
                            // His feet against the ground under them: the lower of the two, by its sole's lowest point (under his heel or
                            // under the ball of his foot, by his body's own heights over its sole), on his feet or a knee, not up a post or
                            // in the river.
                            if (feet != null && now.Posture <= 1 && m.High < 0.05 && m.Climb == 0 && !Water.In(st, m))
                            {
                                float size = Mathf.Max(0.1f, f.transform.lossyScale.y);
                                float gap = float.MaxValue;
                                foreach (var (ankle, toe) in new[] { (now.Left, now.LeftToe), (now.Right, now.RightToe) })
                                {
                                    var heel = ankle + Vector3.down * (f.AnkleSole * size);
                                    var ball = toe + Vector3.down * (f.BallSole * size);
                                    gap = Mathf.Min(gap, Mathf.Min(heel.y - army.FloorAtWorld(heel), ball.y - army.FloorAtWorld(ball)));
                                }
                                var ground = Root.Ground;
                                double gx = ground.HeightAt(m.X + 0.5, m.Z) - ground.HeightAt(m.X - 0.5, m.Z), gz = ground.HeightAt(m.X, m.Z + 0.5) - ground.HeightAt(m.X, m.Z - 0.5);
                                float grade = (float)System.Math.Sqrt(gx * gx + gz * gz);
                                int k = grade < 0.08f ? 0 : grade < 0.25f ? 1 : 2;
                                feet.Seconds[k] += dt;
                                feet.Gap[k].Add(gap);
                                if (gap < -0.03f) feet.In[k] += dt;
                                if (speed < 0.1f) { feet.AtRest[k] += dt; if (gap > 0.04f) feet.Above[k] += dt; }
                                feet.Watched += dt;
                                if (f.FeetPlaced) feet.Placed += dt;
                            }
                            float spin = Mathf.Abs(Mathf.DeltaAngle(p.Body, now.Body)) / dt;
                            // (One sample in ten: a man lies still for a long time.)
                            if (now.Posture == (int)Posture.Prone && state == "Prone" && speed < 0.1f && (frame + i) % 10 == 0)
                                faceUp.Add(Mathf.Asin(Mathf.Clamp(f.Facing.y, -1f, 1f)) * Mathf.Rad2Deg);
                            // (Turning with his legs still is the slide; stepping round, his legs go with it.)
                            if (speed < 0.1f && spin > 30f)
                            {
                                if (Mathf.Abs(a.GetFloat("Speed")) > 0.3f) stepped += dt;
                                else
                                {
                                    turning += dt; turned += spin * dt; turnSlide += slid;
                                    if (state == "Prone turn") turnShuffled += dt;
                                    if (now.Posture == 2)
                                    {
                                        turnRate.Add(spin);
                                        if (f.ProneTurnRates.Length == 2) turnHasClips += dt;
                                        if (Mathf.Abs(f.Turning) >= SoldierFigure.ProneTurnFrom) turnTold += dt;
                                        if (f.Rested) turnRested += dt;
                                        turnTellsAt.Add(Mathf.Abs(f.Turning)); turnSwungAt.Add(Mathf.Abs(f.Swung));
                                        // The same frames read off the figure he is drawn as, not the rig inside him.
                                        turnBodyAt.Add(spin);
                                        turnYawAt.Add(Mathf.Abs(Mathf.DeltaAngle(p.Yaw, now.Yaw)) / dt);
                                        if (a.GetBool("ProneTurn")) turnFlagged += dt;
                                    }
                                    turnFor[Mathf.Clamp(now.Posture, 0, 2)] += dt;
                                    slideFor[Mathf.Clamp(now.Posture, 0, 2)] += slid;
                                }
                            }
                            if (speed >= 0.05f && speed < 0.4f && Mathf.Abs(a.GetFloat("Speed")) < 0.05f) { drifting += dt; drift += speed * dt; }
                            if (now.Posture == (int)Posture.Standing && info.IsName("Stand") && a.GetFloat("Speed") > 0f
                                && speed >= SoldierFigure.MarchBelow && speed <= SoldierFigure.RunFrom)
                                cadence.Add(a.GetFloat("SpeedScale"));
                            // What his legs are doing: the gait's own speed as it is played, in a gait; nothing between postures.
                            bool gaited = info.IsName("Stand") || info.IsName("Crouch") || info.IsName("Prone");
                            // (The figure says it: each man has his own walk now, at its own stride, and the Animator's Speed is
                            // only where that walk sits in the blend.)
                            float legs = gaited ? f.Legs : 0f;
                            travelled += step.magnitude;
                            // (Past a quarter of a metre a second: a gait a little fast or slow for the ground is not a slide.)
                            // (Not while he steps round to face his man: that is legs going with nothing to carry.)
                            if (spin <= 30f) carried += Mathf.Max(0f, Mathf.Abs(speed - legs) - 0.25f) * dt;
                            if (speed >= 0.1f)
                            {
                                travelling += dt;
                                // A sapper coming up bent double is the one man who travels off his feet, and he has a gait for it.
                                // (Up a hill he is slower than 0.8 m/s, and his legs go as slowly: LZ X-Ray's knoll.)
                                if (now.Posture != 0 && !(now.Posture == 1 && state == "Crouch" && along > 0.5f && st.Squads[m.Squad].Reach <= Tune.Stalks
                                                          && (speed > 0.8f || (legs > 0.25f && Mathf.Abs(speed - legs) < 0.25f))))
                                {
                                    gliding += dt;
                                    var q = st.Squads[m.Squad];
                                    var (sx, sz) = Root.Driver.Position(i);
                                    var simNow = new Vector2((float)sx, (float)sz);
                                    float simSpeed = simWas.TryGetValue(i, out var sw) ? (simNow - sw).magnitude / dt : -1f;
                                    string sim = simSpeed < 0f ? "sim ?" : simSpeed < 0.05f ? "sim still" : simSpeed < 0.4f ? "sim slow" : "sim going";
                                    // (Which of the view's own moves carried him: put aside from the others or out of a wall (PutAside),
                                    // or laid on the ground (Laid, slid and turned about his body), each across the ground only.)
                                    var paNow = army.PutAside(i, true); var ldNow = army.Laid(i); ldNow.y = 0f;
                                    string by = "";
                                    if (asideWas.TryGetValue(i, out var aw))
                                    {
                                        float asideSp = (new Vector2(paNow.x, paNow.y) - new Vector2(aw.x, aw.z)).magnitude / dt;
                                        float laidSp = (ldNow - layWas[i]).magnitude / dt;
                                        by = asideSp < 0.05f && laidSp < 0.05f ? "view: nothing" : asideSp >= laidSp ? "view: put aside" : "view: laid";
                                    }
                                    glideSim[sim + ", " + by] = glideSim.GetValueOrDefault(sim + ", " + by) + dt;
                                    string why = $"{sim,-9} {(Posture)now.Posture,-8} {gait,-8} {state,-16} {q.Card,-12} {q.Task,-10} {(speed < 0.4f ? "slow" : speed < 0.8f ? "walk" : "fast"),-4} legs {(legs < 0.1f ? "still" : "going")}";
                                    glideBy[why] = glideBy.GetValueOrDefault(why) + dt;
                                }
                                else if (along <= 0.5f) { crabbing += dt; crabFor[Mathf.Clamp(now.Posture, 0, 2)] += dt; crabAt.Add(speed); if (state == "Side") crabStepped += dt;
                                    if (f.Sideways != 0f) crabOffered += dt;
                                    if (along < 0.3f)
                                    {
                                        crabSharp += dt;
                                        if (f.SideWant == 0f) crabNotGoing += dt;
                                        else { crabWant.Add(Mathf.Abs(f.SideWant)); if (f.SideCarry > 0f) crabRatio.Add(Mathf.Abs(f.SideWant) / f.SideCarry); }
                                    } }
                            }
                            else if (state == "Stand" || state == "Crouch")
                            {
                                atRest += dt;
                                // (Stepping round to face his man is not walking on the spot.)
                                if (Mathf.Abs(a.GetFloat("Speed")) > 0.3f && spin <= 30f) onTheSpot += dt;
                            }
                        }
                    }
                    { var (wx, wz) = Root.Driver.Position(i); simWas[i] = new Vector2((float)wx, (float)wz);
                      var pa = army.PutAside(i, m.Alive); asideWas[i] = new Vector3(pa.x, 0f, pa.y); var ld = army.Laid(i); ld.y = 0f; layWas[i] = ld; }
                    prev[i] = now;
                }
                // Keep the camera on the fight, so what is measured is what would be watched.
                if (frame % 120 == 0)
                {
                    var live = st.Men.Where(x => x.Alive).ToList();
                    if (live.Count > 0) Root.CameraRig.Focus((float)live.Average(x => x.X), instant: true);
                }
            }
            Time.captureFramerate = was;
            army.StepAll = false;

            var lines = new List<string>
            {
                $"motion audit: {manSeconds:F0} man-seconds to tick {st.Tick}, {travelling:F0} of them travelling",
                $"  gliding (travelling on a knee or flat)        {gliding:F1} man-seconds, {100 * gliding / Mathf.Max(1, travelling):F1}% of travelling",
                $"    by the simulation's own pace and the view's putting aside:"
                    + string.Concat(glideSim.OrderByDescending(kv => kv.Value).Select(kv => $"\n      {kv.Key,-40} {kv.Value:F1} s")),
                $"    by posture, gait, state, card, task, pace and legs (the largest ten): "
                    + string.Concat(glideBy.OrderByDescending(kv => kv.Value).Take(10).Select(kv => $"\n      {kv.Key}  {kv.Value:F1} s")),
                $"  crabbing (travelling sideways or backwards)   {crabbing:F1} man-seconds, {100 * crabbing / Mathf.Max(1, travelling):F1}% of travelling"
                    + $"  — standing {crabFor[0]:F1}, crouched {crabFor[1]:F1}, prone {crabFor[2]:F1}",
                $"    and how fast he goes while he does it            {Middle(crabAt):F2} m/s at the middle, {Middle(crabAt, 0.05f):F2} and {Middle(crabAt, 0.95f):F2} at the ends, of {crabAt.Count} samples",
                $"    of it, over 72 degrees off his front at all     {crabSharp:F1} man-seconds, {100 * crabSharp / Mathf.Max(0.01f, crabbing):F0}% (under that the view leaves him his walk)",
                $"      of that, he was not being walked anywhere     {crabNotGoing:F1} man-seconds ({100 * crabNotGoing / Mathf.Max(0.01f, crabSharp):F0}% of it) — no gait to replace",
                $"      and where he was, the view wanted               {Middle(crabWant):F2} m/s across at the middle, {Middle(crabWant, 0.95f):F2} at the top, of {crabWant.Count} samples",
                $"      which is this much of what the clip carries     {Middle(crabRatio):F2} at the middle, {Middle(crabRatio, 0.05f):F2} and {Middle(crabRatio, 0.95f):F2} at the ends (taken between {SoldierFigure.ScaleFloor:F2} and {SoldierFigure.ScaleCeiling:F2})",
                $"    of it, the view offered him a side step for      {crabOffered:F1} man-seconds, {100 * crabOffered / Mathf.Max(0.01f, crabbing):F0}%",
                $"    of it, on his own side step rather than his walk {crabStepped:F1} man-seconds, {100 * crabStepped / Mathf.Max(0.01f, crabbing):F0}%",
                $"  crowded (on his feet or a knee, the nearest other)  at rest {uprightRest:F0} man-seconds: within 0.5 m {100 * closeRest / Mathf.Max(1, uprightRest):F1}%, within {ArmyView.KeepApart:F1} m {100 * apartRest / Mathf.Max(1, uprightRest):F1}%; on the move {uprightGoing:F0}: within 0.5 m {100 * closeGoing / Mathf.Max(1, uprightGoing):F1}%",
                $"  walking on the spot (at rest, legs going)     {onTheSpot:F1} man-seconds, {100 * onTheSpot / Mathf.Max(1, atRest):F1}% of standing or kneeling at rest",
                $"  carried (ground covered without the legs)     {carried:F0} m of {travelled:F0} m travelled, {100 * carried / Mathf.Max(1, travelled):F1}%",
                $"  climbing (into a trench or out of one)        {climbing:F1} man-seconds, not counted above",
                $"  the two states added for the new clips       Side {inSide:F1} man-seconds (the view asked for it {toldAcross:F1}), "
                    + $"Prone turn {inProneTurn:F1} (asked {toldTurn:F1}), of {manSeconds:F0} man-seconds in all",
                $"  turned on his heels (over 30 deg/s, legs still) {turning:F1} man-seconds, {turned:F0} degrees, the planted foot sliding {100 * turnSlide:F0} cm",
                $"    of that, by his posture                     standing {turnFor[0]:F1} s / {100 * slideFor[0]:F0} cm, crouched {turnFor[1]:F1} s / {100 * slideFor[1]:F0} cm, prone {turnFor[2]:F1} s / {100 * slideFor[2]:F0} cm",
                $"      he has the pair of clips for               {turnHasClips:F1} man-seconds",
                $"      the rig's own y, which this is counted from {Middle(turnBodyAt):F0} deg/s at the middle, {Middle(turnBodyAt, 0.95f):F0} at the top",
                $"      the figure's y, the way he is really drawn  {Middle(turnYawAt):F0} deg/s at the middle, {Middle(turnYawAt, 0.95f):F0} at the top",
                $"      the view had him still (not walked)        {turnRested:F1} man-seconds",
                $"      the yaw the view moved him through        {Middle(turnSwungAt):F0} deg/s at the middle, {Middle(turnSwungAt, 0.95f):F0} at the top",
                $"      what it handed the figure as a turn        {Middle(turnTellsAt):F0} deg/s at the middle, {Middle(turnTellsAt, 0.95f):F0} at the top",
                $"      the view told him he was turning           {turnTold:F1} man-seconds",
                $"      the Animator was flagged for it            {turnFlagged:F1} man-seconds",
                $"    of it, on his own shuffle round rather than a crawl {turnShuffled:F1} man-seconds, {100 * turnShuffled / Mathf.Max(0.01f, turning):F0}%",
                $"    and how fast he is turned while he lies     {Middle(turnRate):F0} deg/s at the middle, {Middle(turnRate, 0.95f):F0} at the top, of {turnRate.Count} samples",
                $"  stepping round where he stands                {stepped:F1} man-seconds",
                $"  drifting (0.05 to 0.4 m/s, legs still)        {drifting:F1} man-seconds, {drift * 100:F0} cm",
                $"  barrel off the round's way when he fires      {Middle(offAim):F1} degrees at the middle, {Middle(offAim, 0.9f):F1} at nine in ten, of {offAim.Count} shots (across {Middle(offTurn):F1}, up and down {Middle(offLift):F1})",
                $"    standing {Middle(offBy[(int)Posture.Standing]):F1} ({offBy[(int)Posture.Standing].Count}), on a knee {Middle(offBy[(int)Posture.Crouched]):F1} ({offBy[(int)Posture.Crouched].Count}), flat {Middle(offBy[(int)Posture.Prone]):F1} ({offBy[(int)Posture.Prone].Count})",
                $"  a man lying flat at rest has his face          {Middle(faceUp):F0} degrees above the level at the middle, {Middle(faceUp, 0.1f):F0} at the lowest tenth, of {faceUp.Count} looks",
                $"  his walk played at, against its own cadence    {Middle(cadence):F2} at the middle, {Middle(cadence, 0.05f):F2} and {Middle(cadence, 0.95f):F2} at the ends; "
                    + $"{100f * cadence.Count(c => c < SoldierFigure.PaceTakeLow || c > SoldierFigure.PaceTakeHigh) / Mathf.Max(1, cadence.Count):F0}% outside "
                    + $"{SoldierFigure.PaceTakeLow:F2}-{SoldierFigure.PaceTakeHigh:F2}, of {cadence.Count} samples between the march and the run",
                "  posture  gait     state                 man-seconds   moving m/s   planted foot cm/s   Speed",
            };
            foreach (var kv in seconds.OrderByDescending(k => k.Value))
                lines.Add($"  {kv.Key,-40} {kv.Value,9:F0} {moved[kv.Key] / kv.Value,12:F2} {100 * skate[kv.Key] / kv.Value,14:F0} {param[kv.Key] / kv.Value,12:F2}");
            if (feet != null)
            {
                lines.Add($"  feet against the ground under them ({(ArmyView.NoFeet ? "where the clips have them" : "put on it")}; {100 * feet.Placed / Mathf.Max(1, feet.Watched):F0}% of {feet.Watched:F0} man-seconds put on it by his legs):");
                lines.Add("    ground                      man-seconds   in it (over 3 cm)   above it at rest (over 4 cm)   the lower foot, middle and deepest tenth cm");
                for (int k = 0; k < 3; k++)
                    lines.Add($"    {Feet.Grounds[k],-26} {feet.Seconds[k],11:F0} {100 * feet.InShare(k),17:F1}% {100 * feet.AboveShare(k),27:F1}% {100 * Middle(feet.Gap[k]),20:F1} {100 * Middle(feet.Gap[k], 0.1f),8:F1}");
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllLines(log, lines);
            foreach (var l in lines.Take(12)) Debug.Log("[LOV] " + l);
            if (feet != null) foreach (var l in lines.Skip(lines.Count - 5)) Debug.Log("[LOV] " + l);
            if (!check) yield break;

            Assert.Greater(manSeconds, 600, "hardly anyone was watched");
            Assert.Less(gliding / Mathf.Max(1, travelling), glideMost, $"men are travelling on a knee or flat (see {log})");
            Assert.Less(crabbing / Mathf.Max(1, travelling), 0.06f, $"men are travelling sideways or backwards to their facing (see {log})");
            Assert.Less(onTheSpot / Mathf.Max(1, atRest), 0.03f, $"men at rest are walking on the spot (see {log})");
            // (It was 4.9% before the drawn men followed the simulation's instead of being put where it had them.)
            Assert.Less(carried / Mathf.Max(1, travelled), 0.02f, $"men are being carried over ground their legs do not cover (see {log})");
        }

        /// <summary>The value a share of the way up a list (the middle, by default); nothing in it, nothing.</summary>
        private static float Middle(List<float> of, float share = 0.5f)
        {
            if (of.Count == 0) return 0f;
            var sorted = of.OrderBy(x => x).ToList();
            return sorted[Mathf.Clamp(Mathf.FloorToInt(share * sorted.Count), 0, sorted.Count - 1)];
        }
    }
}
