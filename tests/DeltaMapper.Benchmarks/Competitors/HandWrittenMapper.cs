namespace DeltaMapper.Benchmarks.Competitors;

using Models;

/// <summary>Baseline: direct assignment; lists copied by the presized loop a careful hand-writer uses.</summary>
public static class HandWrittenMapper
{
    public static FlatDest MapFlat(FlatSource source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        Email = source.Email,
        Age = source.Age,
        IsActive = source.IsActive,
    };

    public static NestedDest MapNested(NestedSource source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        Address = MapAddress(source.Address),
    };

    public static AddressDest MapAddress(AddressSource source) => new()
    {
        Street = source.Street,
        City = source.City,
        Zip = source.Zip,
    };

    public static CollectionDest MapCollection(CollectionSource source)
    {
        var items = new List<ItemDest>(source.Items.Count);
        foreach (var item in source.Items)
        {
            items.Add(MapItem(item));
        }

        return new CollectionDest { Id = source.Id, Items = items };
    }

    public static ItemDest MapItem(ItemSource source) => new()
    {
        Id = source.Id,
        Label = source.Label,
    };

    public static TreeDest MapTree(TreeSource source)
    {
        var children = new List<TreeDest>(source.Children.Count);
        foreach (var child in source.Children)
        {
            children.Add(MapTree(child));
        }

        return new TreeDest { Id = source.Id, Name = source.Name, Children = children };
    }

    public static CtorDest MapCtor(CtorSource source) =>
        new(source.Id, source.Name, source.Email, source.Age);
}
