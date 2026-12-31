using System.Linq;
using ARO.NetCore;
using Xunit;

public class RoadTalkTests
{
    const string A = "11111111-1111-1111-1111-111111111111", B = "22222222-2222-2222-2222-222222222222";

    [Fact] public void EveryWordHasItsOwnNumberAndFitsOverACar()
    {
        Assert.Equal(RoadTalk.Words.Length, RoadTalk.Words.Select(w => w.Id).Distinct().Count()); foreach (var w in RoadTalk.Words) { Assert.InRange(w.Text.Length, 3, 16); Assert.Equal(w, RoadTalk.Find(w.Id)); Assert.True(w.Icon.StartsWith("ic_")); } Assert.Null(RoadTalk.Find(0)); Assert.Null(RoadTalk.Find(200));
    }

    [Fact] public void ThePlayersOfEveryCityAreCounted()
    {
        string K(string r, string room = null) => StreetRules.Key(r, room); var l = new[] { (K("ng-kano-city"), 8), (K("ng-kano-city"), 2), (K("ng-jos-city"), 1), (K("ng-jos-city", "abc"), 5), ("p1:ng-jos-city", 4), ("Ada's race", 3), (null, 2), (K("ng-yola-city"), 0), ($"p{StreetRules.Protocol}:", 3) };
        var d = StreetRules.Where(l); Assert.Equal(2, d.Count); Assert.Equal(10, d["ng-kano-city"]); Assert.Equal(1, d["ng-jos-city"]); var t = StreetRules.Where(l, "abc"); Assert.Equal(1, t.Count); Assert.Equal(5, t["ng-jos-city"]); Assert.Equal(0, StreetRules.Where(null).Count);
    }

    [Fact] public void NobodyFloodsTheRoad()
    {
        var g = new TalkGate(); Assert.True(g.Try(10)); Assert.False(g.Try(11)); Assert.True(g.Try(11.6)); double t = 13.2; int n = 2; for (int i = 0; i < 50; i++, t += 0.3) if (g.Try(t)) n++; Assert.Equal(6, n); Assert.True(g.Try(41));
    }

    [Fact] public void AMeetingPlaceIsARealPlaceAndEnds()
    {
        Assert.False(MeetPlace.Sane(float.NaN, 0)); Assert.False(MeetPlace.Sane(1e9f, 0)); Assert.True(MeetPlace.Sane(-1400f, 1700f)); var m = new MeetPlace { X = 100, Z = 100, Since = 50 }; Assert.True(m.On); Assert.True(m.At(120, 110)); Assert.False(m.At(140, 100));
        Assert.False(m.Over(60)); Assert.True(m.Over(50 + MeetPlace.LastsS + 1)); Assert.True(default(MeetPlace).Over(1)); Assert.Equal("2 of 3 are there", MeetPlace.Count(2, 3)); Assert.Equal("Both of you are there", MeetPlace.Count(2, 2)); Assert.Equal("Everybody is there", MeetPlace.Count(3, 3)); Assert.Equal("Nobody is there yet", MeetPlace.Count(0, 2));
    }

    [Fact] public void TwoBecomeFriendsOnlyWhenBothSayYes()
    {
        var a = new FriendAsk(); var b = new FriendAsk(); Assert.True(a.Ask(10)); Assert.False(a.Ask(11)); Assert.True(b.AskedBy(A, 10.2)); Assert.Equal(FriendAsk.State.AskedMe, b.Look(12)); Assert.True(b.Answer(true, 12)); Assert.Equal(A, b.TheirId); Assert.True(a.Answered(true, B, 12.2)); Assert.Equal(B, a.TheirId); Assert.Equal(FriendAsk.State.Yes, a.Now);
        a.Done(true); Assert.Equal(FriendAsk.State.Friends, a.Look(9999)); Assert.False(a.Ask(9999)); Assert.False(a.AskedBy(B, 9999));
    }

    [Fact] public void ANoIsANoAndSilenceIsForgotten()
    {
        var a = new FriendAsk(); var b = new FriendAsk(); a.Ask(10); b.AskedBy(A, 10); Assert.True(b.Answer(false, 12)); Assert.False(b.AskedBy(A, 20)); Assert.True(a.Answered(false, null, 12)); Assert.False(a.Ask(30)); Assert.Null(a.TheirId); Assert.True(a.Ask(110));
        Assert.Equal(FriendAsk.State.None, a.Look(110 + FriendAsk.AnswerS + 1)); Assert.False(a.Answered(true, B, 200));      // too late, or never asked
        var c = new FriendAsk(); Assert.False(c.Answered(true, B, 5)); Assert.False(c.AskedBy("not a number", 5)); Assert.False(c.Answer(true, 5));
    }

    [Fact] public void TwoWhoAskAtTheSameTimeHaveBothSaidYes() { var a = new FriendAsk(); a.Ask(10); Assert.True(a.AskedBy(B, 10.3)); Assert.Equal(FriendAsk.State.Yes, a.Now); Assert.Equal(B, a.TheirId); Assert.True(a.Answered(true, B, 11)); Assert.False(a.Answered(true, A, 11)); Assert.Equal(B, a.TheirId); }
}
