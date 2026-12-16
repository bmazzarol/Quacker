![Quacker](duck-icon.png)

# Quacker

**Duck typing, resolved at compile time.**

A source generator that specialises a generic method for every combination of argument types it is called with, so a member can be invoked on a type parameter the compiler never had to know about.

[![Nuget](https://img.shields.io/nuget/v/Quacker)](https://www.nuget.org/packages/Quacker/) [![Coverage](https://sonarcloud.io/api/project_badges/measure?project=bmazzarol_Quacker&metric=coverage)](https://sonarcloud.io/summary/new_code?id=bmazzarol_Quacker) [![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=bmazzarol_Quacker&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=bmazzarol_Quacker) [![CD Build](https://github.com/bmazzarol/Quacker/actions/workflows/cd-build.yml/badge.svg)](https://github.com/bmazzarol/Quacker/actions/workflows/cd-build.yml) [![Check Markdown](https://github.com/bmazzarol/Quacker/actions/workflows/check-markdown.yml/badge.svg)](https://github.com/bmazzarol/Quacker/actions/workflows/check-markdown.yml)

[:running: **_Getting Started_**](https://bmazzarol.github.io/Quacker/getting-started.html) | [:books: **_Documentation_**](https://bmazzarol.github.io/Quacker/)

## Why?

A generic method can only use members the type parameter is known to have. The usual workarounds are an interface constraint, `dynamic`, or reflection, and all three give up compile time safety or performance.

Quacker takes a different route. You mark the type parameter as duck typed, the generator collects every call site, and for each distinct combination of argument types it emits a concrete copy of the method with that type parameter replaced by the actual type. No runtime lookup, no boxing, no interface to satisfy.

## How to use

Mark the type parameter with `[DuckTyped]`:

```csharp
using Quacker;
using System.IO;

public static partial class Saver
{
    public static void Save<[DuckTyped] T>(T thing)
    {
        File.WriteAllText("out.txt", thing.ToString());
    }
}
```

Then call it with whatever types you have:

```csharp
Saver.Save(new Widget { Name = "Widget", Id = 1 });
Saver.Save("text");
Saver.Save(3.5);
```

For each distinct argument list the generator emits a concrete copy of the
method, in the same partial type:

```csharp
// generated
public static partial class Saver
{
    public static void Save(global::Widget thing) { ... }
    public static void Save(string thing) { ... }
    public static void Save(double thing) { ... }
}
```

Define `QUACKER_EXCLUDE_ATTRIBUTES` if your project already provides the `DuckTyped` attribute.

### Extension methods and default arguments

The overload is a copy of the declaration you wrote, so an extension method
stays an extension method and a default value stays a default value:

```csharp
public static partial class Printer
{
    public static void Print<[DuckTyped] T>(this object target, T value = default)
    {
        target.ToString();
        value.ToString();
    }
}

new object().Print(1);
new object().Print("text");
Printer.Print(new object(), 3.5);
```

```csharp
// generated
public static partial class Printer
{
    public static void Print(this object target, int value = default!) { ... }
    public static void Print(this object target, string value = default!) { ... }
    public static void Print(this object target, double value = default!) { ... }
}
```

Both spellings of an extension call count. `target.Print(1)` and
`Printer.Print(target, 1)` are the same overload, so only one is emitted.

A duck typed type parameter is filled wherever a call site can name a type for
it, including inside another type:

```csharp
public static int Count<[DuckTyped] T>(List<T> items, T fallback = default)
{
    return items.Count;
}

Count(new List<Widget>(), new Widget());
Count(new List<string>(), "x");
```

```csharp
// generated
public static int Count(global::System.Collections.Generic.List<global::Widget> items, global::Widget fallback = default!) { ... }
public static int Count(global::System.Collections.Generic.List<string> items, string fallback = default!) { ... }
```

## What Quacker reports

A duck typed method is never dropped quietly. When Quacker cannot make an
overload it reports where the problem is, on the declaration or the call site
you wrote, so the fix is obvious.

| Rule | Severity | What it means |
| --- | --- | --- |
| `QUACKER001` | Warning | The duck typed type parameter is not used by any parameter, so no call site can specialise it |
| `QUACKER002` | Error | The method is declared in an interface, which has no body to copy |
| `QUACKER003` | Error | The method is not declared in a type, so there is nothing to add the overload to |
| `QUACKER004` | Error | The declaring type is not `partial`, so the overload cannot be added |
| `QUACKER005` | Error | A parameter is passed by `ref`, `out` or `in`, which an overload cannot carry |
| `QUACKER006` | Error | The duck typed type parameter is used in the return type or body, which a non generic overload cannot reproduce |
| `QUACKER007` | Error | Something inside the generator failed, reported instead of an `AD0001` |
| `QUACKER008` | Warning | A call site passes a type parameter into a duck typed slot, so there is no concrete type to build an overload from |
| `QUACKER009` | Warning | A call site passes an argument with no type, such as `null`, into a duck typed slot |
| `QUACKER010` | Warning | A call site wants an overload the type already has, so nothing is generated for it |
| `QUACKER011` | Error | The method has no body, so there is nothing to copy into an overload |
| `QUACKER012` | Error | The method has a type parameter Quacker cannot fill, and a generated overload is not generic |

A call site that passes a type parameter is left to the generic definition:

```csharp
public static partial class Wrapper
{
    public static void Wrap<U>(U value)
    {
        // QUACKER008: Save is called with the type parameter U
        Saver.Save(value);
    }
}
```

## Install

```shell
dotnet add package Quacker
```

The package carries `Quacker.dll` and the `Firebreak.dll` the generator needs
under `analyzers/dotnet/cs`, so referencing it is enough:

```xml
<ItemGroup>
  <PackageReference Include="Quacker" />
</ItemGroup>
```
