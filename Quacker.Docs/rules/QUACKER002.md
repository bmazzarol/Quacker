# QUACKER002 - A duck typed method is declared in an interface

**Severity:** error - the declaration is refused and no overload is generated.

Quacker adds the specialised overload to the type that declares the method, as a
second partial declaration. An interface cannot carry a implementation, and an
interface method has no body to copy, so declaring a duck typed method in an
interface is refused.

```csharp
public interface ISaver
{
    void Save<[DuckTyped] T>(T thing); // QUACKER002
}
```

```text
error QUACKER002: Save is declared in an interface, so Quacker cannot generate an overload for it
```

## Fix

Declare the method in a class or struct that is partial:

```csharp
public partial class Saver
{
    public void Save<[DuckTyped] T>(T thing)
    {
        thing.ToString();
    }
}
```

If the interface is the contract you want, keep it untyped and let the
implementation do the duck typing:

```csharp
public interface ISaver
{
    void Save(object thing);
}
```

## See also

- [QUACKER004](QUACKER004.md) - the declaring type has to be partial
- [QUACKER011](QUACKER011.md) - methods with no body
