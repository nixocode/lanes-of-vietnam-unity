using System.Collections;
using System.Linq;
using LanesOfVietnam.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// The shade where things meet the ground (ContactShade, PLAN §12.210): that the firebase bakes one when it is
    /// built, that the ground beside a sandbag wall is in shade and open ground is not, so the bake lies the right way
    /// round on the world, and that the ground is told to read it, and not to when it is off.
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testCategory Contact -testResults "$PWD/Logs/contact.xml"</code>
    /// </summary>
    public class ContactShadeTests
    {
        [UnityTest, Category("Contact")]
        public IEnumerator The_ground_beside_a_wall_is_in_shade_and_open_ground_is_not()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            for (int f = 0; f < 30 && (ContactShade.Instance == null || !ContactShade.Instance.Baked); f++) yield return null;
            var shade = ContactShade.Instance;
            Assert.IsNotNull(shade, "nothing was asked to bake the shade");
            Assert.IsTrue(shade.Baked, "the firebase was built and no shade was baked (see the log's [LOV] contact shade line)");
            Debug.Log($"[LOV] contact shade baked in {shade.BakeMs:F0} ms");

            // Beside each sandbag wall and parapet, on one of its four sides at least, the ground sees less of the sky.
            var cover = Object.FindAnyObjectByType<CoverView>();
            var walls = cover.Built.Where(r => r != null && r.enabled
                                          && (r.name.StartsWith("trench parapet") || r.name.StartsWith("sandbag") || r.name.StartsWith("bunker wall")))
                                   .ToList();
            Assume.That(walls.Count, Is.GreaterThan(0), "the test's premise: the firebase has sandbag walls");
            int shaded = 0;
            foreach (var r in walls)
            {
                var b = r.bounds;
                float least = new[]
                {
                    shade.SeenAt(b.center.x, b.min.z - 0.2f), shade.SeenAt(b.center.x, b.max.z + 0.2f),
                    shade.SeenAt(b.min.x - 0.2f, b.center.z), shade.SeenAt(b.max.x + 0.2f, b.center.z),
                }.Min();
                if (least < 0.9f) shaded++;
            }
            Assert.Greater(shaded, walls.Count * 3 / 4, $"only {shaded} of {walls.Count} walls have shade beside them: the bake is not where they are");

            // Most of the ground is open, and sees the whole sky; a little of it, round what stands, sees much less.
            int open = 0, deep = 0, n = 0;
            for (float x = -60; x <= 60; x += 0.5f)
                for (float z = -30; z <= 38; z += 0.5f)
                {
                    float s = shade.SeenAt(x, z);
                    n++;
                    if (s >= 0.98f) open++;
                    if (s < 0.75f) deep++;
                }
            Debug.Log($"[LOV] contact shade: {100f * open / n:F1}% open, {100f * deep / n:F2}% under 0.75");
            Assert.Greater(open, n / 2, "most of the ground is shaded: the bake sees a wall everywhere");
            Assert.Greater(deep, n / 1000, "nothing is in deep shade: the bake sees nothing standing");

            // The ground is told to read it, and not when it is off.
            Assert.Greater(Shader.GetGlobalVector("_LovContactOn").x, 0f, "the ground is not told to read the shade");
            ContactShade.Enabled = false;
            Assert.AreEqual(0f, Shader.GetGlobalVector("_LovContactOn").x, "the shade off, the ground still reads it");
            ContactShade.Enabled = true;
        }
    }
}
