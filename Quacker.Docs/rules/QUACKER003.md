# QUACKER003 - A duck typed method is not declared in a type

**Severity:** error - the declaration is refused and no overload is generated.

Quacker emits the specialised overload into the type that declares the method. A
local function belongs to a method, not to a type, so there is nowhere to put the
overload.

```csharp
public static void Run()
{
    void Save<[DuckTyped] T>(T thing) // QUACKER003
    {
        thing.ToString();
    }

    Save(1);
    Save("text");
}
```

```text
error QUACKER003: Save is not declared in a type, so Quacker has nothing to add the overload to
```

## Fix

Move the method into a partial class or struct:

```csharp
public partial class Saver
{
    public static void Save<[DuckTyped] T>(T thing)
    {
        thing.ToString();
    }
}
```

## See also

- [QUACKER004](QUACKER004.md) - the declaring type has to be partial
