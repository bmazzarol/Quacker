# QUACKER001 - A duck typed parameter is not used by any parameter

**Severity:** warning - the build succeeds, and the method stays generic.

`[DuckTyped]` says "fill this type parameter from the arguments". Quacker has to
find a parameter whose type is exactly that type parameter, otherwise a call site
gives it nothing to specialise.

```csharp
public static partial class Log
{
    public static void Write<[DuckTyped] T>(string message)
    {
        // QUACKER001: no parameter of Log.Write has type T
        Console.WriteLine(message);
    }
}
```

```text
warning QUACKER001: Write has no parameter of type T, so Quacker has nothing to specialise
```

The type parameter may sit inside another type. `List<T>`, `Dictionary<string, T>`
and `T[]` all count, because the compiler works out the type argument for the call:

```csharp
public static int Total<[DuckTyped] T>(List<T> items) // fine
{
    return items.Count;
}
```

## Fix

Give the duck typed parameter a parameter of that type, or drop the attribute and
write the body against `object`.

## See also

- [Duck typed methods](../articles/duck-typed-methods.md)
- [QUACKER006](QUACKER006.md) - the type parameter used where the overload cannot carry it
