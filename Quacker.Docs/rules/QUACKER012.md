# QUACKER012 - A duck typed method has other type parameters

**Severity:** error - the declaration is refused and no overload is generated.

The generated overload is not generic, so every type parameter in the declaration
has to end up as a concrete type. Quacker fills the duck typed ones from the call
sites. A type parameter with no `[DuckTyped]` has no source of truth, and the copy
would name a type that does not exist.

```csharp
public static partial class Copy
{
    public static void Copy<[DuckTyped] T, U>(T source, U destination) // QUACKER012
    {
        source.ToString();
        destination.ToString();
    }
}
```

```text
error QUACKER012: Copy is generic in U, which Quacker has no type for, so it cannot generate an overload
```

## Fix

Mark every type parameter, or none of them:

```csharp
public static partial class Copy
{
    public static void Copy<[DuckTyped] T, [DuckTyped] U>(T source, U destination)
    {
        source.ToString();
        destination.ToString();
    }
}
```

With both marked, Quacker specialises on the pair of arguments, so
`Copy(1, "text")` and `Copy(1, new Widget())` each produce their own overload.

## See also

- [Duck typed methods](../articles/duck-typed-methods.md)
