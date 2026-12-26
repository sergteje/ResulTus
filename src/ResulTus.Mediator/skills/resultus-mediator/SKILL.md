---
name: resultus-mediator
description: "Trigger: ResulTus.Mediator, IMediator, IRequest, IRequestHandler, IPipelineBehavior, HandlerDecorator. Dispatch requests through a compile-time mediator."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when adding requests, handlers, behaviors, notifications, streaming handlers or decorators in an application using the `ResulTus.Mediator` dispatcher.

## Hard Rules

- Reference both `ResulTus.Mediator` and `ResulTus.Mediator.SourceGenerators`; dispatch is closed at compile time with no reflection, `MakeGenericType`, `Activator` or assembly scanning.
- Requests implement `IRequest<TResponse>` (commonly `Result` or `Result<T>`); handlers implement `IRequestHandler<TRequest, TResponse>` returning `ValueTask<TResponse>`.
- Registration is generated as `services.AddResulTusMediator(lifetime = ServiceLifetime.Scoped)`. The `IMediator` registration lifetime governs the whole pipeline; handlers and closed behaviors are registered with `TryAdd` using that lifetime.
- Behaviors are closed `IPipelineBehavior<TRequest, TResponse>` or top-level open generics whose first type parameter is the request. `[PipelineBehavior(order)]` sets position (lower outermost, ties ordinal); a behavior may short-circuit by not calling `next`.
- Decorators implement `IHandlerDecorator<TRequest, TResponse>` with `[HandlerDecorator(order)]` and wrap handler calls innermost.
- Use explicit two-type dispatch `mediator.Send<TRequest, TResponse>(request)` for value-type requests to avoid boxing; reference requests use `mediator.Send(request)`.
- Notifications use `INotificationHandler<T>` and `Publish` on `INotificationPublisher`; streaming uses `IStreamRequestHandler<TRequest, TResponse>` and `CreateStream` on `IStreamMediator`.
- Resolve `ICollectingNotificationPublisher` from the generated DI registrations and call `PublishCollecting` to collect ordinary handler exceptions in deterministic order as `AggregateException`. Default publication stops at the first failure; both strategies use the same selected handlers and lifetime.
- `OperationCanceledException` propagates unchanged; `Result` values flow through behaviors untouched.

- Module selection is opt-in: assign components using `[MediatorModule(typeof(Marker))]` on a type or assembly and choose modules in the current root using repeatable `[assembly: MediatorModuleSelection(typeof(Marker), include: true)]` attributes. At least one inclusion enables an allowlist; exclusion-only selection preserves the others. Unmarked components remain eligible; type-level assignments override assembly defaults. Both packages must support the new attributes. Conflicting selections or invalid markers report RESULTMED006; deliberately omitted request handlers are distinguished by RESULTMED005.

- An optional class implementing `IStreamPipelineBehavior<TRequest, TResponse>` wraps streams through `StreamHandlerDelegate<TRequest, TResponse>`, with the same compile-time order, generic matching, module and filter rules; unary behaviors do not run on streams. Forward the effective dispatch/consumer token to next and enumeration; use `[EnumeratorCancellation]` on async iterators and dispose downstream enumerators on early completion. No buffering is introduced. No-behavior streams keep the original direct dispatch.
- Optional repeatable `[PipelineFilter(typeof(Marker), include: true)]` attributes restrict a behavior or decorator before generic closure: match non-generic request/base/interface or directly applied attribute types; inclusion is any-match and exclusion wins. Unmatched components are not registered or constructed. Invalid markers, contradictions and unsupported components report RESULTMED007. Both packages must support the feature.

## Decision Gates

| Need | Contract |
| --- | --- |
| Standard request | `IRequest<TResponse>` + `IRequestHandler<TRequest, TResponse>` |
| Cross-cutting logic | `IPipelineBehavior<TRequest, TResponse>` + `[PipelineBehavior(order)]` |
| Wrap one handler | `IHandlerDecorator<TRequest, TResponse>` + `[HandlerDecorator(order)]` |
| Fan-out event | `INotificationHandler<T>` and `INotificationPublisher.Publish` |
| Stream | `IStreamRequestHandler<TRequest, TResponse>` and `IStreamMediator.CreateStream` |
| Value-type request | Explicit `Send<TRequest, TResponse>` overload |

## Execution Steps

1. Declare the request and handler in the consuming assembly.
2. Add behaviors/decorators with explicit order attributes when multiple exist.
3. Call `services.AddResulTusMediator()` in the composition root with the desired lifetime.
4. Register dependencies used by handler/behavior constructors before resolving `IMediator`.
5. Resolve `IMediator`, send/publish/create stream and handle the returned result or cancellation.

## Output Contract

Return request/handler/composition code that matches the generated dispatcher contract, states the lifetime and order implications, and avoids ambient scanning.

## References

No additional local files; this skill is self-contained.
