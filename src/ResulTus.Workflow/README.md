# ResulTus.Workflow — typed in-process workflows with compensations and recovery

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Workflow?label=nuget)](https://www.nuget.org/packages/ResulTus.Workflow)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Workflow?label=downloads)](https://www.nuget.org/packages/ResulTus.Workflow)

`ResulTus.Workflow` composes functional, in-process pipelines over a typed state: sequential
synchronous or asynchronous steps transform the state and short-circuit on the first `Result`
failure, compensations of succeeded steps run in reverse order, conditions and branches choose
sub-sequences, explicit bounded independent branches can merge their results, and an optional recovery handler can turn a failure into a successful state. It is
not a distributed engine: no persistence, no scheduler and no dependency beyond `ResulTus`.

## Install

```bash
dotnet add package ResulTus.Workflow
```

## Dependencies

[`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result and
error types. No extra package, no reflection, AOT and trimming enabled. Mediator integration is an
ordinary step that dispatches through `IMediator` and returns its `Result`; no Mediator reference is
added.

## Usage

```csharp
using ResulTus;
using ResulTus.Workflow;

var workflow = WorkflowBuilder<int>.Create()
    .Then(state => Result<int>.Success(state + 1))
    .ThenCompensated(
        state => Result<int>.Success(state * 10),
        state => Result.Success())
    .Build();

var result = await workflow.ExecuteAsync(1);

string outcome = result.Match(
    onSuccess: state => $"state {state}",
    onFailure: error => error.Error.Code);
```

`ExecuteAsync` returns `ValueTask<Result<TState, WorkflowError>>`. An empty workflow succeeds with
the initial state; a built workflow is immutable and every execution keeps its own compensation
list.

## Builder methods

| Method | Effect |
| --- | --- |
| `Then(step)` | Appends a synchronous or asynchronous step. |
| `ThenWorkflow(workflow)` | Appends a reusable same-state workflow without terminal policies to the same compensation stack. |
| `ThenCompensated(step, compensation)` | Appends a step with a compensation that runs if a later step fails. |
| `When(condition, branch)` | Runs the branch only when the predicate accepts the current state. |
| `Branch(condition, onTrue, onFalse)` | Runs one of two branches depending on the current state. |
| `RepeatWhile(condition, maxIterations, body)` | Repeats a body sequentially under an explicit bound. |
| `Parallel(maxConcurrency, createBranchState, merge, branches)` | Runs independent bounded branches and merges their successful states in registration order. |
| `Recover(handler)` | Configures a terminal recovery handler that runs when no compensation failed. |
| `CompensateOnExceptionalTermination(cleanupTimeout, reportFailure)` | Opt into bounded cooperative cleanup when forward execution throws or is canceled. |
| `Build()` | Snapshots the configured nodes and recovery handler into a `Workflow<TState>`. |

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

## Compensations and errors

On failure, the compensations of the steps that succeeded and declared one run in reverse order,
each with the last successful state (or the final local state for a parallel branch). Returned
compensation failures do not stop further attempts and are collected
in execution order in `WorkflowError.CompensationErrors`. A recovery handler runs only when no
compensation failed; its success yields a successful workflow and its failure reports the recovery
error. By default, exceptions, including `OperationCanceledException`, propagate unchanged and do not run
compensations.

```csharp
using ResulTus;
using ResulTus.Workflow;

var failing = WorkflowBuilder<int>.Create()
    .ThenCompensated(
        state => Result<int>.Success(state + 1),
        _ => Result.Failure(Error.Failure("COMPENSATION")))
    .Then(_ => Result<int>.Failure(Error.Failure("STEP")))
    .Build();

var failed = await failing.ExecuteAsync(0);

if (failed.TryGetError(out var error) && error is not null)
{
    Console.WriteLine($"{error.Error.Code}:{error.HasCompensationErrors}");
}
```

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

## Limitations

- Covers sequential pipelines over one state type, compensations, recovery, conditions, branching, bounded iterations,
  explicit bounded fan-out, errors and cancellation; persistence, scheduling and distributed coordination
  are out of scope for the package.
- Retry, backoff, timeouts and circuit breaking stay in `ResulTus.Resilience`.
- No performance claim is made.

## Related packages

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
  types and `Error`.
- [`ResulTus.Mediator`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mediator/README.md)
  — dispatch requests from a workflow step.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Workflow guide](https://github.com/sergteje/ResulTus/blob/main/docs/workflow.md) — steps,
  compensations, failure and recovery, conditions, branching, errors, cancellation and the Mediator
  pattern.

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
