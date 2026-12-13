using System.Linq.Expressions;
using DeltaMapper.IntegrationTests.Relational;

namespace DeltaMapper.IntegrationTests.Parity;

// The same eight members on each of the four destination shapes the member plan builds.
// Each parity case binds one member and ignores the rest, so a failure names one shape and one binding.

public record PCustomer(string Name);
public record PItem(string Sku);

/// <summary>Settable class: built with its parameterless constructor, members assigned.</summary>
public class PSettable
{
    public int Id { get; set; }
    public string? CustomerName { get; set; }
    public int CustomerAge { get; set; }
    public PCustomer? Customer { get; set; }
    public List<PItem>? Items { get; set; }
    public EB Kind { get; set; }
    public string? Name { get; set; }
    public string? Note { get; set; }
}

/// <summary>Init-only record: parameterless constructor, init accessors.</summary>
public record PInit
{
    public int Id { get; init; }
    public string? CustomerName { get; init; }
    public int CustomerAge { get; init; }
    public PCustomer? Customer { get; init; }
    public List<PItem>? Items { get; init; }
    public EB Kind { get; init; }
    public string? Name { get; init; }
    public string? Note { get; init; }
}

/// <summary>Positional record: every member is a constructor parameter.</summary>
public record PPositional(
    int Id, string? CustomerName, int CustomerAge, PCustomer? Customer, List<PItem>? Items, EB Kind, string? Name, string? Note);

/// <summary>Constructor-only class: get-only properties, no parameterless constructor.</summary>
public class PCtorOnly(
    int id, string? customerName, int customerAge, PCustomer? customer, List<PItem>? items, EB kind, string? name, string? note)
{
    public int Id { get; } = id;
    public string? CustomerName { get; } = customerName;
    public int CustomerAge { get; } = customerAge;
    public PCustomer? Customer { get; } = customer;
    public List<PItem>? Items { get; } = items;
    public EB Kind { get; } = kind;
    public string? Name { get; } = name;
    public string? Note { get; } = note;
}

public static class Parity
{
    public static readonly string[] Shapes = ["Settable", "Init", "Positional", "CtorOnly"];

    /// <summary>Binding under test → the one destination member it fills.</summary>
    public static readonly IReadOnlyDictionary<string, string> Bindings = new Dictionary<string, string>
    {
        ["Direct"] = "Id",
        ["Flattened"] = "CustomerName",
        ["NestedMap"] = "Customer",
        ["Collection"] = "Items",
        ["EnumByName"] = "Kind",
        ["IncludedMember"] = "Name",
        ["NullSubstitute"] = "Note",
    };

    public static readonly string[] AllMembers =
        ["Id", "CustomerName", "CustomerAge", "Customer", "Items", "Kind", "Name", "Note"];

    public static Type ShapeType(string shape) => shape switch
    {
        "Settable" => typeof(PSettable),
        "Init" => typeof(PInit),
        "Positional" => typeof(PPositional),
        "CtorOnly" => typeof(PCtorOnly),
        _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
    };

    /// <summary><c>d =&gt; (object?)d.{name}</c>, for ForMember on a shape chosen at run time.</summary>
    public static Expression<Func<TDst, object?>> Member<TDst>(string name)
    {
        var d = Expression.Parameter(typeof(TDst), "d");
        return Expression.Lambda<Func<TDst, object?>>(Expression.Convert(Expression.Property(d, name), typeof(object)), d);
    }
}

/// <summary>Maps <see cref="ROrder"/> to one shape, binding only <paramref name="keep"/>.</summary>
public sealed class ParityProfile<TDst> : Profile
{
    public ParityProfile(string keep, bool includeCustomer = false, bool substituteNote = false)
    {
        CreateMap<RCustomer, PCustomer>();
        CreateMap<RItem, PItem>();

        var map = CreateMap<ROrder, TDst>();
        foreach (var name in Parity.AllMembers.Where(n => n != keep))
            map.ForMember(Parity.Member<TDst>(name), o => o.Ignore());
        if (includeCustomer)
            map.IncludeMembers(o => o.Customer);
        if (substituteNote)
            map.ForMember(Parity.Member<TDst>("Note"), o => o.NullSubstitute("none"));
    }
}
