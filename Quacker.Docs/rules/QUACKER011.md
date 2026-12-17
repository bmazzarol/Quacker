# QUACKER011 - A duck typed method has no body

**Severity:** error - the declaration is refused and no overload is generated.

Each generated overload is a copy of the original method with the type parameter
replaced by the concrete type. An `abstract` or `extern` method has nothing to
copy.

```csharp
public static partial class Saver
{
    public static extern void Save<[DuckTyped] T>(T thing); // QUACKER011
}
```

```text
error QUACKER011: Save has no body, so Quacker has nothing to copy into the overload
```

## Fix

Give the method a body:

```csharp
public static partial class Saver
{
    public static void Save<[DuckTyped] T>(T thing)
    {
        thing.ToString();
    }
}
```

An interface method is refused earlier, with
[QUACKER002](QUACKER002.md), because an interface cannot hold the generated
overload at all.

## See also

- [Duck typed methods](../articles/duck-typed-methods.md)
