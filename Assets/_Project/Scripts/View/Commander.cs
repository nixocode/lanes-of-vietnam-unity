using System;
using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The player's hand on the battle: pick a squad, give it an order
    /// (PLAN §5.1).
    ///
    /// Every control is a public method — <see cref="SelectAt"/>,
    /// <see cref="Cycle"/>, <see cref="Clear"/>, <see cref="Give"/> — and the
    /// keyboard and mouse only call them. UIAudit calls the same methods, so a
    /// control the audit proves is a control the player has; the three.js
    /// build's audit "cleared" a button it never clicked.
    ///
    /// Orders go to the simulation as commands, applied at the next tick
    /// boundary, so a match stays a pure function of (seed, plans, commands).
    /// </summary>
    public sealed class Commander : MonoBehaviour
    {
        public GameRoot Root;
        public Deployer Deployer;

        /// <summary>Set by the HUD: a click on the HUD is not a click on the battlefield.</summary>
        public Func<bool> HudHasPointer = () => false;

        /// <summary>The selected squad's id, or -1.</summary>
        public int Selected { get; private set; } = -1;

        /// <summary>Screen radius, in pixels at 1080p, within which a click finds a man.</summary>
        public float PickRadius = 34f;

        /// <summary>Chest height: where a man is picked, and where his ring is drawn.</summary>
        public const float Chest = 1.25f;

        /// <summary>Every action taken, for UIAudit and for anyone reading a replay.</summary>
        public readonly List<string> Log = new List<string>();

        public event Action<int> SelectionChanged;

        private Camera Cam => Root.CameraRig.Camera;
        /// <summary>How far the pointer moves before a left press is a pan, not a click.</summary>
        public const float DragPixels = 8f;
        private Vector2 _press;
        private bool _pressed, _panning;
        private SimState State => Root.Driver.State;
        private SimState _selectedOf;

        /// <summary>A press of F shorter than this, seconds, is a tap: the glasses stay up until F again or Escape.</summary>
        public const float GlassesTap = 0.3f;
        // The glasses are up because of the key; tapped up, and kept so; and when the key went down.
        private bool _glassesByKey, _glassesKept;
        private float _glassesFrom;
        /// <summary>The frame Escape lowered glasses kept up, so the same press does not open the settings too (Screens).</summary>
        public int GlassesDownFrame { get; private set; } = -1;

        private void LowerGlasses()
        {
            Root.CameraRig.FieldGlasses = false;
            _glassesByKey = _glassesKept = false;
        }

        /// <summary>
        /// The camera follows the selected squad (Space): along the line, wherever its men are, in any view, until Space
        /// again, a pan by hand, or the squad is gone. Another squad selected, it follows that one.
        /// </summary>
        public bool FollowSelected()
        {
            if (Selected < 0 || Root.Driver == null) return false;
            var st = State;
            int id = Selected;
            Root.CameraRig.StartFollow(() => ReferenceEquals(Root.Driver.State, st) && id < st.Squads.Count && Squads.AnyAlive(st, id)
                ? (float?)st.Squads[id].AnchorX : null);
            Log.Add($"follow squad {id}");
            return true;
        }

        /// <summary>
        /// The camera follows the fighting (FightWatch; the owner, 2026-12-04: "a moving camera that tracks where the
        /// action is"). On from the start of every match a player plays; O turns it off and on. A pan by hand lets go of
        /// it, and it takes the camera up again once nothing has moved the camera for <see cref="FightResume"/> seconds
        /// (not with a card in hand, nor while it follows a squad). Off under a capture, the frame-time probe and a batch
        /// run of the tests, whose cameras are put where they are wanted: the probe's <c>follow=fight</c> turns it on.
        /// </summary>
        public bool FightCamera = true;
        public const float FightResume = 20f;
        /// <summary>Is the camera following the fighting now?</summary>
        public bool FollowingFight => _fightFollow != null && Root.CameraRig.Follow == _fightFollow;
        private FightWatch _fight;
        /// <summary>The page's <c>follow=fight</c>: the fight camera on while measuring (read once: the address does not change).</summary>
        private static bool FightAsked => _fightAsked ??= PerfProbe.Param("follow") == "fight";
        private static bool? _fightAsked;
        private System.Func<float?> _fightFollow;
        private float _camStillSince, _camLastTarget = float.NaN;

        /// <summary>Hand the camera to the fighting, from now on (until a pan by hand).</summary>
        public void FollowFight()
        {
            var rig = Root.CameraRig;
            _fight ??= new FightWatch(CameraRig.PanLimit);
            _fightFollow ??= () => _fight.Fight ?? Root.CameraRig.TargetX;
            rig.StartFollow(_fightFollow);
            Log.Add("follow the fight");
        }

        private void WatchTheFight(bool newMatch)
        {
            var rig = Root.CameraRig;
            _fight ??= new FightWatch(CameraRig.PanLimit);
            _fight.Feed(State);
            // (Asked again every frame: the probe may start after the first match has.)
            bool measured = (CaptureSettings.Active != null || PerfProbe.Running || Application.isBatchMode) && !FightAsked;
            if (measured && (FightCamera || FollowingFight)) { FightCamera = false; if (FollowingFight) rig.StopFollow(); }
            if (newMatch)
            {
                if (FightCamera) FollowFight();
                _camStillSince = Time.unscaledTime; _camLastTarget = rig.TargetX;
                return;
            }
            // Let go by a pan: taken up again once the camera has been left alone a while.
            if (rig.TargetX != _camLastTarget || rig.Follow != null) { _camLastTarget = rig.TargetX; _camStillSince = Time.unscaledTime; }
            bool cardInHand = Deployer != null && Deployer.Armed != null;
            if (FightCamera && rig.Follow == null && !cardInHand && Time.unscaledTime - _camStillSince > FightResume) FollowFight();
        }

        private void Update()
        {
            // A new match: what was selected was a squad of the last one. (Its number may be past the end of this one's
            // squads, now that a player's Americans open with nobody, PLAN §12.52.)
            bool newMatch = false;
            if (Root != null && Root.Driver != null && !ReferenceEquals(State, _selectedOf)) { _selectedOf = State; newMatch = true; _held = -1; _retake = false; if (Selected >= 0) Clear(); }
            if (Root != null && Root.Driver != null && Root.CameraRig != null) WatchTheFight(newMatch);
            if (CaptureSettings.Active != null) return;
            // One owner per click: an armed card takes the left click (to place
            // it), the HUD takes clicks on itself, and only then is it a pick.
            bool cardInHand = Deployer != null && (Deployer.Armed != null || Deployer.DisarmedFrame == Time.frameCount);
            // The left button selects on release if it did not move; moved more
            // than a few pixels, it drags the camera along the line instead.
            // (Walking a man, the left button is his trigger: AimHeld.)
            if (Input.GetMouseButtonDown(0) && !cardInHand && !HudHasPointer() && !Root.CameraRig.Soldier.Controlling)
            {
                _press = Input.mousePosition;
                _pressed = true;
                _panning = false;
            }
            if (_pressed && Input.GetMouseButton(0))
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                // In a browser the rig reads the drag itself (LovInput.jslib); here it only stops being a click.
                if (Root.CameraRig.BrowserDragging) _panning = true;
#else
                if (!_panning && ((Vector2)Input.mousePosition - _press).magnitude > DragPixels)
                {
                    _panning = true;
                    Root.CameraRig.BeginDrag(_press);
                }
                if (_panning) Root.CameraRig.DragTo(Input.mousePosition);
#endif
            }
            if (_pressed && Input.GetMouseButtonUp(0))
            {
                if (!_panning) SelectAt(_press);
                else Root.CameraRig.EndDrag();
                _pressed = _panning = false;
            }
            if (Input.GetKeyDown(KeyCode.Tab)) Cycle(Input.GetKey(KeyCode.LeftShift) ? -1 : 1);
            var rig = Root.CameraRig;
            // Escape puts an armed card away first, then glasses kept up; only then does a press clear the selection.
            if (Input.GetKeyDown(KeyCode.Escape) && !cardInHand && UI.Hud.EscapeTakenFrame != Time.frameCount)
            {
                if (_glassesByKey && rig.FieldGlasses) { LowerGlasses(); GlassesDownFrame = Time.frameCount; }
                else if (rig.Soldier.Controlling) { HandBack(); SoldierOutFrame = Time.frameCount; }
                else if (rig.Soldier.On) { ToggleSoldierView(); SoldierOutFrame = Time.frameCount; }
                else Clear();
            }
            // Space: the camera follows the selected squad along the line, until Space again or a pan by hand.
            if (Input.GetKeyDown(KeyCode.Space) && rig.Soldier.Controlling) ToggleOnMe();
            else if (Input.GetKeyDown(KeyCode.Space))
            {
                if (rig.Follow != null && !FollowingFight) { rig.StopFollow(); Log.Add("follow off"); }
                else if (!FollowSelected() && FollowingFight) { rig.StopFollow(); Log.Add("follow off"); }
            }
            // S: the soldier's view, over a man's shoulder, and out of it.
            // (Walking a man, S is a step back: the way out is Escape, or U to give him back.)
            // (Nor for a moment after the man he walked was killed: S was his walk back a moment ago, and it took the camera
            // out of the soldier's view. Found trying the build, 2026-12-07.)
            if (Input.GetKeyDown(KeyCode.S) && !rig.Soldier.Controlling && !_retake && Time.unscaledTime - _heldLostAt > HeldLostKeys) ToggleSoldierView();
            // U: take the man the camera is on (or the selected squad's leader) and walk him; U again gives him back.
            if (Input.GetKeyDown(KeyCode.U)) ToggleControl();
            DriveHeld();
            AimHeld();
            // O: the camera follows the fighting, or stops (and stays stopped until O again).
            if (Input.GetKeyDown(KeyCode.O))
            {
                if (FollowingFight) { FightCamera = false; rig.StopFollow(); Log.Add("fight camera off"); }
                else { FightCamera = true; FollowFight(); }
            }
            if (Input.GetKeyDown(KeyCode.Alpha1)) Give(Order.Advance);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Give(Order.Hold);
            // Three orders. (Bound was the third until playtest 9: since Senses it did nothing a march did not, and
            // with Tactics a squad in contact moves by bounds by itself. 4 was fall back then, and still is.)
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Alpha4)) Give(Order.Fallback);
            if (Input.GetKeyDown(KeyCode.Alpha0)) Give(null);
            // Field glasses (F). Held, they are up until it is let go; tapped, until F again or Escape. The owner,
            // 2026-11-20: "the F feature doesnt quite work": a tap raised them and dropped them in the same moment.
            // While the key has them up they look where the pointer is, as a head turns with the eyes. Press and
            // release, not "is the key down": assigning the key's state every frame overwrote any other source of the
            // glasses (UIAudit caught it; a HUD button would have been dead the same way).
            if (Input.GetKeyDown(KeyCode.F))
            {
                if (_glassesByKey && _glassesKept && rig.FieldGlasses) LowerGlasses();
                else
                {
                    rig.AimGlasses(Cam.ScreenToViewportPoint(Input.mousePosition));
                    rig.FieldGlasses = true;
                    _glassesByKey = true;
                    _glassesKept = false;
                    _glassesFrom = Time.unscaledTime;
                }
            }
            if (Input.GetKeyUp(KeyCode.F) && _glassesByKey && !_glassesKept)
            {
                if (Time.unscaledTime - _glassesFrom < GlassesTap) _glassesKept = true;
                else LowerGlasses();
            }
            if (_glassesByKey && !rig.FieldGlasses) _glassesByKey = _glassesKept = false;    // lowered by someone else
            if (_glassesByKey) rig.AimGlasses(Cam.ScreenToViewportPoint(Input.mousePosition));
            if (Selected >= 0 && !Squads.AnyAlive(State, Selected)) Clear();
        }

        /// <summary>
        /// The soldier's view (S, the HUD's SOLDIER; the owner, 2026-12-07: "a soldiers view ... like a gta perspective"):
        /// over the shoulder of the selected squad's leader, or with none selected of the man nearest the middle of the
        /// picture; and out again, to the view it came from. Only the player's own men. Returns whether it is on.
        /// </summary>
        public bool ToggleSoldierView()
        {
            var eye = Root.CameraRig.Soldier;
            if (eye.On) { eye.Leave(); Log.Add("soldier's view off"); return false; }
            if (Root.Driver == null || !eye.Enter(State, Root.PlayerSide, Selected, Root.CameraRig.X)) return false;
            Log.Add($"soldier's view: man {eye.Man}");
            return true;
        }

        // --- the man the player walks (MatchOptions.Possess, PLAN §12.107) ------------------------------------------------

        /// <summary>
        /// U, or the HUD's TAKE: take the man the camera is over (into the soldier's view first, over the selected squad's
        /// leader, if it is not there yet) and walk him: W A S D relative to the camera, Shift to run, C on a knee, Z flat,
        /// Space his squad "on me", Q and E turn the camera. U again (or Escape) gives him back to his squad, and the camera
        /// stays on him. His squad is selected, so 1, 2, 3 and 0 order it as ever. Returns whether a man is walked now.
        /// </summary>
        public bool ToggleControl()
        {
            var eye = Root.CameraRig.Soldier;
            if (eye.Controlling) { HandBack(); return false; }
            if (Root.Driver == null || Root.Options == null || !Root.Options.Possess) return false;
            if (!eye.On && !eye.Enter(State, Root.PlayerSide, Selected, Root.CameraRig.X)) return false;
            int id = eye.Man;
            if (!Possess.CanTake(State, Root.PlayerSide, id)) { Log.Add($"cannot take man {id}"); return false; }
            Root.Driver.Match.Issue(Command.Take(Root.PlayerSide, id));
            eye.SetControlling(true);
            _held = id; _sentMoving = false; _sentRun = false; _sentDx = _sentDz = 0; _stance = State.Men[id].Posture; _sentStance = _stance;
            _sentAt = -1f;
            _aimSent = Sight.Hip; _triggerSent = false; _aimAt = -1f; _firing = false;
            if (_sights == null) _sights = gameObject.AddComponent<UI.SightsOverlay>();
            SetSelected(State.Men[id].Squad, $"take man {id}");
            Log.Add($"take man {id}");
            return true;
        }

        /// <summary>Give the man back to his squad's mind; the camera stays over his shoulder, watching.</summary>
        public void HandBack()
        {
            var eye = Root.CameraRig.Soldier;
            if (_held >= 0 && Root.Driver != null) Root.Driver.Match.Issue(Command.Release(Root.PlayerSide));
            eye.SetControlling(false);
            if (_held >= 0) Log.Add($"give back man {_held}");
            _held = -1;
        }

        /// <summary>Space while walking a man: his squad keeps with him, or goes back to its own way (an order ends it too).</summary>
        public void ToggleOnMe()
        {
            if (_held < 0 || Root.Driver == null) return;
            var sq = State.Men[_held].Squad;
            bool on = !(sq >= 0 && sq < State.Squads.Count && State.Squads[sq].OnMe);
            Root.Driver.Match.Issue(Command.Rally(Root.PlayerSide, on));
            Log.Add(on ? "on me" : "on me off");
        }

        /// <summary>The man walked now, by number, or -1; and whether his squad is "on me".</summary>
        public int Held => _held;
        public bool OnMe => _held >= 0 && State.Men[_held].Squad >= 0 && State.Men[_held].Squad < State.Squads.Count && State.Squads[State.Men[_held].Squad].OnMe;

        /// <summary>Seconds between two steers sent while only the way he goes turns (the camera turning, a curve).</summary>
        public const float SteerEvery = 0.05f;
        /// <summary>Degrees the way he goes must turn before a new steer is sent for it.</summary>
        public const float SteerTurn = 2f;
        private int _held = -1;
        /// <summary>Seconds after the walked man is killed that S does not take the camera out, and that the next man is taken.</summary>
        public const float HeldLostKeys = 1.5f, RetakeWithin = 8f;
        private float _heldLostAt = -100f;
        private bool _retake;
        private bool _sentMoving, _sentRun;
        private double _sentDx, _sentDz;
        private Posture _stance, _sentStance;
        private float _sentAt = -1f;

        // Each frame the player walks a man: what the keys ask of him, sent as a command when it changes (the simulation
        // applies it at its next tick and holds it until the next). His death, or the view left, gives him back.
        private void DriveHeld()
        {
            var eye = Root.CameraRig.Soldier;
            // (The man he walked was killed: once the camera has gone on to another of his side, alive, that one is his.)
            if (_held < 0 && _retake)
            {
                if (!eye.On || Root.Driver == null || Time.unscaledTime - _heldLostAt > RetakeWithin) _retake = false;
                else if (eye.Man >= 0 && eye.Man < State.Men.Count && State.Men[eye.Man].Alive && Possess.CanTake(State, Root.PlayerSide, eye.Man))
                { _retake = false; ToggleControl(); }
            }
            if (_held < 0) { if (eye.Controlling) eye.SetControlling(false); return; }
            if (Root.Driver == null || !eye.On || !eye.Controlling || _held >= State.Men.Count || !State.Men[_held].Alive || eye.Man != _held)
            {
                // Killed: the keys that walked him are let alone a moment, and the next man the camera goes to is taken.
                if (Root.Driver != null && _held < State.Men.Count && !State.Men[_held].Alive) { _heldLostAt = Time.unscaledTime; _retake = true; }
                HandBack(); return;
            }
            if (HudHasPointer() && Input.GetMouseButton(0)) return;
            // The keys: ahead and back, to each side, relative to where the camera looks along the ground.
            float ahead = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            float aside = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            if (Input.GetKeyDown(KeyCode.C)) _stance = _stance == Posture.Crouched ? Posture.Standing : Posture.Crouched;
            if (Input.GetKeyDown(KeyCode.Z)) _stance = _stance == Posture.Prone ? Posture.Standing : Posture.Prone;
            bool run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            // (Running gets him up: the way a man runs.)
            if (run && (ahead != 0 || aside != 0)) _stance = Posture.Standing;
            // From the camera's heading (world: 0 along +z) to the simulation's x and z (z the world's turned round).
            double h = eye.Heading * System.Math.PI / 180, sin = System.Math.Sin(h), cos = System.Math.Cos(h);
            double dx = ahead * sin + aside * cos, dz = -ahead * cos + aside * sin;
            double len = System.Math.Sqrt(dx * dx + dz * dz);
            bool moving = len > 1e-6;
            if (moving) { dx /= len; dz /= len; } else { dx = dz = 0; }
            bool changed = moving != _sentMoving || run != _sentRun || _stance != _sentStance;
            if (!changed && moving && Time.unscaledTime - _sentAt >= SteerEvery)
            {
                double turned = System.Math.Abs(SoldierShot.Wrap((System.Math.Atan2(dx, dz) - System.Math.Atan2(_sentDx, _sentDz)) * 180 / System.Math.PI));
                changed = turned > SteerTurn;
            }
            if (!changed) return;
            Root.Driver.Match.Issue(Command.Steer(Root.PlayerSide, dx, dz, run, _stance));
            _sentMoving = moving; _sentRun = run; _sentStance = _stance; _sentDx = dx; _sentDz = dz; _sentAt = Time.unscaledTime;
        }

        // --- his rifle (MatchOptions.Possess, stage 2, PLAN §12.108) -----------------------------------------------------

        /// <summary>Pixels (at 1080 high) from the crosshair a man's chest may be and the round be meant for him, by how the rifle is held.</summary>
        public static readonly float[] AimPixels = { 70f, 45f, 60f, 60f };
        /// <summary>Metres the aim must move before a new aim is sent for it (and no oftener than <see cref="SteerEvery"/>).</summary>
        public const float AimMove = 0.3f;
        private Sight _aimSent;
        private bool _triggerSent, _firing;
        private int _onSent = -1;
        private double _offSent;
        private double _aimX, _aimZ;
        private float _aimAt = -1f;
        private UI.SightsOverlay _sights;

        /// <summary>Where the crosshair is on the ground (sim x and z), as last sent; and whether the round is meant for a man.</summary>
        public (double x, double z) AimPoint => (_aimX, _aimZ);
        public int AimedAt { get; private set; } = -1;

        // Each frame the player walks a man: the right button raises the sights (a sniper's man, his scope), the left fires,
        // R changes the magazine, T throws a grenade where the crosshair is. Where it is: where the line through the middle of
        // the picture meets the ground (and the enemy whose body it passes, if any); else, over the skyline, along the way the
        // camera looks as far as his rifle carries.
        private void AimHeld()
        {
            var eye = Root.CameraRig.Soldier;
            if (_held < 0 || !eye.Controlling || Root.Driver == null || _held >= State.Men.Count) { AimedAt = -1; return; }
            var me = State.Men[_held];
            bool onHud = HudHasPointer();
            bool scoped = Possess.Scoped(State, me);
            bool up = Input.GetMouseButton(1) && !onHud;
            eye.SetAim(up ? (scoped ? Sight.Scope : Sight.Sights) : Sight.Hip);
            if (Input.GetMouseButtonDown(0) && !onHud) _firing = true;
            if (!Input.GetMouseButton(0)) _firing = false;

            // The man under the crosshair, or the ground. With a mouse, free aim (the owner, 2026-12-09: "no aim assist"):
            // a man is under it only if the line through the middle of the picture passes his body, as he is drawn, within
            // Tune.AimWidth; the round goes where the crosshair is, and the simulation's scatter decides. On a phone, aim
            // assist: the enemy whose chest is nearest the middle of the picture, within a few pixels of it.
            var ray = Cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            int on = -1;
            double off = 0;
            if (Application.isMobilePlatform)
            {
                float best = AimPixels[(int)eye.Aim] * Screen.height / 1080f;
                var middle = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                foreach (var m in State.Men)
                {
                    if (!m.Alive || m.Side == Root.PlayerSide) continue;
                    var p = Cam.WorldToScreenPoint(ChestOf(m.Id));
                    if (p.z <= 0) continue;
                    float d = Vector2.Distance(middle, new Vector2(p.x, p.y));
                    if (d < best) { best = d; on = m.Id; }
                }
            }
            else
            {
                // Of the men the line passes within a body's breadth of, the nearest along it (the round meets him first);
                // failing any, the one it passes nearest, within the width its scatter may still find him.
                float near = (float)Tune.AimWidth[(int)eye.Aim], hit = (float)Tune.AimHitRadius;
                float firstAlong = float.MaxValue, bestOff = float.MaxValue;
                int struck = -1, grazed = -1;
                foreach (var m in State.Men)
                {
                    if (!m.Alive || m.Side == Root.PlayerSide) continue;
                    var (foot, head) = BodyOf(m.Id);
                    float d = RayToSegment(ray, foot, head, out float along);
                    if (along <= 0f || d > near) continue;
                    if (d <= hit) { if (along < firstAlong) { firstAlong = along; struck = m.Id; off = d; } }
                    else if (struck < 0 && d < bestOff) { bestOff = d; grazed = m.Id; }
                }
                if (struck >= 0) on = struck;
                else if (grazed >= 0) { on = grazed; off = bestOff; }
            }
            AimedAt = on;
            double x, z;
            if (on >= 0 && Application.isMobilePlatform) { var (ox, oz) = Root.ArmyView.Where(Root.Driver, on); x = ox; z = oz; }
            else
            {
                double reach = Arms.Of(State, me).Range * (eye.Aim >= Sight.Scope ? Tune.AimReachScope : Tune.AimReach);
                var (hx, hz) = Root.ArmyView.Where(Root.Driver, _held);
                var flat = new Vector3(ray.direction.x, 0f, ray.direction.z).normalized;
                x = hx + flat.x * reach; z = hz - flat.z * reach;
                for (float t = 1f; t < reach + 20f; t += 1f)
                {
                    var w = ray.GetPoint(t);
                    double sz = Coords.SimZ(w.z);
                    if (w.y > Root.Ground.HeightAt(w.x, sz)) continue;
                    x = w.x; z = sz;
                    break;
                }
            }

            bool changed = eye.Aim != _aimSent || _firing != _triggerSent || on != _onSent || (on >= 0 && Math.Abs(off - _offSent) > 0.1);
            if (!changed && Time.unscaledTime - _aimAt >= SteerEvery)
                changed = (x - _aimX) * (x - _aimX) + (z - _aimZ) * (z - _aimZ) > AimMove * AimMove;
            if (changed)
            {
                Root.Driver.Match.Issue(Command.Aim(Root.PlayerSide, x, z, eye.Aim, _firing, on, off));
                _aimSent = eye.Aim; _triggerSent = _firing; _onSent = on; _offSent = off; _aimX = x; _aimZ = z; _aimAt = Time.unscaledTime;
            }
            if (Input.GetKeyDown(KeyCode.R)) { Root.Driver.Match.Issue(Command.Reload(Root.PlayerSide)); Log.Add("reload"); }
            if (Input.GetKeyDown(KeyCode.T)) { Root.Driver.Match.Issue(Command.Throw(Root.PlayerSide, x, z)); Log.Add("grenade"); }
        }

        /// <summary>The frame Escape took the camera out of the soldier's view, so the same press does not open the settings too (Screens).</summary>
        public int SoldierOutFrame { get; private set; } = -1;

        /// <summary>
        /// A man's body as the crosshair finds it: a line from just above his feet to his head, as he is drawn, by posture
        /// (lying flat, a short one near the ground: Tune.AimHitRadius either side of it is his breadth).
        /// </summary>
        public (Vector3 foot, Vector3 head) BodyOf(int manId)
        {
            var (x, z) = Root.ArmyView.Where(Root.Driver, manId);
            var m = State.Men[manId];
            float ground = (float)Root.Ground.HeightAt(x, z) + (float)m.High;
            float top = m.Posture == Posture.Prone ? 0.35f : m.Posture == Posture.Crouched ? 1.05f : 1.6f;
            float bottom = m.Posture == Posture.Prone ? 0.15f : 0.25f;
            return (Coords.World(x, z, ground + bottom), Coords.World(x, z, ground + top));
        }

        /// <summary>How near a ray passes a segment (m), and how far along the ray that is.</summary>
        private static float RayToSegment(Ray ray, Vector3 a, Vector3 b, out float along)
        {
            Vector3 u = ray.direction, v = b - a, w = ray.origin - a;
            float uu = 1f, uv = Vector3.Dot(u, v), vv = Vector3.Dot(v, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w);
            float den = uu * vv - uv * uv;
            float s = den > 1e-6f ? Mathf.Clamp01((uu * vw - uv * uw) / den) : 0f;
            along = Mathf.Max(0f, Vector3.Dot(a + v * s - ray.origin, u));
            var onRay = ray.origin + u * along;
            // (Back onto the segment from the ray's point, once more, for the clamp.)
            s = vv > 1e-6f ? Mathf.Clamp01(Vector3.Dot(onRay - a, v) / vv) : 0f;
            var onBody = a + v * s;
            along = Vector3.Dot(onBody - ray.origin, u);
            return Vector3.Distance(ray.origin + u * Mathf.Max(0f, along), onBody);
        }

        /// <summary>
        /// World position of a man's chest this frame, by posture: a ring at a
        /// standing man's chest floats in the air over a man lying flat.
        /// </summary>
        public Vector3 ChestOf(int manId)
        {
            var (x, z) = Root.ArmyView.Where(Root.Driver, manId);
            var m = State.Men[manId];
            float h = m.Posture == Posture.Prone ? 0.32f : m.Posture == Posture.Crouched ? 0.85f : Chest;
            return Coords.World(x, z, (float)Root.Ground.HeightAt(x, z) + h + (float)m.High);
        }

        /// <summary>
        /// Select the squad of the man nearest a screen point, if he is one of
        /// ours and near enough. No physics: the men are a hundred points, and
        /// projecting them is cheaper and exact.
        /// </summary>
        public bool SelectAt(Vector2 screen)
        {
            float best = PickRadius * Screen.height / 1080f;
            int bestSquad = -1;
            foreach (var m in State.Men)
            {
                if (!m.Alive || m.Side != Root.PlayerSide) continue;
                var p = Cam.WorldToScreenPoint(ChestOf(m.Id));
                if (p.z <= 0) continue;
                float d = Vector2.Distance(screen, new Vector2(p.x, p.y));
                if (d < best) { best = d; bestSquad = m.Squad; }
            }
            if (bestSquad < 0) return false;
            SetSelected(bestSquad, $"select squad {bestSquad} by click");
            return true;
        }

        /// <summary>Own squads with men alive, nearest the camera first.</summary>
        public List<int> OwnSquadsByDistance()
        {
            var ids = new List<(int id, float d)>();
            foreach (var sq in State.Squads)
            {
                if (sq.Side != Root.PlayerSide) continue;
                if (!Squads.AnyAlive(State, sq.Id)) continue;
                ids.Add((sq.Id, Mathf.Abs((float)sq.AnchorX - Root.CameraRig.X)));
            }
            ids.Sort((a, b) => a.d != b.d ? a.d.CompareTo(b.d) : a.id.CompareTo(b.id));
            return ids.ConvertAll(t => t.id);
        }

        /// <summary>
        /// Tab: the first press takes the own squad nearest the camera; each
        /// press after steps along the line (Shift steps back), so every squad
        /// is visited in turn rather than the two nearest ping-ponging as the
        /// camera follows. The camera goes to each.
        /// </summary>
        public bool Cycle(int dir = 1)
        {
            var nearest = OwnSquadsByDistance();
            if (nearest.Count == 0) return false;
            var alongLine = new List<int>(nearest);
            alongLine.Sort((a, b) => State.Squads[a].AnchorX != State.Squads[b].AnchorX
                ? State.Squads[a].AnchorX.CompareTo(State.Squads[b].AnchorX) : a.CompareTo(b));
            int i = alongLine.IndexOf(Selected);
            int next = i < 0 ? nearest[0] : alongLine[((i + dir) % alongLine.Count + alongLine.Count) % alongLine.Count];
            SetSelected(next, $"cycle to squad {next}");
            Root.CameraRig.Focus((float)State.Squads[next].AnchorX);
            return true;
        }

        /// <summary>Select a squad by id (the tactical strip, capture). Own squads only.</summary>
        public bool SelectSquad(int id)
        {
            if (id < 0 || id >= State.Squads.Count || State.Squads[id].Side != Root.PlayerSide) return false;
            SetSelected(id, $"select squad {id}");
            return true;
        }

        public void Clear()
        {
            if (Selected < 0) return;
            SetSelected(-1, "clear selection");
        }

        /// <summary>
        /// Give the selected squad an order, or hand it back to the plan (null).
        /// Returns false when there is nothing selected. Whether the squad
        /// obeys is the simulation's call: a broken squad does not take orders.
        /// </summary>
        public bool Give(Order? order)
        {
            if (Selected < 0) return false;
            Root.Driver.Match.Issue(Command.OrderSquad(Root.PlayerSide, Selected, order));
            Log.Add($"order squad {Selected}: {(order.HasValue ? order.Value.ToString() : "auto")}");
            return true;
        }

        private void SetSelected(int id, string why)
        {
            // (A squad selected is one of this match's: one selected before the Commander's first frame of a match, as a
            // capture's sel= is, is not cleared as the last match's.)
            if (id >= 0 && Root != null && Root.Driver != null) _selectedOf = State;
            if (id == Selected) return;
            Selected = id;
            Log.Add(why);
            // (Over a man's shoulder, another squad selected: over its leader's.)
            if (id >= 0 && Root != null && Root.CameraRig != null) Root.CameraRig.Soldier.ToSquad(id);
            // (The camera following the squad that was selected follows the one that is; with none, it stops.)
            if (Root != null && Root.CameraRig != null && Root.CameraRig.Follow != null)
            {
                if (id >= 0) FollowSelected();
                else Root.CameraRig.StopFollow();
            }
            SelectionChanged?.Invoke(id);
        }
    }
}
