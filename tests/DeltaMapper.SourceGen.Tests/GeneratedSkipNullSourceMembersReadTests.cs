using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>[SkipNullSourceMembers] over the other ways a source is read: renamed, converted, chained.</summary>
public class GeneratedSkipNullSourceMembersReadTests
{
    private const string Source = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public enum Level { Low, High }
            public enum Tier { Low, High }
            public struct Holder { public string? Name { get; set; } }
            public class Customer { public int Id { get; set; } }

            public class Src
            {
                public string? Caption { get; set; }
                public Level? Grade { get; set; }
                public Holder? Link { get; set; }
                public Customer? Customer { get; set; }
                public string? Nick { get; set; }
            }

            public class Dst
            {
                public string? Title { get; set; } = "seed";
                public Tier Grade { get; set; } = Tier.High;
                public string? LinkName { get; set; } = "seed";
                public int CustomerId { get; set; } = 5;
                public string? Nick { get; set; } = "seed";
            }

            [GenerateMap(typeof(Src), typeof(Dst))]
            [MapMember(typeof(Src), typeof(Dst), "Title", "Caption")]
            [SkipNullSourceMembers(typeof(Src), typeof(Dst), AllowNull = new[] { "nick" })]
            public partial class P { }

            public static class Probe
            {
                public static string Map(bool filled)
                {
                    var src = filled
                        ? new Src { Caption = "cap", Grade = Level.Low, Link = new Holder { Name = "h" }, Customer = new Customer { Id = 9 }, Nick = "n" }
                        : new Src();
                    var d = P.MapSrcToDst(src);
                    return $"{d.Title}|{d.Grade}|{d.LinkName}|{d.CustomerId}|{d.Nick ?? "null"}";
                }
            }
        }
        """;

    [Theory]
    [InlineData(true, "cap|Low|h|9|n")]
    [InlineData(false, "seed|High|seed|5|null")]
    public void ANullSource_KeepsTheMember_WhateverReadsIt_ExceptAnAllowedName(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "Map", filled).Should().Be(expected);
    }
}
