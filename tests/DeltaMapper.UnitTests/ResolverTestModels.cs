using DeltaMapper.Middleware;
using DeltaMapper.Runtime;

namespace DeltaMapper.UnitTests;

internal sealed class Widget
{
    public string Name { get; set; } = "";
}

internal sealed class WidgetDto
{
    public string Name { get; set; } = "";
    public string Tag { get; set; } = "";
}

internal sealed class Shelf
{
    public Widget? Main { get; set; }
    public List<Widget> Spares { get; set; } = [];
}

internal sealed class ShelfDto
{
    public WidgetDto? Main { get; set; }
    public List<WidgetDto> Spares { get; set; } = [];
}

internal sealed class Cabinet
{
    public Widget? Only { get; set; }
}

internal sealed class CabinetDto
{
    public WidgetDto? Only { get; set; }
}

internal sealed class Crate
{
    public string Name { get; set; } = "";
    public Widget? Featured { get; set; }
    public List<Widget> Items { get; set; } = [];
}

internal sealed class CrateDto
{
    public WidgetDto? Featured { get; set; }
    public List<WidgetDto> Items { get; set; } = [];
}

/// <summary>A service a resolver reads, so a test can tell which instance the resolver was given.</summary>
internal interface ITagger
{
    string Tag(string name);
}

internal sealed class PrefixTagger(string prefix) : ITagger
{
    public string Tag(string name) => $"{prefix}:{name}";
}

/// <summary>A tagger that stamps each tag with the identity of its own instance, as a scoped service does.</summary>
internal sealed class StampedTagger : ITagger
{
    public Guid Stamp { get; } = Guid.NewGuid();

    public string Tag(string name) => $"{Stamp}:{name}";
}

internal sealed class TagResolver(ITagger tagger) : IMemberResolver<Widget, string>
{
    public string Resolve(Widget source) => tagger.Tag(source.Name);
}

/// <summary>Computes a whole widget, which the map then maps on to a WidgetDto.</summary>
internal sealed class FeaturedWidgetResolver(ITagger tagger) : IMemberResolver<Crate, Widget>
{
    public Widget Resolve(Crate source) => new() { Name = tagger.Tag(source.Name) };
}

/// <summary>Computes a list of widgets, which the map then maps on to a list of WidgetDto.</summary>
internal sealed class ItemWidgetsResolver(ITagger tagger) : IMemberResolver<Crate, List<Widget>>
{
    public List<Widget> Resolve(Crate source) => [new() { Name = tagger.Tag(source.Name) }];
}

/// <summary>A middleware that only passes the call on, so a mapper takes its middleware routes.</summary>
internal sealed class PassThroughMiddleware : IMappingMiddleware
{
    public object Map(object source, Type destType, MapperContext ctx, Func<object> next) => next();
}

/// <summary>Counts how many services a mapper builds, to pin how often it asks the container.</summary>
internal sealed class ServiceCounter
{
    public int Built { get; set; }
}

internal sealed class CountedTagResolver : IMemberResolver<Widget, string>
{
    public CountedTagResolver(ServiceCounter counter) => counter.Built++;

    public string Resolve(Widget source) => source.Name;
}

internal sealed class WidgetProfile<TResolver> : Profile
    where TResolver : class, IMemberResolver<Widget, string>
{
    public WidgetProfile()
    {
        CreateMap<Widget, WidgetDto>().ForMember(d => d.Tag, o => o.MapFrom<TResolver, string>());
        CreateMap<Shelf, ShelfDto>();
    }
}

/// <summary>A provider that is not a dependency injection container: it hands out the instances it holds.</summary>
internal sealed class FixedServiceProvider(params object[] services) : IServiceProvider
{
    public object? GetService(Type serviceType) => services.FirstOrDefault(serviceType.IsInstanceOfType);
}

internal sealed class Ticket
{
    public int Number { get; set; }
}

internal sealed class TicketDto
{
    public string Number { get; set; } = "";
}

/// <summary>A type converter that reads a service, so a test can tell which instance it was given.</summary>
internal sealed class NumberFormatter(ITagger tagger) : ITypeConverter<int, string>
{
    public string Convert(int source) => tagger.Tag(source.ToString());
}
