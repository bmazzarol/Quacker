# QUACKER008 - A call site passes a type parameter

**Severity:** warning - the build succeeds, and the call stays on the generic
definition.

Quacker writes a concrete type into the generated overload. When a call site
passes a type parameter there is no concrete type to write, so the call is left on
the original generic method and the call site is reported.

```csharp
public static void Wrap<U>(U value)
{
    // QUACKER008: the argument is the type parameter U, not a concrete type
    Saver.Save(value);
}
```

```text
warning QUACKER008: Save is called with the type parameter U, so Quacker has no concrete type to specialise
```

The call still works. It is the ordinary generic call, exactly as it would be
without Quacker.

## Fix

Nothing is required if the generic call is what you want. To get a specialised
overload, call from a place where the argument has a concrete type:

```csharp
public static void Wrap(Widget widget)
{
    Saver.Save(widget); // specialised
}
```

## See also

- [Call sites](../articles/call-sites.md)
- [Limits](../articles/limits.md) - Quacker does not invent types
