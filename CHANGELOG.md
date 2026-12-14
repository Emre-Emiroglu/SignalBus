## [1.1.0] - 2026-12-14

### Added
- **Claude Agent Skill** (`Skills~/unity-signal-bus`): teaches AI assistants how to design signals, declare, subscribe, unsubscribe and fire them with the static facade or an injected bus, wire the bus in VContainer and ModelViewMediatorController projects, and troubleshoot common problems
  - `SKILL.md`: rules (declaration, pairing subscriptions, exact type routing, the `SignalBus.Runtime.SignalBus` naming pitfall), workflow, quick reference and troubleshooting table with the package's real messages
  - `references/api.md`: every type and member, exact messages, dispatch rules (priority, order, exceptions, re-entrancy), bus lifetime, wiring (static facade, without DI, VContainer, ModelViewMediatorController), extending without editing the package, testing
  - `references/examples.md`: complete examples (player health and game over, score with an injected bus, VContainer root and scene scopes, MVMC mediators and controllers, priorities, one-shot listeners, interface and generic signals, replacing a singleton, tests)
  - `templates/`: starting points for a signal, a static bootstrap, a MonoBehaviour listener, a plain C# listener and VContainer builder extensions
- README section on using the package with AI assistants (the skill is not part of the `.unitypackage`; copy it from the repository)
- README: install instructions for a specific version tag and for the `.unitypackage`
- `ROADMAP.md` with planned features
- Edit Mode tests for subscribing and unsubscribing from inside a receiver

### Changed
- N/A

### Fixed
- `SignalBinding.Invoke`: a receiver that unsubscribed itself (one-shot listener) or subscribed another receiver while the signal was being fired threw `InvalidOperationException: Collection was modified`; each priority group is now copied before it is invoked
- `.unitypackage`: test assembly definitions now reference the Runtime assembly shipped in the package (in 1.0.0 they pointed to a missing GUID, so the tests did not compile)
- README: referred to the package as "HMSignalBus" and to `Declare` instead of `DeclareSignal`
- README: error handling section named the helper methods `ThrowMultipleDeclareException` / `ThrowNotDeclaredException` as exceptions; the thrown type is `InvalidOperationException` (with the actual messages now listed)
- README: `HasDeclared` is only available on `SignalBus`, not on `SignalBusUtilities`; documented `SignalBusUtilities.Initialize()` as a required first call

### Removed
- N/A

## [1.0.0] - 2026-01-29

### Added
- Core SignalBus implementation for event-driven communication.
- Pub-Sub pattern based signal system.
- Runtime module for signal handling (HMSignalBus.Runtime).
- Edit Mode test suite for basic functionality verification.
- Play Mode test suite for runtime behavior testing.
- Unity package configuration and setup.
- Documentation for basic usage and implementation.
- Support for loosely coupled communication between components.
- Full Unity compatibility.
- MIT License implementation.

### Changed
- N/A

### Fixed
- N/A

### Removed
- N/A