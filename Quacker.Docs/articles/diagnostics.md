# Diagnostics

**Every rule Quacker applies, and how to fix it.**

A duck typed method is never dropped quietly. When the generator cannot make an
overload it reports the rule that stopped it, on the code that caused it: the
declaration when the declaration is the problem, the call when the call is.

| Rule | Severity | Where it lands | What it means |
| --- | --- | --- | --- |
| `QUACKER001` | Warning | Declaration | The duck typed type parameter is not used by any parameter, so no call site can specialise it |
| `QUACKER002` | Error | Declaration | The method is declared in an interface, which has no body to copy |
| `QUACKER003` | Error | Declaration | The method is not declared in a type, so there is nothing to add the overload to |
| `QUACKER004` | Error | Declaration | The declaring type is not `partial`, so the overload cannot be added |
| `QUACKER005` | Error | Declaration | A parameter is passed by `ref`, `out` or `in`, which an overload cannot carry |
| `QUACKER006` | Error | Declaration | The duck typed type parameter is used in the return type or body, which a non generic overload cannot reproduce |
| `QUACKER007` | Error | Declaration or call | Something inside the generator failed, reported instead of an `AD0001` |
| `QUACKER008` | Warning | Call site | The call passes a type parameter into a duck typed slot, so there is no concrete type to build an overload from |
| `QUACKER009` | Warning | Call site | The call passes an argument with no type, such as `null`, into a duck typed slot |
| `QUACKER010` | Warning | Call site | The type already has an overload with that parameter list, so nothing is generated for the call |
| `QUACKER011` | Error | Declaration | The method has no body, so there is nothing to copy into an overload |
| `QUACKER012` | Error | Declaration | The method has a type parameter Quacker cannot fill, and a generated overload is not generic |

## Declaration rules

`QUACKER001` to `QUACKER006` and `QUACKER011` to `QUACKER012` describe a
declaration the generator cannot copy. See
[duck typed methods](duck-typed-methods.md) for the shape each rule expects.

The fix is usually a small change to the declaration: mark the type partial, drop
the `ref`, return a concrete type, or remove the second type parameter.

## Call site rules

`QUACKER008`, `QUACKER009` and `QUACKER010` describe a call that cannot produce a
type. The call still compiles - it resolves to the generic definition - so these
are warnings rather than errors.

```csharp
public static void Save<[DuckTyped] T>(T thing)
{
    thing.ToString();
}

Saver.Save(null); // QUACKER009: a null literal has no type to specialise
```

## QUACKER007 instead of AD0001

A generator that throws is reported as `AD0001`, with no location and no way to
tell which declaration caused it. Quacker runs every stage as a located failure,
so the squiggle lands on the code:

```text
error QUACKER007: Quacker failed on Print(object): The type 'object' has no name
```

The declarations that work still generate. Only the one that failed is reported.
