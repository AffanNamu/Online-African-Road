using System;
using ARO.NetCore;
using Xunit;

/// <summary>The running water of the roundabouts (owner, 27 December 2026): every drop leaves the stone, falls back into the pool and never onto the road.</summary>
public class FountainJetsTests
{
    [Theory, InlineData(false), InlineData(true)]
    public void EveryDropFallsIntoThePool(bool calabash)
    {
        float sum = 0f; const int N = 3000;
        for (uint n = 0; n < N; n++)
        {
            FountainJets.Drop(calabash, n, out var from, out var v, out float life); sum += life;
            Assert.InRange(life, 0.15f, 2.2f); Assert.InRange(from.Y, 1f, 8.5f);
            float x = from.X + v.X * life, z = from.Z + v.Z * life, r = (float)Math.Sqrt(x * x + z * z); Assert.True(r < (calabash ? FountainJets.CalabashRadius : FountainJets.PoolRadius), $"drop {n} lands {r:0.0} m out");
            float y = from.Y + v.Y * life - 0.5f * FountainJets.Gravity * life * life; Assert.True(y >= FountainJets.CalabashPool - 0.02f && y < from.Y + 0.01f, $"drop {n} ends at {y:0.00} m");
        }
        Assert.InRange(sum / N, 0.5f, 1.4f);
    }

    [Fact]
    public void TheSameDropIsAlwaysTheSame()
    {
        FountainJets.Drop(false, 17, out var a, out var u, out float s); FountainJets.Drop(false, 17, out var b, out var w, out float t);
        Assert.Equal(a.X, b.X); Assert.Equal(u.Y, w.Y); Assert.Equal(s, t);
    }
}
