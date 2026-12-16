using Firebreak;

namespace Quacker.Models;

/// <summary>
/// One parameter list Quacker is going to generate.
/// </summary>
/// <param name="Index">Position of the combination in the method's list, which
/// keeps the hint name unique.</param>
/// <param name="Parameters">The parameters, in declaration order, with the duck
/// typed names already replaced by the types the call site passed.</param>
internal sealed record OverloadSignature(int Index, EquatableArray<ParameterSignature> Parameters);

/// <summary>
/// One parameter of a generated overload.
/// </summary>
/// <param name="Type">The parameter type, fully qualified.</param>
/// <param name="DefaultValue">The default value, verbatim, or null when the
/// parameter has none.</param>
internal sealed record ParameterSignature(string Type, string? DefaultValue);
