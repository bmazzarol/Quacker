namespace Quacker.Models;

/// <summary>
/// What a duck typed type parameter is at one call site.
/// </summary>
/// <param name="Name">The name of the type parameter.</param>
/// <param name="Type">The type the compiler worked out for it, fully qualified.
/// Empty when the call has nothing to work out.</param>
internal record DuckTypeArgument(string Name, string Type);
