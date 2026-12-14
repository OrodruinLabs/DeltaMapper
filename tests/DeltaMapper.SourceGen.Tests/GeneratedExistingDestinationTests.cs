using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A generated-only pair builds an all-init-only destination new and fills any other in place.</summary>
public class GeneratedExistingDestinationTests
{
    private const string Source = """
        using System;
        using System.Linq;
        using DeltaMapper;
        using DeltaMapper.Middleware;
        using DeltaMapper.Runtime;

        namespace MyApp
        {
            public class Visit { public int Id { get; set; } public string Label { get; set; } = ""; }
            public class InitOnlyVisit { public int Id { get; init; } public string Label { get; init; } = ""; }
            public class MixedVisit { public int Id { get; set; } public string Label { get; init; } = ""; }
            public class SettableVisit { public int Id { get; set; } public string Label { get; set; } = ""; }
            public class PrivateSetVisit { public int Id { get; private set; } public string Label { get; init; } = ""; }
            public class InternalSetVisit { public int Id { get; internal set; } public string Label { get; init; } = ""; }
            public class ProtectedSetVisit { public int Id { get; protected set; } public string Label { get; init; } = ""; }
            public class PrivateProtectedSetVisit { public int Id { get; private protected set; } public string Label { get; init; } = ""; }
            public class ProtectedInternalSetVisit { public int Id { get; protected internal set; } public string Label { get; init; } = ""; }
            public class OptionalArgumentVisit
            {
                public OptionalArgumentVisit(int seed = 0) { }
                public int Id { get; set; }
                public string Label { get; set; } = "";
            }
            public class VisitOrder { public Visit Visit { get; set; } = new Visit(); public int Number { get; set; } }
            public class OptionalArgumentOrder
            {
                public OptionalArgumentOrder(int seed = 0) { }
                public int Number { get; set; }
                public OptionalArgumentVisit Visit { get; set; } = new OptionalArgumentVisit();
            }

            [GenerateMap(typeof(Visit), typeof(InitOnlyVisit))]
            [GenerateMap(typeof(Visit), typeof(MixedVisit))]
            [GenerateMap(typeof(Visit), typeof(SettableVisit))]
            [GenerateMap(typeof(Visit), typeof(OptionalArgumentVisit))]
            [GenerateMap(typeof(Visit), typeof(PrivateSetVisit))]
            [GenerateMap(typeof(Visit), typeof(InternalSetVisit))]
            [GenerateMap(typeof(Visit), typeof(ProtectedSetVisit))]
            [GenerateMap(typeof(Visit), typeof(PrivateProtectedSetVisit))]
            [GenerateMap(typeof(Visit), typeof(ProtectedInternalSetVisit))]
            [GenerateMap(typeof(VisitOrder), typeof(OptionalArgumentOrder))]
            public partial class P { }

            public class Unrelated { }

            public class PassThrough : IMappingMiddleware
            {
                public object Map(object source, Type destType, MapperContext ctx, Func<object> next) => next();
            }

            public class GeneratedOnlyProfile : Profile
            {
                public GeneratedOnlyProfile() => CreateMap<Unrelated, Unrelated>();
            }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<Visit, InitOnlyVisit>();
                    CreateMap<Visit, MixedVisit>();
                    CreateMap<Visit, SettableVisit>();
                    CreateMap<Visit, OptionalArgumentVisit>();
                    CreateMap<Visit, InternalSetVisit>();
                    CreateMap<Visit, ProtectedInternalSetVisit>();
                    CreateMap<VisitOrder, OptionalArgumentOrder>();
                }
            }

            public static class Probe
            {
                private static IMapper MapperFor(bool runtime, bool fillInPlace = false) => MapperConfiguration
                    .Create(c =>
                    {
                        if (fillInPlace) c.FillExistingDestinationsInPlace();
                        if (runtime) c.AddProfile<RuntimeProfile>(); else c.AddProfile<GeneratedOnlyProfile>();
                    })
                    .CreateMapper();

                private static IMapper MapperWithMiddleware() => MapperConfiguration
                    .Create(c => c.AddProfile<GeneratedOnlyProfile>().Use<PassThrough>())
                    .CreateMapper();

                private static Visit Visit() => new Visit { Id = 3, Label = "VIP" };

                public static string MapIntoInitOnly(bool runtime) => MapInto(runtime, new InitOnlyVisit { Id = 1, Label = "old" },
                    (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoInitOnlyByObjects(bool runtime) => MapInto(runtime, new InitOnlyVisit { Id = 1, Label = "old" },
                    (m, v, d) => (InitOnlyVisit)m.Map((object)v, (object)d), d => (d.Id, d.Label));

                public static string MapIntoInitOnlyByDestinationType(bool runtime) => MapInto(runtime, new InitOnlyVisit { Id = 1, Label = "old" },
                    (m, v, d) => m.Map<InitOnlyVisit>((object)v, d), d => (d.Id, d.Label));

                public static string MapIntoInitOnlyThroughMiddleware(bool runtime) => MapInto(MapperWithMiddleware(), new InitOnlyVisit { Id = 1, Label = "old" },
                    (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoPrivateSet(bool runtime) => MapInto(runtime, new PrivateSetVisit { Label = "old" },
                    (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoPrivateProtectedSet(bool runtime) => MapInto(runtime, new PrivateProtectedSetVisit { Label = "old" },
                    (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoInternalSet(bool runtime) => MapInto(runtime, new InternalSetVisit { Id = 1, Label = "old" },
                    (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoProtectedSet(bool runtime) => MapInto(runtime, new ProtectedSetVisit { Label = "old" },
                    (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoProtectedInternalSet(bool runtime) => MapInto(runtime, new ProtectedInternalSetVisit { Id = 1, Label = "old" },
                    (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoMixed(bool runtime) => MapInto(runtime, new MixedVisit { Id = 1, Label = "old" },
                    (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoMixedFillingInPlace(bool runtime) => MapInto(MapperFor(runtime, fillInPlace: true),
                    new MixedVisit { Id = 1, Label = "old" }, (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string PatchMixedFillingInPlace(bool runtime) => Patch(MapperFor(runtime, fillInPlace: true),
                    new MixedVisit { Id = 1, Label = "old" }, d => (d.Id, d.Label));

                public static string MapIntoInitOnlyFillingInPlace(bool runtime) => MapInto(MapperFor(runtime, fillInPlace: true),
                    new InitOnlyVisit { Id = 1, Label = "old" }, (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoOptionalArgumentFillingInPlace(bool runtime) => MapInto(MapperFor(runtime, fillInPlace: true),
                    new OptionalArgumentVisit { Id = 1, Label = "old" }, (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoInternalSetFillingInPlace(bool runtime) => MapInto(MapperFor(runtime, fillInPlace: true),
                    new InternalSetVisit { Id = 1, Label = "old" }, (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoProtectedInternalSetFillingInPlace(bool runtime) => MapInto(MapperFor(runtime, fillInPlace: true),
                    new ProtectedInternalSetVisit { Id = 1, Label = "old" }, (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoOptionalArgumentParentHoldingAChildFillingInPlace(bool runtime)
                {
                    var oldChild = new OptionalArgumentVisit { Id = 1, Label = "old" };
                    var existing = new OptionalArgumentOrder { Visit = oldChild };

                    var result = MapperFor(runtime, fillInPlace: true).Map(new VisitOrder { Visit = Visit(), Number = 9 }, existing);

                    return $"{ReferenceEquals(result, existing)}|{existing.Number}|{ReferenceEquals(existing.Visit, oldChild)}|"
                        + $"({existing.Visit.Id}, {existing.Visit.Label})|({oldChild.Id}, {oldChild.Label})";
                }

                public static string MapIntoOptionalArgument(bool runtime) => MapInto(runtime, new OptionalArgumentVisit { Id = 1, Label = "old" },
                    (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string MapIntoSettable(bool runtime) => MapInto(runtime, new SettableVisit { Id = 1, Label = "old" },
                    (m, v, d) => m.Map(v, d), d => (d.Id, d.Label));

                public static string PatchInitOnly(bool runtime) => Patch(runtime, new InitOnlyVisit { Id = 1, Label = "old" },
                    d => (d.Id, d.Label));

                public static string PatchMixed(bool runtime) => Patch(runtime, new MixedVisit { Id = 1, Label = "old" },
                    d => (d.Id, d.Label));

                public static string PatchSettable(bool runtime) => Patch(runtime, new SettableVisit { Id = 1, Label = "old" },
                    d => (d.Id, d.Label));

                private static string MapInto<TDestination>(
                    bool runtime, TDestination existing, Func<IMapper, Visit, TDestination, TDestination> map,
                    Func<TDestination, (int Id, string Label)> read)
                    => MapInto(MapperFor(runtime), existing, map, read);

                private static string MapInto<TDestination>(
                    IMapper mapper, TDestination existing, Func<IMapper, Visit, TDestination, TDestination> map,
                    Func<TDestination, (int Id, string Label)> read)
                {
                    var result = map(mapper, Visit(), existing);
                    return $"{ReferenceEquals(result, existing)}|{read(result)}|{read(existing)}";
                }

                private static string Patch<TDestination>(bool runtime, TDestination existing, Func<TDestination, (int Id, string Label)> read)
                    => Patch(MapperFor(runtime), existing, read);

                private static string Patch<TDestination>(IMapper mapper, TDestination existing, Func<TDestination, (int Id, string Label)> read)
                {
                    var diff = mapper.Patch(Visit(), existing);
                    return $"{ReferenceEquals(diff.Result, existing)}|{read(diff.Result)}|{read(existing)}|{string.Join(",", diff.Changes.Select(c => c.PropertyName))}";
                }
            }
        }
        """;

    [Theory]
    [InlineData("MapIntoInitOnly", "False|(3, VIP)|(1, old)")]
    [InlineData("MapIntoInitOnlyByObjects", "False|(3, VIP)|(1, old)")]
    [InlineData("MapIntoInitOnlyByDestinationType", "False|(3, VIP)|(1, old)")]
    [InlineData("PatchInitOnly", "False|(3, VIP)|(1, old)|Id,Label")]
    public void ADestinationWithOnlyInitOnlyMembers_IsBuiltNew_AsTheRuntimeMapBuildsIt(string probe, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", probe, true).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", probe, false).Should().Be(expected);
    }

    [Theory]
    [InlineData("MapIntoSettable", "True|(3, VIP)|(3, VIP)")]
    [InlineData("PatchSettable", "True|(3, VIP)|(3, VIP)|Id,Label")]
    public void ADestinationWithOnlySettableMembers_IsFilledInPlace_AsTheRuntimeMapFillsIt(string probe, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", probe, true).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", probe, false).Should().Be(expected);
    }

    [Theory]
    [InlineData("MapIntoMixed", "True|(3, old)|(3, old)")]
    [InlineData("PatchMixed", "True|(3, old)|(3, old)|Id")]
    public void AGeneratedOnlyDestinationWithSettableAndInitOnlyMembers_IsFilledInPlace_KeepingItsInitOnlyMembers(
        string probe, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", probe, false).Should().Be(expected);
    }

    [Theory]
    [InlineData("MapIntoMixedFillingInPlace", "True|(3, old)|(3, old)")]
    [InlineData("PatchMixedFillingInPlace", "True|(3, old)|(3, old)|Id")]
    [InlineData("MapIntoInitOnlyFillingInPlace", "False|(3, VIP)|(1, old)")]
    [InlineData("MapIntoOptionalArgumentFillingInPlace", "True|(3, VIP)|(3, VIP)")]
    [InlineData("MapIntoInternalSetFillingInPlace", "True|(3, old)|(3, old)")]
    [InlineData("MapIntoProtectedInternalSetFillingInPlace", "True|(3, old)|(3, old)")]
    public void ARuntimeMapThatFillsInPlace_GivesTheGeneratedResult(string probe, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", probe, true).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", probe, false).Should().Be(expected);
    }

    [Fact]
    public void AConstructorBuiltParentFilledInPlace_GetsANewConstructorBuiltChild_AsTheRuntimeMapGivesIt()
    {
        const string expected = "True|9|False|(3, VIP)|(1, old)";
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "MapIntoOptionalArgumentParentHoldingAChildFillingInPlace", true).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "MapIntoOptionalArgumentParentHoldingAChildFillingInPlace", false).Should().Be(expected);
    }

    [Fact]
    public void ADestinationWithOnlyInitOnlyMembers_IsBuiltNew_ThroughMiddleware()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "MapIntoInitOnlyThroughMiddleware", false).Should().Be("False|(3, VIP)|(1, old)");
    }

    [Theory]
    [InlineData("MapIntoPrivateSet")]
    [InlineData("MapIntoProtectedSet")]
    [InlineData("MapIntoPrivateProtectedSet")]
    public void ADestinationWhoseOnlyNonInitSetterIsPrivateOrProtectedOrPrivateProtected_IsBuiltNew(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", probe, false).Should().Be("False|(0, VIP)|(0, old)");
    }

    [Theory]
    [InlineData("MapIntoInternalSet")]
    [InlineData("MapIntoProtectedInternalSet")]
    public void ADestinationWithAnInternalOrProtectedInternalSetterAndAnInitOnlyMember_IsFilledInPlace(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", probe, false).Should().Be("True|(3, old)|(3, old)");
    }

    [Fact]
    public void ARuntimeMapOfADestinationWithSettableAndInitOnlyMembers_BuildsANewInstance()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "MapIntoMixed", true).Should().Be("False|(3, VIP)|(1, old)");
    }

    [Fact]
    public void ADestinationWithSettableMembersAndOnlyAnOptionalArgumentConstructor_IsFilledInPlace()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "MapIntoOptionalArgument", false).Should().Be("True|(3, VIP)|(3, VIP)");
    }
}
