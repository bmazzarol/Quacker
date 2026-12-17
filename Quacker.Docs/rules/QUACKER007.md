# QUACKER007 - The generator failed

**Severity:** error - the build fails.

Something inside Quacker threw. Instead of the compiler reporting an opaque
`AD0001` generator crash, Quacker reports the failure against the declaration or
the call site that caused it, and the rest of the compilation continues to be
processed.

```text
error QUACKER007: Quacker failed on Saver.Save: <reason>
```

The message names the method and the exception behind it.

## Fix

There is usually nothing in your code to change - the declaration shape is one
Quacker did not expect. Reduce the method to the smallest version that still
triggers it, then report it:

[https://github.com/bmazzarol/Quacker/issues](https://github.com/bmazzarol/Quacker/issues)

Include the declaration, the call sites, and the full text of the diagnostic.

## See also

- [Limits](../articles/limits.md) - the shapes Quacker supports
