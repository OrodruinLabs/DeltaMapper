using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DeltaMapper.SourceGen.Tests.Helpers;

public static class GeneratorTestHelper
{
    /// <summary>Loaded assemblies plus DeltaMapper.Core, which generated code needs.</summary>
    public static IReadOnlyList<MetadataReference> References => BuildReferences();

    /// <summary>Reads every loaded assembly and DeltaMapper.Core from disk into metadata references.</summary>
    private static IReadOnlyList<MetadataReference> BuildReferences()
    {
        // DeltaMapper.Core is for generated code that uses DeltaMapper.Runtime; Expression for runtime-profile lambdas.
        var assemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Append(typeof(Runtime.GeneratedMapRegistry).Assembly)
            .Append(typeof(System.Linq.Expressions.Expression).Assembly)
            .Where(a => !a.IsDynamic && !string.IsNullOrWhiteSpace(a.Location))
            .DistinctBy(a => a.Location);

        return assemblies.Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location)).ToList();
    }

    public static GeneratorDriverRunResult RunGenerator(string source)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(source);

        var compilation = CSharpCompilation.Create(
            "TestAssembly",
            [syntaxTree],
            BuildReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out _);
        return driver.GetRunResult();
    }

    /// <summary>Runs the generator and also returns the output compilation for diagnostic checking.</summary>
    public static (GeneratorDriverRunResult RunResult, Compilation OutputCompilation) RunGeneratorWithCompilation(string source)
        => RunGeneratorWithCompilation([source]);

    /// <summary>Runs the generator over one syntax tree per source, as a project with several files does.</summary>
    public static (GeneratorDriverRunResult RunResult, Compilation OutputCompilation) RunGeneratorWithCompilation(
        IReadOnlyList<string> sources)
    {
        var compilation = CSharpCompilation.Create(
            "TestAssembly",
            sources.Select(source => CSharpSyntaxTree.ParseText(source)),
            BuildReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);
        return (driver.GetRunResult(), outputCompilation);
    }

    /// <summary>Compiles the source with the generator under the parse options and returns every diagnostic.</summary>
    /// <remarks>Parse options reach the generated trees too, so a documentation mode applies to them.</remarks>
    public static IReadOnlyList<Diagnostic> CompileDiagnostics(string source, CSharpParseOptions parseOptions)
    {
        var compilation = CSharpCompilation.Create(
            "TestAssembly",
            [CSharpSyntaxTree.ParseText(source, parseOptions)],
            BuildReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new MapperGenerator().AsSourceGenerator()], parseOptions: parseOptions);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);
        return outputCompilation.GetDiagnostics();
    }

    /// <summary>True when the diagnostic is located in a file the generator emitted.</summary>
    public static bool IsInGeneratedCode(this Diagnostic diagnostic)
        => diagnostic.Location.SourceTree?.FilePath.EndsWith(".g.cs", StringComparison.Ordinal) == true;

    /// <summary>Runs the generator, requires the output to compile, and loads the result in its own context.</summary>
    public static Assembly CompileAndLoad(string source) => CompileAndLoad([source]);

    /// <summary>Runs the generator over one tree per source, requires the output to compile, and loads it.</summary>
    public static Assembly CompileAndLoad(IReadOnlyList<string> sources)
        => Load(RunGeneratorWithCompilation(sources).OutputCompilation);

    /// <summary>Emits the compilation, requires it to succeed, and loads the result in its own context.</summary>
    public static Assembly Load(Compilation outputCompilation)
    {
        using var stream = new MemoryStream();
        var emitResult = outputCompilation.Emit(stream);
        var errors = emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (!emitResult.Success)
            throw new InvalidOperationException(
                $"The generated code does not compile: {string.Join("; ", errors.Select(e => e.ToString()))}");

        stream.Position = 0;
        return new AssemblyLoadContext(name: null, isCollectible: true).LoadFromStream(stream);
    }

    /// <summary>Creates an instance of a public type of the loaded assembly.</summary>
    public static dynamic New(this Assembly assembly, string typeName)
        => Activator.CreateInstance(assembly.GetType(typeName, throwOnError: true)!)!;

    /// <summary>Calls the generated public <c>Map</c> entry point of a profile class.</summary>
    public static dynamic Map(this Assembly assembly, string profileType, string method, object source)
        => (assembly.GetType(profileType, throwOnError: true)!
                .GetMethod(method, BindingFlags.Public | BindingFlags.Static)
            ?? throw new InvalidOperationException($"{profileType} has no public static {method}."))
            .Invoke(null, [source])!;

    /// <summary>Calls a public static method of a type of the loaded assembly with the given arguments.</summary>
    public static T Call<T>(this Assembly assembly, string typeName, string method, params object?[] arguments)
        => (T)(assembly.GetType(typeName, throwOnError: true)!
                .GetMethod(method, BindingFlags.Public | BindingFlags.Static)
            ?? throw new InvalidOperationException($"{typeName} has no public static {method}."))
            .Invoke(null, arguments)!;

    /// <summary>The messages of the DM001 diagnostics the generator reports for the source.</summary>
    public static IReadOnlyList<string> Dm001Messages(string source)
        => RunGenerator(source).Diagnostics
            .Where(d => d.Id == "DM001")
            .Select(d => d.GetMessage())
            .ToList();
}
