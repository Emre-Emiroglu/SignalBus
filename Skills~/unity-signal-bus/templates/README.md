# Templates

Starting points for SignalBus code. Replace the placeholders, rename each file to `{ClassName}.cs`
(e.g. `Signal.cs.txt` → `PlayerDiedSignal.cs`), and move it to the project's folder and namespace
(match existing `Signals/`, `Handlers/`, `Scopes/` folders).

| Placeholder | Meaning | Example |
|---|---|---|
| `__NAMESPACE__` | The project's namespace (match neighbouring files) | `MyGame.Runtime` |
| `__SIGNAL__` | Signal name without the `Signal` suffix, PascalCase | `PlayerDied` |
| `__LISTENER__` | Listener class name, PascalCase | `GameOverHandler` |
| `__DESCRIPTION__` | When the signal is fired (XML comment) | `the player's health reaches zero` |

| File | Becomes | Notes |
|---|---|---|
| `Signal.cs.txt` | `{Signal}Signal` (`readonly struct`) | One per event; several related signals may share one file |
| `SignalBootstrap.cs.txt` | `SignalBootstrap` (static class) | **Static facade only**: `Initialize()` + all declarations; skip if the project already has one |
| `MonoSignalListener.cs.txt` | `{Listener}` (`MonoBehaviour`) | Static facade; subscribes in `OnEnable`, unsubscribes in `OnDisable` |
| `SignalListener.cs.txt` | `{Listener}` (plain C# class) | Injected bus (manual or VContainer entry point) |
| `SignalBusContainerBuilderExtension.cs.txt` | `SignalBusContainerBuilderExtension` | **VContainer only**; skip if the project already has `RegisterSignalBus`/`DeclareSignal` extensions |

Use either the static facade (`SignalBootstrap` + `SignalBusUtilities`) or an injected instance
(`SignalListener` / VContainer extension) for a given signal, never both: they are different buses.

Remember to tell the user the editor steps: add listener components to scene objects (on objects that
stay active while they must listen), and add the scope/installer that declares the signals to the scene.
