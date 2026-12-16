using Microsoft.CodeAnalysis;

namespace Quacker;

/// <summary>
/// The diagnostics Quacker reports when a duck typed method cannot be
/// specialised.
/// </summary>
/// <remarks>
/// A method that cannot be specialised is never dropped quietly. The squiggle
/// lands on the code that caused it: the declaration when the declaration is the
/// problem, the call when the call is.
/// </remarks>
public static class QuackerDiagnostics
{
    private const string Category = "Quacker";

    /// <summary>
    /// The duck typed type parameter never appears in the parameter list, so no
    /// call site could ever specialise it.
    /// </summary>
    public static readonly DiagnosticDescriptor DuckTypedParameterNotUsed =
        new DiagnosticDescriptor(
            "QUACKER001",
            "Duck typed parameter is not used by any parameter",
            "{0} has no parameter of type {1}, so Quacker has nothing to specialise",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true
        );

    /// <summary>
    /// The method is declared in an interface. An interface has no body to copy
    /// into the generated overload.
    /// </summary>
    public static readonly DiagnosticDescriptor DuckTypedMethodInInterface =
        new DiagnosticDescriptor(
            "QUACKER002",
            "Duck typed method is declared in an interface",
            "{0} is declared in an interface, so Quacker cannot generate an overload for it",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true
        );

    /// <summary>
    /// The method is not declared inside a type, so there is nothing to add the
    /// overload to.
    /// </summary>
    public static readonly DiagnosticDescriptor DuckTypedMethodHasNoDeclaringType =
        new DiagnosticDescriptor(
            "QUACKER003",
            "Duck typed method is not declared in a type",
            "{0} is not declared in a type, so Quacker has nothing to add the overload to",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true
        );

    /// <summary>
    /// The generated overload is added to the declaring type, which is only
    /// legal when that type is declared partial.
    /// </summary>
    public static readonly DiagnosticDescriptor DeclaringTypeIsNotPartial =
        new DiagnosticDescriptor(
            "QUACKER004",
            "Declaring type is not partial",
            "Quacker adds the overload to {0}, which is not declared partial. Mark it partial.",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true
        );

    /// <summary>
    /// A ref, out or in parameter cannot be carried into an overload that takes
    /// a different type.
    /// </summary>
    public static readonly DiagnosticDescriptor DuckTypedMethodHasByReferenceParameter =
        new DiagnosticDescriptor(
            "QUACKER005",
            "Duck typed method has a parameter passed by reference",
            "{0} cannot be specialised because its {1} parameter is passed by reference",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true
        );

    /// <summary>
    /// The generated overload is not generic, so the return type or body cannot
    /// still name the duck typed type parameter.
    /// </summary>
    public static readonly DiagnosticDescriptor DuckTypedParameterOutsideParameters =
        new DiagnosticDescriptor(
            "QUACKER006",
            "Duck typed parameter is used outside the parameters",
            "{0} uses {1} in its return type or body, which a non generic overload cannot reproduce",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true
        );

    /// <summary>
    /// A stage of the generator threw something nobody predicted.
    /// </summary>
    public static readonly DiagnosticDescriptor GeneratorFailure = new DiagnosticDescriptor(
        "QUACKER007",
        "Generator failure",
        "Quacker failed on {0}: {1}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// A call site fills a duck typed parameter with a type parameter, so
    /// there is no concrete type to build an overload from.
    /// </summary>
    public static readonly DiagnosticDescriptor CallSitePassesTypeParameter =
        new DiagnosticDescriptor(
            "QUACKER008",
            "Duck typed call site passes a type parameter",
            "{0} is called with the type parameter {1}, so Quacker has no concrete type to specialise",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true
        );

    /// <summary>
    /// The method has no body, so there is nothing to copy into the generated
    /// overload.
    /// </summary>
    public static readonly DiagnosticDescriptor DuckTypedMethodHasNoBody = new DiagnosticDescriptor(
        "QUACKER011",
        "Duck typed method has no body",
        "{0} has no body, so Quacker has nothing to copy into the overload",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// The method is generic in a type parameter Quacker cannot fill, so the
    /// generated overload would still name a parameter that does not exist.
    /// </summary>
    public static readonly DiagnosticDescriptor DuckTypedMethodHasOtherTypeParameters =
        new DiagnosticDescriptor(
            "QUACKER012",
            "Duck typed method has type parameters Quacker cannot fill",
            "{0} is generic in {1}, which Quacker has no type for, so it cannot generate an overload",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true
        );

    /// <summary>
    /// A hand written overload already has the parameter list Quacker would
    /// generate, so generating it would be a duplicate definition.
    /// </summary>
    public static readonly DiagnosticDescriptor OverloadAlreadyExists = new DiagnosticDescriptor(
        "QUACKER010",
        "The generated overload already exists",
        "{0} already has an overload taking {1}, so Quacker generates nothing for that call site",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// The call site fills a duck typed parameter with something the semantic
    /// model has no type for, such as a null literal. There is no concrete type
    /// to name an overload after.
    /// </summary>
    public static readonly DiagnosticDescriptor CallSiteArgumentHasNoType =
        new DiagnosticDescriptor(
            "QUACKER009",
            "Duck typed call site argument has no type",
            "{0} is called with an argument that has no type for the duck typed parameter {1}, so Quacker has no concrete type to specialise",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true
        );
}
