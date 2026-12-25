using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// DIG IN, the campaign's third screen (PLAN §12.180): the ground of the battle next seen from above, lane by lane, and
    /// what can be built on the player's half of it for his supplies (Sim.CampaignWorks). A place is chosen on the plan,
    /// then what goes there; TAKE BACK undoes the last until the battle is fought. Each action is a public method the
    /// buttons only call, as on every screen.
    /// </summary>
    public sealed partial class Screens
    {
        public VisualElement DigInPanel { get; private set; }
        /// <summary>The plan: the lanes, the farthest at the top as the camera sees them, every position in its place along them.</summary>
        public VisualElement DigPlan { get; private set; }
        public Label DigSupplies { get; private set; }
        public Label DigAt { get; private set; }
        /// <summary>The place chosen on the plan (null: none yet), one of CampaignWorks.Sites.</summary>
        public WorkSite DigSite { get; private set; }

        private static readonly WorkKind[] Kinds = { WorkKind.Position, WorkKind.Trench, WorkKind.Bunker, WorkKind.Wire, WorkKind.Punji };
        /// <summary>What there was before each thing built since the last battle: the works and the supplies, as saved.</summary>
        private readonly Stack<string> _digBefore = new Stack<string>();
        /// <summary>The world has to be built again for the battle about to begin, for what is built on it has changed (Begin's card).</summary>
        private bool _worksChange;

        private void BuildDigIn(VisualElement root)
        {
            DigInPanel = new VisualElement { name = "digin" };
            DigInPanel.AddToClassList("screen");
            DigInPanel.AddToClassList("digin");
            Text(DigInPanel, "DIG IN", "title");
            DigSupplies = Text(DigInPanel, "", "kicker");
            DigPlan = new VisualElement(); DigPlan.AddToClassList("dig-plan"); DigInPanel.Add(DigPlan);
            DigAt = Text(DigInPanel, "", "brief-text");
            var row = new VisualElement(); row.AddToClassList("choice-row"); DigInPanel.Add(row);
            foreach (var k in Kinds)
            {
                var kind = k;
                Btn(row, $"dig-{k.ToString().ToLowerInvariant()}", WorkName(k), () => BuildWork(kind), "choice").AddToClassList("dig-kind");
            }
            Btn(row, "dig-undo", "TAKE BACK", TakeBack, "choice");
            Btn(row, "dig-done", "DONE", OpenCampaign, "deploy");
            root.Add(DigInPanel);
        }

        // --- actions ------------------------------------------------------------

        public void OpenDigIn()
        {
            if (Campaign == null || Campaign.Over) return;
            DigSite = null;
            Enter(FlowState.DigIn);
        }

        /// <summary>Choose the place on the plan at x along a lane, if something can be built there.</summary>
        public void ChooseSite(int lane, double x)
        {
            if (Campaign == null || Campaign.Over) return;
            DigSite = Works.At(CampaignWorks.Sites(Campaign), lane, x);
            SyncDigIn();
        }

        /// <summary>Build it at the place chosen, if it can be.</summary>
        public void BuildWork(WorkKind kind)
        {
            if (Campaign == null || Campaign.Over || DigSite == null) return;
            string before = JsonUtility.ToJson(Campaign);
            if (!CampaignWorks.Build(Campaign, DigSite, kind)) return;
            _digBefore.Push(before);
            CampaignStore.Save(Campaign);
            ChooseSite(DigSite.Lane, DigSite.X);
        }

        /// <summary>The last thing built since the last battle, not built after all: its supplies back.</summary>
        public void TakeBack()
        {
            if (Campaign == null || Campaign.Over || _digBefore.Count == 0) return;
            // (Only the works and the supplies: a perk bought in between stays bought.)
            var was = JsonUtility.FromJson<CampaignState>(_digBefore.Pop());
            Campaign.Works = was.Works;
            Campaign.Supplies = was.Supplies;
            CampaignStore.Save(Campaign);
            if (DigSite != null) ChooseSite(DigSite.Lane, DigSite.X); else SyncDigIn();
        }

        /// <summary>For a picture of it (Screens.ShowForCapture): a trench and a bunker built, a place chosen.</summary>
        private void DigForCapture()
        {
            Campaign.Supplies[(int)Sim.Campaign.Playing(Campaign)] = 7;
            foreach (var k in new[] { WorkKind.Trench, WorkKind.Bunker, WorkKind.Wire })
            {
                var at = CampaignWorks.Sites(Campaign).LastOrDefault(s => CampaignWorks.Blocked(Campaign, s, k) == null);
                if (at != null) CampaignWorks.Build(Campaign, at, k);
            }
            DigSite = CampaignWorks.Sites(Campaign).FirstOrDefault(s => Kinds.Any(k => CampaignWorks.Blocked(Campaign, s, k) == null));
            Enter(FlowState.DigIn);
        }

        // --- what it shows ------------------------------------------------------

        private static string WorkName(WorkKind k) => k == WorkKind.Position ? "SANDBAGS" : k == WorkKind.Trench ? "TRENCH" : k == WorkKind.Wire ? "WIRE" : k == WorkKind.Punji ? "STAKES" : "BUNKER";

        private static string GroundName(CoverKind? k) => k switch
        {
            CoverKind.Crater => "SHELL HOLE", CoverKind.Berm => "BANK", CoverKind.Sandbag => "SANDBAGS",
            CoverKind.Trench => "TRENCH", CoverKind.Bunker => "BUNKER", _ => "OPEN GROUND",
        };

        private static string LaneName(int lane) => lane == 0 ? "Near lane" : lane == 1 ? "Middle lane" : "Back lane";

        private void SyncDigIn()
        {
            if (Buttons.TryGetValue("camp-dig", out var dig)) dig.SetEnabled(!Campaign.Over);
            if (DigPlan == null || State != FlowState.DigIn || Campaign.Over) return;
            var c = Campaign;
            var me = Sim.Campaign.Playing(c);
            var map = Sim.Campaign.Next(c).Map;
            int have = c.Supplies[(int)me];
            DigSupplies.text = $"{Sim.Campaign.Next(c).Title} · {SideName(me)} · SUPPLIES {have}";

            DigPlan.Clear();
            double half = map.HalfLength;
            float Along(double metres) => (float)(metres / (2 * half) * 100);
            VisualElement Put(VisualElement e, int lane, double x, double length)
            {
                // (The farthest lane at the top, as the battle's camera has them.)
                float each = 100f / map.Lanes.Length;
                e.AddToClassList("dig-at");
                e.style.left = Length.Percent(Along(x - length * 0.5 + half));
                e.style.width = Length.Percent(Along(length));
                e.style.top = Length.Percent((map.Lanes.Length - 1 - lane) * each + each * 0.2f);
                e.style.height = Length.Percent(each * 0.6f);
                DigPlan.Add(e);
                return e;
            }
            for (int lane = 0; lane < map.Lanes.Length; lane++) Put(new VisualElement { pickingMode = PickingMode.Ignore }, lane, 0, 2 * half).AddToClassList("dig-lane");
            var middle = new VisualElement { pickingMode = PickingMode.Ignore };
            middle.AddToClassList("dig-middle"); DigPlan.Add(middle);

            var mine = CampaignWorks.Of(c, me);
            var cover = Works.On(map, mine);
            var sites = CampaignWorks.Sites(c);
            foreach (var p in cover)
            {
                if (sites.Any(s => s.Cover == p.Id)) continue;
                int lane = 0;
                for (int l = 1; l < map.Lanes.Length; l++) if (System.Math.Abs(map.Lanes[l] - p.Z) < System.Math.Abs(map.Lanes[lane] - p.Z)) lane = l;
                Put(new Label(GroundName(p.Kind)) { pickingMode = PickingMode.Ignore }, lane, p.X, p.Length).AddToClassList("dig-theirs");
            }
            foreach (var s in sites)
            {
                var site = s;
                var b = new Button(() => ChooseSite(site.Lane, site.X)) { text = GroundName(s.Is), focusable = false };
                Put(b, s.Lane, s.X, s.Length);
                b.AddToClassList("dig-site");
                bool built = s.Cover >= 0 && cover[s.Cover].Work != WorkKind.None;
                b.EnableInClassList("open", s.Cover < 0);
                b.EnableInClassList("built", built);
                b.EnableInClassList("wrecked", !built && mine.Any(w => w.Ruined && !Belts.Is(w.Kind) && w.Lane == s.Lane && System.Math.Abs(w.X - s.X) <= Tune.WorkNear));
                b.EnableInClassList("on", DigSite != null && DigSite.Lane == s.Lane && System.Math.Abs(DigSite.X - s.X) < 0.01);
            }
            foreach (var w in mine)
                if (Belts.Is(w.Kind))
                    Put(new VisualElement { pickingMode = PickingMode.Ignore }, w.Lane, w.X, 2 * Tune.BeltDeep).AddToClassList(w.Ruined ? "dig-belt-cut" : "dig-belt");

            foreach (var k in Kinds)
            {
                if (!Buttons.TryGetValue($"dig-{k.ToString().ToLowerInvariant()}", out var b)) continue;
                string why = DigSite == null ? "CHOOSE A PLACE" : CampaignWorks.Blocked(c, DigSite, k);
                int cost = DigSite == null ? CampaignWorks.Cost(k) : CampaignWorks.CostAt(c, DigSite, k);
                b.text = Two($"{WorkName(k)} · {cost}", why != null ? why.ToUpperInvariant() : k == WorkKind.Position ? "A WALL TO KNEEL BEHIND" : k == WorkKind.Trench ? "DEEP: HARD TO HIT" : k == WorkKind.Wire ? "IN FRONT: SLOWS THEM" : k == WorkKind.Punji ? "IN FRONT: HURTS THEM" : "A ROOF OVER IT");
                b.style.display = k == WorkKind.Punji && me != Side.Vc ? DisplayStyle.None : DisplayStyle.Flex;
                b.SetEnabled(why == null);
            }
            if (Buttons.TryGetValue("dig-undo", out var undo)) undo.SetEnabled(_digBefore.Count > 0);
            int against = CampaignWorks.Of(c, Combat.Other(me)).Count(w => !w.Ruined);
            string enemy = against == 0 ? "The enemy digs in as you do, work for work, three at most."
                : $"{System.Math.Min(CampaignWorks.EnemyKeeps, against)} of the works you dug here as the other side will be held against you.";
            DigAt.text = DigSite == null
                ? $"Choose a place on your half. A work stays on this map until a bomb wrecks it, and while you hold it your side keeps its nerve: {Sim.Tune.WorkSteady * 100:0}% less heart lost for each, up to {Sim.Tune.WorkSteadyMost}. {enemy}"
                : $"{LaneName(DigSite.Lane)}, {System.Math.Abs(DigSite.X):0} m short of the middle: {GroundName(DigSite.Is).ToLowerInvariant()}, {DigSite.Length:0} m long. {enemy}";
        }
    }
}
