using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>
/// A mapping failure names the types and the member, never the data being mapped: exception messages
/// reach logs and error responses, and a value may be personal data.
/// </summary>
public class MappingErrorMessageTests
{
    public enum Plain { Known = 1, Sentinel9f3a = 2 }
    public enum PlainTarget { Known = 1 }

    [Flags] public enum Mask { Known = 1, Sentinel4c7e = 2 }
    [Flags] public enum MaskTarget { Known = 1 }

    public class PlainSource { public Plain Status { get; set; } }
    public class PlainDest { public PlainTarget Status { get; set; } }
    public class MaskSource { public Mask Flags { get; set; } }
    public class MaskDest { public MaskTarget Flags { get; set; } }

    public class DictionarySource { public Dictionary<string, int?> Scores { get; set; } = []; }
    public class DictionaryDest { public Dictionary<string, int> Scores { get; set; } = []; }

    private sealed class MessageProfile : Profile
    {
        public MessageProfile()
        {
            CreateMap<PlainSource, PlainDest>();
            CreateMap<MaskSource, MaskDest>();
            CreateMap<DictionarySource, DictionaryDest>();
        }
    }

    private static IMapper Mapper() => MapperConfiguration.Create(cfg => cfg.AddProfile<MessageProfile>()).CreateMapper();

    private static DeltaMapperException Fail(Func<object> map)
        => FluentActions.Invoking(map).Should().Throw<DeltaMapperException>().Which;

    [Fact]
    public void UnmatchedEnumName_NamesTheMemberAndTypes_NotTheValue()
    {
        var error = Fail(() => Mapper().Map<PlainSource, PlainDest>(new PlainSource { Status = Plain.Sentinel9f3a }));

        error.Message.Should().NotContain("Sentinel9f3a")
            .And.Contain("Status").And.Contain(nameof(Plain)).And.Contain(nameof(PlainTarget))
            .And.Contain("No matching name found");
    }

    [Fact]
    public void UndefinedEnumNumber_DoesNotAppearInTheMessage()
    {
        var error = Fail(() => Mapper().Map<PlainSource, PlainDest>(new PlainSource { Status = (Plain)4242 }));

        error.Message.Should().NotContain("4242").And.Contain("Status").And.Contain("No matching name found");
    }

    [Fact]
    public void UnmatchedPartOfACompositeFlagsValue_DoesNotAppearInTheMessage()
    {
        // No member is named for the combination, so it reads as "Known, Sentinel4c7e".
        var error = Fail(() => Mapper().Map<MaskSource, MaskDest>(new MaskSource { Flags = Mask.Known | Mask.Sentinel4c7e }));

        error.Message.Should().NotContain("Sentinel4c7e").And.Contain("Flags").And.Contain("No matching name found");
    }

    [Fact]
    public void NamedFlagsValueThatCannotBeDecomposed_DoesNotAppearInTheMessage()
    {
        var error = Fail(() => Mapper().Map<MaskSource, MaskDest>(new MaskSource { Flags = Mask.Sentinel4c7e }));

        error.Message.Should().NotContain("Sentinel4c7e").And.Contain("Flags").And.Contain("No matching name found");
    }

    [Fact]
    public void NullDictionaryValue_NamesTheMember_NotTheKey()
    {
        var source = new DictionarySource { Scores = { ["key-7d2b-sentinel"] = null } };

        var error = Fail(() => Mapper().Map<DictionarySource, DictionaryDest>(source));

        error.Message.Should().NotContain("key-7d2b-sentinel").And.Contain("Scores").And.Contain(nameof(Int32));
    }
}
