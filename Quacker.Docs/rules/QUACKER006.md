# QUACKER006 - A duck typed type parameter is used outside the parameters

**Severity:** error - the declaration is refused and no overload is generated.

The generated overload is not generic: Quacker writes the concrete type the call
site supplied. A type parameter that survives outside the parameter list - in the
return type, in a generic constraint, or in the body - has no concrete type to
become.

```csharp
public static partial class Clone
{
    public static T Clone<[DuckTyped] T>(T thing) // QUACKER006
    {
        return thing;
    }
}
```

```text
error QUACKER006: Clone uses T in its return type or body, which a non generic overload cannot reproduce
```

## Fix

Return a concrete type. The copy is still specialised on the argument:

```csharp
public static partial class Clone
{
    public static Widget Clone<[DuckTyped] T>(T thing)
    {
        return new Widget(thing.ToString());
    }
}
```

Or keep the method generic and drop `[DuckTyped]` when the return type genuinely
has to be the type parameter.

## See also

- [QUACKER001](QUACKER001.md) - the type parameter has to appear in a parameter
- [QUACKER012](QUACKER012.md) - other type parameters in the same method
