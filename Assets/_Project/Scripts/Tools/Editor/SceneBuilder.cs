using System.Collections.Generic;
using System.IO;
using System.Linq;
using LanesOfVietnam.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LanesOfVietnam.Tools
{
    /// <summary>
    /// Builds <c>Main.unity</c> from code.
    ///
    /// <code>tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.SceneBuilder.BuildMain</code>
    ///
    /// The scene is small on purpose — a camera, a sun, the post stack and
    /// the game object — because the world itself is built at load from the
    /// map (see <see cref="GameRoot"/>). What lives here is what has to be an
    /// asset: materials, the volume profile, the lighting settings. All of it
    /// is written by this file, so the scene is reproducible from a diff
    /// rather than from a history of clicks nobody can see.
    /// </summary>
    public static class SceneBuilder
    {
        public const string ScenePath = Build.MainScene;
        public const string MaterialDir = "Assets/_Project/Art/Materials/GreyBox";
        public const string PostProfilePath = ProjectSetup.SettingsDir + "/Post.asset";

        [MenuItem("Lanes of Vietnam/Build Main Scene")]
        public static void BuildMain()
        {
            Directory.CreateDirectory(MaterialDir);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- light and atmosphere ------------------------------------------
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            // Bright, hazy, high: brief §4 wants overcast-lit daylight with soft
            // shadows and no hard raking sun. From behind the camera's left
            // shoulder, so faces toward the lens are lit and the men model.
            sunGo.transform.rotation = Quaternion.Euler(52f, 28f, 0f);
            sun.color = new Color(1.0f, 0.95f, 0.86f);
            sun.intensity = 2.2f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            sunGo.AddComponent<UniversalAdditionalLightData>();

            RenderSettings.sun = sun;
            RenderSettings.skybox = SkyMaterial();
            // The sun, the ambient and the fog colour are set at load from the
            // same baked sky the player sees (SkyLighting); the values below are
            // only what the Editor shows before play.
            sunGo.AddComponent<CloudShadows>();
            var skyLight = sunGo.AddComponent<SkyLighting>();
            skyLight.Sun = sun;
            skyLight.SkyMaterial = RenderSettings.skybox;
            skyLight.SkyJson = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Art/Sky/sky.json");
            if (skyLight.SkyJson == null) throw new System.Exception("sky.json missing — run tools/blender/sky_bake.py");
            // The air and the light (PLAN §12.83), found with tools/capture.sh's levers against TARGET.jpg's bands and by
            // eye on batch E's eight shots: the sky's share down (shade with weight in it), the sun warmer, the visible
            // sky half a stop up; the haze beyond the lanes is SkyLighting's own (its defaults).
            skyLight.AmbientShare = 0.55f;
            skyLight.Warmth = 0.4f;
            skyLight.SkyStops = 1.1f;
            // Edit-mode stand-ins only; SkyLighting replaces all four at load.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.70f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.24f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            // Tropical air: enough that distance lightens (the reference's bands
            // rise from lane to treeline to sky).
            RenderSettings.fogDensity = 0.0035f;
            RenderSettings.fogColor = new Color(0.66f, 0.72f, 0.76f);

            // --- the camera ------------------------------------------------------
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = Coords.Camera.Fov;
            cam.allowHDR = true;
            cam.allowMSAA = false;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            // SMAA, not TAA. Three playtests reported flicker, "specially the
            // sandbags", and it was TAA's own jitter: the lens mostly holds
            // still here, and on a still lens every fine, contrasty edge moved
            // from frame to frame. Measured with the wind blowing and the men
            // moving (Flicker, 60 fps, firebase view), mean |dL*|: the sandbag
            // wall 2.07 under TAA (Very High, jitter 0.35) and 0.004 under
            // SMAA; the foreground grass 0.53 and 0.17; the whole frame 0.79
            // and 0.08. No TAA setting came near (jitter 0.15: 1.05 on the
            // wall, and no anti-aliasing left). SMAA is also the sharper frame.
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camData.renderShadows = true;
            camData.requiresDepthOption = CameraOverrideOption.On;
            var rig = camGo.AddComponent<CameraRig>();
            camGo.AddComponent<AudioListener>();

            // --- post -----------------------------------------------------------
            var postGo = new GameObject("Post");
            var vol = postGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 0;
            vol.sharedProfile = PostProfile();
            skyLight.Post = vol;

            // --- the game -----------------------------------------------------------
            var game = new GameObject("Game");
            var root = game.AddComponent<GameRoot>();
            root.CameraRig = rig;

            var groundGo = new GameObject("Ground");
            groundGo.transform.SetParent(game.transform, false);
            var ground = groundGo.AddComponent<GroundView>();
            ground.Material = GroundMaterial();
            root.GroundView = ground;

            var coverGo = new GameObject("Cover");
            coverGo.transform.SetParent(game.transform, false);
            var cover = coverGo.AddComponent<CoverView>();
            cover.SandbagMaterial = Lit("Sandbag", new Color(0.46f, 0.40f, 0.29f), 0.1f);
            cover.TimberMaterial = Lit("Timber", new Color(0.30f, 0.23f, 0.16f), 0.1f);
            root.CoverView = cover;

            var armyGo = new GameObject("Army");
            armyGo.transform.SetParent(game.transform, false);
            var army = armyGo.AddComponent<ArmyView>();
            cover.Bags = Bags();
            cover.Structures = Structures();
            // The men (SoldierBuilder.Build makes them).
            army.UsFigures = SoldierBuilder.Figures(SoldierBuilder.Us);
            army.VcFigures = SoldierBuilder.Figures(SoldierBuilder.Vc);
            // The mortar set up (tools/blender/mortar_mesh.py; MatchOptions.Emplace), on the weapons' palette.
            var mortar = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierBuilder.WeaponDir}/mortar_set.fbx");
            if (mortar != null)
            {
                var mf = mortar.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.name == "mortar_set");
                var mz = mortar.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "mortar_set.muzzle");
                army.MortarSet = mf != null ? mf.sharedMesh : null;
                army.MortarMuzzle = mf != null && mz != null ? mf.transform.InverseTransformPoint(mz.position) : Vector3.zero;
                army.MortarMaterial = army.UsFigures.Length > 0 ? army.UsFigures[0].ArmsMaterial : null;
            }
            else Debug.LogWarning("[LOV] no mortar_set.fbx: a mortar set up is drawn as the tube in his hands (run tools/blender/mortar_mesh.py)");
            root.ArmyView = army;

            var dressGo = new GameObject("Dressing");
            dressGo.transform.SetParent(game.transform, false);
            var dress = dressGo.AddComponent<WorldDressing>();
            dress.Foliage = Lit("Foliage", new Color(0.16f, 0.24f, 0.10f), 0.1f);
            dress.FoliageDark = Lit("Foliage Dark", new Color(0.09f, 0.15f, 0.07f), 0.1f);
            dress.Wire = Lit("Wire", new Color(0.30f, 0.29f, 0.27f), 0.45f);
            dress.Timber = cover.TimberMaterial;
            dress.Sandbag = cover.SandbagMaterial;
            dress.Vehicle = Lit("Vehicle", new Color(0.22f, 0.25f, 0.17f), 0.2f);
            dress.Plants = PlantSets();
            // (The firebase's tower and vehicles were cards baked here; they are meshes now: Structures.)
            dress.Props = new PlantSet[0];
            root.Dressing = dress;

            // The Chu Pong massif, from real elevation data (tools/art/mountains.py).
            var mountGo = new GameObject("Mountains");
            mountGo.transform.SetParent(game.transform, false);
            var mount = mountGo.AddComponent<MountainView>();
            mount.Heights = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Art/Mountains/mountains.bytes");
            mount.Layout = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Art/Mountains/mountains.json");
            mount.Material = Mat("Mountains", Shader.Find("LOV/Mountain"), null);
            mount.Material.SetVector("_Haze", new Vector4(MountainHaze, 600, 0, 0));
            if (mount.Heights == null || mount.Layout == null) Debug.LogWarning("[LOV] no mountain data: there is no horizon (run tools/art/mountains.py)");
            root.Mountains = mount;

            // The firebase's theatre, the Central Highlands (PLAN §12.27, M0): what the world is built of where a map names
            // it. (The views keep the same, set above, for the editor's scene; the game's world takes it from here.)
            // The lowlands' water (Rice Fields, PLAN §12.58): the river muddy, carried by its current; the paddies still, darker,
            // holding the sky.
            var river = Mat("River Water", Shader.Find("LOV/Water"), null);
            river.SetColor("_Shallow", new Color(0.40f, 0.34f, 0.23f)); river.SetColor("_Deep", new Color(0.23f, 0.19f, 0.12f));
            river.SetFloat("_FadeDepth", 1.1f); river.SetFloat("_Edge", 0.12f); river.SetFloat("_Opacity", 0.96f);
            river.SetFloat("_Smooth", 0.62f); river.SetFloat("_Murk", 0.6f); river.SetFloat("_Ripple", 0.32f); river.SetFloat("_RippleScale", 2.2f);
            river.SetVector("_Flow", new Vector4(0f, -0.45f, 0f, 0f));
            var paddy = Mat("Paddy Water", Shader.Find("LOV/Water"), null);
            paddy.SetColor("_Shallow", new Color(0.30f, 0.29f, 0.20f)); paddy.SetColor("_Deep", new Color(0.13f, 0.14f, 0.10f));
            paddy.SetFloat("_FadeDepth", 0.5f); paddy.SetFloat("_Edge", 0.05f); paddy.SetFloat("_Opacity", 0.65f);   // (§12.83: the mud seen through it, looked at steeply)
            paddy.SetFloat("_Smooth", 0.9f); paddy.SetFloat("_Murk", 0.2f); paddy.SetFloat("_Ripple", 0.12f); paddy.SetFloat("_RippleScale", 2.4f);
            paddy.SetVector("_Flow", new Vector4(0.02f, 0.01f, 0f, 0f));
            Theatre Highlands(string id) => new Theatre
            {
                Id = id,
                Ground = ground.Material,
                MountainHeights = mount.Heights, MountainLayout = mount.Layout, Mountains = mount.Material,
                Sky = RenderSettings.skybox, SkyJson = skyLight.SkyJson,
                Foliage = dress.Foliage, FoliageDark = dress.FoliageDark, Wire = dress.Wire, Vehicle = dress.Vehicle,
                Sandbag = cover.SandbagMaterial, Timber = cover.TimberMaterial,
                Plants = dress.Plants, Props = dress.Props, Bags = cover.Bags, Structures = cover.Structures,
                TreelineZ = dress.TreelineZ, ScrubNearZ = dress.ScrubNearZ, ScrubFarZ = dress.ScrubFarZ,
                WireZ = dress.WireZ, FirebaseEastX = dress.FirebaseEastX, LaneGate = dress.LaneGate,
            };
            // The lowlands (Rice Fields): the highlands' for now, with their water; their own ground, plants and horizon to come (R4).
            var lowlands = Highlands("lowlands");
            lowlands.RiverWater = river; lowlands.PaddyWater = paddy;
            // Its bridge in Poly Haven's weathered planks (CC0, the timber tower's own; ASSETS.md), a tile a couple of metres.
            AssetDatabase.ImportAsset("Assets/_Project/Art/Structures/planks_albedo.png", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset("Assets/_Project/Art/Structures/planks_normal.png", ImportAssetOptions.ForceUpdate);
            var planks = Mat("Bridge Timber", Shader.Find("Universal Render Pipeline/Lit"), null);
            planks.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Structures/planks_albedo.png"));
            planks.SetTextureScale("_BaseMap", new Vector2(0.55f, 0.55f));
            planks.SetColor("_BaseColor", new Color(0.82f, 0.74f, 0.62f));
            planks.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Structures/planks_normal.png"));
            planks.SetFloat("_BumpScale", 1f);
            planks.SetFloat("_Smoothness", 0.12f);
            planks.EnableKeyword("_NORMALMAP");
            lowlands.BridgeTimber = planks;
            if (_lowlandSet.Ready) lowlands.Structures = _lowlandSet;
            // What only the lowlands draw goes in a bundle beside the build, fetched when Rice Fields is chosen (PLAN §12.82):
            // their own meshes, and the textures of what wears them (their atlas, the bridge's planks, the rice).
            var rice = dress.Plants.FirstOrDefault(p => p.Name == "rice_grass").Material;
            // (-lovNoBundles on the command line: everything in the download, as before, to measure against.)
            if (!System.Environment.GetCommandLineArgs().Contains("-lovNoBundles")) Fetched(lowlands, "lowlands", _lowlandOwn, _lowlandSet.Lowlands, planks, rice);
            else if (AssetDatabase.LoadAssetAtPath<TheatreArt>(TheatreArt.ProjectPath("lowlands")) != null) AssetDatabase.DeleteAsset(TheatreArt.ProjectPath("lowlands"));
            root.Theatres = new[]
            {
                Highlands("highlands"),
                lowlands,
            };

            // The fighting, drawn from the simulation's events (step 7).
            var combat = game.AddComponent<CombatView>();
            combat.Glow = Mat("FX Glow", Shader.Find("LOV/FX Glow"), null);
            combat.Smoke = Mat("FX Smoke", Shader.Find("LOV/FX Smoke"), null);
            // Their sheets of fire and of smoke (tools/art/fx_atlas.py).
            var fire = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/FX/fx_glow.png");
            var smoke = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/FX/fx_smoke.png");
            if (fire == null || smoke == null) Debug.LogWarning("[LOV] no effect sheets: the fighting is drawn with nothing (run tools/art/fx_atlas.py)");
            combat.Glow.SetTexture("_MainTex", fire);
            combat.Smoke.SetTexture("_MainTex", smoke);
            combat.Marks = Mat("Ground Mark", Shader.Find("LOV/Ground Mark"), null);
            Aircraft(combat);
            // Sound, from the same events (PLAN §12.6; Web Audio in the browser).
            game.AddComponent<AudioView>();
            // The watchtower hit, leaning and brought down (MatchOptions.Destruction, PLAN §12.51).
            game.AddComponent<TowerView>();
            // The carriers (MatchOptions.Armour, PLAN §12.102).
            game.AddComponent<ArmourView>();
            // QUALITY: AUTO, the resolution by the frame time.
            game.AddComponent<AutoQuality>();

            var commander = game.AddComponent<Commander>();
            commander.Root = root;
            var ringsGo = new GameObject("Selection");
            ringsGo.transform.SetParent(game.transform, false);
            var rings = ringsGo.AddComponent<SelectionRings>();
            rings.Commander = commander;
            rings.RingMaterial = Mat("Ring", Shader.Find("LOV/Ring"), null);

            var deployer = game.AddComponent<Deployer>();
            deployer.Root = root;
            deployer.MarkerMaterial = rings.RingMaterial;
            deployer.LaneMaterial = Mat("Lane", Shader.Find("LOV/Lane"), null);
            commander.Deployer = deployer;

            var hudGo = new GameObject("HUD");
            var doc = hudGo.AddComponent<UnityEngine.UIElements.UIDocument>();
            doc.panelSettings = PanelSettings();
            hudGo.SetActive(false);   // so OnEnable runs after the references below are set
            var hud = hudGo.AddComponent<LanesOfVietnam.View.UI.Hud>();
            hud.Root = root;
            hud.Commander = commander;
            hud.Deployer = deployer;
            hud.Style = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.StyleSheet>("Assets/_Project/UI/Hud.uss");
            if (hud.Style == null) throw new System.Exception("Hud.uss did not import as a StyleSheet");
            var screens = hudGo.AddComponent<LanesOfVietnam.View.UI.Screens>();
            screens.Root = root;
            screens.Hud = hud;
            screens.Commander = commander;
            screens.Deployer = deployer;
            hudGo.SetActive(true);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[LOV] scene built: {ScenePath}");
        }

        /// <summary>
        /// The panel the HUD draws on: 1920 x 1080 reference, scaled with the
        /// screen, and the runtime theme. The theme file is written here too —
        /// the editor's own "create Panel Settings" menu makes one, and a headless
        /// build has no menu.
        /// </summary>
        private static UnityEngine.UIElements.PanelSettings PanelSettings()
        {
            const string themePath = "Assets/_Project/UI/Runtime.tss";
            const string panelPath = "Assets/_Project/UI/Panel.asset";
            if (!File.Exists(themePath))
            {
                File.WriteAllText(themePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(themePath);
            }
            var theme = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>(themePath);
            if (theme == null) throw new System.Exception("Runtime.tss did not import as a ThemeStyleSheet");
            var ps = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(panelPath);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
                AssetDatabase.CreateAsset(ps, panelPath);
            }
            ps.themeStyleSheet = theme;
            ps.scaleMode = UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = UnityEngine.UIElements.PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            EditorUtility.SetDirty(ps);
            AssetDatabase.SaveAssets();
            return ps;
        }

        /// <summary>The photographed sky (tools/blender/sky_bake.py), drawn by LOV/Sky.</summary>
        private static Material SkyMaterial()
        {
            const string dir = "Assets/_Project/Art/Sky/";
            foreach (var f in new[] { "sky_window.png", "sky_full.png" })
                AssetDatabase.ImportAsset(dir + f, ImportAssetOptions.ForceUpdate);
            var m = Mat("Sky", Shader.Find("LOV/Sky"), null);
            m.SetTexture("_Window", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "sky_window.png"));
            m.SetTexture("_Full", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "sky_full.png"));
            EditorUtility.SetDirty(m);
            return m;
        }

        [System.Serializable] private class TerrainLayer { public string name; public float tile_m; }
        [System.Serializable] private class TerrainLayers { public int size; public TerrainLayer[] layers; }

        /// <summary>The ground's scanned layers (tools/art/terrain_pack.py), tiled as the pack says.</summary>
        private static Material GroundMaterial()
        {
            const string dir = "Assets/_Project/Art/Terrain/";
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(dir + "ground_layers.json");
            if (json == null) throw new System.Exception("ground_layers.json missing — run tools/art/terrain_pack.py");
            var info = JsonUtility.FromJson<TerrainLayers>(json.text);
            if (info.layers.Length != 5) throw new System.Exception($"the ground shader takes 5 layers, the pack has {info.layers.Length}");

            var m = Mat("Ground", Shader.Find("LOV/Ground"), null);
            var tile = Vector4.zero;
            long bytes = 0;
            for (int i = 0; i < 5; i++)
            {
                foreach (var map in new[] { "albedo", "normal" })
                {
                    string path = $"{dir}ground_{i}_{info.layers[i].name}_{map}.png";
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    if (tex == null) throw new System.Exception($"{path} missing — run tools/art/terrain_pack.py");
                    m.SetTexture(map == "albedo" ? $"_Albedo{i}" : $"_Normal{i}", tex);
                    bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
                    if (i == 0) Debug.Log($"[LOV] ground {map}: {tex.width}x{tex.height} {tex.graphicsFormat}");
                }
                if (i < 4) tile[i] = info.layers[i].tile_m;
                else m.SetFloat("_Tile4", info.layers[i].tile_m);
            }
            m.SetVector("_Tile", tile);
            // The ground close to, for the soldier's view (PLAN §12.127): one texture, laid as the pack says.
            const string nearPath = dir + "ground_near_detail.png";
            var near = AssetDatabase.LoadAssetAtPath<Texture2D>(nearPath);
            if (near == null) throw new System.Exception($"{nearPath} missing — run tools/art/terrain_pack.py --near 1024");
            m.SetTexture("_NearDetail", near);
            m.SetVector("_Near", new Vector4(9f, 15f, 2f, near.width));
            bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(near);
            // One mip level of bias. Measured on a still frame (TAA on): near-ground
            // shimmer 0.424 mean |dL*| at 1, 0.317 at 1.5, 0.242 at 2; through the
            // field glasses the softening at 2 is barely visible.
            m.SetFloat("_GradScale", 2f);
            EditorUtility.SetDirty(m);
            Debug.Log($"[LOV] ground layers: 5 x (albedo + normal), {bytes / 1048576f:F1} MB in memory");
            return m;
        }

        [System.Serializable] private class PlantLayout { public float pitch_deg; }

        /// <summary>
        /// Every baked species in Art/Plants (tools/blender/plant_bake.py): its
        /// layout and a material made from its two atlases.
        /// </summary>
        private static PlantSet[] PlantSets()
        {
            const string dir = "Assets/_Project/Art/Plants";
            var sets = new System.Collections.Generic.List<PlantSet>();
            if (!AssetDatabase.IsValidFolder(dir)) return sets.ToArray();
            foreach (var guid in AssetDatabase.FindAssets("t:TextAsset", new[] { dir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".json")) continue;
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                var json = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_albedo.png");
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_normal.png");
                if (albedo == null || normal == null) throw new System.Exception($"{name}: atlas missing beside {path}");
                var m = Mat($"Plant {name}", Shader.Find("LOV/Foliage"), null);
                m.SetTexture("_Albedo", albedo);
                m.SetTexture("_Normal", normal);
                m.SetFloat("_Pitch", JsonUtility.FromJson<PlantLayout>(json.text).pitch_deg);
                m.SetVector("_MipBias", MipBiasFor(name));
                m.SetFloat("_Wind", WindFor(name));
                m.SetFloat("_Dither", name.Contains("grass") ? GrassDither : 0f);
                m.SetFloat("_FieldOcclusion", FieldOcclusionFor(name));
                EditorUtility.SetDirty(m);
                sets.Add(new PlantSet { Name = name, Layout = json, Material = m });
            }
            Debug.Log($"[LOV] plant species: {string.Join(", ", sets.ConvertAll(p => p.Name))}");
            return sets.ToArray();
        }

        /// <summary>
        /// Foliage mip bias (near, far, from m, to m), by measurement against
        /// Flicker (PLAN §7) with TAA at Very High, jitter 0.35: the broadleaf
        /// plants hold at 0.5 near; grass blades, a pixel or two wide at 25 m,
        /// need 1.0 (whole frame 0.70, foreground 1.10; at 1.5 the blades blur
        /// into blobs, at 0.5 the foreground shimmers at 1.46).
        /// </summary>
        public static Vector4 GrassBias = new Vector4(1.0f, 1.5f, 40, 90);
        public static float GrassDither = 0f;
        /// <summary>How much a species' neighbours shade its lower parts: grass grows in a dense sward, understory in thickets.</summary>
        public static float GrassFieldOcclusion = 0.7f;
        private static float FieldOcclusionFor(string species)
            => species.Contains("grass") ? GrassFieldOcclusion
             : species is "jacaranda" or "island_tree" ? 0.25f : 0.45f;

        private static Vector4 MipBiasFor(string species)
            => species.Contains("grass") ? GrassBias : new Vector4(BroadleafBias, 1.75f, 40, 90);

        /// <summary>
        /// The broadleaf plants' bias near the lens. It was 0.5 under TAA; the camera is on SMAA now
        /// (no jitter to resample the leaves by), and at 0.5 a bamboo at the closest zoom was a blur
        /// (the owner, playtest 6: "they need to be higher quality").
        /// </summary>
        public static float BroadleafBias = 0.15f;

        /// <summary>
        /// How far the top of a plant moves in the wind, in metres, by species: by how tall it is and
        /// how stiff. Bamboo and the palms' crowns sway; a tree's crown shifts; the ground plants stir.
        /// </summary>
        private static float WindFor(string species)
            => species.Contains("bamboo") ? 0.40f
             : species.Contains("palm") ? 0.28f
             : species.Contains("elephant") ? 0.14f
             : species.Contains("ficus") || species.Contains("jacaranda") || species.Contains("tree") || species.Contains("pachira") ? 0.16f
             : 0.06f;

        /// <summary>Metres of air for 63% haze on the massif (Mountain.shader).</summary>
        public static float MountainHaze = 2500f;

        [System.Serializable]
        private class BagAtlas { public int cols = 1, rows = 1; }

        /// <summary>How many times the sandbags' weave goes over one bag.</summary>
        public const int BagWeave = 2;

        /// <summary>
        /// The sandbag walls (Art/Structures, from sandbag_mesh.py): the meshes
        /// by name, and their material: the atlas, a cell a bag, with the
        /// cloth's unevenness tiled once over each cell as URP's detail map.
        /// </summary>
        private static BagSet Bags()
        {
            const string dir = "Assets/_Project/Art/Structures";
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/sandbags.json");
            if (json == null) { Debug.LogWarning("[LOV] no sandbag meshes — boxes stand in (run tools/blender/sandbag_mesh.py)"); return default; }
            AssetDatabase.ImportAsset($"{dir}/sandbags.fbx", ImportAssetOptions.ForceUpdate);
            foreach (var f in new[] { "albedo", "normal", "mask", "weave" })
                AssetDatabase.ImportAsset($"{dir}/sandbags_{f}.png", ImportAssetOptions.ForceUpdate);
            Texture2D Tex(string f) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/sandbags_{f}.png");

            var atlas = JsonUtility.FromJson<BagAtlas>(json.text);
            var m = Mat("Sandbags", Shader.Find("Universal Render Pipeline/Lit"), null);
            m.SetTexture("_BaseMap", Tex("albedo"));
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", Tex("normal"));
            m.SetFloat("_BumpScale", 1f);
            // One mask, two readers, as the soldiers' (SoldierBuilder.Material).
            m.SetTexture("_MetallicGlossMap", Tex("mask"));
            m.SetTexture("_OcclusionMap", Tex("mask"));
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_OcclusionStrength", 0.9f);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.SetTexture("_DetailAlbedoMap", Tex("weave"));
            // (Twice over a bag, and a little stronger: once over a bag the cloth was soft next to the earth over a man's
            // shoulder, its finest yarn 40 texels of the weave's 1024, a bag across 300 pixels; 2026-12-21, PLAN §12.158.)
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(atlas.cols * BagWeave, atlas.rows * BagWeave));
            m.SetFloat("_DetailAlbedoMapScale", 1.3f);
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.EnableKeyword("_OCCLUSIONMAP");
            m.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(m);

            var meshes = AssetDatabase.LoadAllAssetsAtPath($"{dir}/sandbags.fbx").OfType<Mesh>().OrderBy(x => x.name).ToArray();
            return new BagSet
            {
                Tall = meshes.Where(x => x.name.StartsWith("tall")).ToArray(),
                Low = meshes.Where(x => x.name.StartsWith("low")).ToArray(),
                Material = m,
            };
        }

        /// <summary>
        /// The firebase's built things (Art/Structures, from firebase_mesh.py): the trucks, the jeep, the
        /// tower's members and a bunker's timbers, by name, and the two materials they wear.
        /// </summary>
        private static StructureSet Structures()
        {
            const string dir = "Assets/_Project/Art/Structures";
            if (AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/firebase.json") == null)
            {
                Debug.LogWarning("[LOV] no firebase meshes: boxes stand in (run tools/blender/firebase_mesh.py)");
                return default;
            }
            AssetDatabase.ImportAsset($"{dir}/firebase.fbx", ImportAssetOptions.ForceUpdate);
            Material Worn(string name, string set)
            {
                foreach (var f in new[] { "albedo", "normal", "mask" }) AssetDatabase.ImportAsset($"{dir}/{set}_{f}.png", ImportAssetOptions.ForceUpdate);
                Texture2D Tex(string f) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{set}_{f}.png");
                var m = Mat(name, Shader.Find("Universal Render Pipeline/Lit"), null);
                m.SetTexture("_BaseMap", Tex("albedo"));
                m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_BumpMap", Tex("normal"));
                m.SetFloat("_BumpScale", 1f);
                // One mask, two readers, as the sandbags'.
                m.SetTexture("_MetallicGlossMap", Tex("mask"));
                m.SetTexture("_OcclusionMap", Tex("mask"));
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_OcclusionStrength", 0.85f);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.EnableKeyword("_NORMALMAP");
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_OCCLUSIONMAP");
                EditorUtility.SetDirty(m);
                return m;
            }
            var meshes = AssetDatabase.LoadAllAssetsAtPath($"{dir}/firebase.fbx").OfType<Mesh>().OrderBy(x => x.name).ToArray();
            Debug.Log($"[LOV] firebase: {meshes.Length} meshes, {meshes.Sum(x => x.triangles.Length / 3)} triangles ({string.Join(", ", meshes.Select(x => x.name))})");
            // The stores lying about a base and the concertina (clutter_mesh.py, PLAN §12.83), on both maps' bases.
            Material clutter = null;
            if (AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/clutter.json") != null)
            {
                AssetDatabase.ImportAsset($"{dir}/clutter.fbx", ImportAssetOptions.ForceUpdate);
                var stores = AssetDatabase.LoadAllAssetsAtPath($"{dir}/clutter.fbx").OfType<Mesh>().OrderBy(x => x.name).ToArray();
                meshes = meshes.Concat(stores).ToArray();
                clutter = Worn("Clutter", "clutter");
                Debug.Log($"[LOV] clutter: {stores.Length} meshes, {stores.Sum(x => x.triangles.Length / 3)} triangles ({string.Join(", ", stores.Select(x => x.name))})");
            }
            else Debug.LogWarning("[LOV] no clutter meshes: the wire is hoops and nothing lies about (run tools/blender/clutter_mesh.py)");
            // A landing zone's termite mounds and the earth thrown up along its holes (landing_zone_mesh.py, LZ X-Ray, PLAN §12.85).
            Material landingZone = null;
            if (AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/landing_zone.json") != null)
            {
                AssetDatabase.ImportAsset($"{dir}/landing_zone.fbx", ImportAssetOptions.ForceUpdate);
                var lz = AssetDatabase.LoadAllAssetsAtPath($"{dir}/landing_zone.fbx").OfType<Mesh>().OrderBy(x => x.name).ToArray();
                meshes = meshes.Concat(lz).ToArray();
                landingZone = Worn("Landing Zone", "landing_zone");
                Debug.Log($"[LOV] landing zone: {lz.Length} meshes, {lz.Sum(x => x.triangles.Length / 3)} triangles ({string.Join(", ", lz.Select(x => x.name))})");
            }
            else Debug.LogWarning("[LOV] no landing zone meshes: LZ X-Ray's positions are sandbags (run tools/blender/landing_zone_mesh.py)");
            // The M113 (armour_mesh.py, MatchOptions.Armour, PLAN §12.102), drawn by ArmourView where the simulation has one.
            Material armour = null;
            if (AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/armour.json") != null)
            {
                AssetDatabase.ImportAsset($"{dir}/armour.fbx", ImportAssetOptions.ForceUpdate);
                var m113 = AssetDatabase.LoadAllAssetsAtPath($"{dir}/armour.fbx").OfType<Mesh>().OrderBy(x => x.name).ToArray();
                meshes = meshes.Concat(m113).ToArray();
                armour = Worn("Armour", "armour");
                Debug.Log($"[LOV] armour: {m113.Length} meshes, {m113.Sum(x => x.triangles.Length / 3)} triangles ({string.Join(", ", m113.Select(x => x.name))})");
            }
            else Debug.LogWarning("[LOV] no armour meshes: a carrier is two boxes (run tools/blender/armour_mesh.py)");
            // The sourced boulders, logs, termite mounds, stores and tent, on every map (dressing_import.py, the Sketchfab
            // models the owner approved on 2026-12-06).
            Material dressing = null;
            if (AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/dressing.json") != null)
            {
                AssetDatabase.ImportAsset($"{dir}/dressing.fbx", ImportAssetOptions.ForceUpdate);
                var dress = AssetDatabase.LoadAllAssetsAtPath($"{dir}/dressing.fbx").OfType<Mesh>().OrderBy(x => x.name).ToArray();
                meshes = meshes.Concat(dress).ToArray();
                dressing = Worn("Dressing", "dressing");
                Debug.Log($"[LOV] dressing: {dress.Length} meshes, {dress.Sum(x => x.triangles.Length / 3)} triangles ({string.Join(", ", dress.Select(x => x.name))})");
            }
            else Debug.LogWarning("[LOV] no sourced dressing: no boulders, logs or tents (run tools/blender/dressing_import.py)");
            var set = new StructureSet { Meshes = meshes, Vehicles = Worn("Vehicles", "vehicles"), Timber = Worn("Structure Timber", "timber"), Clutter = clutter, LandingZone = landingZone, Armour = armour, Dressing = dressing };
            _lowlandSet = set;
            // The lowlands' (tools/blender/lowlands_mesh.py, Rice Fields): the firebase's trucks and bunker timbers, and its own
            // bamboo tower, sluice gates and cart.
            if (AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/lowlands.json") is TextAsset json)
            {
                AssetDatabase.ImportAsset($"{dir}/lowlands.fbx", ImportAssetOptions.ForceUpdate);
                var own = AssetDatabase.LoadAllAssetsAtPath($"{dir}/lowlands.fbx").OfType<Mesh>().OrderBy(x => x.name).ToArray();
                _lowlandOwn = own;
                var deck = JsonUtility.FromJson<LowlandLayout>(json.text).deck;
                _lowlandSet = new StructureSet
                {
                    Meshes = meshes.Concat(own).ToArray(), Vehicles = set.Vehicles, Timber = set.Timber, Clutter = clutter, LandingZone = landingZone, Armour = armour, Dressing = dressing,
                    Lowlands = Worn("Lowlands", "lowlands"), TowerPrefix = "bamboo_", TowerDeck = deck,
                };
                Debug.Log($"[LOV] lowlands: {own.Length} meshes, {own.Sum(x => x.triangles.Length / 3)} triangles, its tower's deck at {deck} m");
            }
            else Debug.LogWarning("[LOV] no lowlands meshes: Rice Fields has the firebase's tower (run tools/blender/lowlands_mesh.py)");
            return set;
        }

        /// <summary>The lowlands' built things (Structures() makes it beside the firebase's); and of its meshes, its own.</summary>
        private static StructureSet _lowlandSet;
        private static Mesh[] _lowlandOwn = new Mesh[0];

        /// <summary>
        /// Put what only a theatre's maps draw in its TheatreArt (TheatreArt.ProjectPath), for Build to bundle: these meshes,
        /// out of its StructureSet, and the project's textures these materials wear, off them. The materials stay in the
        /// game, so their shaders are the game's own; the theatre gives copies of them the textures when it has fetched them
        /// (Theatre.Take). Nothing in the scene then points at what is in the bundle, so none of it is in the download.
        /// </summary>
        private static void Fetched(Theatre t, string bundle, Mesh[] meshes, params Material[] materials)
        {
            string path = TheatreArt.ProjectPath(bundle);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var art = AssetDatabase.LoadAssetAtPath<TheatreArt>(path);
            if (art == null) { art = ScriptableObject.CreateInstance<TheatreArt>(); AssetDatabase.CreateAsset(art, path); }
            var binds = new List<TheatreArt.Binding>();
            foreach (var m in materials.Where(x => x != null).Distinct())
            {
                foreach (var prop in m.GetTexturePropertyNames())
                {
                    if (!(m.GetTexture(prop) is Texture2D tex) || !AssetDatabase.GetAssetPath(tex).StartsWith("Assets/_Project/Art/")) continue;
                    binds.Add(new TheatreArt.Binding { Material = m.name, Property = prop, Texture = tex });
                    m.SetTexture(prop, null);
                }
                EditorUtility.SetDirty(m);
            }
            art.Meshes = meshes ?? new Mesh[0];
            art.Textures = binds.ToArray();
            EditorUtility.SetDirty(art);
            var own = new HashSet<Mesh>(art.Meshes);
            var set = t.Structures;
            if (set.Meshes != null) set.Meshes = set.Meshes.Where(x => !own.Contains(x)).ToArray();
            t.Structures = set;
            t.Bundle = bundle;
            Debug.Log($"[LOV] theatre {t.Id}: {art.Meshes.Length} meshes and {binds.Count} textures ({string.Join(", ", binds.Select(b => b.Texture.name).Distinct())}) to the bundle {bundle}");
        }

        [System.Serializable] private class LowlandLayout { public float deck; }

        /// <summary>
        /// What a call-in brings (Art/Structures/aircraft.fbx, from aircraft_import.py): the air strike's F-100
        /// and the medevac's UH-1B with its main rotor apart, on one atlas of their own colours.
        /// </summary>
        private static void Aircraft(CombatView combat)
        {
            const string dir = "Assets/_Project/Art/Structures";
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/aircraft.json");
            if (json == null)
            {
                Debug.LogWarning("[LOV] no aircraft: a call-in is heard and not seen (run tools/blender/aircraft_import.py)");
                return;
            }
            AssetDatabase.ImportAsset($"{dir}/aircraft.fbx", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset($"{dir}/aircraft_albedo.png", ImportAssetOptions.ForceUpdate);
            var meshes = AssetDatabase.LoadAllAssetsAtPath($"{dir}/aircraft.fbx").OfType<Mesh>().ToArray();
            combat.Jet = meshes.FirstOrDefault(x => x.name == "jet");
            combat.Huey = meshes.FirstOrDefault(x => x.name == "huey");
            combat.Rotor = meshes.FirstOrDefault(x => x.name == "huey_rotor");
            var m = Mat("Aircraft", Shader.Find("Universal Render Pipeline/Lit"), null);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/aircraft_albedo.png"));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.32f);
            m.SetFloat("_Metallic", 0f);
            // Both faces: the helicopter's windows are open, and through them the inside of its cabin is
            // the backs of its walls. Drawn one-sided, the sky showed through it, white.
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            combat.Aircraft = m;
            // The mast, from the helicopter's own origin: the script's metres forward of its middle (its nose is
            // to -x as it is built here) and to its left.
            var hub = System.Text.RegularExpressions.Regex.Match(json.text, @"""hub"":\s*\[\s*(-?[\d.]+),\s*(-?[\d.]+)");
            float hx = hub.Success ? float.Parse(hub.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : 0f;
            float hy = hub.Success ? float.Parse(hub.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) : 0f;
            combat.RotorHub = new Vector3(-hx, 0f, -hy);
            // Where its crew sit: its cargo doorways (their middle, at the floor) and its pilots' seats. The script's
            // (x, y, z) is (-x, z, -y) here.
            combat.HueyDoors = Points(json.text, "doors").ToArray();
            combat.HueyPilots = Points(json.text, "pilots").ToArray();
            Debug.Log($"[LOV] aircraft: {string.Join(", ", meshes.Select(x => $"{x.name} {x.triangles.Length / 3}"))}; rotor hub {combat.RotorHub}; jet bounds {combat.Jet?.bounds}; huey bounds {combat.Huey?.bounds}; " +
                      $"doors {string.Join(" ", combat.HueyDoors)}; pilots {string.Join(" ", combat.HueyPilots)}");
        }

        /// <summary>The points listed under a key of aircraft.json (each [x, y, z, ...] of the Blender script's), in Unity's space.</summary>
        private static System.Collections.Generic.IEnumerable<Vector3> Points(string json, string key)
        {
            int at = json.IndexOf($"\"{key}\"", System.StringComparison.Ordinal);
            if (at < 0) yield break;
            int open = json.IndexOf('[', at), depth = 0, end = open;
            for (; end < json.Length; end++)
            {
                if (json[end] == '[') depth++;
                else if (json[end] == ']' && --depth == 0) break;
            }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(json.Substring(open + 1, end - open - 1), @"\[([^\[\]]*)\]"))
            {
                var n = m.Groups[1].Value.Split(',').Select(v => float.Parse(v.Trim(), inv)).ToArray();
                if (n.Length >= 3) yield return new Vector3(-n[0], n[2], -n[1]);
            }
        }

        /// <summary>A baked prop set (Art/Props): lit like the plants, without wind, leaf glow or field shade.</summary>
        private static PlantSet PropSet(string name)
        {
            const string dir = "Assets/_Project/Art/Props";
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/{name}.json");
            if (json == null) return default;
            foreach (var f in new[] { "albedo", "normal" }) AssetDatabase.ImportAsset($"{dir}/{name}_{f}.png", ImportAssetOptions.ForceUpdate);
            var m = Mat($"Prop {name}", Shader.Find("LOV/Foliage"), null);
            m.SetTexture("_Albedo", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_albedo.png"));
            m.SetTexture("_Normal", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_normal.png"));
            m.SetFloat("_Pitch", JsonUtility.FromJson<PlantLayout>(json.text).pitch_deg);
            m.SetFloat("_Wind", 0f);
            m.SetFloat("_Translucency", 0f);
            m.SetFloat("_FieldOcclusion", 0f);
            m.SetVector("_MipBias", new Vector4(0.25f, 0.75f, 40, 90));
            EditorUtility.SetDirty(m);
            return new PlantSet { Name = name, Layout = json, Material = m };
        }

        private static VolumeProfile PostProfile()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(p, PostProfilePath);
            }
            foreach (var c in p.components.ToArray()) { p.Remove(c.GetType()); Object.DestroyImmediate(c, true); }

            // A filmic curve, a bloom with a tight threshold so only the sky and
            // flashes bloom, and a vignette. PLAN §6's stack, kept small: each
            // piece subtle enough that turning it off is noticeable but turning
            // it on is not obvious.
            // Neutral, not ACES: with the scanned ground and the photographed
            // sky, ACES pushed every band's saturation past the reference's
            // (sky/treeline/far/near 20/28/37/33 against 11/17/22/34), and
            // Neutral lands near it (14/17/29/29) at the same white balance.
            var tone = p.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.6f);
            var vig = p.Add<Vignette>(true);
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);
            var col = p.Add<ColorAdjustments>(true);
            // The grade, found by measurement against TARGET.jpg's bands (the
            // search is in the commit that set it). Exposure for the ground, and
            // the sky held up on its own (SkyLighting.SkyStops, a graduated
            // filter): the reference's sky is far brighter than its ground, more
            // than one physical exposure gives. Sum of band |dL*| 52.4 -> 29.9.
            // §12.83: the blacks taken down (the frame had none: its darkest 2% at L* 29 against the reference's 4), the
            // highs up and less colour taken out, with the light above. On the usual view the bands' |dL*| 47.8 -> 31.8,
            // the treeline 43.9 -> 40.3 (40.2), the median 46.8 -> 41.3 (41.0).
            col.postExposure.Override(0.4f);
            col.contrast.Override(8f);
            col.saturation.Override(-10f);
            var lgg = p.Add<LiftGammaGain>(true);
            lgg.lift.Override(new Vector4(1, 1, 1, -0.04f));
            lgg.gamma.Override(new Vector4(1, 1, 1, -0.06f));
            lgg.gain.Override(new Vector4(1, 1, 1, 0.1f));
            foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        private static Material Lit(string name, Color c, float smoothness)
        {
            var m = Mat(name, Shader.Find("Universal Render Pipeline/Lit"), null);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Mat(string name, Shader shader, Material _)
        {
            if (shader == null) throw new System.Exception($"shader for {name} not found");
            string path = $"{MaterialDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;
            PruneStale(m);
            return m;
        }

        /// <summary>
        /// Drop saved properties the current shader does not declare. A material
        /// keeps every property it ever had, so a rewritten shader leaves texture
        /// references to files that no longer exist.
        /// </summary>
        private static void PruneStale(Material m)
        {
            var so = new SerializedObject(m);
            foreach (var list in new[] { "m_TexEnvs", "m_Floats", "m_Colors", "m_Ints" })
            {
                var props = so.FindProperty("m_SavedProperties." + list);
                if (props == null) continue;
                for (int i = props.arraySize - 1; i >= 0; i--)
                {
                    string name = props.GetArrayElementAtIndex(i).FindPropertyRelative("first").stringValue;
                    if (!m.HasProperty(name)) props.DeleteArrayElementAtIndex(i);
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
