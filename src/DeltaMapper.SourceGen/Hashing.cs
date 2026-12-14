namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that combines hash codes.</summary>
    internal static class Hashing
    {
        private const int Multiplier = 31;

        /// <summary>The hash code of a sequence's next element folded into the hash code so far.</summary>
        public static int Combine(int hash, int next) => unchecked(hash * Multiplier + next);
    }
}
