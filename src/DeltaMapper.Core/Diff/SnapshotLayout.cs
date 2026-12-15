using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using DeltaMapper.Planning;
using static DeltaMapper.Runtime.BoxedCasts;
using static DeltaMapper.Runtime.FittingValues;

namespace DeltaMapper.Diff;

/// <summary>The properties of one type in snapshot order, each read by a getter compiled once.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal sealed class SnapshotLayout
{
    private static readonly ConditionalWeakTable<Type, SnapshotLayout> ByType = new();

    private readonly Dictionary<string, int> _positionByName;
    private readonly string[] _names;
    private readonly Reader[] _readers;
    private readonly DeclaredSimplicity[] _simplicityByPosition;

    private SnapshotLayout(
        string[] names,
        Dictionary<string, int> positionByName,
        Reader[] readers,
        DeclaredSimplicity[] simplicityByPosition)
    {
        _names = names;
        _positionByName = positionByName;
        _readers = readers;
        _simplicityByPosition = simplicityByPosition;
    }

    /// <summary>The layout of <paramref name="type"/>, built once; the table holds a collectible type weakly.</summary>
    internal static SnapshotLayout For(Type type) => ByType.GetValue(type, Build);

    /// <summary>Reads every property of the target in reflection order; the last of a name wins.</summary>
    internal Snapshot Read(object target)
    {
        var values = new object?[_names.Length];
        foreach (var reader in _readers)
            values[reader.Position] = reader.Get(target);

        return new Snapshot(this, values);
    }

    /// <summary>Gets the name of the property at the position of a snapshot.</summary>
    internal string NameAt(int position) => _names[position];

    /// <summary>Tells whether the declared type of the property at the position settles its comparison.</summary>
    internal DeclaredSimplicity SimplicityAt(int position) => _simplicityByPosition[position];

    /// <summary>Finds the position of the named property in a snapshot of this layout.</summary>
    internal bool TryPositionOf(string name, out int position) => _positionByName.TryGetValue(name, out position);

    /// <summary>Lays out each name at the position of its first property, with a reader for every property.</summary>
    private static SnapshotLayout Build(Type type)
    {
        var names = new List<string>();
        var positionByName = new Dictionary<string, int>(StringComparer.Ordinal);
        var readers = new List<Reader>();
        var simplicityByPosition = new List<DeclaredSimplicity>();

        foreach (var property in TypeInspection.CachedMatchableProperties(type))
        {
            if (!positionByName.TryGetValue(property.Name, out var position))
            {
                position = names.Count;
                positionByName[property.Name] = position;
                names.Add(property.Name);
                simplicityByPosition.Add(DeclaredSimplicity.Undecided);
            }

            readers.Add(new Reader(position, CompileGetter(type, property)));
            simplicityByPosition[position] = SimplicityOf(property.PropertyType);
        }

        return new SnapshotLayout(names.ToArray(), positionByName, readers.ToArray(), simplicityByPosition.ToArray());
    }

    /// <summary>A sealed type has no subtype, so the declared type answers for every value it holds.</summary>
    private static DeclaredSimplicity SimplicityOf(Type declared)
    {
        if (CannotBeBoxed(declared) || !declared.IsSealed)
            return DeclaredSimplicity.Undecided;

        return DiffEngine.IsSimpleType(declared) ? DeclaredSimplicity.Simple : DeclaredSimplicity.Complex;
    }

    /// <summary>A getter that throws <see cref="TargetInvocationException"/> as reflection does.</summary>
    private static Func<object, object?> CompileGetter(Type type, PropertyInfo property)
    {
        if (CannotBeBoxed(property.PropertyType))
            return property.GetValue;

        var target = Expression.Parameter(typeof(object), "target");
        var typedTarget = CastDestination(target, type);
        var read = Expression.Convert(Expression.Property(typedTarget, property), typeof(object));
        return Expression.Lambda<Func<object, object?>>(WrappingExceptions(read), target).Compile();
    }

    /// <summary>True for a type an expression cannot box, so reflection reads it.</summary>
    private static bool CannotBeBoxed(Type type) => type.IsByRef || type.IsByRefLike || type.IsPointer;

    /// <summary>A property's getter and the position its value takes in a snapshot.</summary>
    private readonly record struct Reader(int Position, Func<object, object?> Get);
}
