# QUACKER010 - The overload Quacker would generate already exists

**Severity:** warning - the build succeeds, and the existing member is used.

Quacker does not overwrite code you have written. If the declaring type already
has a method with the parameter list Quacker would generate, that call site is
skipped and the compiler resolves the call to the member you wrote.

```csharp
public static partial class Saver
{
    public static void Save<[DuckTyped] T>(T thing)
    {
        thing.ToString();
    }

    public static void Save(int thing)
    {
        Console.WriteLine(thing);
    }
}

Saver.Save(1);    // QUACKER010: the int overload already exists
Saver.Save("x");  // generated
```

```text
warning QUACKER010: Saver already has an overload taking int, so Quacker generates nothing for that call site
```

This is the compiler's normal overload resolution. A hand written overload that
matches the call wins, and Quacker reports the call site rather than emitting a
duplicate member that would fail to compile.

## Fix

Nothing to do - the call is served by the overload you wrote. If you wanted the
generated one, give your own overload a different signature.

## See also

- [Limits](../articles/limits.md) - Quacker does not change overload resolution
