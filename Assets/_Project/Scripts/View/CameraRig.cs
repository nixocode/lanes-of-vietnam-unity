using System.Runtime.InteropServices;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The camera. Its first view is brief §4's: side-on, a long lens from a long way back, panning along the line
    /// and dollying in. The owner, 2026-11-20: "add different perspectives and camera modes ... you should be able
    /// to zoom in the map". So there are four views (L, or the top bar's VIEW, steps through them), each a composed
    /// shot and none a free orbit. An orbit lets the player break the picture in one drag, and the world is built
    /// for this lens: the plants are cards turned to it and the mountains are a fan around it. So no view turns far
    /// from it, and none looks over the treeline at the bare ground behind.
    /// <list type="bullet">
    /// <item>BATTLE: the authored view.</item>
    /// <item>HIGH: raised, looking down on the lanes: each lane apart, the ground between them seen.</item>
    /// <item>GROUND: a man's eye, just behind the foreground plants: the fight close and level.</item>
    /// <item>ALONG THE LINE: from above the player's own end, turned toward the enemy's: the lanes in depth.</item>
    /// </list>
    /// In every view the zoom goes on past the dolly with the lens alone, until a man fills the frame. The camera
    /// follows the selected squad on Space (Commander), and the field glasses look where the pointer is.
    /// <para>
    /// And over the views, the soldier's view (<see cref="Soldier"/>, S): the camera over one man's shoulder, turned as
    /// he turns. It is the one that turns away from the lens the world was built for (PLAN §12.106 says what that costs).
    /// </para>
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        public enum Look { Battle, High, Ground, Along }
        public static readonly string[] LookNames = { "BATTLE", "HIGH", "GROUND", "ALONG THE LINE" };

        /// <summary>The view the camera is in, or going to.</summary>
        public Look Mode { get; private set; }
        /// <summary>Raised when the view changes (the HUD says which).</summary>
        public event System.Action<Look> LookChanged;

        /// <summary>
        /// The soldier's view (S; the owner, 2026-12-07): while it is on, the camera is over a man's shoulder, whatever
        /// <see cref="Mode"/> is, and the pan follows him. Out of it, the view it came from, craned back to.
        /// </summary>
        public readonly SoldierView Soldier = new SoldierView();
        // The seconds the frame's moves are for (Apply's soldier pose); the plant cards' turn as last set, and whether the
        // camera was over a man's shoulder when the crane now under way began (the cards turn back with it).
        private float _dt;
        private float _cardTurn;
        private bool _soldierShown, _blendFromSoldier;
        private static readonly int CardTurnId = Shader.PropertyToID("_LovCardTurn");
        private Vector2 _dragLast;

        /// <summary>Pan position along the line, metres: the point every view looks at.</summary>
        public float X;

        /// <summary>How far in the zoom is: 0 the view as composed, 1 the dolly's end, 2 the lens at its narrowest.</summary>
        public float Zoomed => _zoom;
        /// <summary>0 at the authored distance, 1 at the closest dolly.</summary>
        public float Dolly => Mathf.Clamp01(_zoom);
        /// <summary>Past the dolly, the lens alone: 0 where the dolly ends, 1 at <see cref="DeepFov"/>.</summary>
        public float Magnify => Mathf.Clamp01(_zoom - 1f);

        /// <summary>
        /// How far the dolly brings the camera in, metres, and the lens it ends
        /// on: together about 2.2x closer at full zoom. 16 m stops the camera
        /// before the foreground plants (sim z 22), so it never zooms into a
        /// fern. The owner asked for a zoom that is felt; 9 m alone was not.
        /// </summary>
        public const float DollyRange = 16f;
        public const float ZoomFov = 12f;
        /// <summary>
        /// The lens at the end of the zoom, in every view. 5 degrees from where the battle view's dolly stops puts a man
        /// in the near lane in the frame head to foot. The owner, 2026-11-20: "you should be able to zoom in the map";
        /// the dolly's 2.2x showed a squad, not a man.
        /// </summary>
        public const float DeepFov = 5f;

        // The views placed from the point they look at (the lanes, at the pan position): how high the eye is over it and
        // how far back, turned how many degrees toward the enemy's end; the lens; the share of the way the dolly brings
        // the eye in and the lens there; and how far up the picture the lanes sit (0 the bottom, 1 the top).
        private readonly struct Shot
        {
            public readonly float Up, Back, Turn, Fov, In, InFov, Frame;
            public Shot(float up, float back, float turn, float fov, float @in, float inFov, float frame)
            { Up = up; Back = back; Turn = turn; Fov = fov; In = @in; InFov = inFov; Frame = frame; }
        }
        // (HIGH: the top of the picture meets the treeline's crowns, never the ground behind them. ALONG THE LINE: turned
        // no further than the plants' cards still read as plants, and looking down enough that the horizon, where the
        // mountains run out a little past the authored lens's edges, is out of the picture.)
        private static readonly Shot HighShot = new Shot(15f, 38f, 0f, 24f, 0.45f, 15f, 0.40f);
        private static readonly Shot AlongShot = new Shot(12f, 36f, 24f, 24f, 0.45f, 15f, 0.40f);
        /// <summary>
        /// The ground view's eye: not placed from the lanes but standing at sim z 26, behind the foreground plants (z 11.5
        /// to 22, under 1.4 m, so it sees over them), a man's height over the ground. Its zoom is the lens alone: walking
        /// it in would put it in the ferns.
        /// </summary>
        public const float GroundEyeZ = 26f, GroundEyeHeight = 1.75f, GroundFov = 26f, GroundInFov = 14f, GroundFrame = 0.42f;
        /// <summary>Seconds a change of view takes: the camera craned from one to the next, not cut.</summary>
        public const float BlendSeconds = 0.8f;

        /// <summary>Pan limit: the playfield plus enough to see the firebase and the jungle edge whole.</summary>
        public static float PanLimit => (float)Coords.HalfLength + 8f;

        /// <summary>Metres a second the keys pan at the authored view; nearer in, slower, so the picture moves as fast.</summary>
        public float PanSpeed = 16f;

        /// <summary>
        /// The longest a frame counts for, seconds, in the camera's moves: a fifteenth of a second, so a machine drawing
        /// fifteen frames a second still moves the camera at its pace. A frame the browser holds up for longer (the match
        /// being set up, a shader drawn for the first time) slows the camera for that frame instead of throwing it
        /// forward: the opening's pan had one of 113 ms as the match began.
        /// </summary>
        public const float MaxStep = 1f / 15f;

        /// <summary>
        /// The pointer at the left or right edge of the view pans the camera:
        /// one finger on a trackpad, no button. Only over the scene itself (the
        /// bars and the deck keep their corners), and never while dragging.
        /// </summary>
        public bool EdgePan = true;
        /// <summary>The share of the view's width at each side that pans, and the band of its height that counts.</summary>
        public const float EdgeZone = 0.045f, EdgeBottom = 0.17f, EdgeTop = 0.84f;

#if UNITY_WEBGL && !UNITY_EDITOR
        // The browser's wheel and pointer, read by LovInput.jslib (why: there).
        [DllImport("__Internal")] private static extern void LovInput_Init();
        [DllImport("__Internal")] private static extern float LovInput_Zoom();
        [DllImport("__Internal")] private static extern float LovInput_Pan();
        [DllImport("__Internal")] private static extern float LovInput_Drag();
        [DllImport("__Internal")] private static extern float LovInput_DragY();
        [DllImport("__Internal")] private static extern void LovInput_HidePointer(int hide);
        [DllImport("__Internal")] private static extern void LovInput_Pad(int on, float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3);
        [DllImport("__Internal")] private static extern float LovInput_PointerX();
        [DllImport("__Internal")] private static extern float LovInput_PointerY();
        [DllImport("__Internal")] private static extern int LovInput_Dragging();
        [DllImport("__Internal")] private static extern float LovInput_CanvasWidth();
        [DllImport("__Internal")] private static extern float LovInput_SteerX();
        [DllImport("__Internal")] private static extern float LovInput_SteerY();
        [DllImport("__Internal")] private static extern int LovInput_Steering();
        [DllImport("__Internal")] private static extern int LovInput_Touch();
        [DllImport("__Internal")] private static extern void LovInput_Lock(int on);
        [DllImport("__Internal")] private static extern int LovInput_Locked();
        [DllImport("__Internal")] private static extern float LovInput_LookX();
        [DllImport("__Internal")] private static extern float LovInput_LookY();
        [DllImport("__Internal")] private static extern int LovInput_LockLost();
        private bool _browser;
#endif
        private float _trauma;
        /// <summary>A blast nearby: shake the camera, 0..1. It adds up and dies away in half a second.</summary>
        public void Shake(float amount) { if (CaptureSettings.Active == null && !NoShake) _trauma = Mathf.Clamp01(_trauma + amount); }
        /// <summary>The camera is not shaken (the frame-time probe's <c>off=shake</c>: what a blast's shake costs is a run with it against a run without).</summary>
        public bool NoShake;

        /// <summary>In a browser: the pointer is dragging the camera (so the release is not a click).</summary>
        public bool BrowserDragging { get; private set; }
        /// <summary>
        /// The last pointer was a finger (PLAN §12.105; LovInput.jslib reads the gestures): a card is put down when the
        /// finger is lifted, not when it lands, and nothing pans at the edge. Outside a browser, <see cref="Page.Touch"/>.
        /// </summary>
        public bool Finger { get; private set; }
        /// <summary>Set by the HUD: is the pointer on a part of it that takes clicks? (No edge pan there, and no drag begun there.)</summary>
        public System.Func<bool> HudHasPointer = () => false;
        private bool _pressOnHud;

        /// <summary>
        /// Walking a man, the mouse is his eyes (the owner, 2026-12-08: "w,a,s,d to move him and mouse to move, then escape
        /// ... to go back to normal camera"): the pointer is locked to the game and its travel turns the camera, and the
        /// crosshair stays in the middle. Commander asks for it on taking a man and lets it go on giving him back.
        /// </summary>
        public bool MouseLocked { get; private set; }
        /// <summary>The mouse's turn, locked, against a drag's (a drag holds the world; the locked mouse is the eyes, a little slower).</summary>
        public const float MouseLookScale = 0.6f;
        /// <summary>The browser let the lock go while it was wanted (Escape, which a page with the pointer locked never sees); read once.</summary>
        public bool TakeLockLost() { bool v = _lockLost; _lockLost = false; return v; }
        private bool _lockLost, _wantLock;
        private float _lookX, _lookY, _dragY;

        /// <summary>
        /// The phone's soldier pad (SoldierPad) on, and where its stick and its buttons are, each a rectangle in the picture
        /// (0..1 from the top left): a finger that lands in one is the pad's, and neither drags nor pinches the camera.
        /// </summary>
        private static bool _pointerHidden;

        /// <summary>The browser's pointer over the game put out (down the sights), or back. Asked every frame; sent on a change.</summary>
        public static void HidePointer(bool hide)
        {
            if (hide == _pointerHidden) return;
            _pointerHidden = hide;
#if UNITY_WEBGL && !UNITY_EDITOR
            LovInput_HidePointer(hide ? 1 : 0);
#endif
        }

        public static void PadZones(bool on, Rect stick, Rect buttons)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            LovInput_Pad(on ? 1 : 0, stick.xMin, stick.yMin, stick.xMax, stick.yMax, buttons.xMin, buttons.yMin, buttons.xMax, buttons.yMax);
#endif
        }
        private Vector2 _aimMouse;
        private bool _aimMouseHeld;

        /// <summary>Lock the pointer to the game (on), or let it go.</summary>
        public void SetMouseLock(bool on)
        {
            _wantLock = on; _lockLost = false; _lookX = _lookY = 0;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!_browser) { LovInput_Init(); _browser = true; }
            LovInput_Lock(on ? 1 : 0);
#else
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
#endif
        }

        /// <summary>
        /// Field glasses (PLAN §12.7): up, the lens narrows to about 7 degrees (half the lens at most, however far in
        /// the zoom is) toward where the aim points, by the angle that point stood off the middle of the lens as it was.
        /// Whoever raises them aims them (AimGlasses; Commander, with the pointer while they are up). The wheel, while
        /// they are up, turns their magnification.
        /// </summary>
        public bool FieldGlasses;
        public const float GlassesFov = 7f, GlassesMin = 2.5f, GlassesMax = 12f;
        private float _glassesFov = GlassesFov;

        /// <summary>
        /// Where the zoom points: degrees up (+) or down from the lanes, toward what was under the pointer
        /// when the zoom went in, or where Option (or Cmd) and the mouse have steered it. The owner, playtest 8:
        /// "camera zooms only into one spot ... you should be able to zoom into whatever you want by holding
        /// down a key and moving the mouse". At the composed view it is none (the composition holds); it
        /// may be more the further in the zoom is.
        /// </summary>
        public float AimUp { get; private set; }

        /// <summary>
        /// A map whose ground climbs (MapDef.CameraRides, Rice Fields): the lanes' ground height at a pan position, which
        /// the camera rises and falls with, so the lanes up on the top step are framed as those by the river are. Null:
        /// it stays at its height (the firebase). Built once for the map, smoothed (<see cref="Profile"/>).
        /// </summary>
        public System.Func<float, float> LanesHeight;
        /// <summary>The ground under the ground view's eye at a pan position (<see cref="GroundEyeZ"/>), every map: smoothed, and never under a bump.</summary>
        public System.Func<float, float> EyeGround;
        /// <summary>Degrees the map has the battle view look further down than the authored one (MapDef.CameraDrop): the lanes higher in the frame.</summary>
        public float FrameDrop;
        /// <summary>Metres the map has the battle view's eye raised over the authored one (MapDef.CameraLift), looking down as much more as keeps the lanes where they sit in the frame.</summary>
        public float Lift;
        /// <summary>Metres the map has the battle view's eye further back than the authored one (MapDef.CameraBack).</summary>
        public float Back;
        /// <summary>
        /// A phone held sideways (Hud.Phone, set by the HUD): its bars take more of a short screen, and the near lane stood
        /// on the deck (the firebase 2.9% over it, Rice Fields 0.7% under it). The battle view there is a little wider, the
        /// lanes kept about where the authored view has them (ZoomPitch), and looks a little further down: PhoneLens times
        /// the lens and PhoneDrop degrees. Nothing on a computer. PLAN §12.129.
        /// </summary>
        public bool Phone;
        public const float PhoneLens = 1.08f, PhoneDrop = 0.5f;

        /// <summary>The height the camera rides at over its authored one, as it is now.</summary>
        public float Ride => LanesRide(X);
        private float _targetAimUp;
        /// <summary>The most the zoom may point off the lanes, degrees, at full zoom; and how far a pixel of steering turns it.</summary>
        public const float MaxAimUp = 7f, SteerDegreesPerPixel = 0.03f;
        public float Zoom { get; private set; }          // 0 = authored lens, 1 = glasses
        private Vector2 _glassesAim, _glassesTarget;      // viewport offset from centre, -0.5..0.5

        /// <summary>
        /// The camera follows: a pan position each frame, or null once what it followed is gone (Commander, Space: the
        /// selected squad). Any pan by hand lets go.
        /// </summary>
        public System.Func<float?> Follow { get; private set; }
        /// <summary>Raised when the camera stops following, by hand or because what it followed is gone.</summary>
        public event System.Action FollowEnded;

        private Camera _cam;
        private float _targetX, _zoom, _targetZoom;
        private bool _dragging;
        private Vector3 _dragFrom;
        private float _dragX;
        // A change of view: the picture it started from, and how far along it is (1: done).
        private Vector3 _fromPos;
        private Quaternion _fromRot = Quaternion.identity;
        private float _fromFov, _blend = 1f;
        // The view as last placed, without glasses or shake: what the pan rates and the strip measure.
        private Pose _pose;

        public Camera Camera => _cam != null ? _cam : (_cam = GetComponent<Camera>());
        /// <summary>How far the picture is over a man's shoulder, 0..1, easing with the crane in and out (SoldierLook).</summary>
        public float SoldierWeight { get; private set; }

        /// <summary>Frames left of the soldier's look put on unseen, before the game is shown (SoldierLook.Warm).</summary>
        public int WarmLookFrames;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.fieldOfView = Coords.Camera.Fov;
            _cam.nearClipPlane = 0.5f;
            // The mountains reach 22 km (MountainView). A 0.5 m near plane still
            // leaves WebGL's 24-bit depth about a millimetre of precision at 100 m.
            _cam.farClipPlane = 24000f;
            _targetX = X;
            _targetZoom = _zoom;
            Apply();
            if (GetComponent<SoldierLook>() == null) gameObject.AddComponent<SoldierLook>().Rig = this;
        }

        /// <summary>Jump there now (capture, selection), or glide there.</summary>
        public void Focus(float x, bool instant = false)
        {
            _targetX = Mathf.Clamp(x, -PanLimit, PanLimit);
            if (instant) { X = _targetX; Apply(); }
        }

        /// <summary>The dolly, 0..1 (the lens's own zoom past it back to none).</summary>
        public void SetDolly(float d, bool instant = false) => SetZoom(Mathf.Clamp01(d), instant);

        /// <summary>The whole zoom, 0..2: the dolly, then the lens alone.</summary>
        public void SetZoom(float z, bool instant = false)
        {
            _targetZoom = Mathf.Clamp(z, 0f, 2f);
            if (instant) { _zoom = _targetZoom; Apply(); }
        }

        /// <summary>Change the view: craned there over <see cref="BlendSeconds"/>, or at once. The aim comes back to the lanes.</summary>
        public void SetLook(Look look, bool instant = false)
        {
            // (A view chosen, L or VIEW, is the way out of the soldier's view too: to that view.)
            Soldier.Leave();
            if (look == Mode) return;
            var cam = Camera;
            _fromPos = transform.position;
            _fromRot = transform.rotation;
            _fromFov = cam != null ? cam.fieldOfView : Coords.Camera.Fov;
            Mode = look;
            _targetAimUp = 0f;
            if (instant) AimUp = 0f;
            _blend = instant ? 1f : 0f;
            Apply();
            LookChanged?.Invoke(look);
        }

        /// <summary>The next view (or the one before, step -1).</summary>
        public void NextLook(int step = 1)
        {
            int n = LookNames.Length;
            SetLook((Look)((((int)Mode + step) % n + n) % n));
        }

        /// <summary>The view named (BATTLE, HIGH, GROUND, ALONG, any case), for a capture or the frame-time probe's <c>look=</c>.</summary>
        public static Look? LookNamed(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string n = name.Trim().ToUpperInvariant();
            for (int i = 0; i < LookNames.Length; i++)
                if (LookNames[i] == n || LookNames[i].StartsWith(n + " ") || ((Look)i).ToString().ToUpperInvariant() == n) return (Look)i;
            return null;
        }

        /// <summary>Follow what <paramref name="x"/> says, until a pan by hand or it says null.</summary>
        public void StartFollow(System.Func<float?> x) => Follow = x;

        public void StopFollow()
        {
            if (Follow == null) return;
            Follow = null;
            FollowEnded?.Invoke();
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, MaxStep);
            _dt = dt;
            if (CaptureSettings.Active == null) HandleInput(dt);
            // (Over a man's shoulder the man is what the camera follows: Space's squad and the fight camera wait.)
            if (Follow != null && !Soldier.On)
            {
                float? fx = Follow();
                if (fx.HasValue) _targetX = Mathf.Clamp(fx.Value, -PanLimit, PanLimit);
                else StopFollow();
            }
            // Glasses come up quickly and go down a little slower, like hands.
            // Where they point is set by whoever raised them (AimGlasses): the
            // rig reading the mouse itself overrode every other caller — UIAudit
            // aimed right and the camera turned left, toward a headless mouse
            // parked at (0, 0).
            Zoom = Mathf.MoveTowards(Zoom, FieldGlasses ? 1f : 0f, dt * (FieldGlasses ? 5f : 3.5f));
            if (Zoom <= 0f) _glassesAim = _glassesTarget;
            else _glassesAim = Vector2.Lerp(_glassesAim, _glassesTarget, 1f - Mathf.Exp(-dt * 12f));
            // Critically damped glide toward the target: responsive, never overshoots.
            float k = 1f - Mathf.Exp(-dt * 9f);
            X = Mathf.Lerp(X, _targetX, k);
            _zoom = Mathf.Lerp(_zoom, _targetZoom, k);
            float most = MaxAimUp * Mathf.Min(1f, _targetZoom);
            _targetAimUp = Mathf.Clamp(_targetAimUp, -most, most);
            AimUp = Mathf.Lerp(AimUp, _targetAimUp, k);
            if (_blend < 1f) _blend = Mathf.Min(1f, _blend + dt / BlendSeconds);
            Apply();
        }

        private void HandleInput(float dt)
        {
            // L: the next view; Shift and L, the one before.
            if (Controls.Down(Controls.Act.NextView)) NextLook(Controls.Shift ? -1 : 1);

            // (Commanding only: walking a man, A and D are his feet. Controls says which.)
            float axis = 0;
            if (Controls.Held(Controls.Act.PanLeft)) axis -= 1;
            if (Controls.Held(Controls.Act.PanRight)) axis += 1;
            float pace = PanSpeed * PanScale();
            if (axis != 0) { StopFollow(); _targetX = Mathf.Clamp(_targetX + axis * pace * dt, -PanLimit, PanLimit); }

            // Two fingers (or the wheel) up and down zoom, sideways pan; one finger
            // with the button down drags the line, and at the view's edge pans.
            float zoom, sideways, drag = 0, px = -1, py = -1, cssToScreen = 1, steerX = 0, steerY = 0;
            bool steering;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!_browser) { LovInput_Init(); _browser = true; }
            zoom = LovInput_Zoom(); sideways = LovInput_Pan(); drag = LovInput_Drag(); _dragY = LovInput_DragY();
            px = LovInput_PointerX(); py = LovInput_PointerY();
            BrowserDragging = LovInput_Dragging() != 0;
            Finger = LovInput_Touch() != 0;
            cssToScreen = Screen.width / Mathf.Max(1f, LovInput_CanvasWidth());
            steerX = LovInput_SteerX(); steerY = LovInput_SteerY(); steering = LovInput_Steering() != 0;
            MouseLocked = LovInput_Locked() != 0;
            _lookX = LovInput_LookX() * cssToScreen; _lookY = LovInput_LookY() * cssToScreen;
            if (LovInput_LockLost() != 0) _lockLost = true;
#else
            MouseLocked = _wantLock && Cursor.lockState == CursorLockMode.Locked;
            _lookX = MouseLocked ? Input.GetAxisRaw("Mouse X") * 20f : 0f; _lookY = MouseLocked ? -Input.GetAxisRaw("Mouse Y") * 20f : 0f;
            Finger = Page.Touch;
            var wheel = Input.mouseScrollDelta;
            zoom = wheel.y * 0.12f;
            sideways = -wheel.x * 30f;
            var mouse = Input.mousePosition;
            if (Application.isFocused && mouse.x >= 0 && mouse.x <= Screen.width && mouse.y >= 0 && mouse.y <= Screen.height)
            { px = mouse.x / Screen.width; py = mouse.y / Screen.height; }
            steering = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            if (steering && _lastMouse.x >= 0) { steerX = mouse.x - _lastMouse.x; steerY = _lastMouse.y - mouse.y; }
            _lastMouse = mouse;
#endif
            if (Soldier.On) { SoldierInput(dt, zoom, sideways, drag, steering, steerX, steerY, cssToScreen); return; }
            // The glasses up: the wheel turns their magnification (up, closer). Else the zoom goes in toward what is
            // under the pointer, not the middle of the picture.
            if (zoom != 0 && FieldGlasses)
                _glassesFov = Mathf.Clamp(_glassesFov * Mathf.Pow(2f, -Mathf.Clamp(zoom, -0.6f, 0.6f) * 2f), GlassesMin, GlassesMax);
            else if (zoom != 0) ZoomToward(Mathf.Clamp(zoom, -0.6f, 0.6f), px, py);
            float mpp = MetresPerPixel() * cssToScreen;
            if (sideways != 0) { StopFollow(); PanBy(sideways * mpp); }
            // A press that began on the HUD (a card, the strip, a row of the squads' column, a plate) is the HUD's: in the
            // browser a left drag pans the line (LovInput), and one begun on the strip moved the camera twice.
            if ((Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) && HudHasPointer()) _pressOnHud = true;
            else if (!(Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2)) && !BrowserDragging) _pressOnHud = false;
            if (drag != 0 && !_pressOnHud) { StopFollow(); PanBy(-drag * mpp); }  // the ground follows the finger
            // Option (or Cmd) held: the mouse steers where the zoom points, along the line and up and down.
            if (steering)
            {
                if (steerX != 0) { StopFollow(); PanBy(steerX * mpp); }
                if (steerY != 0) _targetAimUp -= steerY * cssToScreen * SteerDegreesPerPixel;
            }
            // (Not while the glasses are up: they look where the pointer is, and a look to the side is not a pan. Nor with the
            // pointer on the HUD: the squads' column is at the left edge, Day 4.)
            if (EdgePan && !Finger && !steering && Zoom <= 0f && !FieldGlasses && px >= 0 && py > EdgeBottom && py < EdgeTop
                && !_dragging && !BrowserDragging && !Input.GetMouseButton(0))
            {
                float push = px < EdgeZone ? -(1f - px / EdgeZone) : px > 1f - EdgeZone ? (px - (1f - EdgeZone)) / EdgeZone : 0f;
                if (push != 0 && !HudHasPointer()) { StopFollow(); _targetX = Mathf.Clamp(_targetX + push * pace * 1.4f * dt, -PanLimit, PanLimit); }
            }

            // Drag with the right or middle button (the left is Commander's: it
            // starts a drag only when the press was not a click on a man). Not one that began on the HUD.
            if ((Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) && !_pressOnHud) BeginDrag(Input.mousePosition);
            if (_dragging && !(Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2))) _dragging = false;
            if (_dragging) DragTo(Input.mousePosition);
        }

        /// <summary>
        /// The keys, wheel and drags over a man's shoulder (<see cref="SoldierView"/>): nothing pans, since the man is what
        /// the camera follows. A and D go to the man before or after in his squad; the wheel brings the camera in or takes
        /// it back (the glasses up, it turns them, as anywhere); a drag turns it round him, and Option (or Cmd) and the
        /// mouse turn it and raise it.
        /// </summary>
        private void SoldierInput(float dt, float zoom, float sideways, float drag, bool steering, float steerX, float steerY, float cssToScreen)
        {
            if (Soldier.Controlling)
            {
                // Walking him (Commander has W A S D): Q and E, or the arrows, turn the camera, and the way he walks with it.
                float turn = 0f;
                if (Controls.Held(Controls.Act.TurnLeft)) turn -= 1f;
                if (Controls.Held(Controls.Act.TurnRight)) turn += 1f;
                if (turn != 0f) Soldier.Look(turn * SoldierView.TurnKeys * dt, 0f);
                // The mouse, locked: right turns him right, up looks up.
                if (_lookX != 0f || _lookY != 0f)
                {
                    float look = (float)SoldierShot.DegreesPerPixel * MouseLookScale * 1080f / Mathf.Max(1, Screen.height);
                    Soldier.Look(_lookX * look, _lookY * look);
                }
                _lookX = _lookY = 0f;
                // (The mouse not locked, which a browser may refuse: with the sights up, the pointer's own movement turns
                // and raises the rifle, so a scope is never stuck at the pitch it came up at; the owner's scope test of
                // 2026-12-09 found it held a degree down with the pointer showing in the middle of the glass. Not a finger:
                // Unity's pointer is where the last one landed, and the thumb from AIM to FIRE swung the rifle down, PLAN §12.208.)
                var mouse = (Vector2)Input.mousePosition;
                if (!MouseLocked && !Finger && Soldier.Aim != Sight.Hip && _aimMouseHeld)
                {
                    var d = mouse - _aimMouse;
                    float look = (float)SoldierShot.DegreesPerPixel * MouseLookScale * 1080f / Mathf.Max(1, Screen.height);
                    if (d.sqrMagnitude > 0f && d.sqrMagnitude < 400f * 400f) Soldier.Look(d.x * look, -d.y * look);
                }
                _aimMouse = mouse;
                _aimMouseHeld = Soldier.Aim != Sight.Hip;
            }
            else
            {
                if (Controls.Down(Controls.Act.PanLeft)) Soldier.Step(-1);
                if (Controls.Down(Controls.Act.PanRight)) Soldier.Step(1);
            }
            if (zoom != 0 && FieldGlasses)
                _glassesFov = Mathf.Clamp(_glassesFov * Mathf.Pow(2f, -Mathf.Clamp(zoom, -0.6f, 0.6f) * 2f), GlassesMin, GlassesMax);
            else if (zoom != 0) Soldier.Dolly(Mathf.Clamp(zoom, -0.6f, 0.6f));
            float deg = (float)SoldierShot.DegreesPerPixel * 1080f / Mathf.Max(1, Screen.height);
            if ((Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) && HudHasPointer()) _pressOnHud = true;
            else if (!(Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2)) && !BrowserDragging) _pressOnHud = false;
            // (A drag takes hold of the world, as it does to pan: the finger to the right, the view turns to the left.)
            // (Walking a man on a phone the pad's thumbs never reach here, LovInput_Pad: a finger held on its stick is not a press on the
            // HUD that stops the other from looking. And there the thumb is his eyes and not a hand on the world, as in any shooter on
            // a phone, and as the mouse is: drawn to the right, he looks right.)
            bool padLook = Finger && Soldier.Controlling;
            if (drag != 0 && (!_pressOnHud || padLook)) Soldier.Look((padLook ? drag : -drag) * cssToScreen * deg, 0f);
            if (sideways != 0) Soldier.Look(sideways * cssToScreen * deg * 0.5f, 0f);
            if (steering) Soldier.Look(steerX * cssToScreen * deg, steerY * cssToScreen * deg);
            // (The pointer locked, the mouse already turns him, and the right button is the sights' alone: a drag begun with it
            // turned the camera a second time by wherever the browser left the pointer, PLAN §12.131.)
            // Walking a man the right button is never a drag, locked or not: where the browser refused the lock (or a click let
            // it go) the sights came up and the view swung with them as the hand moved (the owner, 2026-12-11). The middle
            // button still turns him there.
            if ((Input.GetMouseButtonDown(2) || Input.GetMouseButtonDown(1) && !Soldier.Controlling) && !_pressOnHud && !(Soldier.Controlling && MouseLocked)) BeginDrag(Input.mousePosition);
            // A finger drawn up or down on a phone, walking a man: he looks up or down, more slowly than he turns (the stick and the
            // buttons are the HUD's).
            if (_dragY != 0 && padLook) Soldier.Look(0f, _dragY * cssToScreen * deg * MouseLookScale);
            _dragY = 0f;
            if (_dragging && !(Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2))) _dragging = false;
            if (_dragging) DragTo(Input.mousePosition);
        }

        /// <summary>Where along the line the camera is going (it glides there).</summary>
        public float TargetX => _targetX;

        /// <summary>Pan by some metres along the line.</summary>
        public void PanBy(float metres) => _targetX = Mathf.Clamp(_targetX + metres, -PanLimit, PanLimit);

        /// <summary>Zoom in (+) or out (-): 1 is the dolly's whole range, and as much again is the lens's own.</summary>
        public void ZoomBy(float amount) => _targetZoom = Mathf.Clamp(_targetZoom + amount, 0f, 2f);

        private Vector3 _lastMouse = new Vector3(-1, -1, 0);

        /// <summary>
        /// Zoom, keeping what is under the pointer (viewport 0..1; -1, the middle) under it: the line pans as the view
        /// narrows, and the aim tilts toward it. Along the line, exactly: the point the pointer's ray meets at the
        /// lanes' depth, in the view zoomed and not, and the pan the difference.
        /// </summary>
        public void ZoomToward(float amount, float px, float py)
        {
            float before = _targetZoom;
            ZoomBy(amount);
            if (px < 0 || py < 0 || Mathf.Approximately(before, _targetZoom)) return;
            float aspect = Camera != null ? Camera.aspect : 16f / 9f;
            if (AlongAt(PoseOf(Mode, _targetX, before, _targetAimUp), aspect, px, py, out float x0)
                && AlongAt(PoseOf(Mode, _targetX, _targetZoom, _targetAimUp), aspect, px, py, out float x1))
                _targetX = Mathf.Clamp(_targetX + x0 - x1, -PanLimit, PanLimit);
            _targetAimUp += (py - 0.5f) * (PoseOf(Mode, _targetX, before, 0f).Fov - PoseOf(Mode, _targetX, _targetZoom, 0f).Fov);
        }

        /// <summary>Where along the line a viewport point's ray meets the lanes' depth (sim z between the near and far lanes), from a pose.</summary>
        private static bool AlongAt(Pose p, float aspect, float px, float py, out float x)
        {
            float t = Mathf.Tan(p.Fov * 0.5f * Mathf.Deg2Rad);
            var dir = p.Rot * new Vector3((px * 2f - 1f) * t * aspect, (py * 2f - 1f) * t, 1f);
            float planeZ = Coords.WorldZ(AnchorSimZ);
            x = 0;
            if (dir.z <= 1e-4f) return false;
            float s = (planeZ - p.Pos.z) / dir.z;
            if (s <= 0) return false;
            x = p.Pos.x + dir.x * s;
            return true;
        }

        /// <summary>Start a drag at a screen point: the ground under it stays under it.</summary>
        public void BeginDrag(Vector2 screen)
        {
            if (!Soldier.On) StopFollow();
            _dragging = true;
            _dragFrom = screen;
            _dragLast = screen;
            _dragX = _targetX;
        }

        /// <summary>Drag on: the line pans under the pointer; over a man's shoulder, the camera turns round him.</summary>
        public void DragTo(Vector2 screen)
        {
            if (!_dragging) return;
            if (Soldier.On)
            {
                float deg = (float)SoldierShot.DegreesPerPixel * 1080f / Mathf.Max(1, Screen.height);
                Soldier.Look(-(screen.x - _dragLast.x) * deg, (screen.y - _dragLast.y) * deg);
                _dragLast = screen;
                return;
            }
            _targetX = Mathf.Clamp(_dragX - (screen.x - _dragFrom.x) * MetresPerPixel(), -PanLimit, PanLimit);
        }

        /// <summary>
        /// Metres along the line a screen pixel spans at the near lane, through the lens as it is now: the eye's
        /// distance to the near lane at the pan position (along the turned view, as much more as the turn makes it).
        /// </summary>
        public float MetresPerPixel()
        {
            float fov = Camera != null ? Camera.fieldOfView : Coords.Camera.Fov;
            return 2f * NearDistance() * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height) / Mathf.Cos(_pose.Turn * Mathf.Deg2Rad);
        }

        /// <summary>Half the width of ground the picture spans at the near lane, metres along the line (the tactical strip's window).</summary>
        public float ViewHalfWidth()
        {
            var cam = Camera;
            float fov = cam != null ? cam.fieldOfView : Coords.Camera.Fov, aspect = cam != null ? cam.aspect : 16f / 9f;
            return NearDistance() * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * aspect / Mathf.Cos(_pose.Turn * Mathf.Deg2Rad);
        }

        // The eye's distance to the near lane at the pan position, as the view is placed now.
        private float NearDistance()
        {
            var near = Coords.World(X, Coords.Lanes[0], LanesRide(X) + AnchorY);
            return Mathf.Max(1f, Vector3.Distance(_pose.Pos, near));
        }

        // The keys' and the edge's pace against the authored view's: as fast across the picture however far in.
        private float PanScale()
        {
            float authored = (Coords.Camera.SimZ - (float)Coords.Lanes[0]) * Mathf.Tan(Coords.Camera.Fov * 0.5f * Mathf.Deg2Rad);
            float now = NearDistance() * Mathf.Tan((Camera != null ? Camera.fieldOfView : Coords.Camera.Fov) * 0.5f * Mathf.Deg2Rad);
            return Mathf.Clamp(now / authored, 0.12f, 1.5f);
        }

        public void EndDrag() => _dragging = false;

        /// <summary>Point the glasses at a viewport position (0..1), as a click would. For UIAudit, and Commander with the pointer.</summary>
        public void AimGlasses(Vector2 viewport)
            => _glassesTarget = new Vector2(Mathf.Clamp(viewport.x - 0.5f, -0.5f, 0.5f), Mathf.Clamp(viewport.y - 0.5f, -0.5f, 0.5f));

        /// <summary>A man's chest between the near and the far lanes: what the zoom keeps in frame (a third lane behind them is higher in it).</summary>
        private const float AnchorY = 1.0f;
        private static float AnchorSimZ => (float)(Coords.Lanes[0] + Coords.Lanes[1]) * 0.5f;

        private float LanesRide(float x) => LanesHeight != null ? LanesHeight(x) : 0f;
        private float EyeRide(float x) => EyeGround != null ? EyeGround(x) : 0f;

        /// <summary>How much further down the battle view looks for being <see cref="Lift"/> higher: what the lanes' anchor drops by, seen from there.</summary>
        private float LiftPitch(float camSimZ)
        {
            if (Lift == 0f) return 0f;
            float d = camSimZ - AnchorSimZ;
            return (Mathf.Atan2(Coords.Camera.Height + Lift - AnchorY, d) - Mathf.Atan2(Coords.Camera.Height - AnchorY, d)) * Mathf.Rad2Deg;
        }

        /// <summary>Degrees below the horizontal, from a camera at this depth, to the lanes' anchor.</summary>
        private static float AnchorDrop(float camSimZ)
            => Mathf.Atan2(Coords.Camera.Height - AnchorY, camSimZ - AnchorSimZ) * Mathf.Rad2Deg;

        /// <summary>
        /// The extra pitch down that keeps the lanes where the authored view has
        /// them on the screen (~23% up), however far the dolly and the lens have
        /// zoomed. Without it the lanes left the bottom of the frame: the
        /// authored camera looks nearly level, and zoomed to 12 degrees from 16 m
        /// closer, the men were below the picture. 0 at the authored view.
        /// </summary>
        public static float ZoomPitch(float camSimZ, float lens)
        {
            var look = Coords.Camera.Rotation * Vector3.forward;
            float basePitch = -Mathf.Asin(look.y) * Mathf.Rad2Deg;
            float frac = Mathf.Tan((AnchorDrop(Coords.Camera.SimZ) - basePitch) * Mathf.Deg2Rad) / Mathf.Tan(Coords.Camera.Fov * 0.5f * Mathf.Deg2Rad);
            float off = Mathf.Atan(frac * Mathf.Tan(lens * 0.5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
            return AnchorDrop(camSimZ) - off - basePitch;
        }

        /// <summary>Which way ALONG THE LINE turns: toward the enemy's end of the map, from the player's own (+1, screen right).</summary>
        private static float TurnSign
        {
            get
            {
                var root = GameRoot.Instance;
                if (root == null || root.WorldMap == null) return 1f;
                bool usWest = !root.WorldMap.UsEast;
                return (root.PlayerSide == Side.Us) == usWest ? 1f : -1f;
            }
        }

        private struct Pose
        {
            public Vector3 Pos;
            public Quaternion Rot;
            public float Fov, Turn;
        }

        /// <summary>Where a view puts the camera, panned to x and zoomed to zoom (0..2), aimed up by aimUp degrees: no glasses, no shake.</summary>
        private Pose PoseOf(Look look, float x, float zoom, float aimUp)
        {
            float dolly = Mathf.Clamp01(zoom), deep = Mathf.Clamp01(zoom - 1f);
            float lanes = LanesRide(x);
            var p = new Pose();
            if (look == Look.Battle)
            {
                // The authored view, as it always was: the dolly along z, the lens, and the pitch that keeps the lanes
                // where they are in the frame (ZoomPitch); the map's drop; the aim.
                float simZ = Coords.Camera.SimZ + Back - dolly * DollyRange;
                float lens = Mathf.Lerp(Mathf.Lerp(Coords.Camera.Fov, ZoomFov, dolly), DeepFov, deep);
                if (Phone) lens *= PhoneLens;
                float pitch = ZoomPitch(simZ, lens) - aimUp + (FrameDrop + (Phone ? PhoneDrop : 0f)) * lens / Coords.Camera.Fov + LiftPitch(simZ);
                p.Pos = Coords.World(x, simZ, Coords.Camera.Height + Lift + lanes);
                p.Rot = Coords.Camera.Rotation * Quaternion.Euler(pitch, 0, 0);
                p.Fov = lens;
                return p;
            }
            var at = Coords.World(x, AnchorSimZ, lanes + AnchorY);
            float frame;
            if (look == Look.Ground)
            {
                p.Pos = Coords.World(x, GroundEyeZ, EyeRide(x) + GroundEyeHeight);
                p.Fov = Mathf.Lerp(Mathf.Lerp(GroundFov, GroundInFov, dolly), DeepFov, deep);
                frame = GroundFrame;
            }
            else
            {
                var s = look == Look.High ? HighShot : AlongShot;
                p.Turn = s.Turn * TurnSign;
                // From the point looked at: back the way the view looks, and up; the dolly takes the eye a share of the way in.
                // (World z is -sim z: the camera's side of the lanes is -z.)
                var back = Quaternion.Euler(0, p.Turn, 0) * new Vector3(0, s.Up, -s.Back);
                p.Pos = at + back * (1f - s.In * dolly);
                p.Fov = Mathf.Lerp(Mathf.Lerp(s.Fov, s.InFov, dolly), DeepFov, deep);
                frame = s.Frame;
            }
            // Look at the lanes, then up so they sit `frame` of the way up the picture; and up by the aim.
            float lift = Mathf.Atan((0.5f - frame) * 2f * Mathf.Tan(p.Fov * 0.5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
            p.Rot = Quaternion.LookRotation(at - p.Pos, Vector3.up) * Quaternion.Euler(-lift - aimUp, 0, 0);
            return p;
        }

        private void Apply()
        {
            var cam = Camera;
            float aspect = cam != null ? cam.aspect : 16f / 9f;
            _pose = PoseOf(Mode, X, _zoom, AimUp);
            // Over a man's shoulder: his camera, in place of the view's (the glasses and the shake on it as on any). In, out,
            // or on to another man, the camera is craned there from where it is.
            Vector3 sPos = default; Quaternion sRot = Quaternion.identity; float sFov = 0f;
            bool soldier = Soldier.On && Soldier.TryPose(_dt, out sPos, out sRot, out sFov);
            if (Soldier.TakeCut()) BeginBlend();
            if (soldier)
            {
                _pose.Pos = sPos; _pose.Rot = sRot; _pose.Fov = sFov; _pose.Turn = 0f;
                X = _targetX = Mathf.Clamp(Soldier.AlongX, -PanLimit, PanLimit);
            }
            _soldierShown = soldier;
            // The glasses: from the lens as it is, toward the point the aim showed in it, by the angle it stood off the
            // middle of that lens; at least twice as close as the lens.
            float e = Zoom * Zoom * (3f - 2f * Zoom);
            float t = Mathf.Tan(_pose.Fov * 0.5f * Mathf.Deg2Rad);
            float yaw = Mathf.Atan(_glassesAim.x * 2f * t * aspect) * Mathf.Rad2Deg * e;
            float pitch = -Mathf.Atan(_glassesAim.y * 2f * t) * Mathf.Rad2Deg * e;
            var rot = _pose.Rot * Quaternion.Euler(pitch, yaw, 0);
            float fov = Mathf.Lerp(_pose.Fov, Mathf.Min(_glassesFov, _pose.Fov * 0.5f), e);
            var pos = _pose.Pos;
            // From one view to the next, a crane's move.
            if (_blend < 1f)
            {
                float b = Mathf.SmoothStep(0f, 1f, _blend);
                pos = Vector3.Lerp(_fromPos, pos, b);
                rot = Quaternion.Slerp(_fromRot, rot, b);
                fov = Mathf.Lerp(_fromFov, fov, b);
            }
            if (cam != null) cam.fieldOfView = fov;
            if (_trauma > 0.001f)
            {
                // Squared, so a small blast barely moves it; a few centimetres and a fraction of a degree at most.
                // (At 11 swings a second, a jolt. It was 38, near one a frame at 60 Hz: the picture jumped two or three pixels
                // up and down from frame to frame, and over a man's shoulder that read as flicker, not as a blast; on Rice
                // Fields it was two thirds of what blinked in the soldier's view. PLAN, "Flicker", 2026-12-25.)
                float k = _trauma * _trauma, tt = Time.unscaledTime * 11f;
                pos += new Vector3(Mathf.PerlinNoise(tt, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, tt) - 0.5f, 0) * (0.22f * k);
                rot *= Quaternion.Euler((Mathf.PerlinNoise(tt, 5.1f) - 0.5f) * 0.5f * k, (Mathf.PerlinNoise(9.2f, tt) - 0.5f) * 0.5f * k, 0);
                _trauma = Mathf.Max(0, _trauma - Time.unscaledDeltaTime * 2.2f);
            }
            transform.SetPositionAndRotation(pos, rot);
            // The plant cards face this camera while it is over a man's shoulder, and turn back as it cranes out; in every
            // other view they stay as they were built, facing the lens, and the shader is given 0, which is that exactly.
            float weight = soldier ? 1f : _blendFromSoldier && _blend < 1f ? 1f - Mathf.SmoothStep(0f, 1f, _blend) : 0f;
            // (Into the view the look eases in as the crane comes down; SoldierLook reads it.)
            SoldierWeight = soldier && _blend < 1f && !_blendFromSoldier ? Mathf.SmoothStep(0f, 1f, _blend) : weight;
            // The look over a man's shoulder put on for a few frames while the page still covers the game (SoldierLook.Warm,
            // PLAN §12.138), so whatever it draws for the first time is drawn then and not in the first crane.
            if (WarmLookFrames > 0)
            {
                WarmLookFrames--;
                if (!Warmup.Done) { SoldierWeight = Mathf.Max(SoldierWeight, 0.5f); weight = Mathf.Max(weight, 0.5f); }
            }
            float turn = SoldierView.CardTurn(rot, weight);
            if (turn != _cardTurn) { _cardTurn = turn; Shader.SetGlobalFloat(CardTurnId, turn); }
        }

        // A crane from where the camera is now to wherever the view puts it.
        private void BeginBlend()
        {
            var cam = Camera;
            _fromPos = transform.position;
            _fromRot = transform.rotation;
            _fromFov = cam != null ? cam.fieldOfView : Coords.Camera.Fov;
            _blendFromSoldier = _soldierShown;
            _blend = 0f;
        }

        /// <summary>
        /// A height along the line, sampled once for a map and smoothed: what the camera rides on. The height is sampled
        /// every quarter metre and averaged with weights that fall away over <c>sigma</c> metres (a Gaussian), so a
        /// paddy's step, a bank, a bund is a slope the camera climbs, not a stair it jumps up. Before, the ride was
        /// eighteen samples taken each frame, which stepped as each crossed a terrace's edge, and the opening's pan set
        /// the camera's height outright every frame: the owner, 2026-11-20, Rice Fields "still jumpy when entering and
        /// the camera is panning".
        /// </summary>
        public sealed class Profile
        {
            public const float Step = 0.25f;
            private readonly float[] _h;
            private readonly float _x0;

            public Profile(System.Func<double, double> height, float x0, float x1, float sigma)
            {
                _x0 = x0;
                int n = Mathf.CeilToInt((x1 - x0) / Step) + 1;
                int reach = Mathf.CeilToInt(3f * sigma / Step);
                var raw = new double[n + 2 * reach];
                for (int i = 0; i < raw.Length; i++)
                {
                    double h = height(x0 + (i - reach) * Step);
                    raw[i] = double.IsNaN(h) || double.IsInfinity(h) ? 0 : h;
                }
                var w = new double[2 * reach + 1];
                for (int j = -reach; j <= reach; j++)
                {
                    double d = j * Step / sigma;
                    w[j + reach] = System.Math.Exp(-0.5 * d * d);
                }
                _h = new float[n];
                for (int i = 0; i < n; i++)
                {
                    double sum = 0, wsum = 0;
                    for (int j = 0; j < w.Length; j++) { sum += raw[i + j] * w[j]; wsum += w[j]; }
                    _h[i] = (float)(sum / wsum);
                }
            }

            /// <summary>The smoothed height at x, between the samples linearly (the ends held past the range).</summary>
            public float At(float x)
            {
                float f = (x - _x0) / Step;
                if (f <= 0) return _h[0];
                if (f >= _h.Length - 1) return _h[_h.Length - 1];
                int i = (int)f;
                return Mathf.Lerp(_h[i], _h[i + 1], f - i);
            }
        }
    }
}
