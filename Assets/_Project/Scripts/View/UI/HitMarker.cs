using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// What the player is told of his own shooting while he walks a man (MatchOptions.Possess; the owner, 2026-12-10: "we
    /// need to work on GTA view ... shooting mechanics, adding tracers, hits etc"): a cross at the crosshair when a round of
    /// his kills (a man is alive or dead, there are no wounds, so a hit is a kill), with KILLED under it and how many he has
    /// killed this match; and, when the enemy fires at him, a red mark at the edge of the picture on the side the fire came
    /// from. It reads the simulation's events as they come, as AudioView does. Commander adds it beside the sights the
    /// first time a man is taken; it draws nothing otherwise.
    /// </summary>
    public sealed class HitMarker : MonoBehaviour
    {
        /// <summary>How long the cross shows (s), how long KILLED shows, and how long a mark for fire at him stays.</summary>
        public const float CrossFor = 0.35f, KilledFor = 1.2f, ShotAtFor = 1.4f;

        private Commander _commander;
        private int _cursor, _lastTick = -1;
        private float _crossAt = -10f, _killedAt = -10f;
        private int _kills;
        // Fire at him: where from (sim x, z) and when, the last few.
        private const int Marks = 6;
        private readonly Vector2[] _from = new Vector2[Marks];
        private readonly float[] _fromAt = { -10f, -10f, -10f, -10f, -10f, -10f };
        private int _next;
        private GUIStyle _label;

        private void Start()
        {
            // (From now: not the kills the man made before he was first taken.)
            var root = GameRoot.Instance;
            if (root != null && root.Driver != null) { _cursor = root.Driver.State.Events.Count; _lastTick = root.Driver.State.Tick; }
        }

        private void Update()
        {
            var root = GameRoot.Instance;
            if (_commander == null) _commander = GetComponent<Commander>();
            if (root == null || root.Driver == null || _commander == null) return;
            var st = root.Driver.State;
            var ev = st.Events;
            // (A new match, or time put back: start again from its events as they are now.)
            if (st.Tick < _lastTick || _cursor > ev.Count) { _cursor = ev.Count; _kills = 0; }
            _lastTick = st.Tick;
            int held = _commander.Held;
            for (int i = _cursor; i < ev.Count; i++)
            {
                var e = ev[i];
                if (held < 0) continue;
                // His round, and the kill the simulation writes straight after it (or after a round of his that went on
                // into somebody else: a stray).
                if ((e.Kind == EventKind.Fire || e.Kind == EventKind.Stray) && e.Id == held && e.Target.HasValue
                    && i + 1 < ev.Count && ev[i + 1].Kind == EventKind.Kill && ev[i + 1].Id == e.Target.Value && ev[i + 1].Tick == e.Tick)
                {
                    _crossAt = _killedAt = Time.unscaledTime;
                    _kills++;
                }
                // Fire at him that left him alive.
                else if (e.Kind == EventKind.Fire && e.Target.HasValue && e.Target.Value == held && e.Id >= 0 && e.Id < st.Men.Count)
                {
                    var by = st.Men[e.Id];
                    _from[_next] = new Vector2((float)by.X, (float)by.Z);
                    _fromAt[_next] = Time.unscaledTime;
                    _next = (_next + 1) % Marks;
                }
            }
            _cursor = ev.Count;
        }

        private void OnGUI()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Driver == null || root.CameraRig == null || _commander == null) return;
            var eye = root.CameraRig.Soldier;
            int held = _commander.Held;
            var st = root.Driver.State;
            if (!eye.On || !eye.Controlling || held < 0 || held >= st.Men.Count || !st.Men[held].Alive) return;
            float u = Screen.height / 1080f, now = Time.unscaledTime;
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;

            // The cross: four short strokes on the diagonals, clear of the crosshair's middle.
            float ca = now - _crossAt;
            if (ca < CrossFor)
            {
                float f = 1f - ca / CrossFor;
                GUI.color = new Color(1f, 0.95f, 0.9f, 0.95f * f);
                for (int k = 0; k < 4; k++)
                    Stroke(cx, cy, 45f + 90f * k, 9f * u, 20f * u, 2.6f * u);
            }
            float ka = now - _killedAt;
            if (ka < KilledFor)
            {
                if (_label == null) _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                _label.fontSize = Mathf.RoundToInt(17f * u);
                float f = Mathf.Clamp01((KilledFor - ka) / 0.4f);
                GUI.color = new Color(0f, 0f, 0f, 0.6f * f);
                var r = new Rect(cx - 120f * u, cy + 30f * u, 240f * u, 26f * u);
                GUI.Label(new Rect(r.x + 1.5f * u, r.y + 1.5f * u, r.width, r.height), Killed(), _label);
                GUI.color = new Color(0.95f, 0.32f, 0.26f, f);
                GUI.Label(r, Killed(), _label);
            }

            // Fire at him: a red bar at the edge of a circle round the middle, on the side it came from, as the camera faces.
            var cam = root.CameraRig.Camera;
            if (cam != null)
            {
                var me = st.Men[held];
                var fwd = cam.transform.forward;
                float facing = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                float radius = Screen.height * 0.3f;
                for (int k = 0; k < Marks; k++)
                {
                    float a = now - _fromAt[k];
                    if (a >= ShotAtFor) continue;
                    // (Sim z runs the other way to the world's: Coords.)
                    var to = Coords.World(_from[k].x, _from[k].y, 0f) - Coords.World(me.X, me.Z, 0f);
                    float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - facing;
                    float f = 1f - a / ShotAtFor;
                    GUI.color = new Color(0.9f, 0.08f, 0.05f, 0.75f * f);
                    // Screen up is ahead: a bar across the radius at that bearing, clockwise from the top.
                    var pivot = new Vector2(cx, cy);
                    var keep = GUI.matrix;
                    GUIUtility.RotateAroundPivot(bearing, pivot);
                    GUI.DrawTexture(new Rect(cx - 34f * u, cy - radius - 5f * u, 68f * u, 7f * u), Texture2D.whiteTexture);
                    GUI.matrix = keep;
                }
            }
            GUI.color = Color.white;
        }

        private string Killed() => _kills > 1 ? $"KILLED  ×{_kills}" : "KILLED";

        /// <summary>A stroke out from the middle at an angle (degrees, clockwise from up), from <paramref name="from"/> to <paramref name="to"/> pixels.</summary>
        private static void Stroke(float cx, float cy, float angle, float from, float to, float width)
        {
            var keep = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, new Vector2(cx, cy));
            GUI.DrawTexture(new Rect(cx - width * 0.5f, cy - to, width, to - from), Texture2D.whiteTexture);
            GUI.matrix = keep;
        }
    }
}
