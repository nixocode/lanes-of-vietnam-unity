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
        /// How the walked man holds his rifle (PLAN §12.108; Commander sends it to the simulation as <see cref="Command.Aim"/>):
        /// from the hip (the over-the-shoulder lens), down the sights (the right button: the lens closes to
        /// <see cref="SightsLens"/>), or, a sniper's man, in the scope (the camera at his eye, <see cref="ScopeLens"/>, and
        /// the wheel turns it to <see cref="ScopeHighLens"/> and back).
        /// </summary>
        public Sight Aim { get; private set; }
        /// <summary>The scope at its higher power (the wheel, in the scope).</summary>
        public bool ScopeHigh { get; private set; }
        public const float SightsLens = 30f, ScopeLens = 8f, ScopeHighLens = 4f;

        /// <summary>The lens for a way of holding the rifle, degrees.</summary>
        public static float LensFor(Sight aim) => aim == Sight.Sights ? SightsLens : aim == Sight.Scope ? ScopeLens : aim == Sight.ScopeHigh ? ScopeHighLens : (float)SoldierShot.Lens;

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
        public void Look(float yaw, float tilt)
        {
            if (!On || (yaw == 0 && tilt == 0)) return;
            // (Down the sights or in the scope, a drag turns the view as much of the picture as it does with the lens open.)
            if (Aim != Sight.Hip) { float k = LensFor(Aim) / (float)SoldierShot.Lens; yaw *= k; tilt *= k; }
            // (Walking him, the camera's turn is the camera's: it does not settle back behind him.)
            if (Controlling) _yaw = SoldierShot.Wrap(_yaw + yaw);
            else _lookYaw = SoldierShot.Wrap(_lookYaw + yaw);
            _tilt = System.Math.Max(SoldierShot.MinTilt, System.Math.Min(SoldierShot.MaxTilt, _tilt + tilt));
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
            if (on) { _yaw = SoldierShot.Wrap(_yaw + _lookYaw); _lookYaw = 0; }
        }

        /// <summary>The wheel: in (+) or back (-), as the rig's zoom is.</summary>
        public void Dolly(float amount)
        {
            if (!On || amount == 0) return;
            // (In the scope, the wheel turns its power: up, the higher.)
            if (Aim >= Sight.Scope) { ScopeHigh = amount > 0; Aim = ScopeHigh ? Sight.ScopeHigh : Sight.Scope; return; }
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
            if (_fresh) { _yaw = heading; _shoulder = shoulder; }
            else
            {
                // (Walking him, the camera keeps the way the player turned it.)
                if (!Controlling) _yaw = SoldierShot.Turn(_yaw, heading, dt, SoldierShot.TurnRate);
                _shoulder += (shoulder - _shoulder) * (1 - System.Math.Exp(-dt * 4.0));
            }
            if (Time.unscaledTime - _lookedAt > SoldierShot.SettleAfter)
            {
                double k = System.Math.Exp(-dt * SoldierShot.SettleRate);
                _lookYaw *= k; _tilt *= k;
            }

            var g = root.Ground;
            var eye = SoldierShot.Place(feet.x, feet.y + _shoulder, feet.z, _yaw + _lookYaw, _tilt, _back,
                (x, z) => g.HeightAt(x, Coords.SimZ((float)z)));
            var want = new Vector3((float)eye.X, (float)eye.Y, (float)eye.Z);
            // (Eased a little: his figure's small steps and the ground under the camera are not shaken into the picture.)
            _pos = _fresh ? want : Vector3.Lerp(_pos, want, 1f - Mathf.Exp(-dt * 12f));
            _fresh = false;
            pos = _pos;
            rot = Quaternion.Euler((float)eye.Pitch, (float)eye.Yaw, 0f);
            if (Controlling && Aim != Sight.Hip)
            {
                fov = LensFor(Aim);
                // In the scope, the camera is his eye: where his head is as he lies, kneels or stands, looking the way the
                // camera looks, a degree down (a man at a hundred metres is that far under the level of a kneeling man's eye).
                if (Aim >= Sight.Scope)
                {
                    pos = feet + Vector3.up * (float)(Gunnery.Eyes(m.Alive ? m.Posture : Posture.Prone) + 0.05);
                    rot = Quaternion.Euler(1f + (float)_tilt, (float)(_yaw + _lookYaw), 0f);
                }
            }
            return true;
        }
    }
}
