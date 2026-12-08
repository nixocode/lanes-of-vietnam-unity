using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The picture over a man's shoulder (PLAN §12.109). Everything the game's look was set for, it was set for a camera
    /// 44 m off the near lane and well up, looking down on the lanes: the haze begins past the far lane, the sky is lifted
    /// to read behind the treeline at the top of the picture, the grade is a map's. At a man's shoulder the sky is a third
    /// of the picture and the far end of the track is 200 m off, so the same settings wash it out: a white sky over a
    /// grey distance. While the soldier's view is on (by <see cref="CameraRig.SoldierWeight"/>, which eases in and out
    /// with the crane between views) this:
    /// - brings the sky down half a stop, so its clouds have their shape against it;
    /// - starts the haze further off and thinner, so the track and the treeline along it hold their colour;
    /// - grades the picture a photographer's way for a figure in the foreground: a little more contrast and colour, a
    ///   darker edge (a depth of field that softened the far distance was tried and left off: the owner read it as lost
    ///   quality, 2026-12-08);
    /// - draws the far foliage sharp, not blurred as a canopy seen from above is (Foliage.shader's _LovSharp);
    /// - and does not draw a man whose body is right against the lens (one of his squad passing the camera), which was a
    ///   dark shape over a fifth of the picture, cut open by the near plane.
    /// Nothing here touches the battle view: with the weight at 0 every value is the one the scene set.
    /// </summary>
    public sealed class SoldierLook : MonoBehaviour
    {
        public CameraRig Rig;

        /// <summary>The sky, in stops, against the battle view's.</summary>
        public float SkyStops = -0.5f;
        /// <summary>The haze: where it begins (m from the camera), how fast it thickens, the most it reaches.</summary>
        public float HazeFrom = 120f, HazeDensity = 0.0022f, HazeMost = 0.42f;
        /// <summary>Where the far distance begins to soften, and where it is as soft as it gets (m).</summary>
        public float FocusFar = 70f, FocusFarEnd = 260f;
        /// <summary>The highest detail step (AutoQuality.Level) that keeps the depth of field: none, since the owner
        /// read the softened distance as lost quality (2026-12-08). Kept, off, should a nearer focus ever be wanted.</summary>
        public int DepthStep = -1;

        /// <summary>A man other than the one it is over, nearer the lens than this (m, from his chest), is not drawn while the view is on.</summary>
        public float NearestMan = 2.0f;

        private GameRoot _root;
        private readonly System.Collections.Generic.Dictionary<int, Renderer[]> _hidden = new System.Collections.Generic.Dictionary<int, Renderer[]>();
        private readonly System.Collections.Generic.List<int> _gone = new System.Collections.Generic.List<int>();
        private SkyLighting _sky;
        private Volume _volume;
        private DepthOfField _dof;
        private float _shown = -1f;
        private static readonly int HazeId = Shader.PropertyToID("_LovHaze");
        private static readonly int ScaleId = Shader.PropertyToID("_Scale");
        private static readonly int SharpId = Shader.PropertyToID("_LovSharp");

        private void Start()
        {
            _sky = FindAnyObjectByType<SkyLighting>();
            _root = FindAnyObjectByType<GameRoot>();
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var grade = profile.Add<ColorAdjustments>(true);
            grade.contrast.Override(16f);
            grade.saturation.Override(-2f);
            var edge = profile.Add<Vignette>(true);
            edge.intensity.Override(0.3f);
            edge.smoothness.Override(0.5f);
            _dof = profile.Add<DepthOfField>(true);
            _dof.mode.Override(DepthOfFieldMode.Gaussian);
            _dof.gaussianStart.Override(FocusFar);
            _dof.gaussianEnd.Override(FocusFarEnd);
            _dof.gaussianMaxRadius.Override(1.0f);
            _dof.highQualitySampling.Override(false);
            var go = new GameObject("soldier look");
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10f;
            _volume.sharedProfile = profile;
            _volume.weight = 0f;
        }

        private void LateUpdate()
        {
            float w = Rig != null ? Rig.SoldierWeight : 0f;
            bool deep = AutoQuality.Level <= DepthStep;
            if (_dof != null && _dof.active != deep) _dof.active = deep;
            HideNearMen(w > 0.5f);
            if (Mathf.Approximately(w, _shown)) return;
            _shown = w;
            if (_volume != null)
            {
                _volume.weight = w;
                _volume.enabled = w > 0.001f;
            }
            // The far foliage's blur (Foliage.shader's MipBias), made for a canopy seen from above, given up.
            Shader.SetGlobalFloat(SharpId, w);
            if (_sky == null) return;
            // From the battle view's values, which SkyLighting set and keeps: at weight 0 they are put back exactly.
            if (_sky.SkyMaterial != null) _sky.SkyMaterial.SetFloat(ScaleId, _sky.Scale * Mathf.Pow(2f, _sky.SkyStops + SkyStops * w));
            Shader.SetGlobalVector(HazeId, new Vector4(Mathf.Lerp(_sky.HazeFrom, HazeFrom, w), Mathf.Lerp(_sky.HazeDensity, HazeDensity, w),
                                                       Mathf.Lerp(_sky.HazeMost, HazeMost, w), _sky.HazeHigher));
        }

        // (Renderer.forceRenderingOff, which nothing else in the game sets: the figures' own switching of what they hold
        // and how far off they are drawn is left as it is, and a man let go of is drawn again exactly as he was.)
        private void HideNearMen(bool on)
        {
            _gone.Clear();
            var st = on && _root != null && _root.Driver != null ? _root.Driver.State : null;
            var cam = Rig != null ? Rig.Camera : null;
            if (st != null && cam != null)
            {
                var eye = cam.transform.position;
                float near2 = NearestMan * NearestMan;
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    bool close = false;
                    // (Never the man the camera is over: wheeled in to him, he is the picture. Unless the camera is at his own
                    // eye, down his sights: then his head and arms are inside the lens.)
                    bool eyeMan = m.Id == Rig.Soldier.Man;
                    if (eyeMan && m.Alive && Rig.Soldier.Controlling && Rig.Soldier.AdsWeight > 0.5f) close = true;
                    else if (m.Alive && !eyeMan)
                    {
                        var (x, z) = _root.ArmyView.Where(_root.Driver, m.Id);
                        var at = Coords.World(x, z, (float)_root.Ground.HeightAt(x, z) + (float)m.High + 1.0f);
                        close = (at - eye).sqrMagnitude < near2;
                    }
                    if (close && !_hidden.ContainsKey(m.Id))
                    {
                        var fig = _root.ArmyView.FigureOf(m.Id);
                        if (fig == null) continue;
                        var rs = fig.GetComponentsInChildren<Renderer>(true);
                        foreach (var r in rs) r.forceRenderingOff = true;
                        _hidden[m.Id] = rs;
                    }
                    else if (!close && _hidden.ContainsKey(m.Id)) _gone.Add(m.Id);
                }
            }
            else foreach (var id in _hidden.Keys) _gone.Add(id);
            foreach (var id in _gone)
            {
                foreach (var r in _hidden[id]) if (r != null) r.forceRenderingOff = false;
                _hidden.Remove(id);
            }
        }
    }
}
