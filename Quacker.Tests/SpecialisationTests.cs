using System.Linq;
using Quacker.Tests.Extensions;

namespace Quacker.Tests;

/// <summary>
/// What Quacker generates for the call sites it can see.
/// </summary>
public sealed class SpecialisationTests
{
    [Fact(DisplayName = "Each distinct call site gets its own overload")]
    public void DistinctCallSitesGenerateOverloads()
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
                    Saver.Save(1);
                    Saver.Save("two");
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.Contains(
            generated,
            text => text.Contains("Save(int thing)", StringComparison.Ordinal)
        );
        Assert.Contains(
            generated,
            text => text.Contains("Save(string thing)", StringComparison.Ordinal)
        );
    }

    [Fact(DisplayName = "The same call site twice generates one overload")]
    public void RepeatedCallSitesGenerateOneOverload()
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
                    Saver.Save(1);
                    Saver.Save(2);
                    Saver.Save(3);
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Single(generated);
        Assert.Contains("Save(int thing)", generated[0], StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Explicit type arguments count as a call site")]
    public void ExplicitTypeArgumentsGenerateOverloads()
    {
        var source = """
            using Quacker;

            public class Widget
            {
            }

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
                    Saver.Save<Widget>(new Widget());
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Single(generated);
        Assert.Contains("Save(global::Widget thing)", generated[0], StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Two duck typed parameters generate every combination")]
    public void TwoDuckTypedParametersGenerateCombinations()
    {
        var source = """
            using Quacker;

            public static partial class Saver
            {
                public static void Save<[DuckTyped] T, [DuckTyped] U>(T thing, U other)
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
                    Saver.Save("one", 2);
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.Contains(
            generated,
            text => text.Contains("Save(int thing, string other)", StringComparison.Ordinal)
        );
        Assert.Contains(
            generated,
            text => text.Contains("Save(string thing, int other)", StringComparison.Ordinal)
        );
    }

    [Fact(DisplayName = "An overload is written inside the type that declares it")]
    public void NestedTypesGenerateInPlace()
    {
        var source = """
            using Quacker;

            public static partial class Outer
            {
                public static partial class Inner
                {
                    public static void Save<[DuckTyped] T>(T thing)
                    {
                        thing.ToString();
                    }
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    Outer.Inner.Save(1);
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Single(generated);

        var text = generated[0];
        Assert.Contains("public static partial class Outer", text, StringComparison.Ordinal);
        Assert.Contains("public static partial class Inner", text, StringComparison.Ordinal);
        Assert.Contains("Save(int thing)", text, StringComparison.Ordinal);

        // the method sits two levels down, so its braces line up with them
        Assert.Contains(
            "        public static void Save(int thing)",
            text,
            StringComparison.Ordinal
        );
    }

    [Fact(DisplayName = "An internal method keeps its accessibility")]
    public void OverloadsKeepAccessibility()
    {
        var source = """
            using Quacker;

            internal static partial class Saver
            {
                private static void Save<[DuckTyped] T>(T thing)
                {
                    thing.ToString();
                }

                public static void Main()
                {
                    Save(1);
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Single(generated);
        Assert.Contains(
            "private static void Save(int thing)",
            generated[0],
            StringComparison.Ordinal
        );
    }

    [Fact(DisplayName = "An instance method is specialised in its own type")]
    public void InstanceMethod()
    {
        var source = """
            using Quacker;

            public partial class Bag
            {
                public void Add<[DuckTyped] T>(T item)
                {
                    item.ToString();
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    var bag = new Bag();
                    bag.Add(1);
                    bag.Add("two");
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.Contains("public void Add(int item)", generated[0], StringComparison.Ordinal);
        Assert.Contains("public void Add(string item)", generated[1], StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Two duck typed parameters produce every combination")]
    public void TwoDuckTypedParameters()
    {
        var source = """
            using Quacker;

            public static partial class Pair
            {
                public static void Combine<[DuckTyped] A, [DuckTyped] B>(A first, B second)
                {
                    first.ToString();
                    second.ToString();
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    Pair.Combine(1, "two");
                    Pair.Combine(1, "two");
                    Pair.Combine(3L, 'c');
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.Contains(
            "public static void Combine(int first, string second)",
            generated[0],
            StringComparison.Ordinal
        );
        Assert.Contains(
            "public static void Combine(long first, char second)",
            generated[1],
            StringComparison.Ordinal
        );
    }

    [Fact(DisplayName = "The generated overloads compile")]
    public void GeneratedOverloadsCompile()
    {
        var source = """
            using Quacker;

            public partial class Bag
            {
                private int _count;

                public void Add<[DuckTyped] T>(T item, string label)
                {
                    _count++;
                    item.ToString();
                    var length = _ = label.Length;
                    _ = length;
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    var bag = new Bag();
                    bag.Add(1, "one");
                    bag.Add("two", "second");
                }
            }
            """;

        Assert.Empty(source.CompilationErrors([]));
    }

    [Fact(DisplayName = "An extension method is specialised with this")]
    public void ExtensionMethodIsSpecialised()
    {
        var source = """
            using Quacker;

            public static partial class Printer
            {
                public static void Print<[DuckTyped] T>(this object target, T value)
                {
                    _ = target.ToString();
                    _ = value.ToString();
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    new object().Print(1);
                    new object().Print("text");
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.Contains(
            "public static void Print(this object target, int value)",
            generated[0],
            StringComparison.Ordinal
        );
        Assert.Contains(
            "public static void Print(this object target, string value)",
            generated[1],
            StringComparison.Ordinal
        );
        Assert.Empty(source.CompilationErrors([]));
    }

    [Fact(DisplayName = "A method with default arguments is specialised")]
    public void DefaultArgumentsAreSpecialised()
    {
        var source = """
            using Quacker;

            public static partial class Saver
            {
                public static void Save<[DuckTyped] T>(T thing, string label = "none")
                {
                    thing.ToString();
                    _ = label.Length;
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    Saver.Save(1);
                    Saver.Save("two", "second");
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.Contains(
            "public static void Save(int thing, string label",
            generated[0],
            StringComparison.Ordinal
        );
        Assert.Empty(source.CompilationErrors([]));
    }

    [Fact(DisplayName = "An extension method keeps its default argument")]
    public void ExtensionMethodKeepsDefaultArgument()
    {
        var source = """
            using Quacker;

            public static partial class Printer
            {
                public static void Show<[DuckTyped] T>(this T target, string label = "item")
                {
                    _ = target.ToString();
                    _ = label.Length;
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    42.Show();
                    "text".Show("label");
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.Contains(
            "public static void Show(this int target, string label = \"item\")",
            generated[0],
            StringComparison.Ordinal
        );
        Assert.Contains(
            "public static void Show(this string target, string label = \"item\")",
            generated[1],
            StringComparison.Ordinal
        );
        Assert.Empty(source.CompilationErrors([]));
    }

    [Fact(DisplayName = "An extension method written with the type name fills the receiver")]
    public void ExtensionMethodCalledByTypeName()
    {
        var source = """
            using Quacker;

            public static partial class Printer
            {
                public static void Show<[DuckTyped] T>(this T target)
                {
                    _ = target.ToString();
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    Printer.Show(42);
                    Printer.Show("text");
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.Contains(
            "public static void Show(this int target)",
            generated[0],
            StringComparison.Ordinal
        );
        Assert.Contains(
            "public static void Show(this string target)",
            generated[1],
            StringComparison.Ordinal
        );
        Assert.Empty(source.CompilationErrors([]));
    }

    [Fact(DisplayName = "A duck typed type parameter inside another type is specialised")]
    public void DuckTypedTypeParameterInsideAnotherType()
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
                public static void Main()
                {
                    _ = Counter.Count(new List<int>());
                    _ = Counter.Count(new List<string>());
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.Contains(
            "public static int Count(global::System.Collections.Generic.List<int> items)",
            generated[0],
            StringComparison.Ordinal
        );
        Assert.Empty(source.CompilationErrors([]));
    }

    [Fact(DisplayName = "A params parameter is specialised")]
    public void ParamsParameterIsSpecialised()
    {
        var source = """
            using Quacker;

            public static partial class Printer
            {
                public static int Print<[DuckTyped] T>(params T[] items)
                {
                    return items.Length;
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    _ = Printer.Print(1, 2);
                    _ = Printer.Print("a", "b");
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.Contains(
            generated,
            text => text.Contains("Print(params int[] items)", StringComparison.Ordinal)
        );
        Assert.Contains(
            generated,
            text => text.Contains("Print(params string[] items)", StringComparison.Ordinal)
        );
        Assert.Empty(source.CompilationErrors([]));
    }

    [Fact(DisplayName = "The generated overload keeps the imports of its file")]
    public void GeneratedOverloadKeepsTheDeclaringFileImports()
    {
        var source = """
            using Quacker;
            using System.IO;

            public static partial class Writer
            {
                public static void Write<[DuckTyped] T>(T thing)
                {
                    File.WriteAllText("out.txt", thing.ToString());
                }
            }

            public static class Program
            {
                public static void Main()
                {
                    Writer.Write(1);
                    Writer.Write("text");
                }
            }
            """;

        var generated = source.Generated([]);

        Assert.Equal(2, generated.Count);
        Assert.All(
            generated,
            text => Assert.Contains("using System.IO;", text, StringComparison.Ordinal)
        );
        Assert.Empty(source.CompilationErrors([]));
    }
}
