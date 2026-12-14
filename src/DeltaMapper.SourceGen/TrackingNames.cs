namespace DeltaMapper.SourceGen
{
    /// <summary>The names the pipeline's cached steps are tracked under, so tests can read why each re-ran.</summary>
    internal static class TrackingNames
    {
        /// <summary>The per-profile step whose output holds the profile's sources and diagnostics.</summary>
        public const string ProfileOutput = "ProfileOutput";

        /// <summary>The step that holds each profile's diagnostics for the diagnostics output.</summary>
        public const string Diagnostics = "Diagnostics";

        /// <summary>The step that collects every profile's sources for the source output.</summary>
        public const string GeneratedSources = "GeneratedSources";
    }
}
