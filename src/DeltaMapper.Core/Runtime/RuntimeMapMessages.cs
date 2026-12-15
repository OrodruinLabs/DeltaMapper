namespace DeltaMapper.Runtime;

/// <summary>The texts of the trim and AOT annotations on the code that compiles runtime maps.</summary>
internal static class RuntimeMapMessages
{
    /// <summary>The message of the attributes on code that reflects over types and builds expressions.</summary>
    internal const string Reflects = "Runtime maps are planned by reflection and compiled from expression trees.";

    /// <summary>The message of the requirement attributes on the public methods that declare a runtime map.</summary>
    internal const string CreateMap = "Runtime maps are planned by reflection and compiled from expression trees; "
        + "a source-generated map ([GenerateMap]) needs neither.";

    /// <summary>The message of the attribute on the methods that scan assemblies for profiles.</summary>
    internal const string ProfileScan = "Scanning an assembly for profiles reflects over its types, which trimming can remove.";

    /// <summary>The message of the attributes on Patch, which reflects over the destination's properties.</summary>
    internal const string Patch = "Patch reflects over the properties of the destination and of its values, and builds code to read them.";

    /// <summary>The justification of every suppression: what makes each call site safe for generated maps.</summary>
    internal const string ReachedOnlyForCreateMap = "reached only for CreateMap pairs; Profile.CreateMap carries the warning";
}
