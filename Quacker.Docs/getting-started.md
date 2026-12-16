# Getting started

**Reference the package, mark a type parameter, build.**

```shell
dotnet add package Quacker
```

The package carries both `Quacker.dll` and the `Firebreak.dll` the generator needs
under `analyzers/dotnet/cs`, so one reference is enough:

```xml
<ItemGroup>
  <PackageReference Include="Quacker" />
</ItemGroup>
```

## The attribute comes with the generator

The `DuckTyped` attribute is emitted into your compilation, so there is nothing
to import beyond `using Quacker;`:

```csharp
using Quacker;

public static partial class Saver
{
    public static void Save<[DuckTyped] T>(T thing)
    {
        Console.WriteLine(thing);
    }
}
```

If your project already defines its own `DuckTyped` attribute, define
`QUACKER_EXCLUDE_ATTRIBUTES` so the generator does not emit a second copy:

```xml
<PropertyGroup>
  <DefineConstants>QUACKER_EXCLUDE_ATTRIBUTES</DefineConstants>
</PropertyGroup>
```

## Call it with the types you have

```csharp
Saver.Save(new Widget());
Saver.Save(new Dohicky());
```

The generator needs a call site before it can produce an overload. A duck typed
method nobody calls stays generic, which is what a generic method should do when
there is nothing to specialise.

## See the generated code

Generated sources are written under the object directory of the project that
builds them:

```text
obj/Release/net10.0/generated/Quacker/Quacker.SourceGenerator/
    Quack.Saver.Save_0.g.cs
    Quack.Saver.Save_1.g.cs
```

Each file is a partial declaration of the type that holds the original method,
and the name carries the method and the index of the overload. To keep the
generated files for review, add:

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
</PropertyGroup>
```

## When nothing is generated

Quacker never drops a declaration quietly. If it cannot make an overload, the
build reports why and where:

```text
warning QUACKER001: Save has no parameter of type T, so Quacker has nothing to specialise
warning QUACKER010: Save already has an overload taking int, so Quacker generates nothing for that call site
```

The squiggle is on the code you wrote: the declaration when the declaration is
the problem, the call when the call is.
