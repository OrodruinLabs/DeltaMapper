using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides which members a [SkipNullSourceMembers] pair leaves as they are.</summary>
    /// <remarks>The emitter picks the form: a guard, a seed instance, or a plain write for a required member.</remarks>
    internal static class NullSkipping
    {
        /// <summary>The source read whose null leaves the member as it is; null when the member takes a null.</summary>
        /// <remarks>A [NullSubstitute] member never skips, and a read that cannot be null needs no test.</remarks>
        public static string? SkipReadOf(
            AttributeConfig? config,
            (INamedTypeSymbol Src, INamedTypeSymbol Dst) pair,
            IPropertySymbol dstProp,
            SourceMatch match)
        {
            if (config is null
                || !config.SkipsNullSources(pair.Src, pair.Dst)
                || match.Substitute is not null
                || config.AllowsNull(pair.Src, pair.Dst, dstProp.Name))
                return null;

            var read = new ChainRead(match.Path);
            return read.CanEndInNull ? read.Conditional : null;
        }
    }
}
