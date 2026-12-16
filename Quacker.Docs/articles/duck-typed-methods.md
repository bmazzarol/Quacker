# Duck typed methods

**A duck typed method is a declaration the generator can copy.**

`[DuckTyped]` marks a type parameter, and the generator writes one concrete copy
of the method per distinct argument list it sees. A copy has to be legal C# in
the type that holds the original, so the declaration has to satisfy a few rules.

## The declaring type is partial

The overload is added to the type that declares the method, as a second partial
declaration:

```csharp
public static partial class Saver
{
    public static void Save<[DuckTyped] T>(T thing)
    {
        thing.ToString();
    }
}
```

A type that is not partial gets `QUACKER004`:

```text
error QUACKER004: Quacker adds the overload to Saver, which is not declared partial. Mark it partial.
```

## Every duck typed parameter is a parameter

The type parameter has to appear somewhere the generator can read a type from -
a parameter, the receiver of an extension method, or inside another type such as
`List<T>`. A duck typed parameter used only in the body has no call site to
learn from:

```csharp
public static void Log<[DuckTyped] T>(string message)
{
    // QUACKER001: Log has no parameter of type T
    Console.WriteLine(message);
}
```

The same rule cuts the other way. The generated overload is not generic, so the
type parameter cannot survive in the return type or the body:

```csharp
public static T Clone<[DuckTyped] T>(T thing) // QUACKER006
{
    return thing;
}
```

Quacker returns a concrete type, or the declaration is refused:

```csharp
public static Widget Clone<[DuckTyped] T>(T thing)
{
    return new Widget(thing.ToString());
}
```

## By-reference parameters are refused

`ref`, `out` and `in` parameters cannot move into an overload with a different
type, because the caller's variable still has the original type:

```csharp
public static void Read<[DuckTyped] T>(T source, ref T destination) // QUACKER005
{
    destination = source;
}
```

Make the parameter ordinary, or split the method.

## Only one type parameter can be duck typed at a time

Quacker fills the duck typed parameters it can see. Any other type parameter has
no source of truth, so a generated overload would still name a type that does not
exist:

```csharp
public static void Copy<[DuckTyped] T, U>(T source, U destination) // QUACKER012
{
    destination.ToString();
}
```

## The method has a body

An interface method, an abstract method and an `extern` method have nothing to
copy:

```csharp
public static extern void Save<[DuckTyped] T>(T thing); // QUACKER011
```
