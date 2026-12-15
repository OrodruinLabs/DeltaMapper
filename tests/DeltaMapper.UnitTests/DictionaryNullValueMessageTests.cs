using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>The error for a null dictionary value names a generic struct as it is written in code.</summary>
public class DictionaryNullValueMessageTests
{
    private class Source { public Dictionary<string, KeyValuePair<string, int>?> Ranks { get; set; } = []; }

    private class Destination { public Dictionary<string, KeyValuePair<string, int>> Ranks { get; set; } = []; }

    [Fact]
    public void Map_a_null_value_into_a_generic_struct_names_its_type_arguments()
    {
        var act = () => MapperFor(p => p.Add<Source, Destination>()).Map<Destination>(new Source { Ranks = { ["a"] = null } });

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Ranks'*'KeyValuePair<String, Int32>'*");
    }
}
