using System.Text;

namespace Quacker.Generators;

/// <summary>
/// Writes a display string with the duck typed type parameters replaced by the
/// types the call site supplied.
/// </summary>
/// <remarks>
/// A display string such as <c>List&lt;T&gt;</c> names the parameter, not the
/// type the call passed. The generated copy has to name the concrete type, so
/// the identifier is substituted wherever it stands on its own and left alone
/// inside a longer one - <c>Task</c> is never mistaken for <c>T</c>.
/// </remarks>
internal static class TypeSubstitution
{
    /// <summary>
    /// The display string with every filled name written with its type.
    /// </summary>
    /// <param name="text">The display string to rewrite.</param>
    /// <param name="filled">Each duck typed name and the type that fills it.</param>
    /// <returns>The rewritten display string.</returns>
    /// <remarks>
    /// One pass over the text and one buffer. Rewriting the string once per
    /// filled name would allocate a buffer and an intermediate string for every
    /// name, and a parameter type can name several of them.
    /// </remarks>
    public static string Substitute(
        string text,
        IReadOnlyCollection<(string Name, string Type)> filled
    )
    {
        var builder = new StringBuilder(text.Length);
        var index = 0;

        while (index < text.Length)
        {
            if (!IsIdentifierStart(text[index]))
            {
                builder.Append(text[index]);
                index++;
                continue;
            }

            var end = index;

            while (end < text.Length && IsIdentifierPart(text[end]))
            {
                end++;
            }

            builder.Append(Fill(text.Substring(index, end - index), filled));
            index = end;
        }

        return builder.ToString();
    }

    /// <summary>
    /// The type a filled duck typed name stands for, or the identifier itself
    /// when no fill matches it.
    /// </summary>
    private static string Fill(string token, IReadOnlyCollection<(string Name, string Type)> filled)
    {
        foreach (var (name, type) in filled)
        {
            if (string.Equals(token, name, StringComparison.Ordinal))
            {
                return type;
            }
        }

        return token;
    }

    /// <summary>
    /// Whether a display string contains an identifier on its own. <c>Task</c>
    /// is not a match for <c>T</c>, and <c>List&lt;T&gt;</c> is a match for
    /// <c>T</c>.
    /// </summary>
    /// <param name="text">The display string to search.</param>
    /// <param name="name">The identifier to look for.</param>
    /// <returns>True when the identifier stands on its own somewhere in the text.</returns>
    public static bool Mentions(string text, string name)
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
}
