namespace DeltaMapper.Configuration;

/// <summary>A rule: adds one line to <paramref name="errors"/> for each place its subject is wrong.</summary>
internal delegate void StrictRule(StrictInput input, MapperConfiguration config, List<string> errors);
