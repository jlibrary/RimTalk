using RimTalk.Util;
using Xunit;

namespace RimTalk.Tests;

public class RelationalFrictionTests
{
    [Theory]
    // opinion, lowestMemoryScore, expectedFriction, expectedSevere
    [InlineData(0f, 0f, false, false)]
    [InlineData(-20f, 0f, true, false)]
    [InlineData(-40f, 0f, true, true)]
    [InlineData(0f, -15f, true, false)]
    [InlineData(0f, -30f, true, true)]
    [InlineData(-10f, -30f, true, true)]
    // High overall opinion outweighs a single bad memory (e.g. a parent and a crying toddler)
    [InlineData(20f, -30f, false, false)]
    [InlineData(80f, -60f, false, false)]
    // Mildly positive opinion: a bad memory makes the tone guarded, never hostile
    [InlineData(10f, -30f, true, false)]
    [InlineData(10f, -10f, false, false)]
    public void Evaluate_AppliesOpinionAndMemoryThresholds(float opinion, float memory, bool friction, bool severe)
    {
        Assert.Equal(friction, RelationalFriction.Evaluate(opinion, memory, out bool isSevere));
        Assert.Equal(severe, isSevere);
    }

    [Theory]
    [InlineData(20f, -30f, true)]
    [InlineData(80f, -60f, true)]
    [InlineData(80f, -20f, false)]
    [InlineData(10f, -30f, false)]
    public void IsAffectionateTension_RequiresWarmOpinionAndStrongMemory(float opinion, float memory, bool expected)
    {
        Assert.Equal(expected, RelationalFriction.IsAffectionateTension(opinion, memory));
    }
}
