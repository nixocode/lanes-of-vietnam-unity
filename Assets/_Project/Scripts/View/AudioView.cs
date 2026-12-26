using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.Networking;

namespace LanesOfVietnam.View
{
    /// <summary>Where sound goes: the browser's Web Audio engine (LovAudio.jslib), or a recorder.</summary>
    public interface ISoundOut
    {
        void Load(string name, string url);
        bool Loaded(string name);
        /// <summary>A sound at a place; <paramref name="delay"/> seconds from now, for the rounds of a burst (kept by the engine's own clock, not the frame's).</summary>
        bool Play(string name, float x, float z, float gain, float rate, float occluded, bool immediate, float delay = 0f);
        /// <summary>Stop every sound of this name, <paramref name="delay"/> seconds from now, fading over <paramref name="fade"/>.</summary>
        void Stop(string name, float delay, float fade);
        void Listener(float x, float z);
        void Volume(float master, float effects, float ambience);
        /// <summary>A bed under everything, looped, at this level (one a name: the jungle's, and a river's where there is one).</summary>
        void Ambience(string name, float level);
        /// <summary>The music: the piece at this address, at this level (0 stops it). One piece at a time.</summary>
        void Music(string url, float level);
    }

    /// <summary>The Web Audio engine, in a browser build.</summary>
    public sealed class WebSoundOut : ISoundOut
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int LovAudio_Init(int seed);
        [DllImport("__Internal")] private static extern void LovAudio_Load(string name, string url);
        [DllImport("__Internal")] private static extern int LovAudio_Loaded(string name);
        [DllImport("__Internal")] private static extern int LovAudio_Play(string name, float x, float z, float gain, float rate, float occluded, int immediate, float delay);
        [DllImport("__Internal")] private static extern void LovAudio_Stop(string name, float delay, float fade);
        [DllImport("__Internal")] private static extern void LovAudio_Listener(float x, float z);
        [DllImport("__Internal")] private static extern void LovAudio_Volume(float master, float effects, float ambience);
        [DllImport("__Internal")] private static extern void LovAudio_Ambience(string name, float level);
        [DllImport("__Internal")] private static extern void LovAudio_Music(string url, float level);
        public WebSoundOut() => LovAudio_Init(20260929);
        public void Load(string name, string url) => LovAudio_Load(name, url);
        public bool Loaded(string name) => LovAudio_Loaded(name) != 0;
        public bool Play(string name, float x, float z, float gain, float rate, float occluded, bool immediate, float delay = 0f)
            => LovAudio_Play(name, x, z, gain, rate, occluded, immediate ? 1 : 0, delay) != 0;
        public void Stop(string name, float delay, float fade) => LovAudio_Stop(name, delay, fade);
        public void Listener(float x, float z) => LovAudio_Listener(x, z);
        public void Volume(float master, float effects, float ambience) => LovAudio_Volume(master, effects, ambience);
        public void Ambience(string name, float level) => LovAudio_Ambience(name, level);
        public void Music(string url, float level) => LovAudio_Music(url, level);
#else
        public void Load(string name, string url) { }
        public bool Loaded(string name) => false;
        public bool Play(string name, float x, float z, float gain, float rate, float occluded, bool immediate, float delay = 0f) => false;
        public void Stop(string name, float delay, float fade) { }
        public void Listener(float x, float z) { }
        public void Volume(float master, float effects, float ambience) { }
        public void Ambience(string name, float level) { }
        public void Music(string url, float level) { }
#endif
    }

    /// <summary>Outside a browser: keeps what it was asked to play, for the tests and the log.</summary>
    public sealed class RecordingSoundOut : ISoundOut
    {
        /// <summary>What was asked for, in order; <c>delay</c> is the seconds after the asking that it was to sound (the rounds of a burst).</summary>
        public readonly List<(string name, float x, float z, float gain, bool immediate, float delay)> Played = new List<(string, float, float, float, bool, float)>();
        public float ListenerX, ListenerZ, AmbienceLevel, MusicLevel;
        /// <summary>Each bed's level, by its name ("ambience" is also <see cref="AmbienceLevel"/>).</summary>
        public readonly Dictionary<string, float> Beds = new Dictionary<string, float>();
        public string MusicUrl;
        public void Load(string name, string url) { }
        public bool Loaded(string name) => true;
        public bool Play(string name, float x, float z, float gain, float rate, float occluded, bool immediate, float delay = 0f)
        {
            Played.Add((name, x, z, gain, immediate, delay));
            return true;
        }
        /// <summary>What was stopped, and how many seconds after the asking.</summary>
        public readonly List<(string name, float delay)> Stopped = new List<(string, float)>();
        public void Stop(string name, float delay, float fade) => Stopped.Add((name, delay));
        public void Listener(float x, float z) { ListenerX = x; ListenerZ = z; }
        public void Volume(float master, float effects, float ambience) { }
        public void Ambience(string name, float level)
        {
            Beds[name] = level;
            if (name == "ambience") AmbienceLevel = level;
        }
        public void Music(string url, float level) { MusicUrl = url; MusicLevel = level; }
    }

    /// <summary>
    /// The simulation's events, as sound (PLAN §12.6): the three.js game layer
    /// (../Lanes of vietnam/src/audio/game.ts) ported with its measured rules.
    ///
    /// It reads the sim and never writes it, and it never reads the renderer
    /// except for where the camera is. Only what a person would hear gets a
    /// sound: rifles firing, grenades and shells going off. Shots are rationed
    /// — at most three new ones a tick, nearest first, and never closer than
    /// 55 ms apart in real time — because the three.js build measured what the
    /// alternative is: 911 sounds in twenty seconds, a wall of noise pumping a
    /// limiter, every report buried in the one before it. Fewer and louder.
    ///
    /// All of it recorded (the owner: "use assets not a synth"). The sim's men
    /// all carry rifles; the ear is told otherwise, one man in five firing
    /// bursts, the US gunner's Browning .30 cal and the VC's PPSh. A man going
    /// down is the round striking him and, a beat later, him hitting the
    /// ground. Near the listener the misses strike the earth. A barrage is
    /// also the battery that fired it, 105 mm howitzers far behind the line,
    /// one report a salvo; an air strike is a jet going over. And the first
    /// contact of a US player's match comes over the radio.
    /// </summary>
    public sealed class AudioView : MonoBehaviour
    {
        public const int ShotsPerTick = 3;
        public const float MinShotGap = 0.055f;
        /// <summary>How loud a sniper's shot comes back off the treeline, against a rifle's 0.9 and his own 1.2: no shot is played at it, so a test can tell the echo from one.</summary>
        public const float SniperEcho = 0.5f;

        public ISoundOut Out { get; private set; }
        private readonly Dictionary<string, List<string>> _sets = new Dictionary<string, List<string>>();
        private int _cursor;
        private int _lastTick = -1;
        private float _lastShotAt = -1;
        private float _lastCrackAt = -1;
        private float _intensity;
        private System.Random _rng = new System.Random(7);
        private GameRoot _root;
        /// <summary>Sounds owed a moment from now: a body falls after the round that dropped him.</summary>
        private readonly List<(float at, string clip, float x, float z, float gain)> _later = new List<(float, string, float, float, float)>();
        private float _lastDirtAt = -1;
        private int _salvoTick = -1, _salvoArea = -1;
        private bool _radioed;
        private int _calledTick = -100000;
        /// <summary>Seconds the sound of a round coming in lasts: it is cut to stop as it is loudest (tools/audio/slice_shots.py).</summary>
        public const float Incoming = 2.25f;
        /// <summary>Where the US battery stands, behind the firebase: far enough to be a report, not a blast.</summary>
        public static readonly Vector2 Battery = new Vector2(-640f, 40f);

        /// <summary>One man in five fires bursts: an automatic rifleman or a gunner, to the ear.</summary>
        /// <summary>
        /// Does he fire bursts? By his weapon (Arms): the machine guns and the
        /// submachine guns. Without Arms every man is one rifleman, and one in
        /// five is given a burst by his number, as before.
        /// </summary>
        public static bool Automatic(Man m) => m.Weapon == Weapon.Rifle
            ? (m.Id * 7 + 3) % 5 == 0
            : m.Weapon == Weapon.M60 || m.Weapon == Weapon.Rpd || m.Weapon == Weapon.M2 || m.Weapon == Weapon.Smg;

        /// <summary>The model a man carries (tools/blender/weapons.py), by his weapon and his side.</summary>
        public static string Model(Man m)
        {
            bool us = m.Side == Side.Us;
            switch (m.Weapon)
            {
                case Weapon.Ak: return "ak";
                case Weapon.Sks: return "sks";
                case Weapon.M60: return "m60";
                case Weapon.Rpd: return "rpd";
                case Weapon.Smg: return us ? "m3" : "ppsh";
                case Weapon.Sniper: return us ? "m40" : "mosin";
                case Weapon.M79: return "m79";
                case Weapon.Rpg: return "rpg";
                case Weapon.Mortar: return "mortar";
                default: return us ? "m16" : "ak";
            }
        }

        /// <summary>The recordings a shot from his weapon is picked from.</summary>
        private string Shot(Man m)
        {
            switch (m.Weapon)
            {
                case Weapon.M16: return Pick("m16");
                case Weapon.Ak: return Pick("ak");
                case Weapon.Sks: return Pick("sks");
                case Weapon.M60: case Weapon.Rpd: case Weapon.M2: return Pick("mg");
                case Weapon.Smg: return Pick("smg");
                // A bolt action each: the Marines' rifle (a .308), the VC marksman's Mosin-Nagant.
                case Weapon.Sniper: return (m.Side == Side.Us ? Pick("sniper") : null) ?? Pick("bolt") ?? Pick("sks");
                default:
                    bool auto = Automatic(m);
                    return (m.Side == Side.Us ? (auto ? Pick("mg") : Pick("m16")) : (auto ? Pick("smg") : Pick("ak", "ak", "sks")))
                           ?? (m.Side == Side.Us ? Pick("m16") : Pick("ak", "sks"));
            }
        }

        /// <summary>
        /// One round of his weapon, where it fires bursts and there is a recording of one round of it: the
        /// Browning .30 cal for the belt-fed guns, the PPSh for the VC's submachine gun and a 1911's .45 for
        /// the M3. A burst is this, once a round, at the weapon's own rate (CombatView.RoundGap).
        /// It was one recording of a three-round burst whatever the burst: ten rounds were seen and three heard.
        /// </summary>
        private string Single(Man m, out float pitch, out float gain)
        {
            pitch = 1f; gain = 0f;
            switch (m.Weapon)
            {
                case Weapon.M60: gain = MgGain; return Own("mg1", m.Id);
                case Weapon.Rpd: gain = MgGain; pitch = 1.06f; return Own("mg1", m.Id);
                // Armour: the .50 is the Browning's own big brother: its round, deeper and louder. (No recording of
                // one: the .30's, pitched down a fifth.)
                case Weapon.M2: gain = MgGain * 1.25f; pitch = 0.74f; return Own("mg1", m.Id);
                // The US submachine gun is an M3 in .45 and has a recording of its own cartridge now, where
                // it played the VC's PPSh a fifth lower (§12.80, Day 7). Beyond RoundsHeardWithin a burst is
                // one recording of a burst for both sides, as it was. Without the set — audio not rebuilt by
                // slice_shots.py — it falls back to what it was.
                case Weapon.Smg:
                {
                    string own = m.Side == Side.Us ? Own("m3", m.Id) : null;
                    gain = own != null ? M3Gain : SmgGain;
                    pitch = own == null && m.Side == Side.Us ? 0.8f : 1f;
                    return own ?? Own("smg1", m.Id);
                }
                default: return null;
            }
        }

        /// <summary>
        /// How loud one round of a machine gun and of a submachine gun is played, against a rifle's 0.9. By
        /// measurement, not by ear (tools/audio/slice_shots.py prints it): the first 120 ms of an M16's report
        /// is 20 dB below full scale and a single round's is cut to 16, so these put a machine gun's round 2 dB
        /// over the rifle's and a submachine gun's pistol round 2 dB under it.
        ///
        /// M3Gain is the US submachine gun's own, and is set so that nothing about the level changes: the 1911's
        /// .45 is -18.8 dB over its first 120 ms against the PPSh's -16.7, so 0.58 brings it into the mix at
        /// -23.6, which is where the PPSh at 0.45 already sat — 2.6 dB under a rifle. What changed is the
        /// cartridge, not the loudness.
        /// </summary>
        public const float MgGain = 0.71f, SmgGain = 0.45f, M3Gain = 0.58f;

        /// <summary>
        /// How loud a mortar's or a launcher's own report is played (the owner, 2026-10-18: "the mortar team makes a
        /// really annoying sound, same for the granade launcher- remove or limit these sounds"). Set by measurement, as
        /// MgGain and SmgGain are, and by the same measure: the RMS of a recording's first 120 ms, which is what
        /// slice_shots.py levels a clip by and what a peak at -1 dBFS does not tell you.
        ///
        /// At the gains they were played at, the M79's report came into the mix 13.1 dB over a rifle's and the mortar's
        /// 8.9 — the M79 level with a shell landing (13.5 dB over a rifle) and louder than the blast of its own grenade
        /// (12.0), because its recording is the hottest of any weapon's over those first 120 ms (-6.0 dB against the
        /// mortar's -12.1), whatever its lower gain suggested. Both sat over the master bus's limiter (-14 dBFS, ratio
        /// 8, LovAudio.jslib), so every round ducked the whole mix for a fifth of a second. That pumping, from a weapon
        /// fired a few metres from the lens, is what was annoying — not the number of the reports, of which a whole
        /// match has one to seven in all (simcs happens 12, PLAN §12.88).
        ///
        /// These put the mortar 4 dB over a rifle and the M79 3 dB: heavier than a machine gun's round (1.2 dB over),
        /// under a sniper's (6.7), and both under the limiter, so neither ducks anything. The RPG is the same sound,
        /// measured the same way (12.9 dB over before, 3.9 after); the owner named only the other two, so say if its
        /// own should go back to 1.0.
        /// </summary>
        public const float MortarGain = 0.57f, M79Gain = 0.25f, RpgGain = 0.36f;

        /// <summary>
        /// How near the camera a tube is heard at all. Its report was the one sound in here played from anywhere on the
        /// field; every other near one has a distance (a blow within 70 m, rounds going by within 90, a man struck
        /// within 160). This is a backstop and not the fix: the engine spreads at 1/d from a 40 m reference, so a tube
        /// at the far end of a map is already at a quarter of its level by 160 m and muffled under 2.6 kHz.
        /// </summary>
        public const float LauncherHeardWithin = 200f;

        /// <summary>The level a man's own tube is heard at, by what he carries.</summary>
        public static float LauncherGain(Weapon w)
            => w == Weapon.Mortar ? MortarGain : w == Weapon.Rpg ? RpgGain : M79Gain;

        /// <summary>A man's own recording out of a set: the same one every time, so a gun sounds like itself from burst to burst.</summary>
        private string Own(string set, int id)
            => _sets.TryGetValue(set, out var l) && l.Count > 0 ? l[(id % l.Count + l.Count) % l.Count] : null;

        /// <summary>Beyond this a burst is one recording of a burst, as before: its rounds cannot be told apart at that distance, and they are voices the near guns need.</summary>
        public const float RoundsHeardWithin = 220f;

        /// <summary>Shots played and dropped since the match began, for the log and the tests; and the reports those shots were (a burst is one shot and several reports).</summary>
        public int Played { get; private set; }
        public int Rationed { get; private set; }
        public int Reports { get; private set; }

        [Serializable] private class FileEntry { public string file; }
        [Serializable] private class Set { public string name; public FileEntry[] files; }
        [Serializable] private class Listing { public Set[] sets; }

        private void Awake()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Out = new WebSoundOut();
#else
            Out = new RecordingSoundOut();
#endif
        }

        private IEnumerator Start()
        {
            string dir = Application.streamingAssetsPath + "/Audio/";
            string json = null;
            if (dir.Contains("://"))
            {
                using var req = UnityWebRequest.Get(dir + "audio.json");
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) json = req.downloadHandler.text;
            }
            else if (System.IO.File.Exists(dir + "audio.json")) json = System.IO.File.ReadAllText(dir + "audio.json");
            if (json == null) { Debug.LogWarning("[LOV] audio: no listing; the game is silent"); yield break; }
            foreach (var set in JsonUtility.FromJson<Listing>(json).sets)
            {
                // The music is streamed when it plays, not fetched and decoded now with the shots.
                if (set.name == "music") { foreach (var f in set.files) _music.Add(dir + f.file); continue; }
                var names = new List<string>();
                foreach (var f in set.files)
                {
                    string name = System.IO.Path.GetFileNameWithoutExtension(f.file);
                    Out.Load(name, dir + f.file);
                    names.Add(name);
                }
                _sets[set.name] = names;
            }
        }

        /// <summary>Forget the backlog, on a new match, so it does not replay the last one.</summary>
        public void ResetView()
        {
            _cursor = 0; _lastTick = -1; _intensity = 0; Played = Rationed = 0;
            _later.Clear(); _salvoTick = _salvoArea = -1; _radioed = false; _calledTick = -100000;
            _splashSeen = _root != null && _root.River != null ? _root.River.SplashesMade : 0;
            _lastStrokeAt = -1; Array.Clear(_worked, 0, _worked.Length); Array.Clear(_knockAt, 0, _knockAt.Length);
        }

        /// <summary>One recording of a set, at random; null if there is no such set.</summary>
        private string Pick(string set)
            => _sets.TryGetValue(set, out var l) && l.Count > 0 ? l[_rng.Next(l.Count)] : null;

        /// <summary>One recording out of two or three sets taken together (a set named twice counts twice).</summary>
        private string Pick(string a, string b, string c = null)
        {
            _sets.TryGetValue(a, out var la);
            _sets.TryGetValue(b, out var lb);
            List<string> lc = null;
            if (c != null) _sets.TryGetValue(c, out lc);
            int na = la?.Count ?? 0, nb = lb?.Count ?? 0, nc = lc?.Count ?? 0;
            if (na + nb + nc == 0) return null;
            int k = _rng.Next(na + nb + nc);
            return k < na ? la[k] : k < na + nb ? lb[k - na] : lc[k - na - nb];
        }

        private float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        private UI.Hud _hud;
        private readonly List<(Man m, float d, int rounds)> _shots = new List<(Man, float, int)>();
        /// <summary>The pieces of music, by address (audio.json's "music" set). A match plays one of them, by its seed.</summary>
        private readonly List<string> _music = new List<string>();
        /// <summary>How loud the music is against everything else, with its slider all the way up: under the fighting, not over it.</summary>
        public const float MusicGain = 0.32f;

        private void LateUpdate()
        {
            _root ??= GameRoot.Instance;
            if (_root == null || _root.Driver == null || Out == null) return;
            var st = _root.Driver.State;
            var cam = _root.CameraRig != null ? _root.CameraRig.Camera.transform.position : Vector3.zero;
            float lx = cam.x, lz = (float)Coords.SimZ(cam.z);
            Out.Listener(lx, lz);

            // (Found once: looked for every frame, it was a search of the scene a hundred times a second.)
            if (_hud == null) _hud = FindAnyObjectByType<UI.Hud>();
            bool on = _hud == null || _hud.Sound;
            var s = _root.Settings;
            Out.Volume(on ? (s?.Master ?? 0.9f) : 0f, s?.Effects ?? 1f, s?.Ambience ?? 0.8f);
            // The music, while its button is on: one piece a match, the next match the other.
            if (_music.Count > 0)
                Out.Music(_music[Mathf.Abs(_root.Seed) % _music.Count], on && (_hud == null || _hud.Music) ? MusicGain * (s?.Music ?? 0.7f) : 0f);

            if (st.Tick < _lastTick) ResetView();
            _lastTick = st.Tick;
            var ev = st.Events;
            if (_cursor > ev.Count) _cursor = 0;

            var shots = _shots;
            shots.Clear();
            int fired = 0;
            for (int i = _cursor; i < ev.Count; i++)
            {
                var e = ev[i];
                switch (e.Kind)
                {
                    case EventKind.Fire:
                        if (e.Id >= st.Men.Count) break;
                        fired++;
                        var m = st.Men[e.Id];
                        if (m.Weapon == Weapon.Sniper)
                        {
                            // A sniper's shot is one shot, and it is heard: never rationed out behind the
                            // rifles nearer the listener (he fires from the back, so it always was), heavier
                            // than they are, and with its slap back off the treeline a third of a second on.
                            string report = Shot(m);
                            if (report != null && Out.Play(report, (float)m.X, (float)m.Z, 1.2f, Range(0.9f, 0.96f), 0f, false)) Played++;
                            _later.Add((Time.unscaledTime + Range(0.3f, 0.38f), report, (float)m.X + Range(-25, 25), (float)m.Z - 45f, SniperEcho));
                        }
                        else shots.Add((m, Dist(m.X, m.Z, lx, lz), CombatView.Rounds(e, m)));
                        // A miss near the listener: the round into the earth by its target.
                        if (e.Target is int tg && tg < st.Men.Count && Time.unscaledTime - _lastDirtAt > 0.12f
                            && !(i + 1 < ev.Count && ev[i + 1].Kind == EventKind.Kill && ev[i + 1].Id == tg)
                            && Dist(st.Men[tg].X, st.Men[tg].Z, lx, lz) < 70 && _rng.NextDouble() < 0.4)
                        {
                            _lastDirtAt = Time.unscaledTime;
                            var t = st.Men[tg];
                            // Mostly into the dirt; now and then off something hard, whining away.
                            bool ricochet = _rng.NextDouble() < 0.3;
                            // (Gunnery: where the round came down, which the event carries.)
                            double mx = e.X ?? t.X + Range(-3, 3), mz = e.Z ?? t.Z + Range(-2, 2);
                            // Into the water (Rice Fields): a plop, small and high, and nothing whines off it.
                            if (RiverView.Depth(_root.Ground, mx, mz) > 0.03) Play(Pick("splash"), mx, mz, 0.9f, Range(1.5f, 1.9f), false);
                            else Play(Pick(ricochet ? "crack" : "dirt"), mx, mz, ricochet ? 0.55f : 0.6f, Range(0.85f, 1.15f), false);
                        }
                        break;
                    case EventKind.Launch:
                        // A launcher or a mortar firing: its own report (an M203's 40 mm thump for the M79, an RPG-7, an
                        // 81 mm mortar). Without those recordings, the battery's howitzer pitched up to its size, as before.
                        // Heard near the camera, and at the level measured for the tube (LauncherGain). A crew is one
                        // man with a hundred ticks between his rounds (Arms.Kits, Arms.Of), so there is nothing a
                        // ration of one report at a time for a crew would drop: that part of §12.46 no. 44 is a no-op
                        // and is written down as one in PLAN §12.88 rather than shipped.
                        if (e.Id < st.Men.Count && Dist(st.Men[e.Id].X, st.Men[e.Id].Z, lx, lz) < LauncherHeardWithin)
                        {
                            var by = st.Men[e.Id];
                            string own = Pick(by.Weapon == Weapon.Mortar ? "mortar" : by.Weapon == Weapon.Rpg ? "rpg" : "m79");
                            if (own != null) Play(own, by.X, by.Z, LauncherGain(by.Weapon), Range(0.94f, 1.06f), false);
                            else Play(Pick("howitzer"), by.X, by.Z, by.Weapon == Weapon.Mortar ? 0.7f : 0.5f, by.Weapon == Weapon.Mortar ? Range(1.5f, 1.7f) : Range(2.0f, 2.3f), false);
                        }
                        break;
                    case EventKind.Melee:
                        // Hand to hand: the blow, heard only close.
                        if (e.Id < st.Men.Count && Dist(st.Men[e.Id].X, st.Men[e.Id].Z, lx, lz) < 70)
                            Play(Pick("thump"), st.Men[e.Id].X, st.Men[e.Id].Z, 0.9f, Range(0.75f, 0.9f), false);
                        break;
                    case EventKind.Kill:
                        // A man going down: the round striking him, near enough to hear.
                        if (e.Id < st.Men.Count)
                        {
                            var k = st.Men[e.Id];
                            float kd = Dist(k.X, k.Z, lx, lz);
                            // (A man the player's own round dropped: heard however far, and a little louder, so he knows he hit.
                            // The shot is the event before the kill; PLAN §12.169.)
                            bool his = st.Possess && i > 0 && ev[i - 1].Kind == EventKind.Fire && ev[i - 1].Target == e.Id
                                && ev[i - 1].Id < st.Men.Count && st.Men[ev[i - 1].Id].Held;
                            if (kd < 160 || his) Play(Pick("thump"), k.X, k.Z, his ? 1f : 0.8f, Range(0.92f, 1.08f), his);
                            // (Where there is water, he goes down into it: the splash is heard from its own record, below.)
                            if (kd < 110 && RiverView.Depth(_root.Ground, k.X, k.Z) < 0.1)
                                _later.Add((Time.unscaledTime + Range(0.45f, 0.7f), Pick("bodyfall"), (float)k.X, (float)k.Z, 0.7f));
                        }
                        break;
                    case EventKind.Pinned:
                        // Being pinned is rounds passing close. Near the camera the player
                        // hears them go by, ahead of the report that fired them — the round
                        // is supersonic — so this one skips the travel delay.
                        if (e.Id < st.Men.Count && Time.unscaledTime - _lastCrackAt > 0.1f)
                        {
                            var p = st.Men[e.Id];
                            if (Dist(p.X, p.Z, lx, lz) < 90)
                            {
                                _lastCrackAt = Time.unscaledTime;
                                Play(Pick("crack"), p.X + Range(-3, 3), p.Z + Range(-3, 3), 0.6f, Range(0.9f, 1.2f), true);
                            }
                        }
                        break;
                    case EventKind.GrenadeBlast:
                        Boom(e, "grenade", 0.8f, lx, lz);
                        break;
                    // Satchel: a charge is a shell's worth of explosive, and it sounds it (over its grenade burst).
                    case EventKind.SatchelBlast:
                        Boom(e, "shell", 0.9f, lx, lz);
                        break;
                    // Stones: what they hear and he does, where it comes down: a light dry knock, and a lesser one as it hops on.
                    case EventKind.StoneLands:
                        if (e.X == null) break;
                        if (RiverView.Depth(_root.Ground, e.X.Value, e.Z.Value) > 0.03) { Play(Pick("splash"), e.X.Value, e.Z.Value, 0.5f, Range(1.7f, 2f), false); break; }
                        Play(Pick("dirt"), e.X.Value, e.Z.Value, 0.7f, Range(1.35f, 1.55f), false);
                        string hop = Pick("dirt");
                        if (hop != null) Out.Play(hop, (float)e.X.Value, (float)e.Z.Value, 0.3f, Range(1.7f, 1.9f), 0f, false, 0.32f / _root.Pace);
                        break;
                    // Destruction: the tower going over.
                    case EventKind.Collapsed:
                        Toppled(e, st);
                        break;
                    case EventKind.Shell:
                        // Strike: a 500 lb bomb, and the earth it threw up coming down after it.
                        if (e.Rounds == Inbound.Jet && e.X != null)
                        {
                            Boom(e, Pick("bomb") != null ? "bomb" : "shell", 1.1f, lx, lz);
                            string down = Pick("debris");
                            if (down != null) Out.Play(down, (float)e.X.Value, (float)e.Z.Value, 1.4f, Range(0.85f, 1.05f), 0f, false, Range(0.7f, 1.0f));
                            break;
                        }
                        Boom(e, "shell", 1f, lx, lz);
                        // The guns that fired it, once a salvo: far off, heard at once
                        // (the rounds were in the air long before the sim lands them).
                        if (e.Tick != _salvoTick || e.Id != _salvoArea)
                        {
                            _salvoTick = e.Tick; _salvoArea = e.Id;
                            var area = st.Areas.Find(a => a.Id == e.Id);
                            if (area == null || area.Radius > 14)
                            {
                                float bx = e.Side == Side.Us ? Battery.x : -Battery.x;
                                Play(Pick("howitzer"), bx + Range(-30, 30), Battery.y + Range(-30, 30), 0.9f, Range(0.95f, 1.05f), true);
                            }
                        }
                        break;
                    case EventKind.AreaStart:
                        // The air strike (the tight barrage): a jet low over the target.
                        var strike = st.Areas.Find(a => a.Id == e.Id);
                        // (Inbound: it was heard coming, from the call.)
                        if (strike != null && strike.Kind == AreaKind.Barrage && strike.Radius <= 14 && e.X != null && strike.Call == 0)
                            Play(Pick("jet"), e.X.Value, e.Z.Value, 1f, Range(0.97f, 1.03f), false);
                        break;
                    case EventKind.CallIn:
                        if (e.X == null) break;
                        float slow = 1f / _root.Pace, lands = (float)((e.Amount ?? 0) * Tune.Dt) * slow;   // (in real seconds, as a sound is)
                        // The radio man's request, for a US player's own call: the voice and the net, under the fight.
                        if (e.Rounds != Inbound.Ranging && e.Side == Side.Us && _root.PlayerSide == Side.Us && e.Tick - _calledTick > 6 * Tune.TickHz)
                        {
                            _calledTick = e.Tick;
                            Play(Pick("call"), lx, lz + 2, 0.4f, 1f, true);
                        }
                        // The guns are heard as they fire, far behind the line, seconds before their rounds are.
                        if (e.Rounds == Inbound.Guns || e.Rounds == Inbound.SmokeShells)
                        {
                            float gx = e.Side == Side.Us ? Battery.x : -Battery.x;
                            string gun = Pick("howitzer");
                            if (gun != null) Out.Play(gun, gx + Range(-30, 30), Battery.y + Range(-30, 30), 0.9f, Range(0.95f, 1.05f), 0f, true, Mathf.Max(0f, lands - 2.6f));
                            // And their rounds are heard coming in: a rush that grows and stops as they burst. Once for
                            // the ranging round, a second ahead, and once for the first of the rest.
                            string first = Pick("incoming"), rest = Pick("incoming");
                            float ranging = lands - (float)(Tune.RangingAhead * Tune.Dt) * slow - Incoming;
                            if (e.Rounds == Inbound.Guns && first != null && ranging >= 0)
                                Out.Play(first, (float)e.X.Value, (float)e.Z.Value, 0.7f, Range(1.0f, 1.08f), 0f, true, ranging);
                            if (rest != null) Out.Play(rest, (float)e.X.Value, (float)e.Z.Value, 0.9f, Range(0.92f, 1.0f), 0f, true, Mathf.Max(0f, lands - Incoming));
                        }
                        // The helicopter: coming in, its recording loudest eight seconds in, as it sets down; on the ground, its
                        // rotor turning steady for as long as it stands there; and lifting, loud, and going away.
                        else if (e.Rounds == Inbound.Dustoff || e.Rounds == Inbound.Lift)
                        {
                            float x = (float)e.X.Value, z = (float)e.Z.Value;
                            string rotor = Pick("rotor"), idle = Pick("rotor_idle"), away = Pick("rotor_away");
                            if (rotor != null) Out.Play(rotor, x, z, 1f, 1f, 0f, true, Mathf.Max(0f, lands - 8f));
                            if (idle != null) Out.Play(idle, x, z, 1.5f, 1f, 0f, true, lands + 0.3f);
                            if (away != null) Out.Play(away, x, z, 1f, 1f, 0f, true, lands + CombatView.DustoffDown * slow - 0.3f);
                        }
                        // The jet: its recording is loudest three seconds in, and that is when it is over the target.
                        // (Strike: the jet with the forest's napalm, as loud, over it as the forest catches.)
                        else if (e.Rounds == Inbound.Napalm)
                        {
                            string jet = Pick("jet");
                            if (jet != null) Out.Play(jet, (float)e.X.Value, (float)e.Z.Value, 1f, Range(0.92f, 0.98f), 0f, true, Mathf.Max(0f, lands - 3f));
                        }
                        else if (e.Rounds == Inbound.Jet)
                        {
                            string jet = Pick("jet");
                            if (jet != null) Out.Play(jet, (float)e.X.Value, (float)e.Z.Value, 1f, Range(0.97f, 1.03f), 0f, true, Mathf.Max(0f, lands - 3f));
                            // Strike: it comes round again with the napalm, over the line as the fire catches.
                            if (st.Strike)
                            {
                                string again = Pick("jet");
                                float lit = lands + (float)((Tune.StickBombs * Tune.StickGap + Tune.NapalmDelay) * Tune.Dt) * slow;
                                if (again != null) Out.Play(again, (float)e.X.Value, (float)e.Z.Value, 1f, Range(0.92f, 0.98f), 0f, true, Mathf.Max(0f, lit - 3f));
                            }
                        }
                        break;
                    case EventKind.ShotDown:
                    {
                        // Shootdown: the rocket's report where it was fired from, its burst on the helicopter, and its
                        // rotor gone quiet as it strikes the ground (the crash is a shell's burst: heard as one).
                        if (e.X == null) break;
                        float pace = _root.Pace;
                        if (e.Id >= 0 && e.Id < st.Men.Count) Play(Pick("rpg"), st.Men[e.Id].X, st.Men[e.Id].Z, 1f, Range(0.95f, 1.05f), false);
                        string burst = Pick("grenade");
                        if (burst != null) Out.Play(burst, (float)e.X.Value, (float)e.Z.Value, 1f, 1.1f, 0f, false, CombatView.RocketFlight / pace);
                        float down = (float)((e.Amount ?? 0) * Tune.Dt) / pace;
                        foreach (var set in new[] { "rotor", "rotor_idle", "rotor_away" })
                            if (_sets.TryGetValue(set, out var rotors))
                                foreach (var r in rotors) Out.Stop(r, down, 0.4f);
                        break;
                    }
                    case EventKind.LimpHome:
                    {
                        // Airframe (§12.76): the rocket's report and its burst on the helicopter, and its rotor fading as it
                        // goes home, out of hearing as it is out of sight.
                        if (e.X == null) break;
                        float pace = _root.Pace;
                        if (e.Id >= 0 && e.Id < st.Men.Count) Play(Pick("rpg"), st.Men[e.Id].X, st.Men[e.Id].Z, 1f, Range(0.95f, 1.05f), false);
                        string burst = Pick("grenade");
                        if (burst != null) Out.Play(burst, (float)e.X.Value, (float)e.Z.Value, 0.8f, 1.15f, 0f, false, CombatView.RocketFlight / pace);
                        float gone = ((float)((e.Amount ?? 0) * Tune.Dt) + CombatView.LimpLinger) / pace;
                        foreach (var set in new[] { "rotor", "rotor_idle", "rotor_away" })
                            if (_sets.TryGetValue(set, out var rotors))
                                foreach (var r in rotors) Out.Stop(r, gone * 0.4f, gone * 0.6f);
                        break;
                    }
                    // Water: the bridge hit (its timber split), going (its timbers breaking; its halves are heard striking
                    // the water from the splashes' record), and put back (planks thrown down across it).
                    case EventKind.BridgeHit:
                        if (e.X != null) Play(Pick("timber_knock"), e.X.Value, e.Z.Value, 0.75f, Range(1.05f, 1.2f), false);
                        break;
                    case EventKind.BridgeFell:
                        if (e.X != null)
                        {
                            Play(Pick("timber_snap"), e.X.Value, e.Z.Value, 1f, Range(0.8f, 0.9f), false);
                            Play(Pick("timber_creak"), e.X.Value, e.Z.Value, 0.8f, Range(0.85f, 0.95f), false);
                        }
                        break;
                    case EventKind.BridgeRebuilt:
                        if (e.X != null) Play(Pick("timber_pile"), e.X.Value, e.Z.Value, 0.8f, Range(1.0f, 1.1f), false);
                        break;
                    // Strike: the napalm going in, the canisters bursting along the line and the fire catching all
                    // along it; the fire burning while it does (its twelve seconds cover the ten it burns), then dying
                    // down to a crackle. (Gains from the clips' measured loudness: the fire is 16 dB under a bomb.)
                    case EventKind.NapalmLit:
                        if (e.X != null)
                        {
                            float nx = (float)e.X.Value, nz = (float)e.Z.Value;
                            // (The forest's burns longer: its fire twice over, and louder, the whole wood going up.)
                            bool forest = e.Rounds == Inbound.Napalm;
                            float burns = (float)((forest ? Tune.ForestTicks : Tune.NapalmTicks) * Tune.Dt) / _root.Pace;
                            if (forest)
                            {
                                string more = Pick("fire");
                                if (more != null) Out.Play(more, nx, nz + 6f, 2.8f, 0.92f, 0f, false, 11.5f);
                            }
                            Play(Pick("napalm_run"), nx, nz, 0.75f, Range(0.95f, 1.05f), false);
                            string catches = Pick("napalm"), fire = Pick("fire"), embers = Pick("embers");
                            if (catches != null) Out.Play(catches, nx, nz, 0.85f, Range(0.9f, 1.0f), 0f, false, 0.25f);
                            if (fire != null) Out.Play(fire, nx, nz, 2.2f, 1f, 0f, false, 0.4f);
                            if (embers != null) Out.Play(embers, nx, nz, 3f, 1f, 0f, false, burns - 1.0f);
                        }
                        break;
                    case EventKind.FirstContact:
                        if (!_radioed && _root.PlayerSide == Side.Us)
                        {
                            _radioed = true;
                            Play(Pick("radio"), lx, lz + 2, 0.45f, 1f, true);
                        }
                        break;
                }
            }
            _cursor = ev.Count;
            for (int i = _later.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < _later[i].at) continue;
                var l = _later[i];
                _later.RemoveAt(i);
                Play(l.clip, l.x, l.z, l.gain, Range(0.93f, 1.07f), false);
            }

            if (_root.River != null && _root.River.Wet) Water(st, lx, lz);

            // The bed gets out of the way while the shooting is heavy.
            _intensity += (Mathf.Min(1, fired / 8f) - _intensity) * 0.25f;
            Out.Ambience("ambience", 0.22f * (1 - 0.75f * _intensity));
            // And the river's, where there is one: louder as the lens comes to it, and under the fight as the jungle's is.
            if (_root.River != null && _root.River.Wet && !double.IsNaN(_root.Ground.Params.RiverX0))
            {
                var (r0, r1) = _root.Ground.RiverAt(0);
                float away = Mathf.Abs(lx - (float)(r0 + r1) * 0.5f);
                Out.Ambience("river", RiverBed * Mathf.Clamp01(1.2f - away / 60f) * (1 - 0.6f * _intensity));
            }
            else if (_riverOn) Out.Ambience("river", 0f);
            _riverOn = _root.River != null && _root.River.Wet;

            if (shots.Count == 0) return;
            float now = Time.unscaledTime;
            if (now - _lastShotAt < MinShotGap) { Rationed += shots.Count; return; }
            _lastShotAt = now;
            shots.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < shots.Count; i++)
            {
                if (i >= ShotsPerTick) { Rationed++; continue; }
                var (m, d, rounds) = shots[i];
                // A burst: a report for each of its rounds, at the rate the weapon fires. The first is asked
                // for now and the rest for later, timed by the sound engine's clock: asked for a frame at a
                // time they would come a sixtieth of a second early or late, and a gun's rhythm is its sound.
                float pitch = 1f, loud = 0f;
                string one = rounds > 1 && d < RoundsHeardWithin ? Single(m, out pitch, out loud) : null;
                if (one != null)
                {
                    float gap = CombatView.RoundGap(m.Weapon, m.Side, rounds);
                    pitch *= Range(0.97f, 1.03f);
                    bool heard = false;
                    for (int k = 0; k < rounds; k++)
                    {
                        // (Each round a hair apart in pitch and level: the same impulse at a fixed rate is a tone.)
                        if (!Out.Play(one, (float)m.X, (float)m.Z, loud * Range(0.92f, 1f), pitch * Range(0.985f, 1.015f), d > 140 ? 0.5f : 0f, false, k * gap)) continue;
                        Reports++;
                        heard = true;
                    }
                    if (heard) Played++;
                    continue;
                }
                string clip = Shot(m);
                if (clip == null) continue;
                // Pitch varies per shot: identical impulses at 20 Hz comb against
                // each other and read as a machine, not twenty men with rifles.
                if (Out.Play(clip, (float)m.X, (float)m.Z, 0.9f, Range(0.94f, 1.06f), d > 140 ? 0.5f : 0f, false)) { Played++; Reports++; }
            }
        }

        /// <summary>
        /// How loud the river runs (its bed, at the lens's nearest), against the jungle's 0.22. The gains of the water's
        /// sounds are measured (their loudest 300 ms, decoded): a splash going in is 5 dB over a body falling on earth and
        /// the mud 7 dB over it, so each is played that much lower than the earth's sound it stands beside.
        /// </summary>
        public const float RiverBed = 0.18f;
        private bool _riverOn;
        private int _splashSeen;
        private float _lastStrokeAt = -1;
        /// <summary>By bridge: how far its putting back had got when last heard, and when its next knock is.</summary>
        private readonly int[] _worked = new int[8];
        private readonly float[] _knockAt = new float[8];

        /// <summary>
        /// What goes into the water (RiverView.Splashes), heard (Rice Fields R5; the recordings in ASSETS.md): a man going
        /// into the river, a splash (a body falling in, heavier and lower); a man wading through it, small ones, a few a
        /// second at most; a man climbing out onto the bank, or a body into a paddy's hand of water, the mud of it; the bridge's
        /// halves striking the river, deep and slow. And the bridge being put back: its builders' knocks, while they work.
        /// </summary>
        private void Water(SimState st, float lx, float lz)
        {
            var list = _root.River.Splashes;
            float now = Time.unscaledTime;
            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                if (sp.N <= _splashSeen) continue;
                _splashSeen = sp.N;
                float d = Dist(sp.X, sp.Z, lx, lz);
                switch (sp.Kind)
                {
                    case RiverView.Into.Wading:
                        if (d < 130) Play(Pick("plunge"), sp.X, sp.Z, 0.4f * Mathf.Min(1.3f, sp.Size), Range(1.0f, 1.12f) / Mathf.Sqrt(sp.Size), false);
                        break;
                    case RiverView.Into.Stroke:
                        if (d < 80 && now - _lastStrokeAt > 0.22f) { _lastStrokeAt = now; Play(Pick("splash"), sp.X, sp.Z, 0.32f, Range(0.75f, 0.95f), false); }
                        break;
                    case RiverView.Into.Out:
                        if (d < 90) Play(Pick("mud"), sp.X, sp.Z, 0.25f, Range(0.95f, 1.15f), false);
                        break;
                    case RiverView.Into.Body:
                        if (d < 120) Play(sp.Deep ? Pick("plunge") : Pick("mud"), sp.X, sp.Z, (sp.Deep ? 0.45f : 0.35f) * sp.Size, Range(0.82f, 0.92f), false);
                        break;
                    case RiverView.Into.Timber:
                        Play(Pick("plunge"), sp.X, sp.Z, Mathf.Min(0.85f, 0.4f * sp.Size), Range(0.55f, 0.68f), false);
                        break;
                }
            }
            // The knocks of the bridge being put back, now and then, while its builders work at it (not while they are pinned).
            for (int i = 0; i < st.Bridges.Count && i < _worked.Length; i++)
            {
                var b = st.Bridges[i];
                bool working = b.Fallen && b.Work > _worked[i];
                _worked[i] = b.Fallen ? b.Work : 0;
                if (!working || now < _knockAt[i]) continue;
                _knockAt[i] = now + Range(0.5f, 1.3f);
                double end = Combat.Advance(st, b.Builder >= 0 && b.Builder < st.Squads.Count ? st.Squads[b.Builder].Side : Side.Us) > 0 ? b.X0 : b.X1;
                Play(Pick("timber_knock"), end, Coords.Lanes[b.Lane] + Range(-1, 1), 0.45f, Range(1.2f, 1.45f), false);
            }
        }

        /// <summary>
        /// A sound at the player's own ear, not out in the field: his heart as he is noticed (UI.SneakOverlay, PLAN §12.200).
        /// One of a set's recordings, after <paramref name="delay"/> seconds.
        /// </summary>
        public void InHisEar(string set, float gain, float rate, float delay = 0f)
        {
            string clip = Pick(set);
            if (clip == null || _root == null || _root.CameraRig == null) return;
            var cam = _root.CameraRig.Camera.transform.position;
            Out.Play(clip, cam.x, (float)Coords.SimZ(cam.z) + 2f, gain, rate, 0f, true, delay);
        }

        private void Play(string clip, double x, double z, float gain, float rate, bool immediate)
        {
            if (clip != null) Out.Play(clip, (float)x, (float)z, gain, rate, 0f, immediate);
        }

        /// <summary>
        /// The tower coming down (TowerView.Fall: the same fall the tower is drawn falling), in timber (the owner,
        /// 2026-10-15: "that sound needs to be changed"; it was a shell's report and a body's fall, slowed). Its legs
        /// groaning and breaking as they give, at once; its bracing tearing off and crushing as it goes over; where
        /// its top strikes, when it strikes, the weight of it (a log striking, slowed and deep) and its timbers coming
        /// down on each other, a knock, more of them, and the debris settling. Recordings in ASSETS.md.
        /// </summary>
        private void Toppled(SimEvent e, SimState st)
        {
            var dressing = _root.Dressing;
            if (dressing == null || dressing.Tower == null) return;
            var f = new TowerView.Fall(e, dressing, _root.Ground);
            float pace = _root.Pace;
            float hit = Mathf.Max(0f, (f.Hits - (float)((st.Tick - e.Tick) * Tune.Dt)) / pace);
            var top = f.Pivot + f.Dir * (0.75f * f.Reach);
            var half = f.Pivot + f.Dir * (0.4f * f.Reach);
            float fx = f.Pivot.x, fz = (float)Coords.SimZ(f.Pivot.z), tx = top.x, tz = (float)Coords.SimZ(top.z);
            float hx = half.x, hz = (float)Coords.SimZ(half.z);
            void Later(string clip, float x, float z, float gain, float rate, float delay)
            {
                if (clip != null) Out.Play(clip, x, z, gain, rate, 0f, false, delay);
            }
            Later(Pick("timber_creak"), fx, fz, 0.9f, Range(0.8f, 0.95f), 0f);
            Later(Pick("timber_snap"), fx, fz, 1f, f.Buckle ? 0.85f : 0.7f, 0.05f / pace);
            Later(Pick("timber_crush"), hx, hz, 0.8f, 0.8f, 0.55f * hit);
            Later(Pick("timber_thud"), tx, tz, 1f, 0.5f, hit);
            Later(Pick("timber_pile"), tx, tz, 1f, 0.75f, hit + 0.03f / pace);
            Later(Pick("timber_knock"), hx, hz, 0.8f, 0.85f, hit + 0.3f / pace);
            Later(Pick("timber_pile"), hx, hz, 0.7f, 0.95f, hit + 0.55f / pace);
            Later(Pick("timber_rustle"), tx, tz, 0.8f, 0.85f, hit + 1.0f / pace);
            Later(Pick("timber_rustle"), hx, hz, 0.5f, 1f, hit + 1.6f / pace);
        }

        private void Boom(SimEvent e, string set, float gain, float lx, float lz)
        {
            if (e.X == null) return;
            string clip = Pick(set);
            if (clip != null) Out.Play(clip, (float)e.X.Value, (float)e.Z.Value, gain, Range(0.95f, 1.05f), 0f, false);
            // In the water (Rice Fields): what it threw up coming down again, a moment after.
            if (RiverView.Depth(_root.Ground, e.X.Value, e.Z.Value) > 0.12)
            {
                string falls = Pick("plunge");
                if (falls != null) Out.Play(falls, (float)e.X.Value, (float)e.Z.Value, gain, Range(0.5f, 0.6f), 0f, false, 0.55f);
            }
        }

        private static float Dist(double x, double z, float lx, float lz)
        {
            double dx = x - lx, dz = z - lz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
