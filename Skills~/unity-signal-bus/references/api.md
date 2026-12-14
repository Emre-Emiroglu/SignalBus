# SignalBus API reference

Package: `com.emreemiroglu.signalbus` · Assembly: `SignalBus.Runtime` (auto-referenced, no
dependencies besides `UnityEngine` for one `Debug.LogWarning`) · Namespace: `SignalBus.Runtime`.

## Contents
- [Signals (your types)](#signals-your-types)
- [SignalBus](#signalbus)
- [SignalBusUtilities](#signalbusutilities)
- [SignalBinding](#signalbinding)
- [Messages and exceptions](#messages-and-exceptions)
- [Dispatch rules](#dispatch-rules)
- [Naming: `SignalBus.Runtime.SignalBus`](#naming-signalbusruntimesignalbus)
- [Lifetime and ownership of the bus](#lifetime-and-ownership-of-the-bus)
- [Wiring: static facade](#wiring-static-facade)
- [Wiring: without DI (injected instance)](#wiring-without-di-injected-instance)
- [Wiring: VContainer](#wiring-vcontainer)
- [Wiring: ModelViewMediatorController](#wiring-modelviewmediatorcontroller)
- [Extending without editing the package](#extending-without-editing-the-package)
- [Testing](#testing)

## Signals (your types)

Any type can be a signal; there is no base class, interface or constraint. The bus is keyed by
`typeof(TSignal)`.

```csharp
public readonly struct ChangeCurrencySignal
{
    #region Properties
    public CurrencyTypes CurrencyType { get; }
    public int Amount { get; }
    public bool IsSet { get; }
    #endregion

    #region Constructor
    public ChangeCurrencySignal(CurrencyTypes currencyType, int amount, bool isSet)
    {
        CurrencyType = currencyType;
        Amount = amount;
        IsSet = isSet;
    }
    #endregion
}

public readonly struct PlayGameSignal { }   // payload-less "event happened" signal
```

- `readonly struct`: no allocation per fire (receivers are `Action<TSignal>`, so no boxing either),
  receivers can't change the data seen by later receivers.
- A `class` signal works too; then every receiver gets the **same** instance (a receiver could
  mutate it for the next ones — avoid, or do it on purpose with priorities).
- Generic signal types are distinct per argument (`ValueChangedSignal<int>` ≠
  `ValueChangedSignal<float>`); each needs its own declaration.

## SignalBus

`public sealed class SignalBus` — public parameterless constructor; no static state; one bus per
instance.

| Member | Behaviour |
|---|---|
| `SignalBus()` | Empty bus, nothing declared. |
| `bool HasDeclared<TSignal>()` | `true` if `typeof(TSignal)` was declared on this bus. Never throws. |
| `void DeclareSignal<TSignal>()` | Registers the type with an empty receiver list. Already declared → throws `InvalidOperationException("Signal '{Name}' has already been declared.")`. There is **no** un-declare. |
| `void Subscribe<TSignal>(Action<TSignal> receiver, int priority = 0)` | Adds `receiver` under `priority`. Not declared → throws `InvalidOperationException("Signal '{Name}' has not been declared. Please declare it.")`. No null check (a `null` receiver is stored and throws `NullReferenceException` on fire). Duplicates are allowed (called once per subscription). |
| `void Unsubscribe<TSignal>(Action<TSignal> receiver, int priority = 0)` | Removes the **first** equal delegate from the list of **that** priority. Not declared → throws (same message as above). Receiver not found or wrong priority → silent no-op. Empty priority groups are removed. |
| `void Fire<TSignal>(TSignal signal)` | Not declared → throws (same message). Declared but no receivers → `Debug.LogWarning("No subscribers for signal '{Name}'.")`, nothing else. Otherwise invokes every receiver synchronously (see [Dispatch rules](#dispatch-rules)). |

`{Name}` is `Type.Name`: no namespace, nested types show only the inner name, generic types show
the arity (`` ValueChangedSignal`1 ``).

## SignalBusUtilities

`public static class SignalBusUtilities` — a global facade over one `private static SignalBus`.

| Member | Behaviour |
|---|---|
| `static void Initialize()` | `_signalBus = new SignalBus()`. Calling it again **replaces** the bus: every declaration and subscription is dropped. |
| `static void DeclareSignal<TSignal>()` | Forwards to the bus. Before `Initialize()` → `NullReferenceException`. |
| `static void Subscribe<TSignal>(Action<TSignal> receiver, int priority = 0)` | Forwards. Before `Initialize()` → `NullReferenceException`. |
| `static void Unsubscribe<TSignal>(Action<TSignal> receiver, int priority = 0)` | Forwards. Before `Initialize()` → `NullReferenceException`. Careful in `OnDisable`/`OnDestroy` during application quit or after a re-`Initialize()` (then: "has not been declared"). |
| `static void Fire<TSignal>(TSignal signal)` | Forwards. Before `Initialize()` → `NullReferenceException`. |
| `static void ThrowMultipleDeclareException(Type signalType)` | Throws `InvalidOperationException("Signal '{Name}' has already been declared.")`. Used by `SignalBus`; public but not meant for game code. |
| `static void ThrowNotDeclaredException(Type signalType)` | Throws `InvalidOperationException("Signal '{Name}' has not been declared. Please declare it.")`. |
| `static void LogNoSubscriberWarning(Type signalType)` | `Debug.LogWarning("No subscribers for signal '{Name}'.")`. |

Notes:
- There is **no** `SignalBusUtilities.HasDeclared<T>()` and no way to get the underlying
  `SignalBus` instance. Declare everything once, right after `Initialize()`.
- The facade's bus and any `new SignalBus()` you create are unrelated.
- Static state survives entering Play Mode when domain reload is disabled (*Enter Play Mode
  Options*). Call `Initialize()` from
  `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` so every Play
  Mode session starts clean.

## SignalBinding

`public sealed class SignalBinding` — used internally by `SignalBus` (one per declared type). Public,
but game code normally never touches it.

| Member | Behaviour |
|---|---|
| `void Add(Delegate receiver, int priority = 0)` | Appends to the list of `priority` (created on demand). |
| `void Remove(Delegate receiver, int priority = 0)` | Removes the first equal delegate from that priority's list; removes the list when empty; unknown priority → no-op. |
| `void Invoke<TSignal>(TSignal signal)` | Calls every receiver as `((Action<TSignal>)receiver)(signal)`, priorities descending, list order inside a priority. A receiver of another delegate type → `InvalidCastException` (impossible through `SignalBus`). |
| `bool HasReceivers()` | `true` if any priority list is non-empty. |

## Messages and exceptions

| Text (exact) | Type | Thrown/logged by |
|---|---|---|
| `Signal '{Name}' has already been declared.` | `InvalidOperationException` | `DeclareSignal` on a declared type |
| `Signal '{Name}' has not been declared. Please declare it.` | `InvalidOperationException` | `Subscribe`, `Unsubscribe`, `Fire` on an undeclared type |
| `No subscribers for signal '{Name}'.` | `Debug.LogWarning` | `Fire` on a declared type without receivers |
| (none) | `NullReferenceException` | any `SignalBusUtilities` call before `Initialize()` |
| `Collection was modified; enumeration operation may not execute.` | `InvalidOperationException` | **1.0.0 only**: subscribing/unsubscribing a signal from one of its receivers while it is fired |

The README of 1.0.0 called the exceptions `ThrowMultipleDeclareException` / `ThrowNotDeclaredException`;
those are the helper **methods**, the exception type is `InvalidOperationException`.

## Dispatch rules

- **Synchronous**: `Fire` returns after every receiver ran, in the same frame, on the caller's thread.
- **Order**: priority descending (`10` before `0` before `-5`); equal priority → subscription order.
  Re-subscribing moves a receiver to the end of its priority group.
- **Exact type**: only receivers of `typeof(TSignal)` (the static type argument) run. No base-class,
  interface or generic-variance routing. `Fire(x)` infers `TSignal` from the variable's declared type.
- **Exceptions** propagate out of `Fire`; receivers after the throwing one do not run.
- **Re-entrancy**: a receiver may `Fire` other signals (or the same one — beware infinite
  recursion → `StackOverflowException`); nested fires complete before the outer fire continues.
- **Changes during a fire (1.1.0+)**: each priority group is copied right before it is invoked.
  - Unsubscribing a receiver of the group that is running: it is still called in this fire if it
    hadn't run yet; gone from the next fire.
  - Unsubscribing a receiver of a lower priority group that hasn't run yet: not called in this fire.
  - Subscribing: to a priority group that hasn't run yet and already exists → called in this fire;
    to the running group, a higher group or a new priority → from the next fire.
  - 1.0.0 threw `InvalidOperationException: Collection was modified` when the running group changed.
- **Threading**: not thread-safe for concurrent `Subscribe`/`Unsubscribe`/`Fire`; use the main thread.
- **Allocations**: a fire sorts the priority groups and copies each group (small allocations);
  don't fire thousands of signals per frame (per-bullet, per-particle) — call methods directly there.

## Naming: `SignalBus.Runtime.SignalBus`

The class `SignalBus` lives in the namespace `SignalBus.Runtime`, whose root is also called
`SignalBus`. C# looks up a simple name in the enclosing namespaces (the global namespace contains
the namespace `SignalBus`) before it applies `using` directives of the same file level, so:

```csharp
using SignalBus.Runtime;

public sealed class Foo
{
    private readonly SignalBus _bus;                    // CS0118: 'SignalBus' is a namespace but is used like a type
    private readonly SignalBus.Runtime.SignalBus _ok;   // fine (style used by the package and existing projects)
}
```

Alternatives: `using Bus = SignalBus.Runtime.SignalBus;` (alias name must not be `SignalBus`), or
put `using SignalBus.Runtime;` **inside** your own `namespace MyGame { ... }` block (using directives
of that namespace are searched before the global namespace's members). Inside a namespace that
itself starts with `SignalBus.` (e.g. `SignalBus.Tests`), `SignalBus` resolves to the namespace too.
`SignalBusUtilities` and `SignalBinding` are unaffected.

## Lifetime and ownership of the bus

| Style | Who creates the bus | Who declares | Typical use |
|---|---|---|---|
| Static facade | `SignalBusUtilities.Initialize()` | a bootstrap, right after `Initialize()` | Small projects, prototypes, no DI |
| Injected instance | a composition root (`new SignalBus.Runtime.SignalBus()`) | the composition root | No DI, but testable classes |
| VContainer | `builder.Register<SignalBus.Runtime.SignalBus>(Lifetime.Singleton)` in the root scope | root scope for global signals; scene scopes for scene signals (with `HasDeclared` guard) | Projects using VContainer (e.g. with ModelViewMediatorController) |

- One bus per application is the norm. Several buses (e.g. one per match) are fine if every
  participant gets the same instance.
- Declarations live as long as the bus. A scene scope declaring into a root-scope bus leaves its
  declarations behind when the scene unloads → the next load must not declare again (guard).
- Subscriptions live until removed. The bus holds strong references to receivers (and therefore to
  their targets): an object that never unsubscribes is never garbage collected and keeps receiving.

## Wiring: static facade

```csharp
using SignalBus.Runtime;
using UnityEngine;

public static class GameSignalsBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        SignalBusUtilities.Initialize();

        SignalBusUtilities.DeclareSignal<PlayerDiedSignal>();
        SignalBusUtilities.DeclareSignal<CoinsChangedSignal>();
    }
}
```

- `SubsystemRegistration` runs before the first scene loads, before any `Awake`/`OnEnable`, and on
  every Play Mode start (also without domain reload). No scene object needed.
- Alternative: a bootstrap `MonoBehaviour` in the first scene with `[DefaultExecutionOrder(-1000)]`
  calling the same code in `Awake` (must not run again on scene reload — e.g. `DontDestroyOnLoad`
  plus a static guard).
- Listeners: `OnEnable` → `Subscribe`, `OnDisable` → `Unsubscribe`.

## Wiring: without DI (injected instance)

```csharp
using UnityEngine;

public sealed class GameInstaller : MonoBehaviour
{
    #region Fields
    [Header("Game Installer Fields")]
    [SerializeField] private HudView hudView;
    private SignalBus.Runtime.SignalBus _signalBus;
    private ScoreHandler _scoreHandler;
    #endregion

    #region Cycle
    private void Awake()
    {
        _signalBus = new SignalBus.Runtime.SignalBus();
        _signalBus.DeclareSignal<EnemyKilledSignal>();

        _scoreHandler = new ScoreHandler(_signalBus);   // subscribes in Initialize
        _scoreHandler.Initialize();
        hudView.Construct(_signalBus);                  // MonoBehaviour: subscribes in OnEnable
    }
    private void OnDestroy() => _scoreHandler.Dispose();
    #endregion
}
```

`MonoBehaviour`s that get the bus via a `Construct` method and subscribe in `OnEnable` must handle
`OnEnable` running before `Construct` (guard `if (_signalBus == null) return;` and subscribe at the
end of `Construct` if already enabled) — or subscribe at the end of `Construct` and unsubscribe in
`OnDestroy`.

## Wiring: VContainer

Root scope (lives for the whole application, e.g. on a `DontDestroyOnLoad` object, parent of scene
scopes):

```csharp
builder.Register<SignalBus.Runtime.SignalBus>(Lifetime.Singleton).AsSelf();
```

Declaring from scopes: resolve the bus after the container is built. Pattern used in real projects
(an extension class in the project, not in the package):

```csharp
using VContainer;

public static class SignalBusContainerBuilderExtensions
{
    public static void RegisterSignalBus(this IContainerBuilder builder) =>
        builder.Register<SignalBus.Runtime.SignalBus>(Lifetime.Singleton).AsSelf();

    public static void DeclareSignal<TSignal>(this IContainerBuilder builder) =>
        builder.RegisterBuildCallback(container =>
        {
            SignalBus.Runtime.SignalBus signalBus = container.Resolve<SignalBus.Runtime.SignalBus>();

            if (!signalBus.HasDeclared<TSignal>())
                signalBus.DeclareSignal<TSignal>();
        });
}
```

- **Order matters.** Build callbacks run after the scope's container is built, **in registration
  order**, and the first `RegisterEntryPoint<T>()` of a scope registers the callback that calls every
  entry point's `IInitializable.Initialize()`. So call `builder.DeclareSignal<T>()` **before** the
  first `RegisterEntryPoint` in `Configure`; otherwise listeners subscribing in `Initialize()` throw
  "has not been declared" (VContainer logs it through its entry point exception handler and continues).
  Alternatives: subscribe in `IPostInitializable.PostInitialize()`/`IStartable.Start()`, or declare
  in the scope that owns the bus with `RegisterInstance` of a bus you created and declared in `Configure`.
- Don't cache the bus in a `static` field of the extension (some projects do): with domain reload
  disabled the field still holds the previous Play Mode session's bus.
- Child (scene) scopes resolve the parent's singleton bus; the `HasDeclared` guard makes scene
  reloads safe.
- Listeners: plain classes implementing `VContainer.Unity.IInitializable` and `System.IDisposable`,
  registered with `builder.RegisterEntryPoint<T>()` — subscribe in `Initialize()`, unsubscribe in
  `Dispose()` (called when the scope is destroyed). Without `IInitializable` + `RegisterEntryPoint`
  `Initialize()` is never called.
- Firing at scene start: after the container is built, e.g. in the scope's `Start()`:
  `Container.Resolve<SignalBus.Runtime.SignalBus>().Fire(new InitializeGameSignal());`, or from an
  entry point's `IStartable.Start()` (runs after all `Initialize()` calls).
- `MonoBehaviour` listeners get the bus via `[Inject] public void Construct(SignalBus.Runtime.SignalBus signalBus)`
  (scene objects registered with `RegisterComponentInHierarchy<T>()` or `autoInjectGameObjects`).

## Wiring: ModelViewMediatorController

- **Mediators** subscribe/unsubscribe in `SetSubscriptions(bool isSubscribed)` and route signals to
  controllers (`OnChangeUIPanelSignal(ChangeUIPanelSignal signal) => _activationController.Execute(signal.UIPanelType);`).
- **Controllers** fire signals (`_signalBus.Fire(new PlayGameSignal());`) and never subscribe.
- Both receive `SignalBus.Runtime.SignalBus` through the constructor.

## Extending without editing the package

The package is read-only; add helpers in the project.

```csharp
using System;

public static class SignalBusExtensions
{
    /// Declares the signal unless it is already declared.
    public static void DeclareSignalIfMissing<TSignal>(this SignalBus.Runtime.SignalBus signalBus)
    {
        if (!signalBus.HasDeclared<TSignal>())
            signalBus.DeclareSignal<TSignal>();
    }

    /// Fires only when the signal is declared (no exception), e.g. from optional systems.
    public static bool TryFire<TSignal>(this SignalBus.Runtime.SignalBus signalBus, TSignal signal)
    {
        if (!signalBus.HasDeclared<TSignal>())
            return false;

        signalBus.Fire(signal);

        return true;
    }

    /// Subscribes and returns a token that unsubscribes on Dispose (works with lambdas).
    public static IDisposable SubscribeScoped<TSignal>(this SignalBus.Runtime.SignalBus signalBus,
        Action<TSignal> receiver, int priority = 0)
    {
        signalBus.Subscribe(receiver, priority);

        return new Subscription<TSignal>(signalBus, receiver, priority);
    }

    private sealed class Subscription<TSignal> : IDisposable
    {
        private readonly SignalBus.Runtime.SignalBus _signalBus;
        private readonly Action<TSignal> _receiver;
        private readonly int _priority;
        private bool _isDisposed;

        public Subscription(SignalBus.Runtime.SignalBus signalBus, Action<TSignal> receiver, int priority)
        {
            _signalBus = signalBus;
            _receiver = receiver;
            _priority = priority;
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _signalBus.Unsubscribe(_receiver, _priority);
        }
    }
}
```

The static facade cannot be extended this way (its bus is private). If a project needs
`HasDeclared` with the facade, keep its own static `HashSet<Type>` of declared types next to the
bootstrap, or switch to an injected instance.

## Testing

- Create `new SignalBus.Runtime.SignalBus()` in `[SetUp]`; no cleanup needed.
- Facade-based code: `SignalBusUtilities.Initialize()` in `[SetUp]` gives a fresh bus per test.
- `Fire` without receivers logs a warning; Unity's test runner fails only on unexpected
  **errors/exceptions**, but to assert it use
  `LogAssert.Expect(LogType.Warning, "No subscribers for signal 'X'.")` (`UnityEngine.TestTools`).
- Exceptions: `Assert.Throws<InvalidOperationException>(() => bus.Fire(new X()))`.
- Asmdef: reference `SignalBus.Runtime`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner` (EditMode),
  `nunit.framework.dll` (precompiled, `overrideReferences: true`), `UNITY_INCLUDE_TESTS` define
  constraint, and the project's own assembly.
