using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Firebreak;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Quacker.Models;

namespace Quacker.Generators;

/// <summary>
/// Works out which overloads a duck typed method needs, and refuses to guess
/// when it cannot generate one.
/// </summary>
/// <remarks>
/// The stage returns a <see cref="Result{T}" />. Every reason a method cannot
/// be specialised is a located failure pointing at the declaration the author
/// wrote, rather than a silent skip or an <c>AD0001</c>.
/// </remarks>
internal static class MethodSpecialiser
{
    /// <summary>
    /// The overloads for one duck typed method, or the reason there are none.
    /// </summary>
    /// <param name="keyed">The duck typed method.</param>
    /// <param name="callSites">Every invocation in the compilation.</param>
    /// <param name="cancellationToken">The cancellation token from the driver.</param>
    /// <returns>A <see cref="DuckTypedOverload" /> ready to render.</returns>
    public static Result<DuckTypedOverload> Specialise(
        MethodKeyed keyed,
        ImmutableArray<InvocationInfo> callSites,
        CancellationToken cancellationToken
    )
    {
        var declaration = Declaration(keyed.Method, cancellationToken);

        return FirebreakPipeline.Capture(
            () => Analyse(keyed, callSites, declaration, cancellationToken),
            declaration,
            QuackerDiagnostics.GeneratorFailure,
            ImmutableArray.Create(keyed.Method.Name)
        );
    }

    private static DuckTypedOverload Analyse(
        MethodKeyed keyed,
        ImmutableArray<InvocationInfo> callSites,
        SyntaxNode? declaration,
        CancellationToken cancellationToken
    )
    {
        var method = keyed.Method;

        if (declaration is null)
            throw new LocatedFailureException(
                GenerationError.Unlocated(
                    QuackerDiagnostics.GeneratorFailure,
                    $"{method.Name} has no declaration to generate from."
                )
            );

        if (method.ContainingSymbol is not ITypeSymbol)
        {
            // a local function has no type of its own, so there is nothing to
            // extend with an overload
            throw Fail(
                QuackerDiagnostics.DuckTypedMethodHasNoDeclaringType,
                declaration,
                method.Name
            );
        }

        if (method.ContainingType.TypeKind == TypeKind.Interface)
        {
            throw Fail(QuackerDiagnostics.DuckTypedMethodInInterface, declaration, method.Name);
        }

        if (declaration is not MethodDeclarationSyntax body)
        {
            throw Fail(QuackerDiagnostics.GeneratorFailure, declaration, method.Name);
        }

        var duckTyped = method
            .TypeParameters.Where(static parameter => IsDuckTyped(parameter))
            .ToImmutableArray();

        var duckTypedNames = new HashSet<string>(
            duckTyped.Select(static parameter => parameter.Name),
            StringComparer.Ordinal
        );

        // a duck typed type parameter is filled from the parameter that is
        // exactly that type. Where it only appears inside another type, such as
        // List<T>, the type the compiler worked out for the call is used instead.
        var affected = new List<int>();
        var mentioned = new HashSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < method.Parameters.Length; index++)
        {
            var parameter = method.Parameters[index];
            var display = parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var @default = body.ParameterList.Parameters[index].Default?.Value.ToString();

            foreach (
                var name in duckTypedNames.Where(name =>
                    Mentions(display, name) || Mentions(@default ?? string.Empty, name)
                )
            )
            {
                mentioned.Add(name);
            }

            if (
                parameter.Type is ITypeParameterSymbol typeParameter
                && duckTypedNames.Contains(typeParameter.Name)
            )
            {
                affected.Add(index);
            }
        }

        var unfillable = duckTyped
            .Select(static parameter => parameter.Name)
            .Where(name => !mentioned.Contains(name))
            .ToImmutableArray();

        if (unfillable.Length > 0)
        {
            // the attribute is on a type parameter no parameter is exactly that
            // type, so there is nothing a call site could specialise
            throw Fail(
                QuackerDiagnostics.DuckTypedParameterNotUsed,
                declaration,
                method.Name,
                unfillable[0]
            );
        }

        foreach (var parameter in method.Parameters)
        {
            if (parameter.RefKind != RefKind.None)
            {
                throw Fail(
                    QuackerDiagnostics.DuckTypedMethodHasByReferenceParameter,
                    declaration,
                    method.Name,
                    parameter.Name
                );
            }
        }

        var outside = OutsideParameters(method, duckTypedNames, body);
        if (outside is not null)
        {
            throw Fail(
                QuackerDiagnostics.DuckTypedParameterOutsideParameters,
                declaration,
                method.Name,
                outside
            );
        }

        if (body.Body is null && body.ExpressionBody is null)
        {
            // an abstract or extern method has nothing to copy, and an overload
            // without a body is not a member anybody can call
            throw Fail(QuackerDiagnostics.DuckTypedMethodHasNoBody, declaration, method.Name);
        }

        var unfilled = method.TypeParameters.FirstOrDefault(parameter =>
            !duckTypedNames.Contains(parameter.Name)
        );

        if (unfilled is not null)
        {
            // the generated overload is not generic, so a type parameter Quacker
            // cannot fill would be left dangling in the generated code
            throw Fail(
                QuackerDiagnostics.DuckTypedMethodHasOtherTypeParameters,
                declaration,
                method.Name,
                unfilled.Name
            );
        }

        var headers = DeclaringTypeHeaders(method, cancellationToken);
        var usings = DeclaringFileUsings(declaration);

        var conflicts = new List<GenerationError>();
        var signatures = Signatures(
            method,
            affected,
            duckTypedNames,
            callSites,
            keyed.MethodKey,
            body,
            conflicts
        );

        return new DuckTypedOverload(
            keyed.MethodKey,
            method.ContainingType.Name,
            method.Name,
            headers,
            NamespaceName(method),
            EquatableArray<string>.Create(usings),
            AccessibilityOf(method),
            method.IsStatic,
            method.IsAsync,
            method.IsExtensionMethod,
            method.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            EquatableArray<DuckTypedParameter>.Create(
                method.Parameters.Select(static parameter => new DuckTypedParameter(
                    parameter.Name,
                    parameter.IsParams
                ))
            ),
            Body(body),
            EquatableArray<OverloadSignature>.Create(signatures),
            EquatableArray<GenerationError>.Create(conflicts)
        );
    }

    /// <summary>
    /// The parameter lists the call sites produce, with the originals removed.
    /// </summary>
    private static ImmutableList<OverloadSignature> Signatures(
        IMethodSymbol method,
        IReadOnlyCollection<int> affected,
        IReadOnlyCollection<string> duckTypedNames,
        ImmutableArray<InvocationInfo> callSites,
        string methodKey,
        MethodDeclarationSyntax declaration,
        List<GenerationError> conflicts
    )
    {
        var original = method
            .Parameters.Select(static parameter =>
                parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
            )
            .ToArray();

        var originalKey = string.Join(";", original);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var signatures = new List<OverloadSignature>();

        foreach (var call in callSites)
        {
            if (!string.Equals(call.MethodKey, methodKey, StringComparison.Ordinal))
            {
                continue;
            }

            // an extension method called as target.Method(argument) leaves the
            // receiver out of the argument list. The overload has to put it back
            // where the declaration expects it.
            var offset = method.IsExtensionMethod && call.ReceiverType is not null ? 1 : 0;

            // a params parameter packs several arguments into one parameter, so
            // the argument count does not have to match the declaration
            var packsArguments =
                method.Parameters.Length > 0
                && method.Parameters[method.Parameters.Length - 1].IsParams;

            if (!packsArguments && call.ArgumentTypes.Length + offset > method.Parameters.Length)
            {
                // the call passes more arguments than the declaration has, which
                // is somebody else's problem
                continue;
            }

            // each duck typed parameter takes the type the call passed to it. A
            // type that is not a duck typed parameter is written with those types
            // in place, so List<T> becomes List<int> in the generated copy.
            var types = (string[])original.Clone();
            var filled = new List<(string Name, string Type)>();

            foreach (var index in affected)
            {
                if (index < offset)
                {
                    // CallSites has already reported a receiver it cannot name,
                    // so reaching here means the type is there.
                    if (call.ReceiverType is null)
                    {
                        types = null;
                        break;
                    }

                    types[index] = call.ReceiverType;
                    filled.Add((method.Parameters[index].Type.Name, call.ReceiverType));
                    continue;
                }

                var argument = index - offset;

                if (argument >= call.ArgumentTypes.Length)
                {
                    // the call left a duck typed parameter to its default value,
                    // so there is no concrete type to write. The declaration is
                    // where the author can see why nothing was generated.
                    conflicts.Add(
                        GenerationError.AtFormat(
                            QuackerDiagnostics.CallSiteArgumentHasNoType,
                            declaration,
                            method.Name,
                            method.Parameters[index].Name
                        )
                    );

                    types = null;
                    break;
                }

                var type = call.ArgumentTypes[argument];

                if (string.IsNullOrEmpty(type))
                {
                    types = null;
                    break;
                }

                types[index] = type;
                filled.Add((method.Parameters[index].Type.Name, type));
            }

            if (types is null)
            {
                continue;
            }

            // a duck typed name that is only part of another type, List<T> for
            // example, takes the type the compiler worked out for the call. With
            // nothing to fill it from there is no overload to write.
            foreach (var name in duckTypedNames)
            {
                if (filled.Any(pair => string.Equals(pair.Name, name, StringComparison.Ordinal)))
                {
                    continue;
                }

                var inferred = call.DuckTypeArguments.FirstOrDefault(argument =>
                    string.Equals(argument.Name, name, StringComparison.Ordinal)
                );

                if (inferred is null || string.IsNullOrEmpty(inferred.Type))
                {
                    conflicts.Add(
                        GenerationError.AtFormat(
                            QuackerDiagnostics.CallSiteArgumentHasNoType,
                            declaration,
                            method.Name,
                            name
                        )
                    );

                    types = null;
                    break;
                }

                filled.Add((name, inferred.Type));
            }

            if (types is null)
            {
                continue;
            }

            // every parameter, default value included, is written with the types
            // the call site supplied in place of the duck typed names
            var parameters = new List<ParameterSignature>(types.Length);

            for (var index = 0; index < types.Length; index++)
            {
                parameters.Add(
                    new ParameterSignature(
                        Substitute(types[index], filled),
                        DefaultValue(declaration, index, filled)
                    )
                );
            }

            var key = string.Join(";", parameters.Select(static parameter => parameter.Type));
            if (string.Equals(key, originalKey, StringComparison.Ordinal) || !seen.Add(key))
            {
                continue;
            }

            if (Declared(method, parameters.Select(static parameter => parameter.Type).ToArray()))
            {
                // the call site wants a parameter list the type already has.
                // Emitting it would be a duplicate definition, so the call is
                // reported instead.
                conflicts.Add(
                    GenerationError.AtFormat(
                        QuackerDiagnostics.OverloadAlreadyExists,
                        declaration,
                        method.Name,
                        string.Join(", ", types)
                    )
                );

                continue;
            }

            signatures.Add(
                new OverloadSignature(
                    signatures.Count,
                    EquatableArray<ParameterSignature>.Create(parameters)
                )
            );
        }

        return signatures.ToImmutableList();
    }

    /// <summary>
    /// The text of a parameter default value, or null when there is none.
    /// </summary>
    /// <summary>
    /// The default value of a parameter, with the duck typed names written as the
    /// types the call site supplied. Null when the parameter has no default.
    /// </summary>
    private static string? DefaultValue(
        MethodDeclarationSyntax declaration,
        int index,
        IReadOnlyCollection<(string Name, string Type)> filled
    )
    {
        // the default value is the expression after the equals sign. It can name
        // a duck typed type parameter, so it is written with the call site type
        var value = declaration.ParameterList.Parameters[index].Default?.Value;

        if (value is null)
        {
            return null;
        }

        var text = Substitute(value.ToString(), filled);

        // a duck typed parameter accepts null, so a default of `default` or
        // `null` stays a null default in the copy. Against a concrete reference
        // type that is a null in a non nullable slot, which the compiler warns
        // about. The forgiveness operator says the copy means it.
        return text is "default" or "null" ? text + "!" : text;
    }

    /// <summary>
    /// The duck typed names in a parameter type or default value written with the
    /// types the call site supplied.
    /// </summary>
    private static string Substitute(
        string text,
        IReadOnlyCollection<(string Name, string Type)> filled
    )
    {
        foreach (var (name, type) in filled)
        {
            text = ReplaceToken(text, name, type);
        }

        return text;
    }

    /// <summary>
    /// One identifier in a display string written with the type it was filled
    /// with. Identifiers either side of it are left alone, so Task is never
    /// mistaken for T.
    /// </summary>
    private static string ReplaceToken(string text, string name, string replacement)
    {
        var builder = new StringBuilder(text.Length);
        var index = 0;

        while (index < text.Length)
        {
            if (IsIdentifierStart(text[index]))
            {
                var end = index;

                while (end < text.Length && IsIdentifierPart(text[end]))
                {
                    end++;
                }

                var token = text.Substring(index, end - index);
                builder.Append(
                    string.Equals(token, name, StringComparison.Ordinal) ? replacement : token
                );
                index = end;
                continue;
            }

            builder.Append(text[index]);
            index++;
        }

        return builder.ToString();
    }

    /// <summary>
    /// Whether a display string contains an identifier on its own. Task is not a
    /// match for T, and List&lt;T&gt; is a match for T.
    /// </summary>
    private static bool Mentions(string text, string name)
    {
        var index = text.IndexOf(name, StringComparison.Ordinal);

        while (index >= 0)
        {
            var before = index == 0 ? '\0' : text[index - 1];
            var after = index + name.Length >= text.Length ? '\0' : text[index + name.Length];

            if (!IsIdentifierPart(before) && !IsIdentifierPart(after))
            {
                return true;
            }

            index = text.IndexOf(name, index + 1, StringComparison.Ordinal);
        }

        return false;
    }

    private static bool IsIdentifierStart(char value)
    {
        return char.IsLetter(value) || value == '_';
    }

    private static bool IsIdentifierPart(char value)
    {
        return char.IsLetterOrDigit(value) || value == '_';
    }

    /// <summary>
    /// Whether the declaring type already has a method of the same name taking
    /// exactly these types.
    /// </summary>
    private static bool Declared(IMethodSymbol method, string[] types)
    {
        foreach (var member in method.ContainingType.GetMembers())
        {
            if (member is not IMethodSymbol other)
            {
                continue;
            }

            if (!string.Equals(other.Name, method.Name, StringComparison.Ordinal))
            {
                continue;
            }

            if (other.Parameters.Length != types.Length)
            {
                continue;
            }

            var same = true;

            for (var index = 0; index < other.Parameters.Length; index++)
            {
                if (
                    !string.Equals(
                        other
                            .Parameters[index]
                            .Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                        types[index],
                        StringComparison.Ordinal
                    )
                )
                {
                    same = false;
                    break;
                }
            }

            if (same)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The text of every type the method sits in, outermost first. Each one has
    /// to be partial or the generated declaration is a duplicate.
    /// </summary>
    private static EquatableArray<string> DeclaringTypeHeaders(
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
                throw Fail(QuackerDiagnostics.DeclaringTypeIsNotPartial, blame, type.Name);
            }

            headers.Add(Header(declaration, cancellationToken));
        }

        return EquatableArray<string>.Create(headers);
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

    /// <summary>
    /// The duck typed type parameter has to appear nowhere but the parameters.
    /// A generated overload is not generic, so a body or return type that still
    /// names it would not compile.
    /// </summary>
    private static string? OutsideParameters(
        IMethodSymbol method,
        HashSet<string> duckTypedNames,
        MethodDeclarationSyntax declaration
    )
    {
        if (NamesTypeParameter(method.ReturnType, duckTypedNames))
        {
            return method.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        }

        SyntaxNode? methodBody = declaration.Body is not null
            ? declaration.Body
            : declaration.ExpressionBody?.Expression;

        if (methodBody is null)
        {
            return null;
        }

        return methodBody
            .DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Select(identifier => identifier.Identifier.ValueText)
            .FirstOrDefault(name => duckTypedNames.Contains(name));
    }

    private static bool NamesTypeParameter(ITypeSymbol type, HashSet<string> duckTypedNames)
    {
        if (type is ITypeParameterSymbol parameter)
        {
            return duckTypedNames.Contains(parameter.Name);
        }

        if (type is INamedTypeSymbol named && named.TypeArguments.Length > 0)
        {
            return named.TypeArguments.Any(argument =>
                NamesTypeParameter(argument, duckTypedNames)
            );
        }

        return false;
    }

    private static SyntaxNode? Declaration(
        IMethodSymbol method,
        CancellationToken cancellationToken
    )
    {
        return method.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken);
    }

    private static string Body(MethodDeclarationSyntax declaration)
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

    private static string NamespaceName(IMethodSymbol method)
    {
        var namespaceSymbol = method.ContainingNamespace;

        return namespaceSymbol is null || namespaceSymbol.IsGlobalNamespace
            ? string.Empty
            : namespaceSymbol.ToDisplayString();
    }

    /// <summary>
    /// The using directives of the file the method was written in.
    /// </summary>
    /// <remarks>
    /// The body is replayed word for word, so a name the author wrote as
    /// <c>Console</c> only compiles in the generated copy if the import that
    /// made it resolve is in scope there too.
    /// </remarks>
    private static IEnumerable<string> DeclaringFileUsings(SyntaxNode declaration)
    {
        if (declaration.SyntaxTree.GetRoot() is not CompilationUnitSyntax root)
        {
            return Enumerable.Empty<string>();
        }

        return root
            .Usings.Select(static usingDirective => usingDirective.ToString())
            .Distinct(StringComparer.Ordinal);
    }

    private static string AccessibilityOf(IMethodSymbol method)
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

    private static bool IsDuckTyped(ITypeParameterSymbol parameter)
    {
        return DuckTypedMethods.IsDuckTyped(parameter);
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
