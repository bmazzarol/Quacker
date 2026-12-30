using Firebreak;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Quacker.Generators;

/// <summary>
/// The source of the declaration a duck typed method was written in: the type
/// headers it sits inside, its namespace, its accessibility, the imports of its
/// file, and its body.
/// </summary>
/// <remarks>
/// The generated overload replays its declaring context verbatim, so a name the
/// author wrote only compiles in the copy if the partial types and the imports
/// that made it resolve are there too.
/// </remarks>
internal static class DeclaringSource
{
    /// <summary>
    /// The text of every type the method sits in, outermost first. Each one has
    /// to be partial or the generated declaration is a duplicate.
    /// </summary>
    /// <param name="method">The method being specialised.</param>
    /// <param name="cancellationToken">The cancellation token from the driver.</param>
    /// <returns>One header per declaring type, outermost first.</returns>
    /// <exception cref="LocatedFailureException">
    /// Thrown when a declaring type is not partial.
    /// </exception>
    public static EquatableArray<string> DeclaringTypeHeaders(
        IMethodSymbol method,
        CancellationToken cancellationToken
    )
    {
        var types = new List<ITypeSymbol>();
        var symbol = method.ContainingSymbol;

        while (symbol is ITypeSymbol type)
        {
            types.Add(type);
            symbol = type.ContainingSymbol;
        }

        types.Reverse();

        var headers = new List<string>(types.Count);

        foreach (var type in types)
        {
            var declaration = PartialDeclaration(type, cancellationToken);

            if (declaration is null)
            {
                var blame = type
                    .DeclaringSyntaxReferences.FirstOrDefault()
                    ?.GetSyntax(cancellationToken);
                throw Fail(Diagnostics.DeclaringTypeIsNotPartial, blame, type.Name);
            }

            headers.Add(Header(declaration, cancellationToken));
        }

        return EquatableArray<string>.Create(headers);
    }

    /// <summary>
    /// The namespace the method was written in, empty for the global namespace.
    /// </summary>
    /// <param name="method">The method being specialised.</param>
    /// <returns>The namespace name, or an empty string.</returns>
    public static string NamespaceName(IMethodSymbol method)
    {
        var namespaceSymbol = method.ContainingNamespace;

        return namespaceSymbol is null || namespaceSymbol.IsGlobalNamespace
            ? string.Empty
            : namespaceSymbol.ToDisplayString();
    }

    /// <summary>
    /// The using directives of the file the method was written in.
    /// </summary>
    /// <param name="declaration">The declaration to read the file from.</param>
    /// <returns>The imports of that file, in source order and without repeats.</returns>
    /// <remarks>
    /// The body is replayed word for word, so a name the author wrote as
    /// <c>Console</c> only compiles in the generated copy if the import that
    /// made it resolve is in scope there too.
    /// </remarks>
    public static IEnumerable<string> DeclaringFileUsings(SyntaxNode declaration)
    {
        if (declaration.SyntaxTree.GetRoot() is not CompilationUnitSyntax root)
        {
            return Enumerable.Empty<string>();
        }

        return root
            .Usings.Select(static usingDirective => usingDirective.ToString())
            .Distinct(StringComparer.Ordinal);
    }

    /// <summary>
    /// The accessibility keyword the generated overload has to carry.
    /// </summary>
    /// <param name="method">The method being specialised.</param>
    /// <returns>The keyword, or an empty string when there is none.</returns>
    public static string AccessibilityOf(IMethodSymbol method)
    {
        return method.DeclaredAccessibility switch
        {
            Accessibility.Public => "public",
            Accessibility.Internal => "internal",
            Accessibility.Private => "private",
            Accessibility.Protected => "protected",
            Accessibility.ProtectedOrInternal => "protected internal",
            Accessibility.ProtectedAndInternal => "private protected",
            _ => string.Empty,
        };
    }

    /// <summary>
    /// The body of the declaration as the text the generated overload copies.
    /// </summary>
    /// <param name="declaration">The method declaration.</param>
    /// <returns>The body text, braces included.</returns>
    public static string Body(MethodDeclarationSyntax declaration)
    {
        if (declaration.Body is not null)
        {
            return declaration.Body.ToFullString();
        }

        // an expression body becomes a block so the generated method reads like
        // the one it was copied from
        var expression = declaration.ExpressionBody?.Expression.ToString() ?? string.Empty;

        return string.Equals(declaration.ReturnType.ToString(), "void", StringComparison.Ordinal)
            ? $" {{ {expression}; }}"
            : $" {{ return {expression}; }}";
    }

    private static TypeDeclarationSyntax? PartialDeclaration(
        ITypeSymbol type,
        CancellationToken cancellationToken
    )
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (
                reference.GetSyntax(cancellationToken) is TypeDeclarationSyntax declaration
                && declaration.Modifiers.Any(SyntaxKind.PartialKeyword)
            )
            {
                return declaration;
            }
        }

        return null;
    }

    private static string Header(TypeDeclarationSyntax type, CancellationToken cancellationToken)
    {
        var text = type.SyntaxTree.GetText(cancellationToken);
        var start = type.GetFirstToken(includeZeroWidth: true).FullSpan.Start;
        var end = type.OpenBraceToken.Span.End;

        return text.ToString(new TextSpan(start, end - start));
    }

    private static LocatedFailureException Fail(
        DiagnosticDescriptor descriptor,
        SyntaxNode? node,
        params string[] messageArgs
    )
    {
        return new LocatedFailureException(GenerationError.AtFormat(descriptor, node, messageArgs));
    }
}
