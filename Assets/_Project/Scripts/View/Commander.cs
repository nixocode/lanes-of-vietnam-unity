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

        private bool _camLogging;
        private CombatView _combat;
        private static bool? _camLog;

        /// <summary>
        /// ?camlog=1: while a man is walked, the camera's place and his, as drawn, at the end of every frame the page shows,
        /// for telling a camera that moves every frame from one that steps with the simulation (PLAN §12.142).
        /// </summary>
        private System.Collections.IEnumerator CamLog()
        {
            var end = new WaitForEndOfFrame();
            _combat = FindAnyObjectByType<CombatView>();
            while (true)
            {
                yield return end;
                if (_held < 0 || Root == null || Root.Driver == null || Cam == null) continue;
                var c = Cam.transform.position;
                var (mx, mz) = Root.ArmyView.Where(Root.Driver, _held);
                Debug.Log($"[LOV] cam f{Time.frameCount} t{Time.unscaledTime:F4} tick {State.Tick} c {c.x:F4} {c.y:F4} {c.z:F4} "
                          + $"r {Cam.transform.eulerAngles.y:F3} m {mx:F4} {mz:F4} aim {Root.CameraRig.Soldier.Aim} moving {_sentMoving}"
                          + (_combat != null ? $" tracers {_combat.Tracers} traces {_combat.Traces} drops {_combat.Drops} puffs {_combat.Puffs}" : ""));
            }
        }

        private void Update()
        {
            if (!_camLogging && (_camLog ??= PerfProbe.Param("camlog") == "1")) { _camLogging = true; StartCoroutine(CamLog()); }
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
                if (!_panning) ClickAt(_press);
                else Root.CameraRig.EndDrag();
                _pressed = _panning = false;
            }
            // ] and [: the next squad along the line, and the one before (Tab until PLAN §12.132: Tab takes a man now).
            if (Controls.Down(Controls.Act.NextSquad)) Cycle(1);
            if (Controls.Down(Controls.Act.PrevSquad)) Cycle(-1);
            var rig = Root.CameraRig;
            // The pointer let go while he is walked (the browser's Escape, which a page with the pointer locked never sees, or
            // the window left): the match stops, and a click on the field carries on, the man still his (PLAN §12.132).
            if (rig.TakeLockLost() && rig.Soldier.Controlling && !Root.Paused) { Root.Paused = true; AwaitingClick = true; Log.Add("pointer let go: paused"); }
            if (AwaitingClick)
            {
                if (!rig.Soldier.Controlling || !Root.Paused) AwaitingClick = false;
                else if (Input.GetMouseButtonDown(0) && !HudHasPointer()) { AwaitingClick = false; Root.Paused = false; rig.SetMouseLock(true); _resumedFrame = Time.frameCount; Log.Add("carry on"); }
            }
            // Escape puts an armed card away first, then glasses kept up; only then does a press clear the selection.
            if (Controls.Down(Controls.Act.Menu) && !cardInHand && UI.Hud.EscapeTakenFrame != Time.frameCount)
            {
                if (_glassesByKey && rig.FieldGlasses) { LowerGlasses(); GlassesDownFrame = Time.frameCount; }
                // (Walking a man, Escape is the menu, and he is still his when the menu is put away: PLAN §12.132. Tab gives him
                // back. Until then Escape gave him back and left the soldier's view, the owner's word of 2026-12-08.)
                else if (rig.Soldier.Controlling) { AwaitingClick = false; OpenMenu?.Invoke(); SoldierOutFrame = Time.frameCount; }
                else if (rig.Soldier.On) { ToggleSoldierView(); SoldierOutFrame = Time.frameCount; }
                else Clear();
            }
            // Space: walking a man, his squad on him; else the camera follows the selected squad, until Space again or a pan.
            if (Controls.Down(Controls.Act.OnMe)) ToggleOnMe();
            else if (Controls.Down(Controls.Act.Follow))
            {
                if (rig.Follow != null && !FollowingFight) { rig.StopFollow(); Log.Add("follow off"); }
                else if (!FollowSelected() && FollowingFight) { rig.StopFollow(); Log.Add("follow off"); }
            }
            // Tab: take the selected squad's leader (into the soldier's view over him) and walk him; Tab again gives him back
            // and the battle view with him (the owner, 2026-12-08, on a card: "Tab, same key both ways"; S and U before).
            if (Controls.Down(Controls.Act.Take)) TakeOrGive();
            // X: a man of his in the next lane, in place of this one.
            if (Controls.Down(Controls.Act.NextLane)) NextLane();
            DriveHeld();
            AimHeld();
            // O: the camera follows the fighting, or stops (and stays stopped until O again).
            if (Controls.Down(Controls.Act.FightCamera)) ToggleFightCamera();
            if (Controls.Down(Controls.Act.Advance)) Give(Order.Advance);
            if (Controls.Down(Controls.Act.Hold)) Give(Order.Hold);
            // Three orders. (Bound was the third until playtest 9: since Senses it did nothing a march did not, and
            // with Tactics a squad in contact moves by bounds by itself. 4 was fall back then, and still is.)
            if (Controls.Down(Controls.Act.Fallback)) Give(Order.Fallback);
            if (Controls.Down(Controls.Act.Auto)) Give(null);
            // Field glasses (F). Held, they are up until it is let go; tapped, until F again or Escape. The owner,
            // 2026-11-20: "the F feature doesnt quite work": a tap raised them and dropped them in the same moment.
            // While the key has them up they look where the pointer is, as a head turns with the eyes. Press and
            // release, not "is the key down": assigning the key's state every frame overwrote any other source of the
            // glasses (UIAudit caught it; a HUD button would have been dead the same way).
            if (Controls.Down(Controls.Act.Glasses))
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
            if (Controls.Up(Controls.Act.Glasses) && _glassesByKey && !_glassesKept)
            {
                if (Time.unscaledTime - _glassesFrom < GlassesTap) _glassesKept = true;
                else LowerGlasses();
            }
            if (_glassesByKey && !rig.FieldGlasses) _glassesByKey = _glassesKept = false;    // lowered by someone else
            if (_glassesByKey) rig.AimGlasses(Cam.ScreenToViewportPoint(Input.mousePosition));
            // Raised by the HUD's button (a phone has no F): they look where a finger is held, and stay where it left them.
            if (_glassesByButton && !rig.FieldGlasses) _glassesByButton = false;
            if (_glassesByButton && rig.Finger && Input.GetMouseButton(0) && !HudHasPointer())
                rig.AimGlasses(Cam.ScreenToViewportPoint(Input.mousePosition));
            if (Selected >= 0 && !Squads.AnyAlive(State, Selected)) Clear();
        }

        /// <summary>The fight camera on, or off and kept off (O, and the HUD's FIGHT button on a phone).</summary>
        public void ToggleFightCamera()
        {
            var rig = Root.CameraRig;
            if (FollowingFight) { FightCamera = false; rig.StopFollow(); Log.Add("fight camera off"); }
            else { FightCamera = true; FollowFight(); }
        }

        private bool _glassesByButton;

        /// <summary>
        /// The field glasses up, toward the middle of the picture, or down (the HUD's button on a phone, PLAN §12.105: F
        /// is a key it does not have). Up, a finger held on the field turns them toward it.
        /// </summary>
        public void ToggleGlasses()
        {
            var rig = Root.CameraRig;
            if (rig.FieldGlasses) { LowerGlasses(); _glassesByButton = false; Log.Add("glasses down"); return; }
            rig.AimGlasses(new Vector2(0.5f, 0.5f));
            rig.FieldGlasses = true;
            _glassesByButton = true;
            Log.Add("glasses up");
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
            // Going in is taking him (the owner, 2026-12-08: "i still cant control the charecter"): W A S D walk him and the
            // mouse looks, at once. U gives him back and leaves the camera watching, as before.
            if (Root.Options != null && Root.Options.Possess && Possess.CanTake(State, Root.PlayerSide, eye.Man)) ToggleControl();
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
            _held = id; _sentMoving = false; _sentRun = false; _sentDx = _sentDz = 0; _sentStance = State.Men[id].Posture;
            // He is taken to be walked: on his feet, whatever his squad had him doing (a man kneeling in cover went at a
            // crouch's pace when W was pressed, and seemed not to move; the owner, 2026-12-08). C and Z put him down again.
            _stance = Posture.Standing;
            _sentAt = -1f;
            _aimSent = Sight.Hip; _triggerSent = false; _aimAt = -1f; _firing = false; _aimToggled = false; _sightsByKey = _sightsKept = false; _rightKept = _rightDropped = false; _tapUntil = 0f;
            if (_sights == null) _sights = gameObject.AddComponent<UI.SightsOverlay>();
            if (_sneak == null) _sneak = gameObject.AddComponent<UI.SneakOverlay>();
            Root.CameraRig.SetMouseLock(true);
            SetSelected(State.Men[id].Squad, $"take man {id}");
            Log.Add($"take man {id}");
            return true;
        }

        /// <summary>
        /// Tab, and the HUD's SOLDIER (PLAN §12.132): commanding, take the selected squad's leader (or the man nearest the
        /// middle of the picture) and walk him, over his shoulder; walking one, give him back and go back to the battle view.
        /// Returns whether a man is walked now.
        /// </summary>
        public bool TakeOrGive()
        {
            var eye = Root.CameraRig.Soldier;
            if (eye.Controlling) { HandBack(); if (eye.On) eye.Leave(); Log.Add("soldier's view off"); _retake = false; return false; }
            // (Over a man's shoulder already, watching: take that man.)
            if (eye.On) return ToggleControl();
            return ToggleSoldierView() && eye.Controlling;
        }

        /// <summary>Set by the screens: Escape while walking a man opens the menu (and the man is still his after it).</summary>
        public System.Action OpenMenu;
        /// <summary>The match stopped because the browser let the pointer go; a click on the field carries on.</summary>
        public bool AwaitingClick { get; private set; }
        private int _resumedFrame = -1;

        // The menu opened over a walked man lets the pointer go, so its buttons can be clicked; put away, he has it again.
        private void OnDisable() { if (Root != null && Root.CameraRig != null && Root.CameraRig.Soldier.Controlling) Root.CameraRig.SetMouseLock(false); }
        private void OnEnable() { if (Root != null && Root.CameraRig != null && Root.CameraRig.Soldier.Controlling) { Root.CameraRig.SetMouseLock(true); _resumedFrame = Time.frameCount; } }

        /// <summary>Give the man back to his squad's mind; the camera stays over his shoulder, watching.</summary>
        public void HandBack()
        {
            var eye = Root.CameraRig.Soldier;
            if (_held >= 0 && Root.Driver != null) Root.Driver.Match.Issue(Command.Release(Root.PlayerSide));
            eye.SetControlling(false);
            Root.CameraRig.SetMouseLock(false);
            Cursor.visible = true;
            eye.HoldingBreath = false;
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

        /// <summary>
        /// X while walking a man, and the phone's LANE (the owner, 2026-12-25: "work on switching lanes in third person as
        /// well"; PLAN §12.200): the leader of the player's squad nearest along the line in the next lane that has one is
        /// taken in his place; round to the near lane after the last. (Or he walks over: Sim/Crossing.) False if nobody is there.
        /// </summary>
        public bool NextLane()
        {
            if (_held < 0 || Root.Driver == null) return false;
            var me = State.Men[_held];
            int lanes = State.Lanes.Length, from = Crossing.Lane(State, me);
            for (int k = 1; k < lanes; k++)
            {
                int lane = (from + k) % lanes, best = -1;
                double near = double.PositiveInfinity;
                foreach (var sq in State.Squads)
                {
                    if (sq.Side != Root.PlayerSide || sq.Lane != lane || sq.Post >= 0 || !Squads.AnyAlive(State, sq.Id)) continue;
                    int id = LeaderOf(sq.Id, _held);
                    double d = id >= 0 ? Math.Abs(State.Men[id].X - me.X) : double.PositiveInfinity;
                    if (d < near && Possess.CanTake(State, Root.PlayerSide, id)) { near = d; best = id; }
                }
                if (best < 0) continue;
                Log.Add($"next lane: {lane}");
                return TakeMan(best);
            }
            Log.Add("next lane: nobody of his in another");
            return false;
        }

        // (Of the squad he has walked away from, its leader himself perhaps: the first of the others.)
        private int LeaderOf(int squad, int but)
        {
            int first = -1;
            foreach (var m in State.Men)
            {
                if (!m.Alive || m.Squad != squad || m.Id == but) continue;
                if (m.Leader) return m.Id;
                if (first < 0) first = m.Id;
            }
            return first;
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
            Testing();
            AutoDeploy();
            // (A thumb on the phone's stick is on the HUD, and is the walk itself.)
            var stick = Controls.Stick;
            if (HudHasPointer() && Input.GetMouseButton(0) && stick == Vector2.zero) return;
            // The keys: ahead and back, to each side, relative to where the camera looks along the ground. On a phone, the
            // stick (SoldierPad): pushed to its rim, he runs.
            float ahead = (Controls.Held(Controls.Act.Forward) ? 1f : 0f) - (Controls.Held(Controls.Act.Back) ? 1f : 0f) + stick.y;
            float aside = (Controls.Held(Controls.Act.Right) ? 1f : 0f) - (Controls.Held(Controls.Act.Left) ? 1f : 0f) + stick.x;
            if (Mathf.Abs(ahead) < 0.2f && Mathf.Abs(aside) < 0.2f) ahead = aside = 0f;
            if (Controls.Down(Controls.Act.Crouch)) _stance = _stance == Posture.Crouched ? Posture.Standing : Posture.Crouched;
            if (Controls.Down(Controls.Act.Prone)) _stance = _stance == Posture.Prone ? Posture.Standing : Posture.Prone;
            bool run = Controls.Held(Controls.Act.Sprint) || stick.magnitude > 0.92f;
            // (In a scope the run key holds his breath instead, SoldierView.HoldingBreath: a sniper on his glass does not run.)
            eye.HoldingBreath = run && eye.Aim >= Sight.Scope;
            if (eye.HoldingBreath) run = false;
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
            Root.Driver.Match.Issue(Command.Steer(Root.PlayerSide, dx, dz, run, _stance, Root.WalkHaste));
            _sentMoving = moving; _sentRun = run; _sentStance = _stance; _sentDx = dx; _sentDz = dz; _sentAt = Time.unscaledTime;
        }

        // God mode, for testing (the settings' GOD MODE, or ?god=1): sent as a command when it changes, and again for a new
        // match, so a replay of the match is the match (PLAN §12.170).
        private bool _godSent;
        private SimState _godState;
        private void Testing()
        {
            bool god = Root.Settings != null && Root.Settings.God || GodByAddress;
            if (_godState == State && god == _godSent) return;
            if (!god && _godState != State) { _godState = State; _godSent = false; return; }
            Root.Driver.Match.Issue(Command.God(Root.PlayerSide, god));
            _godSent = god; _godState = State;
            Log.Add(god ? "god on" : "god off");
        }
        private static bool? _godByAddress;
        /// <summary>?god=1 in the page's address: god mode from the start, for a test run.</summary>
        private static bool GodByAddress => _godByAddress ??= Application.absoluteURL != null && Application.absoluteURL.Contains("god=1");

        // AUTO DEPLOY (the settings, on unless turned off; the owner, 2026-12-21: "squads auto select and deploy when in third
        // person mode (helps gameplay)"): walking a man the player cannot play his cards, so every AutoDeployEvery seconds the
        // first of his side's line squads (a rifle squad, then a weapons squad) that he can buy now is bought into the lane his
        // man is in, at his man's place along it. A buy is a command like a click on a card (PLAN §12.170).
        public const float AutoDeployEvery = 2f;
        private float _autoAt = -100f;
        private void AutoDeploy()
        {
            if (Root.Settings == null || !Root.Settings.AutoDeploy || Time.unscaledTime - _autoAt < AutoDeployEvery) return;
            _autoAt = Time.unscaledTime;
            var me = State.Men[_held];
            int lane = 0;
            for (int k = 1; k < State.Lanes.Length; k++) if (System.Math.Abs(me.Z - State.Lanes[k]) < System.Math.Abs(me.Z - State.Lanes[lane])) lane = k;
            foreach (var card in Deck.For(Root.PlayerSide))
            {
                if (card.Group != CardGroup.Line || !Deck.Has(State, Root.PlayerSide, card) || Deck.Blocked(State, Root.PlayerSide, card) != null) continue;
                Root.Driver.Match.Issue(Command.Buy(Root.PlayerSide, card.Id, lane, me.X));
                Log.Add($"auto deploy {card.Id} lane {lane}");
                return;
            }
        }

        // --- his rifle (MatchOptions.Possess, stage 2, PLAN §12.108) -----------------------------------------------------

        /// <summary>Pixels (at 1080 high) from the crosshair a man's chest may be and the round be meant for him, by how the rifle is held.</summary>
        public static readonly float[] AimPixels = { 70f, 45f, 60f, 60f };
        /// <summary>Metres the aim must move before a new aim is sent for it (and no oftener than <see cref="SteerEvery"/>).</summary>
        public const float AimMove = 0.3f;
        private Sight _aimSent;
        private bool _triggerSent, _firing, _aimToggled, _rightWas, _sightsByKey, _sightsKept;
        private bool _rightKept, _rightDropped;
        private float _rightFrom, _tapUntil;
        private int _tapRounds;
        /// <summary>How long a tapped trigger stays pulled, at most, waiting for his round to go (seconds of play).</summary>
        public const float TapHolds = 0.25f;
        /// <summary>When he last pulled the trigger in the opening, which holds fire (unscaled seconds; SightsOverlay).</summary>
        public float HoldFireAt { get; private set; } = -10f;
        private float _sightsFrom;
        /// <summary>The right button as a test holds it (null: the mouse's own).</summary>
        public static bool? RightButtonForTest;
        /// <summary>The left button, his trigger, the same way.</summary>
        public static bool? LeftButtonForTest;
        private bool _leftWas;
        private int _onSent = -1;
        private double _offSent;
        private double _aimX, _aimZ;
        private float _aimAt = -1f;
        private int _roundsSeen = int.MaxValue;
        private double _pinSeen; private int _pinHeld = -1;
        private UI.SightsOverlay _sights;
        private UI.SneakOverlay _sneak;

        /// <summary>Where the crosshair is on the ground (sim x and z), as last sent; and whether the round is meant for a man.</summary>
        public (double x, double z) AimPoint => (_aimX, _aimZ);
        public int AimedAt { get; private set; } = -1;

        // Each frame the player walks a man: the right button raises the sights (a sniper's man, his scope), the left fires,
        // R changes the magazine, G throws a grenade where the crosshair is and T a stone. Where it is: where the line through the middle of
        // the picture meets the ground (and the enemy whose body it passes, if any); else, over the skyline, along the way the
        // camera looks as far as his rifle carries.
        private void AimHeld()
        {
            var eye = Root.CameraRig.Soldier;
            if (_held < 0 || !eye.Controlling || Root.Driver == null || _held >= State.Men.Count) { AimedAt = -1; return; }
            var me = State.Men[_held];
            // A round gone from his magazine since the last frame: the rifle climbs (SoldierView.Kick).
            if (State.Ammo && me.Rounds < _roundsSeen && me.Reloading <= 0) eye.Kick();
            _roundsSeen = me.Rounds;
            // Fire come close to him since the last frame: he flinches (SoldierView.Flinch).
            if (_held == _pinHeld && me.Pin > _pinSeen) eye.Flinch((float)(me.Pin - _pinSeen));
            _pinSeen = me.Pin; _pinHeld = _held;
            // (The HUD is asked about the left button only: where the browser refused the mouse lock and the pointer was over
            // the squad list, the right button raised nothing (the Mac's browser run of 2026-12-08, PLAN §12.123). Nothing on the
            // HUD answers the right button, so it is the sights' alone. A left click over the HUD is the HUD's, as it should be.)
            bool onHud = HudHasPointer();
            bool scoped = Possess.Scoped(State, me);
            // Held (the default) the sights are up while the button is down; toggled (the settings' AIM: TOGGLE, PLAN §12.131)
            // a press raises them and the next lowers them: a trackpad's two-finger click is hard to hold and move with.
            bool right = RightButtonForTest ?? Input.GetMouseButton(1);
            if (right && !_rightWas) _aimToggled = !_aimToggled;
            // Held, a tap keeps them up as well, as F does: pressed and let go inside GlassesTap, the sights stay up until the
            // next press; held longer, they come down when it is let go. A trackpad's two-finger tap raises them and leaves them
            // up, and nobody has to hold a button to aim and fire (the owner, 2026-12-25: "lock on sights so trackpad users can
            // also play without having to hold down"). PLAN §12.192.
            if (right && !_rightWas) { if (_rightKept) { _rightKept = false; _rightDropped = true; } else _rightFrom = Time.unscaledTime; }
            if (!right && _rightWas)
            {
                if (!_rightDropped && Time.unscaledTime - _rightFrom < GlassesTap) _rightKept = true;
                _rightDropped = false;
            }
            _rightWas = right;
            bool up = Root.Settings != null && Root.Settings.AimToggle ? _aimToggled : (right && !_rightDropped) || _rightKept;
            if (!up) _aimToggled = false;
            // F (and the phone's AIM): tapped, the sights stay up until F again; held past a tap, until it is let go. Either
            // way of raising them raises them (the owner, 2026-12-11: the right button failed on the Mac).
            if (Controls.Down(Controls.Act.Sights))
            {
                if (_sightsKept) _sightsKept = _sightsByKey = false;
                else { _sightsByKey = true; _sightsFrom = Time.unscaledTime; }
            }
            if (_sightsByKey && !_sightsKept && !Controls.Held(Controls.Act.Sights))
            {
                if (Time.unscaledTime - _sightsFrom < GlassesTap) _sightsKept = true;
                else _sightsByKey = false;
            }
            up |= _sightsByKey;
            // (A sniper works his bolt after each round with his eye off the scope, and it comes back up after: Possess.Working.)
            bool working = scoped && Possess.Working(State, me);
            eye.SetAim(up && !working ? (scoped ? Sight.Scope : Sight.Sights) : Sight.Hip);
            // (The pointer is not drawn over the sights: where the browser refused the lock it sat in the middle of the glass.)
            bool hide = up && !onHud;
            if (Cursor.visible == hide) Cursor.visible = !hide;
            // (Cursor.visible alone left the browser's arrow in the middle of the iron sights where the pointer is not locked:
            // the Mac's Chrome, 2026-12-11. The canvas's own cursor is put out as well.)
            CameraRig.HidePointer(hide);
            // (On a phone the field is for looking about: the HUD's FIRE is the trigger, SoldierPad.)
            bool finger = Root.CameraRig.Finger;
            bool left = LeftButtonForTest ?? Input.GetMouseButton(0);
            bool pulled = LeftButtonForTest.HasValue ? left && !_leftWas : Input.GetMouseButtonDown(0) && !onHud;
            _leftWas = left;
            if (!finger && pulled && !AwaitingClick && Time.frameCount != _resumedFrame)
            { _firing = true; _tapRounds = me.Rounds; _tapUntil = Time.unscaledTime + TapHolds; }
            // A tap (a trackpad's click is a short one) still fires his round: the trigger is held until a round has gone or
            // TapHolds has passed, rather than let go before the simulation's next tick saw it pulled (PLAN §12.192).
            bool tapping = _tapUntil > Time.unscaledTime && me.Rounds >= _tapRounds && me.Reloading <= 0;
            if (finger || !left && !tapping) _firing = false;
            if (Controls.FireByTouch && !AwaitingClick) _firing = true;
            // The opening (Phase.Opening): nobody fires until one side finds the other, the man he walks included. A pull then
            // is not kept for later (it went as one round when the opening ended, PLAN §12.192); the sights say HOLD FIRE
            // instead, brighter for a moment after he pulls (SightsOverlay, PLAN §12.193). (Hearing: with an enemy in his sights
            // or in sight, he may: his round is what begins it, PLAN §12.200.)
            if (State.Phase == Phase.Opening && !Hearing.MayOpen(State, me))
            {
                if (_firing) HoldFireAt = Time.unscaledTime;
                _firing = false; _tapUntil = 0f;
            }
            if (_traceShots > 0) TraceShoot(eye, me);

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
            // (The sight's red dot: only on his body, not a near miss its scatter might still find him with.)
            AimedAt = Application.isMobilePlatform || off <= Tune.AimHitRadius ? on : -1;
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
            if (SoldierLook.Trace) TraceShots(on, off);
            if (Controls.Down(Controls.Act.Reload)) { Root.Driver.Match.Issue(Command.Reload(Root.PlayerSide)); Log.Add("reload"); }
            if (Controls.Down(Controls.Act.Grenade)) { Root.Driver.Match.Issue(Command.Throw(Root.PlayerSide, x, z)); Log.Add("grenade"); }
            if (Controls.Down(Controls.Act.Stone)) { Root.Driver.Match.Issue(Command.Stone(Root.PlayerSide, x, z)); Log.Add("stone"); }
        }

        /// <summary>
        /// ?trace=1 only, from the page (unityInstance.SendMessage(..., "TraceTake", "Sniper")): take the first of the player's
        /// living men with that weapon, or with "Tower" the man up in the watchtower, for checking a rifle in a browser.
        /// </summary>
        public void TraceTake(string what)
        {
            if (!SoldierLook.Trace || Root.Driver == null) return;
            // ("State": what the soldier's view and the match are doing now, and the last of the commander's log.)
            if (what == "State")
            {
                var eye = Root.CameraRig.Soldier;
                string man = _held >= 0 && _held < State.Men.Count ? $"{_held} {State.Men[_held].Weapon} leader {State.Men[_held].Leader}" : "-";
                Debug.Log($"[LOV] trace state held {man} controlling {eye.Controlling} on {eye.On} aim {eye.Aim} paused {Root.Paused} "
                          + $"awaiting {AwaitingClick} cursor {Cursor.visible} lock {Cursor.lockState} fullscreen {Screen.fullScreen} "
                          + $"aimtoggle {(Root.Settings != null && Root.Settings.AimToggle)} log [{string.Join(" | ", Log.GetRange(Math.Max(0, Log.Count - 4), Math.Min(4, Log.Count)))}]");
                return;
            }
            // ("Air": what the soldier's look has put on the picture: the fog, the haze, the sky; the same in the battle view
            // before a man is first walked and after he is given back.)
            if (what == "Air")
            {
                var look = Root.CameraRig != null ? Root.CameraRig.GetComponent<SoldierLook>() : null;
                Debug.Log($"[LOV] trace air {(look != null ? look.Air() : "-")}");
                return;
            }
            // ("AimToggle:1" or ":0": the settings' AIM: TOGGLE, as the settings screen sets it.)
            if (what.StartsWith("AimToggle:", StringComparison.Ordinal))
            {
                if (Root.Settings != null) Root.Settings.AimToggle = what.EndsWith("1", StringComparison.Ordinal);
                Debug.Log($"[LOV] trace aimtoggle {Root.Settings?.AimToggle}");
                return;
            }
            // ("Men": where each of the player's living men is on the screen (CSS pixels from the top left), and which leads.)
            // ("Where": the man walked, where the simulation has him, and whether the forward key reads held.)
            // ("Fx": what the combat view drew last frame, and the walked man's barrel; for a frozen shot.)
            if (what == "Fx")
            {
                if (_combat == null) _combat = FindAnyObjectByType<CombatView>();
                Debug.Log($"[LOV] trace fx flashes {(_combat != null ? _combat.Flashes : -1)} tracers {(_combat != null ? _combat.Tracers : -1)} | {(Root.ArmyView != null ? Root.ArmyView.FigureOf(_held)?.AimTold() ?? "-" : "-")}");
                return;
            }
            // ("Cam": where the lens is, and what is drawn within 2.5 m of it: name, shader, how near its bounds come.)
            if (what == "Cam")
            {
                var c = Cam.transform.position;
                var sb = new System.Text.StringBuilder($"[LOV] trace cam at {c.x:F2} {c.y:F2} {c.z:F2} looking {Cam.transform.forward.x:F2} {Cam.transform.forward.y:F2} {Cam.transform.forward.z:F2} near");
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    float d = Mathf.Sqrt(r.bounds.SqrDistance(c));
                    if (d > 2.5f) continue;
                    var sh = r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "-";
                    sb.Append($" | {r.name} [{sh}] {d:F2} m size {r.bounds.size.magnitude:F1}");
                }
                Debug.Log(sb.ToString());
                return;
            }
            if (what == "Go") { Time.timeScale = GameRoot.WorldPace; _traceFreeze = false; Debug.Log("[LOV] trace go"); return; }
            if (what == "Where")
            {
                if (_held < 0 || _held >= State.Men.Count) { Debug.Log("[LOV] trace where: nobody held"); return; }
                var hm = State.Men[_held];
                Debug.Log($"[LOV] trace where man {_held} x {hm.X:F2} z {hm.Z:F2} forward {Controls.Held(Controls.Act.Forward)} tick {State.Tick}");
                return;
            }
            if (what == "Men")
            {
                var sb = new System.Text.StringBuilder("[LOV] trace men");
                foreach (var m in State.Men)
                {
                    if (!m.Alive || m.Side != Root.PlayerSide) continue;
                    var p = Cam.WorldToScreenPoint(ChestOf(m.Id));
                    if (p.z <= 0 || p.x < 0 || p.y < 0 || p.x > Screen.width || p.y > Screen.height) continue;
                    var body = Root.ArmyView != null ? Root.ArmyView.FigureOf(m.Id) : null;
                    sb.Append($" {m.Id}{(m.Leader ? "L" : "")}{(body != null ? "/" + body.Kind?.Replace("soldier_", "") : "")}:{p.x:F0},{Screen.height - p.y:F0}");
                }
                Debug.Log(sb.Append($" (screen {Screen.width}x{Screen.height})").ToString());
                return;
            }
            // ("Dolly:-3": the wheel over his shoulder, as many notches in (+) or out (-); "Look:30:5": the view turned that
            // many degrees round him and down, as a drag does; "Body:us_a": the first of the player's living men made from that body.)
            if (what.StartsWith("Shoot:", StringComparison.Ordinal))
            {
                // ("Shoot:3:80": at the enemy nearest 80 m instead; "Shoot:1:50:freeze": the game stopped (time scale 0) the
                // frame his round is logged, for a picture of the shot; "Go" lets it run again.)
                var parts = what.Substring(6).Split(':');
                _traceShots = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
                _traceAt = parts.Length > 1 ? double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : 50;
                _traceFreeze = parts.Length > 2 && parts[2] == "freeze";
                _traceHip = parts.Length > 3 && parts[3] == "hip"; // ("Shoot:1:50:freeze:hip": from the hip, the sights left down.)
                _traceTarget = -1; _traceWait = 0;
                Debug.Log($"[LOV] trace shoot {_traceShots}");
                return;
            }
            if (what.StartsWith("Dolly:", StringComparison.Ordinal))
            {
                Root.CameraRig.Soldier.Dolly(float.Parse(what.Substring(6), System.Globalization.CultureInfo.InvariantCulture));
                Debug.Log($"[LOV] trace dolly {what.Substring(6)}");
                return;
            }
            if (what.StartsWith("Look:", StringComparison.Ordinal))
            {
                var yt = what.Substring(5).Split(':');
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                Root.CameraRig.Soldier.Look(float.Parse(yt[0], inv), yt.Length > 1 ? float.Parse(yt[1], inv) : 0f);
                Debug.Log($"[LOV] trace look {what.Substring(5)}");
                return;
            }
            if (what.StartsWith("Body:", StringComparison.Ordinal))
            {
                string kind = "soldier_" + what.Substring(5);
                foreach (var m in State.Men)
                {
                    if (!m.Alive || m.Side != Root.PlayerSide || Vantage.Up(m)) continue;
                    var body = Root.ArmyView != null ? Root.ArmyView.FigureOf(m.Id) : null;
                    if (body == null || body.Kind != kind) continue;
                    bool took = TakeMan(m.Id);
                    Debug.Log($"[LOV] trace take {what}: man {m.Id} {m.Weapon} {(took ? "taken" : "refused")}");
                    return;
                }
                Debug.Log($"[LOV] trace take {what}: nobody");
                return;
            }
            // ("Buy:us-mg": that card bought into the middle lane where the player's first living man stands.)
            // ("Buy:vc-cell:2": into that lane instead, 0 near, 1 far, 2 back.)
            if (what.StartsWith("Buy:", StringComparison.Ordinal))
            {
                double bx = 0;
                foreach (var o in State.Men) if (o.Alive && o.Side == Root.PlayerSide) { bx = o.X; break; }
                var bp = what.Substring(4).Split(':');
                int lane = bp.Length > 1 ? int.Parse(bp[1], System.Globalization.CultureInfo.InvariantCulture) : 1;
                Root.Driver.Match.Issue(Command.Buy(Root.PlayerSide, bp[0], lane, bx));
                Debug.Log($"[LOV] trace buy {bp[0]} lane {lane} at x {bx:F1}");
                return;
            }
            // ("Man:<id>": that man taken; "Man:last": the player's living man raised last.)
            if (what.StartsWith("Man:", StringComparison.Ordinal))
            {
                int id = -1;
                if (what == "Man:last") { foreach (var o in State.Men) if (o.Alive && o.Side == Root.PlayerSide) id = o.Id; }
                else id = int.Parse(what.Substring(4), System.Globalization.CultureInfo.InvariantCulture);
                bool took = id >= 0 && id < State.Men.Count && TakeMan(id);
                var tm = id >= 0 && id < State.Men.Count ? State.Men[id] : null;
                Debug.Log($"[LOV] trace take man {id} {(tm != null ? $"{tm.Weapon} x {tm.X:F1} z {tm.Z:F1} high {tm.High:F1}" : "-")} {(took ? "taken" : "refused")}");
                return;
            }
            // ("Post:us-sniper": that card bought and sent up the first post, as its tag clicked does.)
            if (what.StartsWith("Post:", StringComparison.Ordinal))
            {
                Root.Driver.Match.Issue(Command.BuyTo(Root.PlayerSide, what.Substring(5), 0));
                Debug.Log($"[LOV] trace post {what.Substring(5)}");
                return;
            }
            foreach (var m in State.Men)
            {
                if (!m.Alive || m.Side != Root.PlayerSide) continue;
                bool fits = what == "Tower" ? Vantage.Up(m) : m.Weapon.ToString() == what;
                if (!fits) continue;
                bool took = TakeMan(m.Id);
                Debug.Log($"[LOV] trace take {what}: man {m.Id} {m.Weapon} high {m.High:F1} {(took ? "taken" : "refused")}");
                return;
            }
            Debug.Log($"[LOV] trace take {what}: nobody");
        }

        private int _eventsSeen, _eventsFor = -1;

        /// <summary>
        /// ?trace=1: every shot of the walked man logged as the simulation fired it (tick, rounds, at whom, whether he fell),
        /// with what the crosshair was on, for checking his rifle in a browser (PLAN §12.138).
        /// </summary>
        private void TraceShots(int on, double off)
        {
            var ev = State.Events;
            // (From when he was taken: before it the list is the match's past, his own fire under the computer among it, logged
            // with a chance worked from the player's crosshair, which was never on those men: the chance-0.00 rounds of
            // Broken Arrow, 2026-12-11.)
            if (_held != _eventsFor) { _eventsFor = _held; _eventsSeen = ev.Count; }
            if (_eventsSeen > ev.Count) _eventsSeen = 0;
            for (int i = _eventsSeen; i < ev.Count; i++)
            {
                var e = ev[i];
                if (e.Kind != EventKind.Fire || e.Id != _held) continue;
                bool fell = e.Target.HasValue && i + 1 < ev.Count && ev[i + 1].Kind == EventKind.Kill && ev[i + 1].Id == e.Target.Value;
                string miss = "";
                if (e.Target.HasValue && !fell)
                {
                    // Where the miss came down, against the man it was meant for: metres past him (along the line from the
                    // shooter), metres to his side, and on which side the crosshair was (+ left of the line, - right).
                    var me = State.Men[_held]; var b = State.Men[e.Target.Value];
                    double tx = b.X - me.X, tz = b.Z - me.Z, td = Math.Max(1e-6, Math.Sqrt(tx * tx + tz * tz));
                    double mx = (e.X ?? b.X) - b.X, mz = (e.Z ?? b.Z) - b.Z;
                    double past = (mx * tx + mz * tz) / td, side = (tx * mz - tz * mx) / td;
                    double aside = (tx * (me.AimZ - me.Z) - tz * (me.AimX - me.X)) / td;
                    miss = $" miss past {past:F1} side {side:F2} crosshair side {(aside >= 0 ? "+" : "-")}{Math.Abs(aside):F2}";
                }
                Debug.Log($"[LOV] shot{miss} tick {e.Tick} t{Time.unscaledTime:F2} {State.Men[_held].Weapon} rounds {e.Rounds} at {(e.Target.HasValue ? e.Target.Value.ToString() : "-")}{(fell ? " FELL" : "")} "
                          + $"chance {(e.Target.HasValue ? Possess.Chance(State, State.Men[_held], State.Men[e.Target.Value], State.Men[_held].AimOff) : 0):F2} "
                          + $"cover {(e.Target.HasValue && Combat.CoverOf(State, State.Men[e.Target.Value]) != null ? 1 : 0)} "
                          + $"crosshair on {on} off {off:F2} sim on {State.Men[_held].AimAt} off {State.Men[_held].AimOff:F2} aim {Root.CameraRig.Soldier.Aim}");
                if (_traceFreeze) { Time.timeScale = 0f; _traceFreeze = false; Debug.Log("[LOV] trace frozen at the shot: " + (Root.ArmyView != null ? Root.ArmyView.HeldTold + " | " + (Root.ArmyView.FigureOf(_held)?.AimTold() ?? "-") : "")); }
            }
            _eventsSeen = ev.Count;
        }

        private int _traceShots, _traceTarget = -1, _traceWait, _traceRounds;
        private double _traceAt = 50;
        private bool _traceFreeze, _traceHip;

        /// <summary>
        /// ?trace=1 only ("Shoot:9"): the sights up, the crosshair brought onto the chest of the enemy nearest 50 m and held
        /// there, and a round fired each time it has been still a second, until that many are fired; the shots go to the log
        /// as a player's do (TraceShots). For measuring a walked man's aimed fire in a browser without a hand on the mouse.
        /// </summary>
        private void TraceShoot(SoldierView eye, Man me)
        {
            RightButtonForTest = _traceHip ? (bool?)null : true;
            if (_traceTarget < 0 || !State.Men[_traceTarget].Alive)
            {
                double best = double.MaxValue;
                _traceTarget = -1;
                foreach (var m in State.Men)
                {
                    if (!m.Alive || m.Side == Root.PlayerSide) continue;
                    double d = Math.Abs(Math.Sqrt((m.X - me.X) * (m.X - me.X) + (m.Z - me.Z) * (m.Z - me.Z)) - _traceAt);
                    if (d < best) { best = d; _traceTarget = m.Id; }
                }
                if (_traceTarget < 0) { _traceShots = 0; RightButtonForTest = null; return; }
                var t = State.Men[_traceTarget];
                Debug.Log($"[LOV] trace shoot at {_traceTarget}, {Math.Sqrt((t.X - me.X) * (t.X - me.X) + (t.Z - me.Z) * (t.Z - me.Z)):F0} m");
                _traceWait = 0;
            }
            // (On his body as it is drawn, as a player's eye finds it: two thirds of the way up the crosshair's line of him.)
            var (foot, head) = BodyOf(_traceTarget);
            var v = Cam.WorldToViewportPoint(Vector3.Lerp(foot, head, 0.62f));
            float ox = v.x - 0.5f, oy = v.y - 0.5f;
            if (v.z > 0)
            {
                // (From the hip half as much a frame: over his shoulder the camera turns round him, not round its own lens, and
                // the whole step overshot and swung the view up into the sky, Broken Arrow, 2026-12-12.)
                float fov = Cam.fieldOfView, k = (float)SoldierShot.Lens / fov * (_traceHip ? 0.5f : 1f);
                eye.Look(ox * fov * Cam.aspect * 0.5f * k, -oy * fov * 0.5f * k);
            }
            bool still = v.z > 0 && Mathf.Abs(ox) < 0.002f && Mathf.Abs(oy) < 0.002f && (_traceHip || eye.AdsWeight > 0.95f);
            _traceWait = still ? _traceWait + 1 : 0;
            if (_firing)
            {
                if (me.Rounds < _traceRounds || _traceWait > 300) { _firing = false; _traceWait = 0; if (--_traceShots <= 0) RightButtonForTest = null; }
            }
            else if (_traceWait > 60) { _firing = true; _traceRounds = me.Rounds; }
        }

        /// <summary>The frame Escape took the camera out of the soldier's view, so the same press does not open the settings too (Screens).</summary>
        public int SoldierOutFrame { get; private set; } = -1;

        /// <summary>
        /// A man's body as the crosshair finds it: a line from just above his feet to his head, as he is drawn, by posture
        /// (lying flat, a short one near the ground: Tune.AimHitRadius either side of it is his breadth).
        /// </summary>
        public (Vector3 foot, Vector3 head) BodyOf(int manId)
        {
            // (Where his figure is drawn, by its own bones: a man aiming turns and leans, and lies along the ground, and the
            // player aims at what he sees. The owner's playtest of 2026-12-11 had his misses a fair way to one side with the
            // crosshair on the man; a line straight up from where he stands was not quite where his body was drawn.)
            var fig = Root.ArmyView != null ? Root.ArmyView.FigureOf(manId) : null;
            if (fig != null && fig.isActiveAndEnabled && fig.Head != null && fig.Hips != null)
            {
                Vector3 hips = fig.Hips.position, crown = fig.Head.position, axis = crown - hips;
                if (axis.sqrMagnitude > 0.01f)
                {
                    var along = axis.normalized;
                    return (hips - along * 0.35f, crown + along * 0.1f);
                }
            }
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
            int man = ManAt(screen);
            if (man < 0) return false;
            int squad = State.Men[man].Squad;
            SetSelected(squad, $"select squad {squad} by click");
            return true;
        }

        /// <summary>Our man nearest a screen point, near enough to be the one clicked, or -1.</summary>
        public int ManAt(Vector2 screen)
        {
            float best = PickRadius * Screen.height / 1080f;
            int bestMan = -1;
            foreach (var m in State.Men)
            {
                if (!m.Alive || m.Side != Root.PlayerSide) continue;
                var p = Cam.WorldToScreenPoint(ChestOf(m.Id));
                if (p.z <= 0) continue;
                float d = Vector2.Distance(screen, new Vector2(p.x, p.y));
                if (d < best) { best = d; bestMan = m.Id; }
            }
            return bestMan;
        }

        /// <summary>Seconds, and pixels, within which a second click on the same man is a double click.</summary>
        public const float DoubleClickSecs = 0.4f, DoubleClickPixels = 24f;
        private float _clickAt = -100f;
        private int _clickMan = -1;
        private Vector2 _clickPos;

        /// <summary>
        /// A click on the field (the owner, 2026-12-08: "we should be able to just click on a soldier and that would go for
        /// him"): once selects his squad, as ever, so it can be ordered; twice on the same man takes that man and walks him,
        /// whoever he is in his squad. A double tap on a phone the same.
        /// </summary>
        public void ClickAt(Vector2 screen)
        {
            int man = ManAt(screen);
            bool twice = man >= 0 && man == _clickMan && Time.unscaledTime - _clickAt <= DoubleClickSecs
                         && (screen - _clickPos).magnitude <= DoubleClickPixels * Screen.height / 1080f;
            if (twice) { _clickMan = -1; _clickAt = -100f; TakeMan(man); return; }
            _clickMan = man; _clickAt = Time.unscaledTime; _clickPos = screen;
            SelectAt(screen);
        }

        /// <summary>
        /// Take this man, by number, and walk him over his shoulder (a double click on him): a man walked already is given
        /// back first. Only the player's own men, and only with Possess. Returns whether he is walked now.
        /// </summary>
        public bool TakeMan(int id)
        {
            if (Root.Driver == null || Root.Options == null || !Root.Options.Possess) return false;
            if (!Possess.CanTake(State, Root.PlayerSide, id)) { Log.Add($"cannot take man {id}"); return false; }
            var eye = Root.CameraRig.Soldier;
            if (eye.Controlling) HandBack();
            if (!eye.EnterMan(State, Root.PlayerSide, id)) return false;
            Log.Add($"soldier's view: man {id} by double click");
            _retake = false;
            return ToggleControl() && _held == id;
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
