namespace DeltaMapper.TestFixtures;

/// <summary>A profile whose constructor throws <see cref="FileNotFoundException"/> on a thread that asks.</summary>
public sealed class MissingFileProfile : Profile
{
    [ThreadStatic] public static bool Throws;

    public MissingFileProfile()
    {
        if (Throws)
            throw new FileNotFoundException("the profile's own file is missing");
    }
}
