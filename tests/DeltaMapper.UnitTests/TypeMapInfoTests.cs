using System.Linq.Expressions;
using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>GetTypeMaps: a read-only list of every registered map and how each destination member is bound.</summary>
public class TypeMapInfoTests
{
    public enum EA { X = 1, Y = 2 }
    public enum EB { Y = 1, X = 2 }

    public class Address { public string City { get; set; } = ""; }
    public class Customer { public string Name { get; set; } = ""; }
    public class Body { public string First { get; set; } = ""; public Address? Address { get; set; } }
    public class Order
    {
        public int Id { get; set; }
        public Customer? Customer { get; set; }
        public Body? Body { get; set; }
        public string Code { get; set; } = "";
        public string? ShipCity { get; set; }
        public EA Kind { get; set; }
    }

    public class Ship { public string? City { get; set; } }
    public class OrderDto
    {
        public int Id { get; set; }
        public string CustomerName { get; set; } = "";
        public string First { get; set; } = "";
        public string AddressCity { get; set; } = "";
        public string Label { get; set; } = "";
        public string Secret { get; set; } = "";
        public string Nothing { get; set; } = "";
        public Ship? Ship { get; set; }
        public EB Kind { get; set; }
    }

    public class Animal { public string Name { get; set; } = ""; }
    public class Dog : Animal { public string Breed { get; set; } = ""; }
    public class AnimalDto { public string Name { get; set; } = ""; }
    public class DogDto : AnimalDto { public string Breed { get; set; } = ""; }

    public class Simple { public int Id { get; set; } }
    public class SimpleDto { public int Id { get; set; } }
    public record SimpleRec(int Id);

    private static MapperConfiguration OrderConfig() => ConfigurationFor(p => p.Add<Order, OrderDto>()
        .IncludeMembers(s => s.Body)
        .ForMember(d => d.Label, o => o.MapFrom(s => s.Code + "!"))
        .ForMember(d => d.Secret, o => o.Ignore()));

    private static MemberMapInfo Member(TypeMapInfo map, string name) => map.Members.Single(m => m.DestinationMember == name);

    [Fact]
    public void ListsEachPairOnce_IncludingReverseMaps()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Simple, SimpleDto>();
            p.Add<Simple, SimpleDto>().ReverseMap();
        });

        config.GetTypeMaps().Select(m => (m.SourceType, m.DestinationType)).Should()
            .BeEquivalentTo([(typeof(Simple), typeof(SimpleDto)), (typeof(SimpleDto), typeof(Simple))]);
    }

    [Fact]
    public void ReturnsSameInstance()
    {
        var config = ConfigurationFor(p => p.Add<Simple, SimpleDto>());

        config.GetTypeMaps().Should().BeSameAs(config.GetTypeMaps());
    }

    [Fact]
    public void MemberKinds_AndSourcePaths()
    {
        var map = OrderConfig().GetTypeMaps().Single();

        Member(map, "Id").Should().Match<MemberMapInfo>(m => m.Kind == MemberMapKind.SourceMember && m.SourcePath == "Id");
        Member(map, "CustomerName").Should().Match<MemberMapInfo>(m => m.Kind == MemberMapKind.Flattened && m.SourcePath == "Customer.Name");
        Member(map, "First").Should().Match<MemberMapInfo>(m => m.Kind == MemberMapKind.IncludedMember && m.SourcePath == "Body.First");
        Member(map, "AddressCity").Should().Match<MemberMapInfo>(m => m.Kind == MemberMapKind.IncludedMember && m.SourcePath == "Body.Address.City");

        var label = Member(map, "Label");
        label.Kind.Should().Be(MemberMapKind.Explicit);
        label.SourcePath.Should().BeNull();
        label.SourceExpression.Should().NotBeNull();
        label.SourceValueType.Should().Be(typeof(string));

        Member(map, "Secret").Should().Match<MemberMapInfo>(m => m.Kind == MemberMapKind.Ignored && m.SourcePath == null);
        Member(map, "Nothing").Should().Match<MemberMapInfo>(m => m.Kind == MemberMapKind.Unmapped && m.SourcePath == null);
        Member(map, "Ship").Should().Match<MemberMapInfo>(m => m.Kind == MemberMapKind.Unflattened && m.SourcePath == null);
    }

    [Fact]
    public void RecordParameters_AreFlagged()
    {
        var maps = ConfigurationFor(p =>
        {
            p.Add<Simple, SimpleRec>();
            p.Add<Simple, SimpleDto>();
        }).GetTypeMaps();

        var record = maps.Single(m => m.DestinationType == typeof(SimpleRec));
        var settable = maps.Single(m => m.DestinationType == typeof(SimpleDto));

        record.UsesConstructor.Should().BeTrue();
        record.Members.Single().IsConstructorParameter.Should().BeTrue();
        settable.UsesConstructor.Should().BeFalse();
        settable.Members.Single().IsConstructorParameter.Should().BeFalse();
    }

    public static TheoryData<string> NonProjectableSetups => ["BeforeMap", "AfterMap", "ConstructUsing", "Condition"];

    [Theory]
    [MemberData(nameof(NonProjectableSetups))]
    public void IsProjectable_FalseForHooksFactoryAndCondition_AndGetProjectionRefusesThem(string setup)
    {
        var config = ConfigurationFor(p =>
        {
            var map = p.Add<Simple, SimpleDto>();
            _ = setup switch
            {
                "BeforeMap" => map.BeforeMap((_, _) => { }),
                "AfterMap" => map.AfterMap((_, _) => { }),
                "ConstructUsing" => map.ConstructUsing(_ => new SimpleDto()),
                _ => map.ForMember(d => d.Id, o => o.Condition(s => s.Id > 0)),
            };
        });
        var plain = ConfigurationFor(p => p.Add<Simple, SimpleDto>());

        config.GetTypeMaps().Single().IsProjectable.Should().BeFalse();
        ((Action)(() => config.GetProjection<Simple, SimpleDto>())).Should()
            .Throw<DeltaMapperException>().WithMessage($"*{setup}*");
        plain.GetTypeMaps().Single().IsProjectable.Should().BeTrue();
    }

    [Fact]
    public void IsProjectable_FalseWhenALinkedDerivedMapCannotProject()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().Include<Dog, DogDto>();
            p.Add<Dog, DogDto>().AfterMap((_, _) => { });
        });

        var maps = config.GetTypeMaps().ToDictionary(map => map.SourceType);

        maps[typeof(Dog)].IsProjectable.Should().BeFalse("the AfterMap cannot project");
        maps[typeof(Animal)].IsProjectable.Should().BeFalse("the base map dispatches to the derived map");
        ((Action)(() => config.GetProjection<Animal, AnimalDto>())).Should().Throw<DeltaMapperException>();
    }

    [Fact]
    public void IsProjectable_FalseForAResolverMember_AndGetProjectionRefusesItByName()
    {
        var config = ConfigurationFor(p => p.Add<Widget, WidgetDto>().ForMember(d => d.Tag, o => o.MapFrom<TagResolver, string>()));

        config.GetTypeMaps().Single().IsProjectable.Should().BeFalse();
        ((Action)(() => config.GetProjection<Widget, WidgetDto>())).Should()
            .Throw<DeltaMapperException>().WithMessage($"*MapFrom<{nameof(TagResolver)}>*'{nameof(WidgetDto.Tag)}'*");
    }

    [Theory]
    [InlineData("BeforeMap", true)]
    [InlineData("AfterMap", true)]
    [InlineData("ConstructUsing", true)]
    [InlineData("Condition", false)]
    [InlineData("None", false)]
    public void RunsCustomCode_IsTrueOnlyForHooksAndFactory(string setup, bool expected)
    {
        var config = ConfigurationFor(p =>
        {
            var map = p.Add<Simple, SimpleDto>();
            _ = setup switch
            {
                "BeforeMap" => map.BeforeMap((_, _) => { }),
                "AfterMap" => map.AfterMap((_, _) => { }),
                "ConstructUsing" => map.ConstructUsing(_ => new SimpleDto()),
                "Condition" => map.ForMember(d => d.Id, o => o.Condition(s => s.Id > 0)),
                _ => map,
            };
        });

        config.GetTypeMaps().Single().RunsCustomCode.Should().Be(expected);
    }

    [Fact]
    public void IncludedMembers_AndMemberValidation()
    {
        var map = ConfigurationFor(p => p.Add<Order, OrderDto>(MemberList.None).IncludeMembers(s => s.Body, s => s.Customer))
            .GetTypeMaps().Single();

        map.IncludedMembers.Should().Equal("Body", "Customer");
        map.MemberValidation.Should().Be(MemberList.None);
    }

    [Fact]
    public void CrossEnumMembers_AreFindable()
    {
        var kind = Member(OrderConfig().GetTypeMaps().Single(), "Kind");

        kind.SourceValueType.Should().Be(typeof(EA));
        kind.DestinationType.Should().Be(typeof(EB));
    }

    [Fact]
    public void HasCondition_IsReported()
    {
        var map = ConfigurationFor(p => p.Add<Simple, SimpleDto>().ForMember(d => d.Id, o => o.Condition(s => s.Id > 0)))
            .GetTypeMaps().Single();

        map.Members.Single().HasCondition.Should().BeTrue();
    }

    // ── A name-matched member with no conversion is reported as unmapped ─────

    public class TextCount { public string Count { get; set; } = "3"; }
    public class NumberCount { public int Count { get; set; } }

    [Fact]
    public void NameMatchedMember_WithNoConversion_IsReportedUnmapped()
    {
        var config = ConfigurationFor(p => p.Add<TextCount, NumberCount>());

        var member = Member(config.GetTypeMaps().Single(), "Count");

        member.Kind.Should().Be(MemberMapKind.Unmapped, "Map never assigns it and validation reports it unmapped");
        member.SourcePath.Should().BeNull();
        member.SourceValueType.Should().BeNull();
    }

    public class TextAgedCustomer { public string Age { get; set; } = "41"; }
    public class AgedOrder { public TextAgedCustomer? Customer { get; set; } = new(); }
    public record AgedOrderRec(int customerAge);

    [Fact]
    public void ConstructorParameter_FlattenedWithoutConversion_IsReportedUnmapped()
    {
        var config = ConfigurationFor(p => p.Add<AgedOrder, AgedOrderRec>()
            .ForMember(d => d.customerAge, o => o.Condition(_ => true)));

        var member = Member(config.GetTypeMaps().Single(), "customerAge");

        member.Kind.Should().Be(MemberMapKind.Unmapped, "no value can reach the parameter, so Map passes its fallback");
        member.SourcePaths.Should().Equal("Customer.Age");
    }

    public class IntScore { public int Score { get; set; } = 3; }
    public record FloatScore(float Score);

    [Fact]
    public void ConstructorParameter_NameMatchWithoutConversion_IsReportedAsTheSourceMemberMapUses()
    {
        var config = ConfigurationFor(p => p.Add<IntScore, FloatScore>());

        var member = Member(config.GetTypeMaps().Single(), "Score");

        member.Kind.Should().Be(MemberMapKind.SourceMember, "Map passes it to the constructor and validation accepts it");
        member.SourcePath.Should().Be("Score");
        config.CreateMapper().Map<IntScore, FloatScore>(new IntScore()).Score.Should().Be(3f);
        config.AssertConfigurationIsValid();
    }

    // ── SourcePaths and ReadsWholeSource ─────────────────────────────────────

    [Fact]
    public void SourcePaths_ListEveryPathAMemberReads()
    {
        var map = OrderConfig().GetTypeMaps().Single();

        Member(map, "Id").SourcePaths.Should().Equal("Id");
        Member(map, "CustomerName").SourcePaths.Should().Equal("Customer.Name");
        Member(map, "First").SourcePaths.Should().Equal("Body.First");
        Member(map, "AddressCity").SourcePaths.Should().Equal("Body.Address.City");
        Member(map, "Ship").SourcePaths.Should().Equal("ShipCity");
        Member(map, "Label").SourcePaths.Should().Equal("Code");
    }

    [Fact]
    public void SourcePaths_OfAMapFromThatReadsSeveralMembers_ListsEach()
    {
        var map = ConfigurationFor(p => p.Add<Order, OrderDto>()
                .ForMember(d => d.Label, o => o.MapFrom(s => s.Code + s.Customer!.Name + s.Id)))
            .GetTypeMaps().Single();

        Member(map, "Label").SourcePaths.Should().Equal("Code", "Customer.Name", "Id");
    }

    [Fact]
    public void SourcePaths_AreEmpty_ForIgnoredAndUnmappedMembers()
    {
        var map = OrderConfig().GetTypeMaps().Single();

        Member(map, "Secret").SourcePaths.Should().BeEmpty();
        Member(map, "Nothing").SourcePaths.Should().BeEmpty();
    }

    [Fact]
    public void SourcePaths_ListTheMatchedSource_ForAMemberReportedUnmappedBecauseMapHasNoConversion()
    {
        // ProjectTo reads the matched source member (it casts a numeric or enum pair), so the path is listed.
        var member = Member(ConfigurationFor(p => p.Add<TextCount, NumberCount>()).GetTypeMaps().Single(), "Count");

        member.Kind.Should().Be(MemberMapKind.Unmapped);
        member.SourcePaths.Should().Equal("Count");
    }

    public class Document
    {
        public string Name { get; set; } = "";
        public List<string> Tags { get; set; } = [];
        public string GetTitle() => Name;
    }

    public class DocumentDto { public string Label { get; set; } = ""; }

    private static string Describe(Document document) => document.Name;


    private static MemberMapInfo LabelOf(Expression<Func<Document, string>> resolver)
        => Member(ConfigurationFor(p => p.Add<Document, DocumentDto>().ForMember(d => d.Label, o => o.MapFrom(resolver)))
            .GetTypeMaps().Single(), "Label");

    [Fact]
    public void ReadsWholeSource_IsTrue_WhenTheLambdaUsesTheSourceOutsideAMemberChain()
    {
        LabelOf(s => Describe(s)).ReadsWholeSource.Should().BeTrue();
        LabelOf(s => s.GetTitle()).ReadsWholeSource.Should().BeTrue();
        LabelOf(s => s.ToString() ?? "").ReadsWholeSource.Should().BeTrue();
    }

    [Fact]
    public void ReadsWholeSource_KeepsThePathsTheLambdaAlsoReads()
    {
        var label = LabelOf(s => s.Name + s.GetTitle());

        label.ReadsWholeSource.Should().BeTrue();
        label.SourcePaths.Should().Equal("Name");
    }

    [Fact]
    public void ReadsWholeSource_IsFalse_ForMemberChainsAndNestedLambdas()
    {
        LabelOf(s => s.Name.ToUpper()).ReadsWholeSource.Should().BeFalse();

        var joined = LabelOf(s => string.Join(",", s.Tags.Select(t => t.ToUpper())));
        joined.ReadsWholeSource.Should().BeFalse();
        joined.SourcePaths.Should().Equal("Tags");
    }

    [Fact]
    public void ReadsWholeSource_IsFalse_ForMembersThatAreNotExplicit()
    {
        OrderConfig().GetTypeMaps().Single().Members.Should().OnlyContain(m => !m.ReadsWholeSource);
    }

    // ── What a Condition reads ───────────────────────────────────────────────

    [Fact]
    public void SourcePaths_IncludeWhatAConditionReads_OnAMemberBoundByName()
    {
        var map = ConfigurationFor(p => p.Add<Order, OrderDto>().ForMember(d => d.Id, o => o.Condition(s => s.Code != "")))
            .GetTypeMaps().Single();

        Member(map, "Id").SourcePaths.Should().Equal("Id", "Code");
    }

    [Fact]
    public void SourcePaths_IncludeWhatAConditionReads_BesideTheMapFromPaths()
    {
        var map = ConfigurationFor(p => p.Add<Order, OrderDto>().ForMember(d => d.Label, o =>
            {
                o.Condition(s => s.ShipCity != null);
                o.MapFrom(s => s.Code);
            }))
            .GetTypeMaps().Single();

        Member(map, "Label").SourcePaths.Should().Equal("Code", "ShipCity");
    }

    [Fact]
    public void SourcePaths_ListAConditionPathOnce_WhenTheMemberAlreadyReadsIt()
    {
        var map = ConfigurationFor(p => p.Add<Order, OrderDto>().ForMember(d => d.Id, o => o.Condition(s => s.Id > 0)))
            .GetTypeMaps().Single();

        Member(map, "Id").SourcePaths.Should().Equal("Id");
    }

    [Fact]
    public void ReadsWholeSource_IsTrue_WhenAConditionUsesTheSourceOutsideAMemberChain()
    {
        var map = ConfigurationFor(p => p.Add<Order, OrderDto>().ForMember(d => d.Id, o => o.Condition(s => IsReady(s))))
            .GetTypeMaps().Single();

        Member(map, "Id").ReadsWholeSource.Should().BeTrue();
        Member(map, "Id").Kind.Should().Be(MemberMapKind.SourceMember);
    }

    private static bool IsReady(Order order) => order.Id > 0;

    public class Audited { public int Id { get; set; } public string Secret { get; set; } = ""; }
    public class AuditedDto { public int Id { get; set; } }

    [Fact]
    public void MemberListSource_CountsAPropertyReadOnlyByAConditionAsConsumed()
    {
        var config = ConfigurationFor(p => p.Add<Audited, AuditedDto>(MemberList.Source)
            .ForMember(d => d.Id, o => o.Condition(s => s.Secret != "")));

        config.AssertConfigurationIsValid();
    }

    [Fact]
    public void SourcePaths_OfAMapFromThatHandsAMemberToAHelper_StopAtThatMember()
    {
        var map = ConfigurationFor(p => p.Add<Order, OrderDto>().ForMember(d => d.Label, o => o.MapFrom(s => DescribeBody(s.Body))))
            .GetTypeMaps().Single();

        Member(map, "Label").SourcePaths.Should().Equal(["Body"], "the helper may read anything below Body");
    }

    [Fact]
    public void SourcePaths_OfAMapFromThatReadsAMemberOfAValue_RunBelowTheMemberRead()
    {
        var map = ConfigurationFor(p => p.Add<Order, OrderDto>().ForMember(d => d.Label, o => o.MapFrom(s => s.Code.Length.ToString())))
            .GetTypeMaps().Single();

        Member(map, "Label").SourcePaths.Should().Equal(["Code.Length"], "Code is read to reach Length");
    }

    private static string DescribeBody(Body? body) => body?.First ?? "";

    // ── HasDefaultValue ──────────────────────────────────────────────────────

    public class DefaultsSource { public int X { get; set; } public int Y { get; set; } public Guid Tag { get; set; } public int Prop { get; set; } }
    public class DefaultsTarget(int x = 5, Guid tag = default)
    {
        public int X { get; } = x;
        public Guid Tag { get; } = tag;
        public int Prop { get; set; }
    }

    [Fact]
    public void HasDefaultValue_ReportsDeclaredConstructorParameterDefaults()
    {
        var map = ConfigurationFor(p => p.Add<DefaultsSource, DefaultsTarget>()).GetTypeMaps().Single();

        Member(map, "x").HasDefaultValue.Should().BeTrue();
        Member(map, "tag").HasDefaultValue.Should().BeTrue("`= default` is a declared default even though its value is null");
    }

    public class NoDefaultsTarget(int x, int y = 1) { public int X { get; } = x; public int Y { get; } = y; public int Prop { get; set; } }

    [Fact]
    public void HasDefaultValue_IsFalse_ForAParameterWithoutADefaultAndForProperties()
    {
        var map = ConfigurationFor(p => p.Add<DefaultsSource, NoDefaultsTarget>()).GetTypeMaps().Single();

        Member(map, "x").HasDefaultValue.Should().BeFalse();
        Member(map, "y").HasDefaultValue.Should().BeTrue();
        Member(map, "Prop").HasDefaultValue.Should().BeFalse("a property has no declared default");
    }

    public class ParamsTarget(params int[] values) { public int[] Values { get; } = values; }

    [Fact]
    public void HasDefaultValue_IsTrue_ForAParamsParameterThatTakesAnEmptyArray()
    {
        var map = ConfigurationFor(p => p.Add<DefaultsSource, ParamsTarget>()).GetTypeMaps().Single();

        Member(map, "values").HasDefaultValue.Should().BeTrue();
    }
}
