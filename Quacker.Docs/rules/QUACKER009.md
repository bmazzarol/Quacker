# QUACKER009 - A call site has no type for a duck typed parameter

**Severity:** warning - the build succeeds, and the call stays on the generic
definition.

A duck typed parameter gets its type from the argument the caller passes. A call
with nothing to learn from - an omitted argument that falls back to its default, or
a `null` literal - cannot produce a concrete signature, so Quacker refuses to
write one and reports the call instead.

```csharp
public static partial class Saver
{
    public static void Save<[DuckTyped] T>(T thing, T fallback = default)
    {
        thing.ToString();
    }
}

Saver.Save("text"); // QUACKER009: fallback has no type
```

```text
warning QUACKER009: Save is called with an argument that has no type for the duck typed parameter thing, so Quacker has no concrete type to specialise
```

Arguments that are omitted are not a source of a type. The other arguments are
still read, so a call that supplies every duck typed argument is specialised as
usual.

The receiver of an extension method is part of the signature Quacker copies, so a
receiver whose type it cannot read is reported the same way.

## Fix

Pass the argument explicitly:

```csharp
Saver.Save("text", "text"); // specialised
```

A `null` literal has no type Roslyn can read, so it is treated the same way as an
omitted argument.

## See also

- [Call sites](../articles/call-sites.md) - default arguments and generated copies
