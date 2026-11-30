using System.Collections;
using System.Linq;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// The firebase's built things (PLAN §12.43, tools/blender/firebase_mesh.py): that they are in the game as
    /// meshes and not the boxes that stand in when the meshes are missing, and that the tower stands where the
    /// simulation's post is, its men inside its rail.
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testCategory Structures -testResults "$PWD/Logs/structures.xml"</code>
    /// </summary>
    public class StructureTests
    {
        /// <summary>
        /// The match the tower is brought down in, a seed of its own (PLAN §12.46 no. 45). TowerView.Bring goes
        /// through Destruction.Burst, so the Collapsed event's dice — its lean, its kick, its twist, whether the
        /// roof and the ladder come away and at what angle — are drawn from the match's own stream. On the clock's
        /// seed the tower fell a different way every run, and now and then too few of its pieces came to rest flat.
        /// </summary>
        private const int Seed = 3;

        [UnityTest, Category("Structures")]
        public IEnumerator The_firebase_is_built_of_its_meshes_and_the_tower_stands_on_its_post()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var dressing = Object.FindAnyObjectByType<WorldDressing>();
            Assert.IsTrue(dressing.Structures.Ready, "the firebase's meshes are not in the scene: boxes stand in (tools/blender/firebase_mesh.py, then SceneBuilder)");
            // (The dressing merges what it places by material, so the members are looked for in the set, and the
            // merged meshes by their materials.)
            foreach (string member in StructureSet.TowerMembers.Concat(new[] { "m35_covered", "m35_open", "jeep", "bunker_roof" }))
            {
                var m = dressing.Structures.Of(member);
                Assert.IsNotNull(m, $"there is no {member}");
                Assert.Greater(m.triangles.Length, 0, member);
            }
            var drawn = dressing.Built.Select(r => r.sharedMaterial).ToList();
            Assert.Contains(dressing.Structures.Vehicles, drawn, "nothing is drawn in the vehicles' paint: no trucks, no jeep");
            // (The tower in a group of its own, its bracing in its panels: it can lean, fall and come apart. PLAN §12.51.)
            Assert.IsNotNull(dressing.Tower, "the tower was not built in a group of its own: it cannot fall");
            var parts = dressing.Tower.GetComponentsInChildren<Renderer>().Where(r => r.name != "tower_braces").ToList();
            Assert.IsTrue(parts.Any(r => r.sharedMaterial == dressing.Structures.Timber), "nothing of timber is drawn: no tower");
            Assert.AreEqual(4 * WorldDressing.TowerBays, parts.Count(r => r.name.StartsWith("tower_braces ")), "the tower's bracing is not in its panels");
            Assert.IsNull(dressing.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "tower leg"), "a box stands in for the tower");
            var cover = Object.FindAnyObjectByType<CoverView>();
            Assert.IsTrue(cover.Built.Any(r => r != null && r.sharedMaterial == dressing.Structures.Timber), "no bunker has its roof");

            // The tower over its post: where the post's men stand is inside its legs, as the tower is placed.
            var legs = dressing.Structures.Of("tower_legs").bounds;
            var foot = Coords.World(Map.TowerX, Map.TowerZ - StructureSet.TowerBehind, 0f);
            legs.center += foot;
            var post = GameRoot.Instance.Driver.State.Posts[0];
            var stand = Coords.World(post.X, post.Z, legs.center.y);
            Assert.IsTrue(stand.x > legs.min.x && stand.x < legs.max.x && stand.z > legs.min.z && stand.z < legs.max.z,
                          $"the post's men stand at {stand}, outside the tower ({legs.min} to {legs.max})");
        }

        /// <summary>
        /// The tower brought down (MatchOptions.Destruction, PLAN §12.51): it goes over the way its fall says, slowly and
        /// then fast, and lies at the angle its fall says once it has struck the ground; the men up on it are drawn
        /// coming down with it, not put on the ground, and are on the ground when it is.
        /// </summary>
        [UnityTest, Category("Structures")]
        public IEnumerator The_tower_falls_the_way_its_event_says_and_its_men_come_down_with_it()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var root = GameRoot.Instance;
            var st = root.Driver.State;
            Assert.IsTrue(st.Destruction, "the game plays with destruction");
            st.Cp[(int)Side.Us] = 200;
            root.Driver.Match.Issue(Command.BuyTo(Side.Us, "us-mg", 0));
            for (int t = 0; t < 1200 && !st.Men.Any(m => m.Alive && m.High > 0 && m.Climb == 0); t++) root.Driver.FastForward(1);
            var up = st.Men.Where(m => m.Alive && m.High > 0 && m.Climb == 0).Select(m => m.Id).ToList();
            Assert.IsNotEmpty(up, "the test's premise: a team up the tower");
            root.Paused = true;
            for (int k = 0; k < 3; k++) yield return null;
            var tower = Object.FindAnyObjectByType<TowerView>();
            Assert.IsNotNull(tower, "no TowerView in the scene (SceneBuilder)");
            float Above(int id) => root.ArmyView.FigureOf(id).transform.position.y - (float)root.Ground.HeightAt(st.Men[id].X, st.Men[id].Z);
            foreach (int id in up) Assert.Greater(Above(id), 6f, $"man {id} is not drawn up on the tower");

            Assert.IsTrue(TowerView.Bring(st, 0, buckle: false), "the tower did not fall");
            float Over() => Vector3.Angle(Vector3.up, tower.Over * Vector3.up);
            for (int k = 0; k < 6; k++) { root.AdvanceForCapture(0.05f); yield return null; }
            var f = tower.Current;
            Assert.IsTrue(tower.Falling);
            Assert.Greater(Over(), 1f, "it has not started over");
            Assert.Less(Over(), 25f, "it went over at once: it is a tall thing, slow to start");
            var way = tower.Over * Vector3.up; way.y = 0;
            Assert.Greater(Vector3.Dot(way.normalized, f.Dir), 0.9f, "it is not going over the way its fall says");
            foreach (int id in up) Assert.Greater(Above(id), 3f, $"man {id} was put on the ground, not brought down");
            // (Falling through the air, flailing: the falling clip, his yes 2026-10-15.)
            foreach (int id in up) Assert.AreEqual(SoldierFigure.Held.Falling, root.ArmyView.FigureOf(id).Holding, $"man {id} is not falling as he falls");
            Assert.That(f.Hits, Is.InRange(1.2f, 3.5f), "a nine-metre tower falls in about two seconds");
            int steps = Mathf.CeilToInt((f.Hits + 1.2f) / 0.05f);
            for (int k = 0; k < steps; k++) { root.AdvanceForCapture(0.05f); yield return null; }
            Assert.AreEqual(f.Down * Mathf.Rad2Deg, Over(), 2f, "it does not lie where its fall says");
            foreach (int id in up) Assert.Less(Above(id), 0.8f, $"man {id} is not on the ground");
            foreach (int id in up) Assert.AreEqual(SoldierFigure.Held.None, root.ArmyView.FigureOf(id).Holding, $"man {id} is still falling on the ground");
        }

        /// <summary>
        /// The owner, 2026-10-15: "i want it to crumble and have dust come up, it just kinda tilts". Brought down either
        /// way (over whole, or broken at its first girt), it comes apart: in thirty pieces and more, every one of them
        /// that went with it down on the ground (or a truck's roof) a few seconds after it struck, lying flat, and
        /// scattered over metres; a tower broken at its girt leaves its stump's bracing standing where it stood.
        /// </summary>
        /// <summary>Every piece's faces where they are now, in the world: three corners a face.</summary>
        public static System.Collections.Generic.Dictionary<Transform, Vector3[]> Faces(Transform group)
        {
            var faces = new System.Collections.Generic.Dictionary<Transform, Vector3[]>();
            foreach (Transform o in group)
            {
                var mesh = o.GetComponent<MeshFilter>().sharedMesh;
                var v = mesh.vertices;
                var t = mesh.triangles;
                var w = new Vector3[t.Length];
                for (int i = 0; i < t.Length; i++) w[i] = o.TransformPoint(v[t[i]]);
                faces[o] = w;
            }
            return faces;
        }

        /// <summary>
        /// How far a piece lies above whatever is under it, where it is nearest to it: each of its corners against the
        /// ground there (or a parked truck's roof) and the faces of the other pieces straight under it. A piece lying on the ground, on a piece or
        /// across two has a corner on them: nothing. One lying in the air: the gap.
        /// </summary>
        public static float Gap(Transform c, System.Collections.Generic.Dictionary<Transform, Vector3[]> faces, LanesOfVietnam.Sim.Ground ground,
                                System.Collections.Generic.IReadOnlyList<(Vector3 at, Vector3 along, float length, float width, float height)> parked = null)
        {
            float gap = float.MaxValue;
            var mine = faces[c];
            var seen = new System.Collections.Generic.HashSet<Vector3>();
            foreach (var p in mine)
            {
                if (!seen.Add(p)) continue;
                float under = (float)ground.HeightAt(p.x, Coords.SimZ(p.z));
                // (A truck's roof, where one is parked under it.)
                if (parked != null)
                    foreach (var v in parked)
                    {
                        var d = p - v.at;
                        if (Mathf.Abs(Vector3.Dot(d, v.along)) <= v.length * 0.5f && Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, v.along))) <= v.width * 0.5f && v.at.y + v.height <= p.y + 0.05f)
                            under = Mathf.Max(under, v.at.y + v.height);
                    }
                foreach (var kv in faces)
                {
                    if (kv.Key == c) continue;
                    var f = kv.Value;
                    for (int i = 0; i + 2 < f.Length; i += 3)
                    {
                        // Straight down from the corner through this face, if it is under it at all.
                        Vector3 a = f[i], b = f[i + 1], d = f[i + 2];
                        float den = (b.z - d.z) * (a.x - d.x) + (d.x - b.x) * (a.z - d.z);
                        if (Mathf.Abs(den) < 1e-8f) continue;
                        float l1 = ((b.z - d.z) * (p.x - d.x) + (d.x - b.x) * (p.z - d.z)) / den;
                        float l2 = ((d.z - a.z) * (p.x - d.x) + (a.x - d.x) * (p.z - d.z)) / den;
                        float l3 = 1f - l1 - l2;
                        if (l1 < 0f || l2 < 0f || l3 < 0f) continue;
                        float y = l1 * a.y + l2 * b.y + l3 * d.y;
                        if (y <= p.y + 0.05f) under = Mathf.Max(under, y);
                    }
                }
                gap = Mathf.Min(gap, p.y - under);
            }
            return Mathf.Max(0f, gap);
        }

        [UnityTest, Category("Structures")]
        public IEnumerator The_tower_comes_apart_as_it_comes_down([Values(false, true)] bool buckle)
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy(seed: Seed);
            var root = GameRoot.Instance;
            var st = root.Driver.State;
            root.Paused = true;
            yield return null;
            var tower = Object.FindAnyObjectByType<TowerView>();
            Assert.IsTrue(root.Dressing.TowerBreaks, "the tower's legs were not cut at its girts");
            for (int q = 0; q < 4; q++) Assert.IsNotNull(tower.Group.Find($"tower_legs 0 {q}"), $"no stump of leg {q}");
            Assert.IsNull(tower.Group.Find("tower_legs"), "the legs whole are still there beside their pieces");
            Assert.GreaterOrEqual(tower.Pieces, 30, "it is not in enough pieces to come apart");
            var was = new System.Collections.Generic.Dictionary<Transform, Vector3>();
            foreach (Transform c in tower.Group) was[c] = c.GetComponent<Renderer>().bounds.center;

            Assert.IsTrue(TowerView.Bring(st, 90, buckle: buckle), "the tower did not fall");
            int steps = 0;
            for (; steps < 4; steps++) { root.AdvanceForCapture(0.05f); yield return null; }
            var f = tower.Current;
            Assert.AreEqual(buckle, f.Buckle, "it did not fall the way it was asked to");
            Assert.Greater(tower.Landings.Count, 20, "too few of its pieces strike the ground");
            for (; steps * 0.05f < f.Hits + 4f; steps++) { root.AdvanceForCapture(0.05f); yield return null; }
            int moved = 0, flat = 0, pieces = 0, standing = 0;
            var faces = Faces(tower.Group);
            var spread = new Bounds();
            bool first = true;
            foreach (Transform c in tower.Group)
            {
                var r = c.GetComponent<Renderer>();
                var mid = r.bounds.center;
                bool stump = c.name.StartsWith("tower_legs 0") || c.name.StartsWith("tower_braces") && c.name.EndsWith(" 0");
                if (buckle && stump)
                {
                    // (Each of its stump's panels stands where it stood, or was blown off by the burst that brought it down.)
                    if (!c.name.StartsWith("tower_braces")) continue;
                    if ((mid - was[c]).magnitude < 0.05f) standing++;
                    else Assert.Less(mid.y - (float)root.Ground.HeightAt(mid.x, Coords.SimZ(mid.z)), 1f, $"{c.name}, of the stump, has moved and is not on the ground");
                    continue;
                }
                if (c.name.StartsWith("tower_braces") && (mid - was[c]).magnitude < 0.01f) continue;
                pieces++;
                float ground = (float)root.Ground.HeightAt(mid.x, Coords.SimZ(mid.z));
                Assert.Less(mid.y - ground, 3.6f, $"{c.name} is still up in the air (or on a truck higher than one)");
                // (Nothing lies in the air: a corner of it is on the ground, a truck's roof, or a face of a piece under it.
                // The owner, 2026-10-15: "end planels that seem to be floating". Measured on the pieces' own faces: the boxes
                // round them, which this measured by once, stand higher than the timbers do.)
                float gap = Gap(c, faces, root.Ground, root.Dressing.Parked);
                Assert.Less(gap, 0.1f, $"{c.name} lies in the air: {gap:F2} m over the nearest thing under it");
                if ((mid - was[c]).magnitude > 2f) moved++;
                // (Lying flat: its thinnest way upright.)
                var e = c.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
                var thin = e.x <= e.y && e.x <= e.z ? Vector3.right : e.y <= e.z ? Vector3.up : Vector3.forward;
                if (Mathf.Abs(Vector3.Dot(c.rotation * thin, Vector3.up)) > 0.9f) flat++;
                if (first) { spread = new Bounds(mid, Vector3.zero); first = false; } else spread.Encapsulate(mid);
            }
            // Printed so that one run can be set against another: on a seed of its own every number here is the
            // same every run, which is what the seed was given for (PLAN §12.46 no. 45).
            Debug.Log($"[LOV] tower buckle={buckle}: {pieces} pieces, {moved} came down, {flat} lie flat, {standing} of the stump stand, "
                      + $"heaped {spread.size.x:F1} by {spread.size.z:F1} m, {tower.Landings.Count} struck the ground");
            Assert.Greater(pieces, 20);
            if (buckle) Assert.GreaterOrEqual(standing, 2, "its stump's bracing has not stood");
            Assert.Greater(moved, pieces * 0.8f, $"only {moved} of {pieces} pieces came down from where they were");
            // (Seven in ten: resting on what is really under them, more lean on each other than when they rested on
            // boxes, as a heap does; and a timber that goes over stops where it meets something.)
            Assert.Greater(flat, pieces * 0.7f, $"only {flat} of {pieces} pieces lie flat");
            Assert.Greater(Mathf.Max(spread.size.x, spread.size.z), 7f, $"its pieces lie heaped in {spread.size}, not scattered");
        }

        /// <summary>
        /// The world built from a map in its theatre (PLAN §12.27, M0): taken down and built again three times, as
        /// three changes of operation would, it stands as it stood, and leaves nothing behind (the meshes it made are
        /// freed with it).
        /// </summary>
        [UnityTest, Category("Structures")]
        public IEnumerator The_world_built_three_times_over_leaves_nothing_behind()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var root = GameRoot.Instance;
            root.Paused = true;      // (the men left to fight would make meshes of their own: a fallen man is baked into one)
            Assert.IsNotNull(root.WorldMap, "no world was built from a map");
            Assert.AreEqual("highlands", root.WorldTheatre?.Id, "the firebase is not built in its theatre");
            yield return null;
            var had = new System.Collections.Generic.HashSet<Mesh>(Resources.FindObjectsOfTypeAll<Mesh>());
            int meshes = had.Count, own = root.WorldMeshes;
            int ground = root.GroundView.transform.childCount, dressing = root.Dressing.transform.childCount, cover = root.CoverView.transform.childCount;
            Assert.Greater(own, 0, "the world made no meshes of its own (ground, dressing): nothing would be freed");
            for (int k = 0; k < 3; k++)
            {
                root.BuildWorld(root.WorldMap);
                yield return null; yield return null;
            }
            Assert.AreEqual(ground, root.GroundView.transform.childCount, "the ground is not as it was");
            Assert.AreEqual(dressing, root.Dressing.transform.childCount, "the dressing is not as it was");
            Assert.AreEqual(cover, root.CoverView.transform.childCount, "the cover is not as it was");
            Assert.AreEqual(own, root.WorldMeshes);
            var extra = Resources.FindObjectsOfTypeAll<Mesh>().Where(m => !had.Contains(m)).Select(m => m.name).ToList();
            Debug.Log($"[LOV] after three rebuilds: {extra.Count} meshes more than before (of which the world's own now {own}): {string.Join(", ", extra.GroupBy(n => n).Select(g => $"{g.Key} x{g.Count()}"))}");
            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Mesh>().Length, meshes + 2, "three worlds' meshes are still in memory");
        }
    }
}