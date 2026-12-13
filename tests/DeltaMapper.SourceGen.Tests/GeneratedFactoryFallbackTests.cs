using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A pair only generated code serves gives every entry point what Map&lt;S, D&gt;(src) gives.</summary>
public class GeneratedFactoryFallbackTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;
        using DeltaMapper.Middleware;
        using DeltaMapper.Runtime;

        namespace MyApp
        {
            public class Visit { public int Id { get; set; } public string Label { get; set; } = ""; }
            public class VisitDto { public int Id { get; init; } public string Label { get; init; } = ""; }
            public class TicketSource { public int Id { get; set; } public string Label { get; set; } = ""; }
            public class VisitCopy { public int Id { get; set; } }
            public class VisitCard { public int Id { get; set; } public string Label { get; init; } = "unset"; }
            public struct Ticket { public int Id { get; set; } public string Label { get; set; } }

            [GenerateMap(typeof(Visit), typeof(VisitDto))]
            [GenerateMap(typeof(Visit), typeof(VisitCard))]
            [GenerateMap(typeof(TicketSource), typeof(Ticket))]
            public partial class P { }

            public class Unrelated { }
            public class UnrelatedCopy { }

            public class GeneratedOnlyProfile : Profile
            {
                public GeneratedOnlyProfile() => CreateMap<Unrelated, Unrelated>();
            }

            public class CompiledProfile : Profile
            {
                public CompiledProfile() => CreateMap<Visit, VisitCopy>();
            }

            public class PassThrough : IMappingMiddleware
            {
                public object Map(object source, Type destType, MapperContext ctx, Func<object> next) => next();
            }

            public static class Probe
            {
                private static readonly IMapper Plain = MapperConfiguration.Create(c => c.AddProfile<GeneratedOnlyProfile>()).CreateMapper();

                private static readonly IMapper WithMiddleware = MapperConfiguration
                    .Create(c => c.AddProfile<GeneratedOnlyProfile>().Use<PassThrough>()).CreateMapper();

                private static readonly IMapper Compiled = MapperConfiguration.Create(c => c.AddProfile<CompiledProfile>()).CreateMapper();

                private static Visit Visit() => new Visit { Id = 3, Label = "VIP" };
                private static TicketSource TicketSource() => new TicketSource { Id = 3, Label = "VIP" };

                public static string VisitByGenericPair() => Describe(Plain.Map<Visit, VisitDto>(Visit()));
                public static string VisitByDestinationOnly() => Describe(Plain.Map<VisitDto>(Visit()));
                public static string VisitByTypes() => Describe((VisitDto)Plain.Map(Visit(), typeof(Visit), typeof(VisitDto)));
                public static string VisitByList() => Describe(Plain.Map<Visit, VisitDto>(new List<Visit> { Visit() }).Single());
                public static string VisitByCollectionDetection() => Describe(Plain.Map<List<VisitDto>>(new List<Visit> { Visit() }).Single());
                public static string VisitWithMiddleware() => Describe(WithMiddleware.Map<Visit, VisitDto>(Visit()));
                public static string VisitIntoExistingCard() => Describe(Plain.Map(Visit(), new VisitCard { Label = "kept" }));

                public static bool GeneratedSourceTwiceInOneList() => SameDestinationTwice<VisitDto>(Plain);
                public static bool GeneratedSourceTwiceThroughCollectionDetection() => SameDestinationTwice<VisitDto>(Plain, detected: true);
                public static bool CompiledSourceTwiceInOneList() => SameDestinationTwice<VisitCopy>(Compiled);

                private static bool SameDestinationTwice<TDestination>(IMapper mapper, bool detected = false)
                {
                    var visit = Visit();
                    var sources = new List<Visit> { visit, visit };
                    var mapped = detected ? mapper.Map<List<TDestination>>(sources) : mapper.Map<Visit, TDestination>(sources);
                    return ReferenceEquals(mapped[0], mapped[1]);
                }

                public static string TicketByGenericPair() => Describe(Plain.Map<TicketSource, Ticket>(TicketSource()));
                public static string TicketByTypes() => Describe((Ticket)Plain.Map(TicketSource(), typeof(TicketSource), typeof(Ticket)));

                private static string Describe(VisitDto d) => $"{d.Id}|{d.Label}";
                private static string Describe(VisitCard c) => $"{c.Id}|{c.Label}";
                private static string Describe(Ticket t) => $"{t.Id}|{t.Label}";
            }
        }
        """;

    private const string Filled = "3|VIP";

    [Fact]
    public void MapByGenericPair_IsTheReference_ForInitOnlyAndStructDestinations()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "VisitByGenericPair").Should().Be(Filled);
        assembly.Call<string>("MyApp.Probe", "TicketByGenericPair").Should().Be(Filled);
    }

    [Theory]
    [InlineData("VisitByDestinationOnly")]
    [InlineData("VisitByTypes")]
    [InlineData("VisitByList")]
    [InlineData("VisitByCollectionDetection")]
    [InlineData("VisitWithMiddleware")]
    public void ANewDestinationWithInitOnlyMembers_IsFilled_ThroughEveryEntryPoint(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", probe).Should().Be(Filled);
    }

    [Fact]
    public void ANewStructDestination_KeepsItsValues_ThroughMapWithTypes()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "TicketByTypes").Should().Be(Filled);
    }

    [Fact]
    public void AnExistingDestination_GetsItsSettableMembersFilledInPlace_AndKeepsItsInitOnlyMembers()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "VisitIntoExistingCard").Should().Be("3|kept");
    }

    [Theory]
    [InlineData("GeneratedSourceTwiceInOneList")]
    [InlineData("GeneratedSourceTwiceThroughCollectionDetection")]
    [InlineData("CompiledSourceTwiceInOneList")]
    public void ASourceListedTwice_MapsToOneDestinationInstance_AsForACompiledMap(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<bool>("MyApp.Probe", probe).Should().BeTrue();
    }
}
