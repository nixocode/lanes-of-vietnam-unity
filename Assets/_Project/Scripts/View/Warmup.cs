using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// What a match will draw, drawn once before the game is seen (PLAN §12.81).
    ///
    /// A browser builds a shader program the first time something is drawn with it, and that frame waits for it. The stress
    /// match found the worst of it at a match's first burst: 103 ms on this Mac with nothing cached. The burst's light made
    /// URP draw every lit material in view with its variant for a light other than the sun (_ADDITIONAL_LIGHTS, switched
    /// for the whole frame), so the ground's, the plants' and every soldier's and building's shader was built again at once.
    /// So:
    /// - a light that lights nothing is kept before the lens (<see cref="KeepLights"/>): every lit material is drawn with
    ///   that variant from the first frame, and a burst's light changes what the shaders are given, never which shader;
    /// - while the page still covers the canvas, every soldier (each body, each weapon carried once, one with the radio),
    ///   the aircraft and a shell's burst (its flash, flame, smoke and light) are drawn in front of the camera for a few
    ///   frames; then they are gone, and the page is told it can show the game (<see cref="Page.Ready"/>).
    /// </summary>
    public sealed class Warmup : MonoBehaviour
    {
        /// <summary>The warm-up has run and the page has been told (or there was none to run).</summary>
        public static bool Done { get; private set; }

        /// <summary>Frames with everything drawn: a burst's first half second is in them.</summary>
        private const int Frames = 4;

        /// <summary>
        /// Start it: from GameRoot, once the world and the match behind the menu are made. Only a browser has shaders to
        /// build this way; a capture's frames are its own, and the editor's tests count what is on the field: there the
        /// light is kept and nothing drawn.
        /// </summary>
        public static void Begin(GameRoot root, bool draw)
        {
            Done = false;
            var w = root.gameObject.AddComponent<Warmup>();
            w.StartCoroutine(w.Drawn(root, draw));
        }

        private static Light _kept;

        /// <summary>
        /// A point light two centimetres across, half a metre before the lens and too faint to see: URP counts it as a
        /// light in view, so every lit shader is drawn with its variant for such lights all the time, and a burst's light
        /// is never the first. (It is inside nothing the camera can get close to, so it lights nothing.)
        /// </summary>
        public static void KeepLights(Camera cam)
        {
            if (_kept != null) return;
            var go = new GameObject("lights kept on");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, cam.nearClipPlane + 0.15f);
            _kept = go.AddComponent<Light>();
            _kept.type = LightType.Point;
            _kept.range = 0.02f;
            _kept.intensity = 0.0001f;
            _kept.shadows = LightShadows.None;
        }

        private IEnumerator Drawn(GameRoot root, bool draw)
        {
            // Everything started first: the camera placed, the views awake.
            yield return null;
            int before = Page.Programs();
            float t0 = Time.realtimeSinceStartup;
            var cam = root.CameraRig != null ? root.CameraRig.Camera : Camera.main;
            if (cam != null) KeepLights(cam);
            if (!draw) { Done = true; Page.Ready(); yield break; }
            UI.SightsOverlay.Warm(root.gameObject);
            var combat = FindAnyObjectByType<CombatView>();
            var made = new List<GameObject>();
            int men = 0;
            if (cam != null && root.Driver != null && root.Ground != null)
            {
                // Where the camera looks, on the near lane.
                double x = root.CameraRig.X, z = root.Driver.State.Lanes[0];
                var at = Coords.World(x, z, (float)root.Ground.HeightAt(x, z));
                var aside = cam.transform.right;
                aside.y = 0f;
                aside = aside.sqrMagnitude > 1e-4f ? aside.normalized : Vector3.right;
                var facing = Quaternion.LookRotation(Vector3.Cross(aside, Vector3.up), Vector3.up);

                // Each body, once for each material its weapons are drawn with; the first with the radio on his back.
                var army = root.ArmyView;
                var bodies = new List<SoldierFigure>();
                if (army != null) { bodies.AddRange(army.UsFigures); bodies.AddRange(army.VcFigures); }
                foreach (var body in bodies)
                {
                    if (body == null) continue;
                    var looks = new HashSet<Material>();
                    var carried = new List<string>();
                    foreach (var a in body.Arms)
                        if (looks.Add(a.Material != null ? a.Material : body.ArmsMaterial)) carried.Add(a.Name);
                    if (carried.Count == 0) carried.Add(null);
                    foreach (var weapon in carried)
                    {
                        var f = Instantiate(body);
                        f.name = "warm-up";
                        if (weapon != null) f.Carry(weapon);
                        if (men == 0) f.WearRadio();
                        f.transform.SetPositionAndRotation(at + aside * (1.2f * (men - 4)), facing);
                        f.transform.localScale = Vector3.one * ArmyView.FigureSize;
                        f.Settle(0f, 0, false, false, 0);
                        made.Add(f.gameObject);
                        men++;
                    }
                }

                // The aircraft (all of them share one material), above them.
                if (combat != null && combat.Aircraft != null)
                {
                    int craft = 0;
                    foreach (var mesh in new[] { combat.Jet, combat.Huey, combat.Rotor })
                    {
                        if (mesh == null) continue;
                        var go = new GameObject("warm-up aircraft");
                        go.transform.position = at + Vector3.up * 7f + aside * (8f * (craft++ - 1));
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = combat.Aircraft;
                        mr.shadowCastingMode = ShadowCastingMode.On;
                        made.Add(go);
                    }
                }
                // The ring under a chosen man (both its passes: seen, and through what is in front of it). Without it the
                // first man taken built its two programs then, a 24 ms frame at Rice Fields' first look over a shoulder
                // in a browser that had never built them (PLAN §12.138).
                var rings = FindAnyObjectByType<SelectionRings>();
                if (rings != null && rings.RingMaterial != null)
                {
                    var go = new GameObject("warm-up ring");
                    go.transform.SetPositionAndRotation(at + Vector3.up * 1.2f, Quaternion.LookRotation(cam.transform.position - (at + Vector3.up * 1.2f)));
                    var quad = new Mesh { name = "warm-up ring" };
                    quad.SetVertices(new[] { new Vector3(-0.3f, -0.3f, 0f), new Vector3(0.3f, -0.3f, 0f), new Vector3(-0.3f, 0.3f, 0f), new Vector3(0.3f, 0.3f, 0f) });
                    quad.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) });
                    quad.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
                    go.AddComponent<MeshFilter>().sharedMesh = quad;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = rings.RingMaterial;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    made.Add(go);
                }
                // A shell's burst among them: its flash, flame, smoke and light, as CombatView draws one.
                if (combat != null) combat.WarmAt = (x, z);
            }

            for (int k = 0; k < Frames; k++) yield return null;
            if (combat != null) combat.WarmAt = null;
            foreach (var go in made) Destroy(go);
            yield return null;

            Done = true;
            int built = Page.Programs() - before;
            Debug.Log($"[LOV] warm-up: {men} soldiers, the aircraft and a burst drawn in {Frames} frames, {1000f * (Time.realtimeSinceStartup - t0):F0} ms" +
                      (before >= 0 ? $"; {built} shader programs built" : ""));
            Debug.Log($"[LOV] ready: the game shown {Time.realtimeSinceStartup:F1} s after the player began");
            Page.Ready();
        }

        /// <summary>
        /// A theatre's art fetched as its map is chosen (§12.82), drawn once under the card the match is made under: each
        /// mesh with each material it was given, small, before the lens, for two frames. Without it the camera's first look
        /// at Rice Fields' bridge was a 45 ms frame of drawing, as the browser met the bundle's textures and meshes there.
        /// </summary>
        public static IEnumerator Fetched(Theatre theatre, Camera cam)
        {
            if (theatre == null || cam == null || theatre.TakenMeshes.Length == 0) yield break;
            var made = new List<GameObject>();
            var t = cam.transform;
            int k = 0, n = theatre.TakenMeshes.Length * Mathf.Max(1, theatre.TakenMaterials.Length);
            foreach (var mesh in theatre.TakenMeshes)
                foreach (var mat in theatre.TakenMaterials)
                {
                    if (mesh == null || mat == null) continue;
                    var go = new GameObject("warm-up theatre");
                    float across = (k++ / (float)Mathf.Max(1, n - 1) - 0.5f) * 0.4f;
                    go.transform.position = t.position + t.forward * (cam.nearClipPlane + 0.6f) + t.right * across;
                    float size = Mathf.Max(0.01f, mesh.bounds.extents.magnitude);
                    go.transform.localScale = Vector3.one * (0.03f / size);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    made.Add(go);
                }
            yield return null;
            yield return null;
            foreach (var go in made) Destroy(go);
        }
    }
}
