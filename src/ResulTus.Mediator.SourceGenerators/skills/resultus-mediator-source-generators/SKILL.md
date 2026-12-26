---
name: resultus-mediator-source-generators
description: "Trigger: ResulTus.Mediator.SourceGenerators, GeneratedMediator, AddResulTusMediator, RESULTMED. Generate compile-time mediator dispatch and fix diagnostics."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when wiring `ResulTus.Mediator.SourceGenerators`, diagnosing `RESULTMED001`-`RESULTMED007`, or checking behavior/decorator/streaming generation rules.

## Hard Rules

- Use the stock .NET 11 SDK (`11.0.x`, Roslyn 5.12 or later), even when the application targets .NET 8–10; older stock compilers skip the versioned analyzer asset. Check `dotnet --version` before diagnosing missing generation or diagnostics.
- Keep `ResulTus.Mediator` referenced in the project; the generator package carries only the Roslyn component and its Roslyn 5.12+ dependency is private.
- The generator emits internal `ResulTus.Mediator.Generated.GeneratedMediator` and `AddResulTusMediator` per consuming assembly; never reference generated types across assemblies.
- Every `IRequest<TResponse>` needs exactly one matching `IRequestHandler<TRequest, TResponse>` in the compilation (`RESULTMED001` missing, `RESULTMED002` duplicate).
- Supported behaviors/decorators must be top-level, non-generic handlers or top-level generic components whose first type parameter is the request and whose response template binds the remaining type parameters; use one interface of each component kind per class. Multiple behavior or opted-in decorator interfaces of the same kind (including referenced types) and other unsupported shapes report `RESULTMED003`.
- Open generic behaviors/decorators close against each handler's concrete response; generic constraints are evaluated against the closed handler and unsatisfied components are skipped.
- `[PipelineBehavior(order)]`/`[HandlerDecorator(order)]` order is ascending with ordinal type-name tie break; decorators run innermost.
- Streaming requests without a stream handler report `RESULTMED004`.
- Public handlers and behaviors in referenced libraries are discovered through Roslyn metadata symbols; no runtime scanning exists.

- Module selection is opt-in: assign components using `[MediatorModule(typeof(Marker))]` on a type or assembly and choose modules in the current root using repeatable `[assembly: MediatorModuleSelection(typeof(Marker), include: true)]` attributes. At least one inclusion enables an allowlist; exclusion-only selection preserves the others. Unmarked components remain eligible; type-level assignments override assembly defaults. Both packages must support the new attributes. Conflicting selections or invalid markers report RESULTMED006; deliberately omitted request handlers are distinguished by RESULTMED005.

- An optional class implementing `IStreamPipelineBehavior<TRequest, TResponse>` wraps streams through `StreamHandlerDelegate<TRequest, TResponse>`, with the same compile-time order, generic matching, module and filter rules; unary behaviors do not run on streams. Forward the effective dispatch/consumer token to next and enumeration; use `[EnumeratorCancellation]` on async iterators and dispose downstream enumerators on early completion. No buffering is introduced. No-behavior streams keep the original direct dispatch.
- Optional repeatable `[PipelineFilter(typeof(Marker), include: true)]` attributes restrict a behavior or decorator before generic closure: match non-generic request/base/interface or directly applied attribute types; inclusion is any-match and exclusion wins. Unmatched components are not registered or constructed. Invalid markers, contradictions and unsupported components report RESULTMED007. Both packages must support the feature.

## Decision Gates

| Diagnostic | Cause and action |
| --- | --- |
| `RESULTMED001` | Add the missing handler or remove the request declaration |
| `RESULTMED002` | Keep one handler per request type; remove or rename duplicates |
| `RESULTMED003` | Make handlers non-generic and behaviors/decorators top-level with the request as first type parameter |
| `RESULTMED004` | Add `IStreamRequestHandler<TRequest, TResponse>` for a stream request or stop streaming it |
| `RESULTMED005` | Handler deliberately excluded; select its module if dispatch is required |
| `RESULTMED006` | Use non-generic named markers and remove contradictory selections |
| `RESULTMED007` | Use non-generic named pipeline markers, remove contradictions, and filter only supported behaviors/decorators |
| No dispatcher generated | Check Roslyn 5.12+ SDK and that `ResulTus.Mediator` is referenced |

## Execution Steps

1. Add `ResulTus.Mediator` and `ResulTus.Mediator.SourceGenerators` to the project.
2. Declare requests and exactly one handler per request; add optional behaviors/decorators with order attributes.
3. Build and resolve `RESULTMED` diagnostics.
4. Call the generated `AddResulTusMediator` from the composition root.
5. Use two type arguments for value-type request dispatch and verify notifications/streams close correctly. For explicit sequential exception collection, resolve `ICollectingNotificationPublisher` and await `PublishCollecting`; verify stable failure order and cancellation, while the default `INotificationPublisher.Publish` remains stop-first.

## Output Contract

Return corrected component shapes and composition code, citing the exact diagnostic ids and confirming the generated dispatcher stays internal and reflection-free.

## References

No additional local files; this skill is self-contained.
