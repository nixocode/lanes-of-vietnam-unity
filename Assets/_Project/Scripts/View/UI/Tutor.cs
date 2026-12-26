using System.Collections.Generic;
using UnityEngine;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// One line of text the first time each system happens to you, on the
    /// frame it happens, and never again — the 2D game's tutor (js/tutor.js),
    /// whose premise holds: a strategy game whose rules are invisible is not
    /// hard, it is opaque, and the moment a rule matters is the only moment
    /// anyone reads it.
    ///
    /// Once ever (kept in PlayerPrefs, best effort: a blocked store only means
    /// the lesson repeats). Never two at once. Never in the first seconds of a
    /// match. It teaches what to do, not what the system is called.
    /// </summary>
    public sealed class Tutor
    {
        /// <summary>
        /// The lessons, rewritten for the HUD of Day 4 (PLAN §12.80): everything the keys do has a place on the screen
        /// to click, and each lesson says where it is as well as the key.
        /// </summary>
        public static readonly Dictionary<string, string> Lines = new Dictionary<string, string>
        {
            ["keys"] = "H: EVERY KEY ON ONE SHEET · EVERYTHING ON IT CAN ALSO BE DONE WITH THE MOUSE",
            ["roster"] = "YOUR SQUADS ARE LISTED AT THE LEFT: CLICK ONE TO GO TO IT, TWICE TO FOLLOW IT",
            ["select"] = "SELECTED: ITS ORDERS ARE UNDER ITS ROW AT THE LEFT · ADVANCE 1 · HOLD 2 · FALL BACK 3 · AUTO 0",
            ["follow"] = "FOLLOWING IT: THE CAMERA STAYS WITH THE SQUAD · SPACE, A PAN OR A CLICK ON THE STRIP LETS GO",
            ["strip"] = "THE STRIP AT THE TOP IS THE WHOLE LINE: CLICK OR DRAG ALONG IT TO LOOK THERE",
            ["radio"] = "THE RADIO, TOP LEFT, KEEPS ITS LAST FOUR CALLS: CLICK ONE TO LOOK WHERE IT HAPPENED",
            ["cover"] = "IN COVER. PACK IT PAST ITS ROOM AND EVERY MAN IN IT IS WORSE OFF",
            ["pinned"] = "PINNED: MEN UNDER FIRE GO FLAT AND STOP. SUPPRESS BACK, SMOKE THEM OUT, OR SEND HELP",
            ["ranged"] = "THAT POSITION IS RANGED IN. MOVE, OR THE NEXT ROUNDS LAND ON YOU",
            ["broken"] = "A SQUAD HAS BROKEN. IT TAKES NO ORDERS UNTIL IT RALLIES",
            ["concealed"] = "NOBODY IS SEEN UNTIL HE IS SPOTTED: A MAN STANDING OR MOVING FROM FAR OFF, A MAN WHO FIRES AT ONCE",
            ["bound"] = "CLOSING: HALF A SQUAD RUNS WHILE THE OTHER HALF KNEELS AND FIRES. THEY DO IT WITHOUT BEING TOLD",
            ["contact"] = "CONTACT: A SQUAD THAT SEES THE ENEMY GOES TO GROUND AND TAKES THE NEAREST COVER",
            ["lanes"] = "MEN FIRE FROM A KNEE OR FLAT, NEVER ON THE MOVE; ACROSS THE LANES ONLY AT WHAT THEY CAN SEE OVER THE BANK",
            ["trap"] = "A TRAP HAS SPRUNG. EVERYONE NEAR IT GOES FLAT",
            ["glasses"] = "F: FIELD GLASSES, WHERE THE POINTER IS (TAP TO KEEP THEM UP) · L OR VIEW: ANOTHER VIEW · SPACE: FOLLOW THE SQUAD",
            ["lever"] = "POINT AT A POSITION AND ITS PLATE OPENS: HOLD KEEPS A SQUAD IN IT · GO SENDS IT ON · AUTO: ITS OWN JUDGEMENT · J AND G",
            ["armed"] = "POINT AT A LANE, OR A SQUAD IN IT · THE LANE'S TAG AT THE RIGHT, OR UP AND DOWN: ANOTHER LANE · CLICK TO PLACE · RIGHT CLICK OR ESC TO CANCEL",
            // The watchtower (MatchOptions.Vantage; the owner, 2026-10-10): taught the first time a squad it takes is in hand.
            ["post"] = "THE WATCHTOWER TAKES A SNIPER TEAM, AN M60 TEAM OR A RIFLE SQUAD: POINT AT IT, OR ITS TAG. FROM UP THERE THEY SEE AND SHOOT FAR FURTHER",
            // Hearing (PLAN §12.200): taught the first time the man the player walks is away from his squad, the first time he has
            // one in his sights who does not know of him, and the first time one of them comes to look for him.
            ["sneak"] = "BY YOURSELF THEY NOTICE YOU, NOT YOUR SQUAD: RUNNING IS HEARD FROM 18 m, ON A KNEE (C) FROM 3. THE ARC FILLS AS THEY DO",
            ["unaware"] = "UNAWARE: HE DOES NOT KNOW YOU ARE THERE. FIRE NOW, OR COME UP BEHIND HIM AND STRIKE HIM DOWN WITHOUT A SOUND",
            ["looked"] = "ONE OF THEM IS COMING TO SEE WHAT HE HEARD: LIE FLAT (Z) AND STILL TILL HE GOES BACK, BEHIND THE BANK IF IT IS NEAR",
            // Stones (PLAN §12.207): the first time there is a squad within a throw of him that does not know of him; and the first time one of them goes to see what fell.
            ["stone"] = "T: A STONE, WHERE THE CROSSHAIR IS. THEY ALL LOOK ROUND AT IT AND ONE GOES TO SEE; A SECOND SOON AFTER GIVES YOU AWAY",
            ["drawn"] = "ONE IS GOING TO LOOK AT YOUR STONE: LIE STILL TILL HE HAS GONE BY, THEN TAKE HIM FROM BEHIND. HE FALLS WITHOUT A SOUND",
            // Pointman (PLAN §12.206): the first trap that catches his men, and the first the man he walks has seen in time.
            ["trapped"] = "A TRAP HAS SPRUNG: EVERYONE NEAR IT GOES FLAT. WALK A MAN YOURSELF AHEAD OF THEM, SLOWLY, AND HE SEES THE NEXT ONE IN TIME",
            ["found"] = "A TRAP, SEEN IN TIME: GOING SLOWLY YOU SEE THEM, AT A RUN YOU DO NOT. IT IS MARKED NOW, AND CATCHES NOBODY",
            ["posted"] = "UP THE TOWER. A SNIPER OR A ROCKET CAN STILL REACH THEM · ADVANCE OR FALL BACK BRINGS THEM DOWN",
        };

        /// <summary>
        /// The lessons that name a key or the mouse, as a finger plays them (PLAN §12.105): taught instead of those on a
        /// phone or a tablet. "keys" has none: there is no sheet of keys to open by touch.
        /// </summary>
        public static readonly Dictionary<string, string> TouchLines = new Dictionary<string, string>
        {
            ["sneak"] = "BY YOURSELF THEY NOTICE YOU, NOT YOUR SQUAD: RUNNING IS HEARD FROM 18 m, ON A KNEE FROM 3. THE ARC FILLS AS THEY DO",
            ["looked"] = "ONE OF THEM IS COMING TO SEE WHAT HE HEARD: LIE FLAT AND STILL TILL HE GOES BACK, BEHIND THE BANK IF IT IS NEAR",
            ["stone"] = "STONE THROWS ONE WHERE THE CROSSHAIR IS. THEY ALL LOOK ROUND AT IT AND ONE GOES TO SEE; A SECOND SOON AFTER GIVES YOU AWAY",
            ["roster"] = "YOUR SQUADS ARE LISTED AT THE LEFT: TAP ONE TO GO TO IT, TWICE TO FOLLOW IT",
            ["select"] = "SELECTED: ITS ORDERS ARE UNDER ITS ROW AT THE LEFT · ADVANCE · HOLD · FALL BACK · AUTO",
            ["follow"] = "FOLLOWING IT: THE CAMERA STAYS WITH THE SQUAD · A DRAG OR A TAP ON THE STRIP LETS GO",
            ["strip"] = "THE STRIP AT THE TOP IS THE WHOLE LINE: TAP OR DRAG ALONG IT TO LOOK THERE",
            ["glasses"] = "GLASS: FIELD GLASSES · HOLD A FINGER ON THE FIELD TO TURN THEM · VIEW: ANOTHER VIEW · PINCH TO ZOOM",
            ["lever"] = "TAP A POSITION'S MARK AND ITS PLATE OPENS: HOLD KEEPS A SQUAD IN IT · GO SENDS IT ON · AUTO: ITS OWN JUDGEMENT",
            ["armed"] = "TAP WHERE IT GOES, OR A LANE'S TAG AT THE RIGHT · DRAG TO LOOK ALONG THE LINE · TAP ITS CARD AGAIN TO CANCEL",
            ["post"] = "THE WATCHTOWER TAKES A SNIPER TEAM, AN M60 TEAM OR A RIFLE SQUAD: TAP IT, OR ITS TAG. FROM UP THERE THEY SEE AND SHOOT FAR FURTHER",
        };

        /// <summary>A lesson's line as this player plays: by touch, its touch line where it has one.</summary>
        private static string LineOf(string key) => Page.Touch && TouchLines.TryGetValue(key, out var t) ? t : Lines[key];

        private const string Key = "lov_taught";
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly Queue<string> _queue = new Queue<string>();
        private float _hold;

        /// <summary>The line showing now, or null.</summary>
        public string Showing { get; private set; }

        /// <summary>Seconds of match before anything is taught: the player is deploying, not reading.</summary>
        public const float Quiet = 6f;
        /// <summary>How long a line stays up at the least, and the letters a second it is given time to be read at.</summary>
        public const float HoldSeconds = 5.2f, ReadPerSecond = 20f;

        public Tutor()
        {
            try
            {
                foreach (var k in PlayerPrefs.GetString(Key, "").Split(','))
                    if (k.Length > 0) _seen.Add(k);
            }
            catch { /* storage blocked: lessons repeat, nothing breaks */ }
        }

        /// <summary>Queue a lesson if it has never been given. Safe to call every frame.</summary>
        public void Teach(string key)
        {
            if (_seen.Contains(key) || !Lines.ContainsKey(key) || _queue.Contains(key) || Showing == LineOf(key)) return;
            if (key == "keys" && Page.Touch) return;
            _queue.Enqueue(key);
        }

        public void Update(float dt, float matchSeconds)
        {
            if (_hold > 0)
            {
                _hold -= dt;
                if (_hold <= 0) Showing = null;
                return;
            }
            if (matchSeconds < Quiet || _queue.Count == 0) return;
            string k = _queue.Dequeue();
            _seen.Add(k);
            try
            {
                PlayerPrefs.SetString(Key, string.Join(",", _seen));
                PlayerPrefs.Save();
            }
            catch { /* best effort */ }
            Showing = LineOf(k);
            _hold = Mathf.Max(HoldSeconds, Showing.Length / ReadPerSecond);
        }

        /// <summary>Forget everything taught, so the next match teaches it all again.</summary>
        public void Reset()
        {
            _seen.Clear();
            _queue.Clear();
            try { PlayerPrefs.DeleteKey(Key); } catch { }
        }
    }
}
