using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// What the player sees of his rifle while he walks a man (MatchOptions.Possess, stage 2, PLAN §12.108): a crosshair from
    /// the hip; down the iron sights, the rear aperture blurred at his eye and the front sight's post between its ears; in a
    /// sniper's scope, the glass in its tube with a duplex reticle, the power it is at and his breath; and under it what he
    /// has: the rounds in his magazine (or that he is changing it) and his grenades. Commander adds it to itself the first
    /// time a man is taken; it draws nothing otherwise.
    ///
    /// The owner, 2026-12-09: "sights need zoom for snipers and overhaul they look like minecraft". The sights were
    /// rectangles of flat black; now every shape is drawn into a texture at the screen's own size from its distance to the
    /// shape's edge, so edges are smooth at any resolution, and the metal is shaded (lit along its edges and from the left,
    /// as a parkerized sight is under the sky). The scope's shadow moves a little with the rifle's sway and climb, as a
    /// scope's does when the eye is not quite behind it.
    /// </summary>
    public sealed class SightsOverlay : MonoBehaviour
    {
        private Texture2D _aperture, _front, _mask, _reticle, _dot;
        private int _frontFor, _scopeFor;
        private Commander _commander;

        // (It only draws: once a frame, and not for every movement of the mouse and once more for a layout it has not.)
        private void Awake() => useGUILayout = false;

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var root = GameRoot.Instance;
            if (_commander == null) _commander = GetComponent<Commander>();
            if (root == null || root.Driver == null || root.CameraRig == null || _commander == null) return;
            var eye = root.CameraRig.Soldier;
            int held = _commander.Held;
            if (!eye.On || !eye.Controlling || held < 0 || held >= root.Driver.State.Men.Count) return;
            var st = root.Driver.State;
            var me = st.Men[held];
            if (!me.Alive) return;

            // (The words have a unit of their own, larger on a phone: OverlayType.)
            float u = Screen.height / 1080f, words = OverlayType.Unit;
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            bool onMan = _commander.AimedAt >= 0;
            var ink = onMan ? new Color(0.95f, 0.3f, 0.25f, 0.95f) : new Color(1f, 1f, 1f, 0.85f);
            var corner = OverlayType.Corner;

            if (eye.Aim >= Sight.Scope)
            {
                float a = Mathf.InverseLerp(0.45f, 1f, eye.AdsWeight);
                float r = Screen.height * 0.47f;
                int n = Mathf.Min(2048, Mathf.CeilToInt(r * 2f) + 4);
                if (_mask == null || _scopeFor != n) BuildScope(n);
                // The tube's shadow: a little off the middle when the rifle sways or climbs, and closing in as it comes up.
                float px = Screen.height / Mathf.Max(1f, eye.CurrentLens);
                var shift = new Vector2(eye.Shake.x, -eye.Shake.y) * px * 0.08f;
                if (shift.magnitude > r * 0.06f) shift = shift.normalized * r * 0.06f;
                float rr = r * Mathf.Lerp(0.55f, 1f, a);
                float sx = cx + shift.x, sy = cy + shift.y, half = rr * n / (n - 4f);
                GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.6f, 1f, a));
                GUI.DrawTexture(new Rect(sx - half, sy - half, half * 2f, half * 2f), _mask);
                GUI.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.6f, 1f, a));
                Fill(sx, sy, half);
                // The reticle is the tube's: at the middle of the picture, where the round goes.
                if (a > 0.3f)
                {
                    float hr = r * n / (n - 4f);
                    GUI.color = new Color(1f, 1f, 1f, a);
                    GUI.DrawTexture(new Rect(cx - hr, cy - hr, hr * 2f, hr * 2f), _reticle);
                    if (onMan)
                    {
                        if (_dot == null) _dot = Disc(64);
                        GUI.color = new Color(0.95f, 0.22f, 0.15f, 0.9f * a);
                        float d = 3.2f * u;
                        GUI.DrawTexture(new Rect(cx - d, cy - d, d * 2f, d * 2f), _dot);
                    }
                }
                // The power, and his breath, in the black to the right of the glass; on a touch screen to its left, for his
                // rounds are at the right there, over the pad's buttons. (A pinch and the stick are its wheel and its shift.)
                bool finger = root.CameraRig.Finger;
                GUI.color = new Color(0.85f, 0.85f, 0.8f, 0.9f);
                float lx = finger ? Mathf.Max(20f * words, cx - r - 36f * u - 150f * words) : Mathf.Min(cx + r + 36f * u, Screen.width - 260f * words);
                OverlayType.Say(lx, cy - 40f * words, $"{eye.ScopePower:0}×", words, 30);
                OverlayType.Say(lx, cy + 2f * words, finger ? "PINCH: POWER" : "WHEEL: POWER", words, 15);
                OverlayType.Say(lx, cy + 26f * words, eye.Winded ? "BREATHE" : eye.HoldingBreath ? "HOLDING BREATH" : finger ? "STICK TO ITS RIM: HOLD BREATH" : "SHIFT: HOLD BREATH", words, 15);
                float bw = 150f * words, bh = Mathf.Max(2f, 4f * words);
                GUI.color = new Color(1f, 1f, 1f, 0.18f);
                GUI.DrawTexture(new Rect(lx, cy + 54f * words, bw, bh), Texture2D.whiteTexture);
                GUI.color = eye.Winded ? new Color(0.9f, 0.35f, 0.25f, 0.9f) : new Color(0.85f, 0.85f, 0.8f, 0.9f);
                GUI.DrawTexture(new Rect(lx, cy + 54f * words, bw * eye.Breath, bh), Texture2D.whiteTexture);
            }
            else if (eye.Aim == Sight.Sights && eye.AdsWeight > 0.5f)
            {
                // Down the iron sights: his eye focused on the front sight, so the rear aperture is a soft blur round a
                // clear circle, and the front sight is sharp, its post's tip where the round goes.
                float a = Mathf.InverseLerp(0.5f, 1f, eye.AdsWeight);
                float r = Screen.height * 0.36f * Mathf.Lerp(1.4f, 1f, a);
                if (_aperture == null) _aperture = Aperture(512);
                // (Opaque at the full raise: the game draws in linear colour, where a black at 96 per cent still shows a
                // quarter of the picture through it; the browser check of 2026-12-09.)
                GUI.color = new Color(1f, 1f, 1f, a);
                float half = r * 1.6f;
                GUI.DrawTexture(new Rect(cx - half, cy - half, half * 2f, half * 2f), _aperture);
                // (GUI.color is linear here: 0.035 came out a mid grey beside the texture's own near black.)
                GUI.color = new Color(0.003f, 0.0028f, 0.0025f, a);
                Fill(cx, cy, half);
                int key = Screen.height;
                if (_front == null || _frontFor != key) BuildFront(u, key);
                // (It comes up from below as the rifle does.)
                float rise = (1f - a) * 120f * u;
                // His round's flash, round the muzzle under the front sight and behind it, so the post stands black in it
                // (frozen at the shot on Broken Arrow, 2026-12-11: down the sights a round showed nothing at all; the
                // flash the view draws at his muzzle is under this picture of the rifle). A few frames, fading.
                float flash = Time.time - _firedAt; // (Game time: held still by a pause, as the shot is.)
                if (flash < FlashShown)
                {
                    if (_glow == null) _glow = Glow(64);
                    float k = 1f - flash / FlashShown, fr = (90f + 40f * (1f - k)) * u;
                    GUI.color = new Color(1f, 0.78f, 0.42f, 0.9f * k * a);
                    GUI.DrawTexture(new Rect(cx - fr, cy + 120f * u + rise - fr, fr * 2f, fr * 2f), _glow);
                    GUI.color = new Color(1f, 0.95f, 0.8f, 0.8f * k * a);
                    fr *= 0.45f;
                    GUI.DrawTexture(new Rect(cx - fr, cy + 120f * u + rise - fr, fr * 2f, fr * 2f), _glow);
                }
                GUI.color = new Color(1f, 1f, 1f, a);
                GUI.DrawTexture(new Rect(cx - FrontHalf * u, cy - FrontTop * u + rise, _front.width, _front.height), _front);
                if (onMan)
                {
                    if (_dot == null) _dot = Disc(64);
                    GUI.color = new Color(0.95f, 0.22f, 0.15f, 0.85f * a);
                    float d = 2.6f * u;
                    GUI.DrawTexture(new Rect(cx - d, cy - d - 1.5f * u + rise, d * 2f, d * 2f), _dot);
                }
            }
            else
            {
                // A cross with a gap in the middle: wide from the hip, close down the sights.
                float gap = (eye.Aim == Sight.Sights ? 5f : 14f) * u, len = (eye.Aim == Sight.Sights ? 8f : 12f) * u, w = Mathf.Max(1f, 2f * u);
                GUI.color = new Color(0f, 0f, 0f, 0.5f);
                Cross(cx + 1, cy + 1, gap, len, w);
                GUI.color = ink;
                Cross(cx, cy, gap, len, w);
                GUI.DrawTexture(new Rect(cx - w * 0.5f, cy - w * 0.5f, w, w), Texture2D.whiteTexture);
            }

            // Why a round that was on a man did not drop him, and that one did (the coordinator, after Broken Arrow, 2026-12-11:
            // ten rounds dead on a man in a trench, one in twenty-five a hit, and nothing on the screen to say so). The man
            // under the crosshair in cover: COVER beside it, amber. A round of his that killed: a short white X on it.
            Hits(st, held);
            // And a man the round cannot be for at all, whatever the crosshair says (Possess.Aimed's own tests, in its order):
            // beyond his rifle's reach, behind the bank, behind smoke. Grey: the round goes where the crosshair is, at nobody
            // (Broken Arrow, 2026-12-11: rounds dead on a man 51 m off logged at nobody).
            string why = Why(st, me, _commander.AimedAt);
            if (why != null)
            {
                GUI.color = why == "COVER" ? new Color(1f, 0.72f, 0.25f, 0.95f) : why == Knife || why == Unaware ? new Color(0.8f, 0.88f, 0.66f, 0.95f)
                          : new Color(0.78f, 0.78f, 0.75f, 0.95f);
                OverlayType.Say(cx + 26f * u, cy + 10f * u, why, words, 15);
            }
            // The opening holds fire until one side finds the other (Phase.Opening), and his trigger with it: said under the
            // crosshair all through it, so a pull that does nothing is not taken for a broken trigger; brighter for a moment
            // after he pulls (Commander.HoldFireAt). PLAN §12.193.
            // (Hearing: with an enemy in sight the first round is his to fire, PLAN §12.200.)
            if (st.Phase == Phase.Opening && Hearing.MayOpen(st, me))
            {
                GUI.color = new Color(0.8f, 0.88f, 0.66f, 0.9f);
                OverlayType.Say(cx, cy + 40f * words, "YOUR ROUND BEGINS IT", words, 15, true);
            }
            else if (st.Phase == Phase.Opening)
            {
                bool pulled = Time.unscaledTime - _commander.HoldFireAt < HoldFireShown;
                GUI.color = pulled ? new Color(1f, 0.85f, 0.45f, 0.95f) : new Color(0.85f, 0.85f, 0.82f, 0.75f);
                OverlayType.Say(cx, cy + 40f * words, "HOLD FIRE UNTIL CONTACT", words, pulled ? 19 : 15, true);
            }
            // (No mark for a hit: the owner, 2026-12-25, "Remove hit markers when i hit enemies, i just meant hitboxes and hits
            // werent being registered before". ShowHitMark brings the X back for a test. PLAN §12.183.)
            float since = Time.unscaledTime - _hitAt;
            if (ShowHitMark && since < HitShown)
            {
                float k = 1f - since / HitShown, g = 7f * u, l = 9f * u + 4f * u * (1f - k), w = Mathf.Max(1.5f, 2.5f * u);
                GUI.color = new Color(1f, 1f, 1f, 0.95f * k);
                var keep = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
                Cross(cx, cy, g, l, w);
                GUI.matrix = keep;
            }

            // What he has. (Written again when it changes, and not every frame.)
            int rounds = !st.Ammo ? -2 : me.Reloading > 0 ? -1 : me.Rounds, grenades = st.Frag || st.FragCard ? me.Grenades : -1;
            if (_has == null || _hasOf != held || _hasRounds != rounds || _hasGrenades != grenades)
            {
                _hasOf = held; _hasRounds = rounds; _hasGrenades = grenades;
                _has = (rounds == -2 ? "" : rounds == -1 ? "RELOADING" : $"{rounds} / {Ammo.Of(st, me).Magazine}") + (grenades < 0 ? "" : $"   GRENADES {grenades}");
            }
            if (_has.Length == 0) return;
            OverlayType.Under(corner.y - 4f * words, corner.y + 32f * words);
            GUI.color = OverlayType.Ink;
            OverlayType.Say(corner.x, corner.y, _has, words, 22);
        }

        private string _has;
        private int _hasOf, _hasRounds, _hasGrenades;

        /// <summary>Why a round at the man under the crosshair will not find him, or COVER if it can but his cover takes most of
        /// it; null when nothing stands in the way, or nobody is under it.</summary>
        private static string Why(SimState st, Man a, int on)
        {
            // (Hearing, PLAN §12.200: one within arm's reach who does not know he is there, under the crosshair or not, he can
            // strike down without a sound; one further off who is looking the other way he hits more readily, cover or no cover.)
            if (st.Hearing && st.Fieldcraft && Fieldcraft.InReach(st, a) is Man close && Hearing.Unawares(st, a, close)) return Knife;
            if (on < 0 || on >= st.Men.Count) return null;
            var b = st.Men[on];
            if (!b.Alive || b.Side == a.Side) return null;
            double reach = Arms.Of(st, a).Range * (a.Sights >= Sight.Scope ? Tune.AimReachScope : Tune.AimReach);
            if (Combat.Dist(a, b) > reach) return "OUT OF RANGE";
            if (st.Gunnery && !Gunnery.Sightline(st, a, b)) return "NO LINE";
            if (Combat.SmokeBlocks(st, a.X, a.Z, b.X, b.Z)) return "SMOKE";
            if (Hearing.Unawares(st, a, b)) return Unaware;
            return Combat.CoverOf(st, b) != null ? "COVER" : null;
        }

        private const string Knife = "FIRE: STRIKE HIM DOWN, SILENT", Unaware = "UNAWARE";
        private const float HitShown = 0.3f, FlashShown = 0.07f, HoldFireShown = 1.5f;
        /// <summary>The white X on the crosshair for a round of his that killed: off (PLAN §12.183).</summary>
        public static bool ShowHitMark;
        private float _firedAt = -10f;
        private Texture2D _glow;

        /// <summary>A soft round glow, white, its alpha falling off from the middle as a square of the distance.</summary>
        private static Texture2D Glow(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Clamp01(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)((1f - d) * (1f - d) * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
        private float _hitAt = -10f;
        private int _seen, _seenFor = -1;

        /// <summary>The simulation's events since the last look: a round of the walked man's followed by the death of the man it
        /// was fired at (a hit is a death: there are no wounds) is a hit.</summary>
        private void Hits(SimState st, int held)
        {
            var ev = st.Events;
            // (From when he was taken: the list holds the match's past, and his own fire before it is not the player's.)
            if (held != _seenFor) { _seenFor = held; _seen = ev.Count; }
            if (_seen > ev.Count) _seen = 0;
            for (int i = _seen; i < ev.Count; i++)
            {
                var e = ev[i];
                if (e.Kind == EventKind.Fire && e.Id == held) _firedAt = Time.time;
                if (e.Kind == EventKind.Fire && e.Id == held && e.Target.HasValue && i + 1 < ev.Count
                    && ev[i + 1].Kind == EventKind.Kill && ev[i + 1].Id == e.Target.Value) _hitAt = Time.unscaledTime;
            }
            _seen = ev.Count;
        }

        /// <summary>Black over the whole screen outside a square of half-width <paramref name="half"/> round a point.</summary>
        private static void Fill(float x, float y, float half)
        {
            float w = Screen.width, h = Screen.height;
            GUI.DrawTexture(new Rect(0, 0, x - half + 1, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + half - 1, 0, w - (x + half) + 1, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - half, 0, half * 2f, y - half + 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - half, y + half - 1, half * 2f, h - (y + half) + 1), Texture2D.whiteTexture);
        }

        private void Cross(float cx, float cy, float gap, float len, float w)
        {
            GUI.DrawTexture(new Rect(cx - gap - len, cy - w * 0.5f, len, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + gap, cy - w * 0.5f, len, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - w * 0.5f, cy - gap - len, w, len), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - w * 0.5f, cy + gap, w, len), Texture2D.whiteTexture);
        }

        // ---- The front sight -------------------------------------------------------------------------------------------
        // An M16's, in units of a 1080-line screen with the post's tip at the origin and y down: the post, tapering a little
        // as it goes down; its two ears, walls that widen to the bottom and meet in a round under the post; and the base they
        // stand on, widening to the bottom of the picture. Each shape's signed distance (negative inside) gives the edge's
        // smoothness and the metal's shading.
        private const float FrontHalf = 140f, FrontTop = 24f;

        private static float FrontDistance(float x, float y)
        {
            float ax = Mathf.Abs(x);
            float post = Mathf.Max(ax - (2.9f + 0.018f * Mathf.Max(0f, y)), Mathf.Max(-y, y - 150f));
            float outer = 49f + 0.07f * (y + 16f);
            float walls = Mathf.Max(Mathf.Max(ax - outer, 40f - ax), Mathf.Max(-(y + 16f), y - 96f));
            // (The ears' tops a little rounded off on the outside.)
            float len = Mathf.Sqrt(x * x + (y - 96f) * (y - 96f));
            float round = Mathf.Max(Mathf.Abs(len - 47f) - 7.5f, 96f - y);
            return Mathf.Min(Mathf.Min(post, walls), Mathf.Min(round, BaseDistance(x, y)));
        }

        /// <summary>The front sight's base under the ears: a narrow tower, a ridge down its middle, down to the barrel.</summary>
        private static float BaseDistance(float x, float y)
        {
            return Mathf.Max(Mathf.Abs(x) - Mathf.Min(46f, 18f + 0.2f * Mathf.Max(0f, y - 130f)), 130f - y);
        }

        /// <summary>The handguard at the bottom of the picture, too near his eye to be sharp.</summary>
        private static float GuardDistance(float x, float y)
        {
            return Mathf.Max(Mathf.Abs(x) - (70f + 0.45f * Mathf.Max(0f, y - 330f)), 330f - y);
        }

        private void BuildFront(float u, int key)
        {
            if (_front != null) Destroy(_front);
            int w = Mathf.CeilToInt(FrontHalf * 2f * u), h = Mathf.CeilToInt(Screen.height * 0.5f + FrontTop * u + 4f);
            _front = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int j = 0; j < h; j++)
            {
                // (GUI draws a texture's first row at the bottom: row j is FrontTop below the top of the picture, counted up.)
                float y = (h - 1 - j + 0.5f) / u - FrontTop;
                for (int i = 0; i < w; i++)
                {
                    float x = (i + 0.5f) / u - FrontHalf;
                    float d = FrontDistance(x, y) * u;
                    float cover = Mathf.Clamp01(0.5f - d / 1.1f);
                    // (The handguard: soft-edged, a little grey with the blur, under the sight's base.)
                    float gd = GuardDistance(x, y);
                    float guard = Mathf.Clamp01(0.5f - gd / 26f) * Mathf.Clamp01((y - 300f) / 60f);
                    if (cover <= 0f && guard <= 0f) continue;
                    // Parkerized steel: near black, lit along its edges (rounded metal catches the sky) and more on the left;
                    // the base's two faces, the left one to the sky.
                    float inside = Mathf.Max(0f, -d / u);
                    float lit = 1f + 0.9f * Mathf.Exp(-inside / 1.6f) + 0.18f * Mathf.Clamp(-x / 60f, -1f, 1f) - 0.25f * Mathf.Clamp01((y - 160f) / 300f);
                    if (BaseDistance(x, y) < 0f && y > 140f) lit *= x < -1f ? 1.45f : x > 1f ? 0.8f : 1.9f;
                    float v = 0.055f * lit;
                    if (guard > cover) { v = Mathf.Lerp(0.09f, 0.06f, Mathf.Clamp01((y - 330f) / 200f)); cover = guard * 0.97f; }
                    px[j * w + i] = new Color32((byte)(v * 255), (byte)(v * 0.98f * 255), (byte)(v * 0.93f * 255), (byte)(cover * 255));
                }
            }
            _front.SetPixels32(px);
            _front.Apply();
            _frontFor = key;
        }

        // ---- The scope ------------------------------------------------------------------------------------------------
        // The glass (_mask): clear at the middle with the faint tint of a coated lens, darkening towards the tube's edge,
        // a thin grey ring where the light catches the tube, black outside. The reticle (_reticle): a duplex, as on the
        // war's Redfield and Leupold scopes, thick posts from the edge to a third of the way in and fine lines across the
        // middle, with a short tick on each fine line for ranging a man.
        private void BuildScope(int n)
        {
            if (_mask != null) Destroy(_mask);
            if (_reticle != null) Destroy(_reticle);
            float c = (n - 1) * 0.5f, R = n * 0.5f - 2f;
            var m = new Color32[n * n];
            int h = n / 2 + 1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < h; x++)
                {
                    float dx = x - c, dy = y - c, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float t = d / R;
                    Color32 col;
                    if (d >= R + 1f) col = new Color32(0, 0, 0, 255);
                    else
                    {
                        float edge = Mathf.Clamp01(d - R + 0.5f);
                        float vig = 0.015f + 0.07f * Mathf.SmoothStep(0.6f, 0.92f, t) + 0.9f * Mathf.Pow(Mathf.SmoothStep(0.9f, 1f, t), 1.5f);
                        float a = Mathf.Lerp(vig, 1f, edge);
                        float ring = Mathf.Exp(-Mathf.Pow((d - (R - 3.5f)) / 1.4f, 2f)) * (1f - edge);
                        float g = Mathf.Lerp(0.06f, 0.32f, ring);
                        col = new Color32((byte)(g * 0.9f * 255), (byte)(g * 255), (byte)(g * 0.85f * 255), (byte)(Mathf.Max(a, ring * 0.6f) * 255));
                    }
                    int mx = n - 1 - x, my = n - 1 - y;
                    m[y * n + x] = col; m[y * n + mx] = col; m[my * n + x] = col; m[my * n + mx] = col;
                }
            _mask = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            _mask.SetPixels32(m);
            _mask.Apply();

            var r = new Color32[n * n];
            float thin = Mathf.Max(0.55f, R * 0.0011f), thick = Mathf.Max(2.4f, R * 0.0085f), from = R * 0.3f;
            int band = Mathf.CeilToInt(thick + 2f);
            int ic = Mathf.RoundToInt(c);
            for (int y = 0; y < n; y++)
                for (int x = ic - band; x <= ic + band; x++) Line(r, n, c, R, x, y, thin, thick, from, true);
            for (int y = ic - band; y <= ic + band; y++)
                for (int x = 0; x < n; x++) Line(r, n, c, R, x, y, thin, thick, from, false);
            // The ranging ticks: across each fine line, a sixth of the way out.
            float tick = R * 0.16f, tl = R * 0.018f;
            for (int k = -1; k <= 1; k += 2)
                for (int y = Mathf.FloorToInt(c - tl - 2); y <= c + tl + 2; y++)
                    for (int x = Mathf.FloorToInt(c + k * tick - 3); x <= c + k * tick + 3; x++)
                    {
                        Tick(r, n, x, y, Mathf.Abs(x - (c + k * tick)), Mathf.Abs(y - c), thin, tl);
                        Tick(r, n, y, x, Mathf.Abs(x - (c + k * tick)), Mathf.Abs(y - c), thin, tl);
                    }
            _reticle = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            _reticle.SetPixels32(r);
            _reticle.Apply();
            _scopeFor = n;
        }

        private static void Line(Color32[] px, int n, float c, float R, int x, int y, float thin, float thick, float from, bool vertical)
        {
            if (x < 0 || y < 0 || x >= n || y >= n) return;
            float across = vertical ? Mathf.Abs(x - c) : Mathf.Abs(y - c), along = vertical ? Mathf.Abs(y - c) : Mathf.Abs(x - c);
            if (along > R) return;
            float half = along > from ? thick : thin;
            // (The thick post steps up to its width over a few pixels, as an etched post's end does.)
            if (along > from && along < from + 3f) half = Mathf.Lerp(thin, thick, (along - from) / 3f);
            float cover = Mathf.Clamp01(half + 0.5f - across);
            Put(px, n, x, y, cover);
        }

        private static void Tick(Color32[] px, int n, int x, int y, float across, float along, float thin, float len)
        {
            if (x < 0 || y < 0 || x >= n || y >= n || along > len) return;
            Put(px, n, x, y, Mathf.Clamp01(thin + 0.5f - across));
        }

        private static void Put(Color32[] px, int n, int x, int y, float cover)
        {
            byte a = (byte)(cover * 240);
            if (a > px[y * n + x].a) px[y * n + x] = new Color32(6, 6, 5, a);
        }

        // ---- Small textures --------------------------------------------------------------------------------------------
        /// <summary>The rear sight's aperture, out of focus: clear inside, a dark blur outward, near black at its edge.</summary>
        private static Texture2D Aperture(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    // (A blur's falloff: an error function's shape, from a smoothstep of a smoothstep.)
                    float s = Mathf.SmoothStep(0f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.44f) / 0.42f)));
                    float g = Mathf.Lerp(0.12f, 0.035f, s);
                    px[y * n + x] = new Color32((byte)(g * 255), (byte)(g * 0.95f * 255), (byte)(g * 0.85f * 255), (byte)(Mathf.Pow(s, 0.4f) * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        /// <summary>A white disc with a smooth edge.</summary>
        private static Texture2D Disc(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(c - 1f - d) * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        private void OnDestroy()
        {
            if (_aperture != null) Destroy(_aperture);
            if (_front != null) Destroy(_front);
            if (_mask != null) Destroy(_mask);
            if (_reticle != null) Destroy(_reticle);
            if (_dot != null) Destroy(_dot);
        }


        /// <summary>
        /// The immediate GUI started once, unseen, while the page still covers the game (PLAN §12.138). Its first use builds
        /// its skin, its font and its two shaders, and that had been the first frame a man was taken: 53 ms in the browser
        /// where a frame is 8, a jolt as the camera began to come down to his shoulder. Two frames of a crosshair and a label
        /// drawn fully transparent, and the component is gone.
        /// </summary>
        public static void Warm(GameObject host) => host.AddComponent<GuiWarm>();

        private sealed class GuiWarm : MonoBehaviour
        {
            private int _frames;
            private GUIStyle _style;

            private void OnGUI()
            {
                _style ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 22 };
                GUI.color = new Color(1f, 1f, 1f, 0f);
                GUI.DrawTexture(new Rect(0, 0, 4, 4), Texture2D.whiteTexture);
                GUI.Label(new Rect(0, 0, 200, 40), "30 / 30 x6", _style);
                if (Event.current.type == EventType.Repaint && ++_frames >= 2) Destroy(this);
            }
        }
    }
}
