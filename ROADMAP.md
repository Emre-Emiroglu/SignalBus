# SignalBus Roadmap

Planned work after **1.1.0**. Items are grouped by target version; minor versions (1.x) stay
backward compatible, breaking changes wait for 2.0. Order inside a group is the suggested priority.

## 1.2.0 — Safer declarations and facade parity

- `SignalBusUtilities.HasDeclared<TSignal>()` and `SignalBusUtilities.IsInitialized`, so the static facade can guard declarations like the instance API.
- `TryDeclareSignal<TSignal>()` (declare if missing, returns whether it declared) on `SignalBus` and the facade, replacing project-side `HasDeclared` + `DeclareSignal` helpers.
- Clear `InvalidOperationException` ("SignalBusUtilities is not initialized. Call Initialize() first.") instead of a `NullReferenceException` when the facade is used before `Initialize()`.
- Argument checks: `Subscribe` / `Unsubscribe` with a `null` receiver throw `ArgumentNullException` instead of failing on the next fire.

## 1.3.0 — Subscriptions and diagnostics

- `Subscribe` overload returning an `IDisposable` subscription token (unsubscribes with the right priority, works with lambdas).
- `UnsubscribeAll(object target)` to remove every receiver of a destroyed object in one call.
- Option to disable or redirect the "No subscribers for signal" warning (per signal or globally).
- Signal names in messages use the full, readable type name (namespace, nested and generic types).
- Optional exception isolation: keep invoking remaining receivers when one throws, then rethrow or log (`AggregateException`).

## 1.4.0 — Performance and tooling

- Allocation-free firing: cache the priority order on subscribe/unsubscribe instead of sorting and copying on every fire.
- Editor window listing declared signals, receivers per priority and recent fires during Play Mode.
- Reset of the static facade on entering Play Mode (domain reload disabled) built into the package.

## 2.0.0 — Breaking changes (only when needed)

- Rename the `SignalBus` class (e.g. `SignalBusService`) or the namespace so that `using SignalBus.Runtime;` + `SignalBus` no longer resolves to the namespace (`CS0118`).
- Make `SignalBinding` and the `Throw*`/`Log*` helpers of `SignalBusUtilities` internal.
- Revisit routing by base type / interface (opt-in).

## Ongoing

- Keep the AI agent skill (`Skills~/unity-signal-bus`) in sync with every API change.
- Add evaluation prompts for the skill (new signal with the static facade, VContainer scope wiring, MVMC mediator subscriptions, debugging "has not been declared") and check them on each release.
- Continuous integration running Edit/Play Mode tests (e.g. GameCI).
