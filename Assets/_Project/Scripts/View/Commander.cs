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

        private void Update()
        {
            // A new match: what was selected was a squad of the last one. (Its number may be past the end of this one's
            // squads, now that a player's Americans open with nobody, PLAN §12.52.)
            if (Root != null && Root.Driver != null && !ReferenceEquals(State, _selectedOf)) { _selectedOf = State; if (Selected >= 0) Clear(); }
            if (CaptureSettings.Active != null) return;
            // One owner per click: an armed card takes the left click (to place
            // it), the HUD takes clicks on itself, and only then is it a pick.
            bool cardInHand = Deployer != null && (Deployer.Armed != null || Deployer.DisarmedFrame == Time.frameCount);
            // The left button selects on release if it did not move; moved more
            // than a few pixels, it drags the camera along the line instead.
            if (Input.GetMouseButtonDown(0) && !cardInHand && !HudHasPointer())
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
                else Clear();
            }
            // Space: the camera follows the selected squad along the line, until Space again or a pan by hand.
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (rig.Follow != null) { rig.StopFollow(); Log.Add("follow off"); }
                else FollowSelected();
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
