using System;
using System.Collections.Generic;
using System.Linq;

namespace LanesOfVietnam.Sim
{
    /// <summary>What has been built on one map in a campaign, by either side.</summary>
    [Serializable]
    public sealed class MapWorks
    {
        public string Map;
        public List<Work> Built = new List<Work>();
    }

    /// <summary>
    /// What a campaign builds (PLAN §12.172, Sim.Works): between battles a side spends supplies on works, on the map of the
    /// battle next, and they stand there until a bomb wrecks them.
    ///
    ///   supplies   a side opens with OpeningSupplies; a battle won pays WinSupplies, one lost LossSupplies. A currency of
    ///              their own, so that digging in never competes with merit's upgrades. A work costs its Cost, half where
    ///              the same was wrecked
    ///   kept       works are a map's: the firebase is fought over in battles 1, 2, 3 and 7, LZ X-Ray in 4 to 6, Rice
    ///              Fields in 8 to 10. A battle won leaves them as they ended it; one lost leaves them as they were before
    ///              it, as it does the veterans
    ///   his own    the sides alternate, so the player comes back to ground he dug as the other side: EnemyKeeps of those
    ///              works, the strongest, stand against him
    ///   computer   digs as the player does, work for work, up to ComputerMost: none if he built none, and the match is
    ///              then the one there was before there were works
    /// </summary>
    public static class CampaignWorks
    {
        public const int OpeningSupplies = 3, WinSupplies = 3, LossSupplies = 1, EnemyKeeps = 2, ComputerMost = 3;

        public static int Cost(WorkKind k) => k == WorkKind.Bunker ? 3 : k == WorkKind.Trench ? 2 : k == WorkKind.Position ? 1 : 0;

        /// <summary>What a side can build on a map: at a landing zone, reached by helicopter, holes in the ground and nothing else.</summary>
        public static bool Offers(MapDef map, WorkKind k)
            => k == WorkKind.Trench || (k != WorkKind.None && double.IsNaN(map.Lz));

        private static MapWorks On(CampaignState c, string map, bool make)
        {
            var on = c.Works.Find(w => w.Map == map);
            if (on == null && make) c.Works.Add(on = new MapWorks { Map = map });
            return on;
        }

        /// <summary>A side's works on the map of the battle next (those wrecked among them, Ruined).</summary>
        public static List<Work> Of(CampaignState c, Side side)
        {
            var sc = Campaign.Next(c);
            var on = sc == null ? null : On(c, sc.Map.Id, false);
            return on == null ? new List<Work>() : on.Built.Where(w => w.Side == side).ToList();
        }

        /// <summary>The places the player can build before the battle next, with what he has built there already counted.</summary>
        public static List<WorkSite> Sites(CampaignState c)
        {
            var side = Campaign.Playing(c);
            return Works.Sites(State(c, side), side);
        }

        /// <summary>The map of the battle next with a side's works on it and nobody there: what the sites are found on.</summary>
        private static SimState State(CampaignState c, Side side)
        {
            var o = Campaign.Next(c).Options(1, side, c.Level);
            o.Built = Of(c, side);
            return Match.Create(o);
        }

        /// <summary>What this costs at this place: half, a point at the least, where the same was wrecked.</summary>
        public static int CostAt(CampaignState c, WorkSite at, WorkKind k)
        {
            var was = Of(c, Campaign.Playing(c)).Find(w => w.Ruined && w.Lane == at.Lane && Math.Abs(w.X - at.X) <= Tune.WorkNear);
            return was != null && was.Kind == k ? Math.Max(1, Cost(k) / 2) : Cost(k);
        }

        /// <summary>Why the player cannot build this here now, or null if he can.</summary>
        public static string Blocked(CampaignState c, WorkSite at, WorkKind k)
        {
            var sc = Campaign.Next(c);
            if (sc == null) return "the campaign is over";
            if (!Offers(sc.Map, k)) return "nothing came in to build it with";
            var why = Works.Blocked(at, k);
            if (why != null) return why;
            return c.Supplies[(int)Campaign.Playing(c)] < CostAt(c, at, k) ? "not enough supplies" : null;
        }

        /// <summary>Build it, for the player's side of the battle next. True if it was built.</summary>
        public static bool Build(CampaignState c, WorkSite at, WorkKind k)
        {
            if (Blocked(c, at, k) != null) return false;
            var side = Campaign.Playing(c);
            c.Supplies[(int)side] -= CostAt(c, at, k);
            var on = On(c, Campaign.Next(c).Map.Id, true);
            on.Built.RemoveAll(w => w.Side == side && w.Lane == at.Lane && Math.Abs(w.X - at.X) <= Tune.WorkNear);
            on.Built.Add(new Work { Side = side, Kind = k, Lane = at.Lane, X = at.X, Length = at.Length });
            return true;
        }

        /// <summary>What stands when the battle next begins: his works, two at most of those he dug here as the other side, and the computer's.</summary>
        public static List<Work> Standing(CampaignState c)
        {
            var side = Campaign.Playing(c);
            var foe = Combat.Other(side);
            var mine = Of(c, side).Where(w => !w.Ruined).ToList();
            var theirs = Of(c, foe).Where(w => !w.Ruined).OrderByDescending(w => Cost(w.Kind)).ThenBy(w => w.Lane).ThenBy(w => w.X).Take(EnemyKeeps).ToList();
            var all = mine.Concat(theirs).ToList();
            int more = Math.Min(ComputerMost, mine.Count) - theirs.Count;
            if (more <= 0) return all;
            // The computer's own, the places nearest its enemy last: it digs in from its own end, the best it can at each.
            var o = Campaign.Next(c).Options(1, side, c.Level);
            o.Built = all;
            foreach (var at in Works.Sites(Match.Create(o), foe).OrderBy(w => Math.Abs(Math.Abs(w.X) - Campaign.Next(c).Map.HalfLength * 0.5)).ThenBy(w => w.Lane).ThenBy(w => w.X))
            {
                if (more == 0) break;
                foreach (var k in new[] { WorkKind.Trench, WorkKind.Position })
                {
                    if (!Offers(Campaign.Next(c).Map, k) || Works.Blocked(at, k) != null) continue;
                    all.Add(new Work { Side = foe, Kind = k, Lane = at.Lane, X = at.X, Length = at.Length });
                    more--;
                    break;
                }
            }
            return all;
        }

        /// <summary>The battle next has ended in st: supplies paid; won, the map's works are as the battle left them.</summary>
        internal static void After(CampaignState c, SimState st, Side side, bool won)
        {
            c.Supplies[(int)side] += won ? WinSupplies : LossSupplies;
            if (!won) return;
            var ended = Works.Standing(st).Where(w => w.Side == side).ToList();
            if (ended.Count == 0 && Of(c, side).Count == 0) return;
            var on = On(c, Campaign.Next(c).Map.Id, true);
            // (What was wrecked in an earlier battle and not put back is still to be had at half price.)
            var ruins = on.Built.Where(w => w.Side == side && w.Ruined && !ended.Any(e => e.Lane == w.Lane && Math.Abs(e.X - w.X) <= Tune.WorkNear)).ToList();
            on.Built.RemoveAll(w => w.Side == side);
            on.Built.AddRange(ended);
            on.Built.AddRange(ruins);
        }
    }
}
