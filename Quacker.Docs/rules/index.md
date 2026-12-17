# Diagnostics

**Every Quacker rule, what it means and how to fix it.**

Quacker reports problems against the declaration or the call site that caused
them, never as a generator crash. Each rule has its own page.

| ID | Rule | Severity | Page |
| --- | --- | --- | --- |
| QUACKER001 | A duck typed parameter is not used by any parameter | warning | [QUACKER001](QUACKER001.md) |
| QUACKER002 | A duck typed method is declared in an interface | error | [QUACKER002](QUACKER002.md) |
| QUACKER003 | A duck typed method is not declared in a type | error | [QUACKER003](QUACKER003.md) |
| QUACKER004 | The declaring type is not partial | error | [QUACKER004](QUACKER004.md) |
| QUACKER005 | A duck typed method has a `ref`, `out` or `in` parameter | error | [QUACKER005](QUACKER005.md) |
| QUACKER006 | A duck typed type parameter is used outside the parameters | error | [QUACKER006](QUACKER006.md) |
| QUACKER007 | The generator failed | error | [QUACKER007](QUACKER007.md) |
| QUACKER008 | A call site passes a type parameter | warning | [QUACKER008](QUACKER008.md) |
| QUACKER009 | A call site has no type for a duck typed parameter | warning | [QUACKER009](QUACKER009.md) |
| QUACKER010 | The overload Quacker would generate already exists | warning | [QUACKER010](QUACKER010.md) |
| QUACKER011 | A duck typed method has no body | error | [QUACKER011](QUACKER011.md) |
| QUACKER012 | A duck typed method has other type parameters | error | [QUACKER012](QUACKER012.md) |

Warnings leave the build green and fall back to the generic method. Errors mean
the declaration is refused and nothing is generated for it.

## See also

- [Duck typed methods](../articles/duck-typed-methods.md) - the rules in one read
- [Call sites](../articles/call-sites.md) - how the overloads are chosen
- [Limits](../articles/limits.md) - what Quacker does not do
