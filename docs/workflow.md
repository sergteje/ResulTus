# Workflow

`ResulTus.Workflow` composes functional, in-process pipelines over a typed state. Each step
transforms the state and returns a `Result`; the first failure short-circuits the remaining steps,
compensations of the succeeded steps run in reverse order, conditions and branches choose
sub-sequences, and an optional recovery handler can turn a failure into a successful state.

It is not a distributed workflow engine: there is no persistence, no scheduler, no background host
and no dependency beyond `ResulTus`. Retry and timeouts stay in `ResulTus.Resilience`; this package
only sequences steps and unwinds them. It does not reference `ResulTus.Mediator`; the integration is
an ordinary step that dispatches through the mediator and returns its `Result`.

## Install

```bash
dotnet add package ResulTus.Workflow
```

## Dependencies

`ResulTus` — the result and error types. `Workflow` adds no external package, uses no reflection and
targets `net8.0`, `net9.0`, `net10.0` and `net11.0` with trimming and Native AOT enabled.

## Building and executing

`WorkflowBuilder<TState>.Create()` starts a builder. Steps are added in registration order and
`Build()` snapshots the configured nodes and recovery handler into an immutable `Workflow<TState>`,
so later changes to the builder do not affect an already built workflow.

```csharp
using ResulTus;
using ResulTus.Workflow;

var workflow = WorkflowBuilder<string>.Create()
    .Then(state => Result<string>.Success(state + ":validated"))
    .Then(async (state, cancellationToken) =>
    {
        await Task.Yield();
        return Result<string>.Success(state + ":saved");
    })
    .Build();

var outcome = await workflow.ExecuteAsync("order");

string summary = outcome.Match(
    onSuccess: state => state,
    onFailure: error => error.Error.Code);
```

`ExecuteAsync(initialState, cancellationToken = default)` returns
`ValueTask<Result<TState, WorkflowError>>`. An empty workflow succeeds with the initial state. A
built workflow can be reused and called concurrently; every execution keeps its own state and
compensation list.

## Steps and state

`Then(Func<TState, Result<TState>>)` appends a synchronous step and
`Then(Func<TState, CancellationToken, Task<Result<TState>>>)` appends an asynchronous one. A
successful step replaces the current state with its result; the first failing step stops the
workflow and no later step runs.

```csharp
using ResulTus;
using ResulTus.Workflow;

var shortCircuit = WorkflowBuilder<int>.Create()
    .Then(state => Result<int>.Success(state + 1))
    .Then(_ => Result<int>.Failure(Error.Validation("STOP")))
    .Then(state => Result<int>.Success(state + 100))
    .Build();

var stopped = await shortCircuit.ExecuteAsync(0);
```

## Reusable subworkflows

Build a reusable workflow without terminal policies, then append it with `ThenWorkflow` on
either builder. Its immutable nodes become part of the enclosing sequence: all completed steps
share one compensation stack, cancellation token and last successful state. The outer workflow
alone controls recovery and exceptional compensation. Supplying a workflow that already has
either terminal policy throws `ArgumentException` during configuration, rather than silently
discarding those policies or recovering twice.

```csharp
using ResulTus;
using ResulTus.Workflow;

var increment = WorkflowBuilder<int>.Create()
    .Then(state => Result<int>.Success(state + 1))
    .Build();

var composed = WorkflowBuilder<int>.Create()
    .ThenWorkflow(increment)
    .When(state => state == 1, branch => branch.ThenWorkflow(increment))
    .Build();

var result = await composed.ExecuteAsync(0);
```

The same subworkflow can also be executed independently; composition does not modify it.

## Compensations

`ThenCompensated(step, compensation)` registers a step together with a compensation; both
synchronous and asynchronous overloads exist. When a later step fails, the compensations of the
steps that succeeded and declared one run in reverse registration order, each receiving the last
successful state. A failing step's own compensation never runs, and compensations declared by
steps that were skipped by a branch are never recorded.

Every compensation is attempted even when an earlier one fails. Failed compensations are collected
in execution order and reported in `WorkflowError.CompensationErrors`.

```csharp
using ResulTus;
using ResulTus.Workflow;

var log = new List<string>();
var compensated = WorkflowBuilder<int>.Create()
    .ThenCompensated(
        state => Result<int>.Success(state + 1),
        state =>
        {
            log.Add($"undo@{state}");
            return Result.Success();
        })
    .Then(_ => Result<int>.Failure(Error.Failure("STEP_FAILED")))
    .Build();

var failed = await compensated.ExecuteAsync(1);

if (failed.TryGetError(out var workflowError) && workflowError is not null)
{
    Console.WriteLine(workflowError.Error.Code);
    Console.WriteLine(workflowError.HasCompensationErrors);
}
```

## Failure and recovery

`Recover(Func<TState, Error, Result<TState>>)` and its asynchronous overload with a
`CancellationToken` configure a terminal recovery handler. It runs only when a step failed and no
compensation failed, receiving the last successful state and the primary error. A successful
recovery returns a successful workflow with the recovered state; a failed recovery returns a failure
carrying the recovery error with no compensation errors.

Without a recovery handler, or when any compensation failed, the workflow fails with the primary
step error and the compensation errors.

```csharp
using ResulTus;
using ResulTus.Workflow;

var recovered = WorkflowBuilder<int>.Create()
    .Then(_ => Result<int>.Failure(Error.Failure("INVENTORY")))
    .Recover((state, error) => Result<int>.Success(state + error.Code.Length))
    .Build();

var recoveredOutcome = await recovered.ExecuteAsync(1);
```

## Conditions and branching

`When(condition, branch)` runs the configured steps only when the predicate accepts the current
state. `Branch(condition, onTrue, onFalse)` runs one of two configured branches. Conditions are
evaluated on the state at that point, branches may nest through `WorkflowBranchBuilder<TState>`
(which offers `Then`, `ThenCompensated`, `When` and `Branch` without `Recover`), and skipped
branches are never evaluated. Compensations declared inside an executed branch take part in the
same reverse-order rollback as the outer steps.

```csharp
using ResulTus;
using ResulTus.Workflow;

var branched = WorkflowBuilder<int>.Create()
    .Then(state => Result<int>.Success(state + 1))
    .Branch(
        state => state > 10,
        onTrue: branch => branch
            .When(state => state < 20, inner => inner.Then(state => Result<int>.Success(state + 100))),
        onFalse: branch => branch
            .Then(state => Result<int>.Success(state + 1)))
    .Build();

var branchedOutcome = await branched.ExecuteAsync(5);
```

## Bounded sequential iterations

Use `RepeatWhile(condition, maxIterations, body)` on the workflow or a branch builder to
repeat a configured body over the current state. The body is configured once, snapshotted
and executed sequentially; no implicit retry or parallelism is introduced.

```csharp
using ResulTus;
using ResulTus.Workflow;

var repeatedWorkflow = WorkflowBuilder<int>.Create()
    .RepeatWhile(state => state < 3, maxIterations: 4,
        body: body => body.Then(state => Result<int>.Success(state + 1)))
    .Build();

var repeatedOutcome = await repeatedWorkflow.ExecuteAsync(0); // success: 3
```

The synchronous condition is evaluated before every possible body execution, including a final
check at the maximum. If false, the loop succeeds with the current state, including zero
iterations. If still true at the nonnegative maximum (including zero), it returns a functional
failure with code `Workflow.IterationLimitExceeded`; it never starts an extra iteration or
silently reports truncated work as success. A body failure preserves its original error.

Each completed step participates in the same enclosing compensation stack. On functional
failure, compensations run in reverse execution order with the last successful state, exactly
as with existing branches and composed workflows. Recovery and exceptional cleanup retain the
enclosing policy; no child recovery or independent transaction is introduced. Caller
cancellation is checked on both sides of the condition and after the body; genuine exceptions
and cancellation propagate. No atomic rollback or immediate interruption of noncooperative
callbacks is promised.

## Explicit bounded parallel branches

Use `Parallel(maxConcurrency, createBranchState, merge, branches)` on either builder to opt
into asynchronous fan-out/fan-in. Supply a positive per-node bound, a factory taking
the enclosing state and zero-based branch index, and a merge that receives the enclosing
state and a read-only list of successful branch states in registration order.

```csharp
using ResulTus;
using ResulTus.Workflow;

var parallelWorkflow = WorkflowBuilder<int>.Create()
    .Parallel(2, (state, index) => state + index,
        (state, branches) => Result<int>.Success(branches[0] + branches[1]),
        first => first.Then(value => Result<int>.Success(value + 1)),
        second => second.Then(value => Result<int>.Success(value + 2)))
    .Build();

var parallelOutcome = await parallelWorkflow.ExecuteAsync(10); // success: 24
```

The example uses immutable integers; real asynchronous, independent operations can overlap.
The factory must produce isolated state or immutable values. The workflow does not clone
objects, enforce thread safety, automatically create DI scopes or parallelize synchronous
CPU work. Branch definitions are snapshotted. Each node has its own bound, so nested
parallel nodes can multiply concurrency; there is no global limit. Avoid sharing mutable
state, transactions or other non-thread-safe resources across branches.

Once a failure or cancellation is observed, no new branch is admitted. Already started
branches are drained without signaling sibling cancellation solely because a branch failed;
the caller's token is still passed to async operations. Noncooperative work can delay the
result. If all branches succeed, merge runs exactly once in registration order. A failed
branch or failed merge leaves the enclosing state at the pre-fan-out value for recovery.

Each started branch journals only its successful compensated steps and binds them to its
own last successful state, even if a later step in that branch fails. The journals are
appended to the enclosing journal in registration order, so unwind runs in reverse branch
and step order, including after a later enclosing failure. Nested branch states remain
bound to their own journals. Other enclosing compensations retain their existing state
semantics. Binding retains the supplied state value or reference, not a deep copy; the merge
must not mutate branch states relied upon by compensation. No transactional rollback,
durable replay or immediate interruption is promised.

After draining branches and before invoking merge, caller cancellation wins; otherwise the lowest registration-index thrown
exception is rethrown unchanged, taking precedence over returned failures. All started
tasks are observed; no secondary exception is converted into a Result. A synchronous merge
callback that throws propagates its original exception (even if it also cancels the caller),
as an ordinary workflow callback would. A returned merge Result is checked for cancellation.
When there is no
exception or cancellation, the lowest registration-index returned error is primary, and
`WorkflowError.SecondaryErrors` contains every other observed returned branch error in
structural registration order (including nested failures and equal errors from different
branches). This list is immutable and distinct from compensation failures. Successful
recovery still produces success; failed recovery returns its own error and retains the
secondary branch errors. The existing default exceptional policy does not compensate
on thrown exceptions or cancellation; opt-in exceptional cleanup retains its cooperative
deadline and reporting. An ordinary compensation exception still propagates unchanged.

## Errors

`WorkflowError` is a sealed class with:

- `Error`: the final `Error` — the primary step error, or the recovery error when a recovery ran
  and failed.
- `CompensationErrors`: the errors reported by failed compensations in execution order, copied at
  construction and empty when none failed.
- `SecondaryErrors`: immutable other returned parallel branch failures in structural registration
  order, empty for an ordinary sequential failure.
- `HasCompensationErrors`: whether the compensation list is non-empty.

## Cancellation, exceptions and reuse

- Cancellation is checked before every node. A pre-canceled token throws
  `OperationCanceledException` before any step runs, and cancellation requested during a step stops
  before the next node starts.
- Exceptions thrown by a step, a predicate, a compensation or a recovery handler propagate unchanged;
  an `OperationCanceledException` is never converted into a workflow failure. Compensations do not
  run when a step throws by default; only a `Result` failure starts the default rollback.
- Pass the caller's token to asynchronous steps, compensations and recovery handlers; synchronous
  delegates do not receive it. The optional exceptional-termination policy uses a separate cleanup token.
- A built workflow is immutable and can be reused sequentially or concurrently; each execution
  creates its own compensation list. Each compensation receives the last successful state, bound
  to its branch when executing parallel branches. A compensation needing its own step's state
  should preserve it in its branch state, rather than assuming it receives its immediate output.

### Exceptional termination (opt-in)

The default remains unchanged: a thrown exception or cancellation propagates, after draining
started parallel branches if applicable, and does not compensate. Call `CompensateOnExceptionalTermination(cleanupTimeout, reportFailure)`
on the builder to compensate completed steps if a forward step or predicate throws, or caller
cancellation is observed (including after a successful final step). The cleanup timeout must be
positive and finite; a separate token, not linked to the caller's token, is shared by the cleanup.
An optional `TimeProvider` supports deterministic deadlines.

Only steps that returned success are recorded. Their compensations run in reverse order with the
last successful state, including completed nested branch steps. Returned compensation errors
and thrown compensation exceptions are sent to the optional observer, which receives the
original exception and either the returned `Error` or the cleanup exception. The original
exception is always rethrown, even if an observer throws; a recovery handler is not called.
Once the deadline is observed, remaining compensations are skipped and the observer receives a
`TimeoutException`. Ordinary returned `Result` failures retain their existing behavior.

The cleanup deadline is cooperative, not a hard interruption: synchronous delegates and async
delegates ignoring the token may run past it. Make compensations idempotent and safe to retry.
A step that changes external state before throwing is not recorded automatically. Compensation
cannot guarantee atomicity or provide persistence, and it is not replayed for an exception
already thrown during ordinary rollback or recovery.

## Mediator integration

`ResulTus.Workflow` has no Mediator dependency. The integration is a step that dispatches a request
through `IMediator` and returns its `Result`, so the workflow state type and the mediator response
stay aligned without any adapter package.

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Mediator;
using ResulTus.Workflow;

public sealed record WorkflowReserveStock(string OrderId) : IRequest<Result<string>>;

public sealed class WorkflowReserveStockHandler : IRequestHandler<WorkflowReserveStock, Result<string>>
{
    public ValueTask<Result<string>> Handle(WorkflowReserveStock request, CancellationToken cancellationToken)
        => new(Result<string>.Success(request.OrderId + ":reserved"));
}

public static class WorkflowReservation
{
    public static Workflow<string> BuildReservationWorkflow(IMediator mediator)
        => WorkflowBuilder<string>.Create()
            .Then(async (orderId, cancellationToken) =>
                await mediator.Send(new WorkflowReserveStock(orderId), cancellationToken))
            .Build();
}
```

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus.Mediator;

var reservationServices = new ServiceCollection();
reservationServices.AddResulTusMediator();
using var reservationProvider = reservationServices.BuildServiceProvider();
using var reservationScope = reservationProvider.CreateScope();
var reservationMediator = reservationScope.ServiceProvider.GetRequiredService<IMediator>();
var reservationWorkflow = WorkflowReservation.BuildReservationWorkflow(reservationMediator);
var reservationOutcome = await reservationWorkflow.ExecuteAsync("order-1");
```

## Limitations

- The package covers sequential pipelines over one state type, compensations, recovery, conditions,
  branching, bounded iterations, explicit fan-out, errors and cancellation; persistence, scheduling and distributed
  coordination are out of scope.
- Retry, backoff, timeouts and circuit breaking stay in `ResulTus.Resilience` and compose inside a
  step.
- No performance claim is made; each execution uses the async state machine and creates a
  list for its recorded compensations.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).

## Optional execution observation

Call `ExecuteObservedAsync(initialState, observer, cancellationToken)` to receive
`WorkflowObservation` values before and after each started operation. The callback receives only
the structural `Path`, `Operation` (workflow, step, branch, compensation, recovery, loop or parallel) and `Kind`
(started, succeeded, failed, cancelled or faulted). State, error values and exception details
are not exposed.

Paths are stable for the same built structure: top-level zero-based indexes, with
`/true/` or `/false/` and child indexes for branches, and `/iteration/0/` (zero-based)
for loop body paths; parallel branches use `/parallel/0/` and child indexes. Composed sequences are flattened;
repeated uses have distinct positions. Compensations reuse their forward paths and execute
in reverse order; recovery and the enclosing workflow have the paths `recovery` and `workflow`.
A skipped node or unattempted compensation does not emit events. A returned failure emits
`Failed`; a thrown cancellation emits `Cancelled`; other exceptions emit `Faulted`.
The enclosing operation reports the final outcome after cleanup/recovery, including pre-cancellation.

The observer executes inline; it should be fast and safe to share across concurrent executions.
Callbacks are serialized within one execution; events of parallel branches can interleave.
Structural path identities and compensation order are stable. Observer exceptions, including cancellation
exceptions thrown solely by the callback, are ignored and never become workflow errors.
The unchanged `ExecuteAsync` route does not create an observation context or path strings.

### Ambient activity correlation (opt-in)

When a caller already has an activity, call `ExecuteWithActivityAsync(initialState, cancellationToken)`
to attach workflow observations as events on the activity captured at invocation. No new
activity, ActivitySource, listener, exporter or package is required. If no ambient activity exists,
or it does not request all data (`IsAllDataRequested` is false), the ordinary non-observed
execution route is used.

Each event is named `resultus.workflow.operation` and contains exactly the three event attributes
`resultus.workflow.operation`, `resultus.workflow.kind` and `resultus.workflow.path`.
Operation and kind have fixed enum vocabularies, and the structural path is at most 128 characters
(`overflow` replaces longer paths). These events are not span tags or metrics dimensions.
No state, error, exception, actor/request identifier, or SQL data is included. The caller retains
ownership of the activity and the tracing configuration. Use this route for bounded workflows,
because activities retain their events until completion.
