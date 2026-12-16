using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Quacker.Tests.Extensions;

public sealed class TestAdditionalFile(string path, SourceText text) : AdditionalText
{
    public override string Path => path;

    public override SourceText GetText(CancellationToken cancellationToken = default)
    {
        return text;
    }
}

public static class GeneratorDriverExtensions
{
    private static CSharpCompilation Compilation(string? source)
    {
        return CSharpCompilation.Create(
            "name",
            source != null ? [CSharpSyntaxTree.ParseText(source)] : [],
            [
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(DuckTypedAttribute).Assembly.Location),
            ],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
    }

    private static CSharpGeneratorDriver NewDriver()
    {
        return CSharpGeneratorDriver.Create(new SourceGenerator());
    }

    private static GeneratorDriver Driver(ImmutableArray<AdditionalText> additionalTexts)
    {
        return NewDriver().AddAdditionalTexts(additionalTexts);
    }

    internal static GeneratorDriver BuildDriver(
        this string? source,
        ImmutableArray<AdditionalText> additionalTexts,
        Func<CSharpGeneratorDriver, GeneratorDriver>? configure = null
    )
    {
        var created = NewDriver();
        var driver = configure?.Invoke(created) ?? created;
        return driver.AddAdditionalTexts(additionalTexts).RunGenerators(Compilation(source));
    }

    /// <summary>
    /// Runs the generator and returns what it reported. The driver is run
    /// against its own compilation, otherwise Roslyn looks for a syntax tree it
    /// has never seen.
    /// </summary>
    internal static ImmutableArray<Diagnostic> Diagnostics(
        this string source,
        ImmutableArray<AdditionalText> additionalTexts
    )
    {
        Driver(additionalTexts)
            .RunGeneratorsAndUpdateCompilation(Compilation(source), out _, out var diagnostics);

        return diagnostics;
    }

    /// <summary>
    /// Runs the generator and returns the source it produced, one string per
    /// hint name.
    /// </summary>
    internal static ImmutableList<string> Generated(
        this string source,
        ImmutableArray<AdditionalText> additionalTexts
    )
    {
        Driver(additionalTexts)
            .RunGeneratorsAndUpdateCompilation(Compilation(source), out var compilation, out _);

        // the attribute is support code, not a specialisation of a call site
        return compilation
            .SyntaxTrees.Skip(1)
            .Select(static tree => tree.ToString())
            .Where(static text => !text.Contains("DuckTypedAttribute", StringComparison.Ordinal))
            .ToImmutableList();
    }

    internal static SettingsTask IgnoreStandardSupportCode(this SettingsTask settings)
    {
        return settings.IgnoreGeneratedResult(x => x.HintName is "DuckTypedAttribute.g.cs");
    }

    /// <summary>
    /// Runs the generator and returns the errors the resulting compilation has,
    /// which is the check that the generated overloads are valid C#.
    /// </summary>
    internal static ImmutableArray<Diagnostic> CompilationErrors(
        this string source,
        ImmutableArray<AdditionalText> additionalTexts
    )
    {
        Driver(additionalTexts)
            .RunGeneratorsAndUpdateCompilation(Compilation(source), out var generated, out _);

        return ((CSharpCompilation)generated)
            .GetDiagnostics()
            .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToImmutableArray();
    }
}
