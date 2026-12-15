using DeltaMapper.EFCore;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>Projections executed as real SQL on SQLite, checking results rather than SQL text.</summary>
public class SqliteProjectionTests : IDisposable
{
    private readonly SqliteContext _db = SqliteContext.CreateSeeded();
    private static MapperConfiguration Config => RelationalConfig.Instance;

    public void Dispose() => _db.Dispose();

    [Fact]
    public void PositionalRecord_Results()
    {
        var result = _db.Orders.ProjectTo<ROrder, PosRec>(Config).OrderBy(d => d.Id).ToList();

        result.Should().Equal(new PosRec(1, "first"), new PosRec(2, null));
    }

    [Fact]
    public void NestedRecord_NullNavigation_GivesNullDto()
    {
        var result = _db.Orders.ProjectTo<ROrder, NestedRec>(Config).OrderBy(d => d.Id).ToList();

        result[0].Customer.Should().Be(new CustomerRec("Ann"));
        result[1].Customer.Should().BeNull();
    }

    [Fact]
    public void Collections_Results()
    {
        var lists = _db.Orders.ProjectTo<ROrder, ListRec>(Config).OrderBy(d => d.Id).ToList();
        var arrays = _db.Orders.ProjectTo<ROrder, ArrayRec>(Config).OrderBy(d => d.Id).ToList();

        lists[0].Items.Select(i => i.Sku).Should().BeEquivalentTo("a", "b");
        lists[1].Items.Should().BeEmpty();
        arrays[0].Items.Select(i => i.Sku).Should().BeEquivalentTo("a", "b");
    }

    [Fact]
    public void Enum_ByName_Results()
    {
        var kinds = _db.Orders.ProjectTo<ROrder, KindRec>(Config).OrderBy(d => d.Id).Select(d => d.Kind).ToList();
        var nullableKinds = _db.Orders.ProjectTo<ROrder, KindNRec>(Config).OrderBy(d => d.Id).Select(d => d.KindN).ToList();

        kinds.Should().Equal(EB.X, EB.Y);
        nullableKinds.Should().Equal(null, EB.Y);
    }

    [Fact]
    public void Enum_UndefinedStoredValue_IsNeverARealMember()
    {
        _db.Database.ExecuteSqlRaw("UPDATE Orders SET Kind = 7 WHERE Id = 2");

        var kind = _db.Orders.ProjectTo<ROrder, KindRec>(Config).Single(d => d.Id == 2).Kind;

        Enum.IsDefined(kind).Should().BeFalse();
    }

    [Fact]
    public void NullableToValue_Results()
    {
        var ranks = _db.Orders.ProjectTo<ROrder, RankRec>(Config).OrderBy(d => d.Id).Select(d => d.Rank).ToList();

        ranks.Should().Equal(0, 5);
    }

    public record SubstitutedCustomerRec(int Id, string CustomerName, int CustomerAge);

    private sealed class FlattenedSubstituteProfile : Profile
    {
        public FlattenedSubstituteProfile()
            => CreateMap<ROrder, SubstitutedCustomerRec>()
                .ForMember(d => d.CustomerName, o => o.NullSubstitute("n/a"))
                .ForMember(d => d.CustomerAge, o => o.NullSubstitute(-1));
    }

    [Fact]
    public void NullSubstituteFlattened_GivesTheValueAndTheSubstituteForANullNavigation()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<FlattenedSubstituteProfile>());

        var rows = _db.Orders.ProjectTo<ROrder, SubstitutedCustomerRec>(config).OrderBy(d => d.Id).ToList();

        rows.Should().Equal(new SubstitutedCustomerRec(1, "Ann", 40), new SubstitutedCustomerRec(2, "n/a", -1));
    }

    public record SubstitutedRankRec(int Id, int Rank);
    public record SubstitutedWideRankRec(int Id, long Rank);
    public record SubstitutedExtraRec(int Id, int Extra);

    private sealed class NullSubstituteNullProfile : Profile
    {
        public NullSubstituteNullProfile()
        {
            // Null is passed on purpose: the substitute is a null value.
            CreateMap<ROrder, SubstitutedRankRec>().ForMember(d => d.Rank, o => o.NullSubstitute(null));
            CreateMap<ROrder, SubstitutedWideRankRec>().ForMember(d => d.Rank, o => o.NullSubstitute(null));
            CreateMap<ROrder, SubstitutedExtraRec>().ForMember(d => d.Extra, o => o.NullSubstitute(null));
        }
    }

    private static readonly MapperConfiguration NullSubstituteNullConfig =
        MapperConfiguration.Create(cfg => cfg.AddProfile<NullSubstituteNullProfile>());

    private sealed class WidenedSubstituteProfile : Profile
    {
        public WidenedSubstituteProfile()
            => CreateMap<ROrder, SubstitutedWideRankRec>().ForMember(d => d.Rank, o => o.NullSubstitute(-1));
    }

    public record SubstitutedKindRec(int Id, EB KindN);
    public record SubstitutedNullableKindRec(int Id, EB? KindN);

    private sealed class EnumSubstituteProfile : Profile
    {
        public EnumSubstituteProfile()
        {
            CreateMap<ROrder, SubstitutedKindRec>().ForMember(d => d.KindN, o => o.NullSubstitute(EB.Y));
            CreateMap<ROrder, SubstitutedNullableKindRec>().ForMember(d => d.KindN, o => o.NullSubstitute(EB.X));
        }
    }

    [Fact]
    public void NullSubstituteEnum_NullableIntoEnum_KeepsTheStoredNumberAndGivesTheSubstituteOnNull()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<EnumSubstituteProfile>());

        var kinds = _db.Orders.ProjectTo<ROrder, SubstitutedKindRec>(config).OrderBy(d => d.Id).Select(d => d.KindN).ToList();

        // Stored EA.Y is 2, which is EB.X by number.
        kinds.Should().Equal(EB.Y, EB.X);
    }

    [Fact]
    public void NullSubstituteEnum_NullableIntoNullableEnum_MapsByNameAndGivesTheSubstituteOnNull()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<EnumSubstituteProfile>());

        var kinds = _db.Orders.ProjectTo<ROrder, SubstitutedNullableKindRec>(config).OrderBy(d => d.Id).Select(d => d.KindN).ToList();

        kinds.Should().Equal(EB.X, EB.Y);
    }

    [Fact]
    public void NullSubstituteInt_NullableToLong_GivesSubstituteInLongOnNullRow()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<WidenedSubstituteProfile>());

        var ranks = _db.Orders.ProjectTo<ROrder, SubstitutedWideRankRec>(config).OrderBy(d => d.Id).Select(d => d.Rank).ToList();

        ranks.Should().Equal(-1L, 5L);
    }

    [Fact]
    public void NullSubstituteNull_NullableToValue_GivesDefaultRow()
    {
        var ranks = _db.Orders.ProjectTo<ROrder, SubstitutedRankRec>(NullSubstituteNullConfig).OrderBy(d => d.Id).Select(d => d.Rank).ToList();

        ranks.Should().Equal(0, 5);
    }

    [Fact]
    public void NullSubstituteNull_NullableToWiderValue_GivesDefaultRow()
    {
        var ranks = _db.Orders.ProjectTo<ROrder, SubstitutedWideRankRec>(NullSubstituteNullConfig).OrderBy(d => d.Id).Select(d => d.Rank).ToList();

        ranks.Should().Equal(0L, 5L);
    }

    [Fact]
    public void NullSubstituteNull_MemberWithNoSource_GivesDefaultOnEveryRow()
    {
        var extras = _db.Orders.ProjectTo<ROrder, SubstitutedExtraRec>(NullSubstituteNullConfig).OrderBy(d => d.Id).Select(d => d.Extra).ToList();

        extras.Should().Equal(0, 0);
    }

    [Fact]
    public void NullableToWiderOrNarrowerValueType_Results()
    {
        var wide = _db.Orders.ProjectTo<ROrder, RankLongRec>(Config).OrderBy(d => d.Id).Select(d => d.Rank).ToList();
        var narrow = _db.Orders.ProjectTo<ROrder, RankShortRec>(Config).OrderBy(d => d.Id).Select(d => d.Rank).ToList();

        wide.Should().Equal(0L, 5L);
        narrow.Should().Equal((short)0, (short)5);
    }

    [Fact]
    public void NullableToEnum_Results()
    {
        var kinds = _db.Orders.ProjectTo<ROrder, RankKindRec>(Config).OrderBy(d => d.Id).Select(d => d.Rank).ToList();

        kinds.Should().Equal(default(EA), (EA)5);
    }

    [Fact]
    public void IncludedMember_NullableLeaf_WiderValueType_NullNavigationGivesDefault()
    {
        var scores = _db.Orders.ProjectTo<ROrder, IncScoreLongRec>(Config)
            .OrderBy(d => d.Id).Select(d => d.Score).ToList();

        scores.Should().Equal(9L, 0L);
    }

    [Fact]
    public void Flattened_NullIntermediate_NullableLeaf_NonNullableValueType_Throws()
    {
        // A null navigation is NULL in SQL too, so the rule for the own leaf above must not cover a flattened path.
        var act = () => _db.Orders.ProjectTo<ROrder, FlatScoreRec>(Config).ToList();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Flattened_NullIntermediate_NullableLeaf_WiderValueType_Throws()
    {
        // The cast pair takes the guarded route: a flattened path must not be coalesced to 0.
        var act = () => _db.Orders.ProjectTo<ROrder, FlatScoreLongDto>(Config).ToList();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Flattened_NullIntermediate_NullableDestination_IsNull()
    {
        var result = _db.Orders.ProjectTo<ROrder, FlatRec>(Config).OrderBy(d => d.Id).ToList();

        result.Should().Equal(new FlatRec(1, "Ann"), new FlatRec(2, null));
    }

    [Fact]
    public void Flattened_NullIntermediate_NonNullableValueType_Throws()
    {
        // The stated exception to parity (spec 5.4): Map leaves 0, a relational projection fails loudly.
        var act = () => _db.Orders.ProjectTo<ROrder, FlatAgeRec>(Config).ToList();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void InitOnlyWithParameterlessConstructor_ComposesWhereOnEveryMember()
    {
        var result = _db.Orders.ProjectTo<ROrder, InitBoth>(Config)
            .Where(d => d.Id > 1 && d.Rank == 5)
            .ToList();

        result.Should().ContainSingle().Which.Id.Should().Be(2);
    }

    [Fact]
    public void SkipAndTake_AfterProjectTo_PageTheProjectedRows()
    {
        _db.Orders.AddRange(new ROrder { Id = 3, Note = "third" }, new ROrder { Id = 4, Note = "fourth" });
        _db.SaveChanges();

        var page = _db.Orders.ProjectTo<ROrder, PosRec>(Config).OrderBy(d => d.Id).Skip(1).Take(2).ToList();

        page.Should().Equal(new PosRec(2, null), new PosRec(3, "third"));
    }

    [Fact]
    public void EnumToInt_AndNarrowingNumeric_GiveTheStoredValues()
    {
        var kinds = _db.Orders.ProjectTo<ROrder, KindCodeRec>(Config).OrderBy(d => d.Id).Select(d => d.Kind).ToList();
        var ids = _db.Orders.ProjectTo<ROrder, IdShortRec>(Config).OrderBy(d => d.Id).Select(d => d.Id).ToList();

        kinds.Should().Equal(1, 2);
        ids.Should().Equal((short)1, (short)2);
    }

    [Fact]
    public void Enum_MissingName_GivesNull_ForThatRowOnly()
    {
        var kinds = _db.Orders.ProjectTo<ROrder, KindOnlyXRec>(Config).OrderBy(d => d.Id).Select(d => d.Kind).ToList();

        kinds.Should().Equal(EOnlyX.X, null);
    }

    [Fact]
    public void CollectionWithATypeConverter_ProjectsTheElementsInTheQuery_NotTheConverter()
    {
        var lists = _db.Orders.ProjectTo<ROrder, ListRec>(RelationalConfig.WithItemListConverter)
            .OrderBy(d => d.Id).ToList();

        lists[0].Items.Select(i => i.Sku).Should().BeEquivalentTo("a", "b");
        lists[1].Items.Should().BeEmpty();
    }
}
