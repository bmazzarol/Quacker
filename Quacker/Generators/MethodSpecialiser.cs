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

        // Analyse is a Result pipeline now, so its failure is a value. Unwrap
        // throws it back as a LocatedFailureException at this boundary, and
        // Capture turns it into the diagnostic, keeping the located payload.
        return FirebreakPipeline.Capture(
            () => Analyse(keyed, callSites, declaration, cancellationToken).Unwrap(),
            declaration,
            QuackerDiagnostics.GeneratorFailure,
            keyed.Method.Name
        );
    }

    private static Result<DuckTypedOverload> Analyse(
        MethodKeyed keyed,
        ImmutableArray<InvocationInfo> callSites,
        SyntaxNode? declaration,
        CancellationToken cancellationToken
    )
    {
        var method = keyed.Method;

        // The declaration checks are guards over the declaration the stage
        // produced: each keeps the value and fails with the located problem
        // when the method is not the shape Quacker can specialise. A stage
        // that already failed passes through untouched, so a guard never
        // double-reports.
        var declared = FirebreakPipeline
            .Ok(declaration)
            .Guard(decl =>
                decl is not null
                    ? null
                    : GenerationError.Unlocated(
                        QuackerDiagnostics.GeneratorFailure,
                        $"{method.Name} has no declaration to generate from."
                    )
            )
            .Guard(decl =>
                // a local function has no type of its own, so there is nothing
                // to extend with an overload
                method.ContainingSymbol is ITypeSymbol
                    ? null
                    : Failure(
                        QuackerDiagnostics.DuckTypedMethodHasNoDeclaringType,
                        decl,
                        method.Name
                    )
            )
            .Guard(decl =>
                method.ContainingType.TypeKind != TypeKind.Interface
                    ? null
                    : Failure(QuackerDiagnostics.DuckTypedMethodInInterface, decl, method.Name)
            );

        // The query binds the stages: the declaration becomes the method body
        // Quacker copies, the shape checks decide whether the method is one
        // Quacker can specialise, and the call sites produce the overload. An
        // error at any stage short-circuits the rest, exactly as the throwing
        // style did.
        return from body in MethodBodyOf(declared, method)
            from shape in Shape(method, body)
            select BuildOverload(keyed, callSites, shape, cancellationToken);
    }

    /// <summary>
    /// The declaration as the method body Quacker copies. A declaration that
    /// is not a method has nothing to copy, so the stage fails rather than
    /// guessing.
    /// </summary>
    private static Result<MethodDeclarationSyntax> MethodBodyOf(
        Result<SyntaxNode?> declared,
        IMethodSymbol method
    )
    {
        return declared.FlatMap(decl =>
            decl is MethodDeclarationSyntax body
                ? FirebreakPipeline.Ok(body)
                : FirebreakPipeline.Err<MethodDeclarationSyntax>(
                    Failure(QuackerDiagnostics.GeneratorFailure, decl, method.Name)
                )
        );
    }

    /// <summary>
    /// The shape checks, asked all at once. A duck typed parameter no parameter
    /// uses, a parameter passed by reference, a duck typed name outside the
    /// parameter list, a method with no body to copy, and a type parameter
    /// Quacker cannot fill would each stop the specialisation, and the author
    /// sees every one of them rather than one per recompile.
    /// </summary>
    private static Result<MethodDeclarationSyntax> Shape(
        IMethodSymbol method,
        MethodDeclarationSyntax body
    )
    {
        return FirebreakPipeline.Validate(
            body,
            candidate => UnfillableDuckTypedName(method, candidate),
            candidate => ByReferenceParameter(method, candidate),
            candidate => DuckTypedNameOutsideParameters(method, candidate),
            candidate => HasBodyToCopy(method, candidate),
            candidate => UnfilledTypeParameter(method, candidate)
        );
    }

    /// <summary>
    /// The duck typed name no parameter or default value mentions, or null when
    /// every duck typed name is filled. The attribute is on a type parameter no
    /// parameter is exactly that type, so there is nothing a call site could
    /// specialise.
    /// </summary>
    private static GenerationError? UnfillableDuckTypedName(
        IMethodSymbol method,
        MethodDeclarationSyntax body
    )
    {
        var duckTypedNames = DuckTypedNames(method);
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
        }

        var unfillable = duckTypedNames.Where(name => !mentioned.Contains(name)).ToImmutableArray();

        return unfillable.Length == 0
            ? null
            : Failure(
                QuackerDiagnostics.DuckTypedParameterNotUsed,
                body,
                method.Name,
                unfillable[0]
            );
    }

    /// <summary>
    /// A parameter passed by reference, or null when none is. A byref slot has
    /// no type the call site could fill.
    /// </summary>
    private static GenerationError? ByReferenceParameter(
        IMethodSymbol method,
        MethodDeclarationSyntax body
    )
    {
        foreach (var parameter in method.Parameters)
        {
            if (parameter.RefKind != RefKind.None)
            {
                return Failure(
                    QuackerDiagnostics.DuckTypedMethodHasByReferenceParameter,
                    body,
                    method.Name,
                    parameter.Name
                );
            }
        }

        return null;
    }

    /// <summary>
    /// A duck typed name the return type or the body still names, or null when
    /// the name stays inside the parameter list. The generated overload is not
    /// generic, so a name outside the parameters would not compile.
    /// </summary>
    private static GenerationError? DuckTypedNameOutsideParameters(
        IMethodSymbol method,
        MethodDeclarationSyntax body
    )
    {
        var outside = OutsideParameters(method, DuckTypedNames(method), body);

        return outside is null
            ? null
            : Failure(
                QuackerDiagnostics.DuckTypedParameterOutsideParameters,
                body,
                method.Name,
                outside
            );
    }

    /// <summary>
    /// A method with no body to copy, or null when there is one. An abstract or
    /// extern method has nothing to copy, and an overload without a body is not
    /// a member anybody can call.
    /// </summary>
    private static GenerationError? HasBodyToCopy(
        IMethodSymbol method,
        MethodDeclarationSyntax body
    )
    {
        return body.Body is null && body.ExpressionBody is null
            ? Failure(QuackerDiagnostics.DuckTypedMethodHasNoBody, body, method.Name)
            : null;
    }

    /// <summary>
    /// A type parameter Quacker cannot fill, or null when every type parameter
    /// is duck typed. The generated overload is not generic, so a type parameter
    /// left dangling would not compile.
    /// </summary>
    private static GenerationError? UnfilledTypeParameter(
        IMethodSymbol method,
        MethodDeclarationSyntax body
    )
    {
        var duckTypedNames = DuckTypedNames(method);

        var unfilled = method.TypeParameters.FirstOrDefault(parameter =>
            !duckTypedNames.Contains(parameter.Name)
        );

        return unfilled is null
            ? null
            : Failure(
                QuackerDiagnostics.DuckTypedMethodHasOtherTypeParameters,
                body,
                method.Name,
                unfilled.Name
            );
    }

    /// <summary>
    /// The names of the duck typed type parameters of the method.
    /// </summary>
    private static HashSet<string> DuckTypedNames(IMethodSymbol method)
    {
        return new HashSet<string>(
            method
                .TypeParameters.Where(static parameter => IsDuckTyped(parameter))
                .Select(static parameter => parameter.Name),
            StringComparer.Ordinal
        );
    }

    /// <summary>
    /// The overload the call sites produce. Every shape problem is already
    /// behind this stage, so what is left is the work: the headers the
    /// declaring type needs, the usings the file has, and the parameter lists
    /// the call sites ask for, with the conflicts a call site could not fill
    /// reported beside them.
    /// </summary>
    private static DuckTypedOverload BuildOverload(
        MethodKeyed keyed,
        ImmutableArray<InvocationInfo> callSites,
        MethodDeclarationSyntax body,
        CancellationToken cancellationToken
    )
    {
        var method = keyed.Method;
        var duckTypedNames = DuckTypedNames(method);

        // a duck typed type parameter is filled from the parameter that is
        // exactly that type. Where it only appears inside another type, such as
        // List<T>, the type the compiler worked out for the call is used instead.
        var affected = new List<int>();

        for (var index = 0; index < method.Parameters.Length; index++)
        {
            if (
                method.Parameters[index].Type is ITypeParameterSymbol typeParameter
                && duckTypedNames.Contains(typeParameter.Name)
            )
            {
                affected.Add(index);
            }
        }

        var headers = DeclaringTypeHeaders(method, cancellationToken);
        var usings = DeclaringFileUsings(body);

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

    /// <summary>
    /// The located failure a guard or a stage reports, without the exception
    /// wrapper the throwing style needed.
    /// </summary>
    private static GenerationError Failure(
        DiagnosticDescriptor descriptor,
        SyntaxNode? node,
        params string[] messageArgs
    ) => GenerationError.AtFormat(descriptor, node, messageArgs);
}
