using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Firebreak;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Quacker.Models;

namespace Quacker.Generators;

/// <summary>
/// Records every call site of every method, so a duck typed method can be
/// specialised against the types it is actually called with.
/// </summary>
internal static class CallSites
{
    /// <summary>
    /// One entry per invocation in the compilation.
    /// </summary>
    /// <remarks>
    /// A call Quacker cannot use is not dropped quietly. The stage returns a
    /// <see cref="Result{T}" />, so the failure is reported at the call.
    /// </remarks>
    /// <param name="context">The generator initialization context.</param>
    /// <returns>A provider of the call sites.</returns>
    public static IncrementalValuesProvider<Result<InvocationInfo?>> Register(
        IncrementalGeneratorInitializationContext context
    )
    {
        return context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax,
            static (ctx, token) =>
                Describe((InvocationExpressionSyntax)ctx.Node, ctx.SemanticModel, token)
        );
    }

    private static Result<InvocationInfo?> Describe(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken token
    )
    {
        return FirebreakPipeline.Capture(
            () => Resolve(invocation, model, token),
            invocation,
            QuackerDiagnostics.GeneratorFailure,
            ImmutableArray.Create(invocation.Expression.ToString())
        );
    }

    private static InvocationInfo? Resolve(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken token
    )
    {
        var info = model.GetSymbolInfo(invocation, token);
        var symbol =
            (info.Symbol as IMethodSymbol)
            ?? info.CandidateSymbols.OfType<IMethodSymbol>().FirstOrDefault();

        if (symbol is null)
        {
            return null;
        }

        var definition = symbol.OriginalDefinition;

        // an extension method written as target.Method(...) takes the receiver
        // before the dot, not in the argument list. Written as Type.Method(target,
        // ...), the receiver is an ordinary argument, and everything that follows
        // shifts by one.
        var receiver = ReceiverExpression(invocation);
        var receiverIsInstanceSyntax =
            symbol.IsExtensionMethod
            && receiver is not null
            && model.GetSymbolInfo(receiver, token).Symbol is not ITypeSymbol;

        var receiverType = receiverIsInstanceSyntax
            ? model
                .GetTypeInfo(receiver!, token)
                .Type?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
            : null;

        if (receiverIsInstanceSyntax && receiverType is null)
        {
            // the overload copies the declaring signature, which starts with the
            // receiver. Without a type for it there is nothing to write, so the
            // call gets the squiggle rather than quietly producing no member.
            throw new LocatedFailureException(
                GenerationError.AtFormat(
                    QuackerDiagnostics.CallSiteArgumentHasNoType,
                    invocation,
                    symbol.Name,
                    definition.Parameters[0].Name
                )
            );
        }

        var argumentTypes = invocation
            .ArgumentList.Arguments.Select(argument =>
                model.GetTypeInfo(argument.Expression, token).Type
            )
            .ToImmutableArray();

        var problem = CallSiteProblem(definition, argumentTypes, receiverIsInstanceSyntax ? 1 : 0);

        if (problem is not null)
        {
            // the call cannot be specialised, and silence would leave the author
            // wondering why the member never resolved. The squiggle goes on the
            // call they wrote.
            throw new LocatedFailureException(
                GenerationError.AtFormat(
                    problem.Diagnostic,
                    invocation,
                    symbol.Name,
                    problem.Parameter
                )
            );
        }

        // the compiler has already worked out what each duck typed type parameter
        // is at this call, whether the author wrote it or inferred it. That is the
        // type the generated overload needs, including when the type parameter only
        // shows up inside another type, such as List<T>.
        var duckTypeArguments = new List<DuckTypeArgument>();

        for (var index = 0; index < definition.TypeParameters.Length; index++)
        {
            var parameter = definition.TypeParameters[index];

            if (!DuckTypedMethods.IsDuckTyped(parameter))
            {
                continue;
            }

            var argument = index < symbol.TypeArguments.Length ? symbol.TypeArguments[index] : null;

            if (argument is ITypeParameterSymbol)
            {
                // the call is inside a generic method, so the duck typed slot is
                // still a type parameter. There is no concrete type to write.
                throw new LocatedFailureException(
                    GenerationError.AtFormat(
                        QuackerDiagnostics.CallSitePassesTypeParameter,
                        invocation,
                        symbol.Name,
                        argument.Name
                    )
                );
            }

            if (argument is not null)
            {
                duckTypeArguments.Add(
                    new DuckTypeArgument(
                        parameter.Name,
                        argument.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                    )
                );
            }
        }

        var argumentDisplayTypes = argumentTypes
            .Select(static type =>
                type?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) ?? string.Empty
            )
            .ToImmutableArray();

        return new InvocationInfo(
            DuckTypedMethods.Key(symbol),
            receiverType,
            duckTypeArguments.ToImmutableArray(),
            argumentDisplayTypes
        );
    }

    /// <summary>
    /// The expression the method was called on, or null when the call is written
    /// with the type name. <c>target.Print(1)</c> and <c>target?.Print(1)</c> both
    /// have a receiver; <c>Printer.Print(target, 1)</c> does not.
    /// </summary>
    private static ExpressionSyntax? ReceiverExpression(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is MemberAccessExpressionSyntax memberAccess)
        {
            return memberAccess.Expression;
        }

        if (
            invocation.Expression is MemberBindingExpressionSyntax
            && invocation.Parent is ConditionalAccessExpressionSyntax conditional
        )
        {
            return conditional.Expression;
        }

        return null;
    }

    /// <summary>
    /// Why a call site cannot become an overload, or null when it can. A duck
    /// typed slot filled with a type parameter has no concrete type, and a duck
    /// typed slot filled with a null literal has no type at all. Neither is a
    /// call the author should be left guessing about.
    /// </summary>
    private static CallSiteIssue? CallSiteProblem(
        IMethodSymbol definition,
        ImmutableArray<ITypeSymbol?> argumentTypes,
        int receiverOffset
    )
    {
        for (var index = 0; index < definition.Parameters.Length; index++)
        {
            var parameter = definition.Parameters[index];
            if (
                parameter.Type is not ITypeParameterSymbol typeParameter
                || !DuckTypedMethods.IsDuckTyped(typeParameter)
            )
            {
                continue;
            }

            // for an extension method called with the instance syntax, the
            // receiver sits before the arguments and is checked on its own
            var argument = index - receiverOffset;

            // an argument the author left out is filled by its default value, which
            // is not a duck typed argument at all. There is no concrete type to
            // write, so the call is reported rather than generating a signature
            // with a type parameter in it.
            if (argument >= argumentTypes.Length)
            {
                return new CallSiteIssue(
                    QuackerDiagnostics.CallSiteArgumentHasNoType,
                    parameter.Name
                );
            }

            var argumentType = argumentTypes[argument];

            if (NamesTypeParameter(argumentType))
            {
                // name the type parameter the author wrote, not the duck typed slot
                // it lands in, so the message points at the argument in the call
                var passedName = argumentType is ITypeParameterSymbol passed
                    ? passed.Name
                    : typeParameter.Name;

                return new CallSiteIssue(
                    QuackerDiagnostics.CallSitePassesTypeParameter,
                    passedName
                );
            }

            if (argumentType is null || argumentType.TypeKind == TypeKind.Error)
            {
                return new CallSiteIssue(
                    QuackerDiagnostics.CallSiteArgumentHasNoType,
                    typeParameter.Name
                );
            }
        }

        return null;
    }

    /// <summary>
    /// The diagnostic a call site deserves and the duck typed parameter it is
    /// about.
    /// </summary>
    private sealed record CallSiteIssue(DiagnosticDescriptor Diagnostic, string Parameter);

    private static bool NamesTypeParameter(ITypeSymbol? type)
    {
        if (type is ITypeParameterSymbol)
        {
            return true;
        }

        if (type is INamedTypeSymbol named && named.TypeArguments.Length > 0)
        {
            return named.TypeArguments.Any(NamesTypeParameter);
        }

        return false;
    }
}
