namespace DeltaMapper.UnitTests.TestModels;

public class IdentityItem
{
    public string Name { get; set; } = "";
}

public class IdentityItemDto
{
    public string Name { get; set; } = "";
}

public class IdentityItemSummaryDto
{
    public string Name { get; set; } = "";
}

/// <summary>Holds one item through two members and a list, so a graph can reach the same object three ways.</summary>
public class IdentityBundle
{
    public IdentityItem First { get; set; } = new();
    public IdentityItem Second { get; set; } = new();
    public List<IdentityItem> Items { get; set; } = [];
}

public class IdentityBundleDto
{
    public IdentityItemDto First { get; set; } = new();
    public IdentityItemDto Second { get; set; } = new();
    public List<IdentityItemDto> Items { get; set; } = [];
}

/// <summary>One item mapped into two destination types.</summary>
public class IdentityTwin
{
    public IdentityItem Full { get; set; } = new();
    public IdentityItem Summary { get; set; } = new();
}

public class IdentityTwinDto
{
    public IdentityItemDto Full { get; set; } = new();
    public IdentityItemSummaryDto Summary { get; set; } = new();
}

/// <summary>A record, so two separate instances with the same value are <c>Equals</c>-equal.</summary>
public record IdentityTag
{
    public string Label { get; set; } = "";
}

public class IdentityTagDto
{
    public string Label { get; set; } = "";
}

public class IdentityTagPair
{
    public IdentityTag Left { get; set; } = new();
    public IdentityTag Right { get; set; } = new();
}

public class IdentityTagPairDto
{
    public IdentityTagDto Left { get; set; } = new();
    public IdentityTagDto Right { get; set; } = new();
}

/// <summary>A pair that tests serve only through <c>GeneratedMapRegistry</c>.</summary>
public class IdentityGeneratedChild
{
    public string Name { get; set; } = "";
}

public class IdentityGeneratedChildDto
{
    public string Name { get; set; } = "";
}

public class IdentityGeneratedParent
{
    public IdentityGeneratedChild Child { get; set; } = new();
    public List<IdentityGeneratedChild> Children { get; set; } = [];
}

public class IdentityGeneratedParentDto
{
    public IdentityGeneratedChildDto Child { get; set; } = new();
    public List<IdentityGeneratedChildDto> Children { get; set; } = [];
}

/// <summary>A pair that tests serve only through a generated factory.</summary>
public class IdentityFactorySource
{
    public string Name { get; set; } = "";
}

public class IdentityFactoryDto
{
    public string Name { get; set; } = "";
}

public class IdentityNode
{
    public List<IdentityNode> Children { get; set; } = [];
}

/// <summary>A struct destination that holds a list of itself.</summary>
public struct IdentityStructNode
{
    public List<IdentityStructNode>? Children { get; set; }
}

public class IdentityAnimal
{
    public string Name { get; set; } = "";
}

public class IdentityDog : IdentityAnimal
{
}

/// <summary>Reaches one object through a base-typed member and a derived-typed member.</summary>
public class IdentityKennel
{
    public IdentityAnimal AsAnimal { get; set; } = new();
    public IdentityDog AsDog { get; set; } = new();
}

public class IdentityAnimalDto
{
    public string Name { get; set; } = "";
    public string MappedBy { get; set; } = "";
}

public class IdentityKennelDto
{
    public IdentityAnimalDto AsAnimal { get; set; } = new();
    public IdentityAnimalDto AsDog { get; set; } = new();
}
