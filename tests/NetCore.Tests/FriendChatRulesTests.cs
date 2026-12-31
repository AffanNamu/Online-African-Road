using System;
using System.Linq;
using ARO.NetCore;
using Xunit;

public class FriendChatRulesTests
{
    [Fact] public void OnlyNewLinesAreAddedAlsoWhenAnAnswerComesTwice()
    {
        var had = new long[] { 3, 5 };
        Assert.Equal("7,9", string.Join(",", FriendChatRules.Fresh(had, new long[] { 3, 5, 7, 9 }, x => x)));
        Assert.Empty(FriendChatRules.Fresh(had, new long[] { 5 }, x => x)); Assert.Empty(FriendChatRules.Fresh<long>(had, null, x => x));
        Assert.Equal(2, FriendChatRules.Fresh(null, new long[] { 1, 2, 2 }, x => x).Count);
    }

    [Fact] public void TheDayIsWrittenOnce()
    {
        var now = new DateTime(2027, 1, 2, 9, 0, 0);
        Assert.Equal("Today", FriendChatRules.DayLine(null, now, now)); Assert.Equal("", FriendChatRules.DayLine(now.AddHours(-1), now, now));
        Assert.Equal("Yesterday", FriendChatRules.DayLine(null, now.AddDays(-1), now)); Assert.Equal("30 Dec 2026", FriendChatRules.DayLine(null, now.AddDays(-3), now)); Assert.Equal("1 Mar", FriendChatRules.DayLine(null, new DateTime(2027, 3, 1), new DateTime(2027, 5, 1)));
    }

    [Theory] [InlineData(0, "")] [InlineData(-1, "")] [InlineData(3, "3")] [InlineData(10, "9+")]
    public void TheNumberOnTheButton(int n, string s) => Assert.Equal(s, FriendChatRules.Badge(n));

    [Fact] public void AServerWithoutMessagesIsRecognised()
    {
        Assert.True(FriendChatRules.ServerHasNone("Could not find the function public.list_friend_chats without parameters in the schema cache"));
        Assert.False(FriendChatRules.ServerHasNone("offline")); Assert.False(FriendChatRules.ServerHasNone(null));
    }

    [Fact] public void ItLooksLessOftenWhenNobodyWrites() { Assert.True(FriendChatRules.NextLook(5) < FriendChatRules.NextLook(60)); Assert.True(FriendChatRules.NextLook(60) < FriendChatRules.NextLook(600)); }

    [Fact] public void ALongerLineIsKeptWhole() => Assert.Equal(300, ChatText.Clean(new string('a', 400), FriendChatRules.MaxLength).Length);
}
