using System.Collections.Immutable;

namespace Quacker.Models;

/// <summary>
/// One call site of a duck typed method, with everything an overload needs from
/// it.
/// </summary>
/// <param name="MethodKey">The key of the method being called.</param>
/// <param name="ReceiverType">The type the method was called on, when the call
/// is written as <c>target.Method(...)</c>. Null otherwise.</param>
/// <param name="DuckTypeArguments">What the compiler worked out for each duck
/// typed type parameter at this call.</param>
/// <param name="ArgumentTypes">The fully qualified type of each argument. Empty
/// when the argument has no type.</param>
internal record InvocationInfo(
    string MethodKey,
    string? ReceiverType,
    ImmutableArray<DuckTypeArgument> DuckTypeArguments,
    ImmutableArray<string> ArgumentTypes
);
