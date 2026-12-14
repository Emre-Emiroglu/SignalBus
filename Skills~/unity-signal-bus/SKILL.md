---
name: unity-signal-bus
description: Add, wire and debug event-driven / pub-sub messaging in a Unity project that uses the SignalBus package (com.emreemiroglu.signalbus). Use whenever the user wants to create a new signal or event (e.g. "fire a signal when the player dies", "notify the UI when coins change", "decouple the audio manager"), declare, subscribe, unsubscribe or fire signals, order listeners with priorities, choose between the static SignalBusUtilities facade and an injected SignalBus instance, register the bus in VContainer (LifetimeScope, entry points, declaring signals per scene), use signals between ModelViewMediatorController mediators and controllers, replace C# events, UnityEvents, singletons or FindObjectOfType calls with signals, make one-shot listeners, or write tests for signal-driven code. Also use when debugging "Signal 'X' has already been declared.", "Signal 'X' has not been declared. Please declare it.", "No subscribers for signal 'X'." warnings, InvalidOperationException from DeclareSignal/Subscribe/Fire, NullReferenceException in SignalBusUtilities, listeners that never run, run twice or still run after their object was destroyed (MissingReferenceException), Unsubscribe that does nothing, CS0411 "type arguments cannot be inferred" on Subscribe, CS0118 "'SignalBus' is a namespace but is used like a type", and when the code references SignalBus, SignalBusUtilities, SignalBinding, DeclareSignal, HasDeclared, Fire<TSignal> or the SignalBus.Runtime namespace.
---

# Unity SignalBus

SignalBus (`com.emreemiroglu.signalbus`, Unity 6000.2+) is a small, synchronous, type-keyed
publish/subscribe bus in one namespace, `SignalBus.Runtime`. A **signal** is any C# type
(usually a `readonly struct`); the bus routes a fired instance to every receiver subscribed to
**exactly that type**, highest priority first.

| Type | Kind | Responsibility |
|---|---|---|
| `SignalBus` | `sealed class` (instance) | `DeclareSignal<T>()`, `HasDeclared<T>()`, `Subscribe<T>(Action<T>, priority)`, `Unsubscribe<T>(Action<T>, priority)`, `Fire<T>(T)` |
| `SignalBusUtilities` | `static class` | Global facade over **one** static `SignalBus`: `Initialize()` + the same `DeclareSignal`/`Subscribe`/`Unsubscribe`/`Fire` (no `HasDeclared`); also the error/warning helpers |
| `SignalBinding` | `sealed class` (internal use) | Per-signal receiver list grouped by priority; `Add`, `Remove`, `Invoke`, `HasReceivers` |

```
 DeclareSignal<T>()  ──►  bus knows T
 Subscribe<T>(OnT, priority)  ──►  receiver stored under T / priority
 Fire(new T(...))  ──►  priority 10 receivers ─► priority 0 receivers ─► priority -5 receivers
                        (same priority: subscription order; all synchronous, same frame)
 Unsubscribe<T>(OnT, priority)  ──►  receiver removed (same delegate + same priority)
```

Your job with this skill: design the signal types, pick the access style the project already
uses (static facade, injected instance, VContainer), declare every signal exactly once before use,
pair every `Subscribe` with an `Unsubscribe`, and tell the user any editor steps (bootstrap
object, scope fields, script execution order).

## Hard rules

1. **Check installation and assembly references first.**
   - Installed? Look for `com.emreemiroglu.signalbus` in `Packages/manifest.json` (or
     `packages-lock.json`), or for the package files under `Assets/` (usually `Assets/SignalBus/`)
     if imported as a `.unitypackage`. If missing, tell the user to add it via
     *Package Manager → Add package from git URL* → `https://github.com/Emre-Emiroglu/SignalBus.git`.
   - Assembly `SignalBus.Runtime` is auto-referenced, so `Assembly-CSharp` sees it. Code in its
     **own asmdef** must list `"SignalBus.Runtime"` in `references`, otherwise
     `CS0246 ... 'SignalBus' could not be found`.
2. **Never edit the package.** It is read-only under `Packages/` / `Library/PackageCache/`. Need
   more (a `HasDeclared` on the static facade, "declare if missing", logging)? Write a project-side
   helper or extension (see `references/api.md#extending-without-editing-the-package`).
3. **Name the bus type fully: `SignalBus.Runtime.SignalBus`.** The namespace root `SignalBus` and
   the class `SignalBus` have the same name. With `using SignalBus.Runtime;` at the top of the file,
   a bare `SignalBus` resolves to the **namespace** → `CS0118: 'SignalBus' is a namespace but is
   used like a type`. Write `SignalBus.Runtime.SignalBus` for fields/parameters (as the package's own
   tests and existing projects do), or add an alias such as
   `using Bus = SignalBus.Runtime.SignalBus;`. `SignalBusUtilities` has no such problem
   (`using SignalBus.Runtime;` + `SignalBusUtilities.Fire(...)`).
4. **Declare before use, exactly once per bus.**
   - `Subscribe`, `Unsubscribe` and `Fire` on an undeclared type throw
     `InvalidOperationException: Signal 'X' has not been declared. Please declare it.`
   - Declaring twice throws `InvalidOperationException: Signal 'X' has already been declared.`
     Scene scopes or installers that run again (scene reload, additive scenes) must guard with
     `if (!bus.HasDeclared<X>()) bus.DeclareSignal<X>();` (instance only — the static facade has no
     `HasDeclared`, so declare everything once in a bootstrap right after `Initialize()`).
   - Declare in one central place (bootstrap, root/scene scope), not in each listener.
   - VContainer: build callbacks run in registration order and the first `RegisterEntryPoint` of a
     scope registers the one that calls `Initialize()` — declare (e.g. `builder.DeclareSignal<X>()`
     extension) **before** the first `RegisterEntryPoint` in `Configure`.
5. **The static facade needs `SignalBusUtilities.Initialize()` first.** Until then every facade call
   throws `NullReferenceException` (the static field is null). Calling `Initialize()` again
   **replaces** the bus: all declarations and subscriptions are gone. Recommended:
   `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` bootstrap that
   calls `Initialize()` and declares all signals (runs before any `Awake`, also with domain reload
   disabled). The facade and an injected `new SignalBus()` are **different buses** — never mix them
   for the same signal.
6. **Every `Subscribe` needs the matching `Unsubscribe` — same method, same priority.**
   - Removal compares delegates: use a **method** (`OnPlayerDied`), never a lambda (a new lambda is a
     different delegate → nothing is removed, the old one keeps running).
   - `Unsubscribe` with a different `priority` than the subscription silently does nothing.
   - Pair them: `OnEnable`/`OnDisable` (MonoBehaviour), `Initialize`/`Dispose` (plain classes,
     VContainer entry points, mediators' `SetSubscriptions(bool)`). A destroyed `MonoBehaviour` that
     never unsubscribed is still called → `MissingReferenceException` on its components.
   - The same delegate subscribed twice is called twice; `Unsubscribe` removes one copy.
7. **Type matching is exact (no inheritance).** The key is the **static** type argument `T`. Firing
   `Fire(enemyDied)` where the variable is typed `IGameEvent` uses `IGameEvent`; firing a
   `BossDiedSignal` does **not** reach `EnemyDiedSignal` subscribers. Make the type explicit when it
   matters: `bus.Fire<IGameEvent>(signal)`.
8. **`Subscribe`/`Unsubscribe` need the type argument with method groups:**
   `bus.Subscribe<PlayerDiedSignal>(OnPlayerDied)` — `bus.Subscribe(OnPlayerDied)` gives `CS0411`.
   `Fire(new PlayerDiedSignal())` infers it.
9. **Firing is synchronous and not exception-safe.** Receivers run immediately, in priority order
   (higher number first, default `0`, negatives allowed; equal priority → subscription order). A
   receiver that throws stops the remaining receivers and the exception reaches the `Fire` caller.
   Firing a declared signal with no receivers only logs `No subscribers for signal 'X'.` (warning).
   Receivers may fire other signals (nested, depth-first) and may subscribe/unsubscribe during a fire
   from 1.1.0 on (in 1.0.0 that threw `InvalidOperationException: Collection was modified`).
10. **Main thread only.** Declarations are stored in a `ConcurrentDictionary`, but receiver lists are
    not thread-safe and receivers usually touch Unity objects. Fire from background threads/tasks only
    after switching back to the main thread.
11. **Signals are data.** Prefer `readonly struct` with get-only properties and a constructor
    (no allocation, can't be mutated by a receiver). Name them `{Event}Signal` (`PlayerDiedSignal`,
    `ChangeCurrencySignal`). An empty struct is fine for "something happened" signals.
12. **Follow the package's code style** next to it: `sealed` classes, `#region Fields / ReadonlyFields /
    Getters / Constructor / Core / Executes / SignalReceivers / Cycle` blocks, `_camelCase` private
    fields, `[SerializeField] private` + getters, receivers named `On{Signal}` (`OnPlayerDiedSignal`).
    Match the project's namespace and folder layout (e.g. `Signals/{Area}/{Area}Signals.cs`).

## Workflow: adding a signal

1. **Explore.** `grep -rn "DeclareSignal\|SignalBusUtilities\|SignalBus.Runtime.SignalBus" Assets`
   to find: the access style (static facade vs. injected instance), where signals are declared
   (bootstrap, `LifetimeScope.Configure`, an extension like `builder.DeclareSignal<T>()`), where
   signal types live, and the listener base classes the project already has (e.g. a
   `SignalListener` with `SetSubscriptions(bool)`). Follow them.
2. **Define the signal** (`templates/Signal.cs.txt`): payload as get-only properties. Reuse an
   existing signal if one already carries the event.
3. **Declare it** next to the existing declarations (same bus, same place). Scene-level
   declarations need the `HasDeclared` guard if the scope can run more than once.
4. **Fire it** where the event happens (controller, handler, gameplay component).
5. **Subscribe** in every listener, with the matching unsubscribe (`templates/SignalListener.cs.txt`
   for plain classes / VContainer entry points, `templates/MonoSignalListener.cs.txt` for
   MonoBehaviours, `SetSubscriptions(bool)` in ModelViewMediatorController mediators). Use a
   priority only when order matters (e.g. save before UI refresh); document why.
6. **Tell the user the editor steps**: add the bootstrap/scope object to the first scene, assign
   serialized references, make sure the object that declares runs before the ones that subscribe
   (or use the `RuntimeInitializeOnLoadMethod` bootstrap).

Full, realistic examples (static bootstrap + HUD, manual composition root, VContainer root and
scene scopes, MVMC mediators/controllers, priorities, one-shot listeners, interface signals,
tests): `references/examples.md`. Exact API, behaviour and edge cases: `references/api.md`.

## Quick reference

```csharp
using SignalBus.Runtime;
using UnityEngine;

// Signal
public readonly struct PlayerDiedSignal
{
    public int Score { get; }
    public PlayerDiedSignal(int score) => Score = score;
}

// Static facade: bootstrap (once, before any scene object)
public static class SignalBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        SignalBusUtilities.Initialize();
        SignalBusUtilities.DeclareSignal<PlayerDiedSignal>();
    }
}

// Listener
public sealed class GameOverPanel : MonoBehaviour
{
    private void OnEnable() => SignalBusUtilities.Subscribe<PlayerDiedSignal>(OnPlayerDiedSignal);
    private void OnDisable() => SignalBusUtilities.Unsubscribe<PlayerDiedSignal>(OnPlayerDiedSignal);
    private void OnPlayerDiedSignal(PlayerDiedSignal signal) => Debug.Log($"Score: {signal.Score}");
}

// Sender
SignalBusUtilities.Fire(new PlayerDiedSignal(1200));

// Injected instance (VContainer / manual); note the full type name
public sealed class ScoreHandler : System.IDisposable
{
    private readonly SignalBus.Runtime.SignalBus _signalBus;
    public ScoreHandler(SignalBus.Runtime.SignalBus signalBus)
    {
        _signalBus = signalBus;
        _signalBus.Subscribe<PlayerDiedSignal>(OnPlayerDiedSignal, priority: 10); // before UI (0)
    }
    public void Dispose() => _signalBus.Unsubscribe<PlayerDiedSignal>(OnPlayerDiedSignal, priority: 10);
    private void OnPlayerDiedSignal(PlayerDiedSignal signal) { /* save high score */ }
}
```

## Troubleshooting

| Symptom | Cause → fix |
|---|---|
| `InvalidOperationException: Signal 'X' has not been declared. Please declare it.` | `Subscribe`/`Unsubscribe`/`Fire` before `DeclareSignal<X>()` on **that** bus: declaration runs later (execution order), lives in another scope/bus (facade vs. instance, two `new SignalBus()`), or the facade was re-`Initialize()`d. Also when the static type differs (`Fire` of a variable typed as a base class/interface). Declare centrally before any listener runs. |
| `InvalidOperationException: Signal 'X' has already been declared.` | Declared twice on the same bus: in each listener, or a scene scope/installer that runs again on scene reload. Declare once centrally, or guard with `HasDeclared<X>()` (instance), or re-`Initialize()` the facade first. |
| `NullReferenceException` inside `SignalBusUtilities.*` | `SignalBusUtilities.Initialize()` was never called (or runs after the caller). Use the `RuntimeInitializeOnLoadMethod` bootstrap. |
| Warning `No subscribers for signal 'X'.` | Fired while nobody is subscribed to `X` on this bus: listener not enabled/initialized yet or already disabled, listener subscribed on another bus or to another type. Harmless if expected (optional listeners); otherwise subscribe earlier (`OnEnable`, entry point `Initialize`) or fire later (`Start`, `IStartable`). |
| Listener never runs | Subscribed to a different type (base/interface vs. concrete), different bus instance, subscription code never executed (`Initialize` of an entry point/mediator not called, component disabled), or a higher-priority receiver threw. |
| Listener runs twice | Subscribed twice (both `Awake` and `OnEnable`, `Initialize` called twice, duplicate registration, two components). |
| Listener still runs after the object is gone, `MissingReferenceException` | No `Unsubscribe` in `OnDisable`/`OnDestroy`/`Dispose`, or the unsubscribe used a lambda or a different priority (silent no-op). |
| `Unsubscribe` does nothing | Lambda instead of method; priority differs from the subscription; different bus; different `T`. |
| `InvalidOperationException: Collection was modified` during `Fire` | Package 1.0.0: a receiver subscribed/unsubscribed the same signal while it was being fired. Update to 1.1.0+, or defer the change. |
| Later receivers skipped, exception from `Fire` | A receiver threw; `Fire` does not catch. Fix the receiver or guard inside it. |
| `CS0118 'SignalBus' is a namespace but is used like a type` | Bare `SignalBus` with `using SignalBus.Runtime;`. Write `SignalBus.Runtime.SignalBus` or use an alias. |
| `CS0411 The type arguments for method 'Subscribe<TSignal>...' cannot be inferred` | Method group without type argument: `Subscribe<X>(OnX)`. |
| `CS0246 'SignalBus' could not be found` | Project asmdef doesn't reference `SignalBus.Runtime`. |
| Stale listeners / "already declared" after entering Play Mode twice | *Enter Play Mode Options* with domain reload disabled keeps static state; call `SignalBusUtilities.Initialize()` from a `SubsystemRegistration` bootstrap (and reset project-side static caches the same way). |

## Tests

`SignalBus` is a plain C# class: create `new SignalBus.Runtime.SignalBus()` per test in `[SetUp]`
(no static state), declare, subscribe, fire, assert — EditMode is enough. For code that uses the
static facade call `SignalBusUtilities.Initialize()` in `[SetUp]` (it resets everything). Expect the
"no subscribers" warning with `LogAssert.Expect(LogType.Warning, "No subscribers for signal 'X'.")`.
Test asmdefs must reference `SignalBus.Runtime` (plus `UnityEngine.TestRunner`,
`UnityEditor.TestRunner`, `nunit.framework.dll`) and the project's own assembly.
See `references/examples.md#9-tests`.
