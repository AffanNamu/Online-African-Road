using System.Linq;
using ARO.NetCore;
using Xunit;

public class RoomPlanTests
{
    [Fact] public void A_server_without_plans_keeps_the_old_rule()
    {
        Assert.False(RoomPlan.Supported(null)); Assert.False(RoomPlan.Supported("")); Assert.True(RoomPlan.Complete(null, null, null, null, true)); Assert.False(RoomPlan.Complete("", "", "", "", false));
        Assert.Equal(DriveRegions.Shipped, RoomPlan.World(null, null).RouteId);
    }

    [Fact] public void A_room_whose_leader_has_not_planned_yet_needs_a_route() { Assert.False(RoomPlan.Complete("drive", null, null, null, false)); Assert.True(RoomPlan.Complete("drive", null, null, null, true)); }

    [Fact] public void Each_activity_needs_its_own_choice()
    {
        Assert.True(RoomPlan.Complete("drive", "ng-kano-city", null, null, false));
        Assert.False(RoomPlan.Complete("job", DriveRegions.Shipped, "", null, true)); Assert.True(RoomPlan.Complete("job", DriveRegions.Shipped, "abc", null, false));
        Assert.False(RoomPlan.Complete("race", "ng-kano-raceway", null, "", false)); Assert.True(RoomPlan.Complete("race", "ng-kano-raceway", null, "street", false));
    }

    [Fact] public void A_place_this_game_does_not_know_is_said_and_not_replaced() { Assert.Null(RoomPlan.World("drive", "ng-moon")); Assert.Equal("ng-kano-city", RoomPlan.World("drive", "ng-kano-city").RouteId); }

    [Fact] public void Races_are_on_race_grounds_and_jobs_where_the_server_has_jobs()
    {
        Assert.All(RoomPlan.Places("race"), r => Assert.True(r.Race)); Assert.NotEmpty(RoomPlan.Places("race")); Assert.All(RoomPlan.Places("job"), r => Assert.True(r.Jobs)); Assert.NotEmpty(RoomPlan.Places("job"));
        Assert.DoesNotContain(RoomPlan.Places("drive"), r => r.Race); Assert.True(RoomPlan.Places("drive").Count() >= 2);
    }

    [Fact] public void A_room_race_starts_when_all_are_there_and_does_not_wait_for_ever()
    {
        Assert.False(RoomRaceRules.Start(2, 0, 500)); Assert.False(RoomRaceRules.Start(2, 1, 10)); Assert.True(RoomRaceRules.Start(2, 2, 0)); Assert.False(RoomRaceRules.Start(4, 2, 30)); Assert.True(RoomRaceRules.Start(4, 2, 61)); Assert.True(RoomRaceRules.Start(3, 1, 91));
    }

    [Fact] public void The_signal_is_the_same_moment_for_all_and_an_old_one_does_not_count()
    {
        Assert.Null(RoomRaceRules.Clock(100, 0, 90)); Assert.Equal(-7f, RoomRaceRules.Clock(100, 107, 95).Value); Assert.Equal(3f, RoomRaceRules.Clock(110, 107, 95).Value); Assert.Null(RoomRaceRules.Clock(110, 107, 108));
    }

    [Fact] public void Players_of_a_room_stand_on_the_grid_where_the_room_puts_them_on_every_device()
    {
        var lanes = new[] { -5.25f, -1.75f, 1.75f, 5.25f }; var track = RaceTracks.All[0];
        RaceSim Device(int me)
        {
            var mine = RaceSim.Make("me", "car_sport_01", 0, 0.34f, true); var sim = new RaceSim(track, lanes, new[] { mine }, 1); sim.Join(mine, me);
            for (int i = 0; i < 5; i++) if (i != me) { var r = RaceSim.Make("p" + i, "car_saloon_01", 1, 0.34f, false); r.Driver = RaceDriverKind.Online; sim.Join(r, i); } return sim;
        }
        var a = Device(0); var b = Device(3); Assert.Equal(5, a.Racers.Count); Assert.Equal(5, a.Racers.Select(r => (r.S, r.Lat)).Distinct().Count());
        for (int i = 0; i < 5; i++) { var x = a.Racers.Single(r => r.Slot == i); var y = b.Racers.Single(r => r.Slot == i); Assert.Equal(x.S, y.S); Assert.Equal(x.Lat, y.Lat); }
    }

    [Fact] public void Another_player_is_home_when_their_own_game_says_so()
    {
        var track = RaceTracks.All[0]; var me = RaceSim.Make("me", "car_sport_01", 0, 0.34f, true); var o = RaceSim.Make("o", "car_sport_01", 0, 0.34f, false); o.Driver = RaceDriverKind.Online; o.TimeIsTold = true; var sim = new RaceSim(track, new[] { -2f, 2f }, new[] { me }, 1); sim.Join(me, 0); sim.Join(o, 1);
        sim.SetClock(60f); sim.Place(o, track.FinishS + 3f, 50f, 2f); sim.Place(me, track.FinishS + 1f, 50f, -2f); sim.Step(0.02f); Assert.True(me.Finished); Assert.False(o.Finished); o.FinishTime = 58f; Assert.Equal(2, sim.PlaceOf(me)); Assert.Equal("o", sim.Result()[0].Name);
    }

    [Fact] public void Everybody_has_a_place_of_their_own_in_the_row()
    {
        var m = new[] { ("b", false), ("a", true), ("c", false) }; var got = m.Select(x => RoomPlan.Slot(m, x.Item1)).ToArray();
        Assert.Equal(new[] { 1, 0, 2 }, got); Assert.Equal(3, RoomPlan.Slot(m, "late")); Assert.Equal(0, RoomPlan.Slot(null, "a"));
        Assert.Equal(new[] { 2, 1, 0, 0 }, new[] { 0, 1, 2, 3 }.Select(p => RoomPlan.FromBack(3, p)).ToArray());      // the leader in front
    }
}
