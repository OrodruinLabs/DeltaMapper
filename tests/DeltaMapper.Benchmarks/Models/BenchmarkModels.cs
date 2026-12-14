namespace DeltaMapper.Benchmarks.Models;

// ── Flat models ──────────────────────────────────────────────────────────────

public class FlatSource
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public int Age { get; set; }
    public bool IsActive { get; set; }
}

public class FlatDest
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public int Age { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>Source-generator profiles for benchmark paths.</summary>
[GenerateMap(typeof(FlatSource), typeof(FlatDest))]
public partial class FlatGenProfile { }

// The generator links nested and element pairs only within one class, so split pairs skip Address / Items.
[GenerateMap(typeof(AddressSource), typeof(AddressDest))]
[GenerateMap(typeof(NestedSource), typeof(NestedDest))]
public partial class NestedGenProfile { }

[GenerateMap(typeof(ItemSource), typeof(ItemDest))]
[GenerateMap(typeof(CollectionSource), typeof(CollectionDest))]
public partial class CollectionGenProfile { }

[GenerateMap(typeof(TreeSource), typeof(TreeDest))]
public partial class RecursiveGenProfile { }

// ── Nested models ────────────────────────────────────────────────────────────

public class AddressSource
{
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
    public string Zip { get; set; } = "";
}

public class AddressDest
{
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
    public string Zip { get; set; } = "";
}

public class NestedSource
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public AddressSource Address { get; set; } = new();
}

public class NestedDest
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public AddressDest Address { get; set; } = new();
}

// ── Collection models ────────────────────────────────────────────────────────

public class ItemSource
{
    public int Id { get; set; }
    public string Label { get; set; } = "";
}

public class ItemDest
{
    public int Id { get; set; }
    public string Label { get; set; } = "";
}

public class CollectionSource
{
    public int Id { get; set; }
    public List<ItemSource> Items { get; set; } = [];
}

public class CollectionDest
{
    public int Id { get; set; }
    public List<ItemDest> Items { get; set; } = [];
}

// ── Recursive models ─────────────────────────────────────────────────────────

public class TreeSource
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<TreeSource> Children { get; set; } = [];
}

public class TreeDest
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<TreeDest> Children { get; set; } = [];
}

// ── Constructor models ───────────────────────────────────────────────────────

public class CtorSource
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public int Age { get; set; }
}

public record CtorDest(int Id, string Name, string Email, int Age);

// ── Interface member models ──────────────────────────────────────────────────

public interface IShape
{
    string Label { get; }
}

public class RoundShape : IShape
{
    public string Label { get; set; } = "";
}

public class InterfaceMemberSource
{
    public int Id { get; set; }
    public IShape Shape { get; set; } = null!;
}

public class ShapeDest
{
    public string Label { get; set; } = "";
}

public class InterfaceMemberDest
{
    public int Id { get; set; }
    public ShapeDest Shape { get; set; } = null!;
}

// Source-gen host: the configuration needs one runtime map, so it holds this pair; generated code serves the rest.
public class SourceGenHostSource { public int Id { get; set; } }
public class SourceGenHostDest { public int Id { get; set; } }

public class SourceGenHostProfile : DeltaMapper.Profile
{
    public SourceGenHostProfile() => CreateMap<SourceGenHostSource, SourceGenHostDest>();
}
