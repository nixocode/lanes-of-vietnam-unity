using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// Where along the line the fighting is, for the camera that follows it (the owner, 2026-12-04: "we also need a
    /// moving camera that tracks where the action is"). Every shot, every man killed, every grenade, shell and bomb is
    /// added where it happened, into two-metre bins along the line, and what is in them dies away by half every
    /// <see cref="HalfLife"/> seconds of the match. The fight is the place where that, spread over a view's width, is
    /// most.
    ///
    /// The camera is not handed every new most. It keeps to the fight it is on, and follows it as it moves, until
    /// another is <see cref="Switch"/> times as hot or its own has gone quiet: two fights of a size are watched one at
    /// a time, not swung between. Nothing at all going on, it stays where it is.
    ///
    /// It reads the simulation's events and nothing else, and decides nothing in the match.
    /// </summary>
    public sealed class FightWatch
    {
        /// <summary>Metres a bin covers; seconds of match time over which a bin's heat halves.</summary>
        public const float Bin = 2f, HalfLife = 4f;
        /// <summary>The fight's width, metres either side (a Gaussian's): about a third of the battle view's.</summary>
        public const float Spread = 9f;
        /// <summary>How much hotter another fight must be to take the camera from the one it is on.</summary>
        public const float Switch = 1.8f;
        /// <summary>Below this the line is quiet: about two shots' worth, not long ago.</summary>
        public const float Quiet = 1.5f;
        /// <summary>How far, either way, the fight the camera is on is looked for again as it moves.</summary>
        public const float Reach = 14f;
        /// <summary>Seconds of match time between looks.</summary>
        public const float Every = 0.5f;

        private readonly float _from;
        private readonly float[] _heat, _spread;
        private SimState _of;
        private int _cursor;
        private float _at = -1f, _lookedAt = -1f;

        /// <summary>The middle of the fight the camera is on, along the line, or null before there is one.</summary>
        public float? Fight { get; private set; }

        /// <summary>A watch over the line from -<paramref name="half"/> to +<paramref name="half"/> metres.</summary>
        public FightWatch(float half)
        {
            _from = -half;
            int n = Mathf.CeilToInt(2f * half / Bin) + 1;
            _heat = new float[n];
            _spread = new float[n];
        }

        /// <summary>Read what has happened since the last call (a new match: forget the last one's).</summary>
        public void Feed(SimState st)
        {
            if (!ReferenceEquals(st, _of) || _cursor > st.Events.Count)
            {
                System.Array.Clear(_heat, 0, _heat.Length);
                _of = st; _cursor = 0; _at = -1f; _lookedAt = -1f; Fight = null;
            }
            float now = (float)(st.Tick * Tune.Dt);
            if (_at >= 0f && now > _at)
            {
                float keep = Mathf.Pow(0.5f, (now - _at) / HalfLife);
                for (int i = 0; i < _heat.Length; i++) _heat[i] *= keep;
            }
            _at = now;
            for (; _cursor < st.Events.Count; _cursor++)
            {
                var e = st.Events[_cursor];
                float w = 0f;
                double? x = e.X;
                switch (e.Kind)
                {
                    case EventKind.Fire: w = 1f + 0.15f * Mathf.Min(e.Rounds, 10); x ??= ManX(st, e.Id); break;
                    case EventKind.Kill: w = 5f; x ??= ManX(st, e.Id); break;
                    case EventKind.Melee: w = 4f; x ??= ManX(st, e.Id); break;
                    case EventKind.GrenadeBlast: w = 3f; break;
                    case EventKind.Shell: w = 4f; break;
                    case EventKind.FirstContact: w = 3f; x ??= ManX(st, e.Id); break;
                }
                if (w <= 0f || !x.HasValue) continue;
                int b = Mathf.RoundToInt(((float)x.Value - _from) / Bin);
                if (b >= 0 && b < _heat.Length) _heat[b] += w;
            }
            if (_lookedAt >= 0f && now - _lookedAt < Every) return;
            _lookedAt = now;
            Look();
        }

        /// <summary>The heat a view's width around x holds (what the choice is made on).</summary>
        public float At(float x)
        {
            int b = Mathf.Clamp(Mathf.RoundToInt((x - _from) / Bin), 0, _spread.Length - 1);
            return _spread[b];
        }

        private static double? ManX(SimState st, int id) => id >= 0 && id < st.Men.Count ? st.Men[id].X : (double?)null;

        private void Look()
        {
            // Spread over the fight's width.
            int r = Mathf.CeilToInt(2.5f * Spread / Bin);
            float best = 0f; int bestAt = -1;
            for (int i = 0; i < _heat.Length; i++)
            {
                float s = 0f;
                for (int k = Mathf.Max(0, i - r); k <= Mathf.Min(_heat.Length - 1, i + r); k++)
                {
                    float d = (k - i) * Bin / Spread;
                    s += _heat[k] * Mathf.Exp(-0.5f * d * d);
                }
                _spread[i] = s;
                if (s > best) { best = s; bestAt = i; }
            }
            if (bestAt < 0 || best < Quiet) return;          // quiet: stay where it is
            float hottest = _from + bestAt * Bin;
            if (!Fight.HasValue) { Fight = hottest; return; }
            // The fight it is on, followed as it moves: the hottest place within Reach of where it was.
            int at = Mathf.RoundToInt((Fight.Value - _from) / Bin), reach = Mathf.CeilToInt(Reach / Bin);
            int here = at; float hereHeat = -1f;
            for (int i = Mathf.Max(0, at - reach); i <= Mathf.Min(_spread.Length - 1, at + reach); i++)
                if (_spread[i] > hereHeat) { hereHeat = _spread[i]; here = i; }
            // Another fight, much hotter, or this one gone quiet: that one.
            if (best > Switch * hereHeat || hereHeat < Quiet) Fight = hottest;
            else Fight = _from + here * Bin;
        }
    }
}
