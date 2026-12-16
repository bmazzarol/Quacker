using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Quacker.Models;

namespace Quacker.Generators;

/// <summary>
/// Finds the methods that carry a duck typed type parameter.
/// </summary>
/// <remarks>
/// A method with two duck typed parameters is found twice, so the stage
/// deduplicates on the method key before the rest of the pipeline runs.
/// </remarks>
internal static class DuckTypedMethods
{
    private const string AttributeMetadataName = "Quacker.DuckTypedAttribute";

    /// <summary>
    /// Whether a type parameter carries the <c>DuckTyped</c> attribute.
    /// </summary>
    /// <param name="parameter">The type parameter to look at.</param>
    /// <returns>True when the parameter is duck typed.</returns>
    public static bool IsDuckTyped(ITypeParameterSymbol parameter)
    {
        return parameter
            .GetAttributes()
            .Any(static attribute =>
                string.Equals(
                    attribute.AttributeClass?.ToDisplayString(
                        SymbolDisplayFormat.FullyQualifiedFormat
                    ),
                    "global::Quacker.DuckTypedAttribute",
                    StringComparison.Ordinal
                )
            );
    }

    /// <summary>
    /// The methods with a <c>DuckTyped</c> type parameter, one entry per method.
    /// </summary>
    /// <param name="context">The generator initialization context.</param>
    /// <returns>A provider of the annotated methods.</returns>
    public static IncrementalValuesProvider<MethodKeyed> Register(
        IncrementalGeneratorInitializationContext context
    )
    {
        return context
            .SyntaxProvider.ForAttributeWithMetadataName(
                AttributeMetadataName,
                static (node, _) => node is TypeParameterSyntax,
                static (ctx, _) =>
                {
                    var typeParameter = (ITypeParameterSymbol)ctx.TargetSymbol;
                    var method = typeParameter.DeclaringMethod;
                    return method is null ? null : new MethodKeyed(method, Key(method));
                }
            )
            .Where(static keyed => keyed is not null)
            .Select(static (keyed, _) => keyed!)
            .Collect()
            .Select(static (keyed, _) => keyed.Distinct().ToArray())
            .SelectMany(static (keyed, _) => keyed);
    }

    /// <summary>
    /// A key that identifies a method across compilations: assembly, type and
    /// name.
    /// </summary>
    /// <remarks>
    /// The key is taken from the definition, not the invocation. A method inside
    /// a generic type reaches the call site already instantiated, and a key built
    /// from that would never match the declaration.
    /// </remarks>
    /// <param name="method">The method to key.</param>
    /// <returns>The method key used to match call sites.</returns>
    public static string Key(IMethodSymbol method)
    {
        var definition = method.OriginalDefinition;

        return $"{definition.ContainingAssembly.Name}::{definition.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}.{definition.Name}";
    }
}
