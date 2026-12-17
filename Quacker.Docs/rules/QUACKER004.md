# QUACKER004 - The declaring type is not partial

**Severity:** error - the declaration is refused and no overload is generated.

The specialised overload is written into the declaring type as a second partial
declaration. If the type is not partial, Quacker would be adding a member to a
type that cannot be extended.

```csharp
public class Saver
{
    public static void Save<[DuckTyped] T>(T thing) // QUACKER004
    {
        thing.ToString();
    }
}
```

```text
error QUACKER004: Quacker adds the overload to Saver, which is not declared partial. Mark it partial.
```

## Fix

Add `partial` to the type:

```csharp
public partial class Saver
{
    public static void Save<[DuckTyped] T>(T thing)
    {
        thing.ToString();
    }
}
```

The generated file is the other half of the declaration, so nothing else changes:

```csharp
// generated
public partial class Saver
{
    public static void Save(int thing) { ... }
    public static void Save(string thing) { ... }
}
```

## See also

- [Call sites](../articles/call-sites.md) - what the generated file looks like
