using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// Light the scene from the sky it shows: the sun and the ambient come from
    /// the same HDRI as the sky (tools/blender/sky_bake.py), in the same units.
    ///
    /// The three.js build hand-derived its lighting from the tonemap curve up,
    /// and a sky and a light rig chosen separately never quite agree; here
    /// the sun's direction, colour and strength and the ambient's colour and
    /// strength are all measured off the one photograph.
    ///
    /// Units: a directional light of intensity I lights a surface facing it
    /// with albedo x I in URP, which is irradiance / pi. So the sun gets
    /// E_sun / pi, and each patch of sky adds L x dOmega / pi to the ambient
    /// spherical harmonics. One scene scale multiplies all three — sky, sun,
    /// ambient — so their ratios, which are what make it look like that day,
    /// never drift.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class SkyLighting : MonoBehaviour
    {
        public TextAsset SkyJson;
        public Light Sun;
        public Material SkyMaterial;

        /// <summary>The scene's light scale: sky radiance 1 becomes this many units.</summary>
        public float Scale = 2f;
        /// <summary>
        /// Stops on the visible sky alone, a graduated filter: the lighting keeps
        /// the photograph's units; only what the lens sees of the sky is lifted.
        /// </summary>
        public float SkyStops = 0.6f;
        /// <summary>Shares of the measured sun and sky. 1 is the photograph.</summary>
        [Range(0, 2)] public float SunShare = 1f;
        [Range(0, 2)] public float AmbientShare = 1f;
        /// <summary>
        /// The camera's white balance, as a photographer sets it: toward a grey
        /// card lying in this light. 0 leaves the sky's own 6550 K balance, under
        /// which the sun reads orange; 1 makes the card neutral, which turns
        /// the greens teal. Set by measurement (see the commit that added it).
        /// </summary>
        [Range(0, 1)] public float WhiteBalance = 0.6f;
        /// <summary>
        /// The sun warmer than the photograph's (PLAN §12.83): 0 is the photograph, 1 about the colour of a sun two hours
        /// from setting. The grey card the white balance aims at is taken under the photograph's own sun, so the balance
        /// does not take the warmth away again.
        /// </summary>
        [Range(-1, 1)] public float Warmth = 0f;
        /// <summary>
        /// The haze beyond the lanes (LOVHaze.hlsl): where it begins (m from the camera, which stands 44 m from the near
        /// lane: the far lane is clear), how fast it thickens (per m), the most it reaches, and how much thinner it is
        /// 30 m up. In the horizon's colour, as the fog is.
        /// </summary>
        public float HazeFrom = 55f, HazeDensity = 0.0045f;
        [Range(0, 1)] public float HazeMost = 0.65f, HazeHigher = 0.3f;
        /// <summary>How much of the sky's light catches a soldier's edge in the battle view (LOV/Soldier, PLAN §12.211).</summary>
        public static float Edge => CaptureSettings.Active != null && CaptureSettings.Active.Edge.HasValue ? CaptureSettings.Active.Edge.Value : EdgeUsual;
        public const float EdgeUsual = 0.35f;
        /// <summary>The post-processing volume whose colour filter carries the white balance.</summary>
        public Volume Post;
        /// <summary>
        /// The sky in what every lit surface reflects (PLAN §12.83): the same photograph as the light, at the ambient's
        /// share. With no probe baked, URP reflected Unity's own flat blue, which belongs to no sky, and under the lighter
        /// ambient of Day 3 every face in shade that looks up went navy with it (Rice Fields' bridge). The water holds its
        /// own sky (Water.shader) and does not read this.
        /// </summary>
        public bool ReflectSky = true;
        /// <summary>
        /// Night (MatchOptions.Night, PLAN §12.119): an operation fought in the dark is drawn by moonlight. The day's photograph
        /// stays the light's shape (where the sun is, how the sky falls off), so its shadows and its shading are the day's;
        /// what changes is how much of it there is (NightLight of the sun and the ambient, NightSkyStops on the sky the lens
        /// sees) and its colour (NightTint, a moonlit blue, on the light, the fog and the grade). Set by GameRoot from the
        /// operation's TimeOfDay, then Apply.
        /// </summary>
        public bool Night;
        /// <summary>
        /// Mist (MatchOptions.Mist, PLAN §12.151): an operation fought in a morning mist (The Razorback's) has the fog at
        /// MistDensity in place of the scene's (0.0035), and whiter by MistWhite: at 60 m 0.91 of a thing's own colour is left,
        /// at a hundred metres 0.76. (At 0.011 the first captures, 2026-12-16, were washed pale all over: LookMeter's
        /// darkest tones at L* 43 against 8; at 0.0065 and 0.3 white the third's east end was still flat grey, its brightest 53.) Set by GameRoot from the operation's Weather, then Apply.
        /// </summary>
        public bool Mist;
        public float MistDensity = 0.0052f;
        [Range(0, 1)] public float MistWhite = 0.22f;
        public Color MistColour = new Color(0.80f, 0.82f, 0.80f);
        /// <summary>
        /// In a mist the light comes from the whole sky, not the sun alone: the ambient times this. (The Razorback's soldier's
        /// view, 2026-12-16, in its bamboo and under its bunkers: L* p50 14.7 at 1, 20.6 at 1.5, 25.5 at 2; the battle view
        /// 44.5, 48.0, 51.1. A lower cliff moved neither: it is not what darkens the picture.)
        /// </summary>
        [Range(1, 3)] public float MistAmbient = 2f;
        private float _sceneFog = -1f;
        [Range(0, 1)] public float NightLight = 0.45f;
        public float NightSkyStops = -2f;
        public Color NightTint = new Color(0.62f, 0.74f, 1f);
        /// <summary>At night, the brightest the sky's photograph may be (radiance / k, as the sky shader reads it): its white
        /// cloud over Rice Fields' far bridge was the brightest thing on the screen (the Mac, 2026-12-08).</summary>
        public float NightSkyCap = 0.15f;
        /// <summary>The battle view's shade at night (LiftGammaGain's w), in place of Post.asset's (PLAN §12.211).</summary>
        public const float NightLift = -0.02f, NightGamma = 0.02f;
        /// <summary>For tools/capture.sh's refltest=1: the cube's upper half red and its lower half green, to see which way up it went.</summary>
        public static bool ReflectionTest;
        private Cubemap _reflection;

        [Serializable] private class Win { public float az0, az1, el0, el1; }
        [Serializable] private class SunInfo { public float azimuth, elevation; public float[] dir_to_sun; public float[] irradiance_rgb; }
        [Serializable] private class Grid { public int width, height; public float[] rgb; }
        [Serializable] private class Info { public float exposure_k; public Win window; public SunInfo sun; public Grid radiance_grid; }

        /// <summary>What was applied, for the log and the tests.</summary>
        public float SunIntensity { get; private set; }
        public Color HorizonLinear { get; private set; }
        public float ShCalibration { get; private set; }
        public bool ShDirectionTowardLight { get; private set; }
        /// <summary>An 18% grey card lying flat in this light, relative to its green.</summary>
        public Color GreyCard { get; private set; }

        private void Awake() => Apply();
        // (The cube is the scene's own, made at run time and kept out of the scene file: it goes with it.)
        private void OnDestroy() { if (_reflection != null) Destroy(_reflection); }

        public void Apply()
        {
            if (SkyJson == null) return;
            var info = JsonUtility.FromJson<Info>(SkyJson.text);
            float moon = Night ? NightLight : 1f;
            var tint = Night ? NightTint : Color.white;

            if (SkyMaterial != null)
            {
                SkyMaterial.SetFloat("_K", info.exposure_k);
                SkyMaterial.SetFloat("_Scale", Scale * Mathf.Pow(2f, SkyStops + (Night ? NightSkyStops : 0f)));
                SkyMaterial.SetFloat("_Night", Night ? 1f : 0f);
                SkyMaterial.SetFloat("_NightCap", NightSkyCap);
                SkyMaterial.SetColor("_NightTint", NightTint);
                SkyMaterial.SetVector("_WindowAz", new Vector4(info.window.az0, info.window.az1));
                SkyMaterial.SetVector("_WindowEl", new Vector4(info.window.el0, info.window.el1));
                RenderSettings.skybox = SkyMaterial;
            }

            // The sun.
            var toSun = new Vector3(info.sun.dir_to_sun[0], info.sun.dir_to_sun[1], info.sun.dir_to_sun[2]).normalized;
            var E = info.sun.irradiance_rgb;
            float lumE = 0.2126f * E[0] + 0.7152f * E[1] + 0.0722f * E[2];
            if (Sun != null)
            {
                Sun.transform.rotation = Quaternion.LookRotation(-toSun, Vector3.up);
                // Light.color is read as gamma-encoded and linearised before
                // use (as material colours are), so the measured linear colour
                // is handed over gamma-encoded. Uncorrected, the sun was 29%
                // too red and had half its blue. No colour temperature on top.
                Sun.useColorTemperature = false;
                var warm = new Color(E[0] / lumE * (1f + 0.22f * Warmth), E[1] / lumE * (1f + 0.02f * Warmth), E[2] / lumE * (1f - 0.30f * Warmth));
                float lw = 0.2126f * warm.r + 0.7152f * warm.g + 0.0722f * warm.b;
                Sun.color = (warm / lw * tint).gamma;
                SunIntensity = lumE / Mathf.PI * Scale * SunShare * moon;
                Sun.intensity = SunIntensity;
                RenderSettings.sun = Sun;
            }

            // The ambient: every patch of sky as a small light, summed by Unity's
            // own SH code — calibrated first, rather than trusting a reading of
            // its documentation for which way "direction" points or how its
            // intensity scales.
            Calibrate();
            var g = info.radiance_grid;
            var sh = new SphericalHarmonicsL2();
            float share = AmbientShare * (Mist ? MistAmbient : 1f);
            float dAz = 2 * Mathf.PI / g.width, dEl = Mathf.PI / g.height;
            for (int y = 0; y < g.height; y++)
            {
                float el = (90f - (y + 0.5f) * 180f / g.height) * Mathf.Deg2Rad;
                float dOmega = dAz * dEl * Mathf.Cos(el);
                for (int x = 0; x < g.width; x++)
                {
                    float az = (-180f + (x + 0.5f) * 360f / g.width) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az));
                    int i = (y * g.width + x) * 3;
                    var L = new Color(g.rgb[i], g.rgb[i + 1], g.rgb[i + 2]);   // stored as radiance, not / k
                    sh.AddDirectionalLight(ShDirectionTowardLight ? dir : -dir, L * tint,
                                           dOmega / Mathf.PI * Scale * share * ShCalibration * moon);
                }
            }
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = sh;
            if (ReflectSky) Reflection(g, Scale * share * moon);

            // The grey card: the ambient an upward face samples, plus the sun on it.
            var up = new Color[1];
            sh.Evaluate(new[] { Vector3.up }, up);
            var sunLinear = new Color(E[0] / lumE, E[1] / lumE, E[2] / lumE);
            // (At night the card is taken as by day, so the white balance stays the day's and the moon's blue is kept.)
            if (Night) up[0] = new Color(up[0].r / Mathf.Max(1e-4f, tint.r), up[0].g / Mathf.Max(1e-4f, tint.g), up[0].b / Mathf.Max(1e-4f, tint.b)) / moon;
            var card = up[0] + sunLinear * (lumE / Mathf.PI * Scale * SunShare) * Mathf.Max(0f, toSun.y);
            GreyCard = card / card.g;
            if (Post != null && Post.profile.TryGet<ColorAdjustments>(out var grade))
            {
                // Post.profile is a runtime copy: the asset is not touched.
                var filter = new Color(Mathf.Pow(1f / GreyCard.r, WhiteBalance), 1f, Mathf.Pow(1f / GreyCard.b, WhiteBalance));
                grade.colorFilter.Override(filter.gamma);    // read as gamma, like every colour
            }
            // The day's shade is pulled down for depth; by moonlight there is nothing under it to pull, and the men went into
            // the black with it. At night it is lifted instead (over a man's shoulder SoldierLook's own stands in for this).
            if (Night && Post != null && Post.profile.TryGet<LiftGammaGain>(out var shade))
            {
                shade.lift.Override(new Vector4(1, 1, 1, NightLift));
                shade.gamma.Override(new Vector4(1, 1, 1, NightGamma));
            }

            // Fog takes the colour of the horizon it is fading toward.
            HorizonLinear = Horizon(g, info.window) * Scale * moon * tint;
            RenderSettings.fogColor = HorizonLinear.gamma;
            if (_sceneFog < 0f) _sceneFog = RenderSettings.fogDensity;
            RenderSettings.fogDensity = Mist ? MistDensity : _sceneFog;
            if (Mist) RenderSettings.fogColor = Color.Lerp(HorizonLinear.gamma, MistColour * Mathf.Max(0.2f, moon), MistWhite);
            Shader.SetGlobalVector("_LovHaze", new Vector4(HazeFrom, HazeDensity, HazeMost, HazeHigher));
            Shader.SetGlobalFloat("_LovEdge", Edge);
            Shader.SetGlobalColor("_LovHazeColor", HorizonLinear);   // linear: the shader mixes in linear

            var win = SkyMaterial != null ? SkyMaterial.GetTexture("_Window") : null;
            Debug.Log($"[LOV] sky light: window {(win != null ? $"{win.width}x{win.height} {win.graphicsFormat}" : "none")}, sun {SunIntensity:F2} from az {info.sun.azimuth:F0} el {info.sun.elevation:F0}, "
                      + $"horizon {HorizonLinear}, SH calibration {ShCalibration:F3} (toward light: {ShDirectionTowardLight}), "
                      + $"grey card {GreyCard.r:F3}:1:{GreyCard.b:F3}, white balance {WhiteBalance:F2}");
        }

        /// <summary>
        /// A uniform sky of radiance 1 must evaluate to 1 at any normal, and a
        /// light from above must brighten an upward normal: find the factor and
        /// the sign that make both true.
        /// </summary>
        private void Calibrate()
        {
            var up = new SphericalHarmonicsL2();
            up.AddDirectionalLight(Vector3.up, Color.white, 1f);
            var dirs = new[] { Vector3.up, Vector3.down };
            var res = new Color[2];
            up.Evaluate(dirs, res);
            ShDirectionTowardLight = res[0].r > res[1].r;

            var uniform = new SphericalHarmonicsL2();
            const int n = 48;
            for (int y = 0; y < n; y++)
            {
                float el = (90f - (y + 0.5f) * 180f / n) * Mathf.Deg2Rad;
                float dOmega = (2 * Mathf.PI / (2 * n)) * (Mathf.PI / n) * Mathf.Cos(el);
                for (int x = 0; x < 2 * n; x++)
                {
                    float az = (-180f + (x + 0.5f) * 360f / (2 * n)) * Mathf.Deg2Rad;
                    var d = new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az));
                    uniform.AddDirectionalLight(ShDirectionTowardLight ? d : -d, Color.white, dOmega / Mathf.PI);
                }
            }
            var one = new Color[1];
            uniform.Evaluate(new[] { Vector3.up }, one);
            ShCalibration = one[0].r > 1e-6f ? 1f / one[0].r : 1f;
        }

        /// <summary>
        /// The sky's reflection as a cube, 32 texels a face, its mips box-filtered: a dull surface reads the smallest of
        /// them, which is near enough the blur of the sky a rough surface sees.
        /// </summary>
        private void Reflection(Grid g, float gain)
        {
            // (The test's cube larger, so that a dull surface's mip still has an upper half and a lower one.)
            int size = ReflectionTest ? 128 : 32;
            if (_reflection != null && _reflection.width != size) { Destroy(_reflection); _reflection = null; }
            if (_reflection == null)
                _reflection = new Cubemap(size, TextureFormat.RGBAHalf, true) { name = "LOV sky reflection", hideFlags = HideFlags.DontSave };
            var px = new Color[size * size];
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        // (The faces as the GPU lays them out, u across a face and v down it; SetPixels takes its rows from
                        // the bottom up, as a Texture2D's, which refltest=1 showed: up-facing roofs reflected the ground.)
                        float u = (x + 0.5f) / size * 2f - 1f, v = 1f - (y + 0.5f) / size * 2f;
                        var d = f switch
                        {
                            0 => new Vector3(1f, -v, -u),
                            1 => new Vector3(-1f, -v, u),
                            2 => new Vector3(u, 1f, v),
                            3 => new Vector3(u, -1f, -v),
                            4 => new Vector3(u, -v, 1f),
                            _ => new Vector3(-u, -v, -1f),
                        };
                        var c = ReflectionTest ? (d.y > 0f ? Color.red : Color.green) : Radiance(g, d.normalized) * gain;
                        c.a = 1f;
                        px[y * size + x] = c;
                    }
                _reflection.SetPixels(px, (CubemapFace)f);
            }
            _reflection.Apply(true);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = _reflection;
        }

        /// <summary>The photograph's radiance toward a direction, bilinear in its grid.</summary>
        private static Color Radiance(Grid g, Vector3 d)
        {
            float el = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg, az = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float fy = Mathf.Clamp((90f - el) * g.height / 180f - 0.5f, 0f, g.height - 1f), fx = (az + 180f) * g.width / 360f - 0.5f;
            int y0 = (int)fy, y1 = Mathf.Min(y0 + 1, g.height - 1), x0 = Mathf.FloorToInt(fx);
            float tx = fx - x0, ty = fy - y0;
            int xa = ((x0 % g.width) + g.width) % g.width, xb = (xa + 1) % g.width;
            Color At(int x, int y) { int i = (y * g.width + x) * 3; return new Color(g.rgb[i], g.rgb[i + 1], g.rgb[i + 2]); }
            return Color.Lerp(Color.Lerp(At(xa, y0), At(xb, y0), tx), Color.Lerp(At(xa, y1), At(xb, y1), tx), ty);
        }

        /// <summary>Mean radiance of the band just above the horizon, across the window.</summary>
        private static Color Horizon(Grid g, Win w)
        {
            Color sum = Color.black; int n = 0;
            for (int y = 0; y < g.height; y++)
            {
                float el = 90f - (y + 0.5f) * 180f / g.height;
                if (el < 0f || el > 6f) continue;
                for (int x = 0; x < g.width; x++)
                {
                    float az = -180f + (x + 0.5f) * 360f / g.width;
                    if (az < w.az0 || az > w.az1) continue;
                    int i = (y * g.width + x) * 3;
                    sum += new Color(g.rgb[i], g.rgb[i + 1], g.rgb[i + 2]); n++;
                }
            }
            return n > 0 ? sum / n : Color.grey;
        }
    }
}
