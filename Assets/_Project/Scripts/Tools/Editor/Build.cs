using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LanesOfVietnam.Tools
{
    /// <summary>
    /// WebGL builds from the command line, and the size report PLAN §2 is
    /// judged against.
    ///
    /// <code>
    /// tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.Build.WebGL
    /// tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.Build.WebGL -lovScene Assets/_Project/Scenes/Main.unity -lovOut Builds/web -lovDev
    /// tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.Build.EmptyFloor
    /// </code>
    ///
    /// Every build prints each file it produced and the total, and writes the
    /// same numbers to <c>size.json</c> beside the build, so a size claim is a
    /// file anyone can read rather than a number someone remembers.
    /// </summary>
    public static class Build
    {
        public const string MainScene = "Assets/_Project/Scenes/Main.unity";
        public const string EmptyScene = "Assets/_Project/Scenes/Empty.unity";

        /// <summary>
        /// PLAN §10 step 0: the size of an empty URP scene, which is the floor
        /// every other build is measured against. Whatever this costs is the
        /// engine, not the game.
        /// </summary>
        public static void EmptyFloor()
        {
            MakeEmptyScene();
            Run(EmptyScene, "Builds/empty-floor", development: false);
        }

        /// <summary>
        /// PLAN §12.9: what each engine module costs once something uses it.
        /// Builds the empty scene once per <c>LOV_PROBE_*</c> define (see
        /// <c>View/Diagnostics/ModuleProbe.cs</c>) and prints each against the
        /// probe-free floor. <c>-lovProbes a,b,c</c> picks the variants.
        /// </summary>
        public static void ModuleDeltas()
        {
            MakeEmptyScene();
            var target = UnityEditor.Build.NamedBuildTarget.WebGL;
            string saved = PlayerSettings.GetScriptingDefineSymbols(target);
            var variants = (Arg("-lovProbes") ?? "NONE,PARTICLES,TERRAIN,ASSETBUNDLE,ANIMATION,ALL").Split(',');
            var sizes = new System.Collections.Generic.Dictionary<string, long>();
            try
            {
                foreach (var v in variants)
                {
                    string def = v == "NONE" ? "" : "LOV_PROBE_" + v;
                    PlayerSettings.SetScriptingDefineSymbols(target, string.IsNullOrEmpty(saved) ? def : (def == "" ? saved : saved + ";" + def));
                    string outDir = $"Builds/probe-{v.ToLowerInvariant()}";
                    Run(EmptyScene, outDir, development: false);
                    var initial = Directory.GetFiles(Path.Combine(outDir, "Build")).Sum(f => new FileInfo(f).Length);
                    sizes[v] = initial;
                }
            }
            finally
            {
                PlayerSettings.SetScriptingDefineSymbols(target, saved);
            }
            long floor = sizes.TryGetValue("NONE", out long f0) ? f0 : 0;
            foreach (var kv in sizes)
            {
                Debug.Log($"[LOV] module {kv.Key,-12} initial {kv.Value / 1048576.0:F2} MB   delta {(kv.Value - floor) / 1048576.0:+0.00;-0.00} MB");
            }
        }

        public static void WebGL()
        {
            string scene = Arg("-lovScene") ?? MainScene;
            string outDir = Arg("-lovOut") ?? "Builds/web";
            bool dev = Environment.GetCommandLineArgs().Contains("-lovDev");
            // The game's scene is made by SceneBuilder from what is on disk, every time: built from the scene file as
            // it last happened to be saved, a build was whatever game that was. (On 2026-10-14 the saved one was
            // playtest 7's, and a build from it measured 5 MB lighter and half a millisecond faster than the game.)
            if (scene == MainScene) SceneBuilder.BuildMain();
            Run(scene, outDir, dev);
            // A phone's data, its textures packed as ASTC, beside the desktop's (PLAN §12.105). -lovNoPhone leaves it out.
            if (!Environment.GetCommandLineArgs().Contains("-lovNoPhone")) Phone(scene, outDir, dev);
        }

        /// <summary>
        /// The phone's data (PLAN §12.105). A phone's graphics read ASTC and not the desktop's DXT, and given DXT the engine
        /// unpacks every texture to raw pixels: four to eight times the memory, which is what a phone's browser closes a tab
        /// for. So the game is built a second time with ASTC, into Builds/.phone, and only its data file is kept, beside the
        /// desktop's as <c>web-astc.data.br</c>; the page fetches it on a phone that reads ASTC (index.html). The code is the
        /// same build's, so the loader, the framework and the WebAssembly are shared (Unity's manual, "Texture compression"
        /// in the Web section, builds desktop and mobile this way). The theatres' bundles too, as <c>Theatres-astc</c>.
        /// </summary>
        private static void Phone(string scene, string outDir, bool development)
        {
            // (Not in the Library: Unity refuses to build into its own work folders, "Invalid build path", and the build
            // failed there on the Mac, 2026-12-07. Builds/ is ignored by git as the Library is.)
            const string tmp = "Builds/.phone";
            // (Named as the desktop build is, so its files are web.*: its loader is not used, but the names are its own.)
            string phoneOut = Path.Combine(tmp, Path.GetFileName(Path.GetFullPath(outDir)));
            var saved = EditorUserBuildSettings.webGLBuildSubtarget;
            double seconds = 0;
            try
            {
                EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC;
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                Directory.CreateDirectory(tmp);
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { scene },
                    locationPathName = phoneOut,
                    target = BuildTarget.WebGL,
                    subtarget = (int)WebGLTextureSubtarget.ASTC,
                    options = development ? BuildOptions.Development : BuildOptions.None,
                };
                var report = BuildPipeline.BuildPlayer(opts);
                if (report.summary.result != BuildResult.Succeeded) Fail($"the phone's build {report.summary.result}: {report.summary.totalErrors} errors");
                seconds = report.summary.totalTime.TotalSeconds;
                var data = Directory.GetFiles(Path.Combine(phoneOut, "Build"), "*.data*").SingleOrDefault();
                if (data == null) Fail("the phone's build made no data file");
                string name = Path.GetFileName(data);                        // web.data.br
                int dot = name.IndexOf(".data", StringComparison.Ordinal);
                string dest = Path.Combine(outDir, "Build", name.Substring(0, dot) + "-astc" + name.Substring(dot));
                File.Copy(data, dest, true);
                Debug.Log($"[LOV] build   phone data {new FileInfo(dest).Length / 1048576.0:F2} MB (ASTC) -> {dest}");
                Bundles(outDir, TheatreArtFolderAstc);
            }
            finally
            {
                EditorUserBuildSettings.webGLBuildSubtarget = saved;
            }
            // (The size report again, with the phone's files in it.)
            Report(outDir, scene, seconds);
        }

        private const string TheatreArtFolderAstc = LanesOfVietnam.View.TheatreArt.AstcFolder;

        private static void Run(string scene, string outDir, bool development)
        {
            if (!File.Exists(scene)) Fail($"no scene at {scene}");
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
            // The game fills the window (Assets/WebGLTemplates/Lanes): on the stock
            // template's 960x600 island a trackpad scrolled the page, not the camera.
            PlayerSettings.WebGL.template = "PROJECT:Lanes";
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = development ? BuildOptions.Development : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            if (s.result != BuildResult.Succeeded)
            {
                Fail($"build {s.result}: {s.totalErrors} errors — see the log");
            }
            Bundles(outDir);
            Report(outDir, scene, s.totalTime.TotalSeconds);
        }

        /// <summary>
        /// Each theatre's own art in a bundle beside the build, StreamingAssets/Theatres/&lt;name&gt;, fetched when one of its
        /// maps is chosen (PLAN §12.82; SceneBuilder makes the TheatreArt, View/Theatre.cs fetches it). LZMA, the smallest
        /// to fetch: it is unpacked once as it loads.
        /// </summary>
        private static void Bundles(string outDir, string folder = LanesOfVietnam.View.TheatreArt.Folder)
        {
            var arts = AssetDatabase.FindAssets("t:TheatreArt", new[] { "Assets/_Project/Art/Theatres" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            if (arts.Length == 0) return;
            var builds = arts.Select(p => new AssetBundleBuild
            {
                assetBundleName = Path.GetFileNameWithoutExtension(p),
                assetNames = new[] { p },
                addressableNames = new[] { LanesOfVietnam.View.TheatreArt.AssetName },
            }).ToArray();
            // (Each packing its own folder of the Library: a bundle built for one is not taken as up to date for the other.)
            string tmp = folder == LanesOfVietnam.View.TheatreArt.Folder ? "Library/LovBundles" : "Library/LovBundles-" + folder;
            Directory.CreateDirectory(tmp);
            var manifest = BuildPipeline.BuildAssetBundles(tmp, builds, BuildAssetBundleOptions.None, BuildTarget.WebGL);
            if (manifest == null) Fail("the theatres' bundles did not build");
            string dest = Path.Combine(outDir, "StreamingAssets", folder);
            Directory.CreateDirectory(dest);
            foreach (var b in builds)
            {
                File.Copy(Path.Combine(tmp, b.assetBundleName), Path.Combine(dest, b.assetBundleName), true);
                Debug.Log($"[LOV] build   bundle {b.assetBundleName}: {new FileInfo(Path.Combine(dest, b.assetBundleName)).Length / 1048576.0:F2} MB");
            }
        }

        /// <summary>Print and save every file's size. Compressed, because that is the download.</summary>
        private static void Report(string outDir, string scene, double seconds)
        {
            var files = Directory.GetFiles(outDir, "*", SearchOption.AllDirectories)
                                 .Select(f => new FileInfo(f))
                                 .OrderByDescending(f => f.Length)
                                 .ToArray();
            long total = files.Sum(f => f.Length);
            // What a browser must fetch before the first frame: the loader and
            // the three compressed payloads. Everything else (template art,
            // streamed content) is outside that.
            // (A phone fetches its own data in place of the desktop's, PLAN §12.105: counted on its own line.)
            long initial = files.Where(f => f.DirectoryName.EndsWith("Build") && !f.Name.Contains("-astc."))
                                .Sum(f => f.Length);
            var phoneData = files.FirstOrDefault(f => f.DirectoryName.EndsWith("Build") && f.Name.Contains("-astc.data"));
            var deskData = files.FirstOrDefault(f => f.DirectoryName.EndsWith("Build") && f.Name.Contains(".data") && !f.Name.Contains("-astc."));
            long phoneInitial = phoneData != null && deskData != null ? initial - deskData.Length + phoneData.Length : 0;

            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append($"  \"scene\": \"{scene}\",\n");
            sb.Append($"  \"built\": \"{DateTime.UtcNow:O}\",\n");
            sb.Append($"  \"unity\": \"{Application.unityVersion}\",\n");
            sb.Append($"  \"buildSeconds\": {seconds:F1},\n");
            sb.Append($"  \"initialBytes\": {initial},\n");
            if (phoneInitial > 0) sb.Append($"  \"initialPhoneBytes\": {phoneInitial},\n");
            sb.Append($"  \"totalBytes\": {total},\n");
            sb.Append("  \"files\": {\n");
            for (int i = 0; i < files.Length; i++)
            {
                string rel = Path.GetRelativePath(outDir, files[i].FullName).Replace('\\', '/');
                sb.Append($"    \"{rel}\": {files[i].Length}{(i < files.Length - 1 ? "," : "")}\n");
                Debug.Log($"[LOV] build   {files[i].Length / 1048576.0,8:F2} MB  {rel}");
            }
            sb.Append("  }\n}\n");
            File.WriteAllText(Path.Combine(outDir, "size.json"), sb.ToString());
            Debug.Log($"[LOV] build   initial {initial / 1048576.0:F2} MB, total {total / 1048576.0:F2} MB, "
                      + (phoneInitial > 0 ? $"a phone's initial {phoneInitial / 1048576.0:F2} MB, " : "")
                      + $"{seconds:F0} s — {outDir}/size.json");
        }

        /// <summary>A camera and a light, nothing else. The floor.</summary>
        private static void MakeEmptyScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(EmptyScene));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(UniversalAdditionalCameraData));
            cam.tag = "MainCamera";
            var sun = new GameObject("Sun", typeof(Light));
            sun.GetComponent<Light>().type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            EditorSceneManager.SaveScene(scene, EmptyScene);
        }

        internal static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        internal static void Fail(string why)
        {
            Debug.LogError($"[LOV] {why}");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            throw new Exception(why);
        }
    }
}
