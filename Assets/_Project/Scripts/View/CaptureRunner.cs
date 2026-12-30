using System.Collections;
using System.Globalization;
using System.IO;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// Renders the frozen frame <see cref="CaptureSettings.Active"/> describes
    /// and writes it to disk, with the render counters beside it.
    ///
    /// Several warm-up frames are rendered and thrown away first so anything
    /// temporal has converged — TAA history above all. With
    /// <see cref="CaptureSettings.Frames"/> above one, consecutive frames of
    /// the same frozen scene are kept: the difference between them is the
    /// flicker measurement, and a still scene with everything off must
    /// difference to zero or the instrument is broken (PLAN §9 finding 1).
    ///
    /// Every frame is rendered by explicit request, one per frame, with the
    /// camera otherwise disabled. Headless play mode has no Game view, so
    /// nothing renders on its own and <see cref="WaitForEndOfFrame"/> never
    /// returns — the first version waited on it for 300 s and wrote nothing.
    /// </summary>
    public sealed class CaptureRunner : MonoBehaviour
    {
        /// <summary>Set when the capture has been written. The harness waits on it.</summary>
        public static bool Done;
        public static string Error;

        private IEnumerator Start()
        {
            Done = false;
            Error = null;
            var cap = CaptureSettings.Active;
            var root = GameRoot.Instance;
            var cam = root.CameraRig.Camera;
            var rt = new RenderTexture(cap.Width, cap.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "capture", antiAliasing = 1,
            };
            rt.Create();
            cam.targetTexture = rt;
            cam.aspect = (float)cap.Width / cap.Height;
            cam.enabled = false;
            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData != null)
            {
                camData.antialiasing = cap.Aa switch
                {
                    "none" => AntialiasingMode.None,
                    "taa" => AntialiasingMode.TemporalAntiAliasing,
                    "fxaa" => AntialiasingMode.FastApproximateAntialiasing,
                    _ => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                };
                if (cap.NoPost) camData.renderPostProcessing = false;
                if (cap.Taa != null)
                {
                    var taa = camData.taaSettings;
                    taa.baseBlendFactor = cap.Taa[0];
                    taa.varianceClampScale = cap.Taa[1];
                    if (cap.Taa.Length > 2) taa.jitterScale = cap.Taa[2];
                    if (cap.Taa.Length > 3) taa.quality = (TemporalAAQuality)(int)cap.Taa[3];
                    camData.taaSettings = taa;
                }
            }
            if (cap.PlantBias >= 0)
            {
                var dress = FindAnyObjectByType<WorldDressing>();
                if (dress != null)
                    foreach (var r in dress.GetComponentsInChildren<MeshRenderer>())
                        if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_MipBias"))
                        {
                            var b = r.sharedMaterial.GetVector("_MipBias");
                            r.material.SetVector("_MipBias", new Vector4(b.x, cap.PlantBias, b.z, b.w));
                        }
            }
            // (Set either way: the picture before this one, in the same run, may have had it off.)
            ContactShade.Enabled = !cap.Contact.HasValue || cap.Contact.Value > 0;
            ContactShade.Strength = cap.Contact.HasValue && cap.Contact.Value > 0 ? cap.Contact.Value : ContactShade.StrengthUsual;
            ContactShade.ToSun = cap.ContactSun ?? ContactShade.ToSunUsual;
            if (cap.GroundDebug != 0 || cap.GroundGrad > 0)
            {
                // Renderer.material makes a per-renderer copy: the asset is not touched.
                var gv = FindAnyObjectByType<GroundView>();
                if (gv != null)
                    foreach (var r in gv.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (cap.GroundDebug != 0) r.material.SetFloat("_DebugView", cap.GroundDebug);
                        if (cap.GroundGrad > 0) r.material.SetFloat("_GradScale", cap.GroundGrad);
                    }
            }
            if (cap.SunShare.HasValue || cap.AmbShare.HasValue || cap.Warm.HasValue || cap.Haze != null || cap.NoSkyReflection || SkyLighting.ReflectionTest)
            {
                var light = FindAnyObjectByType<SkyLighting>();
                if (light != null)
                {
                    if (cap.SunShare.HasValue) light.SunShare = cap.SunShare.Value;
                    if (cap.AmbShare.HasValue) light.AmbientShare = cap.AmbShare.Value;
                    if (cap.Warm.HasValue) light.Warmth = cap.Warm.Value;
                    if (cap.NoSkyReflection)
                    {
                        light.ReflectSky = false;
                        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                    }
                    if (cap.Haze != null) { light.HazeFrom = cap.Haze[0]; light.HazeDensity = cap.Haze[1]; light.HazeMost = cap.Haze[2]; }
                    light.Apply();
                }
            }
            if (cap.Lgg != null)
            {
                var vol = FindAnyObjectByType<Volume>();
                if (vol != null)
                {
                    if (!vol.profile.TryGet<LiftGammaGain>(out var lgg)) lgg = vol.profile.Add<LiftGammaGain>(true);
                    lgg.lift.Override(new Vector4(1, 1, 1, cap.Lgg[0]));
                    lgg.gamma.Override(new Vector4(1, 1, 1, cap.Lgg[1]));
                    lgg.gain.Override(new Vector4(1, 1, 1, cap.Lgg[2]));
                }
            }
            ArmyView.WearKit = cap.Wear;
            if (cap.Fog.HasValue) RenderSettings.fogDensity = cap.Fog.Value;
            if (cap.FogFrom.HasValue && cap.FogTo.HasValue)
            {
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance = cap.FogFrom.Value;
                RenderSettings.fogEndDistance = cap.FogTo.Value;
            }
            if (cap.SkyEv.HasValue && RenderSettings.skybox != null)
            {
                // RenderSettings.skybox is the scene's material asset: copy it, never write the asset.
                var sky = new Material(RenderSettings.skybox);
                sky.SetFloat("_Scale", sky.GetFloat("_Scale") * Mathf.Pow(2f, cap.SkyEv.Value));
                RenderSettings.skybox = sky;
            }
            if (cap.Sat.HasValue)
            {
                var vol = FindAnyObjectByType<Volume>();
                if (vol != null && vol.profile.TryGet<ColorAdjustments>(out var ca)) ca.saturation.Override(cap.Sat.Value);
            }
            if (cap.Ev.HasValue || cap.Tint != null || cap.Tone != null)
            {
                // vol.profile is a play-mode copy: the asset is not touched.
                var vol = FindAnyObjectByType<Volume>();
                if (vol != null && vol.profile.TryGet<ColorAdjustments>(out var col))
                {
                    if (cap.Ev.HasValue) col.postExposure.Override(cap.Ev.Value);
                    if (cap.Tint != null) col.colorFilter.Override(new Color(cap.Tint[0], cap.Tint[1], cap.Tint[2]).gamma);
                }
                if (vol != null && cap.Tone != null && vol.profile.TryGet<Tonemapping>(out var tone))
                    tone.mode.Override(cap.Tone == "neutral" ? TonemappingMode.Neutral : TonemappingMode.ACES);
            }
            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (!RenderPipeline.SupportsRenderRequest(cam, request))
            {
                Error = "the render pipeline refuses a StandardRequest for this camera";
                Done = true;
                yield break;
            }
            if (!string.IsNullOrEmpty(cap.Portraits) || !string.IsNullOrEmpty(cap.Grips) || !string.IsNullOrEmpty(cap.Reloads))
            {
                if (!string.IsNullOrEmpty(cap.Portraits)) yield return Portraiture.Render(FindAnyObjectByType<ArmyView>(), cam, cap.Portraits);
                else if (!string.IsNullOrEmpty(cap.Grips)) yield return Portraiture.Grips(FindAnyObjectByType<ArmyView>(), cam, cap.Grips);
                else yield return Portraiture.Reloads(FindAnyObjectByType<ArmyView>(), cam, cap.Reloads);
                cam.targetTexture = null;
                cam.enabled = true;
                rt.Release();
                Done = true;
                yield break;
            }

            var cmd = FindAnyObjectByType<Commander>();
            if (cmd != null && cap.Select == -2) cmd.Cycle();
            else if (cmd != null && cap.Select >= 0) cmd.SelectSquad(cap.Select);
            if (cap.SquadThrow >= 0)
            {
                // On until a squad's own smoke is down, then the glasses on it.
                var sim = root.Driver.State;
                Area thrown = null;
                for (int i = 0; i < 8000 && !sim.Over && thrown == null; i++)
                {
                    root.Driver.FastForward(1);
                    thrown = sim.Areas.Find(a => a.Kind == AreaKind.Smoke && a.Radius == Tune.SquadSmokeRadius && a.Ticks == Tune.SquadSmokeTicks - 1);
                }
                if (thrown != null)
                {
                    root.Driver.FastForward(cap.SquadThrow);
                    root.CameraRig.Focus((float)thrown.X, instant: true);
                    yield return null;
                    var vp = cam.WorldToViewportPoint(Coords.World(thrown.X, thrown.Z, (float)root.Ground.HeightAt(thrown.X, thrown.Z) + 1f));
                    cap.Glasses = new[] { vp.x, vp.y };
                    Debug.Log($"[LOV] capture: a squad's smoke at {thrown.X:F1},{thrown.Z:F1}, tick {sim.Tick}");
                }
            }
            if (cap.TowerFall >= 0)
            {
                // Its squad up on it first, if one was sent (a few seconds at most), then the burst that brings it down,
                // then on to the moment asked for, and the glasses on it half way up.
                var sim = root.Driver.State;
                for (int i = 0; i < 1200 && !sim.Over; i++)
                {
                    int up = 0, going = 0;
                    foreach (var m in sim.Men)
                    {
                        if (!m.Alive || m.Squad < 0 || sim.Squads[m.Squad].Post != 0) continue;
                        going++;
                        if (Vantage.Up(m)) up++;
                    }
                    if (going == 0 && i > 100 || going > 0 && up == going) break;
                    root.Driver.FastForward(1);
                }
                // (A few frames drawn first: the men up there are drawn up there before it goes, as in a game.)
                for (int i = 0; i < 4; i++) yield return null;
                int upThere = sim.Men.FindAll(m => m.Alive && m.High > 0).Count;
                bool fell = TowerView.Bring(sim, cap.TowerFrom, cap.TowerBuckle < 0 ? (bool?)null : cap.TowerBuckle == 1);
                int went = sim.Events.FindLastIndex(e => e.Kind == EventKind.Collapsed);
                if (went >= 0 && (cap.TowerSeed >= 0 || cap.TowerWay.HasValue))
                {
                    // (Its dice and its way as asked, still breaking or not as asked.)
                    var ev = sim.Events[went];
                    if (cap.TowerSeed >= 0) ev.Rounds = cap.TowerSeed;
                    if (cap.TowerWay.HasValue) ev.Amount = cap.TowerWay.Value;
                    if (cap.TowerBuckle >= 0) while (TowerView.Fall.Buckles(ev.Rounds) != (cap.TowerBuckle == 1)) ev.Rounds++;
                    sim.Events[went] = ev;
                }
                if (went >= 0 && root.Dressing != null)
                {
                    var f = new TowerView.Fall(sim.Events[went], root.Dressing, root.Ground);
                    Debug.Log($"[LOV] capture: {upThere} men up when it went; it {(f.Buckle ? $"breaks at {f.Break:F1} m and" : "")} goes over at {sim.Events[went].Amount:F0} degrees, strikes at {f.Hits:F2} s, "
                              + $"lies at {f.Down * Mathf.Rad2Deg:F0} degrees, turned {f.Twist:F0}; roof {(f.RoofOff ? $"off at {f.RoofAt * Mathf.Rad2Deg:F0}" : "on")}, "
                              + $"ladder {(f.LadderOff ? $"away at {f.LadderAt * Mathf.Rad2Deg:F0}, turning {f.LadderTurn:F0}" : "with it")}");
                }
                root.Driver.FastForward(cap.TowerFall);
                var dressing = root.Dressing;
                // (The camera on it; the field glasses only if asked for, as glasses=x:y: it is ten metres tall.)
                if (fell && dressing != null && dressing.Tower != null) root.CameraRig.Focus(dressing.TowerFoot.x, instant: true);
                Debug.Log($"[LOV] capture: the tower {(fell ? "brought down" : "not brought down")}, {cap.TowerFall} ticks before tick {sim.Tick}");
            }
            if (cap.BridgeHits > 0 && root.Driver.State.Bridges.Count > 0)
            {
                // Rockets' bursts on its deck, a third and two thirds along it and to one side, short of bringing it down.
                var sim = root.Driver.State;
                var b = sim.Bridges[0];
                for (int k = 0; k < cap.BridgeHits && !b.Fallen; k++)
                {
                    double x = b.X0 + (b.X1 - b.X0) * (k % 2 == 0 ? 0.35 : 0.68), z = Coords.Lanes[b.Lane] + (k % 2 == 0 ? 1.2 : -1.0);
                    double power = b.Strength > Tune.TowerRocket * 0.9 ? Tune.TowerRocket * 0.8 : b.Strength * 0.6;
                    Destruction.Burst(sim, x, z, 0, power);
                }
                root.Driver.FastForward(2);
                root.CameraRig.Focus((float)((b.X0 + b.X1) * 0.5), instant: true);
                Debug.Log($"[LOV] capture: the bridge hit {cap.BridgeHits} times, {b.Strength:F2} of it left");
            }
            if (cap.BridgeFall >= 0)
            {
                // A charge's worth and more on the middle of its deck, then on to the moment asked for, the camera on it.
                var sim = root.Driver.State;
                bool fell = RiverView.Bring(sim, 0);
                root.Driver.FastForward(cap.BridgeFall);
                if (sim.Bridges.Count > 0) root.CameraRig.Focus((float)((sim.Bridges[0].X0 + sim.Bridges[0].X1) * 0.5), instant: true);
                Debug.Log($"[LOV] capture: the bridge {(fell ? "brought down" : "not brought down")}, {cap.BridgeFall} ticks before tick {sim.Tick}");
            }
            if (cap.SatchelThrow)
            {
                // On until a satchel charge is thrown, then the glasses on where it lands.
                var sim = root.Driver.State;
                int thrown = -1;
                for (int i = 0; i < 9000 && !sim.Over && thrown < 0; i++)
                {
                    root.Driver.FastForward(1);
                    thrown = sim.Events.FindLastIndex(e => e.Kind == EventKind.SatchelThrown && e.Tick == sim.Tick);
                }
                if (thrown >= 0)
                {
                    var e = sim.Events[thrown];
                    root.CameraRig.Focus((float)e.X.Value, instant: true);
                    yield return null;
                    var vp = cam.WorldToViewportPoint(Coords.World(e.X.Value, e.Z.Value, (float)root.Ground.HeightAt(e.X.Value, e.Z.Value) + 0.5f));
                    cap.Glasses = new[] { vp.x, vp.y };
                    Debug.Log($"[LOV] capture: the glasses on a satchel charge thrown at tick {sim.Tick} by man {e.Id}");
                }
            }
            if (cap.Mortar)
            {
                // On until a mortar is set up and has fired, then the glasses on it.
                var sim = root.Driver.State;
                Man crew = null;
                for (int i = 0; i < 6000 && !sim.Over && crew == null; i++)
                {
                    root.Driver.FastForward(1);
                    int fired = sim.Events.FindLastIndex(e => e.Kind == EventKind.Launch && e.Tick == sim.Tick && sim.Men[e.Id].Weapon == Weapon.Mortar);
                    if (fired >= 0) crew = sim.Men[sim.Events[fired].Id];
                }
                if (crew != null)
                {
                    root.CameraRig.Focus((float)crew.X, instant: true);
                    yield return null;
                    var vp = cam.WorldToViewportPoint(Coords.World(crew.X, crew.Z, (float)root.Ground.HeightAt(crew.X, crew.Z) + 0.6f));
                    cap.Glasses = new[] { vp.x, vp.y };
                    Debug.Log($"[LOV] capture: the glasses on mortar man {crew.Id}, who fired at tick {sim.Tick}");
                }
            }
            if (cap.RadioMan)
            {
                // The radio man nearest the last call: the one ArmyView puts on the handset.
                var sim = root.Driver.State;
                int call = sim.Events.FindLastIndex(e => e.Kind == EventKind.CallIn && e.Rounds != Inbound.Ranging && e.X != null);
                Man rto = null;
                double bd = double.MaxValue;
                if (call >= 0)
                    foreach (var m in sim.Men)
                    {
                        if (!m.Alive || !ArmyView.RadioMan(sim, m)) continue;
                        double d = System.Math.Abs(m.X - sim.Events[call].X.Value) + System.Math.Abs(m.Z - sim.Events[call].Z.Value);
                        if (d < bd) { bd = d; rto = m; }
                    }
                if (rto != null)
                {
                    root.CameraRig.Focus((float)rto.X, instant: true);
                    yield return null;
                    var vp = cam.WorldToViewportPoint(Coords.World(rto.X, rto.Z, (float)root.Ground.HeightAt(rto.X, rto.Z) + 1.1f));
                    cap.Glasses = new[] { vp.x, vp.y };
                    Debug.Log($"[LOV] capture: the glasses on radio man {rto.Id}");
                }
            }
            if (cap.Gunner)
            {
                // The belt-fed gun that fired last, and the glasses on him.
                var sim = root.Driver.State;
                int last = sim.Events.FindLastIndex(e => e.Kind == EventKind.Fire && e.Id < sim.Men.Count && sim.Men[e.Id].Alive
                                                        && (sim.Men[e.Id].Weapon == Weapon.M60 || sim.Men[e.Id].Weapon == Weapon.Rpd));
                if (last >= 0)
                {
                    var fired = sim.Events[last];
                    var g = sim.Men[fired.Id];
                    root.CameraRig.Focus((float)g.X, instant: true);
                    yield return null;
                    var vp = cam.WorldToViewportPoint(Coords.World(g.X, g.Z, (float)root.Ground.HeightAt(g.X, g.Z) + 0.8f));
                    cap.Glasses = new[] { vp.x, vp.y };
                    Debug.Log($"[LOV] capture: the glasses on gunner {g.Id} ({g.Weapon}, {g.Side}), who fired at tick {fired.Tick}");
                }
            }
            if (cap.Men || cap.Dead)
            {
                // The living man with the most living men within five metres of him (either side), the lowest id on a tie:
                // the same man every run, wherever the fight has got to on the map.
                var sim = root.Driver.State;
                Man best = null;
                int most = -1;
                foreach (var m in sim.Men)
                {
                    if (m.Alive == cap.Dead) continue;
                    int n = 0;
                    foreach (var o in sim.Men)
                        if (o.Alive != cap.Dead && (o.X - m.X) * (o.X - m.X) + (o.Z - m.Z) * (o.Z - m.Z) < 25.0) n++;
                    if (n > most) { most = n; best = m; }
                }
                if (best != null)
                {
                    root.CameraRig.Focus((float)best.X, instant: true);
                    yield return null;
                    var vp = cam.WorldToViewportPoint(Coords.World(best.X, best.Z, (float)root.Ground.HeightAt(best.X, best.Z) + 0.8f));
                    cap.Glasses = new[] { vp.x, vp.y };
                    Debug.Log($"[LOV] capture: the glasses on man {best.Id} ({best.Side}) at {best.X:F1},{best.Z:F1}, {most} men within 5 m, tick {sim.Tick}");
                }
                else Debug.Log($"[LOV] capture: nobody alive to raise the glasses on, tick {sim.Tick}");
            }
            if (cap.SpreadKind >= 0)
            {
                // On until a man spread along a trench (Spread.Lip, Spread.Hole) has stood still there a second, then the glasses on him.
                var sim = root.Driver.State;
                var was = new System.Collections.Generic.Dictionary<int, (double x, double z)>();
                var on = new System.Collections.Generic.Dictionary<int, int>();
                int second = (int)System.Math.Round(1.0 / Tune.Dt);
                Man found = null;
                for (int i = 0; i < 12000 && !sim.Over && found == null; i++)
                {
                    foreach (var m in sim.Men) if (m.Alive) was[m.Id] = (m.X, m.Z);
                    root.Driver.FastForward(1);
                    foreach (var m in sim.Men)
                    {
                        bool still = m.Alive && m.GoKind == cap.SpreadKind && was.TryGetValue(m.Id, out var p)
                                     && System.Math.Abs(m.X - p.x) + System.Math.Abs(m.Z - p.z) < 0.005;
                        if (!still) { on.Remove(m.Id); continue; }
                        on[m.Id] = on.TryGetValue(m.Id, out var n) ? n + 1 : 1;
                        if (on[m.Id] >= second) { found = m; break; }
                    }
                }
                if (found != null)
                {
                    root.CameraRig.Focus((float)found.X, instant: true);
                    yield return null;
                    var vp = cam.WorldToViewportPoint(Coords.World(found.X, found.Z, (float)root.Ground.HeightAt(found.X, found.Z) + 0.4f));
                    cap.Glasses = new[] { vp.x, vp.y };
                    Debug.Log($"[LOV] capture: the glasses on man {found.Id} ({found.Side}, {found.Posture}, kind {found.GoKind}, cover {found.Cover}, place {found.Place}@{found.PlaceCover}, squad {found.Squad}) at {found.X:F2},{found.Z:F2}, tick {sim.Tick}");
                }
                else Debug.Log($"[LOV] capture: nobody spread (kind {cap.SpreadKind}) kept still a second, to tick {sim.Tick}");
            }
            ArmyView.NoFeet = cap.NoFeet;
            ArmyView.ShowMantle = cap.Mantle;
            if (cap.Slope.HasValue)
            {
                // On until a man on his feet has gone up (or down) ground that steep for a second, the way he goes, in the
                // open (not at a piece of cover, to hide his feet), and the glasses on him.
                var sim = root.Driver.State;
                float want = cap.Slope.Value;
                var was = new System.Collections.Generic.Dictionary<int, (double x, double z)>();
                var on = new System.Collections.Generic.Dictionary<int, int>();
                int second = (int)System.Math.Round(1.0 / Tune.Dt);
                Man found = null;
                double grade = 0;
                for (int i = 0; i < 12000 && !sim.Over && found == null; i++)
                {
                    foreach (var m in sim.Men) if (m.Alive) was[m.Id] = (m.X, m.Z);
                    root.Driver.FastForward(1);
                    foreach (var m in sim.Men)
                    {
                        if (!m.Alive || m.Posture != Posture.Standing || m.Climb != 0 || m.High > 0.05 || !was.TryGetValue(m.Id, out var p)) { on.Remove(m.Id); continue; }
                        bool hidden = false;
                        foreach (var c in sim.Cover) hidden |= System.Math.Abs(c.X - m.X) < c.Length / 2 + 1 && System.Math.Abs(c.Z - m.Z) < 2.5;
                        if (hidden) { on.Remove(m.Id); continue; }
                        double dx = m.X - p.x, dz = m.Z - p.z, d = System.Math.Sqrt(dx * dx + dz * dz);
                        grade = d / Tune.Dt < 0.4 ? 0 : (root.Ground.HeightAt(m.X + dx / d * 0.6, m.Z + dz / d * 0.6) - root.Ground.HeightAt(m.X - dx / d * 0.6, m.Z - dz / d * 0.6)) / 1.2;
                        if (want >= 0 ? grade < want : grade > want) { on.Remove(m.Id); continue; }
                        on[m.Id] = on.TryGetValue(m.Id, out var n) ? n + 1 : 1;
                        if (on[m.Id] >= second) { found = m; break; }
                    }
                }
                if (found != null)
                {
                    root.CameraRig.Focus((float)found.X, instant: true);
                    yield return null;
                    var vp = cam.WorldToViewportPoint(Coords.World(found.X, found.Z, (float)root.Ground.HeightAt(found.X, found.Z) + 0.9f));
                    cap.Glasses = new[] { vp.x, vp.y };
                    Debug.Log($"[LOV] capture: the glasses on man {found.Id} ({found.Side}) at {found.X:F1},{found.Z:F1}, going {(want >= 0 ? "up" : "down")} a grade of {grade:F2}, tick {sim.Tick}");
                }
                else Debug.Log($"[LOV] capture: nobody went {(want >= 0 ? "up" : "down")} a grade of {want:F2} for a second, to tick {sim.Tick}");
            }
            if (cap.Hide != null)
            {
                int hidden = 0;
                foreach (var r in FindObjectsByType<Renderer>())
                    if (r.sharedMaterial != null && System.Array.Exists(cap.Hide, h => h.Length > 0 && r.sharedMaterial.name.IndexOf(h, System.StringComparison.OrdinalIgnoreCase) >= 0))
                    { r.enabled = false; hidden++; }
                Debug.Log($"[LOV] capture: {hidden} renderers hidden ({string.Join(", ", cap.Hide)})");
            }
            if (cap.NoNear)
                foreach (var r in FindObjectsByType<Renderer>())
                    if (r.sharedMaterial != null && r.sharedMaterial.shader.name == "LOV/Ground")
                        r.material.SetVector("_Near", Vector4.zero);   // (an instance: the asset is untouched)
            if (!float.IsNaN(cap.Soldier))
            {
                var eye = root.CameraRig.Soldier;
                if (eye.Enter(root.Driver.State, root.PlayerSide, -1, root.CameraRig.X))
                {
                    if (cap.Take)
                    {
                        var taker = FindAnyObjectByType<Commander>();
                        if (taker != null && taker.ToggleControl()) { root.Driver.FastForward(2); yield return null; }
                    }
                    eye.Look(cap.SoldierYaw, cap.Soldier);
                    eye.TakeCut();   // (cut to him, not craned: the capture's clock is stopped and a crane would never arrive)
                    Debug.Log($"[LOV] capture: the soldier's view over man {eye.Man}, {cap.Soldier:F0} degrees down");
                }
                else Debug.Log("[LOV] capture: nobody of the player's side for the soldier's view");
            }
            if (cap.Glasses != null)
            {
                root.CameraRig.AimGlasses(new Vector2(cap.Glasses[0], cap.Glasses[1]));
                root.CameraRig.FieldGlasses = true;
            }

            // The HUD, when asked for: its panel renders into its own transparent
            // texture (a copy of the panel settings, so the asset is untouched),
            // composited over the scene below. Headless there is no screen for
            // the overlay to draw on.
            var doc = FindAnyObjectByType<UIDocument>();
            RenderTexture uiRt = null;
            if (doc != null)
            {
                if (cap.NoUi) doc.gameObject.SetActive(false);
                else
                {
                    uiRt = new RenderTexture(cap.Width, cap.Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "capture ui" };
                    uiRt.Create();
                    var ps = Instantiate(doc.panelSettings);
                    ps.targetTexture = uiRt;
                    ps.clearColor = true;
                    ps.colorClearValue = new Color(0, 0, 0, 0);
                    doc.panelSettings = ps;
                }
            }

            if (!string.IsNullOrEmpty(cap.Screen))
            {
                var screens = FindAnyObjectByType<UI.Screens>();
                if (screens != null) screens.ShowForCapture(cap.Screen);
                if (screens != null && cap.Credits && screens.SettingsPanel != null) screens.SettingsPanel.AddToClassList("show-credits");
            }

            using var stats = new RenderStats();
            for (int i = 0; i < cap.Warmup; i++)
            {
                // One render per frame: TAA's history and jitter advance per frame.
                yield return null;
                RenderPipeline.SubmitRenderRequest(cam, request);
            }

            string dir = Path.GetDirectoryName(cap.Out);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tex = new Texture2D(cap.Width, cap.Height, TextureFormat.RGB24, false, false);
            for (int f = 0; f < cap.Frames; f++)
            {
                // A movie: the match and the view's clock move on by one frame.
                if (cap.Movie > 0 && f > 0)
                {
                    if (cap.HoldWill) { var hs = root.Driver.State; hs.Morale[0] = hs.Morale[1] = 1; }
                    root.AdvanceForCapture(1f / cap.Movie);
                }
                yield return null;
                RenderPipeline.SubmitRenderRequest(cam, request);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, cap.Width, cap.Height), 0, 0);
                tex.Apply(false);
                RenderTexture.active = prev;
                if (uiRt != null) Composite(tex, uiRt);
                File.WriteAllBytes(PathFor(cap.Out, f, cap.Frames), tex.EncodeToPNG());
            }

            var st = root.Driver.State;
            // Who is in the middle of a reload as it was taken, and where (x:z in the field), to aim a closer look at one.
            var reloading = new System.Text.StringBuilder();
            foreach (var m in st.Men)
                if (m.Alive && root.ArmyView.FigureOf(m.Id) is SoldierFigure rf && rf.Reloading)
                    reloading.Append(reloading.Length > 0 ? " " : "").Append($"{m.Id}@{m.X.ToString("F1", CultureInfo.InvariantCulture)}:{m.Z.ToString("F1", CultureInfo.InvariantCulture)}");
            // How tall a man stands on the picture (audit item 1, the framing): a standing figure (1.8 m at FigureSize, as
            // ArmyView sizes its tags) at each living man's place, feet to head through the camera as it took the
            // picture, in pixels; the median of those in the frame. Kneeling or flat he is less: this is the framing's.
            var tall = new System.Collections.Generic.List<float>();
            var where = new System.Text.StringBuilder();
            foreach (var m in st.Men)
            {
                if (!m.Alive) continue;
                float gy = (float)root.Ground.HeightAt(m.X, m.Z);
                var feet = cam.WorldToViewportPoint(Coords.World(m.X, m.Z, gy));
                var head = cam.WorldToViewportPoint(Coords.World(m.X, m.Z, gy + 1.8f * ArmyView.FigureSize));
                if (feet.z <= 0 || feet.x < 0 || feet.x > 1 || feet.y < 0 || feet.y > 1) continue;
                tall.Add(Mathf.Abs(head.y - feet.y) * cap.Height);
                // Each one's feet on the picture (x:y in pixels from its top left) and his height there, to check by eye.
                where.Append(where.Length > 0 ? " " : "").Append(System.FormattableString.Invariant(
                    $"{m.Id}@{feet.x * cap.Width:F0}:{(1 - feet.y) * cap.Height:F0}:{tall[tall.Count - 1]:F0}"));
            }
            // Where each lane's ground is on the picture at the camera's x, as a share of its height from the bottom (HudTests'
            // rule wants the near lane 3% over the deck and the back lane's heads 3% under the top bar), and how tall a
            // standing man is there in pixels: the framing's measure, whoever happens to be in the picture.
            var lanesAt = new System.Text.StringBuilder();
            var lanePx = new System.Text.StringBuilder();
            foreach (var lz in st.Lanes)
            {
                float lx = root.CameraRig.X;
                float ly = (float)root.Ground.HeightAt(lx, lz);
                var lp = cam.WorldToViewportPoint(Coords.World(lx, lz, ly));
                var lh = cam.WorldToViewportPoint(Coords.World(lx, lz, ly + 1.8f * ArmyView.FigureSize));
                lanesAt.Append(lanesAt.Length > 0 ? " " : "").Append(lp.y.ToString("F3", CultureInfo.InvariantCulture));
                lanePx.Append(lanePx.Length > 0 ? " " : "").Append(((lh.y - lp.y) * cap.Height).ToString("F0", CultureInfo.InvariantCulture));
            }
            tall.Sort();
            float medianTall = tall.Count == 0 ? 0 : tall[tall.Count / 2];
            string json = "{\n"
                + $"  \"capture\": \"{cap}\",\n"
                + $"  \"tick\": {st.Tick},\n"
                + $"  \"over\": {(st.Over ? "true" : "false")},\n"
                + $"  \"menAlive\": {Sim.Match.AliveCount(st, Sim.Side.Us) + Sim.Match.AliveCount(st, Sim.Side.Vc)},\n"
                + $"  \"reloading\": \"{reloading}\",\n"
                + $"  \"menInFrame\": {tall.Count},\n"
                + $"  \"manPixelsMedian\": {medianTall.ToString("F1", CultureInfo.InvariantCulture)},\n"
                + $"  \"menOnPicture\": \"{where}\",\n"
                + $"  \"lanesUp\": \"{lanesAt}\",\n"
                + $"  \"laneManPixels\": \"{lanePx}\",\n"
                + $"  \"renderCounters\": {(stats.Available ? "true" : "false")},\n"
                + $"  \"drawCalls\": {stats.DrawCalls},\n"
                + $"  \"srpBatcherDraws\": {stats.SrpBatcherDraws},\n"
                + $"  \"setPass\": {stats.SetPass},\n"
                + $"  \"triangles\": {stats.Triangles},\n"
                + $"  \"vertices\": {stats.Vertices},\n"
                + $"  \"shadowCasters\": {stats.ShadowCasters},\n"
                + $"  \"textureBytes\": {stats.TextureBytes},\n"
                + $"  \"videoMemoryBytes\": {stats.VideoMemoryBytes},\n"
                + $"  \"groundTriangles\": {root.GroundView.Triangles}\n"
                + "}\n";
            File.WriteAllText(Path.ChangeExtension(cap.Out, ".json"), json);
            Debug.Log($"[LOV] capture {cap.Out} ({cap}) — {stats}{(root.Driver.State.Over ? $"; the match ended at tick {root.Driver.State.Tick}: {root.Driver.State.Reason}" : "")}");

            cam.targetTexture = null;
            cam.enabled = true;
            Destroy(tex);
            rt.Release();
            Done = true;
        }

        /// <summary>
        /// Lay the HUD over the scene. The panel's texture holds premultiplied
        /// linear colour stored sRGB-encoded, so the blend happens in linear
        /// light: out = ui + scene * (1 - ui.alpha).
        /// </summary>
        private static void Composite(Texture2D scene, RenderTexture ui)
        {
            var uiTex = new Texture2D(ui.width, ui.height, TextureFormat.RGBA32, false, false);
            var prev = RenderTexture.active;
            RenderTexture.active = ui;
            uiTex.ReadPixels(new Rect(0, 0, ui.width, ui.height), 0, 0);
            RenderTexture.active = prev;
            var a = scene.GetPixels();
            var b = uiTex.GetPixels();
            for (int i = 0; i < a.Length; i++)
            {
                var s = a[i].linear; var u = b[i].linear;
                float k = 1f - b[i].a;
                a[i] = new Color(u.r + s.r * k, u.g + s.g * k, u.b + s.b * k, 1f).gamma;
            }
            scene.SetPixels(a);
            scene.Apply(false);
            Destroy(uiTex);
        }

        private static string PathFor(string path, int f, int frames)
            => frames <= 1 ? path
               : Path.Combine(Path.GetDirectoryName(path) ?? "",
                              $"{Path.GetFileNameWithoutExtension(path)}.{f.ToString(CultureInfo.InvariantCulture)}{Path.GetExtension(path)}");
    }
}
