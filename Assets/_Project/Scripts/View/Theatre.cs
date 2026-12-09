using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// A theatre (PLAN §12.27, M0; Stage 6 of the plan the owner approved on 2026-10-12): the art and the rules of
    /// a country, which a map names and the world is built in. The firebase's is the Central Highlands: its scanned
    /// ground, its plants and where they grow, its trucks, tower, bunkers and sandbags, its sky and the Chu Pong
    /// massif on its horizon.
    ///
    /// All of it was the views' own, set into each by SceneBuilder and read as constants: the world could be the
    /// firebase and nothing else. Now the views take it from the theatre their map names when the world is built
    /// (GameRoot.BuildWorld), so a second map in a second country brings a second theatre and nothing in the views
    /// changes.
    /// </summary>
    [Serializable]
    public sealed class Theatre
    {
        public string Id;
        [Header("The ground")]
        public Material Ground;
        [Header("The horizon")]
        public TextAsset MountainHeights, MountainLayout;
        public Material Mountains;
        [Header("The sky")]
        public Material Sky;
        public TextAsset SkyJson;
        [Header("Water (the lowlands: a river and paddies; none in the highlands)")]
        public Material RiverWater, PaddyWater;
        /// <summary>A bridge's timber: weathered planks, laid by the metre (RiverView builds the bridge to fit its river).</summary>
        public Material BridgeTimber;
        [Header("What stands on the ground")]
        public Material Foliage, FoliageDark, Wire, Vehicle, Sandbag, Timber;
        public PlantSet[] Plants = new PlantSet[0], Props = new PlantSet[0];
        public BagSet Bags;
        public StructureSet Structures;
        [Header("Where things grow and stand, metres (the simulation's x and z)")]
        /// <summary>The treeline's edge; the scrub's near and far edges; the wire's line; the firebase's east wall; the gap left in the wire where a lane runs out through it.</summary>
        public double TreelineZ = -24, ScrubNearZ = -10.5, ScrubFarZ = -22, WireZ = 3.9, FirebaseEastX = -21, LaneGate = 3.4;

        [Header("Fetched when one of its maps is chosen (PLAN §12.82)")]
        /// <summary>
        /// The bundle with what of this theatre only its maps draw (TheatreArt, StreamingAssets/Theatres/&lt;Bundle&gt;);
        /// empty: everything it has is in the game's download.
        /// </summary>
        public string Bundle = "";

        [NonSerialized] private bool _taken;

        /// <summary>Whether it has all its art: its bundle's taken, or it has none.</summary>
        public bool Ready => string.IsNullOrEmpty(Bundle) || _taken;

        /// <summary>
        /// Take what the bundle brought: its meshes among the built things, and its textures on copies of the materials
        /// they belong to (the game's own have none of them, so that they are not in its download). Once.
        /// </summary>
        /// <summary>What was taken from the bundle: its meshes, and the materials given its textures. The card a match is
        /// made under draws each once (<see cref="Warmup.Fetched"/>), or the first look at a place with them in it waits.</summary>
        [NonSerialized] public Mesh[] TakenMeshes = new Mesh[0];
        [NonSerialized] public Material[] TakenMaterials = new Material[0];

        public void Take(TheatreArt art)
        {
            if (_taken || art == null) return;
            _taken = true;
            var wanted = new HashSet<string>(art.Textures.Select(b => b.Material));
            var copies = new Dictionary<string, Material>();
            Material Own(Material m)
            {
                if (m == null || !wanted.Contains(m.name)) return m;
                if (!copies.TryGetValue(m.name, out var c)) copies[m.name] = c = new Material(m) { name = m.name };
                return c;
            }
            var s = Structures;
            s.Meshes = (s.Meshes ?? new Mesh[0]).Concat(art.Meshes).ToArray();
            s.Vehicles = Own(s.Vehicles); s.Timber = Own(s.Timber); s.Lowlands = Own(s.Lowlands);
            Structures = s;
            BridgeTimber = Own(BridgeTimber);
            Plants = Plants.Select(p => { p.Material = Own(p.Material); return p; }).ToArray();
            Props = Props.Select(p => { p.Material = Own(p.Material); return p; }).ToArray();
            foreach (var b in art.Textures)
                if (copies.TryGetValue(b.Material, out var c)) c.SetTexture(b.Property, b.Texture);
            TakenMeshes = art.Meshes;
            TakenMaterials = copies.Values.ToArray();
            Debug.Log($"[LOV] theatre {Id}: {art.Meshes.Length} meshes and {art.Textures.Length} textures taken from its bundle, on {copies.Count} materials");
        }

        /// <summary>
        /// Fetch the bundle and take it, if it is not yet. In the browser, from beside the build (and the browser's cache
        /// after the first time); in the editor, from the project, at once.
        /// </summary>
        public IEnumerator Fetch()
        {
            if (Ready) yield break;
#if UNITY_EDITOR
            FetchNow();
#else
            var watch = System.Diagnostics.Stopwatch.StartNew();
            // (A phone that fetched the ASTC data fetches the art packed the same way, PLAN §12.105.)
            string url = $"{Application.streamingAssetsPath}/{(Page.Astc() ? TheatreArt.AstcFolder : TheatreArt.Folder)}/{Bundle}";
            using (var req = UnityWebRequestAssetBundle.GetAssetBundle(url))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[LOV] theatre {Id}: its bundle did not come ({url}: {req.error}); its maps are built without it");
                    _taken = true;
                    yield break;
                }
                var bundle = DownloadHandlerAssetBundle.GetContent(req);
                var load = bundle.LoadAssetAsync<TheatreArt>(TheatreArt.AssetName);
                yield return load;
                Take(load.asset as TheatreArt);
                Debug.Log($"[LOV] theatre {Id}: fetched in {watch.ElapsedMilliseconds} ms ({req.downloadedBytes / 1048576.0:F2} MB)");
            }
#endif
        }

        /// <summary>The editor's fetch, at once: the project's asset as it is. (In the browser it is fetched, under the card.)</summary>
        public void FetchNow()
        {
            if (Ready) return;
#if UNITY_EDITOR
            var art = UnityEditor.AssetDatabase.LoadAssetAtPath<TheatreArt>(TheatreArt.ProjectPath(Bundle));
            if (art == null) Debug.LogError($"[LOV] theatre {Id}: no {TheatreArt.ProjectPath(Bundle)} (SceneBuilder makes it)");
            Take(art);
#else
            Debug.LogError($"[LOV] theatre {Id}: its world built before its bundle was fetched; it is built without it");
#endif
        }

        /// <summary>Give each view what is the theatre's, before the world is built in it.</summary>
        public void Dress(GameRoot root)
        {
            if (root.GroundView != null && Ground != null) root.GroundView.Material = Ground;
            if (root.Mountains != null)
            {
                root.Mountains.Heights = MountainHeights;
                root.Mountains.Layout = MountainLayout;
                root.Mountains.Material = Mountains;
            }
            if (root.CoverView != null)
            {
                root.CoverView.SandbagMaterial = Sandbag;
                root.CoverView.TimberMaterial = Timber;
                root.CoverView.Bags = Bags;
                root.CoverView.Structures = Structures;
            }
            var d = root.Dressing;
            if (d != null)
            {
                d.Foliage = Foliage; d.FoliageDark = FoliageDark; d.Wire = Wire; d.Vehicle = Vehicle;
                d.Timber = Timber; d.Sandbag = Sandbag;
                d.Plants = Plants; d.Props = Props;
                d.TreelineZ = TreelineZ; d.ScrubNearZ = ScrubNearZ; d.ScrubFarZ = ScrubFarZ;
                d.WireZ = WireZ; d.FirebaseEastX = FirebaseEastX; d.LaneGate = LaneGate;
            }
            // The sky, and the light it gives (SkyLighting reads its photograph again).
            if (Sky != null && RenderSettings.skybox != Sky)
            {
                RenderSettings.skybox = Sky;
                var light = UnityEngine.Object.FindAnyObjectByType<SkyLighting>();
                if (light != null) { light.SkyMaterial = Sky; if (SkyJson != null) light.SkyJson = SkyJson; light.Apply(); }
            }
        }
    }
}
