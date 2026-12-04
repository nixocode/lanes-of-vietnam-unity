using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using NUnit.Framework;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// The camera that follows the fighting (FightWatch, PLAN §12.101): where it goes is where the shots, the dead and
    /// the blasts are, it keeps to one fight against a smaller one, it goes to a much bigger one, and it does not move
    /// when nothing is happening. Fed made-up events, a second of match at a time; no scene.
    /// </summary>
    public class FightWatchTests
    {
        private static void Blast(SimState st, double x, int n = 1)
        {
            for (int i = 0; i < n; i++) st.Events.Add(new SimEvent { Kind = EventKind.GrenadeBlast, Tick = st.Tick, X = x });
        }

        private static void Second(SimState st, FightWatch w)
        {
            for (int t = 0; t < Tune.TickHz; t++) { st.Tick++; w.Feed(st); }
        }

        [Test]
        public void It_follows_the_fight_keeps_to_it_and_goes_to_a_bigger_one()
        {
            var st = new SimState();
            var w = new FightWatch(60f);
            Second(st, w);
            Assert.IsNull(w.Fight, "a fight where nothing has happened");

            // A fight at -20: the camera goes there.
            for (int s = 0; s < 4; s++) { Blast(st, -20, 2); Second(st, w); }
            Assert.That(w.Fight, Is.EqualTo(-20f).Within(4f), "not to the only fight");

            // A smaller one at +30 alongside it: it stays.
            for (int s = 0; s < 4; s++) { Blast(st, -20, 2); Blast(st, 30, 1); Second(st, w); }
            Assert.That(w.Fight, Is.EqualTo(-20f).Within(4f), "swung to a smaller fight");

            // The first one moves along the line: it goes with it.
            for (int s = 0; s < 6; s++) { Blast(st, -20 + 2 * s, 2); Second(st, w); }
            Assert.That(w.Fight, Is.EqualTo(-10f).Within(7f), "did not follow the fight as it moved (it trails it by a few metres: the heat of where it was is still dying away)");

            // A much bigger one at +30: it goes there.
            for (int s = 0; s < 4; s++) { Blast(st, -10, 1); Blast(st, 30, 6); Second(st, w); }
            Assert.That(w.Fight, Is.EqualTo(30f).Within(4f), "stayed with a small fight while a big one went on");

            // Quiet for a long time: it stays where it was.
            float was = w.Fight.Value;
            for (int s = 0; s < 60; s++) Second(st, w);
            Assert.AreEqual(was, w.Fight.Value, 0.01f, "moved with nothing happening");

            // A new match: the last one's fighting forgotten.
            var next = new SimState();
            w.Feed(next);
            Assert.IsNull(w.Fight, "remembered the last match's fight");
        }
    }
}
