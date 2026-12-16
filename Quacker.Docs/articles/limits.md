# Limits

**What Quacker does not do.**

## It does not work across assemblies

A source generator sees the compilation it is running in. A duck typed method in
a library is specialised from the calls inside that library, not from the calls
its consumers make.

Put the duck typed method in the project that calls it, or write the overloads by
hand in the library and use Quacker where the call sites live.

## It does not invent types

The type comes from a call. A duck typed method that is never called stays
generic, which is the correct result: there is nothing to specialise.

If a call site passes a type parameter, Quacker has no concrete type to write,
and reports `QUACKER008` rather than emitting a signature that still contains a
type parameter.

## It copies the body

Each overload is a copy of the original method with the type parameter replaced.
The body is not re-analysed, so a body that depends on the type parameter in a
way a concrete type cannot satisfy is refused with `QUACKER006`.

Method size is the cost. A method called with twenty distinct argument lists
produces twenty copies.

## It does not change overload resolution

The generated overloads are ordinary methods, and the compiler picks between them
and the generic definition the same way it always does. A call that matches a
hand written overload wins over the generated one, and Quacker reports
`QUACKER010` for that call site instead of writing a duplicate.

## It does not support every declaration

* methods in interfaces, abstract methods and `extern` methods have no body to
  copy (`QUACKER002`, `QUACKER011`)
* `ref`, `out` and `in` parameters cannot move to a new type (`QUACKER005`)
* a second type parameter has no source of truth (`QUACKER012`)
* a non partial declaring type cannot receive the overload (`QUACKER004`)
