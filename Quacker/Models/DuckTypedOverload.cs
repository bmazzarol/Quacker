using Firebreak;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Quacker.Models;

/// <summary>
/// A duck typed method and every signature generated from its call sites.
/// Everything in the record is data, which is what lets the incremental driver
/// cache a method between compilation passes.
/// </summary>
/// <param name="MethodKey">The key the call sites were matched on.</param>
/// <param name="TypeName">Name of the declaring type, for the hint name.</param>
/// <param name="MethodName">Name of the method, for the hint name.</param>
/// <param name="TypeHeaders">The declaring type declarations, outermost first,
/// replayed verbatim so the overload lands inside the right type.</param>
/// <param name="NamespaceName">The namespace to emit. Empty for the global one.</param>
/// <param name="Usings">The using directives of the file the method was written
/// in. The body is replayed word for word, so a name the author wrote as
/// <c>Console</c> needs the import it had in the original file.</param>
/// <param name="Accessibility">The accessibility of the original method.</param>
/// <param name="IsStatic">The method is static.</param>
/// <param name="IsAsync">The method is <c>async</c>, so the generated copy has
/// to be async too or its body will not compile.</param>
/// <param name="IsExtensionMethod">The method is an extension method, so the
/// generated copy needs the <c>this</c> on its first parameter.</param>
/// <param name="ReturnType">The return type, fully qualified.</param>
/// <param name="Parameters">The parameters, in declaration order.</param>
/// <param name="BodyText">The body of the original method, verbatim.</param>
/// <param name="Signatures">The specialised parameter lists.</param>
/// <param name="Warnings">Call sites that produced no overload, with the reason
/// for each.</param>
internal sealed record DuckTypedOverload(
    string MethodKey,
    string TypeName,
    string MethodName,
    EquatableArray<string> TypeHeaders,
    string NamespaceName,
    EquatableArray<string> Usings,
    string Accessibility,
    bool IsStatic,
    bool IsAsync,
    bool IsExtensionMethod,
    string ReturnType,
    EquatableArray<DuckTypedParameter> Parameters,
    string BodyText,
    EquatableArray<OverloadSignature> Signatures,
    EquatableArray<GenerationError> Warnings
);
