using System;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using NUnit.Framework;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// The soldier's view's arithmetic (SoldierShot, PLAN §12.106): the camera behind and over a man's shoulder, never in
    /// the ground, turned after him the short way round, and on one of the player's own men. It uses no engine types, so
    /// these run outside Unity as the simulation's tests do (a cloud session compiled them against Sim/ and SoldierShot.cs
    /// alone). What it looks like up close is the Mac's to see.
    /// </summary>
    public class SoldierViewTests
    {
        private static readonly Func<double, double, double> Flat = (x, z) => 0;

        private static (double fx, double fz, double rx, double rz) Frame(double yaw)
        {
            double r = yaw * Math.PI / 180;
            return (Math.Sin(r), Math.Cos(r), Math.Cos(r), -Math.Sin(r));
        }

        [Test]
        public void Angles_wrap_into_a_half_turn_either_way()
        {
            Assert.AreEqual(0, SoldierShot.Wrap(360), 1e-9);
            Assert.AreEqual(-90, SoldierShot.Wrap(270), 1e-9);
            Assert.AreEqual(180, SoldierShot.Wrap(-180), 1e-9);
            Assert.AreEqual(10, SoldierShot.Wrap(730), 1e-9);
        }

        [Test]
        public void The_camera_turns_after_him_the_short_way_and_never_past()
        {
            // From 170 to -170 is twenty degrees through 180, not 340 back through 0.
            double y = SoldierShot.Turn(170, -170, 0.1, SoldierShot.TurnRate);
            Assert.That(Math.Abs(SoldierShot.Wrap(y - 170)) < 20 && Math.Abs(SoldierShot.Wrap(y - -170)) < 20, $"went the long way: {y}");
            double a = 0;
            for (int i = 0; i < 600; i++)
            {
                double before = Math.Abs(SoldierShot.Wrap(90 - a));
                a = SoldierShot.Turn(a, 90, 1.0 / 60, SoldierShot.TurnRate);
                Assert.LessOrEqual(Math.Abs(SoldierShot.Wrap(90 - a)), before + 1e-9, "turned away from him");
                Assert.LessOrEqual(a, 90 + 1e-9, "overshot");
            }
            Assert.AreEqual(90, a, 0.01, "ten seconds on, it is behind him");
        }

        [Test]
        public void The_turn_is_the_same_at_any_frame_rate()
        {
            double a30 = 0, a120 = 0;
            for (int i = 0; i < 30; i++) a30 = SoldierShot.Turn(a30, 60, 1.0 / 30, SoldierShot.TurnRate);
            for (int i = 0; i < 120; i++) a120 = SoldierShot.Turn(a120, 60, 1.0 / 120, SoldierShot.TurnRate);
            Assert.AreEqual(a30, a120, 1e-6);
        }

        [TestCase(0.0), TestCase(90.0), TestCase(-90.0), TestCase(200.0)]
        public void On_flat_ground_it_is_behind_him_to_his_right_and_over_him(double yaw)
        {
            var e = SoldierShot.Place(5, 1.45, -20, yaw, 0, SoldierShot.Back, Flat);
            var (fx, fz, rx, rz) = Frame(yaw);
            double dx = e.X - 5, dz = e.Z - -20;
            Assert.AreEqual(-SoldierShot.Back, dx * fx + dz * fz, 1e-6, "behind him");
            Assert.AreEqual(SoldierShot.Right, dx * rx + dz * rz, 1e-6, "to his right");
            Assert.AreEqual(1.45 + SoldierShot.Over, e.Y, 1e-6, "over his shoulder");
            Assert.AreEqual(SoldierShot.Back, e.Back, 1e-9);
            // Looking the way he does (a little to the left, from his right shoulder), a little down.
            Assert.Less(Math.Abs(SoldierShot.Wrap(e.Yaw - yaw)), 5, "looks along him");
            Assert.Greater(e.Pitch, 0, "looks a little down");
            Assert.Less(e.Pitch, 10);
        }

        [Test]
        public void A_man_lying_down_is_looked_at_from_low_but_never_from_the_ground()
        {
            var e = SoldierShot.Place(0, SoldierShot.ShoulderOf(Posture.Prone), 0, 90, SoldierShot.MinTilt, SoldierShot.Back, Flat);
            Assert.GreaterOrEqual(e.Y, SoldierShot.Clear - 1e-9);
            Assert.Less(SoldierShot.ShoulderOf(Posture.Prone), SoldierShot.ShoulderOf(Posture.Crouched));
            Assert.Less(SoldierShot.ShoulderOf(Posture.Crouched), SoldierShot.ShoulderOf(Posture.Standing));
        }

        [Test]
        public void A_bank_behind_him_brings_the_camera_in_rather_than_into_the_earth()
        {
            // Facing +x; the ground rises two metres a metre behind him (x < -1): a trench's back wall, a paddy's bund.
            Func<double, double, double> bank = (x, z) => x < -1 ? 2.0 : 0.0;
            var e = SoldierShot.Place(0, 1.0, 0, 90, 0, SoldierShot.Back, bank);
            Assert.Less(e.Back, SoldierShot.Back, "brought in");
            Assert.GreaterOrEqual(e.Back, SoldierShot.NearBack * 0.5 - 1e-9);
            Assert.GreaterOrEqual(e.Y, bank(e.X, e.Z) + SoldierShot.Clear - 1e-9, "out of the ground");
        }

        [Test]
        public void In_a_trench_the_lens_goes_down_its_middle_and_its_near_plane_meets_no_side()
        {
            // A trench 1.3 m wide and 1.05 deep along x, as the maps cut them; a man down in its bottom (his shoulder 0.45 up), facing +x.
            Func<double, double, double> trench = (x, z) => Math.Abs(z) < 0.65 ? -1.05 : 0.0;
            var e = SoldierShot.Place(0, -1.05 + SoldierShot.ShoulderOf(Posture.Prone), 0, 90, 0, SoldierShot.Back, trench);
            Assert.Less(e.Y, 0.0, "under the lip, not lifted over it");
            Assert.LessOrEqual(Math.Abs(e.Z) + SoldierShot.NearSide, 0.65 + 1e-9, "the near plane is clear of the sides");
            Assert.Less(e.Lifted, 0.05);
            // On open ground it is to his right as ever.
            var open = SoldierShot.Place(0, 1.45, 0, 90, 0, SoldierShot.Back, Flat);
            Assert.AreEqual(-SoldierShot.Right, open.Z, 1e-6);
        }

        [Test]
        public void Raised_over_him_it_looks_down_more_and_keeps_him_in_the_picture()
        {
            var level = SoldierShot.Place(0, 1.45, 0, 90, 0, 6, Flat);
            var high = SoldierShot.Place(0, 1.45, 0, 90, SoldierShot.MaxTilt, 6, Flat);
            Assert.Greater(high.Y, level.Y + 3);
            Assert.Greater(high.Pitch, level.Pitch + 5);
            // His shoulder is inside half the lens below the middle of the picture.
            double dx = 0 - high.X, dz = 0 - high.Z, dy = 1.45 - high.Y;
            double toHim = -Math.Atan2(dy, Math.Sqrt(dx * dx + dz * dz)) * 180 / Math.PI;
            Assert.Less(toHim - high.Pitch, SoldierShot.Lens / 2, "he has gone out of the bottom of the picture");
        }

        [Test]
        public void The_wheel_and_the_tilt_are_kept_in_their_ranges()
        {
            var near = SoldierShot.Place(0, 1.45, 0, 0, 0, 0.1, Flat);
            var far = SoldierShot.Place(0, 1.45, 0, 0, 0, 100, Flat);
            Assert.AreEqual(SoldierShot.NearBack, near.Back, 1e-9);
            Assert.AreEqual(SoldierShot.FarBack, far.Back, 1e-9);
            var over = SoldierShot.Place(0, 1.45, 0, 0, 500, SoldierShot.Back, Flat);
            var most = SoldierShot.Place(0, 1.45, 0, 0, SoldierShot.MaxTilt, SoldierShot.Back, Flat);
            Assert.AreEqual(most.Y, over.Y, 1e-9);
        }

        [Test]
        public void The_enemy_is_east_of_the_Americans_unless_the_map_turns_them()
        {
            Assert.AreEqual(90, SoldierShot.TowardEnemy(Side.Us, false));
            Assert.AreEqual(-90, SoldierShot.TowardEnemy(Side.Vc, false));
            Assert.AreEqual(-90, SoldierShot.TowardEnemy(Side.Us, true));
            Assert.AreEqual(90, SoldierShot.TowardEnemy(Side.Vc, true));
        }

        // Two American squads and a VC cell along the line.
        private static SimState Line()
        {
            var st = new SimState();
            void Add(int squad, Side side, double x, int rank, bool leader = false)
                => st.Men.Add(new Man { Id = st.Men.Count, Squad = squad, Side = side, X = x, Rank = rank, Leader = leader });
            Add(0, Side.Us, -30, 1);
            Add(0, Side.Us, -28, 0);
            Add(0, Side.Us, -26, 2, leader: true);
            Add(1, Side.Us, 0, 0);
            Add(1, Side.Us, 2, 1);
            Add(2, Side.Vc, 10, 0, leader: true);
            return st;
        }

        [Test]
        public void It_goes_to_the_selected_squads_leader_else_its_lead_man()
        {
            var st = Line();
            Assert.AreEqual(2, SoldierShot.Choose(st, Side.Us, 0, -1, 0), "the leader");
            st.Men[2].Alive = false;
            Assert.AreEqual(1, SoldierShot.Choose(st, Side.Us, 0, -1, 0), "the leader dead: the lead man");
            Assert.AreEqual(3, SoldierShot.Choose(st, Side.Us, 1, -1, -100), "no leader: the lead man");
        }

        [Test]
        public void With_no_squad_it_takes_the_man_nearest_the_middle_of_the_picture()
        {
            var st = Line();
            Assert.AreEqual(4, SoldierShot.Choose(st, Side.Us, -1, -1, 1.5));
            Assert.AreEqual(0, SoldierShot.Choose(st, Side.Us, -1, -1, -45));
            // Never one of the enemy's, however near.
            Assert.AreEqual(4, SoldierShot.Choose(st, Side.Us, -1, -1, 10));
            Assert.AreEqual(5, SoldierShot.Choose(st, Side.Vc, -1, -1, -30));
        }

        [Test]
        public void It_keeps_the_man_it_is_on_while_he_lives_and_leaves_him_when_he_falls()
        {
            var st = Line();
            Assert.AreEqual(0, SoldierShot.Choose(st, Side.Us, 0, 0, 0));
            Assert.AreEqual(2, SoldierShot.Choose(st, Side.Us, 0, 5, 0), "not the enemy's man, even if asked");
            Assert.AreEqual(2, SoldierShot.Choose(st, Side.Us, 0, 3, 0), "not a man of another squad than asked");
            st.Men[0].Alive = false;
            Assert.AreEqual(2, SoldierShot.Choose(st, Side.Us, 0, 0, 0));
        }

        [Test]
        public void With_nobody_left_there_is_nobody_to_be_on()
        {
            var st = Line();
            foreach (var m in st.Men) if (m.Side == Side.Us) m.Alive = false;
            Assert.AreEqual(-1, SoldierShot.Choose(st, Side.Us, 0, 2, 0));
            Assert.AreEqual(-1, SoldierShot.Choose(st, Side.Us, -1, -1, 0));
            Assert.AreEqual(-1, SoldierShot.Choose(null, Side.Us, -1, -1, 0));
        }

        [Test]
        public void A_and_D_step_through_his_squad_and_round()
        {
            var st = Line();
            Assert.AreEqual(1, SoldierShot.Next(st, 0, 1));
            Assert.AreEqual(2, SoldierShot.Next(st, 1, 1));
            Assert.AreEqual(0, SoldierShot.Next(st, 2, 1), "round from the last to the first");
            Assert.AreEqual(2, SoldierShot.Next(st, 0, -1), "and back from the first to the last");
            st.Men[1].Alive = false;
            Assert.AreEqual(2, SoldierShot.Next(st, 0, 1), "past the dead");
            Assert.AreEqual(4, SoldierShot.Next(st, 3, 1), "only his own squad");
            Assert.AreEqual(3, SoldierShot.Next(st, 4, 1));
            st.Men[4].Alive = false;
            Assert.AreEqual(3, SoldierShot.Next(st, 3, 1), "the only one left: himself");
        }

        [Test]
        public void The_view_writes_nothing_to_the_simulation()
        {
            // The view's files may read the simulation; none of them may change a man (a camera is not an order).
            string dir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Assets/_Project/Scripts/View");
            foreach (var f in new[] { "SoldierShot.cs", "SoldierView.cs" })
            {
                string src = System.IO.File.ReadAllText(System.IO.Path.Combine(dir, f));
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(src, @"\.(X|Z|Alive|Posture|Squad|Order|Pin)\s*=[^=]"),
                    $"{f} assigns to the simulation's state");
                Assert.IsFalse(src.Contains("Command."), $"{f} issues a command");
            }
        }
    }
}
