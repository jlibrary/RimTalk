namespace RimTalk.Util;

/// <summary>
/// Pure friction thresholds, kept free of game types so they can be unit tested.
/// </summary>
internal static class RelationalFriction
{
    // At or above this opinion, the overall relationship outweighs individual bad memories.
    internal const float MemoryIgnoredOpinion = 20f;
    private const float StrongMemoryScore = -30f;

    internal static bool Evaluate(float opinion, float lowestMemoryScore, out bool isSevere)
    {
        isSevere = opinion <= -40f;
        if (isSevere) return true;

        bool opinionFriction = opinion <= -20f;
        if (opinion >= MemoryIgnoredOpinion) return opinionFriction;

        // A bad memory alone can't make a positive relationship hostile, only guarded.
        if (lowestMemoryScore <= StrongMemoryScore && opinion <= 0f)
        {
            isSevere = true;
            return true;
        }

        return opinionFriction || lowestMemoryScore <= -15f;
    }

    // A strong recent bad memory within a warm relationship: temporary tension, never friction.
    internal static bool IsAffectionateTension(float opinion, float lowestMemoryScore)
    {
        return opinion >= MemoryIgnoredOpinion && lowestMemoryScore <= StrongMemoryScore;
    }
}
