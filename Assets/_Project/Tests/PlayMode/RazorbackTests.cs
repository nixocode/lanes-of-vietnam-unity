using System.Collections;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using LanesOfVietnam.View.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// The Razorback's two operations from the start screen (PLAN §12.151-154): each has its button and its briefing, and
    /// choosing it builds The Razorback's world (its three lanes, its caves, its mist) and starts its match: the standard
    /// fight with the rally, and Up the Steps, the Marines' assault on the second line.
    /// </summary>
    public class RazorbackTests
    {
        private static GameRoot Root => GameRoot.Instance;

        private static void Press(UnityEngine.UIElements.Button b)
        {
            using var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled();
            e.target = b;
            b.SendEvent(e);
        }

        [UnityTest, Category("UIAudit")]
        public IEnumerator The_start_screen_offers_both_and_each_builds_the_razorback()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var screens = Object.FindAnyObjectByType<Screens>();
            foreach (var sc in new[] { Scenarios.Razorback, Scenarios.UpTheSteps })
            {
                screens.ToMenu();
                yield return null;
                Assert.IsTrue(screens.Buttons.ContainsKey($"op-{sc.Id}"), $"the start screen has no button for {sc.Id}");
                Press(screens.Buttons[$"op-{sc.Id}"]);
                Assert.AreSame(sc, screens.ChosenScenario);
                Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, screens.BriefPanel.style.display.value, $"{sc.Id}: no briefing");
                Assert.AreEqual(sc.Title, screens.BriefTitle.text);
                Assert.AreEqual(sc.DateLine, screens.BriefMeta.text);
                StringAssert.Contains(sc.Orders[0], screens.BriefOrders.text);
                screens.Deploy(); screens.Skip();
                yield return null;
                yield return null;
                Assert.AreSame(sc, Root.Scenario);
                Assert.AreSame(Maps.Razorback, Root.WorldMap, $"{sc.Id} did not build The Razorback");
                var st = Root.Driver.State;
                Assert.AreEqual(3, st.Lanes.Length);
                Assert.IsTrue(st.Rally, $"{sc.Id}: no rally");
                Assert.AreEqual(3, st.Caves.Count, $"{sc.Id}: its caves");
                Assert.AreEqual(Maps.Razorback.HalfLength, st.HalfLength, 1e-9);
                Assert.IsTrue(Object.FindAnyObjectByType<SkyLighting>().Mist, $"{sc.Id}: no mist");
                if (sc == Scenarios.UpTheSteps)
                {
                    Assert.AreEqual(MatchMode.Assault, st.Mode);
                    Assert.AreEqual(Side.Us, st.Attacker);
                    Assert.AreEqual(3, st.Objectives.Length, "the second line is not three positions");
                }
                // A few seconds of the fight, and nothing thrown.
                for (int i = 0; i < 60; i++) yield return null;
            }
        }
    }
}
