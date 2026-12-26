using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// Every key the game answers, in one table (PLAN §12.132; the owner, 2026-12-08, on a card: "Tab, same key both ways").
    /// The Commander, the camera, the cards and the HUD ask it, not the keyboard; the H sheet, the line of hints and the
    /// settings' key list are written from it, so what the game says a key does is what it does. Two modes: commanding (the
    /// battle view, the cards, the squads) and walking a man (the soldier's view, a man taken). A key belongs to one action
    /// in a mode; an action of both modes holds its key in both. A player's own keys are kept in the browser (PlayerPrefs).
    /// </summary>
    public static class Controls
    {
        /// <summary>When a key means its action: in both modes, commanding, or walking a man.</summary>
        public enum Mode { Both, Command, Soldier }

        public enum Act
        {
            // Both modes.
            Take, Menu, Pause, Sheet, Glasses, Advance, Hold, Fallback, Auto, Thinking, Mark, FullScreen,
            // Commanding.
            PanLeft, PanRight, NextView, Follow, FightCamera, NextSquad, PrevSquad, HoldHere, GoHere, LaneUp, LaneDown,
            Call1, Call2, Call3, Call4, Call5, Call6, Unit1, Unit2, Unit3, Unit4, Unit5, Unit6, Unit7,
            // Walking a man.
            Forward, Back, Left, Right, TurnLeft, TurnRight, Sprint, Crouch, Prone, Reload, Grenade, OnMe, Sights, NextLane, Stone,
            // The mouse, said on the sheet but not a key (not rebound).
            Fire, Aim, Look, ScopePower, Drag, Zoom, Select,
        }

        public sealed class Binding
        {
            public Act Act;
            public Mode Mode;
            /// <summary>The H sheet's group, and what the action does there.</summary>
            public string Group, What;
            /// <summary>The keys out of the box; for the mouse, what the sheet says instead.</summary>
            public KeyCode[] Defaults;
            public string Mouse;
            /// <summary>The short name the line of hints uses, or null for an action it does not mention.</summary>
            public string Hint;
            public bool Rebindable => Mouse == null;
        }

        private static Binding B(Act a, Mode m, string group, string what, string hint, params KeyCode[] keys)
            => new Binding { Act = a, Mode = m, Group = group, What = what, Hint = hint, Defaults = keys };
        private static Binding M(Act a, Mode m, string group, string what, string mouse, string hint = null)
            => new Binding { Act = a, Mode = m, Group = group, What = what, Hint = hint, Mouse = mouse, Defaults = Array.Empty<KeyCode>() };

        public const string GroupSoldier = "WALKING A MAN", GroupCamera = "THE CAMERA", GroupSquads = "YOUR SQUADS",
                            GroupCards = "CARDS", GroupPositions = "POSITIONS", GroupMatch = "THE MATCH";

        /// <summary>The table. Its order is the sheet's.</summary>
        public static readonly Binding[] Table =
        {
            B(Act.Take, Mode.Both, GroupSoldier, "TAKE THE SELECTED SQUAD'S LEADER; AGAIN: GIVE HIM BACK", "LET GO", KeyCode.Tab),
            B(Act.Forward, Mode.Soldier, GroupSoldier, "AHEAD", null, KeyCode.W, KeyCode.UpArrow),
            B(Act.Back, Mode.Soldier, GroupSoldier, "BACK", null, KeyCode.S, KeyCode.DownArrow),
            B(Act.Left, Mode.Soldier, GroupSoldier, "TO THE LEFT", null, KeyCode.A),
            B(Act.Right, Mode.Soldier, GroupSoldier, "TO THE RIGHT", null, KeyCode.D),
            B(Act.TurnLeft, Mode.Soldier, GroupSoldier, "TURN LEFT", null, KeyCode.Q, KeyCode.LeftArrow),
            B(Act.TurnRight, Mode.Soldier, GroupSoldier, "TURN RIGHT", null, KeyCode.E, KeyCode.RightArrow),
            B(Act.Sprint, Mode.Soldier, GroupSoldier, "RUN (HELD); IN A SCOPE, HOLD HIS BREATH", "RUN", KeyCode.LeftShift, KeyCode.RightShift),
            B(Act.Crouch, Mode.Soldier, GroupSoldier, "ON A KNEE, AND UP", "KNEE", KeyCode.C),
            B(Act.Prone, Mode.Soldier, GroupSoldier, "FLAT, AND UP", "FLAT", KeyCode.Z),
            M(Act.Look, Mode.Soldier, GroupSoldier, "LOOK (CLICK IF THE POINTER IS FREE)", "MOUSE", "LOOK"),
            M(Act.Fire, Mode.Soldier, GroupSoldier, "FIRE", "LEFT BUTTON", "FIRE"),
            M(Act.Aim, Mode.Soldier, GroupSoldier, "UP TO THE SIGHTS; A SNIPER: THE SCOPE", "RIGHT BUTTON", "AIM"),
            // (F, as the field glasses are commanding: look closer. Tapped, they stay up until F again; held, until let go. A
            // trackpad's two-finger click is hard to hold and move with, and a Mac's browser has lost the right button.)
            B(Act.Sights, Mode.Soldier, GroupSoldier, "UP TO THE SIGHTS BY KEY (TAP TO KEEP THEM UP)", "SIGHTS", KeyCode.F),
            M(Act.ScopePower, Mode.Soldier, GroupSoldier, "THE SCOPE'S POWER; THE CAMERA IN AND OUT", "WHEEL"),
            B(Act.Reload, Mode.Soldier, GroupSoldier, "CHANGE THE MAGAZINE", "RELOAD", KeyCode.R),
            B(Act.Grenade, Mode.Soldier, GroupSoldier, "THROW A GRENADE WHERE THE CROSSHAIR IS", "GRENADE", KeyCode.G),
            // (MatchOptions.Stones, PLAN §12.207. Not in the line of hints, which is long enough: the lesson says it when it is of use.)
            B(Act.Stone, Mode.Soldier, GroupSoldier, "THROW A STONE THERE: THEY LOOK, AND ONE GOES TO SEE", null, KeyCode.T),
            B(Act.OnMe, Mode.Soldier, GroupSoldier, "HIS SQUAD KEEPS WITH HIM, OR NOT", "SQUAD ON YOU", KeyCode.Space),
            B(Act.NextLane, Mode.Soldier, GroupSoldier, "TAKE A MAN OF YOURS IN THE NEXT LANE (OR WALK OVER)", "NEXT LANE", KeyCode.X),

            B(Act.PanLeft, Mode.Command, GroupCamera, "PAN LEFT (OVER A SHOULDER: THE MAN BEFORE)", null, KeyCode.A, KeyCode.LeftArrow),
            B(Act.PanRight, Mode.Command, GroupCamera, "PAN RIGHT (OVER A SHOULDER: THE NEXT MAN)", null, KeyCode.D, KeyCode.RightArrow),
            M(Act.Drag, Mode.Command, GroupCamera, "PAN (OR RIGHT DRAG); THE STRIP: LOOK THERE", "DRAG"),
            M(Act.Zoom, Mode.Command, GroupCamera, "ZOOM TO THE POINTER (ALT AND MOVE: STEER IT)", "WHEEL"),
            B(Act.NextView, Mode.Command, GroupCamera, "THE NEXT VIEW (SHIFT: THE ONE BEFORE)", null, KeyCode.L),
            B(Act.FightCamera, Mode.Command, GroupCamera, "FOLLOW THE FIGHTING (A PAN LETS GO)", null, KeyCode.O),
            B(Act.Glasses, Mode.Command, GroupCamera, "FIELD GLASSES (TAP TO KEEP THEM UP)", null, KeyCode.F),

            M(Act.Select, Mode.Command, GroupSquads, "SELECT ONE (TWICE ON ITS ROW: FOLLOW IT; TWICE ON A MAN: TAKE HIM)", "CLICK"),
            B(Act.NextSquad, Mode.Command, GroupSquads, "THE NEXT SQUAD ALONG THE LINE", null, KeyCode.RightBracket),
            B(Act.PrevSquad, Mode.Command, GroupSquads, "THE SQUAD BEFORE", null, KeyCode.LeftBracket),
            B(Act.Follow, Mode.Command, GroupSquads, "THE CAMERA FOLLOWS THE SELECTED SQUAD", null, KeyCode.Space),
            B(Act.Advance, Mode.Both, GroupSquads, "ADVANCE", null, KeyCode.Alpha1, KeyCode.Keypad1),
            B(Act.Hold, Mode.Both, GroupSquads, "HOLD", null, KeyCode.Alpha2, KeyCode.Keypad2),
            B(Act.Fallback, Mode.Both, GroupSquads, "FALL BACK", null, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Keypad3),
            B(Act.Auto, Mode.Both, GroupSquads, "AUTO: THEIR OWN JUDGEMENT", null, KeyCode.Alpha0, KeyCode.Keypad0),

            B(Act.Unit1, Mode.Command, GroupCards, "YOUR FIRST UNIT", null, KeyCode.Z),
            B(Act.Unit2, Mode.Command, GroupCards, "THE SECOND", null, KeyCode.X),
            B(Act.Unit3, Mode.Command, GroupCards, "THE THIRD", null, KeyCode.C),
            B(Act.Unit4, Mode.Command, GroupCards, "THE FOURTH", null, KeyCode.V),
            B(Act.Unit5, Mode.Command, GroupCards, "THE FIFTH", null, KeyCode.B),
            B(Act.Unit6, Mode.Command, GroupCards, "THE SIXTH", null, KeyCode.N),
            B(Act.Unit7, Mode.Command, GroupCards, "THE SEVENTH", null, KeyCode.K),
            B(Act.Call1, Mode.Command, GroupCards, "YOUR FIRST CALL-IN", null, KeyCode.Q),
            B(Act.Call2, Mode.Command, GroupCards, "THE SECOND", null, KeyCode.W),
            B(Act.Call3, Mode.Command, GroupCards, "THE THIRD", null, KeyCode.E),
            B(Act.Call4, Mode.Command, GroupCards, "THE FOURTH", null, KeyCode.R),
            B(Act.Call5, Mode.Command, GroupCards, "THE FIFTH", null, KeyCode.T),
            B(Act.Call6, Mode.Command, GroupCards, "THE SIXTH", null, KeyCode.Y),
            B(Act.LaneUp, Mode.Command, GroupCards, "IN HAND: THE LANE BEYOND, OR THE TOWER", null, KeyCode.UpArrow),
            B(Act.LaneDown, Mode.Command, GroupCards, "IN HAND: THE NEARER LANE", null, KeyCode.DownArrow),

            B(Act.HoldHere, Mode.Command, GroupPositions, "HOLD THE POSITION UNDER THE POINTER", null, KeyCode.J),
            B(Act.GoHere, Mode.Command, GroupPositions, "GO: OVER THE TOP FROM IT", null, KeyCode.G),

            B(Act.Menu, Mode.Both, GroupMatch, "PUT AWAY · DESELECT · THE MENU", "MENU", KeyCode.Escape),
            B(Act.Pause, Mode.Both, GroupMatch, "PAUSE", null, KeyCode.P),
            B(Act.Sheet, Mode.Both, GroupMatch, "THIS SHEET", "KEYS", KeyCode.H),
            B(Act.Thinking, Mode.Both, GroupMatch, "WHAT THEY ARE THINKING", null, KeyCode.I),
            B(Act.Mark, Mode.Both, GroupMatch, "MARK THE MOMENT (SHIFT: FORGET THE MARKS)", null, KeyCode.M),
            B(Act.FullScreen, Mode.Both, GroupMatch, "FULL SCREEN (ALT AND ENTER TOO)", null, KeyCode.F11),
        };

        /// <summary>The order of the sheet's groups.</summary>
        public static readonly string[] Groups = { GroupSoldier, GroupCamera, GroupSquads, GroupCards, GroupPositions, GroupMatch };

        private static readonly Dictionary<Act, Binding> _byAct = Table.ToDictionary(b => b.Act);
        private static Dictionary<Act, KeyCode[]> _mine;

        public static Binding Of(Act a) => _byAct[a];

        /// <summary>The keys an action answers now: the player's own, else the table's.</summary>
        public static KeyCode[] KeysOf(Act a)
        {
            Load();
            return _mine.TryGetValue(a, out var k) ? k : _byAct[a].Defaults;
        }

        /// <summary>Walking a man (the soldier's view, a man taken), else commanding. A test may say which.</summary>
        public static Mode Now
        {
            get
            {
                if (ModeForTest.HasValue) return ModeForTest.Value;
                var root = GameRoot.Instance;
                return root != null && root.CameraRig != null && root.CameraRig.Soldier.Controlling ? Mode.Soldier : Mode.Command;
            }
        }
        public static Mode? ModeForTest;

        /// <summary>Whether the action's mode is the one the game is in.</summary>
        public static bool Live(Act a) { var m = _byAct[a].Mode; return m == Mode.Both || m == Now; }

        /// <summary>One of its keys went down this frame, and the action is live.</summary>
        public static bool Down(Act a)
        {
            // (Nor the frame a key was given on the sheet: whoever reads after the sheet would take the same press.)
            if (Rebinding.HasValue || _boundFrame == Time.frameCount || !Live(a)) return false;
            if (PressedForTest.Contains(a) || Tapped(a)) return true;
            if (Settling(a)) return false;
            foreach (var k in KeysOf(a)) if (Input.GetKeyDown(k)) return true;
            return false;
        }

        /// <summary>Actions a test presses: down for as long as they are in the set (a test takes them out after a frame).</summary>
        public static readonly HashSet<Act> PressedForTest = new HashSet<Act>();

        /// <summary>One of its keys is down, and the action is live.</summary>
        public static bool Held(Act a)
        {
            if (Rebinding.HasValue || !Live(a)) return false;
            if (HeldByTouch.Contains(a)) return true;
            if (Settling(a)) return false;
            foreach (var k in KeysOf(a)) if (Input.GetKey(k)) return true;
            return false;
        }

        /// <summary>One of its keys came up this frame, and the action is live.</summary>
        public static bool Up(Act a)
        {
            if (!Live(a)) return false;
            foreach (var k in KeysOf(a)) if (Input.GetKeyUp(k)) return true;
            return false;
        }

        // --- the change of mode, and the phone's buttons ---------------------------------------------------------------------

        /// <summary>Seconds after the mode changes in which a key of one mode alone means nothing.</summary>
        public const float SettleSeconds = 0.4f;
        private static Mode _lastMode = Mode.Command;
        private static float _modeAt = -10f;

        /// <summary>
        /// The keys of one mode alone are let alone a moment after the mode changes (the owner, 2026-12-11: "keys change meaning
        /// without warning"): C pressed to kneel as a man is given back is not the third unit bought, nor a call-in's Q a turn.
        /// The actions of both modes (Tab, the orders, Escape) answer at once.
        /// </summary>
        private static bool Settling(Act a)
        {
            var now = Now;
            if (now != _lastMode) { _lastMode = now; _modeAt = Time.unscaledTime; }
            return _byAct[a].Mode != Mode.Both && Time.unscaledTime - _modeAt < SettleSeconds;
        }

        /// <summary>Actions the phone's buttons hold down (SoldierPad): Held answers them as a key held.</summary>
        public static readonly HashSet<Act> HeldByTouch = new HashSet<Act>();
        /// <summary>The phone's stick, x to the right and y ahead, each -1..1 (SoldierPad); zero with no thumb on it.</summary>
        public static Vector2 Stick;
        /// <summary>The phone's FIRE held.</summary>
        public static bool FireByTouch;

        private static readonly Dictionary<Act, int> _taps = new Dictionary<Act, int>();
        private static readonly Dictionary<Act, float> _tappedAt = new Dictionary<Act, float>();

        /// <summary>A button pressed for an action (SoldierPad): Down answers it, to every reader, in the first frame one asks.</summary>
        public static void Tap(Act a) { _taps[a] = -1; _tappedAt[a] = Time.unscaledTime; }

        private static bool Tapped(Act a)
        {
            if (!_taps.TryGetValue(a, out int f)) return false;
            if (f < 0 && Time.unscaledTime - _tappedAt[a] < 1f) { _taps[a] = Time.frameCount; return true; }
            if (f == Time.frameCount) return true;
            _taps.Remove(a);
            return false;
        }

        /// <summary>Shift held (either), for the actions it turns round.</summary>
        public static bool Shift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        /// <summary>What the sheet and the hints call an action's keys: "W  UP", "LEFT BUTTON".</summary>
        public static string Name(Act a)
        {
            var b = _byAct[a];
            if (b.Mouse != null) return b.Mouse;
            var keys = KeysOf(a);
            return keys.Length == 0 ? "—" : string.Join("  ", keys.Select(KeyName).Distinct());
        }

        /// <summary>The first key only, for a short hint ("TAB").</summary>
        public static string Short(Act a)
        {
            var b = _byAct[a];
            if (b.Mouse != null) return b.Mouse;
            var keys = KeysOf(a);
            return keys.Length == 0 ? "—" : KeyName(keys[0]);
        }

        public static string KeyName(KeyCode k) => k switch
        {
            KeyCode.LeftArrow => "LEFT", KeyCode.RightArrow => "RIGHT", KeyCode.UpArrow => "UP", KeyCode.DownArrow => "DOWN",
            KeyCode.LeftShift or KeyCode.RightShift => "SHIFT", KeyCode.LeftControl or KeyCode.RightControl => "CTRL",
            KeyCode.LeftAlt or KeyCode.RightAlt => "ALT", KeyCode.LeftBracket => "[", KeyCode.RightBracket => "]",
            KeyCode.Escape => "ESC", KeyCode.Return => "ENTER", KeyCode.Space => "SPACE", KeyCode.Tab => "TAB",
            KeyCode.BackQuote => "`", KeyCode.Minus => "-", KeyCode.Equals => "=", KeyCode.Semicolon => ";",
            KeyCode.Quote => "'", KeyCode.Comma => ",", KeyCode.Period => ".", KeyCode.Slash => "/", KeyCode.Backslash => "\\",
            >= KeyCode.Alpha0 and <= KeyCode.Alpha9 => ((int)(k - KeyCode.Alpha0)).ToString(),
            >= KeyCode.Keypad0 and <= KeyCode.Keypad9 => "PAD " + (int)(k - KeyCode.Keypad0),
            _ => k.ToString().ToUpperInvariant(),
        };

        // --- the player's own keys -----------------------------------------------------------------------------------------

        private const string PrefsKey = "lov_keys";

        /// <summary>The action waiting for its new key (the sheet's CHANGE), or none.</summary>
        public static Act? Rebinding { get; private set; }
        private static int _boundFrame = -1;
        /// <summary>Said by the sheet when a key it was given was refused: Escape, or a key another action of the mode has.</summary>
        public static string RebindNote { get; private set; } = "";

        /// <summary>Wait for the next key and give it to this action (it takes the place of all its keys).</summary>
        public static void BeginRebind(Act a)
        {
            if (!_byAct[a].Rebindable) return;
            Rebinding = a;
            RebindNote = "";
        }

        public static void CancelRebind() { Rebinding = null; RebindNote = ""; }

        /// <summary>The keys a player may not take for an action of his own: the browser's and the game's fixed ones.</summary>
        public static readonly KeyCode[] Reserved = { KeyCode.Escape, KeyCode.F11, KeyCode.Return, KeyCode.LeftAlt, KeyCode.RightAlt,
                                                      KeyCode.LeftCommand, KeyCode.RightCommand, KeyCode.Mouse0, KeyCode.Mouse1, KeyCode.Mouse2 };

        /// <summary>
        /// Each frame while waiting: the first key pressed is the action's. Escape cancels. A key another action of the same
        /// mode (or of both) answers is refused, and said why. Returns true the frame it was bound.
        /// </summary>
        public static bool PollRebind()
        {
            if (!Rebinding.HasValue || !Input.anyKeyDown) return false;
            var a = Rebinding.Value;
            _boundFrame = Time.frameCount;
            if (Input.GetKeyDown(KeyCode.Escape)) { CancelRebind(); return false; }
            foreach (KeyCode k in Enum.GetValues(typeof(KeyCode)))
            {
                if (k == KeyCode.None || k >= KeyCode.Mouse0 || !Input.GetKeyDown(k)) continue;
                if (Array.IndexOf(Reserved, k) >= 0) { RebindNote = $"{KeyName(k)} IS KEPT FOR THE GAME"; return false; }
                var clash = Clash(a, k);
                if (clash != null) { RebindNote = $"{KeyName(k)} IS {clash.What.Split('(')[0].Trim()}"; return false; }
                Set(a, new[] { k });
                Rebinding = null;
                RebindNote = "";
                return true;
            }
            return false;
        }

        /// <summary>The action of a mode that meets this one's which already answers the key, or null.</summary>
        public static Binding Clash(Act a, KeyCode k)
        {
            var m = _byAct[a].Mode;
            foreach (var b in Table)
            {
                if (b.Act == a || !b.Rebindable && b.Defaults.Length == 0) continue;
                if (!(m == Mode.Both || b.Mode == Mode.Both || b.Mode == m)) continue;
                if (Array.IndexOf(KeysOf(b.Act), k) >= 0) return b;
            }
            return null;
        }

        public static void Set(Act a, KeyCode[] keys)
        {
            Load();
            if (keys.SequenceEqual(_byAct[a].Defaults)) _mine.Remove(a); else _mine[a] = keys;
            Save();
        }

        /// <summary>Every key back to the table's.</summary>
        public static void Reset()
        {
            Load();
            _mine.Clear();
            Save();
        }

        [Serializable] private class Saved { public List<string> acts = new List<string>(); public List<string> keys = new List<string>(); }

        private static void Load()
        {
            if (_mine != null) return;
            _mine = new Dictionary<Act, KeyCode[]>();
            try
            {
                var json = PlayerPrefs.GetString(PrefsKey, "");
                if (string.IsNullOrEmpty(json)) return;
                var s = JsonUtility.FromJson<Saved>(json);
                for (int i = 0; s != null && i < s.acts.Count && i < s.keys.Count; i++)
                {
                    if (!Enum.TryParse<Act>(s.acts[i], out var a) || !_byAct.ContainsKey(a) || !_byAct[a].Rebindable) continue;
                    var ks = s.keys[i].Split(',').Select(t => Enum.TryParse<KeyCode>(t, out var k) ? k : KeyCode.None).Where(k => k != KeyCode.None).ToArray();
                    if (ks.Length > 0) _mine[a] = ks;
                }
            }
            catch { /* storage blocked or corrupt: the table's keys */ }
        }

        private static void Save()
        {
            try
            {
                var s = new Saved();
                foreach (var kv in _mine) { s.acts.Add(kv.Key.ToString()); s.keys.Add(string.Join(",", kv.Value.Select(k => k.ToString()))); }
                PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(s));
                PlayerPrefs.Save();
            }
            catch { /* best effort */ }
        }

        /// <summary>For a test: forget the player's keys in memory (the saved ones are read again on the next ask).</summary>
        public static void Forget() { _mine = null; Rebinding = null; }

        // --- checks ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Keys that two actions answer in one mode (an action of both modes counts in each): the table must have none, and
        /// a rebinding never makes one. "Fallback 3 and Hold 3 in Soldier".
        /// </summary>
        public static List<string> Duplicates()
        {
            var found = new List<string>();
            foreach (var mode in new[] { Mode.Command, Mode.Soldier })
            {
                var seen = new Dictionary<KeyCode, Act>();
                foreach (var b in Table)
                {
                    if (!(b.Mode == Mode.Both || b.Mode == mode)) continue;
                    foreach (var k in KeysOf(b.Act))
                    {
                        if (seen.TryGetValue(k, out var other)) found.Add($"{other} and {b.Act} both {KeyName(k)} in {mode}");
                        else seen[k] = b.Act;
                    }
                }
            }
            return found;
        }

        /// <summary>The line of hints for a mode, from the table: "TAB LET GO · W A S D · SHIFT RUN · ...".</summary>
        public static string HintLine(Mode mode, bool onMe = false)
        {
            if (mode == Mode.Soldier)
            {
                string move = string.Join(" ", new[] { Act.Forward, Act.Left, Act.Back, Act.Right }.Select(Short));
                var parts = new List<string> { "YOU HAVE HIM", move };
                foreach (var a in new[] { Act.Sprint, Act.Crouch, Act.Prone, Act.Look, Act.Aim, Act.Sights, Act.Fire, Act.Reload, Act.Grenade, Act.OnMe, Act.NextLane, Act.Take, Act.Menu })
                {
                    var b = _byAct[a];
                    string text = $"{Short(a)} {b.Hint}";
                    if (a == Act.OnMe && onMe) text += " (ON)";
                    parts.Add(text);
                }
                return string.Join(" · ", parts);
            }
            return $"{Short(Act.Take)}: TAKE THE SELECTED SQUAD'S LEADER";
        }
    }
}
