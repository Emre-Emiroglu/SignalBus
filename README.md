# SignalBus
SignalBus is an event-driven package based on the pub-sub pattern that ensures loosely coupled communication between classes and components. When a signal is fired, all classes and components that subscribe to this signal are notified. In this way, it provides loose coupling between classes and components and provides a more flexible and sustainable architecture.

## Features
SignalBus manages signal declarations, subscriptions, and firing.
* HasDeclared: Checks whether a specific signal type has been declared in the SignalBus.
* DeclareSignal: Declares a new signal type. A signal must be declared before it is subscribed to, unsubscribed from or fired, and only once per SignalBus.
* Subscribe: Allows subscribing to a signal. When the signal is fired, the specified callback is invoked. The priority parameter allows you to specify which of the subscribers will be notified first.
* Unsubscribe: Allows unsubscribing from a signal. If you have changed the priority parameter when subscribing to a signal, you must specify the same value when unsubscribing.
* Fire: Fires a signal and notifies all subscribers.

SignalBusUtilities is a static helper class designed to centrally manage the core functions of the SignalBus.
* Construct the SignalBus: It holds a SignalBus field and is responsible for ensuring the proper construction of SignalBus. `SignalBusUtilities.Initialize()` must be called before the classes or components that will use it; calling it again replaces the SignalBus (all declarations and subscriptions are dropped).
* Centrally manage the core functions of the SignalBus: Classes and components that wish to use SignalBus methods can simply call the methods of SignalBusUtilities (`DeclareSignal`, `Subscribe`, `Unsubscribe`, `Fire`), which are named the same as the SignalBus methods. `HasDeclared` is only available on a SignalBus instance.

SignalBinding is responsible for managing the subscription and invocation of signals. It is used internally by SignalBus. It allows prioritizing subscribers and ensures that signals are delivered in the correct order.
* Add: Adds a receiver for the signal with a specified priority.
* Remove: Removes a receiver from the signal's invocation list. If the receiver has been subscribed with a priority, the same priority must be used when removing it.
* Invoke: Calls all subscribed methods in order of priority (highest first; equal priorities in subscription order) when a signal is fired. Receivers may subscribe or unsubscribe while the signal is being fired.
* HasReceivers: Checks whether the signal has any active subscribers.

AI Agent Skill: A Claude skill (`Skills~/unity-signal-bus`) that teaches AI coding assistants how to build signal-driven code with the package (see [Using with AI assistants](#using-with-ai-assistants-claude-skill)).

## Getting Started
Install via UPM with git URL

`https://github.com/Emre-Emiroglu/SignalBus.git`

To install a specific version, append its tag, e.g. `https://github.com/Emre-Emiroglu/SignalBus.git#SignalBus-1.1.0`.

Or download the `.unitypackage` from the [Releases](https://github.com/Emre-Emiroglu/SignalBus/releases) page and import it via *Assets → Import Package → Custom Package*. It is installed under `Assets/SignalBus/`.

Clone the repository
```bash
git clone https://github.com/Emre-Emiroglu/SignalBus.git
```
This project is developed using Unity version 6000.2.6f2.

## Usage
To use the SignalBus package, you first need to initialize the SignalBus and declare a signal type. Then, you can subscribe to the signal and trigger it when necessary.
* Example usage:
  * Initialize: Construct the SignalBus once, before anything uses it (e.g. in a bootstrap):
    ```csharp
    SignalBusUtilities.Initialize();
    ```
  * Signal Declare: Declare your signal type:
    ```csharp
    SignalBusUtilities.DeclareSignal<MySignal>();
    ```
  * Subscribing (Subscribe): Subscribe to the signal:
    ```csharp
    SignalBusUtilities.Subscribe<MySignal>(OnSignalReceived);
    
    SignalBusUtilities.Subscribe<MySignal>(OnSignalReceived, 1);
    ```
  * Unsubscribing (Unsubscribe): Unsubscribe from the signal:
    ```csharp
    SignalBusUtilities.Unsubscribe<MySignal>(OnSignalReceived);
    
    SignalBusUtilities.Unsubscribe<MySignal>(OnSignalReceived, 1);
    ```
  * Firing the Signal (Fire): Fire the signal and notify subscribers:
    ```csharp
    SignalBusUtilities.Fire(new MySignal());
    ```
  * Using a SignalBus instance instead of the static utilities (e.g. with dependency injection). The namespace and the class share the name `SignalBus`, so use the full type name:
    ```csharp
    SignalBus.Runtime.SignalBus signalBus = new SignalBus.Runtime.SignalBus();
    
    signalBus.DeclareSignal<MySignal>();
    signalBus.Subscribe<MySignal>(OnSignalReceived);
    signalBus.Fire(new MySignal());
    ```
* Error handling:
    * If a signal is declared multiple times, an `InvalidOperationException` is thrown (via `ThrowMultipleDeclareException`): `Signal 'MySignal' has already been declared.`
    * If a signal is subscribed to, unsubscribed from or fired without being declared, an `InvalidOperationException` is thrown (via `ThrowNotDeclaredException`): `Signal 'MySignal' has not been declared. Please declare it.`
    * If a fired signal has no subscribers, a warning is logged (via `LogNoSubscriberWarning`): `No subscribers for signal 'MySignal'.`
    * If `SignalBusUtilities` is used before `SignalBusUtilities.Initialize()`, a `NullReferenceException` is thrown.

## Using with AI assistants (Claude Skill)
The package ships an [Agent Skill](https://docs.claude.com/en/docs/agents-and-tools/agent-skills/overview) in
`Skills~/unity-signal-bus/` that teaches AI coding assistants (Claude Code, Claude.ai, etc.) how to design signals,
declare, subscribe, unsubscribe and fire them (static utilities or an injected SignalBus), wire the SignalBus in VContainer
and ModelViewMediatorController projects and troubleshoot common problems.
(The `~` suffix makes Unity ignore the folder, so it adds nothing to your project build.)

The skill contains:
- `SKILL.md` – rules, workflow, quick reference and troubleshooting
- `references/api.md` – every type and member, exact messages, dispatch rules, bus lifetime and wiring
- `references/examples.md` – complete examples (player health and game over, injected bus, VContainer scopes, MVMC mediators and controllers, priorities, one-shot listeners, interface and generic signals, replacing a singleton, tests)
- `templates/` – starting points for a signal, a static bootstrap, a MonoBehaviour listener, a plain C# listener and VContainer builder extensions

**Claude Code** – copy the folder into your Unity project's skills directory:

```bash
mkdir -p .claude/skills && cp -r Packages/com.emreemiroglu.signalbus/Skills~/unity-signal-bus .claude/skills/
```

If the package was installed via git URL, it lives in `Library/PackageCache/com.emreemiroglu.signalbus@<hash>/` instead;
or clone this repository and copy the folder from there. Use `~/.claude/skills/` to make it available in all projects.

> **Installed from a `.unitypackage`?** The skill is not included there: Unity does not import or export folders ending
> with `~`. Copy `Skills~/unity-signal-bus` from this repository instead.

**Claude.ai / Claude Desktop** – zip the `unity-signal-bus` folder and upload it under *Settings → Capabilities → Skills*.

Then just ask, e.g. *"Fire a signal when the player dies and show the game over panel"*, *"Register the SignalBus in my VContainer scopes"*,
*"Replace the AudioManager singleton calls with signals"* or *"Why do I get 'Signal has not been declared'?"*.

## Roadmap
Planned features for upcoming versions are listed in [ROADMAP.md](ROADMAP.md).

## Acknowledgments
Special thanks to the Unity community for their invaluable resources and tools.

For more information, visit the GitHub repository.
