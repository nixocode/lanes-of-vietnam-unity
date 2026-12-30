using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The shade where things meet the ground (the owner, 2026-12-30: "see what would make the game look better";
    /// PLAN §12.210). Before it nothing darkened the ground round a sandbag wall, a bunker, a truck or the foot of a
    /// berm: the ground darkened only by its own small relief (Ground.shader's cavity) and a plant only at its root
    /// (Foliage.shader), so everything stood on the grass as if set down on a lawn.
    ///
    /// When a map is built, the ground and what stands on it (the cover, the dressing, the river's works) are drawn
    /// once from straight above into a small texture of heights, a texel a quarter of a metre, and read back. For every
    /// texel the horizon is looked for in eight directions out to <see cref="Reach"/>: how high the world round it
    /// rises over its ground, and so how much of the sky it can see (the cosine-weighted share, cos² of the horizon's
    /// height, averaged over the directions). That share is kept in a texture of one byte a texel, which the ground
    /// reads at each of its vertices (a pixel of it already reads all the textures a browser promises; Ground.shader):
    /// the sky's light on the ground times it (as a surface's occlusion is in URP), and a little of the sun's
    /// (<see cref="ToSun"/>), as URP's own screen-space occlusion does at its defaults.
    ///
    /// Nothing is done in a frame but that one read a vertex; nothing per man; no pass. The bake is the map's alone,
    /// built with it; a position wrecked or standing again bakes the ground round it again (<see cref="Changed"/>).
    ///
    /// Not baked: the plants (their cards seen from above are lines, and each shades its own root), what is drawn
    /// through alpha (wire, leaves), anything that moves (men, carriers, aircraft), and the country beyond the ground.
    /// Off with ?contact=0 in the address, or contact=0 in a capture; contact=0.6 draws it at that strength.
    /// </summary>
    public sealed class ContactShade : MonoBehaviour
    {
        /// <summary>Metres a texel.</summary>
        public const float Texel = 0.25f;
        /// <summary>How far round a point its horizon is looked for, metres.</summary>
        public const float Reach = 2.5f;
        /// <summary>What stands higher than this over the ground shades as if it were this high, metres: a truck's bed or
        /// a tower's platform is open to the sky from the side under it, which a height seen from above cannot know.</summary>
        public const float Tallest = 1.6f;
        /// <summary>A rise of less than this slope over the ground (about 6 degrees) is the ground's own lie, not shade.</summary>
        public const float Bias = 0.1f;
        /// <summary>How far beyond the map's ends (along x) the bake runs, metres: the base and its trucks stand past them.</summary>
        public const float Margin = 30f;
        /// <summary>The bake's near and far edges, sim z: the ground's near edge, and past the far lane into the jungle.</summary>
        public const double NearSimZ = GroundView.NearZ, FarSimZ = -40;
        /// <summary>Over the last this many metres to the bake's edge its shade fades out, so the edge is not a line.</summary>
        public const float EdgeFade = 2f;

        public const float StrengthUsual = 1f, ToSunUsual = 0.5f;
        private static float _strength = StrengthUsual, _toSun = ToSunUsual;
        /// <summary>How deep the shade is where it is deepest (1: the sky's light all gone there).</summary>
        public static float Strength
        {
            get { return _strength; }
            set { _strength = Mathf.Clamp01(value); Publish(); }
        }
        /// <summary>How much of the shade the sun's light takes too (0: the sky's light alone).</summary>
        public static float ToSun
        {
            get { return _toSun; }
            set { _toSun = Mathf.Clamp01(value); Publish(); }
        }

        private static bool _enabled = true, _asked;
        /// <summary>Drawn or not (the bake is kept either way).</summary>
        public static bool Enabled
        {
            get { return _enabled; }
            set { _enabled = value; Publish(); }
        }

        public static ContactShade Instance { get; private set; }

        private static readonly int ContactId = Shader.PropertyToID("_LovContact");
        private static readonly int RectId = Shader.PropertyToID("_LovContactRect");
        private static readonly int OnId = Shader.PropertyToID("_LovContactOn");
        private static readonly int TopDownVpId = Shader.PropertyToID("_LovTopDownVP");
        private static readonly int TopDownHeightId = Shader.PropertyToID("_LovTopDownHeight");

        // The eight directions the horizon is looked for in.
        private static readonly int[] Dx = { 1, 1, 0, -1, -1, -1, 0, 1 };
        private static readonly int[] Dz = { 0, 1, 1, 1, 0, -1, -1, -1 };
        private const int Block = 8;

        private Material _mat;
        private Texture2D _tex;
        private int _wait;
        private bool _baked;
        // The bake's corner (world x, z) and size in texels.
        private float _x0, _z0;
        private int _w, _h;
        // The heights' encoding: the lowest kept and the range, metres.
        private float _lowest, _range;
        // Per texel: the ground's height; the top of the ground or of what stands on it (no higher than Tallest over it).
        private float[] _ground, _top;
        // Per block of Block x Block texels: the highest top in it, and within two blocks of it.
        private float[] _blockTop, _blockNear;
        private int _bw, _bh;
        private byte[] _seen;
        private Rect _dirty;
        private bool _dirtyAny;
        private float _nextPart;
        public double BakeMs { get; private set; }

        /// <summary>A world has been built: bake its shade two frames on, when everything in it stands where it will.</summary>
        public static void Request(GameRoot root)
        {
            if (root == null) return;
            if (Instance == null)
            {
                Instance = root.GetComponent<ContactShade>();
                if (Instance == null) Instance = root.gameObject.AddComponent<ContactShade>();
            }
            AskAddress();
            Instance._wait = 2;
        }

        /// <summary>The world taken down: no shade until the next is baked.</summary>
        public static void Clear()
        {
            if (Instance == null) return;
            Instance._baked = false;
            Instance._dirtyAny = false;
            Instance._wait = 0;
            Publish();
        }

        /// <summary>Something on the ground within <paramref name="b"/> has come or gone: bake the ground round it again.</summary>
        public static void Changed(Bounds b)
        {
            var s = Instance;
            if (s == null || !s._baked) return;
            var r = Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
            if (!s._dirtyAny) s._dirty = r;
            else s._dirty = Rect.MinMaxRect(Mathf.Min(s._dirty.xMin, r.xMin), Mathf.Min(s._dirty.yMin, r.yMin),
                                            Mathf.Max(s._dirty.xMax, r.xMax), Mathf.Max(s._dirty.yMax, r.yMax));
            s._dirtyAny = true;
        }

        private static void AskAddress()
        {
            if (_asked) return;
            _asked = true;
            var p = PerfProbe.Param("contact");
            if (p != null && float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out float k))
            {
                if (k <= 0) _enabled = false;
                else _strength = Mathf.Min(1f, k);
            }
        }

        /// <summary>What the ground reads: the strength (0 off, or nothing baked) and the sun's share.</summary>
        private static void Publish()
        {
            bool on = _enabled && Instance != null && Instance._baked;
            Shader.SetGlobalVector(OnId, on ? new Vector4(_strength, _toSun, 0, 0) : Vector4.zero);
        }

        private void LateUpdate()
        {
            if (_wait > 0)
            {
                if (--_wait == 0) BakeAll();
                return;
            }
            if (_dirtyAny && _baked && Time.unscaledTime >= _nextPart)
            {
                _dirtyAny = false;
                _nextPart = Time.unscaledTime + 0.25f;
                BakePart(_dirty);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_tex != null) Destroy(_tex);
            if (_mat != null) Destroy(_mat);
            Shader.SetGlobalVector(OnId, Vector4.zero);
        }

        private bool Ready()
        {
            if (_mat != null) return true;
            var sh = Resources.Load<Shader>("Shaders/HeightFromAbove");
            if (sh == null || !sh.isSupported)
            {
                Debug.LogWarning("[LOV] contact shade: no HeightFromAbove shader; the ground is drawn without it");
                return false;
            }
            _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        private void BakeAll()
        {
            var root = GameRoot.Instance;
            _baked = false;
            Publish();
            if (root == null || root.WorldMap == null || root.GroundView == null || !Ready()) return;
            var t0 = Time.realtimeSinceStartupAsDouble;

            float half = (float)root.WorldMap.HalfLength + Margin;
            float zA = Coords.WorldZ(NearSimZ), zB = Coords.WorldZ(FarSimZ);
            _x0 = -half;
            _z0 = Mathf.Min(zA, zB);
            _w = Mathf.Clamp(Mathf.CeilToInt(2 * half / Texel), 16, 1024);
            _h = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(zB - zA) / Texel), 16, 1024);

            var ground = new List<(Renderer r, int sub)>();
            var stand = new List<(Renderer r, int sub)>();
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            var whole = Rect.MinMaxRect(_x0, _z0, _x0 + _w * Texel, _z0 + _h * Texel);
            Collect(root, whole, ground, stand, ref lo, ref hi);
            if (ground.Count == 0) return;
            _lowest = lo - 0.5f;
            _range = Mathf.Clamp(hi - lo + 1f, 4f, 200f);

            _ground = Heights(ground, 0, 0, _w, _h);
            var tops = Heights(stand, 0, 0, _w, _h);
            int n = _w * _h;
            _top = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (float.IsNegativeInfinity(_ground[i])) _ground[i] = _lowest;
                _top[i] = Top(_ground[i], tops[i]);
            }
            _bw = (_w + Block - 1) / Block;
            _bh = (_h + Block - 1) / Block;
            _blockTop = new float[_bw * _bh];
            _blockNear = new float[_bw * _bh];
            Blocks();
            _seen = new byte[n];
            Shade(0, 0, _w, _h);
            Upload();
            _baked = true;
            Publish();
            BakeMs = (Time.realtimeSinceStartupAsDouble - t0) * 1000;
            Debug.Log($"[LOV] contact shade: {_w}x{_h} texels, {ground.Count} ground and {stand.Count} standing draws, "
                      + $"heights {_lowest:F1} to {_lowest + _range:F1} m, {BakeMs:F0} ms");
        }

        /// <summary>The ground round <paramref name="world"/> (x and z) again: what stands there drawn from above anew, and the
        /// shade within reach of it.</summary>
        private void BakePart(Rect world)
        {
            var root = GameRoot.Instance;
            if (root == null || _ground == null || !Ready()) return;
            int ix0 = Mathf.Clamp(Mathf.FloorToInt((world.xMin - _x0) / Texel) - 1, 0, _w);
            int iz0 = Mathf.Clamp(Mathf.FloorToInt((world.yMin - _z0) / Texel) - 1, 0, _h);
            int ix1 = Mathf.Clamp(Mathf.CeilToInt((world.xMax - _x0) / Texel) + 1, 0, _w);
            int iz1 = Mathf.Clamp(Mathf.CeilToInt((world.yMax - _z0) / Texel) + 1, 0, _h);
            if (ix1 <= ix0 || iz1 <= iz0) return;
            var t0 = Time.realtimeSinceStartupAsDouble;
            var ground = new List<(Renderer r, int sub)>();
            var stand = new List<(Renderer r, int sub)>();
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            var part = Rect.MinMaxRect(_x0 + ix0 * Texel, _z0 + iz0 * Texel, _x0 + ix1 * Texel, _z0 + iz1 * Texel);
            Collect(root, part, ground, stand, ref lo, ref hi);
            int pw = ix1 - ix0, ph = iz1 - iz0;
            var tops = Heights(stand, ix0, iz0, pw, ph);
            for (int z = 0; z < ph; z++)
                for (int x = 0; x < pw; x++)
                {
                    int i = (iz0 + z) * _w + ix0 + x;
                    _top[i] = Top(_ground[i], tops[z * pw + x]);
                }
            Blocks();
            int steps = Mathf.CeilToInt(Reach / Texel);
            Shade(Mathf.Max(0, ix0 - steps), Mathf.Max(0, iz0 - steps), Mathf.Min(_w, ix1 + steps), Mathf.Min(_h, iz1 + steps));
            Upload();
            Debug.Log($"[LOV] contact shade again round x {world.center.x:F0} z {world.center.y:F0}: {pw}x{ph} texels, "
                      + $"{(Time.realtimeSinceStartupAsDouble - t0) * 1000:F1} ms");
        }

        private static float Top(float ground, float drawn)
            => drawn > ground ? Mathf.Min(drawn, ground + Tallest) : ground;

        /// <summary>
        /// What is drawn from above: the ground's own renderers, and what stands on it under the world's views (the cover,
        /// the dressing, the river's works). Not the plants, nor anything drawn through alpha or by the project's own
        /// effects shaders, nor what has nothing within <paramref name="area"/>'s reach.
        /// </summary>
        private void Collect(GameRoot root, Rect area, List<(Renderer r, int sub)> ground, List<(Renderer r, int sub)> stand,
                             ref float lo, ref float hi)
        {
            var views = new Component[] { root.GroundView, root.CoverView, root.Dressing, root.River };
            foreach (var view in views)
            {
                if (view == null) continue;
                foreach (var r in view.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (!r.enabled) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var b = r.bounds;
                    if (b.max.x < area.xMin - Reach || b.min.x > area.xMax + Reach
                        || b.max.z < area.yMin - Reach || b.min.z > area.yMax + Reach) continue;
                    var mats = r.sharedMaterials;
                    if (mats.Length == 0) continue;
                    int subs = mf.sharedMesh.subMeshCount;
                    for (int s = 0; s < subs; s++)
                    {
                        int kind = KindOf(mats[Mathf.Min(s, mats.Length - 1)]);
                        if (kind < 0) continue;
                        (kind == 0 ? ground : stand).Add((r, s));
                        lo = Mathf.Min(lo, b.min.y);
                        hi = Mathf.Max(hi, b.max.y);
                    }
                }
            }
        }

        /// <summary>0 the ground, 1 something standing on it, -1 not drawn from above.</summary>
        private static int KindOf(Material m)
        {
            if (m == null || m.shader == null) return -1;
            string name = m.shader.name;
            if (name == "LOV/Ground") return 0;
            if (name.StartsWith("LOV/") || name.StartsWith("Hidden/") || name.StartsWith("UI/") || name.StartsWith("Sprites/")
                || name.Contains("Particles")) return -1;
            if (m.renderQueue >= (int)RenderQueue.AlphaTest) return -1;
            // (A material made in code with its alpha clipped or see-through may keep the opaque queue.)
            if (m.IsKeywordEnabled("_ALPHATEST_ON") || m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")) return -1;
            if (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f) return -1;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return -1;
            return 1;
        }

        /// <summary>
        /// The height of the highest surface over each texel of the window (ix0, iz0, w, h) of the bake, drawn from
        /// above; negative infinity where nothing was drawn.
        /// </summary>
        private float[] Heights(List<(Renderer r, int sub)> draws, int ix0, int iz0, int w, int h)
        {
            var heights = new float[w * h];
            if (draws.Count == 0)
            {
                for (int i = 0; i < heights.Length; i++) heights[i] = float.NegativeInfinity;
                return heights;
            }
            float x0 = _x0 + ix0 * Texel, z0 = _z0 + iz0 * Texel;
            float sx = w * Texel, sz = h * Texel;
            float top = _lowest + _range + 1f;
            // An eye over the window's middle looking straight down, its up along world +z, so that the texture's rows
            // run along +z from its bottom row and its columns along +x (Unity's view space looks along its -z).
            var eye = Matrix4x4.TRS(new Vector3(x0 + sx * 0.5f, top, z0 + sz * 0.5f),
                                    Quaternion.LookRotation(Vector3.down, Vector3.forward), Vector3.one);
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * eye.inverse;
            var proj = Matrix4x4.Ortho(-sx * 0.5f, sx * 0.5f, -sz * 0.5f, sz * 0.5f, 0f, top - _lowest + 1f);
            var vp = GL.GetGPUProjectionMatrix(proj, true) * view;

            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            rt.filterMode = FilterMode.Point;
            var cmd = new CommandBuffer { name = "LOV contact shade" };
            cmd.SetRenderTarget(rt);
            cmd.ClearRenderTarget(true, true, Color.clear);
            cmd.SetGlobalMatrix(TopDownVpId, vp);
            cmd.SetGlobalVector(TopDownHeightId, new Vector4(_lowest, 1f / _range, 0, 0));
            foreach (var d in draws) cmd.DrawRenderer(d.r, _mat, d.sub, 0);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();

            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            read.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var px = read.GetPixels32();
            Destroy(read);
            float unit = _range / 255f;
            for (int i = 0; i < px.Length && i < heights.Length; i++)
                heights[i] = px[i].a == 0 ? float.NegativeInfinity : _lowest + (px[i].r + px[i].g / 255f) * unit;
            return heights;
        }

        /// <summary>Each block's highest top, and the highest within two blocks of it (Reach in texels is under 2 blocks).</summary>
        private void Blocks()
        {
            for (int i = 0; i < _blockTop.Length; i++) _blockTop[i] = float.NegativeInfinity;
            for (int z = 0; z < _h; z++)
            {
                int bz = z / Block;
                for (int x = 0; x < _w; x++)
                {
                    int b = bz * _bw + x / Block;
                    float t = _top[z * _w + x];
                    if (t > _blockTop[b]) _blockTop[b] = t;
                }
            }
            for (int bz = 0; bz < _bh; bz++)
                for (int bx = 0; bx < _bw; bx++)
                {
                    float m = float.NegativeInfinity;
                    for (int j = Mathf.Max(0, bz - 2); j <= Mathf.Min(_bh - 1, bz + 2); j++)
                        for (int k = Mathf.Max(0, bx - 2); k <= Mathf.Min(_bw - 1, bx + 2); k++)
                            m = Mathf.Max(m, _blockTop[j * _bw + k]);
                    _blockNear[bz * _bw + bx] = m;
                }
        }

        /// <summary>The share of the sky each texel of the window [x0, x1) x [z0, z1) sees, into <see cref="_seen"/>.</summary>
        private void Shade(int x0, int z0, int x1, int z1)
        {
            int steps = Mathf.CeilToInt(Reach / Texel);
            int stepsDiag = Mathf.FloorToInt(Reach / (Texel * 1.41421356f));
            for (int z = z0; z < z1; z++)
                for (int x = x0; x < x1; x++)
                {
                    int i = z * _w + x;
                    float g = _ground[i];
                    float seen = 1f;
                    // Nothing within reach stands above this ground by more than a few centimetres: open sky.
                    if (_blockNear[(z / Block) * _bw + x / Block] - g > 0.05f)
                    {
                        float sum = 0;
                        for (int k = 0; k < 8; k++)
                        {
                            int dx = Dx[k], dz = Dz[k];
                            bool diag = dx != 0 && dz != 0;
                            float step = diag ? Texel * 1.41421356f : Texel;
                            int far = diag ? stepsDiag : steps;
                            float best = 0;
                            int qx = x, qz = z;
                            for (int s = 1; s <= far; s++)
                            {
                                qx += dx; qz += dz;
                                if (qx < 0 || qz < 0 || qx >= _w || qz >= _h) break;
                                float e = (_top[qz * _w + qx] - g) / (s * step) - Bias;
                                if (e > best) best = e;
                            }
                            // The sky that way, weighted as a level surface sees it: cos² of the horizon's height.
                            sum += 1f / (1f + best * best);
                        }
                        seen = sum / 8f;
                    }
                    float edge = Mathf.Min(Mathf.Min(x, _w - 1 - x), Mathf.Min(z, _h - 1 - z)) * Texel;
                    seen = Mathf.Lerp(1f, seen, Mathf.Clamp01(edge / EdgeFade));
                    _seen[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(seen * 255f), 0, 255);
                }
        }

        private void Upload()
        {
            if (_tex == null || _tex.width != _w || _tex.height != _h)
            {
                if (_tex != null) Destroy(_tex);
                _tex = new Texture2D(_w, _h, TextureFormat.R8, false, true)
                {
                    name = "LOV contact shade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                };
            }
            _tex.SetPixelData(_seen, 0);
            _tex.Apply(false, false);
            Shader.SetGlobalTexture(ContactId, _tex);
            Shader.SetGlobalVector(RectId, new Vector4(_x0, _z0, 1f / (_w * Texel), 1f / (_h * Texel)));
        }

        /// <summary>The share of the sky the ground sees at world (x, z), 0 to 1, as baked (1 where nothing is): for the tests.</summary>
        public float SeenAt(float x, float z)
        {
            if (!_baked) return 1f;
            int ix = Mathf.FloorToInt((x - _x0) / Texel), iz = Mathf.FloorToInt((z - _z0) / Texel);
            if (ix < 0 || iz < 0 || ix >= _w || iz >= _h) return 1f;
            return _seen[iz * _w + ix] / 255f;
        }

        public bool Baked => _baked;
    }
}
