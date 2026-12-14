using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>DM001 follows the emitter: a flattened member is mapped, so only an unfed member is reported.</summary>
public class GeneratedFlatteningDiagnosticTests
{
    private const string Source = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public class Customer { public string? Name { get; set; } public int Age { get; set; } public string? Nick { get; set; } }

            public class Src { public Customer? Customer { get; set; } }

            public class Dst
            {
                public string? CustomerName { get; set; }
                public int CustomerAge { get; set; }
                public int CustomerNick { get; set; }
                public string? CustomerEmail { get; set; }
                public int CustomerAgeInYears { get; set; }
            }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }
        }
        """;

    [Fact]
    public void AFlattenedMemberIsNotReported_OnlyTheMembersNoLeafFeeds()
    {
        var messages = GeneratorTestHelper.Dm001Messages(Source);

        messages.Should().HaveCount(3);
        messages.Should().ContainSingle(m => m.Contains("CustomerEmail"), "no Customer member is called Email");
        messages.Should().ContainSingle(m => m.Contains("CustomerNick"), "a string leaf cannot feed a number");
        messages.Should().ContainSingle(m => m.Contains("CustomerAgeInYears"), "a number has no members to walk");
    }
}
