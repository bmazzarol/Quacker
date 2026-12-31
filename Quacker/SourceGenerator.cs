using System.Collections.Immutable;
using System.Text;
using Firebreak;
using Microsoft.CodeAnalysis;
using Pasted;
using Quacker.Generators;
using Quacker.Models;

namespace Quacker;

/// <summary>
/// Generates a concrete overload of a generic method for every type a duck
/// typed call site passes to it.
/// </summary>
/// <remarks>
/// The generator is a pipeline of three stages: find the methods carrying the
/// <c>DuckTyped</c> attribute, record every call site, and turn each method into
/// the overloads its call sites need. Each stage returns a
/// <see cref="Result{T}" />, so a declaration Quacker cannot handle is reported
/// against the code that caused it instead of being dropped silently.
/// </remarks>
#pragma warning disable RS1038
[Generator]
#pragma warning restore RS1038
public sealed class SourceGenerator : IIncrementalGenerator
{
    private const string AttributeHintName = "DuckTypedAttribute.g";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // the attribute is emitted into the consumer rather than shipped in
        // this assembly, so a project can use it without referencing anything
        context.RegisterPostInitializationOutput(static ctx =>
            ctx.AddSource(AttributeHintName, EmbeddedFiles.DuckTypedAttribute_Source)
        );

        var duckTypedMethods = DuckTypedMethods.Register(context);
        var callSites = CallSites.Register(context).PartitionResults();

        // a call site Quacker cannot use is reported where it was written, so
        // the author sees why the call was not specialised rather than wondering
        // why the overload never appeared
        context.RegisterSourceOutput(
            callSites,
            static (spc, partition) => spc.ReportDiagnostics(partition.Errors)
        );

        var everyCallSite = callSites.Select(
            static (partition, _) =>
                partition
                    .Values.Where(static value => value is not null)
                    .Select(static value => value!)
                    .ToImmutableArray()
        );

        var overloads = duckTypedMethods
            .Combine(everyCallSite)
            .Select(
                static (pair, token) => MethodSpecialiser.Specialise(pair.Left, pair.Right, token)
            )
            .PartitionResults();

        context.RegisterSourceOutput(overloads, EmitPass);
    }

    /// <summary>
    /// Emits every overload built in this pass. Hint names are claimed per pass,
    /// because Roslyn compares them without regard to case and a collision
    /// drops the whole output, and two methods asking for the same parameter
    /// list are reported rather than written twice.
    /// </summary>
    /// <param name="spc">The source production context for this pass.</param>
    /// <param name="partition">The overloads that built, and the failures.</param>
    private static void EmitPass(
        SourceProductionContext spc,
        PartitionedResult<DuckTypedOverload> partition
    )
    {
        spc.ReportDiagnostics(partition.Errors);

        // hint names are claimed per pass. Roslyn compares them without
        // regard to case and a collision drops the whole output
        var hintNames = new HintNameRegistry();

        // two duck typed methods of the same name can ask for the same
        // parameter list, and only one of them may be written
        var emitted = new HashSet<string>(StringComparer.Ordinal);

        // one builder for the whole pass; Render clears it before writing
        var builder = new StringBuilder();

        foreach (var overload in partition.Values)
        {
            spc.ReportDiagnostics(overload.Warnings);

            foreach (var signature in overload.Signatures)
            {
                // one join, used for both the identity of the parameter list and
                // the message. Joining the same sequence twice doubles the work
                // for a string that says the same thing
                var parameterTypes = string.Join(
                    ", ",
                    signature.Parameters.Select(static parameter => parameter.Type)
                );

                var parameterKey = $"{overload.TypeName}.{overload.MethodName}({parameterTypes})";

                if (!emitted.Add(parameterKey))
                {
                    // two duck typed methods in the same type asking for
                    // the same parameter list. Only one copy can exist, so
                    // the second one is not generated and the author needs
                    // to know about it.
                    spc.ReportDiagnostics(
                        GenerationError.Unlocated(
                            Diagnostics.OverloadAlreadyExists,
                            $"{overload.MethodName} already has an overload taking {parameterTypes}"
                        )
                    );

                    continue;
                }

                spc.AddSourceOrReport(
                    hintNames,
                    OverloadEmitter.HintName(overload, signature),
                    Result.Capture(
                        () => OverloadEmitter.Render(builder, overload, signature),
                        null,
                        Diagnostics.GeneratorFailure,
                        $"{overload.MethodName}({overload.TypeName})"
                    )
                );
            }
        }
    }
}
