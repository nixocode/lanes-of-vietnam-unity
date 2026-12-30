using UnityEngine;
using UnityEngine.Rendering;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// One man's body (PLAN §12.3): a skinned soldier on a Humanoid avatar,
    /// so Mixamo's clips and the interim ones (tools/blender/soldier_rig.py)
    /// play on both sides' bodies. ArmyView drives it from the simulation,
    /// every frame, and nothing here keeps its own time: the Animator is
    /// stepped by hand, by match time, so a paused match is a still one, 3x
    /// is three times as fast, and a capture that fast-forwards arrives
    /// settled.
    ///
    /// After each step, two things the clips cannot know:
    ///   recoil     each shot kicks the chest (and with it the arms and the
    ///              rifle) back a few degrees, gone in a tenth of a second;
    ///   the rifle  in Mixamo's clips, in the grip their men hold it with,
    ///              fixed to the right hand (learned from one clip); in the
    ///              interim clips, laid along the line from the right wrist to the left,
    ///              upright, seated at the right hand, as a rifle held in two
    ///              hands is. Rigid on the right hand it kept the old rig's
    ///              grip, and Mixamo's men, who hold theirs naturally, aimed
    ///              it at the ground; and IK pulling the left hand to the old
    ///              grip twisted the wrist into torn skin. When the hands are
    ///              apart (a man knocked off his feet) it rides on the right
    ///              hand as it last lay.
    /// When he falls his rifle leaves his hand and lies beside him; once he is
    /// still, his pose is baked into a plain mesh, so a field of bodies costs
    /// no skinning.
    /// </summary>
    public sealed class SoldierFigure : MonoBehaviour
    {
        /// <summary>The body he was made from (the prefab's name, soldier_us_a...), for a trace to find a man by his body.</summary>
        [System.NonSerialized] public string Kind;
        public Animator Animator;
        public SkinnedMeshRenderer Body;
        public Renderer Rifle;
        public Transform GripL, Muzzle;
        public Transform HandR, HandL, Chest, LowerArmR, LowerArmL, Hips;
        /// <summary>From a knee he throws with his left hand (the clip is played left for right, so his rifle hand keeps the rifle): the grenade is drawn in that one.</summary>
        public bool KneelThrowLeft;
        /// <summary>His head and neck, and which way his face points in the head's own space (SoldierBuilder, from the bind pose).</summary>
        public Transform Head, Neck;
        /// <summary>
        /// The radio man's kit (tools/blender/radio_import.py: a PRC-77, sourced, its antenna and handset built): the set
        /// he carries on his back, the handset he talks into, their material; and whether his controller has the
        /// handset to the ear (the "Radio" layer: his left arm and his head, over whatever else he is doing).
        /// </summary>
        public Mesh RadioSet, Handset;
        public Material RadioMaterial;
        public bool Radios;
        /// <summary>The set's middle behind his chest bone, and above it, metres: high on his back, between the shoulder blades, as on its frame.</summary>
        public const float RadioBehind = 0.16f, RadioUp = 0.2f;
        public Vector3 HeadForward = Vector3.forward;
        /// <summary>Which way is up the head, in the head's own space (SoldierBuilder, from the bind pose): his skull's middle is HeadMiddle up it from the joint.</summary>
        public Vector3 HeadUp = Vector3.up;
        /// <summary>How far his skull's middle is above the head's joint, at the top of his neck (metres at the clips' own size).</summary>
        public const float HeadMiddle = 0.09f;
        /// <summary>Where his body is (his hips), which a fall can carry a metre or two from where the sim has him.</summary>
        public Vector3 Centre { get; private set; }
        /// <summary>In the rifle's own space, from the bind pose: where each wrist holds it, and which way is up.</summary>
        public Vector3 RifleGripR, RifleGripL, RifleUp = Vector3.up;
        /// <summary>For the tests: how far each hand (its wrist, where the gun is laid from) is off the gun's grip it goes on,
        /// metres: the right off GripR, the left's palm off GripL (PLAN §12.130, §12.174).</summary>
        public (float right, float left) HandsOffGun()
        {
            if (Rifle == null || HandR == null || HandL == null) return (0f, 0f);
            var r = Rifle.transform;
            return ((HandR.position - r.TransformPoint(RifleGripR)).magnitude, (HandL.position + PalmAcross(HandL.rotation) - r.TransformPoint(RifleGripL)).magnitude);
        }
        /// <summary>
        /// How his left hand is turned on the line from his right wrist to his left when he aims (learned by
        /// SoldierBuilder from the aiming clip, in the frame of that line and the world's up): at rest it is held so
        /// on his gun's fore-end (ReachLeft).
        /// </summary>
        public Quaternion LeftOnLine = Quaternion.identity;
        public bool LeftLearned;
        /// <summary>The rifle's place in the right hand in Mixamo's clips (learned by SoldierBuilder).</summary>
        public Vector3 RifleInHandPos;
        public Quaternion RifleInHandRot = Quaternion.identity;
        /// <summary>
        /// A weapon he can carry (tools/blender/weapons.py): its mesh, and in its
        /// own space where the two wrists hold it, which way is up and where the
        /// muzzle is; and its place in the right hand in Mixamo's clips.
        /// </summary>
        [System.Serializable]
        public struct Carried
        {
            public string Name;
            public Mesh Mesh;
            /// <summary>What it wears, if not the material the weapons built here share: the sourced weapons' atlas.</summary>
            public Material Material;
            public Vector3 GripR, GripL, Up, Muzzle, InHandPos;
            public Quaternion InHandRot;
        }

        /// <summary>Every weapon there is (SoldierBuilder fills it), and the material they share.</summary>
        public Carried[] Arms = new Carried[0];
        public Material ArmsMaterial;
        /// <summary>What he has in his hands now.</summary>
        public string Carrying { get; private set; } = "";

        /// <summary>Put a weapon in his hands, by name ("m16", "ak", "m60", ...). False if there is no such weapon.</summary>
        public bool Carry(string weapon)
        {
            if (weapon == Carrying) return true;
            for (int i = 0; i < Arms.Length; i++)
            {
                if (Arms[i].Name != weapon || Rifle == null) continue;
                var a = Arms[i];
                Rifle.GetComponent<MeshFilter>().sharedMesh = a.Mesh;
                if (a.Material != null) Rifle.sharedMaterial = a.Material;
                else if (ArmsMaterial != null) Rifle.sharedMaterial = ArmsMaterial;
                RifleGripR = a.GripR; RifleGripL = a.GripL; RifleUp = a.Up;
                RifleInHandPos = a.InHandPos; RifleInHandRot = a.InHandRot;
                if (Muzzle != null) Muzzle.localPosition = a.Muzzle;
                Carrying = weapon;
                return true;
            }
            return false;
        }

        /// <summary>Which postures play Mixamo's clips (the rest are interim, held on the two-hand line).</summary>
        public bool MixamoStand, MixamoCrouch, MixamoProne;
        /// <summary>Degrees he turns into his aim, standing, kneeling, prone (measured by SoldierBuilder), so the rifle points where he faces.</summary>
        public Vector3 AimTurn;
        /// <summary>
        /// The most his upper body turns from where his feet point, degrees: standing, kneeling, prone.
        /// The turn into his aim and the turn to his man together; past it, his feet turn too.
        /// </summary>
        public static readonly Vector3 MaxTwist = new Vector3(70f, 62f, 38f);
        /// <summary>How fast his upper body turns, degrees a second.</summary>
        public const float TwistRate = 300f;
        private int _posture;
        private float _speed;
        /// <summary>Each gait clip's own speed, m/s: the Animator plays it faster or slower to match the man's.</summary>
        public float WalkSpeed = 1f, RunSpeed = 2.3f, CrouchSpeed = 0.8f, CrawlSpeed = 0.4f;
        /// <summary>Above this he runs; at it and below he walks (the sim's men march at 1.35, catch up at 2 and rush at 4 m/s; the clips walk at 1.8 and run at 4.5).</summary>
        public const float RunFrom = 2.6f;
        /// <summary>
        /// Each man his own walk (the owner, playtest 9: "need more walk variations"). The walks there are for the
        /// march and for the double, each at its own speed (SoldierBuilder.Marches, Doubles; none: the one walk for
        /// both), and which of each is this man's (ArmyView gives them by his number).
        /// </summary>
        public float[] MarchSpeeds = new float[0], DoubleSpeeds = new float[0];

        /// <summary>
        /// His side steps' own speeds, left then right, or empty if he has not got the pair; and how fast he is
        /// going across his front this frame, negative to his left. A man ordered sideways keeps his front to the
        /// enemy, and used to play his forward walk at 0.6 speed while he slid along it — every one of the audit's
        /// 8.1 man-seconds of crabbing, all of them standing men (§12.97).
        /// </summary>
        public float[] SideSpeeds = new float[0];
        public float Sideways;
        /// <summary>What the view worked out he was doing across his front before it decided whether a clip could
        /// carry it, and what the clip for that side carries. For the audit, to tell one refusal from another.</summary>
        public float SideWant, SideCarry;

        /// <summary>
        /// His shuffle round on his belly: the two clips' own turn rates in degrees a second, left then right, and
        /// how fast he is being turned this frame, negative to his left. He had nothing for this and was spun at
        /// 170 deg/s over a crawl played at a fifth of a metre a second — all 681 cm of the audit's planted-foot
        /// slide (§12.98). Below ProneTurnFrom he is not turning enough to be worth a clip.
        /// </summary>
        public float[] ProneTurnRates = new float[0];
        public float Turning;
        /// <summary>What the view thought of him as it drew him, for the audit: still (not walked anywhere), and the
        /// yaw it moved him through this frame whether or not it counted as a turn.</summary>
        public bool Rested; public float Swung;
        public const float ProneTurnFrom = 12f, ProneScaleCeiling = 2.4f;

        /// <summary>
        /// How far from its own cadence any clip may be played before its feet are past saving: the floor and the
        /// ceiling of the SpeedScale clamp below. A side step is only taken inside them (ArmyView), since past them
        /// his feet slide anyway and the forward walk they replace is the better lie. Measured (§12.97): the crab
        /// runs 0.29 m/s at the middle and the two clips carry 0.24 and 0.39, so its middle fits and its fast tail
        /// keeps the walk.
        /// </summary>
        public const float ScaleFloor = 0.5f, ScaleCeiling = 1.8f;
        public int Gait, Pace;
        /// <summary>Seconds he takes to go from his first march to his last; and where he is between them.</summary>
        public const float GaitEase = 0.6f;
        private float _march = -1f;
        /// <summary>The stride of the march he is on, or between the two he is changing over.</summary>
        private float MarchStride()
        {
            float at = Mathf.Clamp(_march < 0f ? Gait : _march, 0, MarchSpeeds.Length - 1);
            int a = (int)at, b = Mathf.Min(a + 1, MarchSpeeds.Length - 1);
            return Mathf.Lerp(MarchSpeeds[a], MarchSpeeds[b], at - a);
        }

        /// <summary>
        /// Which of his walks he is on, and whether he has stood still since he chose it. His id chooses (Pace), but
        /// only among the walks that will play near their own cadence at the speed he is actually going: the three on
        /// hand run at 1.60, 2.37 and 2.65 m/s and the band between the march and the run is 1.5 to 2.6, so a walk
        /// chosen by his id alone — which is what this was — is played at anything from 0.57 to 1.62 of its own speed.
        /// Two men in three were in slow motion at a slow march and one in three scurried at the top of the band
        /// (PLAN §12.95). He chooses as he steps off and keeps it while he walks, because the gaits are not blended
        /// (see Step: a blend of two agrees with neither's feet); only a walk gone badly wrong is swapped under him.
        /// </summary>
        private int _walk = -1;
        private bool _stood = true;
        public const float PaceTakeLow = 0.85f, PaceTakeHigh = 1.25f, PaceKeepLow = 0.80f, PaceKeepHigh = 1.28f;

        /// <summary>The walk to play at this speed: his own if it is near enough, else the next of his that is, else the nearest.</summary>
        private int Walk(float speed, float size)
        {
            int n = DoubleSpeeds.Length;
            float Rate(int i) => speed / Mathf.Max(0.05f, DoubleSpeeds[i] * size);
            if (n <= 1) return 0;
            if (_walk >= 0 && _walk < n && !_stood)
            {
                float r = Rate(_walk);
                if (r >= PaceKeepLow && r <= PaceKeepHigh) return _walk;
            }
            _stood = false;
            // His own first, then round the rest, so two men at one speed with two walks to choose from do not
            // both take the same one.
            for (int k = 0; k < n; k++)
            {
                int i = (Mathf.Clamp(Pace, 0, n - 1) + k) % n;
                float r = Rate(i);
                if (r >= PaceTakeLow && r <= PaceTakeHigh) return i;
            }
            int best = 0; float off = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                float d = Mathf.Abs(Rate(i) - 1f);
                if (d < off) { off = d; best = i; }
            }
            return best;
        }
        /// <summary>The crawl backwards' own speed (0: he has none, and crawls only forwards).</summary>
        public float CrawlBackSpeed;
        /// <summary>The ground's grade the way he is going, metres up a metre along (down is negative): ArmyView's, each frame.</summary>
        public float Grade;
        /// <summary>The ground his legs are covering now, m/s: his gait's own speed as it is being played (the motion audit holds it to the ground he covers).</summary>
        public float Legs { get; private set; }

        /// <summary>
        /// The floor under a point of him, in the world (ArmyView sets it: the ground, or a bridge's deck he is on): each
        /// foot is put on it (PlaceFeet). Null: his feet are where his clip has them, on the level he stands at.
        /// </summary>
        public System.Func<Vector3, float> FloorAt;

        /// <summary>Going over a trench's lip, as ArmyView drives it: how far across he is, 0 to 1, or below 0 for none.</summary>
        public float ClimbAt = -1f;
        /// <summary>Down into the trench, rather than up out of it.</summary>
        public bool ClimbDown;
        /// <summary>Are his feet put on the ground one by one this pose (ArmyView: near enough the lens to be seen; alive, on the ground, on his feet or a knee)?</summary>
        public bool PlaceFeetOn;
        /// <summary>Did the last pose put his feet on the ground (ArmyView then does not lift him for them as well: Rest)?</summary>
        public bool FeetPlaced { get; private set; }
        /// <summary>The way he is going over the ground, in the world, level and of length 1 (ArmyView); zero at rest.</summary>
        public Vector3 Going;
        /// <summary>His stride as drawn, against his clip's own: drawn in going up or down a slope (Step), 1 on the level.</summary>
        public float Stride => _stride;
        /// <summary>How far his hips are let down for the lower foot he stands on, metres (PlaceFeet).</summary>
        public float Drop => _drop;
        /// <summary>How far he leans into the slope he is on, degrees (forward up a hill, back down one).</summary>
        public float Into => _into;
        /// <summary>
        /// On a slope (§12.87) a man shortens his step more than he slows his feet: of a change of pace there, his feet
        /// take this share (as powers: the clip is played at the pace's ratio to this power) and his stride the rest, as
        /// far as StrideMin and StrideMax. On the level his clip alone takes it, as before. The share is reached by
        /// SlopeFull of grade, from nothing at SlopeFrom.
        /// </summary>
        public const float CadenceShare = 0.4f, StrideMin = 0.7f, StrideMax = 1.3f, SlopeFrom = 0.05f, SlopeFull = 0.2f;
        /// <summary>And on a slope his stride is shorter for its steepness, by this much a unit of grade (to a grade of half), his feet quicker for it.</summary>
        public const float StrideGrade = 0.4f;
        /// <summary>How far he leans into a slope, degrees a unit of grade: up it (as far as a grade of LeanUpTo), down it (as far as LeanDownTo), at LeanRate a second.</summary>
        public const float LeanUp = 40f, LeanUpTo = 0.55f, LeanDown = 12f, LeanDownTo = 0.35f, LeanRate = 40f;
        /// <summary>
        /// His ankle and the ball of his foot over the sole of his boot, or his sandal (his body's own, metres at the clips'
        /// own size: SoldierBuilder measures them from the mesh). The clips were made for other men's feet and stand his
        /// three centimetres into the level: his feet are put on the ground by these, so that the sole is on it.
        /// </summary>
        public float AnkleSole = 0.099f, BallSole = 0.034f;
        /// <summary>
        /// How far over its sole's height his ankle is still taken to be on the ground (the more, the less it lets his hips
        /// down); the most his hips are let down (metres at the clips' own size).
        /// </summary>
        public const float AnkleLifted = 0.07f, MostDrop = 0.3f;
        /// <summary>How fast the height his clip holds his lower foot at over the level is followed up (it rises in a run's stride, when both feet are off the ground) and down, m/s; and below what pace he is standing still.</summary>
        public const float HeldUpRate = 0.15f, HeldDownRate = 1f, StillBelow = 0.1f;
        private Transform _calfL, _calfR, _footL, _footR, _toeL, _toeR;
        private float _drop, _stride = 1f, _strideWant = 1f, _into, _poseDt, _held0, _still;
        private bool _back;
        /// <summary>
        /// Below this he is on the march, from it at the double (the simulation's men march at 0.95 to 1.25 m/s and
        /// go at 1.9 in contact); and where the march sits in the Animator's blend, below the walk.
        /// </summary>
        public const float MarchBelow = 1.5f, MarchKey = 1.0f;
        public int Deaths = 2;
        /// <summary>Deaths for circumstances, where Mixamo's clips exist for them.</summary>
        public bool RunDeath, BlastDeath, CrouchDeath, ProneDeath;
        /// <summary>A second death for three of those: hit from behind at a run, thrown forward by a burst behind him, another from a knee.</summary>
        public bool RunFlatDeath, BlastForwardDeath, CrouchDeath2;
        /// <summary>Whether the controller has the death walking on with his rifle up (PLAN §12.121).</summary>
        public bool WalkDeath;
        /// <summary>Where each standing death leaves his hips along his facing, metres (SoldierBuilder.LearnFalls): which way it throws him.</summary>
        public float[] Falls = new float[0];
        /// <summary>How many clips the Animator has for a blow hand to hand (states "Melee n" from BlowFirst), and whether it has the climb into and out of a trench.</summary>
        public int Blows, BlowFirst;
        public bool Climbs;
        /// <summary>Where in its clip a blow starts (past the wind-up), and how far he is carried in behind it.</summary>
        public const float BlowFrom = 0.18f;
        /// <summary>
        /// What a man does besides walk, fire and die, each a state of the Animator's React layer started by its
        /// name (<see cref="Act"/>): knocked over by a burst that did not kill him, the dirt out of his eyes, a
        /// dodge, a second flinch from a knee, a dive to the ground, the hand signals of a man on one knee, and
        /// two ways of standing about. <see cref="Acts"/> lists those the controller has (SoldierBuilder).
        /// </summary>
        public const string BlastFall = "Blast fall", RubEyes = "Rub eyes", Dodge = "Dodge", KneelFlinch = "Flinch 1b", Dive = "Dive",
                            SignalFollow = "Signal follow", SignalStay = "Signal stay", LookAbout = "Look about", Inspect = "Inspect";
        /// <summary>
        /// The batch of 2026-12-07: a third flinch on his feet, hit at a run and walking with his rifle up (played on the
        /// move), a leader's arm sending his men on and pointing from a knee, and knocked flat by a blast, which goes on
        /// into getting up again (<see cref="GetUp"/>, a state the Animator goes to by itself).
        /// </summary>
        public const string HitStand = "Hit stand", HitRun = "Hit run", HitWalk = "Hit walk", Charge = "Charge", KneelPoint = "Kneel point",
                            KnockDown = "Knocked down", GetUp = "Get up";
        /// <summary>A grenade thrown on the run, without stopping (PLAN §12.121): <see cref="Throw"/> plays it for a man on the move.</summary>
        public const string ThrowRun = "Throw run";
        /// <summary>The acts played out on the move: everything else he stops when he has to go.</summary>
        private static bool OnTheMove(string act) => act == Dive || act == BlastFall || act == KnockDown || act == HitRun || act == HitWalk || act == ThrowRun;
        public string[] Acts = new string[0];
        /// <summary>How a man died, as the view can tell: shot, shot while running, by a blast, or shot walking on with his rifle up.</summary>
        public enum Fall { Shot, Running, Blast, Walking }
        public const int RunCode = 100, BlastCode = 101, CrouchCode = 102, ProneCode = 103, RunFlatCode = 104, BlastForwardCode = 105, Crouch2Code = 106,
                         WalkCode = 107;
        /// <summary>Added to one of those codes: the same death, left for right (SoldierBuilder makes the states).</summary>
        public const int MirroredCode = 10;
        public bool MirroredDeaths;

        /// <summary>A part of him a burst can take off: the bone it hangs from, and its skin as a plain mesh in that bone's space (SoldierBuilder.Limb).</summary>
        [System.Serializable]
        public struct Limb
        {
            public Transform Bone;
            public Mesh Mesh;
        }
        public Limb[] Limbs = new Limb[0];
        /// <summary>Each of them by the name of the bone it hangs from (SoldierBuilder): "lowerarm_l", "calf_r", "head", "upperarm_l", "thigh_r" and the rest.</summary>
        public string[] LimbNames = new string[0];

        /// <summary>
        /// How fast a death plays against its clip. Thrown by a burst, a man is down in a second, not three
        /// (the owner, playtest 9: "some are too slow, should be sped up when it's an explosion"); shot, each
        /// man falls at his own pace, a little quicker than Mixamo's.
        /// </summary>
        public const float BlastPace = 1.8f, FallPace = 1.05f, FallPaceSpread = 0.3f;
        /// <summary>Seconds a burst carries him for.</summary>
        public const float ThrownFor = 0.55f;
        private float _deathPace = 1f, _hop;
        private Vector3 _blown;
        /// <summary>A part of him that has come off: the bone it hung from (drawn down to nothing on his body), and the piece itself, flying or lying.</summary>
        private struct Off
        {
            public Transform Bone, Piece;
            public Vector3 Pace, Spin;
            public bool Flying;
            /// <summary>The middle of the piece and the way it is longest, in its own space; and how high its middle rests off the ground, metres.</summary>
            public Vector3 Mid, Long;
            public float Lift;
        }
        private readonly System.Collections.Generic.List<Off> _off = new System.Collections.Generic.List<Off>(MostOff);
        /// <summary>The most that comes off one man: a burst close by may take three parts of him.</summary>
        public const int MostOff = 3;
        private int _wounds;
        private bool AnyFlying { get { for (int k = 0; k < _off.Count; k++) if (_off[k].Flying) return true; return false; } }

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int ScaleId = Animator.StringToHash("SpeedScale"), AcrossId = Animator.StringToHash("Across");
        private static readonly int ProneTurnId = Animator.StringToHash("ProneTurn");
        private static readonly int GaitId = Animator.StringToHash("Gait");
        private static readonly int PaceId = Animator.StringToHash("Pace");
        private static readonly int PostureId = Animator.StringToHash("Posture");
        private static readonly int DeadId = Animator.StringToHash("Dead");
        private static readonly int DeathId = Animator.StringToHash("DeathIndex");
        private static readonly int HitId = Animator.StringToHash("Hit");
        private static readonly int ReloadId = Animator.StringToHash("Reload");
        private static readonly int ThrowId = Animator.StringToHash("Throw");
        private static readonly int StandState = Animator.StringToHash("Stand");
        private static readonly int ClimbInState = Animator.StringToHash("Climb in"), ClimbOutState = Animator.StringToHash("Climb out");
        private int _reactLayer = -1;

        private float _recoil, _aim, _deadFor = -1f;
        public float AimWeight => _aim;
        /// <summary>For the trace (?trace=1): his barrel's pitch and the pitch it was to be brought to, degrees, and the muzzle's height over his feet.</summary>
        public string AimTold()
        {
            var b = Bore;
            float want = _aimOn && Chest != null ? Mathf.Asin(Mathf.Clamp((_aimAt - Chest.position).normalized.y, -1f, 1f)) * Mathf.Rad2Deg : float.NaN;
            float high = Muzzle != null ? Muzzle.position.y - transform.position.y : float.NaN;
            float off = _aimOn && Muzzle != null ? Vector3.Angle(b, _aimAt - Muzzle.position) : float.NaN;
            float sh = LowerArmR != null && LowerArmR.parent != null ? LowerArmR.parent.position.y - transform.position.y : float.NaN;
            float heel = Rifle != null ? Rifle.transform.TransformPoint(HeelLocal).y - transform.position.y : float.NaN;
            return $"bore pitch {Mathf.Asin(Mathf.Clamp(b.y, -1f, 1f)) * Mathf.Rad2Deg:F1} want {want:F1} off {off:F1} muzzle {high:F2} m up, heel {heel:F2} shoulder {sh:F2} scale {transform.lossyScale.x:F2} posture {_posture} rifle on {(Rifle != null && Rifle.transform.parent != null ? Rifle.transform.parent.name : "-")}";
        }
        /// <summary>(?trace=1) The React layer's state by name, for the Shoot hook's frozen round.</summary>
        public string ReactNow
        {
            get
            {
                if (_reactLayer < 0) return "-";
                var now = Animator.GetCurrentAnimatorStateInfo(_reactLayer);
                foreach (var n in new[] { "Calm", "Hit 0", "Hit 1", "Hit 2", "Reload 0", "Reload 1", "Reload 2", "Throw 0", "Throw 1", "Throw 2" })
                    if (now.IsName(n)) return n + (Animator.IsInTransition(_reactLayer) ? "~" : "");
                foreach (var n in Acts) if (now.IsName(n)) return n;
                return "?";
            }
        }
        /// <summary>The rounds of his burst still to kick, the seconds between them and until the next; and how far a long burst has climbed, 0 to 1.</summary>
        private int _kicks;
        private float _kickGap, _kickIn, _climb;
        /// <summary>What his barrel is brought onto (a point in the world), and whether there is anything.</summary>
        private Vector3 _aimAt;
        private bool _aimOn;
        /// <summary>
        /// The most his chest turns and tips to bring his barrel onto his man once his rifle is up, degrees
        /// (standing, kneeling, prone: flat, his elbows are on the ground and his chest hardly tips); and
        /// the most the rifle itself is then turned in his hands for what is left.
        /// </summary>
        public static readonly Vector3 AimAcross = new Vector3(30f, 30f, 22f), AimLift = new Vector3(24f, 22f, 6f);
        public const float AimInHands = 9f;

        /// <summary>
        /// Where his barrel should point: the man he is firing at, or the one he is about to. His upper body
        /// turns to it (<see cref="Twist"/>) and the clip holds his rifle roughly along it, but only roughly:
        /// measured, the barrel was 19 degrees off the round's way at the middle and 44 at nine shots in ten,
        /// and never tipped up or down at all (a man firing up at the tower fired level). The rest is made up
        /// here, after the pose: his chest brings the rifle onto the point and his hands the last of it.
        /// </summary>
        public void Aim(Vector3 worldPoint, bool on = true)
        {
            _aimAt = worldPoint;
            _aimOn = on;
        }
        /// <summary>A blow hand to hand: 1 as it starts, 0 when it is over.</summary>
        private float _lunge;
        private bool _lean;
        /// <summary>Where he is looking (a point in the world) and how much of the turn he makes, 0 to 1.</summary>
        private Vector3 _lookAt;
        private float _lookWant, _look;
        /// <summary>The most his neck and head turn off the pose's own line, degrees.</summary>
        public const float MaxLook = 85f;
        /// <summary>
        /// Lying flat, the most his neck and his head tip back to bring his face up off the ground, degrees.
        /// The prone clips have his face in the dirt, and the 65 degrees that <see cref="MaxLook"/> came to in
        /// practice left it a quarter of the way down still: the owner, 2026-10-12, of a row of men lying with
        /// the crowns of their helmets to the enemy, "how could they see like that?"
        /// </summary>
        public const float ProneNeck = 34f, ProneHead = 66f;
        /// <summary>The way his face points, in the world (the motion audit holds a prone man's to the level).</summary>
        public Vector3 Facing => Head != null ? Head.rotation * HeadForward : transform.forward;

        /// <summary>
        /// What he is looking at: his target, or his front. Mixamo's prone and
        /// kneeling idles look at the ground (the owner, 2026-10-02: "heads look
        /// down when prone, make sure they are looking at what they're shooting
        /// at, unless hiding for cover"). Weight 0 leaves the clip's own head.
        /// </summary>
        public void Look(Vector3 worldPoint, float weight)
        {
            _lookAt = worldPoint;
            _lookWant = Mathf.Clamp01(weight);
        }
        /// <summary>Seconds a blow takes, and how far it carries him toward his man.</summary>
        public const float LungeSeconds = 0.42f, LungeReach = 0.55f;
        private int _aimLayer = -1;
        private bool _baked;
        private Mesh _fallen;
        /// <summary>His spine, hips up: the upper body turns on these, a share each.</summary>
        private Transform[] _spine = new Transform[0];
        private Transform _upperArmL, _upperArmR;
        private float _twist, _twistWant;

        /// <summary>
        /// Turn his upper body this far from where his feet point (degrees, as the world's yaw), toward
        /// the man he is aiming at. His feet stay planted: turned whole about his root, a man changing
        /// targets, raising his rifle or lowering it slid on the spot (the motion audit, playtest 8:
        /// 6,000 degrees in a minute and a quarter of fighting, the planted foot sliding 41 m).
        /// </summary>
        public void Twist(float degrees) => _twistWant = degrees;

        /// <summary>The most his upper body may be turned toward his man now, besides the turn into his aim.</summary>
        public float TwistRoom(int posture)
        {
            int k = Mathf.Clamp(posture, 0, 2);
            return Mathf.Max(8f, MaxTwist[k] - Mathf.Abs(AimTurn[k]));
        }

        /// <summary>Fallen, still, and a plain mesh: nothing more is to be done for him.</summary>
        public bool Baked => _baked;

        /// <summary>
        /// He is down on the ground: lying or crawling (the body layer's Prone, not on his way into it or out of it), or
        /// dead with his fall played out. (ArmyView lays a man who is down on the ground under him; going down, his hips
        /// are still over his feet.)
        /// </summary>
        public bool Down
        {
            get
            {
                if (_baked) return true;
                if (Animator == null) return false;
                // (Not while a burst still has him in the air: a short fall can be played out before he lands. Nor before his
                // fall is over: laid on the ground at 85% of it, a man killed on a knee was tilted to lie the rest of the way.)
                if (_deadFor >= 0)
                    return _deadFor > 3f || (_deadFor > Mathf.Max(1f, ThrownFor + 0.2f) && !Animator.IsInTransition(0) && Animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 0.97f);
                // (And his body down: a man getting up on one knee to throw, his legs still in the prone state, is not lying.)
                return !Animator.IsInTransition(0) && Animator.GetCurrentAnimatorStateInfo(0).IsName("Prone")
                       && (Hips == null || transform.InverseTransformPoint(Hips.position).y * transform.lossyScale.y < 0.45f);
            }
        }
        /// <summary>The kick of the round he has just fired, 1 as it goes and dying away in a twentieth of a second (for the tests).</summary>
        public float Kick => _recoil;

        /// <summary>
        /// On his feet: standing, walking or running, or in the last of getting up. Not while he is
        /// still coming up off a knee or off the ground: until he is, he has no legs to go anywhere on.
        /// </summary>
        public bool OnFeet
        {
            get
            {
                if (_baked || _deadFor >= 0) return false;
                if (Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == StandState) return true;
                return Animator.IsInTransition(0) && Animator.GetNextAnimatorStateInfo(0).shortNameHash == StandState;
            }
        }

        private void Awake()
        {
            // Stepped by hand (Step), never by Unity's clock.
            Animator.enabled = false;
            _aimLayer = Animator.GetLayerIndex("Aim");
            _reactLayer = Animator.GetLayerIndex("React");
            _radioLayer = Animator.GetLayerIndex("Radio");
            var spine = new System.Collections.Generic.List<Transform>(3);
            foreach (var b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                var t = Animator.isHuman ? Animator.GetBoneTransform(b) : null;
                if (t != null) spine.Add(t);
            }
            if (spine.Count == 0 && Chest != null) spine.Add(Chest);
            _spine = spine.ToArray();
            // His legs, for his feet on the ground (PlaceFeet).
            Transform Bone(HumanBodyBones b) => Animator.isHuman ? Animator.GetBoneTransform(b) : null;
            _upperArmL = Bone(HumanBodyBones.LeftUpperArm); _upperArmR = Bone(HumanBodyBones.RightUpperArm);
            _calfL = Bone(HumanBodyBones.LeftLowerLeg); _calfR = Bone(HumanBodyBones.RightLowerLeg);
            _footL = Bone(HumanBodyBones.LeftFoot); _footR = Bone(HumanBodyBones.RightFoot);
            _knuckleL = HandL != null ? HandL.Find("middle_01_l") : null;
            _toeL = Bone(HumanBodyBones.LeftToes) ?? _footL; _toeR = Bone(HumanBodyBones.RightToes) ?? _footR;
        }

        /// <summary>
        /// Pose the man for this frame. dt is match time since the last call (0
        /// when paused); speed is his smoothed ground speed, negative when he is
        /// stepping backwards; aiming whether he holds his rifle to the shoulder.
        /// </summary>
        public void Step(float dt, float speed, int posture, bool aiming, bool dead, int deathIndex, Fall how = Fall.Shot, float push = 0f)
        {
            if (_baked) return;
            if (dead && _deadFor < 0)
            {
                _deadFor = 0;
                Animator.SetInteger(DeathId, DeathCode(deathIndex, posture, how, push));
                Animator.SetBool(DeadId, true);
                _deathPace = how == Fall.Blast ? BlastPace : FallPace + FallPaceSpread * (deathIndex % 8) / 7f;
            }
            if (_deadFor >= 0)
            {
                _deadFor += dt;
                // Timed by his death clip, not a clock: Mixamo's falls run two to four seconds.
                var fall = Animator.GetCurrentAnimatorStateInfo(0);
                float through = Animator.IsInTransition(0) ? 0f : fall.normalizedTime;
                if ((through > 0.6f || _deadFor > 3f) && Rifle != null && Rifle.transform.parent != transform) DropRifle(deathIndex);
                // Fallen and still (and what a burst took off him landed): freeze him as a plain mesh.
                if (((through >= 1f && _deadFor > 0.6f) || _deadFor > 6f) && !AnyFlying) { Bake(); return; }
            }
            // One gait at a time, played at the rate that puts his feet down where he is going: the walk
            // or the run, the crouched walk, the crawl; never a blend of two, whose feet agree with
            // neither. (Half way between the kneeling idle and the crouched walk, which is where the
            // sim's 1.1 m/s put him, he was a kneeling man gliding: the motion audit, playtest 6.)
            // Backwards he has his own clips (standing and crouched); a crawl has none.
            // Going across his front, on his feet, with the pair of clips to do it with.
            bool across = posture == 0 && !dead && SideSpeeds.Length == 2 && Mathf.Abs(Sideways) >= 0.05f;
            bool proneTurn = posture == 2 && !dead && ProneTurnRates.Length == 2 && Mathf.Abs(Turning) >= ProneTurnFrom;
            bool back = !across && speed < 0 && (posture != 2 || CrawlBackSpeed > 0f);
            speed = across ? Mathf.Abs(Sideways) : Mathf.Abs(speed);
            float key = 0f, scale = 1f, legs = 0f;
            // Turning where he lies. Its axis is degrees a second, and his legs carry him nowhere while he does it.
            if (proneTurn)
            {
                float own = Mathf.Max(1f, ProneTurnRates[Turning < 0f ? 0 : 1]);
                key = Turning < 0f ? -own : own;
                scale = Mathf.Clamp(Mathf.Abs(Turning) / own, ScaleFloor, ProneScaleCeiling);
            }
            else if (speed >= 0.05f)
            {
                bool run = posture == 0 && speed > RunFrom && !across;
                key = posture == 2 ? (back ? CrawlBackSpeed : CrawlSpeed) : posture == 1 ? CrouchSpeed : run ? RunSpeed : WalkSpeed;
                // A crawl may run fast: the sim crawls at 0.45 m/s, Mixamo's man at 0.2. (The clips' speeds are for a
                // man of their own size: a smaller man covers less ground a stride, and plays them faster.)
                float size = Mathf.Max(0.1f, transform.lossyScale.y);
                // Walking forward: his own walk for the march or for the double, played at its own stride.
                float own = key;
                // The side step he is on, and the Speed that puts the tree exactly on it: its own speed, signed.
                if (across) { own = SideSpeeds[Sideways < 0f ? 0 : 1]; key = Sideways < 0f ? -own : own; }
                else if (posture == 0 && !run && !back)
                {
                    if (MarchSpeeds.Length > 0 && speed < MarchBelow) { key = MarchKey; own = MarchStride(); }
                    else if (DoubleSpeeds.Length > 0) own = DoubleSpeeds[_walk = Walk(speed, size)];
                }
                float ratio = speed / Mathf.Max(0.05f, own * size);
                // Up or down a slope, on his feet and going the way he faces, with his feet put on the ground (PlaceFeet
                // draws his stride in): his clip at the pace's ratio to CadenceShare's power, his stride the rest.
                float steep = posture == 0 && !back && PlaceFeetOn && FloorAt != null
                    ? Mathf.Clamp01((Mathf.Abs(Grade) - SlopeFrom) / (SlopeFull - SlopeFrom)) : 0f;
                scale = Mathf.Clamp(Mathf.Pow(ratio, Mathf.Lerp(1f, CadenceShare, steep)), ScaleFloor, posture == 2 ? 2.4f : ScaleCeiling);
                _strideWant = steep > 0f ? Mathf.Clamp(ratio / scale * (1f - StrideGrade * Mathf.Min(Mathf.Abs(Grade), 0.5f) * steep), StrideMin, StrideMax) : 1f;
                if (steep > 0f) scale = Mathf.Clamp(ratio / _strideWant, 0.5f, 1.8f);
                legs = own * size * scale * _strideWant;
            }
            else { _strideWant = 1f; _stood = true; }
            _stride = dt <= 0 ? _strideWant : Mathf.MoveTowards(_stride, _strideWant, 1.5f * dt);
            _back = back;
            _poseDt = dt;
            Legs = speed >= 0.05f ? legs * (_strideWant > 0f ? _stride / _strideWant : 1f) : 0f;
            // An act is over when the Animator is back at rest; and a man who has to go, goes: only a fall and a dive
            // are played out on the move.
            if (_act != null)
            {
                _actFor += dt;
                if (speed > 0.3f && !OnTheMove(_act)) Calm();
                else if (_actFor > 0.3f && _reactLayer >= 0 && !Animator.IsInTransition(_reactLayer) && Animator.GetCurrentAnimatorStateInfo(_reactLayer).IsName("Calm")) _act = null;
            }
            // Eased over a tenth of a second, so he goes from standing to walking and from a walk to a run, not snaps.
            float now = Animator.GetFloat(SpeedId), want = back ? -key : key;
            Animator.SetFloat(SpeedId, dt <= 0 ? want : Mathf.MoveTowards(now, want, Mathf.Max(Mathf.Abs(want - now), RunSpeed) * dt / 0.1f));
            Animator.SetBool(AcrossId, across);
            Animator.SetBool(ProneTurnId, proneTurn);
            Animator.SetFloat(ScaleId, scale);
            // (From one march to another over GaitEase: set at once, his arms went from the rifle at his waist to the rifle at his
            // shoulder between two frames, PLAN §12.183.)
            float march = Mathf.Clamp(Gait, 0, Mathf.Max(0, MarchSpeeds.Length - 1));
            _march = dt <= 0 || _march < 0f ? march : Mathf.MoveTowards(_march, march, Mathf.Max(1, MarchSpeeds.Length - 1) * dt / GaitEase);
            Animator.SetFloat(GaitId, _march);
            Animator.SetFloat(PaceId, Mathf.Clamp(_walk < 0 ? Pace : _walk, 0, Mathf.Max(0, DoubleSpeeds.Length - 1)));
            Animator.SetInteger(PostureId, posture);
            _posture = posture;
            _speed = speed;
            _aim = Mathf.MoveTowards(_aim, aiming && !dead ? 1f : 0f, dt / 0.2f);
            if (_aimLayer >= 0) Animator.SetLayerWeight(_aimLayer, _aim);
            _radioW = dt <= 0 ? (_talking && !dead ? 1f : 0f) : Mathf.MoveTowards(_radioW, _talking && !dead ? 1f : 0f, dt / 0.35f);
            if (_radioLayer >= 0) Animator.SetLayerWeight(_radioLayer, _radioW);
            // (The turn into his aim is his upper body's now, with the turn to his man: PostPose.)
            Animator.transform.localRotation = Quaternion.identity;
            _twist = dt <= 0 ? _twistWant : Mathf.MoveTowardsAngle(_twist, dead ? 0f : _twistWant, TwistRate * dt);
            // The blow: his whole body goes in behind the rifle and comes back.
            _lunge = Mathf.MoveTowards(_lunge, 0f, dt / LungeSeconds);
            // Not through a reload, a throw, a blow or a climb: those clips have his eyes on what his hands are doing.
            bool busy = _reactLayer >= 0 && !Animator.GetCurrentAnimatorStateInfo(_reactLayer).IsName("Calm");
            _look = Mathf.MoveTowards(_look, dead || busy ? 0f : _lookWant, dt / 0.3f);
            // His support hand on his gun's fore-end (ReachLeft): not through those clips either, nor a fall, the radio's
            // handset, the crawl (the rifle cradled), nor the mortar's tube, which is carried, not held out.
            bool reach = !dead && !busy && _held == Held.None && !_talking && !_onLadder && !(posture == 2 && speed > 0.05f)
                         && Carrying != "mortar" && Rifle != null && Rifle.transform.parent != transform && LowerArmL != null && HandL != null && !Climbing;
            _reach = dt <= 0 ? (reach ? 1f : 0f) : Mathf.MoveTowards(_reach, reach ? 1f : 0f, dt / ReachSeconds);
            Animator.transform.localPosition = dead ? Vector3.zero : Vector3.forward * (LungeReach * Mathf.Sin(Mathf.PI * (1f - _lunge)) * (_lunge > 0 ? 1f : 0f));
            // Thrown by a burst: carried away from it, up and over, in the first half second of his fall.
            if (_deadFor >= 0 && _blown != default)
            {
                float t = Mathf.Clamp01(_deadFor / ThrownFor);
                Animator.transform.position = transform.position + _blown * (1f - (1f - t) * (1f - t)) + Vector3.up * (_hop * 4f * t * (1f - t));
            }
            // (A climb is played at the pace the simulation climbs at; a death at its own.)
            Animator.Update(_deadFor >= 0 ? dt * _deathPace : _climbPace != 1f && !dead && Climbing ? dt * _climbPace : dt * Tempo * Haste);
            for (int k = 0; k < _off.Count; k++)
            {
                // The clip does not know his arm is gone: drawn down to nothing again after every pose.
                var o = _off[k];
                o.Bone.localScale = Vector3.one * 0.001f;
                if (o.Flying)
                {
                    o.Pace += Vector3.down * (9.8f * dt);
                    o.Piece.position += o.Pace * dt;
                    o.Piece.Rotate(o.Spin, 620f * dt, Space.World);
                    float ground = transform.position.y + o.Lift;
                    if (o.Piece.TransformPoint(o.Mid).y <= ground && o.Pace.y < 0)
                    {
                        // Down: it lies along the ground, not on end, its middle its own thickness off it.
                        var lies = o.Piece.TransformDirection(o.Long);
                        var level = new Vector3(lies.x, 0, lies.z);
                        if (level.sqrMagnitude > 1e-4f) o.Piece.rotation = Quaternion.FromToRotation(lies, level) * o.Piece.rotation;
                        o.Piece.position += Vector3.up * (ground - o.Piece.TransformPoint(o.Mid).y);
                        o.Flying = false;
                    }
                    _off[k] = o;
                }
            }

            if (Hips != null) Centre = Hips.position;
            // A kick for every round of his burst, at the rate his weapon fires; a long burst climbs.
            if (_kicks > 0)
            {
                _kickIn -= dt;
                while (_kicks > 0 && _kickIn <= 0f)
                {
                    _recoil = 1f;
                    _climb = Mathf.Min(1f, _climb + 0.16f);
                    _kicks--;
                    _kickIn += Mathf.Max(0.03f, _kickGap);
                }
            }
            if (dead) _kicks = 0;
            _recoil *= Mathf.Exp(-dt / 0.05f);
            _climb *= Mathf.Exp(-dt / 0.3f);
            if (_deadFor < 0) PostPose();
            PlaceHandset();
            // (After his upper body has turned: the grenade is where his hand is drawn.)
            if (_inHand != null && _inHand.activeSelf)
            {
                _holding -= dt;
                if (_holding <= 0f || dead) _inHand.SetActive(false);
                else Hold();
            }
        }

        /// <summary>
        /// Which death: lying down, the prone death; thrown by a blast, the blast
        /// death; on one knee, the crouched one; running, the run that ends in a
        /// fall; else one of the standing deaths, by the man's own number, among
        /// those that throw him the way the round did: <paramref name="push"/> is
        /// how far along his facing it was travelling (1 from behind him, -1 into
        /// his front, 0 unknown).
        /// </summary>
        public int DeathCode(int seed, int posture, Fall how, float push = 0f)
        {
            // (Each of these left for right too, for every other man.)
            int other = MirroredDeaths && seed % 2 == 1 ? MirroredCode : 0;
            if (posture == 2 && ProneDeath) return ProneCode + other;
            // (A burst behind him throws him forward; one in front, or one nobody placed, back. Of two deaths from a
            // knee, each man has his own. At a run, hit from behind he goes down on his face; from in front or the
            // side he stumbles on and falls.)
            if (how == Fall.Blast && BlastDeath) return (BlastForwardDeath && push > 0.2f ? BlastForwardCode : BlastCode) + other;
            if (posture == 1 && CrouchDeath) return (CrouchDeath2 && seed / 2 % 2 == 1 ? Crouch2Code : CrouchCode) + other;
            // (Walking on with his rifle up, he goes down still aiming, on his feet a moment.)
            if (how == Fall.Walking && posture == 0 && WalkDeath && seed / 2 % 3 != 2) return WalkCode + other;
            if (how == Fall.Running && RunDeath) return (RunFlatDeath && (push > 0.35f || (push > -0.35f && seed / 2 % 2 == 1)) ? RunFlatCode : RunCode) + other;
            int n = Mathf.Max(1, Deaths);
            if (Mathf.Abs(push) > 0.35f && Falls != null && Falls.Length >= n)
            {
                // The seed-th death that goes his way (at least 15 cm of it), if any does.
                int fit = 0;
                for (int k = 0; k < n; k++) if (Falls[k] * push > 0.15f) fit++;
                if (fit > 0)
                {
                    int want = seed % fit;
                    for (int k = 0; k < n; k++)
                        if (Falls[k] * push > 0.15f && want-- == 0) return k;
                }
            }
            return seed % n;
        }

        /// <summary>The body layer's state, by name, for tests and the log.</summary>
        public string State
        {
            get
            {
                var info = Animator.GetCurrentAnimatorStateInfo(0);
                foreach (var n in new[] { "Stand", "Crouch", "Prone", "Stand to kneel", "Kneel to stand", "Kneel to prone", "Prone to kneel", "Stand to prone" })
                    if (info.IsName(n)) return n + (Animator.IsInTransition(0) ? " (in transition)" : "") + $" t {info.normalizedTime:F2}" + Upper();
                return "other" + Upper();
            }
        }

        private string Upper()
        {
            string r = $", aim {_aim:F2}";
            if (_reactLayer >= 0)
            {
                var info = Animator.GetCurrentAnimatorStateInfo(_reactLayer);
                foreach (var n in new[] { "Calm", "Hit 0", "Hit 1", "Hit 2", "Reload 0", "Reload 2", "Throw 0", "Throw 1" })
                    if (info.IsName(n)) r += $", react {n} t {info.normalizedTime:F2}";
            }
            return r;
        }

        /// <summary>
        /// A grenade: the toss (the React layer), with the grenade in his hand until it leaves it
        /// (<see cref="Ordnance.ThrowRelease"/>); CombatView has it from there.
        /// </summary>
        public void Throw(Mesh grenade = null, bool running = false)
        {
            if (_deadFor >= 0 || _baked) return;
            // On the move and on his feet, he throws without stopping (its release is Mixamo's 1.7 s in, the standing toss's
            // 1.8 s: started from its beginning, the two leave the hand together).
            // (Thrown with his left hand: the clip is imported left for right, so the rifle stays in his right.)
            bool onTheRun = running && _posture == 0 && Act(ThrowRun, 0.1f);
            if (!onTheRun) Animator.SetTrigger(ThrowId);
            if (grenade == null || HandR == null || ArmsMaterial == null) return;
            if (_inHand == null)
            {
                var go = new GameObject("grenade in hand");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ArmsMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                _inHand = go;
            }
            _inHand.GetComponent<MeshFilter>().sharedMesh = grenade;
            _inHand.SetActive(true);
            _holding = Ordnance.ThrowRelease;
            _holdLeft = (onTheRun || KneelThrowLeft && _posture == 1) && HandL != null;
            Hold();
        }

        private GameObject _inHand;
        private float _holding;
        private bool _holdLeft;

        /// <summary>The grenade in his palm: past the wrist, along the forearm, as the hand turns.</summary>
        private void Hold()
        {
            if (_inHand == null || !_inHand.activeSelf) return;
            Transform hand = _holdLeft ? HandL : HandR, arm = _holdLeft ? LowerArmL : LowerArmR;
            var along = arm != null ? (hand.position - arm.position).normalized : transform.forward;
            _inHand.transform.SetPositionAndRotation(hand.position + along * 0.07f, hand.rotation);
        }

        /// <summary>
        /// A burst has killed him: it carries him <paramref name="away"/> (metres, in the world, along the
        /// ground) and <paramref name="hop"/> metres off it at the top. Before his first frame dead.
        /// </summary>
        public void Blown(Vector3 away, float hop)
        {
            if (_baked) return;
            _blown = new Vector3(away.x, 0, away.z);
            _hop = hop;
        }

        /// <summary>Where the first thing to come off him lies, once it has landed.</summary>
        public bool TryLimb(out Vector3 at) => TryLimb(0, out at);

        /// <summary>Where the <paramref name="k"/>th thing to come off him lies, once it has landed.</summary>
        public bool TryLimb(int k, out Vector3 at)
        {
            at = k >= 0 && k < _off.Count ? _off[k].Piece.TransformPoint(_off[k].Mid) : default;
            return k >= 0 && k < _off.Count && !_off[k].Flying;
        }

        /// <summary>Where it came off him: the stump, as his body is posed now.</summary>
        public bool TryStump(int k, out Vector3 at)
        {
            at = k >= 0 && k < _off.Count ? _off[k].Bone.position : default;
            return k >= 0 && k < _off.Count;
        }

        /// <summary>How many parts of him have come off.</summary>
        public int Severed => _off.Count;

        /// <summary>
        /// A part of him comes off (the owner, playtest 9: "body dismemberment"; 2026-10-10: "body disfigurement
        /// and gore (with high cal + explosions)"): one of <see cref="Limbs"/> by <paramref name="which"/>, flung at
        /// <paramref name="pace"/> (m/s, in the world). On his body the bone is drawn down to nothing; the part is
        /// a plain mesh from where it was. False if it is off already, or what it hangs from or what hangs from
        /// it is, or he has lost <see cref="MostOff"/> parts.
        /// </summary>
        public bool Sever(int which, Vector3 pace)
        {
            if (_baked || _off.Count >= MostOff || Limbs == null || Limbs.Length == 0) return false;
            var limb = Limbs[Mathf.Abs(which) % Limbs.Length];
            if (limb.Bone == null || limb.Mesh == null) return false;
            for (int k = 0; k < _off.Count; k++)
                if (_off[k].Bone == limb.Bone || _off[k].Bone.IsChildOf(limb.Bone) || limb.Bone.IsChildOf(_off[k].Bone)) return false;
            // The hand his rifle is in: it falls with him, not with the hand.
            if (Rifle != null && Rifle.transform.IsChildOf(limb.Bone)) DropRifle(which);
            var go = new GameObject("limb");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(limb.Bone.position, limb.Bone.rotation);
            var s = go.transform.lossyScale; var want = limb.Bone.lossyScale;
            go.transform.localScale = new Vector3(want.x / s.x, want.y / s.y, want.z / s.z);
            go.AddComponent<MeshFilter>().sharedMesh = limb.Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Body.sharedMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            // (How it will lie: along its longest side, half its thinnest off the ground.)
            var box = limb.Mesh.bounds.size;
            var along = box.x >= box.y && box.x >= box.z ? Vector3.right : box.y >= box.z ? Vector3.up : Vector3.forward;
            _off.Add(new Off
            {
                Bone = limb.Bone, Piece = go.transform, Pace = pace, Flying = true,
                Mid = limb.Mesh.bounds.center, Long = along,
                Lift = Mathf.Max(0.04f, 0.5f * Mathf.Min(box.x * want.x, box.y * want.y, box.z * want.z)),
                Spin = Vector3.Cross(Vector3.up, pace).sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, pace).normalized : transform.right,
            });
            // Where it parted, raw: on him, and on the end of the piece (which is his skin and no more: open there).
            float raw = Mathf.Clamp(1.8f * _off[_off.Count - 1].Lift, 0.08f, 0.14f);
            Patch(limb.Bone.parent, limb.Bone.position, Vector3.up, raw, 0.8f);
            Patch(go.transform, limb.Bone.position, Vector3.up, raw, 0.8f);
            limb.Bone.localScale = Vector3.one * 0.001f;
            return true;
        }

        /// <summary>Whether this part of him has come off: the bone, or one it hangs from.</summary>
        private bool Gone(Transform bone)
        {
            for (int k = 0; k < _off.Count; k++)
                if (bone == _off[k].Bone || bone.IsChildOf(_off[k].Bone)) return true;
            return false;
        }

        /// <summary>The same, by the part's name (<see cref="LimbNames"/>: "head", "lowerarm_l", "thigh_r" and the rest).</summary>
        public bool Sever(string part, Vector3 pace)
        {
            int k = System.Array.IndexOf(LimbNames, part);
            return k >= 0 && Sever(k, pace);
        }

        /// <summary>The most wounds drawn on one man.</summary>
        public const int MostWounds = 3;

        // His skin as he is posed at this moment, to find where on it a round struck; whose bone each vertex of a
        // body follows most (Unity lists a vertex's bones heaviest first); and what a wound is drawn with.
        private static Mesh _skin, _ball;
        private static readonly System.Collections.Generic.List<Vector3> _skinAt = new System.Collections.Generic.List<Vector3>();
        private static readonly System.Collections.Generic.Dictionary<Mesh, int[]> _owners = new System.Collections.Generic.Dictionary<Mesh, int[]>();
        private static Material _blood;

        /// <summary>How many wounds are drawn on him.</summary>
        public int Wounds => _wounds;

        /// <summary>
        /// Where a round went through him (the owner, 2026-10-10: "bullets hitting soldiers and blood splatters"):
        /// a patch of blood on him where it went in, and a bigger one where it came out. <paramref name="along"/>
        /// is the way the round was going, in the world; <paramref name="size"/> metres across. The round's line
        /// is taken through his trunk (his chest most often) and the patches are put where that line meets his
        /// skin as he is posed now, each on the bone that part of him follows: an arm held across his chest takes
        /// it, and they stay on him as he falls. False if the line missed him or he has
        /// <see cref="MostWounds"/> already.
        /// </summary>
        public bool Wound(Vector3 along, float size, int seed)
        {
            if (_wounds >= MostWounds || _baked || Body == null || Body.sharedMesh == null || Chest == null) return false;
            along.y = 0;
            if (along.sqrMagnitude < 1e-4f) along = transform.forward;
            along.Normalize();
            seed = Mathf.Abs(seed);
            int pick = seed % 10;
            Vector3 aim = pick < 6 || Hips == null ? Chest.position
                        : pick < 8 ? Vector3.Lerp(Hips.position, Chest.position, 0.45f)
                        : pick == 8 && Head != null ? Head.position + (Head.position - Chest.position).normalized * 0.06f
                        : Chest.position;
            aim += Vector3.Cross(Vector3.up, along) * (0.025f * (seed / 7 % 5 - 2)) + Vector3.up * (0.03f * (seed / 3 % 5 - 2));

            if (_skin == null) _skin = new Mesh { name = "skin" };
            Body.BakeMesh(_skin, true);
            _skin.GetVertices(_skinAt);
            var bones = Body.bones;
            if (!_owners.TryGetValue(Body.sharedMesh, out var owner))
            {
                // Not his arms (-1): they are across his chest as often as not, and a wound's patch on a forearm
                // is a plate strapped to it.
                Transform armL = Part("upperarm_l") ?? Part("lowerarm_l"), armR = Part("upperarm_r") ?? Part("lowerarm_r");
                var arm = new bool[bones.Length];
                for (int b = 0; b < bones.Length; b++)
                    arm[b] = bones[b] == null || (armL != null && bones[b].IsChildOf(armL)) || (armR != null && bones[b].IsChildOf(armR));
                var weights = Body.sharedMesh.boneWeights;
                owner = new int[weights.Length];
                for (int i = 0; i < weights.Length; i++)
                    owner[i] = weights[i].boneIndex0 < arm.Length && !arm[weights[i].boneIndex0] ? weights[i].boneIndex0 : -1;
                _owners[Body.sharedMesh] = owner;
            }
            // The round's line, in the space the skin was baked in. Of the skin within a few centimetres of it:
            // the first it meets, and the last.
            var skin = Body.transform;
            float scale = Mathf.Max(1e-4f, skin.lossyScale.x);
            Vector3 from = skin.InverseTransformPoint(aim), way = skin.InverseTransformDirection(along);
            float near = 0.03f / scale; near *= near;
            int first = -1, last = -1;
            float inAt = float.MaxValue, outAt = float.MinValue;
            int n = Mathf.Min(_skinAt.Count, owner.Length);
            for (int i = 0; i < n; i++)
            {
                if (owner[i] < 0) continue;
                var rel = _skinAt[i] - from;
                float t = Vector3.Dot(rel, way);
                if (rel.sqrMagnitude - t * t > near) continue;
                if (t < inAt) { inAt = t; first = i; }
                if (t > outAt) { outAt = t; last = i; }
            }
            if (first < 0) return false;
            // In: one patch. Out: a bigger one, torn, with more of it to either side.
            Vector3 side = Vector3.Cross(Vector3.up, along), hole = aim + along * (inAt * scale), torn = aim + along * (outAt * scale);
            Patch(bones[owner[first]], hole + along * 0.006f, -along, size);
            Patch(bones[owner[last]], torn - along * 0.006f, along, size * 1.5f);
            float a = 0.1f * (seed % 11), reach = size * 0.75f;
            Patch(bones[owner[last]], torn - along * 0.012f + (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * reach, along, size * 0.9f);
            Patch(bones[owner[last]], torn - along * 0.012f - (side * Mathf.Cos(a + 0.9f) + Vector3.up * Mathf.Sin(a + 0.9f)) * reach, along, size * 0.7f);
            _wounds++;
            return true;
        }

        /// <summary>One of <see cref="Limbs"/> by its name, or null.</summary>
        private Transform Part(string name)
        {
            int k = System.Array.IndexOf(LimbNames, name);
            return k >= 0 && k < Limbs.Length ? Limbs[k].Bone : null;
        }

        /// <summary>A patch of blood on him: a flattened ball, dark and wet, lying on the part of him that <paramref name="bone"/> moves.</summary>
        private void Patch(Transform bone, Vector3 at, Vector3 facing, float size, float thick = 0.28f)
        {
            // (A part of him that has come off is drawn down to nothing: nothing to put it on.)
            if (bone == null || Gone(bone)) return;
            if (_ball == null) _ball = Ball();
            if (_blood == null)
            {
                // His own body's material, so that the build has it, with no cloth on it.
                _blood = new Material(Body.sharedMaterial) { name = "blood" };
                _blood.SetTexture("_BaseMap", Texture2D.whiteTexture);
                _blood.SetColor("_BaseColor", new Color(0.26f, 0.012f, 0.010f, 1f));
            }
            var go = new GameObject("wound");
            go.transform.SetParent(bone, true);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing, Vector3.up));
            var s = bone.lossyScale;
            go.transform.localScale = new Vector3(size / s.x, size * (thick < 0.6f ? 1.25f : 1f) / s.y, size * thick / s.z);
            go.AddComponent<MeshFilter>().sharedMesh = _ball;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _blood;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            _patches.Add(go.transform);
        }

        // Every patch of blood on him, until he lies still: then they are one mesh with him (a dozen small
        // things to draw for every dead man otherwise, for the rest of the match).
        private readonly System.Collections.Generic.List<Transform> _patches = new System.Collections.Generic.List<Transform>();
        private Mesh _marks;

        private void Gather()
        {
            if (_patches.Count == 0 || _ball == null || _blood == null) return;
            var parts = new CombineInstance[_patches.Count];
            var toMe = transform.worldToLocalMatrix;
            for (int k = 0; k < parts.Length; k++) parts[k] = new CombineInstance { mesh = _ball, transform = toMe * _patches[k].localToWorldMatrix };
            _marks = new Mesh { name = "wounds" };
            _marks.CombineMeshes(parts, true, true);
            var go = new GameObject("wounds");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _marks;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _blood;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var p in _patches)
                if (p != null) { if (Application.isPlaying) Destroy(p.gameObject); else DestroyImmediate(p.gameObject); }
            _patches.Clear();
        }

        /// <summary>A ball a metre across, of few faces: a wound is one, flattened.</summary>
        private static Mesh Ball()
        {
            const int around = 10, down = 6;
            var at = new System.Collections.Generic.List<Vector3>();
            var normal = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var tri = new System.Collections.Generic.List<int>();
            for (int j = 0; j <= down; j++)
                for (int i = 0; i <= around; i++)
                {
                    float lat = Mathf.PI * j / down, lon = 2 * Mathf.PI * i / around;
                    var p = new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                    at.Add(p * 0.5f); normal.Add(p); uv.Add(new Vector2((float)i / around, (float)j / down));
                }
            for (int j = 0; j < down; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b = a + around + 1;
                    tri.Add(a); tri.Add(a + 1); tri.Add(b);
                    tri.Add(a + 1); tri.Add(b + 1); tri.Add(b);
                }
            var m = new Mesh { name = "wound" };
            m.SetVertices(at); m.SetNormals(normal); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Put him somewhere in his stride, his breath, his idle: a part of a second, his own. A squad raised
        /// together otherwise idles, breathes and steps as one man (the owner, playtest 9: "need more walk variations").
        /// </summary>
        /// <summary>His own pace through his clips, a few in a hundred either side of theirs (ArmyView, by his id): with Offbeat,
        /// a squad does not breathe and shift its weight in step (the owner, 2026-12-11: men bunched and alike).</summary>
        [System.NonSerialized] public float Tempo = 1f;
        /// <summary>And faster by this while he goes: the man the player walks, whose pace is not the slowed world's (Man.Haste).</summary>
        [System.NonSerialized] public float Haste = 1f;

        public void Offbeat(float seconds)
        {
            if (!_baked && _deadFor < 0) Animator.Update(Mathf.Max(0f, seconds));
        }

        /// <summary>How he carries himself on the march, his own: degrees his chest leans forward, and rolls to one side.</summary>
        public Vector2 Carriage;
        /// <summary>Degrees more his back is bent forward on his feet, as a man advancing on an enemy goes (ArmyView.ReadyStoop).</summary>
        public float Stoop;
        /// <summary>
        /// How much more of it while he aims on the move, as a share: the clips lean him six degrees back there (measured,
        /// PLAN §12.192), and that is to be made up before he is bent forward at all.
        /// </summary>
        public const float StoopAiming = 0.9f;

        /// <summary>How much of his carriage he keeps standing still, where a walking man has all of it.</summary>
        public const float AtRestCarriage = 0.5f;

        /// <summary>Settle the Animator at once (a new man, or a capture's first frame); a dead man all the way down.</summary>
        public void Settle(float speed, int posture, bool aiming, bool dead, int deathIndex, Fall how = Fall.Shot, float push = 0f)
        {
            for (int k = 0; k < (dead ? 16 : 4) && !_baked; k++) Step(k == 0 ? 0f : 0.5f, speed, posture, aiming, dead, deathIndex, how, push);
        }

        /// <summary>Rounds close by: he flinches, ducks, is knocked (the React layer, where the clips exist).</summary>
        public void React()
        {
            // (Not in the middle of a reload: a flinch cut it short, and under fire most were. The owner, 2026-10-13: "we
            // need reloads, haven't seen any as of yet".)
            if (_deadFor >= 0 || _baked || Reloading) return;
            // Not the same flinch every time: on his feet he dodges every other time, on a knee he has two.
            _flinches++;
            if (_flinches % 2 == 0 && ((_posture == 0 && Act(Dodge)) || (_posture == 1 && Act(KneelFlinch)))) return;
            if (_flinches % 3 == 1 && _posture == 0 && Act(HitStand)) return;
            Animator.SetTrigger(HitId);
        }
        private int _flinches;

        /// <summary>
        /// Start one of the things a man does besides (<see cref="Acts"/>), over whatever his body is doing, from
        /// <paramref name="from"/> seconds into it. False if the controller has no such act, or he is dead,
        /// climbing or in the middle of a blow.
        /// </summary>
        public bool Act(string act, float blend = 0.12f, float from = 0f)
        {
            if (_deadFor >= 0 || _baked || _reactLayer < 0 || _held != Held.None || System.Array.IndexOf(Acts, act) < 0) return false;
            var now = Animator.GetCurrentAnimatorStateInfo(_reactLayer);
            if (now.shortNameHash == ClimbInState || now.shortNameHash == ClimbOutState || now.IsName("Melee 0") || now.IsName("Melee 1")) return false;
            // Nor across a reload, but for a burst throwing him down or a dive to the ground.
            if (!OnTheMove(act) && Reloading) return false;
            Animator.CrossFadeInFixedTime(act, blend, _reactLayer, from);
            _act = act; _actFor = 0f;
            return true;
        }

        /// <summary>The act he is in the middle of (<see cref="Act"/>), or null.</summary>
        public string Doing => _act;
        private string _act;
        private float _actFor;

        /// <summary>Whatever he was doing besides, he stops: he has to shoot, or to go.</summary>
        private void Calm(float blend = 0.15f)
        {
            if (_act == null || _reactLayer < 0) return;
            Animator.CrossFadeInFixedTime("Calm", blend, _reactLayer);
            _act = null;
        }

        /// <summary>
        /// A shot: the kick of the rifle into his shoulder, once for each of its rounds, <paramref name="gap"/>
        /// seconds apart (it was one kick however many rounds the burst had: a machine gunner fired ten rounds
        /// with one nod); a reload he was in the middle of is over.
        /// </summary>
        public void Fire(int rounds = 1, float gap = 0f)
        {
            _kicks = Mathf.Max(1, rounds);
            _kickGap = gap;
            _kickIn = 0f;
            Calm();
            if (_reactLayer >= 0 && _deadFor < 0 && !_baked && Animator.GetCurrentAnimatorStateInfo(_reactLayer).IsName("Reload " + _posture))
                Animator.CrossFadeInFixedTime("Calm", 0.12f, _reactLayer);
        }

        /// <summary>
        /// A blow hand to hand (the sim's Melee): Mixamo's bayonet stab or
        /// slash, by <paramref name="which"/>, and the body carried in behind
        /// it (the clips advance; their travel is left in the root, so the
        /// lunge is given here). Without the clips, the lunge alone with the
        /// trunk over the weapon.
        /// </summary>
        public void Strike(int which = 0)
        {
            if (_deadFor >= 0 || _baked) return;
            _lunge = 1f;
            _lean = Blows == 0;
            if (_reactLayer < 0) return;
            if (Blows > 0) Animator.CrossFadeInFixedTime("Melee " + (BlowFirst + which % Blows), 0.08f, _reactLayer, 0f, BlowFrom);
            else if (Animator.GetCurrentAnimatorStateInfo(_reactLayer).IsName("Reload " + _posture))
                Animator.CrossFadeInFixedTime("Calm", 0.08f, _reactLayer);
        }

        /// <summary>
        /// Into a trench or out of it (the sim's VaultIn and VaultOut), at <paramref name="pace"/> times
        /// the clip's own speed: the climb takes as long as the simulation has him on the parapet.
        /// False if there is no clip for it.
        /// </summary>
        public bool Climb(bool into, float pace = 1f)
        {
            if (_deadFor >= 0 || _baked || !Climbs || _reactLayer < 0) return false;
            _climbPace = Mathf.Clamp(pace, 0.25f, 2f);
            Animator.CrossFadeInFixedTime(into ? "Climb in" : "Climb out", 0.08f, _reactLayer);
            return true;
        }

        private float _climbPace = 1f;

        /// <summary>The controller has a ladder's climb (the builder says).</summary>
        public bool Ladders;
        public const string LadderState = "Ladder";

        private Transform _radioSet, _handset;
        private int _radioLayer = -1;
        private float _radioW;
        private bool _talking;
        /// <summary>He carries the set (ArmyView: one man a US rifle squad), and how far his handset is to his ear.</summary>
        public bool WearsRadio => _radioSet != null;
        public float OnTheRadio => _radioW;

        /// <summary>Put the set on his back: behind his chest, upright, its back to his, its antenna up over his left shoulder.</summary>
        public void WearRadio()
        {
            if (RadioSet == null || _radioSet != null || Chest == null) return;
            _radioSet = Kit("radio", RadioSet).transform;
            _radioSet.SetPositionAndRotation(Chest.position - transform.forward * (RadioBehind * transform.lossyScale.y) + transform.up * RadioUp, transform.rotation);
            _radioSet.SetParent(Chest, true);
            if (Handset != null && HandL != null)
            {
                _handset = Kit("handset", Handset).transform;
                _handset.gameObject.SetActive(false);
            }
        }

        private GameObject Kit(string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = RadioMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }

        /// <summary>On the radio, or not: the handset to his ear, over whatever his legs and his rifle hand are doing.</summary>
        public void Talk(bool on) { _talking = on && Radios && _radioSet != null; }

        /// <summary>
        /// The handset in his left hand, its earpiece at his ear: from the hand toward the side of his head, drawn
        /// while his arm is up. (Its cord to the set is not drawn.)
        /// </summary>
        private void PlaceHandset()
        {
            if (_handset == null) return;
            bool up = _radioW > 0.6f && _deadFor < 0 && !_baked;
            if (_handset.gameObject.activeSelf != up) _handset.gameObject.SetActive(up);
            if (!up || Head == null) return;
            float k = transform.lossyScale.y;
            // His left ear: up from the head's pivot (at the base of the skull) and out to his left.
            var ear = Head.position + Head.up * (0.07f * k) - transform.right * (0.075f * k);
            var down = HandL.position - ear;
            if (down.sqrMagnitude < 1e-6f) return;
            down.Normalize();
            // Built with its earpiece toward the mesh's -x and its cups toward +z: the earpiece at his ear, the rest
            // down toward his hand, the cups turned in to his face.
            var face = Head.position - ear;
            var into = (face - Vector3.Dot(face, down) * down).normalized;
            var x = -down;
            _handset.SetPositionAndRotation(ear + down * (0.085f * k), Quaternion.LookRotation(into, Vector3.Cross(into, x)));
        }
        private static readonly int LadderId = Animator.StringToHash("Ladder"), LadderPaceId = Animator.StringToHash("LadderPace");
        private bool _onLadder;

        /// <summary>
        /// On a post's ladder (MatchOptions.Vantage), going up it or coming down: hand over hand, in place (ArmyView
        /// lifts him), until he is told he is off it. Coming down is the climb played backwards.
        /// </summary>
        public void Ladder(bool on, bool down = false)
        {
            if (_baked || _reactLayer < 0 || !Ladders) return;
            // (A smaller man's reach is less a rung: he climbs hand over hand faster to rise as fast.)
            float pace = LadderPace / Mathf.Max(0.1f, transform.lossyScale.y);
            if (on) Animator.SetFloat(LadderPaceId, down ? -pace : pace);
            if (on == _onLadder) return;
            _onLadder = on;
            Animator.SetBool(LadderId, on);
            if (on && _deadFor < 0) Animator.CrossFadeInFixedTime(LadderState, 0.2f, _reactLayer);
        }

        /// <summary>The ladder clip's speed: it climbs slower than the simulation's man does (8.45 m in 8 s).</summary>
        public const float LadderPace = 1.3f;

        /// <summary>
        /// A pose held for as long as it is wanted, over whatever his body would otherwise do (the React layer): sitting
        /// (the medevac's crew), falling through the air (thrown off the tower), swimming and treading water (a river).
        /// </summary>
        public enum Held { None = 0, Seated = 1, Falling = 2, Swim = 3, Tread = 4 }
        private static readonly int HoldId = Animator.StringToHash("Hold");
        private Held _held;
        /// <summary>The pose he is held in.</summary>
        public Held Holding => _held;

        /// <summary>Hold him in a pose (Held.None lets him go). False if his controller has no such pose, or he is a mesh now.</summary>
        public bool Hold(Held pose)
        {
            if (_baked || _reactLayer < 0) return false;
            if (pose != Held.None && System.Array.IndexOf(Acts, pose.ToString()) < 0) return false;
            if (pose == _held) return true;
            _held = pose;
            Animator.SetInteger(HoldId, (int)pose);
            if (pose != Held.None && _deadFor < 0)
            {
                _act = null;
                Animator.CrossFadeInFixedTime(pose.ToString(), 0.25f, _reactLayer);
            }
            return true;
        }

        /// <summary>In the climb's clip, or going into it.</summary>
        private bool Climbing
        {
            get
            {
                if (_reactLayer < 0) return false;
                int now = Animator.GetCurrentAnimatorStateInfo(_reactLayer).shortNameHash;
                if (now == ClimbInState || now == ClimbOutState) return true;
                if (!Animator.IsInTransition(_reactLayer)) return false;
                int next = Animator.GetNextAnimatorStateInfo(_reactLayer).shortNameHash;
                return next == ClimbInState || next == ClimbOutState;
            }
        }

        private static readonly int[] ReloadStates = { Animator.StringToHash("Reload 0"), Animator.StringToHash("Reload 1"), Animator.StringToHash("Reload 2") };

        /// <summary>In the middle of a reload, or going into one.</summary>
        public bool Reloading
        {
            get
            {
                if (_reactLayer < 0) return false;
                if (System.Array.IndexOf(ReloadStates, Animator.GetCurrentAnimatorStateInfo(_reactLayer).shortNameHash) >= 0) return true;
                return Animator.IsInTransition(_reactLayer) && System.Array.IndexOf(ReloadStates, Animator.GetNextAnimatorStateInfo(_reactLayer).shortNameHash) >= 0;
            }
        }

        /// <summary>A lull after shooting: a fresh magazine (where the posture has a reload clip).</summary>
        public void Reload()
        {
            if (_deadFor < 0 && !_baked) Animator.SetTrigger(ReloadId);
        }

        public Vector3 MuzzlePosition => Muzzle != null ? Muzzle.position : transform.position + Vector3.up * 1.4f;
        /// <summary>The way his barrel points, in the world: from the butt of what he carries to its muzzle (the motion audit holds it to the round's own way).</summary>
        public Vector3 Bore => Muzzle != null && Rifle != null && (Muzzle.position - Rifle.transform.position).sqrMagnitude > 1e-6f
            ? (Muzzle.position - Rifle.transform.position).normalized : transform.forward;

        private void PostPose()
        {
            PlaceFeet();
            PlaceLegs();
            // Up a slope he leans into it, his weight over his front foot; down one, a little back (§12.87). Only on his
            // feet and going the way he faces, as much as he goes that way; and not behind his sights (his chest carries
            // the rifle: the aim below brings it back onto his man).
            float facing = Going.sqrMagnitude > 0.01f ? Mathf.Max(0f, Vector3.Dot(transform.forward, Going)) : 0f;
            float into = _posture == 0 && !_back && _speed > 0.3f && !_onLadder && _held == Held.None
                ? facing * (Grade > 0f ? LeanUp * Mathf.Min(Grade, LeanUpTo) : LeanDown * Mathf.Max(Grade, -LeanDownTo)) : 0f;
            _into = _poseDt <= 0 ? into : Mathf.MoveTowards(_into, into, LeanRate * _poseDt);
            // Behind his sights his shoulders come back level, so the lean is his hips' and his back's and the rifle
            // stays on his man; off them he leans with the whole of it, as before. Until now the aim cancelled the
            // lean outright — and a man advancing with his rifle up is aiming (ArmyView: fired or ready), so it was
            // hardly ever seen. Men went up the knoll's steepest faces bolt upright, which is what the owner saw
            // (§12.89). Measured on LZ X-Ray, a man on a grade of 0.44 was given 17.6 degrees of lean and drawn with
            // none of it.
            // His stoop on the field (ArmyView.ReadyStoop) goes the same way: on his chest alone it was taken out again while he
            // aimed on the move (PLAN §12.183).
            float stooped = _posture == 0 && !_onLadder && _held == Held.None ? Stoop * Mathf.Max(AtRestCarriage, Mathf.Clamp01(_speed / 0.6f)) : 0f;
            stooped *= 1f + StoopAiming * _aim;
            float leanBy = _into + stooped;
            if (Mathf.Abs(leanBy) > 0.05f && _spine.Length > 0)
            {
                var share = Quaternion.AngleAxis(leanBy / _spine.Length, transform.right);
                for (int i = 0; i < _spine.Length; i++) _spine[i].rotation = share * _spine[i].rotation;
                float level = _into * _aim;
                if (Mathf.Abs(level) > 0.05f)
                    _spine[_spine.Length - 1].rotation = Quaternion.AngleAxis(-level, transform.right) * _spine[_spine.Length - 1].rotation;
                // His stoop he keeps while he aims on the move, the whole of his back: it is his arms that come up by as much, at
                // his shoulders, so his rifle stays where the aim puts it. Levelled at his chest instead, he stood upright over
                // it or leant back, whatever was put into his back below (measured, PLAN §12.192).
                float arms = stooped * _aim;
                if (Mathf.Abs(arms) > 0.05f && _upperArmL != null && _upperArmR != null)
                {
                    var up = Quaternion.AngleAxis(-arms, transform.right);
                    _upperArmL.rotation = up * _upperArmL.rotation;
                    _upperArmR.rotation = up * _upperArmR.rotation;
                }
            }
            // His upper body: toward his man, and into the aim the clip holds the rifle in, his spine turning
            // a share a bone; his hips and his feet stay where they are.
            int k = Mathf.Clamp(_posture, 0, 2);
            float turn = Mathf.Clamp(_twist + AimTurn[k] * _aim, -MaxTwist[k], MaxTwist[k]);
            if (Mathf.Abs(turn) > 0.05f && _spine.Length > 0)
            {
                var share = Quaternion.AngleAxis(turn / _spine.Length, Vector3.up);
                for (int i = 0; i < _spine.Length; i++) _spine[i].rotation = share * _spine[i].rotation;
            }
            // The kick: his shoulder driven back and up by each round, less of it lying behind the gun.
            float kick = (k == 2 ? 1.6f : 3.4f) * _recoil + (k == 2 ? 1.2f : 3.2f) * _climb;
            if (kick > 0.01f && Chest != null)
                Chest.rotation = Quaternion.AngleAxis(-kick, transform.right) * Chest.rotation;
            // On his feet, rifle down: each man carries himself his own way, a little. Standing still as well as
            // walking, and at AtRest of it — five men of a squad standing in a row in the same stance is the thing
            // that reads as "they are all the same man", more than their cloth being the same colour does, and a
            // man standing has nothing else of his own about him. Never while he is aiming: his chest carries his
            // arms and his arms carry the rifle, so leaning him while he aims points the rifle off his man.
            if (_posture == 0 && _aim < 0.5f && Chest != null && Carriage != default)
            {
                float much = Mathf.Max(AtRestCarriage, Mathf.Clamp01(_speed / 0.6f)) * (1f - 2f * _aim);
                Chest.rotation = Quaternion.AngleAxis(Carriage.x * much, transform.right) * Quaternion.AngleAxis(Carriage.y * much, transform.forward) * Chest.rotation;
            }
            // His barrel onto his man, as far as his chest will bring it (the rifle goes with his arms).
            Vector3 wantBore = default;
            float aimed = _aimOn && Rifle != null && Muzzle != null && HandR != null && HandL != null && Chest != null ? _aim : 0f;
            if (aimed > 0.01f)
            {
                wantBore = _aimAt - Chest.position;
                Vector3 hands = HandL.position - HandR.position;
                if (wantBore.sqrMagnitude > 1f && hands.sqrMagnitude > 1e-4f)
                {
                    wantBore.Normalize();
                    // Where the barrel will be once the rifle is laid along his hands (Lay).
                    Vector3 bore = LaidAlong(hands) * Muzzle.localPosition.normalized;
                    float across = Mathf.DeltaAngle(Mathf.Atan2(bore.x, bore.z) * Mathf.Rad2Deg, Mathf.Atan2(wantBore.x, wantBore.z) * Mathf.Rad2Deg);
                    float lift = (Mathf.Asin(Mathf.Clamp(wantBore.y, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(bore.y, -1f, 1f))) * Mathf.Rad2Deg;
                    across = Mathf.Clamp(across, -AimAcross[k], AimAcross[k]) * aimed;
                    lift = Mathf.Clamp(lift, -AimLift[k], AimLift[k]) * aimed;
                    var level = new Vector3(bore.x, 0, bore.z);
                    var axis = level.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, level.normalized) : transform.right;
                    Chest.rotation = Quaternion.AngleAxis(across, Vector3.up) * Quaternion.AngleAxis(-lift, axis) * Chest.rotation;
                }
                else aimed = 0f;
            }
            if (_look > 0.01f && Head != null)
            {
                var want = _lookAt - Head.position;
                if (want.sqrMagnitude > 0.04f)
                {
                    want.Normalize();
                    // Lying flat, his head comes up off the ground: his neck takes a third of it and his head the rest.
                    // On his feet or a knee, the neck two fifths of the turn and the head the rest, each about its own axis to the point.
                    if (k == 2)
                    {
                        if (Neck != null) Turn(Neck, want, ProneNeck, _look);
                        Turn(Head, want, ProneHead, _look);
                    }
                    else
                    {
                        if (Neck != null) Turn(Neck, want, MaxLook * 0.4f, 0.4f * _look);
                        Turn(Head, want, MaxLook * 0.6f, _look);
                    }
                }
            }
            if (_lunge > 0f && _lean && Chest != null)
                Chest.rotation = Quaternion.AngleAxis(24f * Mathf.Sin(Mathf.PI * (1f - _lunge)), transform.right) * Chest.rotation;
            HoldRifle(aimed, wantBore);
            // His firing hand goes with his gun where it is moved off his head (lying down and aiming, the clip's hand
            // was left below the grip). The gun hangs from that hand: kept where it was put while the hand comes to it.
            var pushed = ClearOfHead();
            if (pushed.sqrMagnitude > 1e-8f && LowerArmR != null && HandR != null)
            {
                var g = Rifle.transform;
                var (gunAt, gunTurn) = (g.position, g.rotation);
                Reach(LowerArmR, HandR, HandR.position + pushed);
                g.SetPositionAndRotation(gunAt, gunTurn);
            }
            StockWas = StockInArm();
            ReachLeft(_reach);
            TurnOffArm();
            ClearOfArm();
            OffTheArm();
            WorkBolt();
            Grip();
            Mantle();
        }

        /// <summary>
        /// Armour (PLAN §12.102): his hands on a carrier's .50, one on each spade grip, wherever the gun is turned (world
        /// points, set each frame by the army from ArmourView); false, his arms are his clip's. There is no clip of a man
        /// on a pintle gun: standing in the hatch in the rifle's aim with no rifle, his hands were up at his chest on
        /// nothing (the owner, 2026-12-04: "clearly we need a new animation or smth"). His arms are bent to the grips
        /// instead (Reach, as his left hand is put on a rifle's fore-end), his palms turned in on them, knuckles forward.
        /// </summary>
        public bool OnGrips;
        public Vector3 GripAtL, GripAtR;

        private void Grip()
        {
            if (!OnGrips || _baked || _deadFor >= 0 || LowerArmR == null || HandR == null || LowerArmL == null || HandL == null) return;
            Reach(LowerArmR, HandR, GripAtR);
            Reach(LowerArmL, HandL, GripAtL);
            // (The grips stand upright: each hand's fingers turned ahead, round its grip, by the least turn from the clip's.)
            var ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (ahead.sqrMagnitude < 1e-6f) return;
            Fingers(HandR, ahead);
            Fingers(HandL, ahead);
        }

        private static void Fingers(Transform hand, Vector3 ahead)
        {
            var along = hand.childCount > 0 ? hand.GetChild(0).position - hand.position : hand.up;
            if (along.sqrMagnitude < 1e-8f) return;
            hand.rotation = Quaternion.FromToRotation(along, ahead) * hand.rotation;
        }

        /// <summary>Over a trench's lip: how far he leans out over it at the middle of the crossing (degrees), how much
        /// of the way his free hand goes onto it, how far ahead of him the lip is looked for, and how far his hand goes
        /// to the side of his line (each a share of his size).</summary>
        public const float MantleLean = 32f, MantleHand = 0.85f, MantleAhead = 0.5f, MantleWide = 0.2f;

        /// <summary>
        /// Over a trench's lip, his own (§12.89). A trench is 1.05 m deep, so its lip is at a man's waist, and what
        /// played here was Mixamo's "Climbing Up A Wall": both arms reaching overhead, hand over hand, his body upright
        /// against the wall, and in the middle of it he rises clear above the lip and hangs there. It read as a ladder,
        /// and it played on every map that has a trench. A man crosses a lip at his waist by leaning out over it with a
        /// hand on it while his legs do the work, so that is what this does. The clip is gone: he keeps his own crouch,
        /// and he is leaned into the lip with his free hand planted on it — nothing at either end of the crossing and
        /// most at its middle, so it blends into his walk without a jump. The rise and the travel are ArmyView's lerp,
        /// as they were, and his feet are now put on the ground under them the whole way across, where PlaceFeet used
        /// to stand down for a climb because the clip owned his legs.
        ///
        /// The lip is found from the ground itself, ahead of him, so the same crossing fits a parapet, a bank or a
        /// crater's rim without being told which it is.
        /// </summary>
        private void Mantle()
        {
            if (ClimbAt < 0f || ClimbAt > 1f || _deadFor >= 0 || _baked || FloorAt == null) return;
            // Nothing at either end, most in the middle.
            float w = Mathf.Sin(Mathf.Clamp01(ClimbAt) * Mathf.PI);
            if (w < 0.02f) return;
            float s = Mathf.Max(0.1f, transform.lossyScale.y);
            // Out over the lip going up; going down into the trench he stoops after his hand, less far.
            if (_spine.Length > 0)
            {
                var share = Quaternion.AngleAxis(MantleLean * w * (ClimbDown ? 0.6f : 1f) / _spine.Length, transform.right);
                for (int i = 0; i < _spine.Length; i++) _spine[i].rotation = share * _spine[i].rotation;
            }
            // His free hand on the lip: the left, his right carrying the rifle. (ReachLeft is already off across a
            // climb, so nothing is pulling that hand back to the fore-end behind this.)
            if (LowerArmL == null || HandL == null) return;
            Vector3 ahead = transform.position + transform.forward * (MantleAhead * s);
            float lip = Mathf.Max(FloorAt(ahead), transform.position.y);
            Vector3 on = new Vector3(ahead.x, lip, ahead.z) - transform.right * (MantleWide * s);
            Reach(LowerArmL, HandL, Vector3.Lerp(HandL.position, on, MantleHand * w));
        }

        /// <summary>
        /// A bolt-action rifle's bolt worked after the shot (2026-12-10, the owner playing a sniper: "it's not smooth. He
        /// doesn't even reload if it's a bolt rifle"). Mixamo has no clip of it (searched: bolt, sniper, cycle; only
        /// magazine reloads), so it is done here: after the recoil his right hand comes off the grip up to the bolt
        /// handle (beside the receiver, BoltAhead along the bore from his grip and BoltOut to his right), draws it back
        /// BoltDraw, runs it home and goes back to the grip, the rifle held where it is by his left hand the while.
        /// BoltAfter seconds after the shot, BoltSeconds long: the sim's walked sniper works his bolt for 0.8 s.
        /// </summary>
        public void Bolt()
        {
            if (_deadFor >= 0 || _baked) return;
            _bolt = -BoltAfter;
        }

        public const float BoltAfter = 0.12f, BoltSeconds = 0.62f, BoltAhead = 0.1f, BoltOut = 0.045f, BoltUp = 0.035f, BoltDraw = 0.09f;
        private float _bolt = 9f;

        private void WorkBolt()
        {
            if (_bolt >= BoltSeconds) return;
            _bolt += _poseDt;
            if (_bolt < 0f || _bolt >= BoltSeconds || _deadFor >= 0 || _baked || Rifle == null || Muzzle == null || HandR == null || LowerArmR == null) return;
            var g = Rifle.transform;
            var (gunAt, gunTurn) = (g.position, g.rotation);
            float s = transform.lossyScale.y, u = _bolt / BoltSeconds;
            Vector3 grip = g.TransformPoint(RifleGripR);
            Vector3 bore = (Muzzle.position - grip).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, bore);
            if (side.sqrMagnitude < 1e-4f) side = transform.right;
            side = side.normalized;
            if (Vector3.Dot(side, transform.right) < 0f) side = -side;
            Vector3 handle = grip + bore * (BoltAhead * s) + side * (BoltOut * s) + Vector3.up * (BoltUp * s);
            Vector3 drawn = handle - bore * (BoltDraw * s);
            // Up to the handle (a quarter), back (a quarter), home (a quarter), down to the grip (a quarter); each eased.
            float E(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
            Vector3 at = u < 0.25f ? Vector3.Lerp(grip, handle, E(u * 4f))
                       : u < 0.5f ? Vector3.Lerp(handle, drawn, E(u * 4f - 1f))
                       : u < 0.75f ? Vector3.Lerp(drawn, handle, E(u * 4f - 2f))
                       : Vector3.Lerp(handle, grip, E(u * 4f - 3f));
            Reach(LowerArmR, HandR, at);
            g.SetPositionAndRotation(gunAt, gunTurn);
        }

        /// <summary>Working his bolt: true from the shot until his hand is back on the grip.</summary>
        public bool Bolting => _bolt < BoltSeconds;

        /// <summary>How long his support hand takes to go to his gun or come off it, seconds.</summary>
        public const float ReachSeconds = 0.2f;
        private float _reach;

        /// <summary>How far along his hand, from the wrist to the middle knuckle, the fore-end lies: in the palm, by the fingers.</summary>
        private const float PalmAt = 0.8f;
        private Transform _knuckleL;

        /// <summary>From his left wrist to his palm with the hand turned so, but only what of it goes across the gun: how high
        /// and how far along it his wrist goes was fitted to each gun (guns.json, §12.83).</summary>
        private Vector3 PalmAcross(Quaternion hand)
        {
            if (_knuckleL == null || Rifle == null) return Vector3.zero;
            var palm = hand * Quaternion.Inverse(HandL.rotation) * (_knuckleL.position - HandL.position) * PalmAt;
            var r = Rifle.transform.rotation;
            var across = Vector3.Cross(r * (RifleGripL - RifleGripR), r * RifleUp);
            return across.sqrMagnitude < 1e-10f ? Vector3.zero : Vector3.Project(palm, across);
        }

        /// <summary>How far he brings his gun in to his left hand at the most, degrees.</summary>
        private const float BringInMost = 35f;

        /// <summary>
        /// Off his sights, his gun brought in to where his left arm reaches its fore-end (PLAN §12.174): on the walk and the run
        /// the clips swing it out in his right hand, a long gun's fore-end farthest, and his left hand stopped short of it with
        /// his arm out straight. Turned about his firing hand toward his left shoulder, by no more than it lacks.
        /// </summary>
        private void BringIn(float weight)
        {
            if (weight < 0.01f) return;
            var r = Rifle.transform;
            Vector3 shoulder = LowerArmL.parent.position, pivot = r.TransformPoint(RifleGripR);
            float arm = ((LowerArmL.position - shoulder).magnitude + (HandL.position - LowerArmL.position).magnitude) * 0.985f;
            Vector3 to = r.TransformPoint(RifleGripL) - PalmAcross(HandL.rotation) - pivot, away = shoulder - pivot;
            if ((to + pivot - shoulder).magnitude <= arm) return;
            float a = to.magnitude, d = away.magnitude;
            if (a < 1e-4f || d < 1e-4f) return;
            float need = Mathf.Acos(Mathf.Clamp((a * a + d * d - arm * arm) / (2f * a * d), -1f, 1f)) * Mathf.Rad2Deg;
            float by = Mathf.Min(Vector3.Angle(to, away) - need, BringInMost) * weight;
            if (by < 0.05f) return;
            r.rotation = Quaternion.AngleAxis(by, Vector3.Cross(to, away).normalized) * r.rotation;
            r.position += pivot - r.TransformPoint(RifleGripR);
        }

        /// <summary>
        /// His left hand on his gun's fore-end, where the gun says it goes (its GripL; §12.46 no. 20, PLAN §12.83). The clips
        /// put it where they had it: at rest it hung open at his chest, the gun in his right hand alone, and aimed it was
        /// on the line of the gun where the clip's two hands are a span apart, on a long gun's magazine or its receiver.
        /// His arm is bent and swung to it, his elbow staying in the plane it was in, as far as his arm reaches and no
        /// further; and his hand turned on the gun as the aiming clip has it there (LeftOnLine), the palm under the
        /// fore-end and the fingers round it (at rest the clip's hand hung open, its fingers out to the side).
        /// His palm, not his wrist (PLAN §12.174): GripL is on the gun's own line, and with the wrist put there the gun lay
        /// over his wrist and his open hand stuck out beyond it on the far side, on every man, always.
        /// </summary>
        private void ReachLeft(float weight)
        {
            if (weight < 0.01f || Rifle == null || LowerArmL == null || HandL == null) return;
            BringIn(weight * (1f - _aim));
            LeftOnGun(weight);
        }

        private void LeftOnGun(float weight)
        {
            var hand = HandL.rotation;
            var r = Rifle.transform;
            Vector3 line = r.rotation * (RifleGripL - RifleGripR), up = Vector3.ProjectOnPlane(Vector3.up, line);
            var turned = LeftLearned && line.sqrMagnitude > 1e-8f && up.sqrMagnitude > 1e-6f
                ? Quaternion.Slerp(hand, Quaternion.LookRotation(line, up) * LeftOnLine, weight) : hand;
            Reach(LowerArmL, HandL, Vector3.Lerp(HandL.position, r.TransformPoint(RifleGripL) - PalmAcross(turned), weight));
            HandL.rotation = turned;
        }

        /// <summary>
        /// His feet on the ground one by one (2026-11-27, §12.87). His clip stands him on a level, the ground under his
        /// middle; on a hill, a bank or a crater's lip the ground under each foot is not that level, and the foot uphill
        /// of him went into it while the one below him stood on air (ArmyView.Rest lifted him out of the one, which left
        /// the other further off it). Each foot is moved up or down by as much as the floor under it is above or below
        /// the level, keeping its height over it, so a foot in the air clears the ground as the clip has it clear the
        /// level; his hips are let down for the lower foot he is standing on, so his leg reaches it; each leg is bent
        /// or opened to its foot (Reach, the knee in the plane it was in); and a foot on the ground is turned to the
        /// ground's slope along it. Going up or down a slope his stride is drawn in along the way he goes (Step).
        /// On his feet his hips come down; on a knee they do not (the knee he is on is set on the ground: ArmyView.Rest).
        /// </summary>
        private void PlaceFeet()
        {
            FeetPlaced = false;
            float dt = _poseDt;
            bool on = FloorAt != null && PlaceFeetOn && !_baked && _deadFor < 0 && _posture <= 1 && !_onLadder && _held == Held.None
                      && !Climbing && Hips != null && _calfL != null && _calfR != null && _footL != null && _footR != null;
            if (!on) { _drop = 0f; return; }
            float s = Mathf.Max(0.1f, transform.lossyScale.y);
            float level = transform.position.y;
            Vector3 hip = Hips.position;
            // His clip may stand him off the level (the rifle idle has both feet a hand's breadth up; ArmyView.Rest used to
            // let the whole man down for it): what it holds his lower foot at over the level, past a foot flat on it, is
            // taken off, followed slowly up (in a run's stride both feet are off the ground) and quickly down.
            float low = Mathf.Min(_footL.position.y, _footR.position.y) - level - AnkleSole * s;
            low = Mathf.Clamp(low, -0.15f * s, 0.15f * s);
            // (Up slowly only on the move: standing still there is no stride to keep it from, and after getting up off the
            // ground, where it was let well down, his feet stood off the ground while it came back up.)
            _held0 = dt <= 0 ? low : Mathf.MoveTowards(_held0, low, (low > _held0 && _speed >= StillBelow ? HeldUpRate : HeldDownRate) * dt);
            float still = _posture == 0 && _speed < StillBelow ? 1f : 0f;
            _still = dt <= 0 ? still : Mathf.MoveTowards(_still, still, 4f * dt);
            level += _held0;
            var left = Foot(_footL, _toeL, hip, level, s);
            var right = Foot(_footR, _toeR, hip, level, s);
            // Let down for the lower foot he stands on (a foot in the air does not need the ground under it reached),
            // quickly, and back up more slowly: smoothed over his steps, not a bob at each.
            float want = _posture == 0 ? Mathf.Clamp(-Mathf.Min(left.rise * left.on, right.rise * right.on), 0f, MostDrop * s) : 0f;
            _drop = dt <= 0 ? want : Mathf.MoveTowards(_drop, want, (want > _drop ? 1.2f : 0.5f) * dt);
            if (_drop > 1e-4f) Hips.position = hip + Vector3.down * _drop;
            Put(_calfL, _footL, _toeL, left);
            Put(_calfR, _footR, _toeR, right);
            FeetPlaced = true;
        }

        /// <summary>ArmyView's word that he lies on the ground near enough to be seen: his legs are bent to it (PlaceLegs).</summary>
        public bool PlaceLegsOn;
        /// <summary>His legs were bent to the ground in the last pose: they do not hold the rest of him off it (ArmyView.Need).</summary>
        public bool LegsPlaced => _legsPlaced && PlaceLegsOn && _deadFor < 0 && !_baked;   // (a dead man is laid by all of him again)
        private bool _legsPlaced;
        /// <summary>The most a lying man's thigh is raised, and let down, and his shin is raised, degrees (PlaceLegs).</summary>
        public const float ThighUp = 40f, ThighDown = 25f, ShinUp = 75f;

        /// <summary>
        /// On the ground on his back or his belly though he is told to be on his feet or a knee: thrown by a burst (KnockDown,
        /// BlastFall). ArmyView.Rest sets all of him on the ground then, not only his knees (PLAN §12.177).
        /// </summary>
        public bool Sprawled => _deadFor < 0 && !_baked && Hips != null && (Hips.position.y - transform.position.y) < SprawlHips * transform.lossyScale.y;
        public const float SprawlHips = 0.36f;

        /// <summary>
        /// A man lying down is laid on the ground as one stiff piece (ArmyView.Lay), and over a bank, a dike or a hole's rim one
        /// foot on the high ground held the whole of him up in the air, or his legs were in it (PLAN §12.177). His legs are his
        /// own: each thigh is turned at the hip until the knee and the foot are clear of the ground, or down until one rests on it,
        /// and the shin then at the knee for what the thigh could not do.
        /// </summary>
        private void PlaceLegs()
        {
            _legsPlaced = false;
            if (!PlaceLegsOn || FloorAt == null || _baked || _deadFor >= 0 || _posture != 2 || _held != Held.None || Hips == null
                || _calfL == null || _calfR == null || _footL == null || _footR == null) return;
            LayLeg(_calfL, _footL);
            LayLeg(_calfR, _footR);
            _legsPlaced = true;
        }

        private void LayLeg(Transform calf, Transform foot)
        {
            var thigh = calf.parent;
            if (thigh == null) return;
            float skin = 0.045f * transform.lossyScale.y;
            // (How far a point is turned up about a joint, in degrees, to be on the ground under it: below nought, it is over it.)
            float Up(Transform joint, Transform p)
            {
                Vector3 v = p.position - joint.position;
                float len = v.magnitude;
                if (len < 1e-3f) return 0f;
                float want = FloorAt(p.position) + skin - joint.position.y;
                return (Mathf.Asin(Mathf.Clamp(want / len, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(v.y / len, -1f, 1f))) * Mathf.Rad2Deg;
            }
            void Turn(Transform joint, Transform p, float by)
            {
                Vector3 v = p.position - joint.position;
                var level = new Vector3(v.x, 0f, v.z);
                if (level.sqrMagnitude < 1e-6f || Mathf.Abs(by) < 0.1f) return;
                joint.rotation = Quaternion.AngleAxis(by, Vector3.Cross(level.normalized, Vector3.up)) * joint.rotation;
            }
            // (Down only as far as the nearer of the two to the ground: a knee drawn up in the crawl stays drawn up with its foot
            // on it.)
            Turn(thigh, foot, Mathf.Clamp(Mathf.Max(Up(thigh, calf), Mathf.Min(Up(thigh, foot), ThighUp * 0.5f)), -ThighDown, ThighUp));
            Turn(calf, foot, Mathf.Clamp(Up(calf, foot), 0f, ShinUp));
        }

        /// <summary>
        /// How far the lower of his feet is short of the ground, its sole under it, as his legs were put (a leg folded as far
        /// as it goes cannot reach the ground up a steep slope from a man kneeling across it); naught or less, they reach it.
        /// For ArmyView.Rest, which lets a kneeling man down onto his knee no further than his feet can follow.
        /// </summary>
        public float FootShort()
        {
            if (!FeetPlaced || FloorAt == null) return 0f;
            float s = Mathf.Max(0.1f, transform.lossyScale.y);
            return Mathf.Max(FloorAt(_footL.position) + AnkleSole * s - _footL.position.y, FloorAt(_footR.position) + AnkleSole * s - _footR.position.y);
        }

        /// <summary>A foot as PlaceFeet has it: where its ankle goes, how far the floor under it is above the level (below: negative), how much it is on the ground (0 to 1), and how high its toe goes over the floor under it.</summary>
        private struct Footing { public Vector3 goal; public float rise, on, toeOver; }

        private Footing Foot(Transform foot, Transform toe, Vector3 hip, float level, float s)
        {
            Vector3 a = foot.position, t = toe.position;
            // How high the clip has the ankle and the toe over the level: each is kept that high over the floor under it.
            float ankleOver = a.y - level, toeOver = t.y - level;
            // Standing still, a foot the clip holds a little off the ground (the rifle idle has his left two centimetres up)
            // is set down on it.
            if (_still > 0f)
            {
                float off = Mathf.Min(ankleOver - AnkleSole * s, toeOver - BallSole * s);
                if (off > 0f && off < AnkleLifted * s) { ankleOver -= off * _still; toeOver -= off * _still; }
            }
            // His stride drawn in (or let out) along the way he goes: the foot moved toward his hips, along that way.
            if (Mathf.Abs(_stride - 1f) > 1e-3f && Going.sqrMagnitude > 0.01f)
            {
                var by = Going * (Vector3.Dot(a - hip, Going) * (_stride - 1f));
                a += by; t += by;
            }
            float under = FloorAt(a), rise = under - level;
            float on = 1f - Mathf.Clamp01((ankleOver - AnkleSole * s) / (AnkleLifted * s));
            // (The ball of his foot is never into the ground: where the clip has it lower than it is over the sole, the foot
            // is turned up at the toe until the sole is on the ground under it.)
            return new Footing { goal = new Vector3(a.x, under + ankleOver, a.z), rise = rise, on = on, toeOver = Mathf.Max(toeOver, BallSole * s) };
        }

        private void Put(Transform calf, Transform foot, Transform toe, Footing f)
        {
            Reach(calf, foot, f.goal, -transform.right);
            // The foot turned about the ankle, heel to toe, until its toe is as high over the floor under it as the clip
            // has it over the level: flat on a slope where the clip has it flat, its toe still up as the heel comes down,
            // its heel still up as the toe pushes off; and in the air, its toe as clear of the slope as of the level.
            // (Twice: turned, the toe is over other ground, a few centimetres higher or lower on a hill.)
            if (toe == foot) return;
            // (On the ground it may be turned a long way: the clips have a foot they stand on pitched a fifth of a right angle
            // toe-down past flat, made for other men's feet, and a slope adds its own. In the air, no more than a slope's.)
            float most = Mathf.Lerp(MostSwingTurn, MostToeTurn, f.on), turned = 0f;
            for (int k = 0; k < 2; k++)
            {
                Vector3 v = toe.position - foot.position;
                var level = new Vector3(v.x, 0f, v.z);
                float len = v.magnitude;
                if (level.sqrMagnitude < 1e-6f || len < 1e-4f) return;
                float toeAt = FloorAt(toe.position) + f.toeOver;
                float now = Mathf.Asin(Mathf.Clamp(v.y / len, -1f, 1f)), want = Mathf.Asin(Mathf.Clamp((toeAt - foot.position.y) / len, -1f, 1f));
                float by = Mathf.Clamp((want - now) * Mathf.Rad2Deg, -most - turned, most - turned);
                if (Mathf.Abs(by) <= 0.2f) return;
                foot.rotation = Quaternion.AngleAxis(by, Vector3.Cross(level.normalized, Vector3.up)) * foot.rotation;
                turned += by;
            }
        }

        /// <summary>The most a foot is turned from the clip's, heel to toe, degrees: on the ground, and in the air.</summary>
        public const float MostToeTurn = 60f, MostSwingTurn = 25f;

        /// <summary>
        /// An arm bent and swung so that its wrist is at the goal, as far as it reaches and no further: the elbow opened
        /// or closed until shoulder to wrist is shoulder to goal, staying in the plane it was in, then the whole arm
        /// turned about the shoulder to point there. The hand keeps its turn. (A leg the same, hip, knee and ankle: straight,
        /// it bends about <paramref name="straight"/>, his knee forward.)
        /// </summary>
        private void Reach(Transform lower, Transform hand, Vector3 goal, Vector3 straight = default)
        {
            var upper = lower.parent;
            if (upper == null) return;
            var turn = hand.rotation;
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            float ab = (b - a).magnitude, bc = (c - b).magnitude;
            if (ab < 1e-4f || bc < 1e-4f) return;
            float want = Mathf.Clamp((goal - a).magnitude, Mathf.Abs(ab - bc) + 0.002f, (ab + bc) * 0.995f);
            float cos = Mathf.Clamp((ab * ab + bc * bc - want * want) / (2f * ab * bc), -1f, 1f);
            float now = Vector3.Angle(a - b, c - b);
            var bend = Vector3.Cross(a - b, c - b);
            if (bend.sqrMagnitude < 1e-8f) bend = straight != default ? straight : -transform.up;
            lower.rotation = Quaternion.AngleAxis(Mathf.Acos(cos) * Mathf.Rad2Deg - now, bend.normalized) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(hand.position - a, goal - a) * upper.rotation;
            hand.rotation = turn;
        }

        /// <summary>
        /// Nothing of his rifle, butt to muzzle, nearer his head's middle than HeadClear: moved off it across its own line,
        /// by what it lacks (W3 C; the owner, 2026-10-19, of clipping "when prone"). Lying down, every hold the clips gave
        /// it went through his face: the crawl's forearm swung it there, the standing grip held it there, and laid along
        /// his hands to aim, its butt ran through his cheek.
        /// </summary>
        private Vector3 ClearOfHead()
        {
            if (Rifle == null || Muzzle == null || Head == null || Rifle.transform.parent == transform) return Vector3.zero;
            var r = Rifle.transform;
            Vector3 tip = Muzzle.position, heel = r.TransformPoint(HeelLocal);
            Vector3 seg = tip - heel;
            if (seg.sqrMagnitude < 1e-6f) return Vector3.zero;
            // (From the middle of his skull, not the joint at the top of his neck: lying down and aiming, measured from
            // the joint, the gun cleared his neck and ran through his helmet.)
            Vector3 h = Head.position + Head.rotation * HeadUp * (HeadMiddle * transform.lossyScale.y);
            Vector3 near = heel + seg * Mathf.Clamp01(Vector3.Dot(h - heel, seg) / seg.sqrMagnitude);
            Vector3 away = near - h;
            float d = away.magnitude, clear = HeadClear * transform.lossyScale.y;
            if (d >= clear) return Vector3.zero;
            var line = seg.normalized;
            // (Off to his right, if it runs through the middle of his head.)
            var push = d > 1e-4f ? away / d : transform.right;
            push -= line * Vector3.Dot(push, line);
            if (push.sqrMagnitude < 1e-6f) push = transform.right;
            var by = push.normalized * (clear - d);
            r.position += by;
            return by;
        }

        /// <summary>
        /// Off his sights, his rifle turned about his firing hand until its stock is out of his sleeve (PLAN §12.191; the owner,
        /// 2026-12-25: "STILL HAVE THIS CLIPPING ISSUE"). Carried with its muzzle up, the stock runs back down inside the bend of
        /// his arm, and its butt, which hangs a hand's breadth under the bore, came out through the sleeve at his elbow. Which way
        /// and how far is looked for ten times a second: the least turn that has it clear of his arm, his body and his face with
        /// his left hand still reaching the fore-end; and gone to at TurnRate. His hand stays on the grip.
        /// </summary>
        private void TurnOffArm()
        {
            if (!ClearOfArmOn || Rifle == null || LowerArmR == null || HandR == null || Hips == null || Chest == null || Rifle.transform.parent == transform
                || _onLadder || (_posture == 2 && _speed > 0.05f)) { _gunYaw = _gunPitch = _wantYaw = _wantPitch = 0f; return; }
            var g = Rifle.transform;
            Vector3 grip = g.TransformPoint(RifleGripR), along = (g.TransformPoint(RifleGripR + BoreLocal) - grip).normalized;
            Vector3 up = Vector3.ProjectOnPlane(g.rotation * RifleUp, along).normalized, side = Vector3.Cross(up, along);
            _solve -= _poseDt;
            if (_poseDt <= 0f || _solve <= 0f)
            {
                _solve = 0.1f;
                Stock(_stock);
                float s = transform.lossyScale.y;
                Vector3 shoulder = LowerArmR.parent.position, elbow = LowerArmR.position, hand = HandR.position, hips = Hips.position, neck = (Neck != null ? Neck : Chest).position;
                Vector3 skull = Head != null ? Head.position + Head.rotation * HeadUp * (HeadMiddle * s) : neck, tip = Muzzle != null ? Muzzle.position : grip;
                bool left = _reach > 0.01f && LowerArmL != null && HandL != null;
                Vector3 fore = g.TransformPoint(RifleGripL), from = left ? LowerArmL.parent.position : Vector3.zero;
                float reach = left ? (LowerArmL.position - from).magnitude + (HandL.position - LowerArmL.position).magnitude + PalmAcross(HandL.rotation).magnitude : 0f;
                float bodyWas = 0f, headWas = 0f, shortWas = 0f, best = float.MaxValue;
                (float yaw, float pitch) was = (_wantYaw, _wantPitch);
                for (int i = 0; i < Turns.Length; i++)
                    for (int j = 0; j < Lifts.Length; j++)
                    {
                        var q = Quaternion.AngleAxis(Turns[i], up) * Quaternion.AngleAxis(Lifts[j], side);
                        for (int k = 0; k < 4; k++) _turned[k] = grip + q * (_stock[k] - grip);
                        float arm = StockInto(_turned, shoulder, elbow, hand, s, out _);
                        float body = Mathf.Max(0f, (BodyHalf + StockHalf) * s - Apart((_turned[0] + _turned[1]) * 0.5f, grip, hips, neck).magnitude);
                        float head = Mathf.Max(0f, HeadClear * s - Apart(grip + q * (tip - grip), (_turned[0] + _turned[1]) * 0.5f, skull, skull + Vector3.up * 0.001f).magnitude);
                        float far = left ? Mathf.Max(0f, (grip + q * (fore - grip) - from).magnitude - reach) : 0f;
                        if (i == 0 && j == 0) { (bodyWas, headWas, shortWas) = (body, head, far); }
                        // (No worse than it was in his body, his face or his left hand's reach; a centimetre for every thirty degrees;
                        // and what he was going to already before another as good.)
                        float cost = arm + 2f * Mathf.Max(0f, body - bodyWas) + 2f * Mathf.Max(0f, head - headWas) + 2f * Mathf.Max(0f, far - shortWas)
                                     + 0.0003f * (Mathf.Abs(Turns[i]) + Mathf.Abs(Lifts[j])) - (Turns[i] == was.yaw && Lifts[j] == was.pitch ? 0.004f : 0f);
                        if (cost < best) { best = cost; (_wantYaw, _wantPitch) = (Turns[i], Lifts[j]); }
                        if (i == 0 && j == 0 && arm <= 0f) { i = Turns.Length; break; }
                    }
            }
            float by = _poseDt > 0f ? TurnRate * _poseDt : 999f;
            _gunYaw = Mathf.MoveTowards(_gunYaw, _wantYaw, by); _gunPitch = Mathf.MoveTowards(_gunPitch, _wantPitch, by);
            float w = 1f - _aim;
            if (w < 0.01f || (Mathf.Abs(_gunYaw) < 0.1f && Mathf.Abs(_gunPitch) < 0.1f)) return;
            g.rotation = Quaternion.AngleAxis(_gunYaw * w, up) * Quaternion.AngleAxis(_gunPitch * w, side) * g.rotation;
            g.position += grip - g.TransformPoint(RifleGripR);
            if (LowerArmL != null && HandL != null && _reach > 0.01f) LeftOnGun(_reach);
        }
        private static readonly float[] Turns = { 0f, 8f, -8f, 16f, -16f, 24f, -24f, 32f, -32f }, Lifts = { 0f, 8f, -8f, 16f, -16f, 24f, -24f };
        private const float TurnRate = 150f;
        /// <summary>Half his body through at the chest, his vest on, metres.</summary>
        private const float BodyHalf = 0.13f;
        private float _gunYaw, _gunPitch, _wantYaw, _wantPitch, _solve;
        private static readonly Vector3[] _stock = new Vector3[4], _turned = new Vector3[4];

        /// <summary>
        /// His right elbow off his rifle's stock (PLAN §12.181; the owner, 2026-12-25: "look at the arm its clipping"): what is
        /// left of it once the rifle is turned (TurnOffArm), or all of it as he aims, when the rifle is where his eye has it.
        /// His elbow is swung round the line from his shoulder to his wrist, no further than clears it, whichever way round
        /// is less: his hand stays on the grip and the gun where it was put.
        /// </summary>
        private void ClearOfArm()
        {
            if (!ClearOfArmOn || Rifle == null || LowerArmR == null || HandR == null || Rifle.transform.parent == transform) return;
            float now = StockInArm();
            if (now <= 0.001f) { _elbowOut = Mathf.MoveTowards(_elbowOut, 0f, ElbowRate * _poseDt); if (Mathf.Abs(_elbowOut) < 0.5f) return; }
            var upper = LowerArmR.parent;
            Vector3 shoulder = upper.position, elbow = LowerArmR.position, wrist = HandR.position, line = wrist - shoulder;
            if (line.sqrMagnitude < 1e-6f) return;
            line.Normalize();
            var g = Rifle.transform;
            var (gunAt, gunTurn, hand) = (g.position, g.rotation, HandR.rotation);
            float best = 0f, least = now, s = transform.lossyScale.y;     // (its cost: how far in, and a centimetre for every fifty degrees)
            if (now > 0.001f)
            {
                Stock(_stock);
                for (int step = 1; step <= (_posture == 2 ? ElbowProne : ElbowMost) / 5 && least > 0.001f * step; step++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float by = side * step * 5f;
                        float cost = StockInto(_stock, shoulder, shoulder + Quaternion.AngleAxis(by, line) * (elbow - shoulder), wrist, s, out _) + 0.0002f * Mathf.Abs(by)
                                     + (by * _elbowOut < 0f ? 0.008f : 0f);     // (not to the other side for a trifle: it goes there through the worst of it)
                        if (cost < least - 0.0005f) { least = cost; best = by; }
                    }
                // (Followed, not jumped to: which way is less can change from one frame to the next.)
                _elbowOut = _poseDt > 0f ? Mathf.MoveTowards(_elbowOut, best, ElbowRate * _poseDt) : best;
            }
            upper.rotation = Quaternion.AngleAxis(_elbowOut, line) * upper.rotation;
            HandR.rotation = hand;
            g.SetPositionAndRotation(gunAt, gunTurn);
        }

        /// <summary>
        /// What his elbow could not clear: lying down and aiming, his arm is all but straight along the stock, and swung round
        /// it stays there (PLAN §12.184). His rifle is moved off the arm across its own line, so his aim does not turn, by what
        /// is left and no more than OffArmMost, and his left hand goes with it.
        /// </summary>
        private void OffTheArm()
        {
            if (!ClearOfArmOn || Rifle == null || HandR == null || Rifle.transform.parent == transform) return;
            var g = Rifle.transform;
            Stock(_stock);
            float s = transform.lossyScale.y;
            Vector3 shoulder = LowerArmR.parent.position, elbow = LowerArmR.position, hand = HandR.position;
            Vector3 line = (g.TransformPoint(RifleGripR) - g.TransformPoint(HeelLocal)).normalized;
            Vector3 up = Vector3.ProjectOnPlane(g.rotation * RifleUp, line).normalized, side = Vector3.Cross(up, line);
            float now = StockInto(_stock, shoulder, elbow, hand, s, out _);
            // (Looked for all the way round the stock: his arm bent, it lies inside the bend, and moved straight off his
            // forearm it went into his upper arm. A centimetre in is worth ten moved; and no nearer his face than it was.)
            Vector2 want = Vector2.zero;
            if (now > 0.001f)
            {
                Vector3 skull = Head != null ? Head.position + Head.rotation * HeadUp * (HeadMiddle * s) : shoulder + Vector3.up;
                Vector3 tip = Muzzle != null ? Muzzle.position : hand, butt = (_stock[0] + _stock[1]) * 0.5f;
                float headWas = 0f, least = float.MaxValue;
                for (int i = -1; i < 12 * OffArmSteps; i++)
                {
                    float turn = i / OffArmSteps * Mathf.PI / 6f, far = i < 0 ? 0f : OffArmMost * (i % OffArmSteps + 1) / OffArmSteps;
                    var to = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * far;
                    Vector3 by = (side * to.x + up * to.y) * s;
                    for (int k = 0; k < 4; k++) _turned[k] = _stock[k] + by;
                    float head = Mathf.Max(0f, HeadClear * s - Apart(tip + by, butt + by, skull, skull + Vector3.up * 0.001f).magnitude);
                    if (i < 0) headWas = head;
                    float cost = StockInto(_turned, shoulder, elbow, hand, s, out _) + 2f * Mathf.Max(0f, head - headWas) + 0.1f * far + 0.05f * (to - _offArm).magnitude;
                    if (cost < least) { least = cost; want = to; }
                }
            }
            _offArm = _poseDt > 0f ? Vector2.MoveTowards(_offArm, want, OffArmRate * _poseDt) : want;
            if (_offArm.sqrMagnitude < 1e-8f) return;
            Vector3 moved = (side * _offArm.x + up * _offArm.y) * s;
            g.position += moved;
            if (LowerArmL != null && HandL != null && _reach > 0.01f) Reach(LowerArmL, HandL, HandL.position + moved * _reach);
        }
        private const int OffArmSteps = 3;
        /// <summary>How fast the rifle is moved off his arm, metres a second.</summary>
        private const float OffArmRate = 3f;
        private Vector2 _offArm;
        private const float OffArmMost = 0.05f;

        /// <summary>His elbow is swung clear of the stock (the tests' before is with it off).</summary>
        public static bool ClearOfArmOn = true;
        private float _elbowOut;
        /// <summary>How far the stock was in his arm this frame before his elbow was swung (GunHoldTests).</summary>
        public float StockWas { get; private set; }
        /// <summary>The furthest his elbow is swung round, degrees, and how fast, degrees a second.</summary>
        private const int ElbowMost = 40;
        /// <summary>Lying down, further: a machine gun's stock is as deep as the bend of his arm, and nothing less cleared it (PLAN §12.191).</summary>
        private const int ElbowProne = 70;
        private const float ElbowRate = 400f;
        /// <summary>His sleeve's half-width and the stock's, metres at the clips' own size.</summary>
        public const float SleeveHalf = 0.05f, StockHalf = 0.02f;

        /// <summary>
        /// How far his rifle's stock is into his right arm, metres (0: clear of it): the stock as it is, from its comb to its toe
        /// (StockOf), against his upper arm (short of the shoulder, where the butt belongs) and his forearm (short of the wrist,
        /// his hand on the grip). The line of the bore was measured until §12.191: the butt hangs under it, and showed.
        /// </summary>
        public float StockInArm() => StockInArm(out _);

        /// <summary>The same, and which way off his arm the stock is.</summary>
        private float StockInArm(out Vector3 off)
        {
            off = Vector3.zero;
            if (Rifle == null || LowerArmR == null || HandR == null || LowerArmR.parent == null) return 0f;
            Stock(_stock);
            return StockInto(_stock, LowerArmR.parent.position, LowerArmR.position, HandR.position, transform.lossyScale.y, out off);
        }

        private Vector3 BoreLocal => Muzzle != null && Muzzle.localPosition.sqrMagnitude > 1e-8f ? Muzzle.localPosition.normalized : Vector3.forward;

        /// <summary>His rifle's stock in the world: the butt's heel and toe, then the comb and the underside a hand's breadth behind the grip.</summary>
        private void Stock(Vector3[] at)
        {
            var (heelLow, heelHigh, frontLow, frontHigh) = StockOf(Carrying);
            var r = Rifle.transform;
            Vector3 u = BoreLocal, up = Vector3.ProjectOnPlane(RifleUp, u).normalized, heel = HeelLocal;
            Vector3 front = heel + u * Mathf.Max(0.03f, Vector3.Dot(RifleGripR - heel, u) - 0.075f);
            const float edge = 0.015f;
            at[0] = r.TransformPoint(heel + up * (heelHigh - edge)); at[1] = r.TransformPoint(heel + up * (heelLow + edge));
            at[2] = r.TransformPoint(front + up * (frontHigh - edge)); at[3] = r.TransformPoint(front + up * (frontLow + edge));
        }

        /// <summary>Each stock's underside and comb over the line of the bore, metres, at the butt and 7.5 cm behind the grip (measured on guns.fbx, §12.191).</summary>
        private static (float, float, float, float) StockOf(string gun)
        {
            switch (gun)
            {
                case "m16": return (-0.164f, -0.038f, -0.099f, -0.027f);
                case "ak": return (-0.127f, -0.008f, -0.076f, -0.012f);
                case "m3": return (-0.167f, -0.016f, -0.046f, -0.016f);
                case "m40": return (-0.138f, -0.014f, -0.103f, -0.013f);
                case "m60": return (-0.115f, 0.065f, -0.052f, 0.034f);
                case "m79": return (-0.081f, 0.049f, -0.073f, 0.002f);
                case "mosin": return (-0.151f, -0.042f, -0.111f, -0.030f);
                case "ppsh": return (-0.163f, -0.040f, -0.125f, -0.032f);
                case "rpd": return (-0.112f, 0.011f, -0.058f, 0.018f);
                case "rpg": return (-0.091f, 0.023f, -0.073f, 0.006f);
                case "sks": return (-0.153f, -0.038f, -0.119f, -0.034f);
                default: return (-0.140f, -0.020f, -0.090f, -0.020f);
            }
        }

        /// <summary>How far a stock (Stock's four points) is into an arm, and which way off it where it is nearest.</summary>
        /// <summary>
        /// How far along his forearm his sleeve is kept off the stock, as a share of it. Three fifths until the lean while he aims
        /// (§12.192) met this: standing, the stock's sling swivel came through the sleeve and nothing here saw it (PLAN §12.194).
        /// </summary>
        private const float ForeTo = 0.68f;
        private static float StockInto(Vector3[] k, Vector3 shoulder, Vector3 elbow, Vector3 hand, float scale, out Vector3 off)
        {
            Vector3 high = Vector3.Lerp(shoulder, elbow, 0.35f), low = Vector3.Lerp(elbow, hand, ForeTo);
            off = Vector3.positiveInfinity;
            float near = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                // (Its comb, its underside, its middle and its butt.)
                Vector3 a = i == 0 ? k[0] : i == 1 ? k[1] : i == 2 ? (k[0] + k[1]) * 0.5f : k[0], b = i == 0 ? k[2] : i == 1 ? k[3] : i == 2 ? (k[2] + k[3]) * 0.5f : k[1];
                Vector3 upper = Apart(a, b, high, elbow), fore = Apart(a, b, elbow, low);
                if (upper.sqrMagnitude < near) { near = upper.sqrMagnitude; off = upper; }
                if (fore.sqrMagnitude < near) { near = fore.sqrMagnitude; off = fore; }
            }
            return Mathf.Max(0f, (SleeveHalf + StockHalf) * scale - Mathf.Sqrt(near));
        }

        /// <summary>Two lengths of line where they are nearest: from the second to the first.</summary>
        private static Vector3 Apart(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 u = b - a, v = d - c, w = a - c;
            float uu = Vector3.Dot(u, u), uv = Vector3.Dot(u, v), vv = Vector3.Dot(v, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w);
            if (uu < 1e-9f || vv < 1e-9f) return a - c;
            float den = uu * vv - uv * uv;
            float s = den > 1e-9f ? Mathf.Clamp01((uv * vw - vv * uw) / den) : 0f;
            float t = Mathf.Clamp01((uv * s + vw) / vv);
            s = Mathf.Clamp01((uv * t - uw) / uu);
            return a + u * s - (c + v * t);
        }

        /// <summary>How near his skull's middle his rifle may come (metres at the clips' own size: a helmet's half and a stock's).</summary>
        public const float HeadClear = 0.16f;

        /// <summary>The rifle's butt in its own space: of its mesh, the point furthest back from its muzzle (worked out for each weapon he is given).</summary>
        public Vector3 HeelLocal
        {
            get
            {
                var mesh = Rifle != null ? Rifle.GetComponent<MeshFilter>()?.sharedMesh : null;
                if (mesh == null || Muzzle == null) return Vector3.zero;
                if (mesh == _heelOf) return _heel;
                var b = mesh.bounds;
                var u = Muzzle.localPosition.sqrMagnitude > 1e-8f ? Muzzle.localPosition.normalized : Vector3.forward;
                float least = float.MaxValue;
                for (int c = 0; c < 8; c++)
                {
                    var corner = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z);
                    least = Mathf.Min(least, Vector3.Dot(corner, u));
                }
                _heelOf = mesh;
                _heel = u * least;
                return _heel;
            }
        }
        private Mesh _heelOf;
        private Vector3 _heel;

        /// <summary>The rifle in his hands as the clip and his aim have them: slung on a ladder, along his forearm crawling, laid along his hands to aim, kicked by each round.</summary>
        /// <summary>
        /// On a knee, aiming, the stock is brought up to his shoulder. The aim clip on a knee ("rifle_crouch_aim") holds the
        /// rifle at his hip, its muzzle 0.58 m off the ground: over the walked man's shoulder on The Razorback a man 50 m off
        /// was fired at from his belt, and in a trench the flash was under its lip (2026-12-21, PLAN §12.156). The rifle is
        /// lifted until its butt is KneelStock under the shoulder, by KneelLiftMost at most, and his firing hand goes with it;
        /// the support hand is put back on its grip. Its pitch is not touched: the barrel stays on the man.
        /// </summary>
        private void HoldRifle(float aimed, Vector3 wantBore)
        {
            if (Rifle == null || HandR == null || HandL == null || Rifle.transform.parent == transform) return;
            var r = Rifle.transform;
            if (_onLadder && Chest != null && Hips != null)
            {
                // On a ladder his hands are on the rungs: the rifle is slung across his back, muzzle up over
                // his left shoulder. (In his hand it was waved about with every reach.)
                Vector3 up = (Chest.position - Hips.position).normalized, fwd = transform.forward, side = Vector3.Cross(up, fwd).normalized;
                Lay(up * 0.9f - side * 0.45f, Chest.position - fwd * 0.2f - up * 0.28f + side * 0.12f);
                return;
            }
            if (_posture == 2 && _speed > 0.05f && LowerArmR != null)
            {
                // Crawling: cradled along the right forearm, muzzle ahead of the hand.
                // (Mixamo's grip stands it on end through the crawl's strokes.)
                // (On top of his forearm, not down the middle of it: its stock ran up inside his sleeve, PLAN §12.184.)
                Vector3 fore = HandR.position - LowerArmR.position, over = Vector3.ProjectOnPlane(Vector3.up, fore);
                over = over.sqrMagnitude > 1e-6f ? over.normalized * ((SleeveHalf + StockHalf) * transform.lossyScale.y) : Vector3.zero;
                Lay(fore, HandR.position + over);
                return;
            }
            bool mixamo = _posture == 2 ? MixamoProne : _posture == 1 ? MixamoCrouch : MixamoStand;
            if (mixamo) r.SetLocalPositionAndRotation(RifleInHandPos, RifleInHandRot);
            Vector3 wr = HandR.position, wl = HandL.position;
            float span = (wl - wr).magnitude / Mathf.Max(0.01f, transform.lossyScale.x);
            if (span < 0.12f || span > 0.8f) return;
            // Aiming (and in the interim clips, always): along the line from the
            // firing hand to the support hand, both of which are on it.
            float w = mixamo ? _aim : 1f;
            if (w < 0.01f) return;
            var held = (r.position, r.rotation);
            Lay(wl - wr, wr);
            if (w < 0.99f) r.SetPositionAndRotation(Vector3.Lerp(held.position, r.position, w), Quaternion.Slerp(held.rotation, r.rotation, w));
            // What his chest could not bring it: the rifle turned in his hands, about his firing hand, a few degrees.
            if (aimed > 0.01f)
            {
                Quaternion.FromToRotation(Bore, wantBore).ToAngleAxis(out float off, out var about);
                if (off > 0.2f && !float.IsNaN(about.x))
                {
                    var grip = r.TransformPoint(RifleGripR);
                    r.rotation = Quaternion.AngleAxis(Mathf.Min(off, AimInHands) * aimed, about) * r.rotation;
                    r.position += grip - r.TransformPoint(RifleGripR);
                }
            }
            // And the kick of each round: back along its own line into his shoulder, the muzzle up a little.
            if (_recoil > 0.01f || _climb > 0.01f)
            {
                Vector3 line = Bore, side = Vector3.Cross(Vector3.up, line);
                if (side.sqrMagnitude > 1e-4f)
                {
                    var grip = r.TransformPoint(RifleGripR);
                    r.rotation = Quaternion.AngleAxis(-(1.4f * _recoil + 1.6f * _climb), side.normalized) * r.rotation;
                    r.position += grip - r.TransformPoint(RifleGripR) - line * (0.03f * _recoil);
                }
            }
        }

        /// <summary>Turn a bone so that his face comes toward a direction: a share of the angle, and no further than a limit.</summary>
        private void Turn(Transform bone, Vector3 toward, float limit, float share)
        {
            var facing = Head.rotation * HeadForward;
            Quaternion.FromToRotation(facing, toward).ToAngleAxis(out float angle, out var axis);
            if (angle < 0.5f || float.IsNaN(axis.x)) return;
            bone.rotation = Quaternion.AngleAxis(Mathf.Min(angle, limit) * share, axis) * bone.rotation;
        }

        /// <summary>The rifle upright along a direction, its right-hand grip at a point.</summary>
        private void Lay(Vector3 along, Vector3 grip)
        {
            var r = Rifle.transform;
            r.rotation = LaidAlong(along);
            r.position += grip - r.TransformPoint(RifleGripR);
        }

        /// <summary>The way the rifle is turned when it lies upright along a direction, its two grips on that line.</summary>
        private Quaternion LaidAlong(Vector3 along)
        {
            along.Normalize();
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, along);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(transform.forward, along);
            Vector3 aL = (RifleGripL - RifleGripR).normalized;
            Vector3 uL = Vector3.ProjectOnPlane(RifleUp, aL);
            return Quaternion.LookRotation(along, up) * Quaternion.Inverse(Quaternion.LookRotation(aL, uL));
        }

        /// <summary>The rifle out of his hand, flat on the ground beside where it fell.</summary>
        private void DropRifle(int seed)
        {
            var r = Rifle.transform;
            r.SetParent(transform, true);
            if (Muzzle == null) return;
            // Barrel level, turned a little at random about the vertical, and
            // lowered until its lowest end touches the ground.
            Vector3 bar = Muzzle.position - r.position;
            Vector3 flat = new Vector3(bar.x, 0, bar.z);
            if (flat.sqrMagnitude < 1e-4f) flat = transform.forward;
            r.rotation = Quaternion.AngleAxis((seed % 7 - 3) * 9f, Vector3.up) * Quaternion.FromToRotation(bar, flat) * r.rotation;
            float low = Mathf.Min(r.position.y, Muzzle.position.y);
            r.position += Vector3.up * (transform.position.y + 0.04f - low);
        }

        /// <summary>The colour a burned man is drawn in: what his albedo is multiplied by (charred, not quite black).</summary>
        public static readonly Color Charred = new Color(0.11f, 0.095f, 0.085f, 1f);
        private bool _charred;
        private MaterialPropertyBlock _char;
        /// <summary>Is he charred?</summary>
        public bool IsCharred => _charred;

        /// <summary>
        /// Burned (MatchOptions.Strike's napalm): his body, what he carried and what has come off him, charred. Kept
        /// through his being baked into a mesh as he lies.
        /// </summary>
        public void Char()
        {
            _charred = true;
            if (_char == null) { _char = new MaterialPropertyBlock(); _char.SetColor("_BaseColor", Charred); }
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(_char);
        }

        /// <summary>The body as it lies, as a plain mesh: no Animator, no skinning.</summary>
        private void Bake()
        {
            _baked = true;
            var mesh = _fallen = new Mesh { name = "fallen" };
            Body.BakeMesh(mesh, true);                         // in the renderer's space, its scale included
            var go = new GameObject("fallen");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(Body.transform.position, Body.transform.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Body.sharedMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            if (_charred) mr.SetPropertyBlock(_char);
            Body.enabled = false;
            Gather();
        }

        private void OnDestroy()
        {
            if (_fallen != null) Destroy(_fallen);
            if (_marks != null) Destroy(_marks);
        }
    }
}
