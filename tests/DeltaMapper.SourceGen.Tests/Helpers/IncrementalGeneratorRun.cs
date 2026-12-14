using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace DeltaMapper.SourceGen.Tests.Helpers;

/// <summary>A step-tracking generator driver: edit the project, run again, read why each step re-ran.</summary>
public sealed class IncrementalGeneratorRun
{
    private readonly List<SyntaxTree> _trees;
    private Compilation _compilation;
    private GeneratorDriver _driver;

    /// <summary>Starts with one syntax tree per source; nothing has run yet.</summary>
    public IncrementalGeneratorRun(params string[] sources)
    {
        _trees = sources.Select(source => CSharpSyntaxTree.ParseText(source)).ToList();
        _compilation = CSharpCompilation.Create(
            "TestAssembly",
            _trees,
            GeneratorTestHelper.References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        _driver = CSharpGeneratorDriver.Create(
            [new MapperGenerator().AsSourceGenerator()],
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
    }

    /// <summary>Runs the generator over the current compilation, reusing what the earlier runs cached.</summary>
    public GeneratorRunResult Run()
    {
        _driver = _driver.RunGenerators(_compilation);
        return _driver.GetRunResult().Results[0];
    }

    /// <summary>Replaces the source of one tree, as an edit in one file does.</summary>
    public void Edit(int treeIndex, string source)
    {
        var edited = CSharpSyntaxTree.ParseText(source);
        _compilation = _compilation.ReplaceSyntaxTree(_trees[treeIndex], edited);
        _trees[treeIndex] = edited;
    }

    /// <summary>The reason each output of the named step was produced; fails when the step is not tracked.</summary>
    public static IReadOnlyList<IncrementalStepRunReason> Reasons(GeneratorRunResult result, string stepName)
        => TrackedOutputs(result, stepName).Select(output => output.Reason).ToList();

    /// <summary>The paths of every Compilation or symbol the named step's outputs hold.</summary>
    public static IReadOnlyList<string> RoslynObjectsHeldBy(GeneratorRunResult result, string stepName)
        => TrackedOutputs(result, stepName)
            .SelectMany((output, index) => FindRoslynObjects(output.Value, $"{stepName}[{index}]", new HashSet<object>(ReferenceEqualityComparer.Instance)))
            .ToList();

    private static IEnumerable<(object Value, IncrementalStepRunReason Reason)> TrackedOutputs(GeneratorRunResult result, string stepName)
    {
        if (!result.TrackedSteps.TryGetValue(stepName, out var steps))
            Assert.Fail($"The generator has no pipeline step tracked as '{stepName}'; tracked steps: {string.Join(", ", result.TrackedSteps.Keys)}.");

        var outputs = steps.SelectMany(step => step.Outputs).ToList();
        Assert.True(outputs.Count > 0, $"The step '{stepName}' produced no output, so there is nothing to check.");
        return outputs;
    }

    private static IEnumerable<string> FindRoslynObjects(object? value, string path, HashSet<object> visited)
    {
        if (value is null) yield break;
        if (value is Compilation or ISymbol)
        {
            yield return $"{path}: {value.GetType().Name}";
            yield break;
        }

        var type = value.GetType();
        if (!IsWalked(type) || (!type.IsValueType && !visited.Add(value))) yield break;

        if (value is Array array)
        {
            var index = 0;
            foreach (var element in array)
                foreach (var found in FindRoslynObjects(element, $"{path}[{index++}]", visited))
                    yield return found;
            yield break;
        }

        for (var current = type; current is not null && current != typeof(object); current = current.BaseType)
            foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                foreach (var found in FindRoslynObjects(field.GetValue(value), $"{path}.{field.Name}", visited))
                    yield return found;
    }

    /// <summary>Walks the generator's own models and the arrays, tuples and collections that carry them.</summary>
    private static bool IsWalked(Type type)
        => type.IsArray
           || type.Assembly == typeof(MapperGenerator).Assembly
           || type.Namespace?.StartsWith("System.Collections", StringComparison.Ordinal) == true
           || type.FullName?.StartsWith("System.ValueTuple", StringComparison.Ordinal) == true;
}
