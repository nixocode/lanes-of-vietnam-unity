using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// One sheet of frames in an atlas of the fighting's effects: where it sits and
    /// how its frames are laid out, left to right and top to bottom.
    /// </summary>
    public readonly struct FxSheet
    {
        public readonly int Frames, Cols;
        /// <summary>Its last frame runs into its first: smoke that hangs, a flame that burns. Else it plays once and holds its last frame.</summary>
        public readonly bool Loops;
        private readonly float _u, _v, _w, _h, _pu, _pv;
        private readonly byte[] _filled;

        /// <summary>In pixels from the atlas's top left, as tools/art/fx_atlas.py lays them: a frame's place and size, the pitch to the next.</summary>
        public FxSheet(int x, int y, int w, int h, int px, int py, int cols, int frames, bool loops, int atlasW, int atlasH, byte[] filled = null)
        {
            _filled = filled;
            Frames = frames; Cols = cols; Loops = loops;
            // Half a texel in from the frame's edge, so that a filtered sample never reaches the frame beside it.
            _u = (x + 0.5f) / atlasW; _w = (w - 1f) / atlasW; _pu = (float)px / atlasW;
            _v = 1f - (y + h - 0.5f) / atlasH; _h = (h - 1f) / atlasH; _pv = (float)py / atlasH;
        }

        /// <summary>A frame's corners in the atlas: left, bottom, right, top.</summary>
        public Vector4 Rect(int frame)
        {
            frame = Loops ? (frame % Frames + Frames) % Frames : Mathf.Clamp(frame, 0, Frames - 1);
            float u = _u + frame % Cols * _pu, v = _v - frame / Cols * _pv;
            return new Vector4(u, v, u + _w, v + _h);
        }

        /// <summary>
        /// The part of a frame its smoke is in, and the next frame's with it (left, bottom, right, top, each 0 to 1 of the
        /// frame), or all of it where that was not measured. A third of a puff's square is clear, and was read for every
        /// pixel of every puff all the same (PLAN §12.181).
        /// </summary>
        public Vector4 Filled(int frame)
        {
            if (_filled == null) return new Vector4(0f, 0f, 1f, 1f);
            int f = 4 * (Loops ? (frame % Frames + Frames) % Frames : Mathf.Clamp(frame, 0, Frames - 1));
            return new Vector4(_filled[f], _filled[f + 1], _filled[f + 2], _filled[f + 3]) * 0.01f;
        }
    }

    /// <summary>
    /// The sheets in the two atlases CombatView draws from (Art/FX/, made by
    /// tools/art/fx_atlas.py from Unity Labs' CC0 flipbooks and, for napalm's fire and its smoke, frames baked in
    /// Blender; the numbers here are that script's SHEETS: change one, change the other).
    /// </summary>
    public static class FxSheets
    {
        private const int SmokeW = 2048, SmokeH = 4096, GlowW = 2048, GlowH = 2048;

        // Where the smoke is in each frame and the one after it, left, bottom, right and top, percent (tools/art/fx_filled.py;
        // before the sheets that take them: a static field is set in the order it is written).
        private static readonly byte[] WispFilled =
        {
            6,8,90,93, 7,9,89,93, 7,10,90,93, 7,10,90,93, 7,10,91,93, 8,12,91,93, 10,12,92,91, 11,12,92,91, 12,12,91,90, 13,13,92,90, 12,12,93,90,
            12,11,93,90, 13,10,94,90, 14,10,94,89, 14,10,94,89, 14,10,94,89, 15,10,94,90, 15,9,94,91, 16,8,93,91, 15,7,93,91, 14,7,93,91, 14,7,93,91,
            14,7,93,91, 14,7,93,91, 12,7,92,91, 12,8,93,91, 12,9,93,91, 12,9,93,91, 12,9,93,91, 11,10,93,91, 11,10,93,91, 11,10,94,91, 11,10,94,91,
            11,10,94,91, 11,10,94,91, 14,10,94,90, 14,9,94,89, 14,8,94,89, 12,8,94,88, 12,8,94,88, 11,7,93,87, 10,7,93,88, 10,7,93,89, 11,7,93,90,
            12,6,93,92, 12,5,93,92, 10,5,92,93, 10,5,92,93, 10,5,92,93, 10,5,92,94, 9,6,91,95, 8,6,90,95, 8,6,90,96, 7,6,89,96, 7,5,87,95, 7,5,87,95,
            7,6,87,95, 8,7,88,95, 7,7,89,94, 6,7,90,94, 6,7,90,93, 6,8,91,93, 6,8,91,93, 6,8,90,93
        };
        private static readonly byte[] DustFilled =
        {
            25,4,71,49, 22,3,75,52, 20,2,77,56, 18,1,80,59, 15,1,81,62, 13,1,83,64, 12,0,85,66, 12,0,87,68, 10,1,88,72, 9,1,89,74, 8,1,90,77,
            7,1,92,79, 6,2,93,81, 5,2,94,83, 5,2,94,85, 4,3,94,87, 3,3,96,88, 3,3,97,90, 4,3,99,92, 4,3,99,94, 4,4,99,96, 5,6,100,97, 5,6,100,98,
            7,8,100,100, 8,9,100,100
        };

        // fx_smoke.png: drawn over the scene.
        /// <summary>A burst of smoke with no fire in it, from nothing to its widest and thinning: dirt kicked up, a grenade's dust, a shell's earth.</summary>
        public static readonly FxSheet Dust = new FxSheet(2, 2, 200, 200, 204, 204, 5, 25, false, SmokeW, SmokeH, DustFilled);
        /// <summary>A ball of fire going to black smoke.</summary>
        public static readonly FxSheet Blast = new FxSheet(1026, 2, 200, 200, 204, 204, 5, 25, false, SmokeW, SmokeH);
        /// <summary>Smoke that hangs and turns over on itself: gun smoke, a shell's column, a smoke screen.</summary>
        public static readonly FxSheet Wisp = new FxSheet(0, 1024, 128, 128, 128, 128, 8, 64, true, SmokeW, SmokeH, WispFilled);
        /// <summary>A thin thread of smoke rising: off a hot barrel.</summary>
        public static readonly FxSheet Curl = new FxSheet(1024, 1024, 51, 128, 51, 128, 20, 80, true, SmokeW, SmokeH);
        /// <summary>Eight specks: four clods of earth (0 to 3), two round drops (4, 5), two drawn out (6, 7).</summary>
        public static readonly FxSheet Speck = new FxSheet(1024, 1536, 64, 64, 64, 64, 8, 8, false, SmokeW, SmokeH);
        /// <summary>A spent case: side on (0), and a little end on (1).</summary>
        public static readonly FxSheet Brass = new FxSheet(1536, 1536, 64, 64, 64, 64, 2, 2, false, SmokeW, SmokeH);
        /// <summary>Black smoke rolling up off burning napalm, a column of it, looping (baked in Blender: tools/blender/fire_bake.py).</summary>
        public static readonly FxSheet Column = new FxSheet(1, 2049, 254, 254, 256, 256, 8, 32, true, SmokeW, SmokeH);

        // fx_glow.png: added to the scene as light.
        /// <summary>The fire of <see cref="Blast"/>, without its smoke.</summary>
        public static readonly FxSheet Fire = new FxSheet(2, 2, 200, 200, 204, 204, 5, 25, false, GlowW, GlowH);
        /// <summary>A ball of flame, burning.</summary>
        public static readonly FxSheet Flame = new FxSheet(1024, 0, 128, 128, 128, 128, 8, 32, true, GlowW, GlowH);
        /// <summary>The gas out of a muzzle from the side, the muzzle at the left: four long and thin (0 to 3), four short and fat (4 to 7).</summary>
        public static readonly FxSheet Tongue = new FxSheet(1024, 512, 128, 64, 128, 64, 8, 8, false, GlowW, GlowH);
        /// <summary>The same down the barrel, or out through a flash hider's slots: a ball with three, four, five or six spikes (by its number, twice over).</summary>
        public static readonly FxSheet Star = new FxSheet(1024, 576, 128, 128, 128, 128, 8, 8, false, GlowW, GlowH);
        /// <summary>Napalm burning: flames two and three metres high from the fuel at the frame's foot, licking and rolling, looping (baked in Blender).</summary>
        public static readonly FxSheet Inferno = new FxSheet(1, 1025, 254, 254, 256, 256, 8, 32, true, GlowW, GlowH);
    }
}
