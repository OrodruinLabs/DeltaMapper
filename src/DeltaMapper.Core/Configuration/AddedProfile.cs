namespace DeltaMapper.Configuration;

/// <summary>A profile and the AddDeltaMapper call that added it, counted from zero.</summary>
internal readonly record struct AddedProfile(Profile Profile, int Call);
