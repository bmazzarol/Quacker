![Quacker](https://raw.githubusercontent.com/bmazzarol/Quacker/main/duck-small-icon.png)

# Quacker

**Duck typing, resolved at compile time.**

A source generator that specialises a generic method for every combination of argument types it is called with, so a member can be invoked on a type parameter the compiler never had to know about.

[![Nuget](https://img.shields.io/nuget/v/Quacker)](https://www.nuget.org/packages/Quacker/)

```shell
dotnet add package Quacker
```

[Getting started](https://bmazzarol.github.io/Quacker/getting-started.html) - [Full documentation](https://bmazzarol.github.io/Quacker/)

## Why?

A generic method can only use members the type parameter is known to have. The
usual workarounds are an interface constraint, `dynamic` or reflection, and all
three give up compile time safety or performance.

Quacker takes a different route. Mark the type parameter as duck typed, the
generator collects every call site, and for each distinct combination of
argument types it emits a concrete copy of the method with the type parameter
replaced by the actual type. No runtime lookup, no boxing, no interface to
satisfy.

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

Call it with whatever types you have:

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

Define `QUACKER_EXCLUDE_ATTRIBUTES` if the consuming project already provides
its own `DuckTyped` attribute.

## Install

```shell
dotnet add package Quacker
```

The package carries `Quacker.dll` and the `Firebreak.dll` the generator needs
under `analyzers/dotnet/cs`, so one reference is enough:

```xml
<ItemGroup>
  <PackageReference Include="Quacker" />
</ItemGroup>
```

## What it does not do

- It does not resolve members at runtime. Every call site has to be visible to
  the generator at compile time
- It does not cross assembly boundaries. A duck typed method is specialised from
  the calls in the project that declares it
- It is not a general purpose overload resolver; each distinct argument type
  combination produces its own copy of the method
