# Quacker

![Quacker](images/duck-icon.png)

**Duck typing, resolved at compile time.**

A source generator that specialises a generic method for every combination of argument types it is called with, so a member can be invoked on a type parameter the compiler never had to know about.

```shell
dotnet add package Quacker
```

## The problem

A generic method can only use members the type parameter is known to have. The
three usual answers give something up: an interface constraint demands a type
that does not exist yet, `dynamic` moves the check to runtime, and reflection
loses the call site the compiler already had.

```csharp
public static void Save<T>(T thing)
{
    thing.ToJson(); // CS1061: 'T' has no member ToJson
}
```

Quacker reads the call sites instead of the constraints. Mark the type parameter
as duck typed, and the generator writes a concrete copy of the method for every
type the calls actually pass. `Save` becomes `Save(Widget)` and `Save(Dohicky)`,
and both are plain methods the compiler can check.

## The first example

```csharp
using Quacker;

public static partial class Saver
{
    public static void Save<[DuckTyped] T>(T thing)
    {
        Console.WriteLine(thing);
    }
}

Saver.Save(1);
Saver.Save("text");
Saver.Save(3.5);
```

The generator adds three methods to the same type:

```csharp
// generated
public static partial class Saver
{
    public static void Save(int thing) { ... }
    public static void Save(string thing) { ... }
    public static void Save(double thing) { ... }
}
```

There is no interface to satisfy, no cast, and no dictionary lookup at runtime.
The overload the call resolves to is a copy of the method you wrote.

## Where the types come from

The type parameter is filled from the arguments, not from a guess. A call site
that cannot name a type for a duck typed slot is reported on the call, not
silently skipped:

```csharp
public static void Save<[DuckTyped] T>(T thing)
{
    thing.ToString();
}

public static void Wrap<U>(U value)
{
    // QUACKER008: Save is called with the type parameter U
    Saver.Save(value);
}
```

Every rule the generator applies is listed in
[diagnostics](articles/diagnostics.md).

## Read next

- [Getting started](getting-started.md) - install, mark a method, build.
- [Duck typed methods](articles/duck-typed-methods.md) - what a declaration has
  to look like for the generator to copy it.
- [Call sites](articles/call-sites.md) - extension methods, default arguments
  and type parameters nested inside other types.
- [Diagnostics](articles/diagnostics.md) - every rule, its severity and the fix.
- [Limits](articles/limits.md) - what Quacker does not do.
