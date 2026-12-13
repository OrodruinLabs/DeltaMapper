using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>[NullSubstitute] on a collection member of the same type compiles and maps as Map does.</summary>
public class GeneratedNullSubstituteCollectionTests
{
    private static string CollectionSource(string collectionType, string initializer) => $$"""
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public interface IBag : IEnumerable<int> { }
            public class Bag : List<int>, IBag { }

            public class Basket { public {{collectionType}}? Items { get; set; } }
            public class BasketDto { public {{collectionType}}? Items { get; set; } }

            [GenerateMap(typeof(Basket), typeof(BasketDto))]
            [NullSubstitute(typeof(Basket), typeof(BasketDto), "Items", 5)]
            public partial class GeneratedProfile { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                    => CreateMap<Basket, BasketDto>().ForMember(d => d.Items, o => o.NullSubstitute(5));
            }

            public static class Probe
            {
                private static Basket Source(bool filled) => new() { Items = filled ? {{initializer}} : null };

                public static string Generated(bool filled) => Show(() => GeneratedProfile.MapBasketToBasketDto(Source(filled)));

                public static string Runtime(bool filled)
                {
                    var mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();
                    return Show(() => mapper.Map<Basket, BasketDto>(Source(filled)));
                }

                private static string Show(Func<BasketDto> map)
                {
                    try { return map().Items is { } items ? string.Join(",", items) : "null"; }
                    catch (Exception e) { return "throws " + e.GetType().Name; }
                }
            }
        }
        """;

    private const string ListInitializer = "new List<int> { 1, 2 }";

    public static TheoryData<string, string> CollectionTypes() => new()
    {
        { "List<int>", ListInitializer },
        { "IList<int>", ListInitializer },
        { "ICollection<int>", ListInitializer },
        { "IEnumerable<int>", ListInitializer },
        { "IReadOnlyList<int>", ListInitializer },
        { "IReadOnlyCollection<int>", ListInitializer },
        { "ISet<int>", "new HashSet<int> { 1, 2 }" },
        { "IBag", "new Bag { 1, 2 }" },
    };

    [Theory]
    [MemberData(nameof(CollectionTypes))]
    public void APresentCollection_IsMappedAsMapMapsIt(string collectionType, string initializer)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(CollectionSource(collectionType, initializer));

        assembly.Call<string>("MyApp.Probe", "Runtime", true).Should().Be("1,2");
        assembly.Call<string>("MyApp.Probe", "Generated", true).Should().Be("1,2");
    }

    /// <summary>No constant is a collection: the generated map copies the null; Map throws on the cast.</summary>
    [Theory]
    [MemberData(nameof(CollectionTypes))]
    public void ANullCollection_CompilesAndStaysNull_WhereMapThrows(string collectionType, string initializer)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(CollectionSource(collectionType, initializer));

        assembly.Call<string>("MyApp.Probe", "Runtime", false).Should().Be("throws InvalidCastException");
        assembly.Call<string>("MyApp.Probe", "Generated", false).Should().Be("null");
    }
}
