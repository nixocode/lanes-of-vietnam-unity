using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// A moment the owner marked in a match (W3, the thinking view: the owner, 2026-10-19, "a mark key"), and how to get
    /// back to it: the operation, its seed, who played which side at what level and length, the tick and where the camera
    /// was, and every command the match applied up to then (<see cref="LiveMatch.Log"/>). The match is a function of those,
    /// so <see cref="Replay"/> puts it back exactly as he saw it, for `simcs replay` and a capture's `replay=`.
    ///
    /// Written as plain text, one block a mark, so the game can write it in the browser and simcs read it with nothing else:
    /// <code>
    /// mark scenario=rice-fields seed=3 player=Us level=Veteran length=Standard tick=1234 camera=-6.50
    /// cmd 120 Buy Us squad=0 order=- card=us-rifle lane=1 aim=0 cover=0 lever=Auto post=0
    /// end
    /// </code>
    /// </summary>
    public sealed class Mark
    {
        public string Scenario = "firebase";
        public int Seed;
        public Side? Player;
        public Difficulty Level = Difficulty.Veteran;
        public MatchLength Length = MatchLength.Standard;
        public int Tick;
        public double CameraX;
        public readonly List<LiveMatch.Applied> Log = new List<LiveMatch.Applied>();
    }

    public static class Marks
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>The marks as text, to save.</summary>
        public static string Write(IReadOnlyList<Mark> marks)
        {
            var sb = new StringBuilder();
            foreach (var m in marks)
            {
                sb.Append("mark scenario=").Append(m.Scenario).Append(" seed=").Append(m.Seed.ToString(Inv))
                  .Append(" player=").Append(m.Player?.ToString() ?? "-").Append(" level=").Append(m.Level)
                  .Append(" length=").Append(m.Length).Append(" tick=").Append(m.Tick.ToString(Inv))
                  .Append(" camera=").Append(m.CameraX.ToString("F2", Inv)).Append('\n');
                foreach (var a in m.Log)
                {
                    if (!a.Accepted) continue;
                    var c = a.Command;
                    sb.Append("cmd ").Append(a.Tick.ToString(Inv)).Append(' ').Append(c.Kind).Append(' ').Append(c.Side)
                      .Append(" squad=").Append(c.Squad.ToString(Inv)).Append(" order=").Append(c.Order?.ToString() ?? "-")
                      .Append(" card=").Append(string.IsNullOrEmpty(c.Card) ? "-" : c.Card).Append(" lane=").Append(c.Lane.ToString(Inv))
                      .Append(" aim=").Append(c.AimX.ToString("R", Inv)).Append(" cover=").Append(c.Cover.ToString(Inv))
                      .Append(" lever=").Append(c.Lever).Append(" post=").Append(c.PostNo.ToString(Inv)).Append('\n');
                }
                sb.Append("end\n");
            }
            return sb.ToString();
        }

        /// <summary>Marks read back from text (what <see cref="Write"/> wrote).</summary>
        public static List<Mark> Read(string text)
        {
            var outv = new List<Mark>();
            Mark m = null;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(' ');
                if (parts[0] == "mark")
                {
                    m = new Mark();
                    foreach (var p in parts)
                    {
                        int eq = p.IndexOf('=');
                        if (eq < 0) continue;
                        string k = p.Substring(0, eq), v = p.Substring(eq + 1);
                        switch (k)
                        {
                            case "scenario": m.Scenario = v; break;
                            case "seed": m.Seed = int.Parse(v, Inv); break;
                            case "player": m.Player = v == "-" ? (Side?)null : (Side)Enum.Parse(typeof(Side), v); break;
                            case "level": m.Level = (Difficulty)Enum.Parse(typeof(Difficulty), v); break;
                            case "length": m.Length = (MatchLength)Enum.Parse(typeof(MatchLength), v); break;
                            case "tick": m.Tick = int.Parse(v, Inv); break;
                            case "camera": m.CameraX = double.Parse(v, Inv); break;
                        }
                    }
                }
                else if (parts[0] == "cmd" && m != null && parts.Length >= 4)
                {
                    var c = new Command
                    {
                        Kind = (CommandKind)Enum.Parse(typeof(CommandKind), parts[2]),
                        Side = (Side)Enum.Parse(typeof(Side), parts[3]),
                    };
                    for (int i = 4; i < parts.Length; i++)
                    {
                        int eq = parts[i].IndexOf('=');
                        if (eq < 0) continue;
                        string k = parts[i].Substring(0, eq), v = parts[i].Substring(eq + 1);
                        switch (k)
                        {
                            case "squad": c.Squad = int.Parse(v, Inv); break;
                            case "order": c.Order = v == "-" ? (Order?)null : (Order)Enum.Parse(typeof(Order), v); break;
                            case "card": c.Card = v == "-" ? null : v; break;
                            case "lane": c.Lane = int.Parse(v, Inv); break;
                            case "aim": c.AimX = double.Parse(v, Inv); break;
                            case "cover": c.Cover = int.Parse(v, Inv); break;
                            case "lever": c.Lever = (Lever)Enum.Parse(typeof(Lever), v); break;
                            case "post": c.PostNo = int.Parse(v, Inv); break;
                        }
                    }
                    m.Log.Add(new LiveMatch.Applied { Tick = int.Parse(parts[1], Inv), Command = c, Accepted = true });
                }
                else if (parts[0] == "end" && m != null)
                {
                    outv.Add(m);
                    m = null;
                }
            }
            return outv;
        }

        /// <summary>The match the mark was made in: its operation's options for that seed, side, level and length.</summary>
        public static MatchOptions Options(Mark m)
        {
            var sc = Scenarios.ById(m.Scenario) ?? Scenarios.Firebase;
            return sc.Options(m.Seed, m.Player, m.Level, m.Length);
        }

        /// <summary>The match put back to the marked tick: its commands issued before the ticks they were applied on.</summary>
        public static LiveMatch Replay(Mark m)
        {
            var lm = new LiveMatch(Options(m));
            int k = 0;
            while (!lm.State.Over && lm.State.Tick < m.Tick)
            {
                while (k < m.Log.Count && m.Log[k].Tick == lm.State.Tick + 1) lm.Issue(m.Log[k++].Command);
                lm.Step();
            }
            return lm;
        }
    }
}
