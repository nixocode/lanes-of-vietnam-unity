using System.IO;
using System.Linq;
using LanesOfVietnam.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering.Universal;

namespace LanesOfVietnam.Tools
{
    /// <summary>
    /// A contact sheet of the 3D soldiers in every state the game puts them in,
    /// through the real prefab, Animator, aim layer and hand IK: from the game's
    /// side (the camera looks along +z at men facing +x) and from the front.
    ///
    /// <code>tools/unity.sh -executeMethod LanesOfVietnam.Tools.SoldierPreview.Render</code>
    /// (with the GPU: not -nographics). Writes captures/soldiers/&lt;side&gt;.png.
    /// </summary>
    public static class SoldierPreview
    {
        // death: for the dead, the man's number (or -1 blast, -2 running); for the living, -1 a hit, -2 a reload, -3 a throw.
        private static (string name, float speed, int posture, bool aim, bool dead, int death, float t)[] States =
        {
            ("idle", 0, 0, false, false, 0, 1.3f), ("walk", 1.35f, 0, false, false, 0, 0.5f), ("run", 2.0f, 0, false, false, 0, 0.4f),
            ("aim", 0, 0, true, false, 0, 1f), ("walk+aim", 1.35f, 0, true, false, 0, 0.5f), ("flinch", 0, 0, false, false, -1, 0.6f),
            ("reload", 0, 0, false, false, -2, 1.2f), ("throw", 0, 0, false, false, -3, 0.8f),
            ("kneel", 0, 1, false, false, 0, 1f), ("kneel aim", 0, 1, true, false, 0, 1f), ("crouch walk", 1.1f, 1, false, false, 0, 0.5f),
            ("kneel hit", 0, 1, false, false, -1, 0.5f), ("prone", 0, 2, false, false, 0, 1f), ("crawl", 0.45f, 2, false, false, 0, 0.6f),
            ("prone aim", 0, 2, true, false, 0, 1f), ("dead 0", 0, 0, false, true, 0, 5f), ("dead 3", 0, 0, false, true, 3, 5f),
            ("dead 6", 0, 0, false, true, 6, 5f), ("blast", 0, 0, false, true, -1, 5f), ("dead kneeling", 0, 1, false, true, 0, 5f),
            ("dead prone", 0, 2, false, true, 0, 5f),
        };

        public static void Render()
        {
            Directory.CreateDirectory("captures/soldiers");
            foreach (var side in SoldierBuilder.Us.Concat(SoldierBuilder.Vc)) Sheet(side);
        }

        /// <summary>The upright states, large, to look at legs and kit: captures/soldiers/&lt;side&gt;_close.png.</summary>
        public static void RenderClose()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            States = new[] { ("bind", 0f, 0, false, false, 0, 0f), ("idle", 0f, 0, false, false, 0, 1.0f), ("walk a", 1.35f, 0, false, false, 0, 0.25f), ("walk b", 1.35f, 0, false, false, 0, 0.6f),
                             ("run", 2.0f, 0, false, false, 0, 0.3f), ("aim", 0f, 0, true, false, 0, 1f), ("kneel", 0f, 1, false, false, 0, 1f),
                             ("crouch walk", 1.1f, 1, false, false, 0, 0.4f) };
            foreach (var side in SoldierBuilder.Us.Concat(SoldierBuilder.Vc)) Sheet(side, 1.6f, "_close", 1.15f);
            States = orig;
        }

        /// <summary>
        /// Each man at rest, as near as the soldier's view comes (a metre of him, 1,000 pixels high), to see his cloth's
        /// weave (2026-12-09): captures/soldiers/&lt;side&gt;_weave.png.
        /// </summary>
        public static void RenderWeave()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            States = new[] { ("idle", 0f, 0, false, false, 0, 1.0f) };
            foreach (var side in SoldierBuilder.Us.Concat(SoldierBuilder.Vc)) Sheet(side, 2.6f, "_weave", 0.5f);
            States = orig;
        }

        /// <summary>The Americans' vests and straps in what bends them (PLAN §12.179): captures/soldiers/&lt;man&gt;_kit.png.</summary>
        public static void RenderKit()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            States = new[] { ("aim", 0f, 0, true, false, 0, 1f), ("aim", 0f, 0, true, false, 0, 1f), ("run", 2.0f, 0, false, false, 0, 0.3f), ("throw", 0f, 0, false, false, -3, 0.8f),
                             ("kneel aim", 0f, 1, true, false, 0, 1f), ("prone aim", 0f, 2, true, false, 0, 1f), ("dead 3", 0f, 0, false, true, 3, 5f) };
            foreach (var side in SoldierBuilder.Us) Sheet(side, 1.8f, "_kit", 0.85f);
            Shoulder = true;                                  // (and from behind, near)
            try { foreach (var side in SoldierBuilder.Us) Sheet(side, 1.8f, "_kitback", 0.6f); } finally { Shoulder = false; }
            States = orig;
        }

        private static bool Shoulder, BoltView;

        /// <summary>Each man's head and shoulders from behind, as near as the soldier's view (2026-12-10, the owner: "the back
        /// of the heads of the US soldiers ... looks terrible"): captures/soldiers/&lt;side&gt;_head.png.</summary>
        public static void RenderHead()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            States = new[] { ("idle", 0f, 0, false, false, 0, 1.0f) };
            Shoulder = true;
            try
            {
                foreach (var side in SoldierBuilder.Us.Concat(SoldierBuilder.Vc)) Sheet(side, 2.6f, "_head", 0.35f);
                // The same with the back faces culled: what of the look is the back faces'.
                var mats = SoldierBuilder.Us.Concat(SoldierBuilder.Vc).Select(x => AssetDatabase.LoadAssetAtPath<Material>($"{SoldierBuilder.Dir}/soldier_{x}.mat")).ToArray();
                var keep = mats.Select(m => (m.GetTexture("_BumpMap"), m.GetTexture("_OcclusionMap"))).ToArray();
                foreach (var m in mats) m.SetFloat("_Cull", 2f);
                try { foreach (var side in SoldierBuilder.Us.Concat(SoldierBuilder.Vc)) Sheet(side, 2.6f, "_head_flat", 0.35f); }
                finally
                {
                    for (int i = 0; i < mats.Length; i++)
                    {
                        mats[i].SetFloat("_Cull", 0f);
                    }
                }
            }
            finally { Shoulder = false; States = orig; }
        }

        /// <summary>One state through time, larger: captures/soldiers/&lt;side&gt;_&lt;name&gt;.png. Default the crawl.</summary>
        public static void RenderCycle()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            States = new[] { ("crawl 0", 0.45f, 2, false, false, 0, 0.1f), ("crawl 1", 0.45f, 2, false, false, 0, 0.45f),
                             ("crawl 2", 0.45f, 2, false, false, 0, 0.8f), ("crawl 3", 0.45f, 2, false, false, 0, 1.15f) };
            Sheet("us_a", 3f, "_crawl");
            States = orig;
        }

        /// <summary>Fieldcraft's acts through time: the two blows, into a trench and out of it: captures/soldiers/&lt;side&gt;_acts.png.</summary>
        public static void RenderActs()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            States = new[] { ("stab 0.15", 0f, 0, true, false, -4, 0.15f), ("stab 0.35", 0f, 0, true, false, -4, 0.35f), ("stab 0.6", 0f, 0, true, false, -4, 0.6f),
                             ("slash 0.2", 0f, 0, true, false, -5, 0.2f), ("slash 0.45", 0f, 0, true, false, -5, 0.45f),
                             ("in 0.2", 0f, 0, false, false, -6, 0.2f), ("in 0.5", 0f, 0, false, false, -6, 0.5f),
                             ("out 0.2", 0f, 0, false, false, -7, 0.2f), ("out 0.5", 0f, 0, false, false, -7, 0.5f), ("out 0.8", 0f, 0, false, false, -7, 0.8f) };
            foreach (var side in new[] { "us_a", "vc_a" }) Sheet(side, 1.6f, "_acts", 1.35f);
            States = orig;
        }

        /// <summary>
        /// The radio man: the set on his back, and the handset to his ear standing, kneeling, kneeling with his rifle
        /// up, and lying flat: captures/soldiers/us_a_radio.png.
        /// </summary>
        public static void RenderRadio()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            States = new[] { ("set", 0f, 0, false, false, 0, 1f), ("talk", 0f, 0, false, false, 0, 1.2f), ("kneel talk", 0f, 1, false, false, 0, 1.2f),
                             ("kneel aim talk", 0f, 1, true, false, 0, 1.2f), ("prone talk", 0f, 2, false, false, 0, 1.2f) };
            Dress = Enumerable.Repeat<System.Action<SoldierFigure>>(f => f.WearRadio(), States.Length).ToArray();
            Hurt = new System.Action<SoldierFigure>[] { null, f => f.Talk(true), f => f.Talk(true), f => f.Talk(true), f => f.Talk(true) };
            Sheet("us_a", 1.6f, "_radio", 1.35f);
            Hurt = null; Dress = null;
            States = orig;
        }

        /// <summary>
        /// A sniper working his bolt (SoldierFigure.Bolt, 2026-12-10), standing in the aim, at six moments of it:
        /// captures/soldiers/&lt;side&gt;_bolt.png, the M40 and the Mosin.
        /// </summary>
        public static void RenderBolt()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            foreach (var (side, gun) in new[] { ("us_a", "m40"), ("vc_a", "mosin") })
            {
                var at = new[] { 0f, 0f, 0.1f, 0.3f, 0.45f, 0.6f, 0.9f };
                States = at.Select(u => ($"bolt {u:F2}", 0f, 0, true, false, 0, u <= 0f ? 1f : 1f + SoldierFigure.BoltAfter + SoldierFigure.BoltSeconds * u)).ToArray();
                Carry = at.Select(_ => gun).ToArray();
                Play = at.Select((u, k) => k == 0 ? null : "bolt").ToArray();
                Shoulder = BoltView = true;
                try { Sheet(side, 1.6f, "_bolt", 0.45f); } finally { Shoulder = BoltView = false; }
            }
            Carry = null; Play = null;
            States = orig;
        }

        /// <summary>
        /// 2026-12-11: killed walking with his rifle up (down still going forward), and a grenade thrown at a run:
        /// captures/soldiers/us_a_moving.png.
        /// </summary>
        public static void RenderMoving()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            var states = new System.Collections.Generic.List<(string, float, int, bool, bool, int, float)>();
            foreach (float t in new[] { 0.3f, 0.6f, 1.0f, 1.5f, 4f }) states.Add(($"walk death {t:F1}", 1.0f, 0, true, false, -8, t));
            for (int k = 0; k < states.Count; k++) { var x = states[k]; states[k] = (x.Item1, x.Item2, x.Item3, false, true, -8, x.Item7); }
            States = states.ToArray();
            Sheet("us_a", 1.2f, "_walkdeath", 2.6f);
            var at = new[] { 0.2f, 0.45f, 0.7f, 0.95f, 1.3f };
            States = at.Select(t => ($"run throw {t:F2}", 3f, 0, false, false, 0, 1f + t)).ToArray();
            Play = at.Select(_ => "throw run").ToArray();
            Sheet("us_a", 1.2f, "_runthrow", 2.6f);
            Play = null;
            States = orig;
        }

        /// <summary>Every weapon, in the aim, in the game's view: captures/soldiers/&lt;side&gt;_arms.png.</summary>
        public static void RenderArms()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            foreach (var (side, arms) in new[] { ("us_a", new[] { "m16", "m60", "m79", "m3", "m40", "mortar" }), ("vc_a", new[] { "ak", "sks", "rpd", "ppsh", "mosin", "rpg" }) })
            {
                // (The first column's weapon is drawn before its palette is on the GPU in batch mode,
                // and comes out the colour of nothing: a spare column takes that.)
                var shown = new[] { arms[0] }.Concat(arms).ToArray();
                States = shown.Select(a => (a, 0f, 0, true, false, 0, 1f)).ToArray();
                Carry = shown;
                Sheet(side, 1.6f, "_arms", 1.15f);
            }
            Carry = null;
            States = orig;
        }

        /// <summary>
        /// Where a man lying or kneeling looks: the clip's own head, then with his eyes on a point
        /// 20 m to his front (SoldierFigure.Look): captures/soldiers/&lt;side&gt;_look.png.
        /// </summary>
        public static void RenderLook()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            // death -8: Look at his front before he is stepped.
            States = new[] { ("prone", 0f, 2, false, false, 0, 1f), ("prone", 0f, 2, false, false, 0, 1f), ("prone look", 0f, 2, false, false, -8, 1f),
                             ("prone aim look", 0f, 2, true, false, -8, 1f), ("kneel", 0f, 1, false, false, 0, 1f), ("kneel look", 0f, 1, false, false, -8, 1f) };
            foreach (var side in new[] { "us_a", "vc_c" }) Sheet(side, 1.6f, "_look", 1.15f);
            States = orig;
        }

        /// <summary>
        /// When each death clip starts to take him down: its length, when his body's middle has dropped a tenth of its
        /// height, and when it has gone 30 cm along the ground (the clips' own root curves). A clip that stands a
        /// second first is a slow death; SoldierBuilder starts those part way in.
        /// </summary>
        public static void DeathTimes()
        {
            foreach (var (role, _, _) in SoldierBuilder.Mixamo.Where(m => m.role.Contains("death") || m.role == "kneel_grenade" || m.role == "grenade"))
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath($"{SoldierBuilder.MixamoDir}/{role}.fbx").OfType<AnimationClip>().FirstOrDefault(x => !x.name.StartsWith("__"));
                if (clip == null) continue;
                AnimationCurve Curve(string prop)
                {
                    var b = AnimationUtility.GetCurveBindings(clip).FirstOrDefault(x => x.propertyName == prop);
                    return b.propertyName == null ? null : AnimationUtility.GetEditorCurve(clip, b);
                }
                var y = Curve("RootT.y"); var x = Curve("RootT.x"); var z = Curve("RootT.z");
                // (The right hand's reach, for the throws: its muscle curves are not a position, so the root only.)
                float drop = -1, gone = -1;
                if (y != null)
                    for (float t = 0; t <= clip.length; t += 1f / 30f)
                    {
                        if (drop < 0 && y.Evaluate(t) < y.Evaluate(0) * 0.9f) drop = t;
                        if (gone < 0 && x != null && z != null && new Vector2(x.Evaluate(t) - x.Evaluate(0), z.Evaluate(t) - z.Evaluate(0)).magnitude > 0.3f) gone = t;
                    }
                Debug.Log($"[LOV] {role}: {clip.length:F2} s; down a tenth at {drop:F2} s; 30 cm along at {gone:F2} s");
            }
        }

        /// <summary>
        /// The back of a man's head and helmet as the soldier's view sees it (SoldierView's numbers: the figure at
        /// ArmyView.FigureSize, the camera over his right shoulder at the default distance and pulled in all the way, the
        /// game's 50 degree lens and 0.5 m near plane), standing, kneeling and with his rifle up, then a close three-quarter
        /// view from behind and the battle view's long lens from behind: captures/heads/&lt;body&gt;_&lt;view&gt;.png.
        /// <code>tools/unity.sh -executeMethod LanesOfVietnam.Tools.SoldierPreview.RenderHeads</code>
        /// </summary>
        public static void RenderHeads()
        {
            Directory.CreateDirectory("captures/heads");
            const int W = 800, H = 600;
            // (-lovMen us_a,us_c: only those men.)
            var args = System.Environment.GetCommandLineArgs();
            int only = System.Array.IndexOf(args, "-lovMen");
            var men = only >= 0 ? args[only + 1].Split(',') : SoldierBuilder.Us.Concat(SoldierBuilder.Vc).ToArray();
            foreach (var side in men)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierBuilder.Dir}/soldier_{side}.prefab");
                var sun = new GameObject("sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 2.2f;
                sun.transform.rotation = Quaternion.Euler(50f, 140f, 0f);
                sun.shadows = LightShadows.Soft;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.62f, 0.70f, 0.78f);
                RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.55f);
                RenderSettings.ambientGroundColor = new Color(0.26f, 0.24f, 0.19f);
                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.transform.localScale = Vector3.one * 20f;
                ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.25f, 0.27f, 0.2f) };
                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                var cam = new GameObject("cam").AddComponent<Camera>();
                cam.targetTexture = rt;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
                cam.nearClipPlane = 0.5f;
                cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                var shot = new Texture2D(W, H, TextureFormat.RGB24, false);
                foreach (var (name, posture, aim) in new[] { ("stand", 0, false), ("kneel", 1, false), ("aim", 0, true), ("kneelaim", 1, true), ("bow", 1, false) })
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    var f = go.GetComponent<SoldierFigure>();
                    f.Animator.enabled = false;
                    go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 90, 0));
                    go.transform.localScale = Vector3.one * View.ArmyView.FigureSize;
                    typeof(SoldierFigure).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(f, null);
                    f.Settle(0f, posture, aim, false, 0);
                    for (float t = 0; t < 1f; t += 1f / 30f) f.Step(1f / 30f, 0f, posture, aim, false, 0);
                    Vector3 fwd = go.transform.forward, right = go.transform.right;
                    var head = f.Animator.GetBoneTransform(HumanBodyBones.Head);
                    Vector3 hp = head != null ? head.position : Vector3.up * 1.3f;
                    var off = f.HandsOffGun();
                    Debug.Log($"[LOV] heads: {side} {name}: right hand {off.right * 100:F0} cm off the grip, left {off.left * 100:F0} off the fore-end");
                    // (A bowed head, as the walk clips and a man looking at his ground hold it: 35 degrees, shared with the neck.)
                    if (name == "bow" && head != null)
                    {
                        var neck = f.Animator.GetBoneTransform(HumanBodyBones.Neck);
                        if (neck != null) neck.rotation = Quaternion.AngleAxis(15f, right) * neck.rotation;
                        head.rotation = Quaternion.AngleAxis(neck != null ? 20f : 35f, right) * head.rotation;
                        hp = head.position;
                    }
                    var views = new System.Collections.Generic.List<(string, Vector3, Quaternion, float)>();
                    // (SoldierView: the pivot over his right shoulder, the camera back along the line he looks, 10 degrees down.)
                    float shoulder = posture == 1 ? 1.0f : 1.45f;
                    var pivot = Vector3.up * (shoulder + SoldierView.AimOver) + right * SoldierView.AimRight;
                    var look = Quaternion.LookRotation(Quaternion.AngleAxis(10f, right) * fwd);
                    foreach (var (dist, tag) in new[] { (SoldierView.AimBack, "default"), ((float)SoldierShot.NearBack, "close") })
                        views.Add(($"{name}_{tag}", pivot - (look * Vector3.forward) * dist, look, (float)SoldierShot.Lens));
                    if (name == "stand" || name == "kneel" || name == "bow")
                    {
                        // (Three-quarters from behind, close; and the battle view's long lens from 30 m, behind and to his left.)
                        var q = Quaternion.AngleAxis(-40f, Vector3.up) * -fwd;
                        var at = hp + q * 1.3f + Vector3.up * 0.25f;
                        views.Add(($"{name}_rear34", at, Quaternion.LookRotation(hp - at), 40f));
                        var far = hp + q * 30f + Vector3.up * 12f;
                        views.Add(($"{name}_battle", far, Quaternion.LookRotation(hp + Vector3.down * 0.5f - far), 6f));
                    }
                    // (His front hand on his gun, close: from ahead on his left, from ahead on his right, from below.)
                    var hold = f.HandL.position;
                    foreach (var (tag, dir) in new[] { ("handl", fwd - right + Vector3.up * 0.4f), ("handr", fwd + right + Vector3.up * 0.4f), ("handu", fwd * 0.3f - Vector3.up) })
                    {
                        var at = hold + dir.normalized * 0.75f;
                        views.Add(($"{name}_{tag}", at, Quaternion.LookRotation(hold - at), 32f));
                    }
                    foreach (var (vname, pos, rot, fov) in views)
                    {
                        cam.fieldOfView = fov; cam.nearClipPlane = vname.Contains("_hand") ? 0.1f : 0.5f;
                        cam.transform.SetPositionAndRotation(pos, rot);
                        cam.Render();
                        RenderTexture.active = rt;
                        shot.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                        RenderTexture.active = null;
                        shot.Apply();
                        File.WriteAllBytes($"captures/heads/{side}_{vname}.png", shot.EncodeToPNG());
                    }
                    Object.DestroyImmediate(go);
                }
                Object.DestroyImmediate(rt);
                Debug.Log($"[LOV] heads: {side}");
            }
        }

        /// <summary>
        /// Where the back of each body's head samples its albedo: the triangles the head bone moves most, behind the head
        /// bone and above the neck, and how many of their texels are black (the bake's empty gaps): captures/heads/texels.txt.
        /// </summary>
        public static void HeadTexels()
        {
            Directory.CreateDirectory("captures/heads");
            var lines = new System.Collections.Generic.List<string>();
            foreach (var side in SoldierBuilder.Us.Concat(SoldierBuilder.Vc))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierBuilder.Dir}/soldier_{side}.prefab");
                var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh = smr.sharedMesh;
                string tp = $"{SoldierBuilder.Dir}/soldier_{side}_albedo.png";
                var raw = new Texture2D(2, 2);
                raw.LoadImage(File.ReadAllBytes(tp));
                var verts = mesh.vertices; var uv = mesh.uv; var w = mesh.boneWeights; var binds = mesh.bindposes; var bones = smr.bones;
                int head = System.Array.FindIndex(bones, b => b != null && b.name == "head");
                var hc = binds[head].inverse.MultiplyPoint3x4(Vector3.zero);
                var fwd = (binds[head].inverse.MultiplyVector(Vector3.forward)).normalized;
                int n = 0, black = 0; Vector2 lo = Vector2.one, hi = Vector2.zero;
                var tri = mesh.triangles;
                var shown = new System.Collections.Generic.HashSet<int>();
                for (int v = 0; v < verts.Length; v++)
                {
                    var b = w[v];
                    int most = b.weight0 >= b.weight1 && b.weight0 >= b.weight2 && b.weight0 >= b.weight3 ? b.boneIndex0 : b.weight1 >= b.weight2 && b.weight1 >= b.weight3 ? b.boneIndex1 : b.weight2 >= b.weight3 ? b.boneIndex2 : b.boneIndex3;
                    if (most != head) continue;
                    n++;
                    var c = raw.GetPixelBilinear(uv[v].x, uv[v].y);
                    if (c.r + c.g + c.b < 0.12f) { black++; lo = Vector2.Min(lo, uv[v]); hi = Vector2.Max(hi, uv[v]); }
                }
                lines.Add($"{side}: head verts {n}, black-sampled {black}, their uv from ({lo.x:F3},{lo.y:F3}) to ({hi.x:F3},{hi.y:F3}); head at {hc}");
            }
            File.WriteAllLines("captures/heads/texels.txt", lines);
            foreach (var l in lines) Debug.Log("[LOV] " + l);
        }

        /// <summary>The texels each body's head triangles cover (the head bone moving all three corners most), white on black:
        /// captures/heads/&lt;body&gt;_headuv.png, the albedo's size, for tools/art/hair.py.</summary>
        public static void HeadUv()
        {
            Directory.CreateDirectory("captures/heads");
            foreach (var side in SoldierBuilder.Us.Concat(SoldierBuilder.Vc))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierBuilder.Dir}/soldier_{side}.prefab");
                var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh = smr.sharedMesh; var uv = mesh.uv; var w = mesh.boneWeights; var bones = smr.bones;
                int head = System.Array.FindIndex(bones, b => b != null && b.name == "head");
                bool Head(int v)
                {
                    var b = w[v];
                    int most = b.weight0 >= b.weight1 && b.weight0 >= b.weight2 && b.weight0 >= b.weight3 ? b.boneIndex0 : b.weight1 >= b.weight2 && b.weight1 >= b.weight3 ? b.boneIndex1 : b.weight2 >= b.weight3 ? b.boneIndex2 : b.boneIndex3;
                    return most == head;
                }
                const int N = 2048;
                var px = new Color32[N * N];
                var tri = mesh.triangles;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    if (!Head(tri[i]) || !Head(tri[i + 1]) || !Head(tri[i + 2])) continue;
                    Vector2 a = uv[tri[i]] * N, b2 = uv[tri[i + 1]] * N, c = uv[tri[i + 2]] * N;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b2.x, c.x)))), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b2.x, c.x))));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b2.y, c.y)))), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b2.y, c.y))));
                    float area = (b2.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b2.y - a.y);
                    if (Mathf.Abs(area) < 1e-6f) continue;
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            var p = new Vector2(x + 0.5f, y + 0.5f);
                            float u = ((b2.x - p.x) * (c.y - p.y) - (c.x - p.x) * (b2.y - p.y)) / area;
                            float v = ((c.x - p.x) * (a.y - p.y) - (a.x - p.x) * (c.y - p.y)) / area;
                            if (u < -0.002f || v < -0.002f || 1 - u - v < -0.002f) continue;
                            px[y * N + x] = new Color32(255, 255, 255, 255);
                        }
                }
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                tex.SetPixels32(px); tex.Apply();
                File.WriteAllBytes($"captures/heads/{side}_headuv.png", tex.EncodeToPNG());
            }
        }

        /// <summary>
        /// The hair: each body's triangles the head bone moves whose albedo is dark and unsaturated, painted white into
        /// captures/heads/&lt;body&gt;_hairuv.png, and every other triangle that samples the same texels painted grey (a
        /// texel shared with the rest of him: recolouring it would recolour that too). Logged: their count, where they
        /// sit on the head (bind pose, the head bone's height), and the colour.
        /// </summary>
        public static void HairUv()
        {
            Directory.CreateDirectory("captures/heads");
            foreach (var side in SoldierBuilder.Us.Concat(SoldierBuilder.Vc))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierBuilder.Dir}/soldier_{side}.prefab");
                var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh = smr.sharedMesh; var uv = mesh.uv; var w = mesh.boneWeights; var bones = smr.bones; var verts = mesh.vertices;
                var raw = new Texture2D(2, 2);
                raw.LoadImage(File.ReadAllBytes($"{SoldierBuilder.Dir}/soldier_{side}_albedo.png"));
                int head = System.Array.FindIndex(bones, b => b != null && b.name == "head");
                var hc = mesh.bindposes[head].inverse.MultiplyPoint3x4(Vector3.zero);
                int Most(int v)
                {
                    var b = w[v];
                    return b.weight0 >= b.weight1 && b.weight0 >= b.weight2 && b.weight0 >= b.weight3 ? b.boneIndex0 : b.weight1 >= b.weight2 && b.weight1 >= b.weight3 ? b.boneIndex1 : b.weight2 >= b.weight3 ? b.boneIndex2 : b.boneIndex3;
                }
                const int N = 2048;
                var px = new Color32[N * N];
                var tri = mesh.triangles;
                int hair = 0, shared = 0; Color sum = Color.black; Vector3 lo = Vector3.one * 9, hi = -Vector3.one * 9;
                var hairTris = new System.Collections.Generic.List<int>();
                var isHair = new bool[tri.Length / 3];
                for (int i = 0; i < tri.Length; i += 3)
                {
                    if (Most(tri[i]) != head || Most(tri[i + 1]) != head || Most(tri[i + 2]) != head) continue;
                    var cu = (uv[tri[i]] + uv[tri[i + 1]] + uv[tri[i + 2]]) / 3f;
                    var c = raw.GetPixelBilinear(cu.x, cu.y);
                    Color.RGBToHSV(c, out _, out float sat, out float val);
                    if (val > 0.32f || sat > 0.45f) continue;
                    isHair[i / 3] = true; hair++; sum += c;
                    var pc = (verts[tri[i]] + verts[tri[i + 1]] + verts[tri[i + 2]]) / 3f - hc;
                    lo = Vector3.Min(lo, pc); hi = Vector3.Max(hi, pc);
                }
                void Fill(int i, Color32 col, bool only0)
                {
                    Vector2 a = uv[tri[i]] * N, b2 = uv[tri[i + 1]] * N, c = uv[tri[i + 2]] * N;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b2.x, c.x)))), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b2.x, c.x))));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b2.y, c.y)))), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b2.y, c.y))));
                    float area = (b2.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b2.y - a.y);
                    if (Mathf.Abs(area) < 1e-6f) return;
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float u = ((b2.x - x - 0.5f) * (c.y - y - 0.5f) - (c.x - x - 0.5f) * (b2.y - y - 0.5f)) / area;
                            float v = ((c.x - x - 0.5f) * (a.y - y - 0.5f) - (a.x - x - 0.5f) * (c.y - y - 0.5f)) / area;
                            if (u < -0.01f || v < -0.01f || 1 - u - v < -0.01f) continue;
                            if (only0) { if (px[y * N + x].r == 255) { px[y * N + x] = col; shared++; } }
                            else px[y * N + x] = col;
                        }
                }
                for (int i = 0; i < tri.Length; i += 3) if (isHair[i / 3]) Fill(i, new Color32(255, 255, 255, 255), false);
                for (int i = 0; i < tri.Length; i += 3) if (!isHair[i / 3]) Fill(i, new Color32(128, 128, 128, 255), true);
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                tex.SetPixels32(px); tex.Apply();
                File.WriteAllBytes($"captures/heads/{side}_hairuv.png", tex.EncodeToPNG());
                Debug.Log($"[LOV] hair {side}: {hair} triangles, colour {(hair > 0 ? sum / hair : Color.black)}, from {lo} to {hi} of the head bone, texels shared with other triangles {shared}");
            }
        }

        /// <summary>What is under given pixels of the close three-quarter view from behind, kneeling (RenderHeads' kneel_rear34):
        /// the triangle, its uv, the albedo there and the bone that moves it most. <c>-lovPick body:x,y;x,y...</c></summary>
        public static void Pick()
        {
            var args = System.Environment.GetCommandLineArgs();
            int k = System.Array.IndexOf(args, "-lovPick");
            var spec = args[k + 1].Split(':');
            string side = spec[0];
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierBuilder.Dir}/soldier_{side}.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var f = go.GetComponent<SoldierFigure>();
            f.Animator.enabled = false;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 90, 0));
            go.transform.localScale = Vector3.one * ArmyView.FigureSize;
            typeof(SoldierFigure).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(f, null);
            f.Settle(0f, 1, false, false, 0);
            for (float t = 0; t < 1f; t += 1f / 30f) f.Step(1f / 30f, 0f, 1, false, false, 0);
            var smr = f.Body;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var col = new GameObject("col").AddComponent<MeshCollider>();
            col.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            col.sharedMesh = baked;
            Physics.SyncTransforms();
            var head = f.Animator.GetBoneTransform(HumanBodyBones.Head);
            Vector3 hp = head.position, fwd = go.transform.forward;
            var q = Quaternion.AngleAxis(-40f, Vector3.up) * -fwd;
            var at = hp + q * 1.3f + Vector3.up * 0.25f;
            var cam = new GameObject("cam").AddComponent<Camera>();
            cam.fieldOfView = 40f; cam.aspect = 800f / 600f;
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(hp - at));
            var raw = new Texture2D(2, 2);
            raw.LoadImage(File.ReadAllBytes($"{SoldierBuilder.Dir}/soldier_{side}_albedo.png"));
            var mesh = smr.sharedMesh; var uv = mesh.uv; var w = mesh.boneWeights; var tri = mesh.triangles;
            foreach (var xy in spec[1].Split(';'))
            {
                var p = xy.Split(',');
                float x = float.Parse(p[0]), y = 600f - float.Parse(p[1]);
                var ray = cam.ScreenPointToRay(new Vector3(x * cam.pixelWidth / 800f, y * cam.pixelHeight / 600f, 0));
                // (By hand: a MeshCollider in a batch run's editor scene hits nothing.)
                var bv = baked.vertices; var m2w = smr.transform.localToWorldMatrix;
                int ti = -1; float best = float.MaxValue; Vector2 u = default;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    Vector3 a = m2w.MultiplyPoint3x4(bv[tri[i]]), b1 = m2w.MultiplyPoint3x4(bv[tri[i + 1]]), c1 = m2w.MultiplyPoint3x4(bv[tri[i + 2]]);
                    Vector3 e1 = b1 - a, e2 = c1 - a, pv = Vector3.Cross(ray.direction, e2);
                    float det = Vector3.Dot(e1, pv);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    var tv = ray.origin - a;
                    float bu = Vector3.Dot(tv, pv) / det; if (bu < 0 || bu > 1) continue;
                    var qv = Vector3.Cross(tv, e1);
                    float bw = Vector3.Dot(ray.direction, qv) / det; if (bw < 0 || bu + bw > 1) continue;
                    float d = Vector3.Dot(e2, qv) / det;
                    if (d <= 0 || d >= best) continue;
                    best = d; ti = i / 3;
                    u = uv[tri[i]] * (1 - bu - bw) + uv[tri[i + 1]] * bu + uv[tri[i + 2]] * bw;
                }
                if (ti < 0) { Debug.Log($"[LOV] pick {xy}: nothing"); continue; }
                var b = w[tri[ti * 3]];
                Debug.Log($"[LOV] pick {xy}: triangle {ti} uv ({u.x:F4},{u.y:F4}) texel ({u.x * 2048:F0},{(1 - u.y) * 2048:F0} from the top) albedo {raw.GetPixelBilinear(u.x, u.y)} "
                          + $"bone {smr.bones[b.boneIndex0].name} {b.weight0:F2} corners uv {uv[tri[ti * 3]]} {uv[tri[ti * 3 + 1]]} {uv[tri[ti * 3 + 2]]}");
            }
        }

        /// <summary>
        /// How far each texel of the hair is from his skin, over the head as it was bound, for tools/art/hair.py: the hair's
        /// triangles (all three corners the colour of the texel <c>-lovHair body:x,y;body:x,y</c> names) drawn into
        /// captures/heads/&lt;body&gt;_hairfade.png, red the distance from the nearest skin corner (warm and light, moved by
        /// the head or neck) in millimetres, 255 for 255 and further; alpha 255 where a hair triangle is.
        /// </summary>
        public static void HairFade()
        {
            Directory.CreateDirectory("captures/heads");
            var args = System.Environment.GetCommandLineArgs();
            int k = System.Array.IndexOf(args, "-lovHair");
            foreach (var one in args[k + 1].Split(';'))
            {
                var parts = one.Split(':'); string side = parts[0];
                var xy = parts[1].Split(',');
                int sx = int.Parse(xy[0]), sy = int.Parse(xy[1]);
                bool dark = parts.Length > 2 && parts[2] == "dark";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierBuilder.Dir}/soldier_{side}.prefab");
                var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh = smr.sharedMesh; var uv = mesh.uv; var w = mesh.boneWeights; var bones = smr.bones; var verts = mesh.vertices;
                var raw = new Texture2D(2, 2);
                raw.LoadImage(File.ReadAllBytes($"{SoldierBuilder.Dir}/soldier_{side}_albedo.png"));
                const int N = 2048;
                var flat = raw.GetPixel(sx, N - 1 - sy);
                int head = System.Array.FindIndex(bones, b => b != null && b.name == "head");
                int neck = System.Array.FindIndex(bones, b => b != null && b.name == "neck_01");
                int Most(int v)
                {
                    var b = w[v];
                    return b.weight0 >= b.weight1 && b.weight0 >= b.weight2 && b.weight0 >= b.weight3 ? b.boneIndex0 : b.weight1 >= b.weight2 && b.weight1 >= b.weight3 ? b.boneIndex1 : b.weight2 >= b.weight3 ? b.boneIndex2 : b.boneIndex3;
                }
                bool IsHair(int v)
                {
                    var c = raw.GetPixelBilinear(uv[v].x, uv[v].y);
                    return Mathf.Max(Mathf.Abs(c.r - flat.r), Mathf.Abs(c.g - flat.g), Mathf.Abs(c.b - flat.b)) < 0.03f;
                }
                bool IsSkin(int v)
                {
                    int m = Most(v); if (m != head && m != neck) return false;
                    var c = raw.GetPixelBilinear(uv[v].x, uv[v].y);
                    // (A dark-skinned man's skin, "body:x,y:dark": warm but not light.)
                    return dark ? c.r > c.b + 0.05f && c.r > c.g && (c.r + c.g + c.b) / 3f > 0.14f && !IsHair(v)
                                : c.r > c.b + 0.12f && (c.r + c.g + c.b) / 3f > 0.33f;
                }
                var skin = new System.Collections.Generic.List<Vector3>();
                Color tone = Color.black;
                for (int v = 0; v < verts.Length; v++) if (IsSkin(v)) { skin.Add(verts[v]); tone += raw.GetPixelBilinear(uv[v].x, uv[v].y); }
                tone /= Mathf.Max(1, skin.Count);
                File.WriteAllText($"captures/heads/{side}_skin.txt", $"{tone.r:F4} {tone.g:F4} {tone.b:F4}");
                var tri = mesh.triangles;
                var dist = new float[verts.Length];
                var px = new Color32[N * N];
                int hairTris = 0;
                // (Distances in the mesh's own units, which are the body's metres as bound.)
                float Near(int v)
                {
                    float best = float.MaxValue;
                    foreach (var p in skin) best = Mathf.Min(best, (p - verts[v]).sqrMagnitude);
                    return Mathf.Sqrt(best);
                }
                for (int v = 0; v < verts.Length; v++) dist[v] = -1f;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    if (!IsHair(tri[i]) || !IsHair(tri[i + 1]) || !IsHair(tri[i + 2])) continue;
                    hairTris++;
                    for (int j = 0; j < 3; j++) if (dist[tri[i + j]] < 0) dist[tri[i + j]] = Near(tri[i + j]);
                    Vector2 a = uv[tri[i]] * N, b2 = uv[tri[i + 1]] * N, c = uv[tri[i + 2]] * N;
                    float da = dist[tri[i]], db = dist[tri[i + 1]], dc = dist[tri[i + 2]];
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b2.x, c.x))) - 1), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b2.x, c.x))) + 1);
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b2.y, c.y))) - 1), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b2.y, c.y))) + 1);
                    float area = (b2.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b2.y - a.y);
                    if (Mathf.Abs(area) < 1e-6f) continue;
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float u = ((b2.x - x - 0.5f) * (c.y - y - 0.5f) - (c.x - x - 0.5f) * (b2.y - y - 0.5f)) / area;
                            float v = ((c.x - x - 0.5f) * (a.y - y - 0.5f) - (a.x - x - 0.5f) * (c.y - y - 0.5f)) / area;
                            // (A texel's width over the edge as well, so bilinear sampling along an edge reads a distance.)
                            if (u < -0.08f || v < -0.08f || 1 - u - v < -0.08f) continue;
                            float uu = Mathf.Clamp01(u), vv = Mathf.Clamp01(v), ww = Mathf.Clamp01(1 - u - v), s = uu + vv + ww;
                            float d = (uu * da + vv * db + ww * dc) / s;
                            byte mm = (byte)Mathf.Clamp(Mathf.RoundToInt(d * 1000f), 0, 254);
                            int at = y * N + x;
                            if (px[at].a == 0 || mm < px[at].r) px[at] = new Color32(mm, 0, 0, 255);
                        }
                }
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                tex.SetPixels32(px); tex.Apply();
                File.WriteAllBytes($"captures/heads/{side}_hairfade.png", tex.EncodeToPNG());
                Debug.Log($"[LOV] hair fade {side}: flat {flat}, {hairTris} hair triangles, {skin.Count} skin corners");
            }
        }

        /// <summary>For RenderArms: the weapon each column's man is given.</summary>
        private static string[] Carry;

        /// <summary>For RenderDoings: the act each column's man is started in (SoldierFigure.Act), or a blow by its number ("blow 2").</summary>
        private static string[] Play;

        /// <summary>
        /// What a man does besides walk, fire and die (the clips of 2026-10-10), each through its length:
        /// captures/soldiers/us_a_doings_a.png and _b.png.
        /// </summary>
        public static void RenderDoings()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            foreach (var (suffix, acts) in new[]
            {
                ("_doings_a", new (string act, int posture, float[] at)[]
                {
                    (SoldierFigure.BlastFall, 1, new[] { 0.25f, 0.6f, 1.0f, 1.5f, 1.9f, 2.3f }), (SoldierFigure.RubEyes, 0, new[] { 0.4f, 1.0f, 1.8f }),
                    (SoldierFigure.Dodge, 0, new[] { 0.2f, 0.45f, 0.8f }), (SoldierFigure.KneelFlinch, 1, new[] { 0.2f, 0.5f, 0.9f }),
                    (SoldierFigure.Dive, 2, new[] { 0.15f, 0.35f, 0.55f, 0.8f, 1.1f, 1.5f }),
                }),
                ("_doings_b", new (string act, int posture, float[] at)[]
                {
                    (SoldierFigure.SignalFollow, 1, new[] { 0.4f, 0.9f, 1.5f, 2.2f }), (SoldierFigure.SignalStay, 1, new[] { 0.4f, 0.9f, 1.5f, 2.2f }),
                    (SoldierFigure.LookAbout, 0, new[] { 1.0f, 2.5f }), (SoldierFigure.Inspect, 0, new[] { 1.0f, 2.5f }),
                }),
            })
            {
                var states = new System.Collections.Generic.List<(string, float, int, bool, bool, int, float)>();
                var play = new System.Collections.Generic.List<string>();
                foreach (var (act, posture, at) in acts)
                    foreach (float t in at) { states.Add(($"{act} {t:F2}", 0f, posture, false, false, 0, t)); play.Add(act); }
                States = states.ToArray(); Play = play.ToArray();
                Sheet("us_a", 1.4f, suffix, 1.25f);
            }
            States = orig; Play = null;
        }

        /// <summary>
        /// The acts of 2026-12-07 through their length: hit on his feet, at a run, walking with his rifle up; a leader's arm
        /// standing and from a knee; knocked flat and up again; and the throw from the ground: captures/soldiers/us_a_new_a.png
        /// and _new_b.png.
        /// </summary>
        public static void RenderNew()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            foreach (var (suffix, acts) in new[]
            {
                ("_new_a", new (string act, int posture, float[] at)[]
                {
                    (SoldierFigure.HitStand, 0, new[] { 0.15f, 0.4f, 0.8f }), (SoldierFigure.HitRun, 0, new[] { 0.15f, 0.4f, 0.7f }),
                    (SoldierFigure.HitWalk, 0, new[] { 0.15f, 0.4f, 0.7f }), (SoldierFigure.Charge, 0, new[] { 0.4f, 1.0f, 1.6f }),
                    (SoldierFigure.KneelPoint, 1, new[] { 0.4f, 1.0f, 1.6f }),
                }),
                ("_new_b", new (string act, int posture, float[] at)[]
                {
                    (SoldierFigure.KnockDown, 0, new[] { 0.2f, 0.5f, 0.9f, 1.4f, 2.2f, 3.0f, 3.8f, 4.6f }),
                }),
            })
            {
                var states = new System.Collections.Generic.List<(string, float, int, bool, bool, int, float)>();
                var play = new System.Collections.Generic.List<string>();
                foreach (var (act, posture, at) in acts)
                    foreach (float t in at) { states.Add(($"{act} {t:F2}", 0f, posture, false, false, 0, t)); play.Add(act); }
                if (suffix == "_new_b")
                    foreach (float t in new[] { 0.3f, 0.7f, 1.1f, 1.6f }) { states.Add(($"prone throw {t:F2}", 0f, 2, false, false, -3, t)); play.Add(null); }
                States = states.ToArray(); Play = play.ToArray();
                Sheet("us_a", 1.4f, suffix, 1.6f);
            }
            // PLAN §12.121: the grenade on the run, and shot walking on with his rifle up: captures/soldiers/us_a_new_c.png.
            {
                var states = new System.Collections.Generic.List<(string, float, int, bool, bool, int, float)>();
                var play = new System.Collections.Generic.List<string>();
                foreach (float t in new[] { 0.4f, 0.9f, 1.3f, 1.6f, 1.75f, 2.2f }) { states.Add(($"throw run {t:F2}", 4.0f, 0, false, false, -9, t)); play.Add(null); }
                foreach (float t in new[] { 0.3f, 0.8f, 1.3f, 2.2f }) { states.Add(($"walk death {t:F2}", 0.9f, 0, true, true, SoldierFigure.WalkCode, t)); play.Add(null); }
                States = states.ToArray(); Play = play.ToArray();
                Sheet("us_a", 1.4f, "_new_c", 1.6f);
            }
            States = orig; Play = null;
        }

        /// <summary>For RenderBatch: each column's walk on the march and at the double, and which way what killed him threw him.</summary>
        private static (int gait, int pace, float push)[] Own;

        /// <summary>
        /// The clips fetched on 2026-10-09, as the game plays them: each walk on the march and at the double
        /// through its stride, the kneeling reload and throw, and the new deaths: captures/soldiers/us_a_walks.png,
        /// _kneel.png and _deaths.png.
        /// </summary>
        public static void RenderBatch()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            var states = new System.Collections.Generic.List<(string, float, int, bool, bool, int, float)>();
            var own = new System.Collections.Generic.List<(int, int, float)>();
            for (int g = 0; g < SoldierBuilder.Marches.Length; g++)
                foreach (float t in new[] { 0.35f, 0.65f, 0.95f }) { states.Add(($"{SoldierBuilder.Marches[g]} 0.95 m/s", 0.95f, 0, false, false, 0, t)); own.Add((g, 0, 0f)); }
            for (int p = 0; p < SoldierBuilder.Doubles.Length; p++)
                foreach (float t in new[] { 0.3f, 0.5f, 0.7f }) { states.Add(($"{SoldierBuilder.Doubles[p]} 1.9 m/s", 1.9f, 0, false, false, 0, t)); own.Add((0, p, 0f)); }
            States = states.ToArray(); Own = own.ToArray();
            Sheet("us_a", 1.6f, "_walks", 1.15f);

            // The kneeling reload, and the kneeling throw through its length (to see where the grenade leaves his hand).
            states.Clear();
            foreach (float t in new[] { 0.5f, 1.2f, 2.0f }) states.Add(($"kneel reload {t:F1}", 0f, 1, false, false, -2, t));
            foreach (float t in new[] { 0.1f, 0.25f, 0.4f, 0.5f, 0.6f, 0.8f, 1.1f, 1.5f }) states.Add(($"kneel throw {t:F2}", 0f, 1, false, false, -3, t));
            States = states.ToArray(); Own = null;
            Sheet("us_a", 1.6f, "_kneel", 1.15f);

            // Each death through its fall, framed wide: some carry a man three metres. Seeds 8, 9, 10 are the three new
            // ones any man may fall by; the rest are by how he died: a burst behind him and in front of him, hit from
            // behind at a run, and the second from a knee.
            states.Clear(); own.Clear();
            void Dead(string name, int posture, int death, float push, float speed = 0f)
            {
                foreach (float t in new[] { 0.3f, 0.6f, 1.0f, 5f }) { states.Add((name, speed, posture, false, true, death, t)); own.Add((0, 0, push)); }
            }
            Dead("fall forward", 0, 8, 0f); Dead("left", 0, 9, 0f); Dead("knees", 0, 10, 0f);
            Dead("blast from behind", 0, -1, 1f); Dead("blast from in front", 0, -1, -1f);
            Dead("run, from behind", 0, -2, 1f, 1.9f); Dead("kneeling, second", 1, 2, 0f);
            States = states.ToArray(); Own = own.ToArray();
            Sheet("us_a", 1.2f, "_deaths", 2.6f);
            States = orig; Own = null;
        }

        /// <summary>
        /// The poses held for as long as they are wanted (2026-10-15: sitting, falling, swimming, treading water), each
        /// through its loop: captures/soldiers/us_a_held.png.
        /// </summary>
        public static void RenderHeld()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            var states = new System.Collections.Generic.List<(string, float, int, bool, bool, int, float)>();
            var play = new System.Collections.Generic.List<string>();
            foreach (var (pose, times) in new[] { ("Seated", new[] { 0.5f, 2f }), ("Falling", new[] { 0.3f, 0.9f }), ("Swim", new[] { 0.3f, 0.8f, 1.4f, 2.2f }), ("Tread", new[] { 0.5f, 1.5f }) })
                foreach (float t in times) { states.Add(($"{pose} {t:F1}", 0f, 0, false, false, 0, t)); play.Add("hold " + pose); }
            States = states.ToArray(); Play = play.ToArray(); Own = null;
            Sheet("us_a", 1.6f, "_held", 1.15f);
            States = orig; Play = null;
        }

        /// <summary>For RenderGore: what is done to each column's man as he is killed.</summary>
        private static System.Action<SoldierFigure>[] Hurt;
        /// <summary>What a column's man is given before he is posed, as the game gives it when he is made (the radio).</summary>
        private static System.Action<SoldierFigure>[] Dress;

        /// <summary>
        /// What a round and a burst leave on a man (the owner, 2026-10-10: "bullets hitting soldiers and blood
        /// splatters, body disfigurement and gore (with high cal + explosions)"), as the game does it: the hole a
        /// rifle round makes going in and coming out, a machine gun's two, a sniper's round taking his head, a
        /// forearm gone, and a burst close by taking three parts of him: captures/soldiers/us_a_gore_a.png, _b.png.
        /// </summary>
        public static void RenderGore()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            var states = new System.Collections.Generic.List<(string, float, int, bool, bool, int, float)>();
            var own = new System.Collections.Generic.List<(int, int, float)>();
            var hurt = new System.Collections.Generic.List<System.Action<SoldierFigure>>();
            void Killed(string name, int death, float push, float[] at, System.Action<SoldierFigure> how)
            {
                foreach (float t in at) { states.Add((name, 0f, 0, false, true, death, t)); own.Add((0, 0, push)); hurt.Add(how); }
            }
            // He faces +x: a round going -x strikes his front.
            Killed("rifle, from in front", 4, -1f, new[] { 0.15f, 5f }, f => f.Wound(Vector3.left, 0.045f + 0.035f * 1f, 12));
            Killed("rifle, from behind", 8, 1f, new[] { 0.15f, 5f }, f => f.Wound(Vector3.right, 0.045f + 0.035f * 1f, 30));
            Killed("machine gun", 0, -1f, new[] { 0.15f, 5f }, f =>
            {
                f.Wound(Vector3.left, 0.045f + 0.035f * 1.4f, 21);
                f.Wound(Quaternion.Euler(0, 12f, 0) * Vector3.left, 0.045f + 0.035f * 1.4f, 47);
            });
            States = states.ToArray(); Own = own.ToArray(); Hurt = hurt.ToArray();
            Sheet("us_a", 2.4f, "_gore_a", 1.5f);

            states.Clear(); own.Clear(); hurt.Clear();
            Killed("sniper: his head", 4, -1f, new[] { 0.2f, 0.6f, 5f }, f =>
            {
                f.Wound(Vector3.left, 0.045f + 0.035f * 1.9f, 8);
                f.Sever("head", Vector3.left * 2.5f + Vector3.up * 3f + Vector3.forward * 0.4f);
            });
            Killed("machine gun: a forearm", 9, -1f, new[] { 0.3f, 5f }, f =>
            {
                f.Wound(Vector3.left, 0.045f + 0.035f * 1.4f, 21);
                f.Sever("lowerarm_l", Vector3.left * 2.5f + Vector3.up * 3f + Vector3.back * 0.5f);
            });
            Killed("a burst close by", -1, -1f, new[] { 0.25f, 0.6f, 5f }, f =>
            {
                f.Blown(Vector3.left * 2.2f, 0.8f);
                f.Sever("head", Vector3.left * 1.5f + Vector3.up * 5f + Vector3.forward * 1f);
                f.Sever("upperarm_r", Vector3.left * 3f + Vector3.up * 4f + Vector3.back * 1.2f);
                f.Sever("calf_l", Vector3.left * 0.5f + Vector3.up * 3.5f + Vector3.forward * 1.5f);
                f.Wound(Vector3.left, 0.09f, 3);
                f.Wound(Quaternion.Euler(0, 35f, 0) * Vector3.left, 0.1f, 14);
            });
            States = states.ToArray(); Own = own.ToArray(); Hurt = hurt.ToArray();
            Sheet("us_a", 2.4f, "_gore_b", 1.5f);
            States = orig; Own = null; Hurt = null;
        }

        /// <summary>
        /// A man on the watchtower's ladder, through the climb (SoldierFigure.Ladder), to see which way the clip
        /// faces him and what his hands do: captures/soldiers/us_a_ladder.png. He stands facing +x as every
        /// column does; the ladder would be in front of him.
        /// </summary>
        public static void RenderLadder()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            var states = new System.Collections.Generic.List<(string, float, int, bool, bool, int, float)>();
            var hurt = new System.Collections.Generic.List<System.Action<SoldierFigure>>();
            foreach (float t in new[] { 0.3f, 0.6f, 0.9f, 1.2f, 1.5f, 1.8f }) { states.Add(($"ladder {t:F1}", 0f, 0, false, false, 0, t)); hurt.Add(f => f.Ladder(true)); }
            States = states.ToArray(); Hurt = hurt.ToArray();
            Sheet("us_a", 1.6f, "_ladder", 1.25f);
            States = orig; Hurt = null;
        }

        /// <summary>
        /// A man on a slope (2026-11-27, PLAN §12.87), on its ground seen from the side: standing and walking on the level,
        /// up a grade of a quarter and of 0.45 (the knoll's face) at a walk and at a run, down one of 0.3, standing and
        /// kneeling on one of 0.4, his feet put on it (SoldierFigure.PlaceFeet), and beside the first up and the first
        /// down his feet where his clip has them (the before): captures/soldiers/us_a_slopes.png. Each column's soles
        /// over the ground are logged.
        /// </summary>
        public static void RenderSlopes()
        {
            Directory.CreateDirectory("captures/soldiers");
            var orig = States;
            var states = new System.Collections.Generic.List<(string, float, int, bool, bool, int, float)>();
            var floors = new System.Collections.Generic.List<float>();
            var feet = new System.Collections.Generic.List<bool>();
            void Add(string name, float speed, int posture, float grade, bool placed, params float[] ts)
            {
                foreach (float t in ts)
                {
                    states.Add(($"{name} {t:F1}", speed, posture, false, false, 0, t));
                    floors.Add(grade); feet.Add(placed);
                }
            }
            // As the game has him: a fifth smaller than the clips' man, his feet put on the ground or not (the before);
            Add("stand flat", 0f, 0, 0f, true, 1.5f);
            Add("flat walk", 1.3f, 0, 0f, true, 1.0f);
            Add("up .45 0.75 before", 0.75f, 0, 0.45f, false, 1.0f);
            Add("up .45 0.75", 0.75f, 0, 0.45f, true, 1.0f, 1.3f);
            Add("up .45 2.0", 2.0f, 0, 0.45f, true, 0.9f, 1.05f);
            Add("up .25 1.2", 1.2f, 0, 0.25f, true, 1.0f, 1.3f);
            Add("up .45 1.1", 1.1f, 0, 0.45f, true, 1.0f);
            Add("down .3 1.0 before", 1.0f, 0, -0.3f, false, 1.0f);
            Add("down .3 1.0", 1.0f, 0, -0.3f, true, 1.0f, 1.3f);
            Add("stand on .4", 0f, 0, 0.4f, true, 1.5f);
            Add("kneel on .4", 0f, 1, 0.4f, true, 1.5f);
            States = states.ToArray(); Floors = floors.ToArray(); FeetOn = feet.ToArray(); Scale = 0.8f;
            Sheet("us_a", 1.2f, "_slopes", 1.0f);
            States = orig; Floors = null; FeetOn = null; Scale = 1f;
        }

        /// <summary>A sheet's ground, a column at a time: the grade it rises at along his facing (+x), his feet put on it or not, and his size.</summary>
        private static float[] Floors;
        private static bool[] FeetOn;
        private static float Scale = 1f;

        /// <summary>
        /// The climbs a man could come out of a trench by, through time, against a wall of the trench's depth (1.05 m) in
        /// front of him: Mixamo's wall climb (the game's "Climb out"), its climb onto a box, and its vault over one, each
        /// played from its file with its rise and travel (in the game the ground gives the rise):
        /// captures/soldiers/us_a_climbs.png, a row a clip, the camera following his hips. (The last two were fetched on
        /// 2026-11-27 and are not used: SoldierBuilder's roles say why.)
        /// </summary>
        /// <summary>
        /// What each clip in the Mixamo folder actually does: how long it runs, how far its root turns, and how far
        /// it travels. Mixamo gives many motions the same name — "Rifle Turn" is eight different ones — so a fetched
        /// file is checked against the role it was given rather than trusted on its filename (§12.96).
        ///   <code>tools/unity.sh -executeMethod LanesOfVietnam.Tools.SoldierPreview.MeasureClips</code>
        /// </summary>
        public static void MeasureClips()
        {
            var rows = new System.Collections.Generic.List<string>();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierBuilder.Dir}/soldier_us_a.prefab");
            foreach (var path in Directory.GetFiles(SoldierBuilder.MixamoDir, "*.fbx").OrderBy(x => x))
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.Default);
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__"));
                if (clip == null) { rows.Add($"{Path.GetFileNameWithoutExtension(path),-18} (no clip)"); continue; }
                float turn = clip.averageAngularSpeed * clip.length * Mathf.Rad2Deg;
                var go = clip.averageSpeed * clip.length;
                // Root motion is one story and the body is another: a clip authored to be turned by the engine
                // leaves its root still and turns the man himself, and averageSpeed cannot see that. So run the clip
                // on the rig and read his hips, start and end. SampleAnimation will not do it — on this humanoid rig
                // it poses nothing at all and reads a flat zero for every clip, rifle_walk included (§12.98, and the
                // standing rule: prove the instrument has a real zero first). The graph below is what the contact
                // sheets already use, stepped at 60 Hz with root motion applied.
                string body = PoseAndRead(prefab, clip);
                rows.Add($"{Path.GetFileNameWithoutExtension(path),-18} {clip.length,5:F2} s  turns {turn,6:F0} deg  goes {go.magnitude,5:F2} m  (fwd {go.z,5:F2}, side {go.x,5:F2}, up {go.y,5:F2}){body}");
            }
            AssetDatabase.SaveAssets();
            foreach (var r in rows) Debug.Log("[LOV] clip: " + r);
        }

        /// <summary>Runs a clip on the soldier rig and reports where his hips end up: how far they turn against the
        /// root, and how far they travel in the frame he started facing. For MeasureClips (§12.98).</summary>
        private static string PoseAndRead(GameObject prefab, AnimationClip clip)
        {
            if (prefab == null) return "";
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var an = go.GetComponent<SoldierFigure>().Animator;
                an.runtimeAnimatorController = null; an.enabled = true; an.applyRootMotion = true;
                var hips = an.GetBoneTransform(HumanBodyBones.Hips);
                if (hips == null) return "  | not humanoid";
                var graph = PlayableGraph.Create("measure");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "measure", an);
                output.SetSourcePlayable(AnimationClipPlayable.Create(graph, clip));
                graph.Play();
                graph.Evaluate(0f);
                float y0 = hips.eulerAngles.y, r0 = go.transform.eulerAngles.y; var p0 = hips.position;
                for (float t = 0f; t < clip.length - 1e-4f; t += 1f / 60f) graph.Evaluate(Mathf.Min(1f / 60f, clip.length - t));
                float y1 = hips.eulerAngles.y, r1 = go.transform.eulerAngles.y; var p1 = hips.position;
                graph.Destroy();
                // In the frame HE faces at the start, not the frame the root happens to sit in: a clip can be
                // authored with the man turned, and then a pure side step reads as a diagonal (§12.98).
                var moved = Quaternion.Euler(0, -y0, 0) * (p1 - p0);
                float lateral = moved.magnitude > 1e-3f ? Mathf.Abs(moved.x) / moved.magnitude : 0f;
                return $"  | faces {y0,4:F0}, hips turn {Mathf.DeltaAngle(y0, y1),5:F0} deg (root {Mathf.DeltaAngle(r0, r1),5:F0}), "
                     + $"go {moved.magnitude,4:F2} m (fwd {moved.z,5:F2}, side {moved.x,5:F2}) = {100 * lateral,3:F0}% sideways";
            }
            finally { Object.DestroyImmediate(go); }
        }

        public static void RenderClimbs()
        {
            Directory.CreateDirectory("captures/soldiers");
            // (The ladder pair with them: the watchtower's climb, and the step off its top that has never been used
            // — the thing to look at before it is wired to anything, §12.94.)
            string[] roles = { "trench_out", "ladder_climb", "ladder_top", "box_climb", "vault" };
            const int cols = 8, W = 240, H = 300;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierBuilder.Dir}/soldier_us_a.prefab");
            var sun = new GameObject("sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 2.2f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, 20f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.70f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.24f, 0.19f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 20f;
            ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.25f, 0.27f, 0.2f) };
            // The trench's far wall, its face 0.45 m in front of him and its top at the lip: a metre of it, a box to vault.
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.36f, 0.31f, 0.22f) };
            wall.transform.SetPositionAndRotation(new Vector3(0.95f, 0.525f, 0.4f), Quaternion.identity);
            wall.transform.localScale = new Vector3(1f, 1.05f, 1.6f);
            var sheet = new Texture2D(W * cols, H * roles.Length, TextureFormat.RGB24, false);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var camGo = new GameObject("cam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 1.5f; cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
            camGo.AddComponent<UniversalAdditionalCameraData>();
            for (int r = 0; r < roles.Length; r++)
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath($"{SoldierBuilder.MixamoDir}/{roles[r]}.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip == null) { Debug.LogWarning($"[LOV] climbs: no {roles[r]}"); continue; }
                var path = new System.Text.StringBuilder();
                for (int c = 0; c < cols; c++)
                {
                    float t = clip.length * c / (cols - 1);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 90, 0));
                    var an = go.GetComponent<SoldierFigure>().Animator;
                    an.runtimeAnimatorController = null; an.enabled = true; an.applyRootMotion = true;
                    var graph = PlayableGraph.Create("climb");
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var output = AnimationPlayableOutput.Create(graph, "climb", an);
                    var play = AnimationClipPlayable.Create(graph, clip);
                    output.SetSourcePlayable(play);
                    graph.Play();
                    graph.Evaluate(0f);
                    for (float s = 0f; s < t - 1e-4f; s += 1f / 60f) graph.Evaluate(Mathf.Min(1f / 60f, t - s));
                    var hips = an.GetBoneTransform(HumanBodyBones.Hips);
                    Transform lf = an.GetBoneTransform(HumanBodyBones.LeftFoot), rf = an.GetBoneTransform(HumanBodyBones.RightFoot);
                    path.Append($" | {t:F2} s: hips at {hips.position.x:F2} m along, {hips.position.y:F2} up, the lower foot {Mathf.Min(lf.position.y, rf.position.y):F2} up");
                    cam.transform.SetPositionAndRotation(new Vector3(Mathf.Max(0.6f, hips.position.x + 0.2f), 1.25f, -6f), Quaternion.LookRotation(Vector3.forward));
                    // (Twice: the first render of a new scene drew the wall with a texture it does not have.)
                    if (r == 0 && c == 0) cam.Render();
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, W, H), c * W, (roles.Length - 1 - r) * H);
                    RenderTexture.active = null;
                    graph.Destroy();
                    Object.DestroyImmediate(go);
                }
                Debug.Log($"[LOV] climbs: {roles[r]}: {clip.length:F2} s, averaging {clip.averageSpeed.x:F2}, {clip.averageSpeed.y:F2}, {clip.averageSpeed.z:F2} m/s{path}");
            }
            sheet.Apply();
            File.WriteAllBytes("captures/soldiers/us_a_climbs.png", sheet.EncodeToPNG());
            Debug.Log("[LOV] soldier preview: captures/soldiers/us_a_climbs.png (rows: " + string.Join(", ", roles) + ")");
            Object.DestroyImmediate(rt);
        }

        private static void Sheet(string side, float zoom = 1f, string suffix = "", float size = 0f)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierBuilder.Dir}/soldier_{side}.prefab");
            var sun = new GameObject("sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.2f;
            sun.transform.rotation = Quaternion.Euler(45f, 20f, 0f);
            sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.70f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.24f, 0.19f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 20f;
            GameObject slab = null;
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.25f, 0.27f, 0.2f) };
            ground.GetComponent<Renderer>().sharedMaterial = gm;

            int W = (int)(300 * zoom), H = (int)(380 * zoom * (zoom > 1 && size <= 0 ? 0.5f : 1f));
            int cols = States.Length;
            var sheet = new Texture2D(W * cols, H * 3, TextureFormat.RGB24, false);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var camGo = new GameObject("cam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = size > 0 ? size : zoom > 1 ? 0.75f : 1.15f;
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
            camGo.AddComponent<UniversalAdditionalCameraData>();

            for (int c = 0; c < cols; c++)
            {
                var s = States[c];
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var f = go.GetComponent<SoldierFigure>();
                f.Animator.enabled = false;
                // Faces +x, as a US man does at rest in the game.
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 90, 0));
                go.transform.localScale = Vector3.one * Scale;
                typeof(SoldierFigure).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(f, null);
                float grade = Floors != null && c < Floors.Length ? Floors[c] : 0f;
                if (Floors != null)
                {
                    // The ground rising along his facing at the grade; he goes up it (or down it) the way he faces.
                    ground.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan(grade) * Mathf.Rad2Deg);
                    // (Behind him, a slab whose top is the slope: from the side the plane is only a line.)
                    if (slab == null)
                    {
                        slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        slab.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.36f, 0.31f, 0.22f) };
                        slab.transform.localScale = new Vector3(20f, 1f, 2.5f);
                    }
                    var tilt = Quaternion.Euler(0f, 0f, Mathf.Atan(grade) * Mathf.Rad2Deg);
                    slab.transform.SetPositionAndRotation(tilt * new Vector3(0f, -0.5f, 0f) + new Vector3(0f, 0f, 1.6f), tilt);
                    f.FloorAt = p => grade * p.x;
                    f.PlaceFeetOn = FeetOn[c];
                    f.Going = s.speed > 0.05f ? Vector3.right : Vector3.zero;
                    f.Grade = s.speed > 0.05f ? grade : 0f;
                }
                if (Carry != null && !f.Carry(Carry[c])) Debug.LogWarning($"[LOV] {side} cannot carry {Carry[c]}");
                if (Dress != null && c < Dress.Length) Dress[c]?.Invoke(f);
                if (Own != null) { f.Gait = Own[c].gait; f.Pace = Own[c].pace; }
                string doing = Play != null ? Play[c] : null;
                if (s.name == "bind") goto shoot;          // as rigged: no Animator at all
                var how = s.dead && s.death == -1 ? SoldierFigure.Fall.Blast : s.dead && s.death == -2 ? SoldierFigure.Fall.Running
                        : s.dead && s.death == -8 ? SoldierFigure.Fall.Walking : SoldierFigure.Fall.Shot;
                int seed = System.Math.Max(0, s.death);
                if (s.dead)
                    for (float t = 0; t < s.t; t += 1f / 30f) f.Step(t == 0 ? 0f : 1f / 30f, s.speed, s.posture, false, false, 0);   // alive first, in his posture
                f.Settle(s.speed, s.posture, s.aim, false, seed);
                if (doing != null && doing.StartsWith("hold ")) { if (!f.Hold((SoldierFigure.Held)System.Enum.Parse(typeof(SoldierFigure.Held), doing.Substring(5)))) Debug.LogWarning($"[LOV] no pose {doing}"); }
                else if (doing != null && doing.StartsWith("blow ")) f.Strike(int.Parse(doing.Substring(5)));
                else if (doing == "bolt" || doing == "throw run") { }
                else if (doing != null && !f.Act(doing)) Debug.LogWarning($"[LOV] no act {doing}");
                if (!s.dead && s.death == -1) f.React();
                if (!s.dead && s.death == -2) f.Reload();
                if (!s.dead && s.death == -3) f.Throw();
                if (!s.dead && s.death == -9) f.Throw(Ordnance.Get(Ordnance.Kind.Lemon), true);
                if (!s.dead && s.death == -8) f.Look(new Vector3(20f, s.posture == 2 ? 0.35f : 1.0f, 0f), 1f);
                if (!s.dead && s.death == -4) f.Strike(0);
                if (!s.dead && s.death == -5) f.Strike(1);
                if (!s.dead && s.death == -6) f.Climb(true);
                if (!s.dead && s.death == -7) f.Climb(false);
                if (Hurt != null && c < Hurt.Length) Hurt[c]?.Invoke(f);
                for (float t = 0; t < s.t; t += 1f / 30f)
                {
                    if (doing == "bolt" && t < 1f && t + 1f / 30f >= 1f) { f.Fire(); f.Bolt(); }
                    if (doing == "throw run" && t < 1f && t + 1f / 30f >= 1f) f.Throw();
                    f.Step(1f / 30f, s.speed, s.posture, s.aim, s.dead, seed, how, Own != null ? Own[c].push : 0f);
                }
                if (Floors != null)
                {
                    var an = f.Animator;
                    Transform lf = an.GetBoneTransform(HumanBodyBones.LeftFoot), rf = an.GetBoneTransform(HumanBodyBones.RightFoot);
                    Transform lToe = an.GetBoneTransform(HumanBodyBones.LeftToes), rToe = an.GetBoneTransform(HumanBodyBones.RightToes);
                    float Over(Transform b, float sole) => b == null ? float.NaN : (b.position.y - grade * b.position.x) / Scale - sole;
                    Debug.Log($"[LOV] slope preview: {s.name}: grade {grade:F2}, feet placed {f.FeetPlaced}, stride {f.Stride:F2}, "
                              + $"hips let down {f.Drop:F3} m, leaning {f.Into:F1} deg, legs {f.Legs:F2} m/s; the sole over the ground (clip metres): "
                              + $"left heel {Over(lf, f.AnkleSole):F3} ball {Over(lToe, f.BallSole):F3}, right heel {Over(rf, f.AnkleSole):F3} ball {Over(rToe, f.BallSole):F3}");
                }
                shoot:
                for (int row = 0; row < 3; row++)
                {
                    // Row 0: the game's view, along +z from the -z side. Row 1: from his front.
                    // Row 2: from above, his facing (+x) to the right, +z up the picture.
                    var dir = row == 0 ? Vector3.forward : row == 1 ? Vector3.left : Vector3.down;
                    var centre = new Vector3(0, s.posture == 2 || s.dead ? (zoom > 1 ? 0.3f : 0.5f) : 0.95f, 0);
                    if (size > 0) centre.y = 0.95f * Scale;
                    if (Shoulder)
                    {
                        // Over his shoulder, as the soldier's view sees him: from behind and a little above, his head
                        // and shoulders (row 0), from behind and to his right (row 1), from straight behind (row 2).
                        var head = f.Head != null ? f.Head.position : new Vector3(0, 1.6f, 0);
                        dir = (row == 0 ? new Vector3(1f, -0.35f, 0.35f) : row == 1 ? new Vector3(1f, -0.15f, -0.6f) : (BoltView ? new Vector3(-0.35f, -0.3f, 1f) : new Vector3(1f, -0.1f, 0f))).normalized;
                        centre = head + Vector3.down * 0.1f;
                    }
                    cam.transform.SetPositionAndRotation(centre - dir * 6f, row == 2 && !Shoulder ? Quaternion.LookRotation(dir, Vector3.forward) : Quaternion.LookRotation(dir));
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, W, H), c * W, (2 - row) * H);
                    RenderTexture.active = null;
                }
                Object.DestroyImmediate(go);
            }
            sheet.Apply();
            File.WriteAllBytes($"captures/soldiers/{side}{suffix}.png", sheet.EncodeToPNG());
            Debug.Log($"[LOV] soldier preview: captures/soldiers/{side}{suffix}.png ({string.Join(", ", System.Array.ConvertAll(States, x => x.name))})");
            Object.DestroyImmediate(rt);
        }
    }
}
