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

    [Fact] public void Everybody_has_a_place_of_their_own_in_the_row()
    {
        var m = new[] { ("b", false), ("a", true), ("c", false) }; var got = m.Select(x => RoomPlan.Slot(m, x.Item1)).ToArray();
        Assert.Equal(new[] { 1, 0, 2 }, got); Assert.Equal(3, RoomPlan.Slot(m, "late")); Assert.Equal(0, RoomPlan.Slot(null, "a"));
    }
}
