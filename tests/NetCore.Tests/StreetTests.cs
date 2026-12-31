using System.Linq;
using ARO.NetCore;
using Xunit;

public class StreetTests
{
    [Fact] public void Same_world_same_street_and_test_pages_stay_apart()
    {
        Assert.Equal(StreetRules.Key("ng-kano-city"), StreetRules.Key("ng-kano-city")); Assert.NotEqual(StreetRules.Key("ng-kano-city"), StreetRules.Key("ng-lagos-ibadan"));
        Assert.NotEqual(StreetRules.Key("ng-kano-city"), StreetRules.Key("ng-kano-city", "a1")); Assert.Contains(StreetRules.Protocol.ToString(), StreetRules.Key("ng-kano-city"));
        Assert.Null(StreetRules.Key(null)); Assert.Null(StreetRules.Key("x\" OR 1")); Assert.True(DriveRegions.All.All(r => StreetRules.Key(r.RouteId) != null));
    }

    [Theory]
    [InlineData(true, true, true, false, true)] [InlineData(false, true, true, false, false)] [InlineData(true, false, true, false, false)]
    [InlineData(true, true, false, false, false)] [InlineData(true, true, true, true, false)]
    public void Who_looks_for_a_street(bool on, bool vehicle, bool signedIn, bool convoy, bool wanted) => Assert.Equal(wanted, StreetRules.Wanted(on, vehicle, signedIn, convoy));

    [Fact] public void Load_grows_with_the_square_for_the_host_only()
    {
        var (up8, down8) = StreetRules.Load(8); var (up16, down16) = StreetRules.Load(16);
        Assert.Equal(49 * 15 * 60f, up8); Assert.Equal(7 * 15 * 60f, down8); Assert.True(up16 > 4 * up8); Assert.True(down16 < 2.2f * down8); Assert.Equal((0f, 0f), StreetRules.Load(1));
        Assert.True(up8 * 8 < 400_000, "eight players must fit an ordinary phone's upload (0.4 Mbit/s)");
    }

    [Fact] public void Retry_waits_longer_each_time_and_forgets_after_success()
    {
        var r = new StreetRetry(); Assert.True(r.Due(0)); r.Failed(100); Assert.False(r.Due(104)); Assert.True(r.Due(105)); r.Failed(105); Assert.False(r.Due(114)); Assert.True(r.Due(115));
        for (int i = 0; i < 20; i++) r.Failed(1000); Assert.True(r.Due(1120)); r.Joined(); Assert.True(r.Due(0)); r.Ended(50); Assert.False(r.Due(51)); Assert.True(r.Due(52));
    }

    [Fact] public void A_new_line_gets_time_and_a_silent_one_does_not()
    {
        var l = new StreetLine(); Assert.False(l.Dead(false, 10)); Assert.False(l.Dead(false, 39)); Assert.True(l.Dead(false, 41));
        l.Reset(); Assert.False(l.Dead(false, 100)); Assert.False(l.Dead(true, 120)); Assert.False(l.Dead(false, 121)); Assert.False(l.Dead(false, 128)); Assert.True(l.Dead(false, 130)); Assert.False(l.Dead(true, 131));
    }

    [Fact] public void Remote_wheels_roll_as_far_as_the_car_moved()
    {
        var w = new RemoteWheels(); w.Step((float)System.Math.PI * 0.35f, 0.35f, 0f, 30f, 0.02f); Assert.Equal(180f, w.RollDeg, 2);
        float at = w.RollDeg; w.Step(5000f, 0.35f, 0f, 30f, 0.02f); Assert.Equal(at, w.RollDeg); w.Step(float.NaN, 0.35f, float.NaN, 30f, 0.02f); Assert.Equal(at, w.RollDeg);
        for (int i = 0; i < 200; i++) w.Step(0f, 0.35f, 3f, 30f, 0.02f); Assert.Equal(30f, w.SteerDeg, 1); w = new RemoteWheels(); w.Step(-0.1f, 0.35f, 0f, 30f, 0.02f); Assert.True(w.RollDeg < 0f);
    }

    // ---- the driver's clothes
    static (byte[] col, byte[] par, bool[] arm) Person()
    {   // sleeves (blue, two shades), chest (blue), trousers (dark), skin, hair, glasses
        byte[] C(int r, int g, int b) => new[] { (byte)r, (byte)g, (byte)b, (byte)200 }; byte[] P(int smooth, int kind) => new[] { (byte)0, (byte)smooth, (byte)0, (byte)kind };
        var col = new[] { C(61, 107, 158), C(61, 107, 158), C(48, 84, 124), C(61, 107, 158), C(36, 38, 51), C(110, 70, 48), C(20, 16, 14), C(8, 8, 9) }.SelectMany(x => x).ToArray();
        var par = new[] { P(26, 128), P(26, 128), P(26, 128), P(26, 128), P(26, 128), P(102, 0), P(20, 0), P(230, 0) }.SelectMany(x => x).ToArray();
        return (col, par, new[] { true, true, true, false, false, false, false, false });
    }

    // ---- a convoy outlives its leader's game
    const string Cv = "4b1f0c22-9d1e-4b7a-8f00-aa55cc77ee99";
    [Fact] public void A_convoys_own_street_is_its_own_and_is_not_counted_among_the_open_ones()
    {
        var k = StreetRules.ConvoyKey("ng-kano-city", Cv); Assert.Equal(StreetRules.Key("ng-kano-city") + ":c-4b1f0c229d1e4b7a8f00aa55cc77ee99", k); Assert.NotEqual(k, StreetRules.ConvoyKey("ng-kano-city", "5" + Cv.Substring(1)));
        Assert.Null(StreetRules.ConvoyKey("ng-kano-city", null)); Assert.Null(StreetRules.ConvoyKey("ng-kano-city", "abc")); Assert.Null(StreetRules.ConvoyKey(null, Cv));
        Assert.Empty(StreetRules.Where(new[] { (k, 4) }));
    }

    [Fact] public void When_the_leaders_game_goes_the_convoy_drives_on()
    {
        var l = new ConvoyLine(); Assert.False(l.Step(Cv, true, true, false, 0)); Assert.False(l.Step(Cv, true, false, false, 10)); Assert.False(l.On);      // trying to come back is not gone
        Assert.False(l.Step(Cv, true, false, true, 20)); Assert.False(l.Step(Cv, true, false, true, 22)); Assert.True(l.Step(Cv, true, false, true, 23.1)); Assert.True(l.On); Assert.False(l.Step(Cv, true, false, true, 24)); Assert.True(l.On);
    }

    [Fact] public void Who_has_not_joined_the_drive_yet_is_not_lost() { var l = new ConvoyLine(); for (int t = 0; t < 60; t++) Assert.False(l.Step(Cv, true, false, true, t)); Assert.False(l.On); }
    [Fact] public void Back_in_the_lobby_or_out_of_the_convoy_it_ends()
    {
        var l = new ConvoyLine(); l.Begin(Cv); Assert.False(l.Step(Cv, true, false, true, 0)); Assert.True(l.On); l.Step(Cv, false, false, true, 1); Assert.False(l.On);
        l.Begin(Cv); l.Step(null, false, false, true, 2); Assert.False(l.On); l.Begin(Cv); l.Step("another", true, false, true, 3); Assert.False(l.On);
    }
    [Fact] public void One_look_back_and_then_it_begins_again() { var l = new ConvoyLine(); l.Begin(Cv); l.LookBack(); Assert.False(l.On); Assert.False(l.Step(Cv, true, false, true, 5)); Assert.True(l.Step(Cv, true, false, true, 9)); }

    [Fact] public void Look_zero_changes_nothing()
    { var (c, p, a) = Person(); var before = (byte[])c.Clone(); Assert.Equal(0, DriverLook.Dress(c, p, a, 0)); Assert.Equal(before, c); Assert.Equal(0, DriverLook.For(null)); Assert.Equal(0, DriverLook.For("")); }

    [Fact] public void The_top_changes_and_the_rest_of_the_person_does_not()
    {
        var (c, p, a) = Person(); var before = (byte[])c.Clone(); Assert.Equal(4, DriverLook.Dress(c, p, a, 2));
        Assert.NotEqual(before.Take(3), c.Take(3)); Assert.Equal(c.Take(3), c.Skip(12).Take(3)); Assert.True(c[8] < c[0] || c[9] < c[1], "the fold stays darker than the cloth beside it");
        Assert.Equal(before.Skip(16).Take(4), c.Skip(16).Take(4)); Assert.Equal(before.Skip(24), c.Skip(24)); Assert.Equal(200, c[3]);      // trousers, hair, glasses, and the baked shadow
    }

    [Fact] public void Skin_tones_differ_and_stay_in_range()
    {
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int look = 1; look <= DriverLook.TopCount * DriverLook.SkinCount; look++) { var (c, p, a) = Person(); DriverLook.Dress(c, p, a, (byte)look); seen.Add(c[20] << 16 | c[21] << 8 | c[22]); Assert.InRange((int)c[20], 60, 200); }
        Assert.Equal(DriverLook.SkinCount, seen.Count);
    }

    [Fact] public void Every_player_keeps_a_look_and_players_differ()
    {
        Assert.Equal(DriverLook.For("2f1c"), DriverLook.For("2f1c")); var looks = Enumerable.Range(0, 200).Select(i => DriverLook.For("player-" + i)).ToArray();
        Assert.DoesNotContain((byte)0, looks); Assert.True(looks.Distinct().Count() > 30); Assert.All(looks, l => Assert.InRange(DriverLook.TopOf(l), 1, DriverLook.TopCount));
    }

    [Fact] public void A_bad_mesh_is_refused() => Assert.Throws<System.ArgumentException>(() => DriverLook.Dress(new byte[8], new byte[4], new bool[2], 1));
}
