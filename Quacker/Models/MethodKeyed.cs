using Microsoft.CodeAnalysis;

namespace Quacker.Models;

/// <summary>
/// A method the <c>DuckTyped</c> attribute found, keyed by something the
/// incremental driver can compare.
/// </summary>
/// <param name="Method">The method the attribute was written on.</param>
/// <param name="MethodKey">Assembly, type and name of the method.</param>
internal record MethodKeyed(IMethodSymbol Method, string MethodKey)
{
    public virtual bool Equals(MethodKeyed? other)
    {
        if (other is null)
        {
            return false;
        }

        return ReferenceEquals(this, other)
            || string.Equals(MethodKey, other.MethodKey, StringComparison.Ordinal);
    }

    public override int GetHashCode()
    {
        return StringComparer.Ordinal.GetHashCode(MethodKey);
    }
}
