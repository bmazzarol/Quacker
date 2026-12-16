namespace Quacker.Models;

/// <summary>
/// A parameter of a duck typed method, captured as data so the render stage
/// never has to touch a symbol.
/// </summary>
/// <param name="Name">The parameter name.</param>
/// <param name="IsParams">The parameter is the <c>params</c> parameter.</param>
internal sealed record DuckTypedParameter(string Name, bool IsParams);
