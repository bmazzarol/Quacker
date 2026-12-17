# QUACKER005 - A duck typed method has a `ref`, `out` or `in` parameter

**Severity:** error - the declaration is refused and no overload is generated.

A by-reference parameter is a binding to the caller's variable, and that variable
has the type the caller declared. Rewriting the parameter to a concrete type would
make the generated overload take a reference to a variable of a different type.

```csharp
public static partial class Copy
{
    public static void Read<[DuckTyped] T>(T source, ref T destination) // QUACKER005
    {
        destination = source;
    }
}
```

```text
error QUACKER005: Read cannot be specialised because its destination parameter is passed by reference
```

## Fix

Make the parameter ordinary:

```csharp
public static partial class Copy
{
    public static void Read<[DuckTyped] T>(T source)
    {
        Console.WriteLine(source);
    }
}
```

The type parameter has to stay in a parameter for Quacker to specialise it, and it
cannot move into the return type - see [QUACKER006](QUACKER006.md).

## See also

- [Duck typed methods](../articles/duck-typed-methods.md)
