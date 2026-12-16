using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Quacker.Tests.Extensions;

namespace Quacker.Tests;

/// <summary>
/// What Quacker says when a duck typed method cannot be specialised. Every
/// diagnostic is located where the author can fix it: the declaration when the
/// declaration is the problem, the call site when the call is.
/// </summary>
public sealed class DiagnosticTests
{
    private static bool Is(string id, Diagnostic diagnostic)
    {
        return diagnostic.Id.Equals(id, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A duck typed parameter no parameter uses is reported")]
    public void DuckTypedParameterNotUsed()
    {
        var source = """
            using Quacker;

            public static partial class Saver
            {
                public static void Save<[DuckTyped] T>(string thing)
                {
                    thing.ToString();
                }
            }
            """;

        var diagnostics = source.Diagnostics([]);

        var diagnostic = diagnostics.FirstOrDefault(d => Is("QUACKER001", d));

        Assert.NotNull(diagnostic);
        Assert.NotEqual(Location.None, diagnostic.Location);
        Assert.Contains(
            "Save",
            source[diagnostic.Location.SourceSpan.Start..diagnostic.Location.SourceSpan.End],
            StringComparison.Ordinal
        );
    }

    [Fact(DisplayName = "A duck typed method in an interface is reported")]
    public void DuckTypedMethodInInterface()
    {
        var diagnostics = """
            using Quacker;

            public interface ISaver
            {
                void Save<[DuckTyped] T>(T thing);
            }
            """.Diagnostics([]);

        var diagnostic = diagnostics.FirstOrDefault(d => Is("QUACKER002", d));

        Assert.NotNull(diagnostic);
        Assert.NotEqual(Location.None, diagnostic.Location);
    }

    [Fact(DisplayName = "A duck typed method inside another method is reported")]
    public void DuckTypedMethodOutsideAType()
    {
        var diagnostics = """
            using Quacker;

            public static partial class Saver
            {
                public static void Outer()
                {
                    void Inner<[DuckTyped] T>(T thing)
                    {
                        thing.ToString();
                    }

                    Inner(1);
                }
            }
            """.Diagnostics([]);

        var diagnostic = diagnostics.FirstOrDefault(d => Is("QUACKER003", d));

        Assert.NotNull(diagnostic);
        Assert.NotEqual(Location.None, diagnostic.Location);
    }

    [Fact(DisplayName = "A declaring type that is not partial is reported")]
    public void DeclaringTypeIsNotPartial()
    {
        var diagnostics = """
            using Quacker;

            public class Saver
            {
                public static void Save<[DuckTyped] T>(T thing)
                {
                    thing.ToString();
                }
            }
            """.Diagnostics([]);

        var diagnostic = diagnostics.FirstOrDefault(d => Is("QUACKER004", d));

        Assert.NotNull(diagnostic);
        Assert.NotEqual(Location.None, diagnostic.Location);
    }

    [Fact(DisplayName = "A parameter passed by reference is reported")]
    public void ParameterPassedByReference()
    {
        var diagnostics = """
            using Quacker;

            public static partial class Saver
            {
                public static void Save<[DuckTyped] T>(T thing, out int count)
                {
                    count = 1;
                    thing.ToString();
                }
            }
            """.Diagnostics([]);

        var diagnostic = diagnostics.FirstOrDefault(d => Is("QUACKER005", d));

        Assert.NotNull(diagnostic);
        Assert.NotEqual(Location.None, diagnostic.Location);
    }

    [Fact(DisplayName = "A duck typed parameter in the return type is reported")]
    public void DuckTypedParameterInReturnType()
    {
        var diagnostics = """
            using Quacker;

            public static partial class Saver
            {
                public static T Clone<[DuckTyped] T>(T thing)
                {
                    return thing;
                }
            }
            """.Diagnostics([]);

        var diagnostic = diagnostics.FirstOrDefault(d => Is("QUACKER006", d));

        Assert.NotNull(diagnostic);
        Assert.Contains(
            "return type",
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal
        );
    }

    [Fact(DisplayName = "A duck typed parameter in the body is reported")]
    public void DuckTypedParameterInBody()
    {
        var diagnostics = """
            using Quacker;

            public static partial class Saver
            {
                public static void Save<[DuckTyped] T>(T thing)
                {
                    T copy = thing;
                    copy.ToString();
                }
            }
            """.Diagnostics([]);

        var diagnostic = diagnostics.FirstOrDefault(d => Is("QUACKER006", d));

        Assert.NotNull(diagnostic);
        Assert.Contains(
            "body",
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal
        );
    }

    [Fact(DisplayName = "Nothing is reported for a method Quacker can specialise")]
    public void ValidMethodReportsNothing()
    {
        var diagnostics = """
            using Quacker;

            public static partial class Saver
            {
                public static void Save<[DuckTyped] T>(T thing)
                {
                    thing.ToString();
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    Saver.Save(1);
                    Saver.Save("two");
                }
            }
            """.Diagnostics([]);

        Assert.DoesNotContain(diagnostics, d => Is("AD0001", d));
        Assert.DoesNotContain(
            diagnostics,
            d => d.Id.StartsWith("QUACKER", StringComparison.Ordinal)
        );
    }

    [Fact(DisplayName = "A call site that passes a type parameter is reported")]
    public void CallSitePassesATypeParameter()
    {
        var source = """
            using Quacker;

            public static partial class Saver
            {
                public static void Save<[DuckTyped] T>(T thing)
                {
                    thing.ToString();
                }
            }

            public static partial class Wrapper
            {
                public static void Wrap<U>(U value)
                {
                    Saver.Save(value);
                }
            }
            """;

        var diagnostics = source.Diagnostics([]);

        File.WriteAllText(
            "/tmp/quacker-diagnostics.txt",
            string.Join(
                "\n",
                diagnostics.Select(d => $"{d.Id}: {d.GetMessage(CultureInfo.InvariantCulture)}")
            )
        );

        var diagnostic = diagnostics.FirstOrDefault(d => Is("QUACKER008", d));

        Assert.NotNull(diagnostic);
        Assert.Contains(
            "Saver.Save(value)",
            source[diagnostic.Location.SourceSpan.Start..diagnostic.Location.SourceSpan.End],
            StringComparison.Ordinal
        );

        // the generic method is still there, so the call is not broken
        Assert.DoesNotContain(
            diagnostics,
            diagnostic2 =>
                diagnostic2.Id.StartsWith("QUACKER", StringComparison.Ordinal)
                && !Is("QUACKER008", diagnostic2)
        );
    }

    [Fact(
        DisplayName = "A duck typed parameter inside another type in a generic method is reported"
    )]
    public void DuckTypedParameterInsideAnotherTypeOfAGenericMethod()
    {
        var source = """
            using Quacker;
            using System.Collections.Generic;

            public static partial class Counter
            {
                public static int Count<[DuckTyped] T>(List<T> items)
                {
                    return items.Count;
                }
            }

            public static class Program
            {
                public static void Wrap<U>(U value)
                {
                    _ = Counter.Count(new List<U>());
                }
            }
            """;

        var diagnostics = source.Diagnostics([]);

        var diagnostic = diagnostics.FirstOrDefault(static d => Is("QUACKER008", d));

        Assert.NotNull(diagnostic);
        Assert.Contains(
            "Counter.Count",
            source[diagnostic.Location.SourceSpan.Start..diagnostic.Location.SourceSpan.End],
            StringComparison.Ordinal
        );
    }

    [Fact(DisplayName = "A duck typed call site with an untyped argument is reported")]
    public void UntypedArgumentAtCallSite()
    {
        var source = """
            using Quacker;

            public static partial class Saver
            {
                public static void Save<[DuckTyped] T>(T thing)
                {
                    thing.ToString();
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    Saver.Save(null);
                }
            }
            """;

        var diagnostic = source.Diagnostics([]).FirstOrDefault(static d => Is("QUACKER009", d));

        Assert.NotNull(diagnostic);
        Assert.Equal(
            "Save is called with an argument that has no type for the duck typed parameter T, so Quacker has no concrete type to specialise",
            diagnostic!.GetMessage(CultureInfo.InvariantCulture)
        );
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        // the warning has to land on the call, not on the method declaration.
        var line = diagnostic!.Location.GetLineSpan().StartLinePosition.Line;
        var lineOfCode = source.Split('\n')[line].Trim();

        Assert.Equal("Saver.Save(null);", lineOfCode);

        // the call is dropped instead of generating an overload named after a type
        // that does not exist.
        Assert.Empty(source.Generated([]));
    }

    [Fact(DisplayName = "A call site that duplicates an existing overload is reported")]
    public void CallSiteDuplicatesExistingOverload()
    {
        var source = """
            using Quacker;

            public static partial class Saver
            {
                public static void Save<[DuckTyped] T>(T thing)
                {
                    thing.ToString();
                }

                public static void Save(int thing)
                {
                    thing.ToString();
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    Saver.Save(1);
                    Saver.Save("text");
                }
            }
            """;

        var diagnostics = source.Diagnostics([]);
        var diagnostic = diagnostics.FirstOrDefault(static d => Is("QUACKER010", d));

        Assert.NotNull(diagnostic);
        Assert.Equal(
            "Save already has an overload taking int, so Quacker generates nothing for that call site",
            diagnostic!.GetMessage(CultureInfo.InvariantCulture)
        );

        // the string call site still gets its overload, and the compilation is
        // free of the duplicate definition the generator would have written.
        var generated = source.Generated([]);
        Assert.Single(generated);
        Assert.Contains("string thing", generated[0], StringComparison.Ordinal);
        Assert.Empty(source.CompilationErrors([]));
    }

    [Fact(DisplayName = "A duck typed method with no body is reported")]
    public void DuckTypedMethodWithNoBody()
    {
        var source = """
            using Quacker;

            public static partial class Saver
            {
                public static extern void Save<[DuckTyped] T>(T thing);
            }
            """;

        var diagnostic = source.Diagnostics([]).FirstOrDefault(static d => Is("QUACKER011", d));

        Assert.NotNull(diagnostic);
        Assert.Contains(
            "Save",
            source[diagnostic!.Location.SourceSpan.Start..diagnostic.Location.SourceSpan.End],
            StringComparison.Ordinal
        );
    }

    [Fact(DisplayName = "A duck typed method generic in another type parameter is reported")]
    public void DuckTypedMethodHasTypeParametersQuackerCannotFill()
    {
        var source = """
            using Quacker;

            public static partial class Saver
            {
                public static void Save<[DuckTyped] T, U>(T thing, U other)
                {
                    thing.ToString();
                    other.ToString();
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    Saver.Save(1, "two");
                }
            }
            """;

        var diagnostic = source.Diagnostics([]).FirstOrDefault(static d => Is("QUACKER012", d));

        Assert.NotNull(diagnostic);
        Assert.Contains(
            "Save",
            source[diagnostic!.Location.SourceSpan.Start..diagnostic.Location.SourceSpan.End],
            StringComparison.Ordinal
        );
    }
}
