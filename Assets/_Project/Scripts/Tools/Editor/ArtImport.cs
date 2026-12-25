using UnityEditor;
using UnityEngine;

namespace LanesOfVietnam.Tools
{
    /// <summary>
    /// Import settings for the project's art, enforced rather than clicked.
    ///
    /// Unity's defaults would quietly spoil the sky: the importer caps a
    /// texture at 2048 (the window is 2560 wide, cut to keep 40 px per degree
    /// at a 19 degree lens) and rescales a non-power-of-two image to the
    /// nearest power of two. The ground's layers must be crunched,
    /// with anisotropic filtering. Rules by folder, so every file that lands there
    /// is treated the same and the settings live in a diff.
    /// </summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        /// <summary>Crunch quality for the sky and the ground's layers (0-100).</summary>
        public const int CrunchQuality = 75;

        private void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            string p = assetPath.Replace('\\', '/');

            if (p.StartsWith("Assets/_Project/Art/Sky/"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.maxTextureSize = 4096;
                // The window is only ever magnified (40 texels a degree against
                // 57 screen pixels at 1080p through a 19 degree lens), so it
                // needs no mips; and with mips Unity will not compress it,
                // because 1040 stops dividing by four three levels down.
                ti.mipmapEnabled = p.EndsWith("sky_full.png");
                ti.wrapModeU = p.EndsWith("sky_full.png") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 1;
                ti.alphaSource = TextureImporterAlphaSource.None;
                // Crunched DXT. "CompressedHQ" has no format the WebGL build
                // accepts at this size, and Unity quietly shipped the window
                // as raw RGBA: 10.2 MB, 63% of the whole build.
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = true;
                ti.compressionQuality = CrunchQuality;
            }
            else if ((p.StartsWith("Assets/_Project/Art/Plants/") || p.StartsWith("Assets/_Project/Art/Props/")) && p.EndsWith(".png"))
            {
                // Baked plant atlases (tools/blender/plant_bake.py). The normal
                // atlas is not a Unity normal map: it holds the bake frame's x
                // and y, the occlusion and the sunlit term, read as plain linear data.
                bool albedo = p.EndsWith("_albedo.png");
                ti.textureType = TextureImporterType.Default;
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.sRGBTexture = albedo;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;          // the bake already dilated the colour under the cut-outs
                ti.maxTextureSize = 4096;
                // The map dressing (PLAN §12.106-108) put 4.4 MB on the download and took it past §12.80's 12 s (13.3 s
                // at 25 Mbit/s, PLAN §12.111). Every lighting atlas at 1024: what it holds (the bake frame, occlusion,
                // sun) changes slowly across a leaf, and half its size is not seen at the game's distance. And the
                // two species seen only far off, the palms and the big trees, at 1024 in all.
                string species = System.IO.Path.GetFileNameWithoutExtension(p).Replace("_albedo", "").Replace("_normal", "");
                // (2026-12-23, the owner: "even out graphics and textures to it's all the same rez and quality", and the frame
                // rate first: every plant at 1024, colour and light alike. At 2048 five species' colour was 27 MB of the GPU's
                // memory, a fifth of all the textures, for leaves seen at ten metres and more. PLAN, "Textures evened out", 2026-12-23.)
                ti.maxTextureSize = 1024;
                ti.mipmapEnabled = true;
                // Alpha-tested leaves thin out with distance as mips average
                // their coverage down; this keeps each mip's coverage at the cutoff.
                ti.mipMapsPreserveCoverage = albedo;
                ti.alphaTestReferenceValue = 0.5f;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 2;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = true;
                ti.compressionQuality = CrunchQuality;
            }
            else if (p.StartsWith("Assets/_Project/Art/Soldiers3D/") && p.EndsWith(".png"))
            {
                // The 3D soldiers' atlas (tools/blender/soldier_rig.py): albedo,
                // a tangent-space normal map, and a linear mask (metallic,
                // occlusion, -, smoothness). Baked at 2048, shipped at 1024: a
                // man is at most ~330 px tall at full zoom, and 1024 over his
                // atlas is ~540 texels a metre.
                bool normal = p.EndsWith("_normal.png");
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = p.EndsWith("_albedo.png");
                // The cloth mask (2026-12-09): where on him the weave's detail falls, in its alpha (URP Lit's
                // detail mask); and the weaves themselves, which tile over his atlas and so repeat.
                bool weave = System.IO.Path.GetFileName(p).StartsWith("cloth_");
                ti.alphaSource = p.EndsWith("_mask.png") || p.EndsWith("_cloth.png") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = false;
                // Six men now: the colour at 1024, the normal and the mask at 512
                // (they carry cloth grain and soft occlusion, not edges).
                // (2026-12-23: in the soldier's view a man is a metre from the camera, and at 1024 his colour was 540 texels a
                // metre against the ground's 680 and more: his colour at 2048 now, his normal and mask at 1024. PLAN, "Textures evened out", 2026-12-23.)
                // (The normal and the mask kept at 512: at 1024 they put 3.2 MB on the download, which is at its budget.)
                ti.maxTextureSize = p.EndsWith("_albedo.png") ? 2048 : 512;
                ti.mipmapEnabled = true;
                ti.wrapMode = weave ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 2;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = true;
                ti.compressionQuality = CrunchQuality;
            }
            else if (p.StartsWith("Assets/_Project/Art/Structures/") && p.EndsWith(".png"))
            {
                // The sandbag walls (tools/blender/sandbag_mesh.py): an atlas of
                // albedo, tangent-space normal and a linear mask (-, occlusion,
                // -, smoothness), a cell a bag; and the cloth's unevenness,
                // tiled over each bag as a detail map: its light and dark about
                // 0.5, read linear, because URP doubles what it reads.
                bool normal = p.EndsWith("_normal.png");
                // (And the bridge's planks, laid by the metre: RiverView, the lowlands' Bridge Timber.)
                bool weave = p.Contains("_weave") || p.Contains("/planks_");
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = p.EndsWith("_albedo.png");
                ti.alphaSource = p.EndsWith("_mask.png") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = false;
                // (The map dressing's props at 1024 as well: a crate or a drum is never near enough for more, PLAN §12.111.)
                // (2026-12-23, textures evened out: 2048 for what the soldier's view has at arm's length, the sandbags; the
                // trucks and the jeep, the aircraft and the props at 1024 with the plants: the download is at its budget.)
                ti.maxTextureSize = p.EndsWith("_albedo.png") && p.Contains("/sandbags_") ? 2048 : 1024;
                ti.mipmapEnabled = true;
                ti.wrapMode = weave ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 4;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = true;
                ti.compressionQuality = CrunchQuality;
            }
            else if ((p.StartsWith("Assets/_Project/Art/Weapons/guns_") || p.StartsWith("Assets/_Project/Art/Weapons/radio_")) && p.EndsWith(".png"))
            {
                // The sourced weapons' atlas (tools/blender/weapons_import.py): colour, a cell a weapon.
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.textureType = TextureImporterType.Default;
                // (guns_mask.png, the steel's metal in R and its sheen in A, is data: linear, its alpha its own.
                // Read as colour with no alpha, every gun was drawn at full smoothness: chrome.)
                bool data = p.EndsWith("_mask.png");
                ti.sRGBTexture = !data;
                ti.alphaSource = data ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                // (A rifle was 190 pixels long at the closest zoom, and the atlas at 1024; in the soldier's view the rifle in his
                // hands fills a third of the screen: the guns' colour and finish at 2048, as the men's. PLAN, "Textures evened out", 2026-12-23.)
                ti.maxTextureSize = p.EndsWith("/guns_albedo.png") ? 2048 : 1024;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 2;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = true;
                ti.compressionQuality = CrunchQuality;
            }
            else if (p.StartsWith("Assets/_Project/Art/Weapons/") && p.EndsWith(".png"))
            {
                // The weapons' palette (tools/blender/weapons.py): a texel a material, read exactly.
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Point;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (p.StartsWith("Assets/_Project/Art/FX/") && p.EndsWith(".png"))
            {
                // The fighting's sheets (tools/art/fx_atlas.py): smoke as colour times
                // alpha with its alpha, fire as colour on black. Clamped, with mips (a
                // puff is anything from a few pixels to half the screen), and neither
                // squared up nor scaled: the frames are found by their pixels.
                bool smoke = p.EndsWith("fx_smoke.png");
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaSource = smoke ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = false;          // the colour is already times its alpha
                ti.npotScale = TextureImporterNPOTScale.None;
                // (4096: the smoke's atlas is 4096 tall since the Blender-baked fire's smoke, PLAN §12.63.)
                ti.maxTextureSize = 4096;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.anisoLevel = 1;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = true;
                ti.compressionQuality = CrunchQuality;
            }
            else if (p.StartsWith("Assets/_Project/Art/Terrain/ground_") && p.EndsWith(".png"))
            {
                // One albedo (+ height in alpha) and one normal per layer
                // (tools/art/terrain_pack.py), crunched: DXT alone gave the
                // WebGL build 11 MB for four layers, and Brotli barely touches
                // DXT data. Crunch does not take texture arrays, hence the pairs.
                bool normal = p.EndsWith("_normal.png");
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                // The near detail (PLAN §12.127) is four channels of brightness over the average, not a colour: linear.
                bool nearDetail = p.Contains("/ground_near_");
                ti.sRGBTexture = !normal && !nearDetail;
                ti.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
                // The dry grass (PLAN §12.108) at 1024: it lies in patches over the floor, and the download is over
                // budget without it (PLAN §12.111).
                // And the near detail at 1024: at 2048 it was 1.8 MB crunched, the largest texture in the build (PLAN §12.127).
                ti.maxTextureSize = p.Contains("_dry_grass_") || nearDetail ? 1024 : 2048;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                // The ground is seen at a few degrees: without anisotropy the
                // mip chain blurs it to mush within 30 m.
                ti.anisoLevel = 8;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = true;
                ti.compressionQuality = CrunchQuality;
            }
        }

        private void OnPreprocessModel()
        {
            var mi = (ModelImporter)assetImporter;
            string p = assetPath.Replace('\\', '/');
            if (p.StartsWith("Assets/_Project/Art/Soldiers3D/soldier_") && !p.EndsWith("_poses.fbx"))
            {
                // The soldiers' bodies. SoldierBuilder makes their avatar (from a
                // T-pose), their material and their Animator; the importer brings
                // only the mesh and the bones: Generic without an avatar ("None"
                // imports the body unskinned, as a plain mesh). Readable, so a
                // fallen man's pose can be baked into a plain mesh.
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importBlendShapes = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.importVisibility = false;
                mi.optimizeGameObjects = false;
                mi.isReadable = true;
                mi.meshCompression = Compression;
                mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.CalculateMikk;
                mi.skinWeights = ModelImporterSkinWeights.Standard;
            }
            else if (p.StartsWith("Assets/_Project/Art/Weapons/"))
            {
                // The weapons: plain meshes with their marker empties; SoldierBuilder makes the material.
                // (Their material has no normal map, so no tangents: a third of every vertex.)
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importBlendShapes = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.meshCompression = Compression;
                mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.None;
            }
            else if (p.StartsWith("Assets/_Project/Art/Structures/"))
            {
                // Built structures: plain meshes, their material made by
                // SceneBuilder. Readable, so the dressing can combine them.
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importBlendShapes = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.isReadable = true;
                mi.meshCompression = Compression;
                mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.CalculateMikk;
            }
            else if (p.StartsWith("Assets/_Licensed/Mixamo/"))
            {
                // Mixamo's clips (PLAN §12.3): Humanoid, each on the avatar of
                // its own skeleton (Mixamo's, T-posed), retargeted at run time.
                // Root motion is left in the clip for its measured speed and
                // not applied: the simulation owns where a man is.
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importCameras = false;
                mi.importLights = false;
                // Unity's own choice of keys and their packing, at the same errors as before (PLAN §12.82: 5.1 MB of
                // clips with keyframe reduction alone).
                mi.animationCompression = ModelImporterAnimationCompression.Optimal;
            }
        }

        /// <summary>
        /// The meshes are stored quantised in the build and unpacked as it loads (PLAN §12.82: they were 19.8 MB of the
        /// download, stored as floats). Medium keeps a position to well under a millimetre across the firebase's set.
        /// </summary>
        public const ModelImporterMeshCompression Compression = ModelImporterMeshCompression.Medium;

        /// <summary>
        /// Import again the plant atlases, the ground's layers and the structures' atlases, after their rules have changed (PLAN §12.111).
        /// <code>tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.ArtImport.ReimportTextures</code>
        /// </summary>
        public static void ReimportTextures()
        {
            int n = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Art/Plants", "Assets/_Project/Art/Terrain", "Assets/_Project/Art/Structures", "Assets/_Project/Art/Soldiers3D", "Assets/_Project/Art/Weapons" }))
                {
                    AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
                    n++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            UnityEngine.Debug.Log($"[LOV] reimported {n} textures");
        }

        /// <summary>
        /// Import again every model these rules cover, after a rule has changed (a rule alone touches only what is
        /// imported after it).
        /// <code>tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.ArtImport.Reimport</code>
        /// </summary>
        public static void Reimport()
        {
            var dirs = new[] { "Assets/_Project/Art/Soldiers3D", "Assets/_Project/Art/Weapons", "Assets/_Project/Art/Structures", "Assets/_Licensed/Mixamo" };
            int n = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Model", dirs))
                {
                    AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
                    n++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            // And the limbs SoldierBuilder cut from the bodies, which are meshes of their own, not models.
            int limbs = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/_Project/Art/Soldiers3D" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".asset")) continue;
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null || MeshUtility.GetMeshCompression(mesh) == Compression) continue;
                MeshUtility.SetMeshCompression(mesh, Compression);
                EditorUtility.SetDirty(mesh);
                limbs++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[LOV] reimported {n} models; {limbs} limbs compressed");
        }
    }
}
