using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The cards' portraits (PLAN §12.80 Day 3, §12.83), rendered once from the game's own soldiers, as TARGET.jpg's
    /// cards have them: each unit's man, in his body and with his gun, head and shoulders, a three-quarter view, lit
    /// by the game's sun and sky and through its grade, against the dark of his side's card. Run by a capture
    /// (`tools/capture.sh portraits=Assets/_Project/Resources/Portraits`), written as one PNG a card, which the card
    /// shows (UI.Portraits); a card with none draws its stand-in.
    /// </summary>
    public static class Portraiture
    {
        /// <summary>
        /// Each unit card: its side's body (0 to 2: ArmyView's figures, SoldierBuilder.Us and .Vc, a, b and c) and the
        /// gun its man carries (SoldierFigure.Carry's names), the one the unit is known by (Sim.Arms.Kits).
        /// </summary>
        public static readonly (string card, bool us, int body, string gun)[] Cards =
        {
            ("us-rifle", true, 0, "m16"),      // the steel pot and the flak vest
            ("us-weapons", true, 2, "m60"),
            ("us-mg", true, 1, "m60"),         // the boonie hat
            ("us-mortar", true, 0, "m16"),
            ("us-engineer", true, 2, "m3"),
            ("us-sniper", true, 1, "m40"),
            ("vc-cell", false, 0, "sks"),      // black cotton and the conical hat
            ("vc-squad", false, 2, "ak"),      // the NVA regular and his sun helmet
            ("vc-rpg", false, 2, "rpg"),
            ("vc-marksman", false, 1, "mosin"),
            ("vc-sapper", false, 0, "ppsh"),
        };

        /// <summary>The card's art is 104 x 56 points (Hud.uss: .card-art, inset); drawn at four times that.</summary>
        public const int Width = 416, Height = 224;

        /// <summary>The layer the portrait's man stands on, seen by the portrait's camera alone.</summary>
        private const int Layer = 30;

        /// <summary>Each gun, and the body that carries it in the grips' pictures.</summary>
        public static readonly (string gun, bool us)[] Guns =
        {
            ("m16", true), ("m60", true), ("m79", true), ("m3", true), ("m40", true),
            ("ak", false), ("sks", false), ("rpd", false), ("ppsh", false), ("mosin", false), ("rpg", false),
        };

        /// <summary>
        /// The hands on each gun (§12.46 no. 20, §12.83): a man with it standing, kneeling and lying, at rest (the top
        /// row) and aiming it (the bottom), seen close from the gun's right, written to dir as grips-{gun}.png.
        /// </summary>
        public static IEnumerator Grips(ArmyView army, Camera like, string dir)
        {
            Directory.CreateDirectory(dir);
            const int w = 480, h = 360;
            var go = new GameObject("grips camera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(like);
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.5f, 0.5f, 0.48f);
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.aspect = (float)w / h;
            cam.enabled = false;
            var data = go.GetComponent<UniversalAdditionalCameraData>() ?? go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "grips", antiAliasing = 1 };
            rt.Create();
            var sheet = new Texture2D(w * 3, h * 2, TextureFormat.RGB24, false, false);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            var at = new Vector3(0f, -400f, 0f);
            var sun = RenderSettings.sun;
            var toSun = sun != null ? Flat(-sun.transform.forward) : Vector3.forward;
            foreach (var (gun, us) in Guns)
            {
                var bodies = us ? army.UsFigures : army.VcFigures;
                if (bodies == null || bodies.Length == 0) continue;
                for (int k = 0; k < 6; k++)
                {
                    // Standing, kneeling, lying; at rest, then aiming; each from the gun's right (away from him).
                    int posture = k % 3;
                    bool aiming = k >= 3;
                    var f = Object.Instantiate(bodies[us ? 0 : 2]);
                    f.transform.SetPositionAndRotation(at, Quaternion.identity);
                    f.transform.localScale = Vector3.one;
                    foreach (var t in f.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                    f.Carry(gun);
                    // His man thirty metres ahead, at a standing man's chest.
                    f.Aim(at + Vector3.forward * 30f + Vector3.up * 1.35f, aiming);
                    f.Settle(0f, posture, aiming, false, 0);
                    for (int i = 0; i < 12; i++) f.Step(0.1f, 0f, posture, aiming, false, 0);
                    // Turned so that the sun is on the gun's right.
                    var side = Flat(Vector3.Cross(Vector3.up, f.Bore));
                    f.transform.rotation = Quaternion.FromToRotation(side, toSun) * f.transform.rotation;
                    side = Flat(Vector3.Cross(Vector3.up, f.Bore));
                    var mid = (f.HandR.position + f.HandL.position) * 0.5f;
                    var from = mid + side * 0.8f + Vector3.up * 0.06f;
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(mid - from));
                    cam.targetTexture = rt;
                    RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply(false);
                    RenderTexture.active = prev;
                    sheet.SetPixels(k % 3 * w, (1 - k / 3) * h, w, h, tex.GetPixels());
                    Object.Destroy(f.gameObject);
                    yield return null;
                }
                sheet.Apply(false);
                File.WriteAllBytes(Path.Combine(dir, $"grips-{gun}.png"), sheet.EncodeToPNG());
                Debug.Log($"[LOV] grips {gun}");
            }
            cam.targetTexture = null;
            Object.Destroy(go);
            rt.Release();
            Object.Destroy(tex);
            Object.Destroy(sheet);
        }

        /// <summary>
        /// A reload as it is seen (§12.46 no. 43, §12.83): a man of each side standing, kneeling and lying, at his gun,
        /// told to reload and then shot at twice, and drawn every 0.3 s from just before it, a strip a posture, written to dir as
        /// reload-{gun}.png.
        /// </summary>
        public static IEnumerator Reloads(ArmyView army, Camera like, string dir)
        {
            Directory.CreateDirectory(dir);
            const int w = 320, h = 320, frames = 10;
            const float every = 0.3f;
            var go = new GameObject("reload camera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(like);
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.5f, 0.5f, 0.48f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.aspect = 1f;
            cam.enabled = false;
            var data = go.GetComponent<UniversalAdditionalCameraData>() ?? go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "reload", antiAliasing = 1 };
            rt.Create();
            var sheet = new Texture2D(w * frames, h * 3, TextureFormat.RGB24, false, false);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            var at = new Vector3(0f, -400f, 0f);
            var sun = RenderSettings.sun;
            var toSun = sun != null ? Flat(-sun.transform.forward) : Vector3.forward;
            foreach (var (gun, us) in new[] { ("m16", true), ("ak", false) })
            {
                var bodies = us ? army.UsFigures : army.VcFigures;
                if (bodies == null || bodies.Length == 0) continue;
                for (int posture = 0; posture < 3; posture++)
                {
                    var f = Object.Instantiate(bodies[us ? 0 : 2]);
                    // Facing so that the sun is on his front and right, seen from his front right.
                    var facing = Quaternion.Euler(0f, 40f, 0f) * toSun;
                    f.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
                    f.transform.localScale = Vector3.one;
                    foreach (var t in f.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                    f.Carry(gun);
                    f.Aim(at + facing * 30f + Vector3.up * 1.35f, true);
                    f.Settle(0f, posture, true, false, 0);
                    for (int i = 0; i < 8; i++) f.Step(0.1f, 0f, posture, true, false, 0);
                    // (Seen from in front of his face and to his left, where his hands work, as he aims: his body is
                    // bladed, not square to where his feet point.)
                    var face = Flat(f.Facing);
                    for (int n = 0; n < frames; n++)
                    {
                        if (n == 1) f.Reload();
                        // Rounds close by, twice, in the middle of it: he does not flinch out of it.
                        if (n == 3 || n == 5) f.React();
                        if (n > 0) for (int i = 0; i < 3; i++) f.Step(every / 3f, 0f, posture, true, false, 0);
                        var look = f.Chest != null ? f.Chest.position : at + Vector3.up;
                        var from = look + (Quaternion.Euler(0f, posture == 1 ? 70f : -50f, 0f) * face) * 2.2f + Vector3.up * 0.45f;
                        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
                        cam.targetTexture = rt;
                        RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
                        var prev = RenderTexture.active;
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                        tex.Apply(false);
                        RenderTexture.active = prev;
                        sheet.SetPixels(n * w, (2 - posture) * h, w, h, tex.GetPixels());
                    }
                    Object.Destroy(f.gameObject);
                    yield return null;
                }
                sheet.Apply(false);
                File.WriteAllBytes(Path.Combine(dir, $"reload-{gun}.png"), sheet.EncodeToPNG());
                Debug.Log($"[LOV] reload {gun}");
            }
            cam.targetTexture = null;
            Object.Destroy(go);
            rt.Release();
            Object.Destroy(tex);
            Object.Destroy(sheet);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        public static IEnumerator Render(ArmyView army, Camera like, string dir)
        {
            Directory.CreateDirectory(dir);
            var go = new GameObject("portrait camera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(like);
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.fieldOfView = 16f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            cam.aspect = (float)Width / Height;
            cam.enabled = false;
            var data = go.GetComponent<UniversalAdditionalCameraData>() ?? go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.renderShadows = true;
            // (Rendered four times over and taken down to the card's size: a face is a few dozen pixels.)
            var rt = new RenderTexture(Width * 2, Height * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "portrait", antiAliasing = 1 };
            rt.Create();
            var small = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "portrait small" };
            small.Create();
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false, false);
            // Far below the map, where nothing else stands: the sun is a direction, so he is lit as the men are.
            var at = new Vector3(0f, -400f, 0f);
            var sun = RenderSettings.sun;
            var toSun = sun != null ? Flat(-sun.transform.forward) : Vector3.forward;
            // (Not CreatePrimitive: it adds a MeshCollider, and the build has no physics, so it logged an error.)
            var backdrop = new GameObject("portrait backdrop", typeof(MeshFilter), typeof(MeshRenderer));
            backdrop.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            backdrop.layer = Layer;
            backdrop.transform.localScale = new Vector3(4f, 3f, 1f);
            var paint = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var br = backdrop.GetComponent<MeshRenderer>();
            br.sharedMaterial = paint;
            br.shadowCastingMode = ShadowCastingMode.Off;
            br.receiveShadows = false;
            foreach (var (card, us, body, gun) in Cards)
            {
                var bodies = us ? army.UsFigures : army.VcFigures;
                if (bodies == null || bodies.Length == 0) continue;
                var f = Object.Instantiate(bodies[Mathf.Clamp(body, 0, bodies.Length - 1)]);
                f.name = $"portrait {card}";
                f.transform.SetPositionAndRotation(at, Quaternion.identity);
                f.transform.localScale = Vector3.one;
                foreach (var t in f.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                f.Carry(gun);
                // At rest, his gun held low, a moment into his idle.
                f.Settle(0f, 0, false, false, 0);
                for (int i = 0; i < 12; i++) f.Step(0.1f, 0f, 0, false, false, 0);
                foreach (var r in f.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = Layer;
                // Turned so that the sun rakes across his face from his near side (his face is where his head points, not
                // where his body does: at rest he stands bladed behind his gun), and seen three-quarters on: the lens
                // stands between the sun and his face, the far cheek in shade. (With the sun behind the lens his face was
                // lit flat and came out pale.)
                var face = Flat(f.Facing);
                var want = Quaternion.Euler(0f, 100f, 0f) * toSun;
                f.transform.rotation = Quaternion.FromToRotation(face, want) * f.transform.rotation;
                yield return null;
                var head = f.Head != null ? f.Head.position : at + Vector3.up * 1.6f;
                var look = head + Vector3.down * 0.06f;
                var from = look + (Quaternion.Euler(0f, -40f, 0f) * want) * 2.1f + Vector3.down * 0.1f;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
                // The backdrop: his card's dark, a metre and a half behind him.
                var back = look - (from - look).normalized * 1.5f;
                backdrop.transform.SetPositionAndRotation(back, Quaternion.LookRotation(back - from));
                // (sRGB, through the grade: what comes out is about the stand-in plate's dark.)
                paint.color = us ? new Color(0.34f, 0.36f, 0.27f) : new Color(0.36f, 0.30f, 0.23f);
                cam.targetTexture = rt;
                var request = new RenderPipeline.StandardRequest { destination = rt };
                RenderPipeline.SubmitRenderRequest(cam, request);
                Graphics.Blit(rt, small);
                var prev = RenderTexture.active;
                RenderTexture.active = small;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply(false);
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dir, card + ".png"), tex.EncodeToPNG());
                Debug.Log($"[LOV] portrait {card}: body {(us ? "us" : "vc")}_{(char)('a' + body)}, {gun}");
                Object.Destroy(f.gameObject);
                yield return null;
            }
            // Armour (§12.102): the M113's card shows its carrier, not a man; three-quarters from ahead and a little above,
            // its .50 trained ahead, the sun across its front as across a man's face.
            var set = GameRoot.Instance != null && GameRoot.Instance.CoverView != null ? GameRoot.Instance.CoverView.Structures : default;
            Mesh hull = set.Armour != null ? set.Of("m113_hull") : null, gunMesh = set.Armour != null ? set.Of("m113_gun") : null;
            if (hull != null && gunMesh != null)
            {
                var carrier = new GameObject("portrait m113");
                carrier.layer = Layer;
                carrier.AddComponent<MeshFilter>().sharedMesh = hull;
                carrier.AddComponent<MeshRenderer>().sharedMaterial = set.Armour;
                var gunGo = new GameObject("gun") { layer = Layer };
                gunGo.transform.SetParent(carrier.transform, false);
                gunGo.transform.localPosition = ArmourView.Ring;
                gunGo.AddComponent<MeshFilter>().sharedMesh = gunMesh;
                gunGo.AddComponent<MeshRenderer>().sharedMaterial = set.Armour;
                // (Its nose is the mesh's -x: turned to the sun as a man's face is.)
                var nose = Quaternion.Euler(0f, 100f, 0f) * toSun;
                carrier.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.left, nose));
                yield return null;
                var look = at + Vector3.up * 1.0f + nose * -0.3f;
                var from = look + (Quaternion.Euler(0f, -38f, 0f) * nose) * 15f + Vector3.up * 3.4f;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
                var back = look - Flat(from - look) * 4f;
                backdrop.transform.SetPositionAndRotation(back, Quaternion.LookRotation(Flat(back - from)));
                backdrop.transform.localScale = new Vector3(16f, 9f, 1f);
                paint.color = new Color(0.34f, 0.36f, 0.27f);
                cam.targetTexture = rt;
                RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
                Graphics.Blit(rt, small);
                var prev = RenderTexture.active;
                RenderTexture.active = small;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply(false);
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dir, Sim.Armour.Card + ".png"), tex.EncodeToPNG());
                Debug.Log($"[LOV] portrait {Sim.Armour.Card}: the carrier");
                Object.Destroy(carrier);
                yield return null;
            }
            cam.targetTexture = null;
            Object.Destroy(go);
            Object.Destroy(backdrop);
            Object.Destroy(paint);
            rt.Release();
            small.Release();
            Object.Destroy(tex);
        }
    }
}
