using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The soldier's view: the camera over one of the player's men's shoulder, following him wherever he goes and turning
    /// as he turns. The owner, 2026-12-07: "i also want to add a soldiers view if possible (like a gta perspective)". It is
    /// a way of watching, not of playing: the player still commands squads (the orders, the cards, Tab and a click on
    /// another squad all work as they do in any view), and the man goes where the simulation sends him. Nothing here
    /// writes to the simulation.
    ///
    /// S, or the HUD's SOLDIER button, goes into it and out; Escape and L come out too. In it: A and D (or the arrows) go
    /// to the man before or after in his squad; the wheel (or two fingers) brings the camera in or takes it back; a drag
    /// turns it round him (the right button, or the left on the ground; a finger on a phone), and it settles back behind
    /// him a moment after. Select another squad and it goes to that squad's leader. When the man falls it stays on him
    /// for <see cref="SoldierShot.DeadHold"/> seconds, then goes to the next of his squad, or the nearest man of the
    /// side's, or, with nobody left, back to the view it came from.
    ///
    /// The camera rig asks it for a pose each frame (<see cref="CameraRig"/>); its arithmetic is <see cref="SoldierShot"/>.
    /// The world was built for the battle view's one direction: the plant cards are turned to face this camera while it
    /// is on (<see cref="CardTurn"/>, the Foliage shader's <c>_LovCardTurn</c>), and what else does not turn is in PLAN
    /// §12.106.
    /// </summary>
    public sealed class SoldierView
    {
        // The camera while the player walks a man: over his shoulder looking where the player points it (the pitch his own,
        // not a point ahead of the man), or down his sights at his eye, the rifle swaying with his breath and climbing with
        // each round. Where the middle of the picture is, is where the round goes (Commander.AimHeld), so the sway and the
        // climb are the aim's own, as they are a rifleman's.
        private void AimPose(float dt, Vector3 feet, Man m, Ground g, ref Vector3 pos, ref Quaternion rot, ref float fov)
        {
            bool up = Aim != Sight.Hip;
            _ads = Mathf.MoveTowards(_ads, up ? 1f : 0f, dt / AdsTime);
            _kick *= System.Math.Exp(-dt * KickSettle);
            _kickYaw *= System.Math.Exp(-dt * KickSettle);
            _swayT += dt;
            int stance = m.Posture == Posture.Prone ? 2 : m.Posture == Posture.Crouched ? 1 : 0;
            float amp = Sway[stance] * (m.Pace > 0.2 ? 2f : 1f) * Mathf.Lerp(0.25f, 1f, _ads) * (1f + _shiver);
            _shiver = Mathf.MoveTowards(_shiver, 0f, dt * 1.5f);
            // (In the scope he can hold his breath, Shift: the glass steadies for a few seconds, then shakes worse until he
            // has breathed again. A sniper's trick, and the scope's magnification makes every tremor of his a big one.)
            bool scoped = Aim >= Sight.Scope;
            if (scoped && HoldingBreath && _breath > 0f && !_winded) { _breath -= dt; amp *= 0.15f; if (_breath <= 0f) _winded = true; }
            else
            {
                _breath = Mathf.Min(BreathSeconds, _breath + dt * 0.7f);
                if (_winded) { amp *= 1.8f; if (_breath >= BreathSeconds * 0.6f) _winded = false; }
            }
            // (His breath and his hands: two slow waves that never repeat, wider across than up and down.)
            float swayYaw = amp * (Mathf.Sin(_swayT * 0.83f) + 0.45f * Mathf.Sin(_swayT * 2.11f + 1.3f));
            float swayPitch = amp * 0.7f * (Mathf.Sin(_swayT * 1.21f + 0.4f) + 0.4f * Mathf.Sin(_swayT * 2.9f));
            float pitch = (float)(_aimPitch - _kick) + swayPitch, yaw = (float)(_yaw + _kickYaw) + swayYaw;
            Shake = new Vector2(swayYaw + (float)_kickYaw, swayPitch - (float)_kick);
            var look = Quaternion.Euler(pitch, yaw, 0f);
            var fwd = look * Vector3.forward;
            var flatRight = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;

            // From the hip: behind his right shoulder, along the line he looks, brought in where the ground is in the way.
            // (Over a parapet in front of him, both are up over it: Parapet.)
            var pivot = feet + Vector3.up * (float)(_shoulder + AimOver + _parapet) + flatRight * AimRight;
            float back = Mathf.Min((float)_back, AimBack);
            var hip = pivot - fwd * back;
            for (int i = 1; i <= 10; i++)
            {
                var p = Vector3.Lerp(pivot, hip, i / 10f);
                if (p.y < (float)g.HeightAt(p.x, Coords.SimZ(p.z)) + (float)SoldierShot.Clear * 0.6f) { hip = Vector3.Lerp(pivot, hip, (i - 1) / 10f); break; }
            }
            // Down the sights (or in the scope): his eye, a hand forward of his face, where the rifle's sights are.
            var sights = feet + Vector3.up * (float)(Gunnery.Eyes(m.Posture) + 0.02 + _parapet) + fwd * 0.12f;
            float k = Mathf.SmoothStep(0f, 1f, _ads);
            pos = Vector3.Lerp(hip, sights, k);
            rot = look;
            // (The scope's power turns smoothly from one step to the next, as a ring turned by hand does.)
            float target = scoped ? ScopeLensOf(ScopePower) : SightsLens;
            _lens = _lens <= 0f ? target : Mathf.Exp(Mathf.Lerp(Mathf.Log(_lens), Mathf.Log(target), 1f - Mathf.Exp(-dt * 14f)));
            fov = Mathf.Lerp((float)SoldierShot.Lens, _lens, k);
            if (!up && _ads <= 0f) fov = (float)SoldierShot.Lens;
            CurrentLens = fov;
            _lastPitch = pitch;
        }

        /// <summary>The camera is over a man's shoulder.</summary>
        public bool On { get; private set; }
        /// <summary>The man it is on, or -1.</summary>
        public int Man { get; private set; } = -1;
        /// <summary>Where along the line he is (world x): the rig's pan position follows it, so the strip and a way out are where he is.</summary>
        public float AlongX { get; private set; }
        /// <summary>Raised on the way in (true) and out (false).</summary>
        public event System.Action<bool> Changed;

        /// <summary>
        /// The player walks the man (MatchOptions.Possess, PLAN §12.107; Commander.ToggleControl sends the commands). The
        /// camera then turns only when he turns it (Q and E, a drag), not after the man's body: he is steered relative to
        /// the camera, and a camera that followed the way he went would turn the way it steers him, round and round.
        /// </summary>
        public bool Controlling { get; private set; }
        /// <summary>Degrees about the vertical the camera looks along behind him: what W, A, S and D are relative to.</summary>
        public double Heading => _yaw + _lookYaw;
        /// <summary>Degrees a second Q and E turn the camera while the player walks a man.</summary>
        public const float TurnKeys = 150f;

        /// <summary>
        /// How the walked man holds his rifle (PLAN §12.108; Commander sends it to the simulation as an Aim command):
        /// from the hip (the over-the-shoulder lens), down the sights (the right button: the lens closes to
        /// <see cref="SightsLens"/>), or, a sniper's man, in the scope (the camera at his eye, <see cref="ScopeLens"/>, and
        /// the wheel turns it to <see cref="ScopeHighLens"/> and back).
        /// </summary>
        public Sight Aim { get; private set; }
        /// <summary>The scope at its higher power (the wheel, in the scope).</summary>
        public bool ScopeHigh => ScopePowers[_power] >= 8f;
        public const float SightsLens = 30f, ScopeLens = 8f, ScopeHighLens = 4f;
        /// <summary>
        /// The scope's powers, the wheel stepping through them (the owner, 2026-12-09: "sights need zoom for snipers"): a
        /// variable sniper's scope of the war's years ran three to nine power, the Unertl on the Marines' rifles eight; the
        /// top two are the game's, for the far lane.
        /// </summary>
        public static readonly float[] ScopePowers = { 3f, 4f, 6f, 8f, 10f, 12f };
        /// <summary>The power the scope is at now (the wheel's step).</summary>
        public float ScopePower => ScopePowers[_power];
        /// <summary>The lens, degrees, for a scope at a power: the over-the-shoulder lens divided by it.</summary>
        public static float ScopeLensOf(float power) => (float)SoldierShot.Lens / power;
        /// <summary>The camera's lens this frame, degrees: what a turn of the mouse is scaled by, and the sights' picture.</summary>
        public float CurrentLens { get; private set; } = (float)SoldierShot.Lens;
        /// <summary>The rifle's sway and climb this frame, degrees across and up: the scope's shadow moves with it.</summary>
        public Vector2 Shake { get; private set; }
        /// <summary>Shift in the scope (Commander sets it): he holds his breath.</summary>
        public bool HoldingBreath { get; set; }
        /// <summary>How much breath he has left to hold, 0..1, and whether he has run out and must breathe.</summary>
        public float Breath => _breath / BreathSeconds;
        public bool Winded => _winded;
        public const float BreathSeconds = 4f;

        /// <summary>The lens for a way of holding the rifle, degrees.</summary>
        public static float LensFor(Sight aim) => aim == Sight.Sights ? SightsLens : aim == Sight.Scope ? ScopeLens : aim == Sight.ScopeHigh ? ScopeHighLens : (float)SoldierShot.Lens;
        private int _power = 2;
        // (A mouse's notch is 100 to 120 pixels of the browser's wheel, about 0.24 of the rig's zoom: one step.)
        private const float WheelStep = 0.2f;
        private float _lens, _wheel, _wheelAt, _breath = BreathSeconds;
        private bool _winded;

        /// <summary>Raise the sights (or the scope) or lower them. Only while walking a man.</summary>
        public void SetAim(Sight aim)
        {
            if (!Controlling) aim = Sight.Hip;
            if (aim == Sight.Scope && ScopeHigh) aim = Sight.ScopeHigh;
            Aim = aim;
        }

        private SimState _of;
        private Side _side;
        private double _yaw, _lookYaw, _tilt, _back = SoldierShot.Back, _shoulder = SoldierShot.ShoulderOf(Posture.Standing);
        private float _lookedAt = -100f, _fellAt = -1f;
        // Walking a man (the owner, 2026-12-08: "its hard to aim up, seems locked (and also add feature to Aim down sights
        // (ADS)) and make this look realistic"): the camera looks where the player points it, up and down as freely as a man
        // raises his rifle, and never drifts back. _aimPitch is degrees below level; _kick the rifle's climb after a round,
        // _kickYaw its throw to a side, both dying away; _ads how far the camera has come from his shoulder to his sights.
        private double _aimPitch, _kick, _kickYaw, _lastPitch;
        private float _ads, _swayT;
        /// <summary>How far his eye and the shoulder camera are raised to clear what is in front of him (m, eased): Parapet.</summary>
        private float _parapet;
        /// <summary>How far ahead of him a parapet or wall puts his eye up over it (m), and how far over its top.</summary>
        public const float ParapetAhead = 1.8f, ParapetClear = 0.3f, ParapetRate = 2.5f;
        /// <summary>A man new to the camera faced further than this from the enemy's end (degrees): it starts looking that way instead.</summary>
        public const double FreshTurnMost = 100;

        // Kneeling in a trench, down the sights, his eye was 30 cm from the parapet's logs and every round went into them (the
        // Mac's playtest, 2026-12-20): a man in a trench comes up to fire over it. So, walking a man: the top of what stands
        // in front of him within ParapetAhead along the way the camera faces (the ground, a terrace's higher ground, a wall,
        // a trench's parapet), and his eye raised to ParapetClear over it, no higher than a standing man's. Lying, not at
        // all: he fires round it or not at all. The simulation's own sight lines are its own (Gunnery.Sightline); this is the
        // picture, so the crosshair can be put on what the simulation lets him shoot at (PLAN §12.169).
        private float Parapet(GameRoot root, Ground g, Vector3 feet, Man m, float dt)
        {
            float want = 0f;
            if (m.Posture != Posture.Prone && m.Climb == 0)
            {
                var flat = Quaternion.Euler(0f, (float)_yaw, 0f) * Vector3.forward;
                double eye = feet.y + Gunnery.Eyes(m.Posture), top = double.MinValue;
                var st = root.Driver != null ? root.Driver.State : null;
                for (float t = 0.3f; t <= ParapetAhead; t += 0.15f)
                {
                    double x = feet.x + flat.x * t, z = Coords.SimZ(feet.z + flat.z * t);
                    double h = Over(root, g, x, z);
                    if (st != null)
                        foreach (var c in st.Cover)
                        {
                            if (c.Kind != CoverKind.Trench) continue;
                            double half = c.Length * 0.5;
                            if (Near(x, z, c.X - half, c.Z - 1.05, c.X + half, c.Z - 1.05) < 0.3) h = System.Math.Max(h, g.HeightAt(x, z) + 0.6);
                        }
                    top = System.Math.Max(top, h);
                }
                double most = Gunnery.Eyes(Posture.Standing) - Gunnery.Eyes(m.Posture) + 0.3;
                if (top > double.MinValue) want = (float)System.Math.Max(0, System.Math.Min(most, top + ParapetClear - eye));
            }
            return dt <= 0f ? want : Mathf.MoveTowards(_parapet, want, ParapetRate * dt);
        }
        /// <summary>How far the player may look up (negative) and down while walking a man, degrees below level.</summary>
        public const double AimUp = -60, AimDown = 65;
        /// <summary>The camera's place behind a walked man's shoulder, metres: to his right, over it, and back at most.</summary>
        public const float AimRight = 0.55f, AimOver = 0.25f, AimBack = 2.6f;
        /// <summary>Seconds from the hip to the sights and back.</summary>
        public const float AdsTime = 0.16f;
        /// <summary>The rifle's drift down the sights (degrees), standing, kneeling and lying; twice that on the move.</summary>
        public static readonly float[] Sway = { 0.38f, 0.22f, 0.1f };
        /// <summary>A round's climb, degrees, down the sights and from the hip; and how fast it settles (per second).</summary>
        public const float KickSights = 1.1f, KickHip = 1.8f, KickSettle = 9f;
        /// <summary>The camera is between his shoulder and his eye (0..1): the rig, SoldierLook and the sights' picture read it.</summary>
        public float AdsWeight => _ads;

        /// <summary>A round fired by the walked man: the rifle climbs and throws a little, and comes back.</summary>
        public void Kick()
        {
            if (!Controlling) return;
            bool up = Aim != Sight.Hip;
            _kick += up ? KickSights : KickHip;
            _kickYaw += (Random.value - 0.5f) * (up ? 0.6f : 1.0f);
        }
        /// <summary>
        /// Fire coming close to the walked man (his suppression rising, by <paramref name="amount"/> of it): the picture jolts
        /// and his hands shake a moment, more the closer it came, so the player feels he is under fire and knows to get down
        /// (the owner, 2026-12-20: hits and the feel of a fight; PLAN §12.169). The aim is the picture's, so the jolt is in
        /// it as a flinch is in a rifleman's.
        /// </summary>
        public void Flinch(float amount)
        {
            if (!Controlling || amount <= 0f) return;
            float k = Mathf.Clamp01(amount / FlinchFull);
            _kick += (Random.value - 0.3f) * FlinchJolt * k;
            _kickYaw += (Random.value - 0.5f) * FlinchJolt * k;
            _shiver = Mathf.Min(FlinchShiverMost, _shiver + FlinchShiver * k);
        }
        /// <summary>The rise of suppression that is a full flinch; its jolt (degrees); how much more his hands shake after it, at most, gone in a second or so.</summary>
        public const float FlinchFull = 0.25f, FlinchJolt = 1.6f, FlinchShiver = 1.2f, FlinchShiverMost = 2f;
        private float _shiver;
        private bool _fresh, _cut;
        private Vector3 _pos;

        /// <summary>
        /// Go over a man's shoulder: <paramref name="squad"/>'s leader if one is given (the selected squad), else the man
        /// nearest <paramref name="nearX"/>, the camera's pan position. False, and nothing changes, if the side has nobody.
        /// </summary>
        public bool Enter(SimState st, Side side, int squad, float nearX)
        {
            int id = SoldierShot.Choose(st, side, squad, -1, nearX);
            if (id < 0) return false;
            _of = st; _side = side;
            Take(id);
            _back = SoldierShot.Back;
            if (!On) { On = true; Changed?.Invoke(true); }
            return true;
        }

        /// <summary>Go over this man's shoulder, by number (a double click on him). False if he is not one of the side's, alive.</summary>
        public bool EnterMan(SimState st, Side side, int id)
        {
            if (st == null || id < 0 || id >= st.Men.Count || !st.Men[id].Alive || st.Men[id].Side != side) return false;
            _of = st; _side = side;
            if (Man != id) Take(id);
            if (!On) { _back = SoldierShot.Back; On = true; Changed?.Invoke(true); }
            return true;
        }

        /// <summary>Back to the view it came from (the rig cranes there).</summary>
        public void Leave()
        {
            if (!On) return;
            On = false;
            Controlling = false;
            Aim = Sight.Hip;
            Man = -1;
            _cut = true;
            Changed?.Invoke(false);
        }

        /// <summary>Another squad selected: its leader (none, and it stays on the man it is on).</summary>
        public void ToSquad(int squad)
        {
            if (!On || Controlling || squad < 0 || _of == null) return;
            if (Man >= 0 && Man < _of.Men.Count && _of.Men[Man].Squad == squad && _of.Men[Man].Alive) return;
            int id = SoldierShot.Choose(_of, _side, squad, -1, AlongX);
            if (id >= 0 && id != Man) Take(id);
        }

        /// <summary>The man before (-1) or after (+1) in his squad.</summary>
        public void Step(int dir)
        {
            if (!On || Controlling || _of == null) return;
            int id = SoldierShot.Next(_of, Man, dir);
            if (id >= 0 && id != Man) Take(id);
        }

        /// <summary>The player turns the camera round him (degrees about him, and up over him).</summary>
        /// <summary>
        /// The ground under the camera as it is placed, and the top of any bag wall, bunker or bank standing there: the line
        /// from his shoulder to the lens that passes through one brings the lens in, or up over it, as a rise in the ground
        /// does. A wall at his back filled the picture with bags (the owner's Chrome, 2026-12-11), as the tower's planks had.
        /// </summary>
        private static double Over(GameRoot root, Ground g, double x, double z)
        {
            double top = g.HeightAt(x, z);
            var walls = root.Dressing != null ? root.Dressing.Walls : null;
            if (walls != null)
                foreach (var w in walls)
                    if (Near(x, z, w.x0, w.z0, w.x1, w.z1) < 0.5) top = System.Math.Max(top, g.HeightAt(x, z) + w.h);
            var st = root.Driver != null ? root.Driver.State : null;
            if (st != null)
                foreach (var c in st.Cover)
                {
                    if (c.Kind == CoverKind.Trench || c.Kind == CoverKind.Crater) continue;
                    double h = c.Kind == CoverKind.Bunker ? 1.7 : c.Kind == CoverKind.Berm ? 0.8 : 1.1;
                    double half = System.Math.Max(0.6, c.Length * 0.5);
                    if (Near(x, z, c.X - half, c.Z, c.X + half, c.Z) < 0.6) top = System.Math.Max(top, g.HeightAt(x, z) + h);
                }
            var map = root.WorldMap;
            if (map != null && (map.Caves.Length > 0 || map.Walls.Length > 0)) top = System.Math.Max(top, Rock(map, g, x, z));
            return top;
        }

        /// <summary>
        /// The karst behind the back lane as the camera must find it (The Razorback, WorldDressing.Cliff): how high the rock
        /// stands over (x, z). Its face leans back from its foot at CliffFootZ by 0.18 y + 0.012 y² and bulges toward the lane by
        /// up to about a metre and a half where it is folded, so the rock here is taken as reaching that much further out; a
        /// cave's mouth on the back lane, 4.4 m wide and cut 3 m back, is open to a metre short of its dark back. (A man coming out of a mouth had the camera behind
        /// him in the rock, the hill map's thread, 2026-12-16.)
        /// </summary>
        private static double Rock(MapDef map, Ground g, double x, double z)
        {
            const double bulge = 1.5;
            double reach = WorldDressing.CliffFootZ + bulge - z;
            if (reach <= 0 || System.Math.Abs(x) > WorldDressing.CliffReach) return double.NegativeInfinity;
            int back = map.Lanes.Length - 1;
            foreach (var k in map.Caves)
                if (k.Lane == back && System.Math.Abs(x - k.X) < 2.0 && reach < bulge + 1.4) return double.NegativeInfinity;
            // The height whose face is this far back: 0.012 y² + 0.18 y = reach.
            double y = (-0.18 + System.Math.Sqrt(0.0324 + 0.048 * reach)) / 0.024;
            double foot = g.HeightAt(x, WorldDressing.CliffFootZ + 0.5) - 0.6;
            return foot + System.Math.Min(y, 30);
        }

        /// <summary>How far (x, z) is from the segment (x0, z0) to (x1, z1).</summary>
        private static double Near(double x, double z, double x0, double z0, double x1, double z1)
        {
            double dx = x1 - x0, dz = z1 - z0, l = dx * dx + dz * dz;
            double t = l > 1e-9 ? System.Math.Max(0, System.Math.Min(1, ((x - x0) * dx + (z - z0) * dz) / l)) : 0;
            double px = x0 + dx * t - x, pz = z0 + dz * t - z;
            return System.Math.Sqrt(px * px + pz * pz);
        }

        public void Look(float yaw, float tilt)
        {
            if (!On || (yaw == 0 && tilt == 0)) return;
            // (Down the sights or in the scope, a drag turns the view as much of the picture as it does with the lens open.)
            if (Aim != Sight.Hip) { float k = (Controlling ? CurrentLens : LensFor(Aim)) / (float)SoldierShot.Lens; yaw *= k; tilt *= k; }
            // (Walking him, the camera's turn is the camera's: it does not settle back behind him.)
            if (Controlling)
            {
                _yaw = SoldierShot.Wrap(_yaw + yaw);
                _aimPitch = System.Math.Max(AimUp, System.Math.Min(AimDown, _aimPitch + tilt));
            }
            else
            {
                _lookYaw = SoldierShot.Wrap(_lookYaw + yaw);
                _tilt = System.Math.Max(SoldierShot.MinTilt, System.Math.Min(SoldierShot.MaxTilt, _tilt + tilt));
            }
            _lookedAt = Time.unscaledTime;
        }

        /// <summary>
        /// The player has taken the man the camera is on (true), or given him back (false): the camera stays on him either
        /// way. Taking him, it keeps the way it looks now.
        /// </summary>
        public void SetControlling(bool on)
        {
            if (!On || on == Controlling) return;
            Controlling = on;
            if (!on) Aim = Sight.Hip;
            if (on) { _yaw = SoldierShot.Wrap(_yaw + _lookYaw); _lookYaw = 0; _aimPitch = System.Math.Max(0, _lastPitch); _kick = _kickYaw = 0; _ads = 0; }
        }

        /// <summary>The wheel: in (+) or back (-), as the rig's zoom is.</summary>
        public void Dolly(float amount)
        {
            if (!On || amount == 0) return;
            // (In the scope, the wheel turns its power: up, the higher.)
            // (In the scope, the wheel turns its power a step at a time: a mouse's notch is one step, a trackpad's swipe one
            // step for each little way it goes.)
            if (Aim >= Sight.Scope)
            {
                if (Time.unscaledTime - _wheelAt > 0.35f) _wheel = 0f;
                _wheelAt = Time.unscaledTime;
                _wheel += amount;
                while (_wheel >= WheelStep) { _wheel -= WheelStep; _power = Mathf.Min(ScopePowers.Length - 1, _power + 1); }
                while (_wheel <= -WheelStep) { _wheel += WheelStep; _power = Mathf.Max(0, _power - 1); }
                Aim = ScopeHigh ? Sight.ScopeHigh : Sight.Scope;
                return;
            }
            _back = System.Math.Max(SoldierShot.NearBack, System.Math.Min(SoldierShot.FarBack, _back * System.Math.Pow(2.0, -amount * 2.0)));
        }

        /// <summary>The man changed since the rig last asked (or the view left): the rig cranes to the new place rather than cut to it.</summary>
        public bool TakeCut()
        {
            bool c = _cut;
            _cut = false;
            return c;
        }

        /// <summary>
        /// The plant cards' turn, radians, for a camera turned so (Foliage's <c>_LovCardTurn</c>): they face it, as they face
        /// the battle view's lens. <paramref name="weight"/> 0 is the battle view's world as it was built, to the bit.
        /// </summary>
        public static float CardTurn(Quaternion rot, float weight)
        {
            if (weight <= 0f) return 0f;
            var f = rot * Vector3.forward;
            if (f.x * f.x + f.z * f.z < 1e-6f) return 0f;
            return Mathf.Atan2(f.x, f.z) * weight;
        }

        private void Take(int id)
        {
            _cut = true;
            Man = id;
            _fresh = true;
            _fellAt = -1f;
            _lookYaw = 0; _tilt = 0;
        }

        /// <summary>
        /// Where the camera is this frame. False once there is nobody to be on (the match over, or the side's men all dead):
        /// the view has left, and the rig goes back to the one it came from.
        /// </summary>
        public bool TryPose(float dt, out Vector3 pos, out Quaternion rot, out float fov)
        {
            pos = default; rot = Quaternion.identity; fov = (float)SoldierShot.Lens;
            if (!On) return false;
            var root = GameRoot.Instance;
            var d = root != null ? root.Driver : null;
            if (d == null || root.ArmyView == null || root.Ground == null || !ReferenceEquals(d.State, _of)) { Leave(); return false; }
            var st = d.State;
            if (Man < 0 || Man >= st.Men.Count) { Leave(); return false; }
            var m = st.Men[Man];

            // Fallen: his fall seen, then the next of his squad, or the nearest of the side's.
            if (!m.Alive)
            {
                // (His man dead, the player walks nobody: Commander gives him back. The camera stays to watch him fall.)
                Controlling = false;
                Aim = Sight.Hip;
                if (_fellAt < 0f) _fellAt = Time.unscaledTime;
                if (Time.unscaledTime - _fellAt > SoldierShot.DeadHold)
                {
                    int next = SoldierShot.Choose(st, _side, m.Squad, -1, m.X);
                    if (next < 0) next = SoldierShot.Choose(st, _side, -1, -1, m.X);
                    if (next < 0) { Leave(); return false; }
                    Take(next);
                    m = st.Men[Man];
                }
            }

            // Where he is drawn (his figure follows the simulation's place by a moment), and which way his body faces.
            var figure = root.ArmyView.FigureOf(Man);
            Vector3 feet;
            double heading = double.NaN;
            if (figure != null && figure.gameObject.activeInHierarchy)
            {
                feet = figure.transform.position;
                var f = figure.transform.forward;
                if (f.x * f.x + f.z * f.z > 0.04f) heading = SoldierShot.YawOf(f.x, f.z);
            }
            else
            {
                var (x, z) = root.ArmyView.Where(d, Man);
                feet = Coords.World(x, z, (float)(root.Ground.HeightAt(x, z) + m.High));
            }
            if (double.IsNaN(heading))
                heading = _fresh ? SoldierShot.TowardEnemy(_side, root.WorldMap != null && root.WorldMap.UsEast) : _yaw;
            AlongX = feet.x;

            // Turned after him slowly; the player's own turn settles back once he has let it be a while.
            double shoulder = SoldierShot.ShoulderOf(m.Alive ? m.Posture : Posture.Prone);
            // (A man new to the camera: it starts behind him, walked or not.)
            if (_fresh)
            {
                // (Not behind a man turned back toward his own end: the camera taking the next man after the walked man
                // fell swung round to face its own side, and the keys walked him back; the Mac's playtest, 2026-12-20.)
                double ahead = SoldierShot.TowardEnemy(_side, root.WorldMap != null && root.WorldMap.UsEast);
                if (System.Math.Abs(SoldierShot.Wrap(heading - ahead)) > FreshTurnMost) heading = ahead;
                _yaw = heading; _shoulder = shoulder;
            }
            else
            {
                // (Walking him, the camera keeps the way the player turned it.)
                if (!Controlling) _yaw = SoldierShot.Turn(_yaw, heading, dt, SoldierShot.TurnRate);
                _shoulder += (shoulder - _shoulder) * (1 - System.Math.Exp(-dt * 4.0));
            }
            if (!Controlling && Time.unscaledTime - _lookedAt > SoldierShot.SettleAfter)
            {
                double k = System.Math.Exp(-dt * SoldierShot.SettleRate);
                _lookYaw *= k; _tilt *= k;
            }

            var g = root.Ground;
            var eye = SoldierShot.Place(feet.x, feet.y + _shoulder, feet.z, _yaw + _lookYaw, _tilt, _back,
                (x, z) => Over(root, g, x, Coords.SimZ((float)z)));
            var want = new Vector3((float)eye.X, (float)eye.Y, (float)eye.Z);
            // (Eased a little: his figure's small steps and the ground under the camera are not shaken into the picture.)
            _pos = _fresh ? want : Vector3.Lerp(_pos, want, 1f - Mathf.Exp(-dt * 12f));
            _fresh = false;
            pos = _pos;
            rot = Quaternion.Euler((float)eye.Pitch, (float)eye.Yaw, 0f);
            _lastPitch = eye.Pitch;
            if (Controlling && m.Alive) { _parapet = Parapet(root, g, feet, m, dt); AimPose(dt, feet, m, g, ref pos, ref rot, ref fov); }
            else { _ads = 0; _kick = _kickYaw = 0; _lens = 0f; CurrentLens = (float)SoldierShot.Lens; Shake = Vector2.zero; }
            return true;
        }
    }
}
