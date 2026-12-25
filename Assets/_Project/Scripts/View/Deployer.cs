using System;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// Arm a card, then place it: the 2D game's model, and the reason call-ins
    /// feel aimed rather than cast. Click a card or press its key, see where it
    /// will land, click the ground. Right click or Escape puts it away.
    ///
    /// Keys, laid out on the keyboard the way the cards lie on the screen:
    /// call-ins on Q W E R (the reference's orders line asks for punji with
    /// [Q]), unit cards on Z X C V B along the bottom row. Orders keep 1-4 and
    /// 0 (PLAN §5.1).
    ///
    /// Placing is a command to the simulation like any other: the purchase
    /// happens at the next tick boundary and the simulation decides whether it
    /// can be afforded.
    /// </summary>
    public sealed class Deployer : MonoBehaviour
    {
        public GameRoot Root;
        public Material MarkerMaterial;
        /// <summary>LOV/Lane: the ribbons, the disc and the beams of the lane selector (<see cref="LaneMarks"/>).</summary>
        public Material LaneMaterial;
        public LaneMarks Marks { get; private set; }
        /// <summary>Building in a battle: its menu and its preview. One thing is in hand at a time, a card or a work.</summary>
        public BuildMode Build
        {
            get
            {
                // (Made by whoever asks first: the HUD may wake before this does.)
                if (_build == null) { _build = gameObject.AddComponent<BuildMode>(); _build.Deployer = this; _build.Root = Root; }
                return _build;
            }
        }
        private BuildMode _build;
        /// <summary>Is the left click spoken for: a card or a work in hand, or one put away this frame?</summary>
        public bool TakesClick => Armed != null || DisarmedFrame == Time.frameCount || (Build.InHand || Build.ClosedFrame == Time.frameCount);

        // (Y: NAPALM, on the forest, MatchOptions.Strike.)
        public static readonly Controls.Act[] CallKeys = { Controls.Act.Call1, Controls.Act.Call2, Controls.Act.Call3, Controls.Act.Call4, Controls.Act.Call5, Controls.Act.Call6 };
        // (A seventh for the Americans' M113, MatchOptions.Armour: M is the mark key, so K, the one free letter near it.)
        public static readonly Controls.Act[] UnitKeys = { Controls.Act.Unit1, Controls.Act.Unit2, Controls.Act.Unit3, Controls.Act.Unit4, Controls.Act.Unit5, Controls.Act.Unit6, Controls.Act.Unit7 };

        /// <summary>The card in hand, or null.</summary>
        public Card Armed { get; private set; }

        /// <summary>Where the armed card would land now: lane and x. Valid when <see cref="HasTarget"/>.</summary>
        public int TargetLane { get; private set; }
        public double TargetX { get; private set; }
        public bool HasTarget { get; private set; }

        /// <summary>
        /// The post the card in hand would be sent up (an index into the match's posts: on the firebase 0, its
        /// watchtower), or -1 when it would go into a lane. (The owner, 2026-10-10: "an option to select (with lane
        /// selector) certain objectives per map to place certain soldiers".)
        /// </summary>
        public int TargetPost { get; private set; } = -1;

        /// <summary>The post this card's squad can be sent up now (the player's side's own, empty, and a squad it takes), or -1.</summary>
        public int PostFor(Card card)
        {
            if (card == null || Root == null || Root.Driver == null) return -1;
            var st = State;
            for (int p = 0; p < st.Posts.Count; p++)
                if (Vantage.Blocked(st, Root.PlayerSide, card.Id, p) == null) return p;
            return -1;
        }

        /// <summary>Raised when a card is placed: its id, lane and x. The HUD's field orders listen.</summary>
        public event Action<Card, int, double> Placed;

        private SimState State => Root.Driver.State;

        private void Awake()
        {
            var go = new GameObject("lane marks");
            go.transform.SetParent(transform, false);
            Marks = go.AddComponent<LaneMarks>();
        }

        public Card[] Hand(CardGroup? group = null)
        {
            var all = Deck.For(Root.PlayerSide);
            if (group == null) return all;
            // The call-ins, or the squads: sorted out once for each side, not on every frame the keys are read.
            if (_handOf != Root.PlayerSide || _calls == null)
            {
                _handOf = Root.PlayerSide;
                _calls = Array.FindAll(all, c => c.Group == CardGroup.Call);
                _units = Array.FindAll(all, c => c.Group != CardGroup.Call);
            }
            return group == CardGroup.Call ? _calls : _units;
        }

        private Side _handOf;
        private Card[] _calls, _units;

        public bool Arm(Card card)
        {
            if (card == null || State.Over) return false;
            Armed = card;
            Build.Close();
            return true;
        }

        /// <summary>The frame a card was last put away, so the same Escape or click is not read twice.</summary>
        public int DisarmedFrame { get; private set; } = -1;

        public void Disarm()
        {
            if (Armed != null) DisarmedFrame = Time.frameCount;
            Armed = null;
            HasTarget = false;
            _chosen = -1;
            TargetPost = -1;
        }

        private void Update()
        {
            if (CaptureSettings.Active == null && !Root.Paused)
            {
                var calls = Hand(CardGroup.Call);
                var units = Hand(CardGroup.Line);
                // (Walking a man himself, the player's keys are his: Q, W, E, C, Z are the man's, and Controls answers the cards'
                // keys only while he commands. The cards are clicked.)
                for (int i = 0; i < CallKeys.Length && i < calls.Length; i++)
                    if (Controls.Down(CallKeys[i])) Arm(calls[i]);
                for (int i = 0; i < UnitKeys.Length && i < units.Length; i++)
                    if (Controls.Down(UnitKeys[i])) Arm(units[i]);
                if (Armed != null)
                {
                    // The other lane, by hand: up and down. It stands until the pointer is moved.
                    if (Controls.Down(Controls.Act.LaneUp) || Controls.Down(Controls.Act.LaneDown)) Switch(Controls.Down(Controls.Act.LaneUp) ? 1 : -1);
                    Aim(Input.mousePosition);
                    if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape) && UI.Hud.EscapeTakenFrame != Time.frameCount) Disarm();
                    else if (Root.CameraRig != null && Root.CameraRig.Finger)
                    {
                        // A finger (PLAN §12.105): the card goes down where it is lifted, if it did not move. A finger that
                        // moves pans the line to find the place, a second one zooms, and neither puts the card down.
                        if (Input.GetMouseButtonDown(0)) { _fingerDown = !HudHasPointer(); _fingerMoved = false; }
                        if (_fingerDown && Root.CameraRig.BrowserDragging) _fingerMoved = true;
                        if (_fingerDown && Input.GetMouseButtonUp(0))
                        {
                            _fingerDown = false;
                            if (!_fingerMoved && !HudHasPointer()) PlaceAt(Input.mousePosition);
                        }
                    }
                    else if (Input.GetMouseButtonDown(0) && !HudHasPointer()) PlaceAt(Input.mousePosition);
                }
                else _fingerDown = false;
            }
            DrawMarker();
        }

        // A finger came down on the field with a card in hand, and whether it has moved since.
        private bool _fingerDown, _fingerMoved;

        /// <summary>Set by the HUD while the pointer is over it, so a click on a card is not also a click on the ground.</summary>
        public Func<bool> HudHasPointer = () => false;

        /// <summary>Where the ground is under a screen point, by marching the ray over the height function.</summary>
        public bool GroundAt(Vector2 screen, out double x, out double z)
        {
            var ray = Root.CameraRig.Camera.ScreenPointToRay(screen);
            x = z = 0;
            float prevT = 0;
            for (float t = 1f; t < 700f; t += t < 120f ? 1f : 4f)
            {
                var p = ray.GetPoint(t);
                if (p.y <= (float)Root.Ground.HeightAt(p.x, Coords.SimZ(p.z)))
                {
                    // Bisect the last step down to a centimetre.
                    float lo = prevT, hi = t;
                    for (int i = 0; i < 14; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        var q = ray.GetPoint(mid);
                        if (q.y <= (float)Root.Ground.HeightAt(q.x, Coords.SimZ(q.z))) hi = mid; else lo = mid;
                    }
                    var hit = ray.GetPoint(hi);
                    x = hit.x;
                    z = Coords.SimZ(hit.z);
                    return true;
                }
                prevT = t;
            }
            return false;
        }

        /// <summary>The lane nearest a ground point: the card goes to the lane you point at.</summary>
        public static int LaneNearest(double z)
        {
            int best = 0;
            for (int i = 1; i < Coords.Lanes.Length; i++)
                if (Math.Abs(z - Coords.Lanes[i]) < Math.Abs(z - Coords.Lanes[best])) best = i;
            return best;
        }

        /// <summary>A lane chosen by key, and where the pointer was when it was: moving the pointer takes the choice back.</summary>
        private int _chosen = -1;
        private Vector2 _chosenAt, _lastAim;
        public const float ChoiceHolds = 36f;

        /// <summary>Take this lane, whatever the pointer is on (the HUD's lane tags).</summary>
        public void Choose(int lane)
        {
            if (Armed == null) return;
            _chosen = Mathf.Clamp(lane, 0, Coords.Lanes.Length - 1);
            _chosenAt = _lastAim;
            TargetLane = _chosen;
            TargetPost = -1;
        }

        /// <summary>
        /// The post, by hand (its tag clicked): the card in hand goes up it, if it can. It stands, as a lane chosen
        /// by hand does, until the pointer is moved. (A choice past the last lane is a post.)
        /// </summary>
        public bool ChoosePost(int post)
        {
            if (Armed == null || PostFor(Armed) != post) return false;
            _chosen = Coords.Lanes.Length + post;
            _chosenAt = _lastAim;
            ToPost(post);
            return true;
        }

        private void ToPost(int post)
        {
            var p = State.Posts[post];
            TargetPost = post;
            TargetLane = p.Lane; TargetX = p.FootX;
            HasTarget = true;
        }

        /// <summary>Whether the pointer is on a post: the box it stands in, on the screen, and a little round it.</summary>
        public bool OverPost(Vector2 screen, int post)
        {
            var p = State.Posts[post];
            var cam = Root.CameraRig.Camera;
            float y = (float)Root.Ground.HeightAt(p.X, p.Z);
            var low = cam.WorldToScreenPoint(Coords.World(p.X - 2.4, p.Z, y));
            var top = cam.WorldToScreenPoint(Coords.World(p.X + 2.4, p.Z, y + (float)p.Height + 2f));
            if (low.z <= 0 || top.z <= 0) return false;
            return screen.x >= Mathf.Min(low.x, top.x) - 8f && screen.x <= Mathf.Max(low.x, top.x) + 8f && screen.y >= low.y - 8f && screen.y <= top.y + 8f;
        }

        /// <summary>Take the next lane further from the lens (+1) or nearer it (-1), whatever the pointer is on.</summary>
        public void Switch(int step)
        {
            // Lane 0 is the near one; the far lanes follow it; and past the last of them, the post, if the card in
            // hand can go up it.
            int post = PostFor(Armed);
            int now = _chosen >= 0 ? _chosen : TargetPost >= 0 ? Coords.Lanes.Length : TargetLane;
            _chosen = Mathf.Clamp(now + step, 0, Coords.Lanes.Length - (post >= 0 ? 0 : 1));
            _chosenAt = _lastAim;
            if (_chosen >= Coords.Lanes.Length) ToPost(post);
            else { TargetLane = _chosen; TargetPost = -1; }
        }

        /// <summary>
        /// The lane a screen point is on. A man it is on is in his lane: the
        /// lens sits at eye level, so the head and chest of a man in the near
        /// lane are drawn over the far lane's ground, and by the ground alone
        /// pointing at a squad chose the lane behind it. Off any man, the lane
        /// nearest the ground under the point; over the trees and the sky,
        /// where there is no ground, the far lane.
        /// </summary>
        public int LaneAt(Vector2 screen, out bool onGround, out double groundX, out int groundLane)
        {
            onGround = GroundAt(screen, out groundX, out double z);
            groundLane = onGround ? LaneNearest(z) : -1;
            var cam = Root.CameraRig.Camera;
            var st = State;
            int over = -1;
            float nearest = float.MaxValue;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive || (m.Side != Root.PlayerSide && !m.Seen)) continue;
                var (mx, mz) = Root.ArmyView.Where(Root.Driver, i);
                float y = (float)Root.Ground.HeightAt(mx, mz) + (float)m.High;
                float tall = m.Posture == Posture.Prone ? 0.5f : m.Posture == Posture.Crouched ? 1.15f : 1.8f;
                var feet = cam.WorldToScreenPoint(Coords.World(mx, mz, y));
                var head = cam.WorldToScreenPoint(Coords.World(mx, mz, y + tall));
                if (feet.z <= 0) continue;
                float half = Mathf.Max(6f, (head.y - feet.y) / tall * 0.45f);
                if (screen.x < feet.x - half || screen.x > feet.x + half || screen.y < feet.y - 4f || screen.y > head.y + 4f) continue;
                if (feet.z < nearest) { nearest = feet.z; over = st.Squads[m.Squad].Lane; }
            }
            if (over >= 0) return over;
            return onGround ? groundLane : Coords.Lanes.Length - 1;
        }

        public bool Aim(Vector2 screen)
        {
            _lastAim = screen;
            int lane = LaneAt(screen, out bool onGround, out double gx, out int groundLane);
            // The post: the pointer on it, or it chosen by hand, and the card in hand one that can go up it.
            int post = PostFor(Armed);
            bool up = post >= 0 && OverPost(screen, post);
            if (_chosen >= 0)
            {
                if ((screen - _chosenAt).sqrMagnitude > ChoiceHolds * ChoiceHolds) _chosen = -1;
                else if (_chosen >= Coords.Lanes.Length) up = post >= 0;
                else { lane = _chosen; up = false; }
            }
            if (up) { ToPost(post); return true; }
            TargetPost = -1;
            TargetLane = lane;
            HasTarget = true;
            TargetX = Along(screen, lane, onGround && groundLane == lane, gx);
            return true;
        }

        /// <summary>
        /// Along the lane: under the pointer if it is on that lane's ground; else where the line of sight through the pointer
        /// crosses the lane (over a man, the trees or the sky).
        /// </summary>
        private double Along(Vector2 screen, int lane, bool under, double groundX)
        {
            double x = groundX;
            if (!under)
            {
                var ray = Root.CameraRig.Camera.ScreenPointToRay(screen);
                float planeZ = Coords.WorldZ(Coords.Lanes[lane]);
                if (Mathf.Abs(ray.direction.z) > 1e-5f)
                {
                    float t = (planeZ - ray.origin.z) / ray.direction.z;
                    if (t > 0) x = ray.origin.x + ray.direction.x * t;
                }
            }
            return Math.Max(-Coords.HalfLength, Math.Min(Coords.HalfLength, x));
        }

        /// <summary>The lane and the place along it under a screen point (or in the lane asked for, if one is): what is to be built is pointed at as a card is.</summary>
        public bool Point(Vector2 screen, int wanted, out int lane, out double x)
        {
            lane = LaneAt(screen, out bool onGround, out double gx, out int groundLane);
            if (wanted >= 0) lane = Math.Min(wanted, Coords.Lanes.Length - 1);
            x = Along(screen, lane, onGround && groundLane == lane, gx);
            return true;
        }

        /// <summary>Hold a card on a lane at an x without the pointer: for a capture and the tests.</summary>
        public void Hold(Card card, int lane, double x)
        {
            Armed = card;
            TargetLane = lane; TargetX = x; HasTarget = card != null;
            // (A lane past the last is a post, as a capture's call-in is.)
            TargetPost = -1;
            if (card != null && lane >= Coords.Lanes.Length && PostFor(card) == lane - Coords.Lanes.Length) ToPost(lane - Coords.Lanes.Length);
        }

        /// <summary>Place the armed card at a screen point. Returns whether a purchase was sent.</summary>
        public bool PlaceAt(Vector2 screen)
        {
            if (Armed == null || !Aim(screen)) return false;
            return TargetPost >= 0 ? PlaceOnPost(TargetPost) : Place(TargetLane, TargetX);
        }

        /// <summary>Send the card in hand's squad up a post.</summary>
        public bool PlaceOnPost(int post)
        {
            var card = Armed;
            if (card == null || PostFor(card) != post) return false;
            var p = State.Posts[post];
            Root.Driver.Match.Issue(Command.BuyTo(Root.PlayerSide, card.Id, post));
            Placed?.Invoke(card, p.Lane, p.FootX);
            Disarm();
            return true;
        }

        /// <summary>Place the armed card in a lane at an x. UIAudit places cards through here.</summary>
        public bool Place(int lane, double x)
        {
            var card = Armed;
            if (card == null) return false;
            Root.Driver.Match.Issue(Command.Buy(Root.PlayerSide, card.Id, lane, x));
            Placed?.Invoke(card, lane, x);
            Disarm();
            return true;
        }

        /// <summary>How far a card's effect reaches, for the marker: the radii Deck.Buy uses.</summary>
        public static float Radius(Card c) => c.Id switch
        {
            "us-arty" => 17f, "us-airstrike" => 11f, "us-smoke" => 14f,
            "us-frag" or "vc-frag" => (float)Tune.FragRadius,
            "vc-punji" => 3.2f, "vc-tripwire" => 5f, "vc-spider" => 2.4f, "vc-tunnel" => 8f,
            _ => 0f,
        };

        /// <summary>
        /// Where a squad bought now would come in: its side's end of the lane, or on The Razorback the ground the side holds
        /// furthest forward in it, or its caves (Rally, PLAN §12.151), as the simulation will bring it in.
        /// </summary>
        public double EntryX
        {
            get
            {
                var st = Root.Driver.State;
                return Rally.EntryX(st, Root.PlayerSide, Math.Max(0, Math.Min(st.Lanes.Length - 1, TargetLane)));
            }
        }

        private void DrawMarker()
        {
            if (Marks == null || Root == null || Root.CameraRig == null) return;
            Marks.Material = LaneMaterial;
            bool show = Armed != null && HasTarget;
            Marks.PostAt = show && TargetPost >= 0 && TargetPost < State.Posts.Count
                ? new Vector3((float)State.Posts[TargetPost].X, (float)State.Posts[TargetPost].Z, (float)State.Posts[TargetPost].Height) : (Vector3?)null;
            Marks.Show(Root.Ground, Root.CameraRig.Camera.transform, show, TargetLane, TargetX,
                       show ? Radius(Armed) : 0f, EntryX, (float)Combat.Advance(Root.Driver.State, Root.PlayerSide), Time.unscaledDeltaTime);
        }
    }
}
