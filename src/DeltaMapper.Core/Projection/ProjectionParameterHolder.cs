namespace DeltaMapper.Projection;

/// <summary>Carries one parameter value for one call; a query provider sends a member read as a parameter.</summary>
internal sealed class ProjectionParameterHolder<T>(T? value)
{
    public T? Value { get; } = value;
}
