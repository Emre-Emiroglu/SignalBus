# SignalBus examples

Complete, game-oriented examples. Each block is a full file; adapt names and namespaces to the
project. Signal types are `readonly struct`s; receivers are methods named `On{Signal}`.

## Contents
- [1. Player health and game over (static facade)](#1-player-health-and-game-over-static-facade)
- [2. Score with an injected bus (no DI)](#2-score-with-an-injected-bus-no-di)
- [3. VContainer: root scope, scene scope and handlers](#3-vcontainer-root-scope-scene-scope-and-handlers)
- [4. ModelViewMediatorController: mediators listen, controllers fire](#4-modelviewmediatorcontroller-mediators-listen-controllers-fire)
- [5. Ordering listeners with priorities](#5-ordering-listeners-with-priorities)
- [6. One-shot listeners (tutorial step)](#6-one-shot-listeners-tutorial-step)
- [7. Base types, interfaces and generic signals](#7-base-types-interfaces-and-generic-signals)
- [8. Replacing a singleton call with a signal](#8-replacing-a-singleton-call-with-a-signal)
- [9. Tests](#9-tests)

## 1. Player health and game over (static facade)

The static `SignalBusUtilities` facade with a bootstrap that runs before any scene object, so no
execution-order problems.

Editor steps:
1. Nothing to add for the bootstrap (it is a static class with `RuntimeInitializeOnLoadMethod`).
2. Player object: add `PlayerHealth`.
3. HUD: add `HealthBar` to the object with the `Slider`, assign it. Game over panel root (a separate,
   always-active object): add `GameOverPanel`, assign the panel child and the score text.

```csharp
// Signals/PlayerSignals.cs
namespace MyGame.Signals
{
    public readonly struct PlayerDamagedSignal
    {
        #region Properties
        public int CurrentHealth { get; }
        public int MaxHealth { get; }
        #endregion

        #region Constructor
        public PlayerDamagedSignal(int currentHealth, int maxHealth)
        {
            CurrentHealth = currentHealth;
            MaxHealth = maxHealth;
        }
        #endregion
    }

    public readonly struct PlayerDiedSignal
    {
        #region Properties
        public int Score { get; }
        #endregion

        #region Constructor
        public PlayerDiedSignal(int score) => Score = score;
        #endregion
    }
}
```

```csharp
// Signals/SignalBootstrap.cs
using MyGame.Signals;
using SignalBus.Runtime;
using UnityEngine;

namespace MyGame
{
    public static class SignalBootstrap
    {
        #region Core
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Initialize()
        {
            SignalBusUtilities.Initialize(); // fresh bus every Play Mode session

            SignalBusUtilities.DeclareSignal<PlayerDamagedSignal>();
            SignalBusUtilities.DeclareSignal<PlayerDiedSignal>();
        }
        #endregion
    }
}
```

```csharp
// Player/PlayerHealth.cs
using MyGame.Signals;
using SignalBus.Runtime;
using UnityEngine;

namespace MyGame.Player
{
    public sealed class PlayerHealth : MonoBehaviour
    {
        #region Fields
        [Header("Player Health Fields")]
        [SerializeField, Min(1)] private int maxHealth = 100;
        private int _currentHealth;
        private int _score;
        #endregion

        #region Getters
        public bool IsDead => _currentHealth <= 0;
        #endregion

        #region Cycle
        private void Awake() => _currentHealth = maxHealth;
        #endregion

        #region Executes
        public void AddScore(int amount) => _score += amount;
        public void TakeDamage(int amount)
        {
            if (IsDead)
                return;

            _currentHealth = Mathf.Max(0, _currentHealth - amount);

            SignalBusUtilities.Fire(new PlayerDamagedSignal(_currentHealth, maxHealth));

            if (IsDead)
                SignalBusUtilities.Fire(new PlayerDiedSignal(_score));
        }
        #endregion
    }
}
```

```csharp
// UI/HealthBar.cs
using MyGame.Signals;
using SignalBus.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace MyGame.UI
{
    public sealed class HealthBar : MonoBehaviour
    {
        #region Fields
        [Header("Health Bar Fields")]
        [SerializeField] private Slider slider;
        #endregion

        #region Cycle
        private void OnEnable() => SignalBusUtilities.Subscribe<PlayerDamagedSignal>(OnPlayerDamagedSignal);
        private void OnDisable() => SignalBusUtilities.Unsubscribe<PlayerDamagedSignal>(OnPlayerDamagedSignal);
        #endregion

        #region SignalReceivers
        private void OnPlayerDamagedSignal(PlayerDamagedSignal signal) =>
            slider.value = (float)signal.CurrentHealth / signal.MaxHealth;
        #endregion
    }
}
```

```csharp
// UI/GameOverPanel.cs
using MyGame.Signals;
using SignalBus.Runtime;
using TMPro;
using UnityEngine;

namespace MyGame.UI
{
    /// <summary>
    /// Lives on an always-active object; shows/hides a child panel. (A listener on the panel itself
    /// would unsubscribe in OnDisable as soon as the panel is hidden.)
    /// </summary>
    public sealed class GameOverPanel : MonoBehaviour
    {
        #region Fields
        [Header("Game Over Panel Fields")]
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text scoreText;
        #endregion

        #region Cycle
        private void Awake() => panel.SetActive(false);
        private void OnEnable() => SignalBusUtilities.Subscribe<PlayerDiedSignal>(OnPlayerDiedSignal);
        private void OnDisable() => SignalBusUtilities.Unsubscribe<PlayerDiedSignal>(OnPlayerDiedSignal);
        #endregion

        #region SignalReceivers
        private void OnPlayerDiedSignal(PlayerDiedSignal signal)
        {
            scoreText.SetText($"Score: {signal.Score}");
            panel.SetActive(true);
        }
        #endregion
    }
}
```

## 2. Score with an injected bus (no DI)

A composition root creates one bus and hands it to everything that needs it. Classes stay testable
(no static state).

Editor steps: add `GameInstaller` to a scene object, assign the `ScoreView` (on the HUD text object).

```csharp
// Signals/EnemyKilledSignal.cs
namespace MyGame.Signals
{
    public readonly struct EnemyKilledSignal
    {
        #region Properties
        public int Reward { get; }
        #endregion

        #region Constructor
        public EnemyKilledSignal(int reward) => Reward = reward;
        #endregion
    }

    public readonly struct ScoreChangedSignal
    {
        #region Properties
        public int Score { get; }
        #endregion

        #region Constructor
        public ScoreChangedSignal(int score) => Score = score;
        #endregion
    }
}
```

```csharp
// Handlers/ScoreHandler.cs
using System;
using MyGame.Signals;

namespace MyGame.Handlers
{
    /// <summary>
    /// Plain C# listener: subscribes in Initialize, unsubscribes in Dispose.
    /// </summary>
    public sealed class ScoreHandler : IDisposable
    {
        #region ReadonlyFields
        private readonly SignalBus.Runtime.SignalBus _signalBus;
        #endregion

        #region Fields
        private int _score;
        #endregion

        #region Getters
        public int Score => _score;
        #endregion

        #region Constructor
        public ScoreHandler(SignalBus.Runtime.SignalBus signalBus) => _signalBus = signalBus;
        #endregion

        #region Core
        public void Initialize() => _signalBus.Subscribe<EnemyKilledSignal>(OnEnemyKilledSignal);
        public void Dispose() => _signalBus.Unsubscribe<EnemyKilledSignal>(OnEnemyKilledSignal);
        #endregion

        #region SignalReceivers
        private void OnEnemyKilledSignal(EnemyKilledSignal signal)
        {
            _score += signal.Reward;

            _signalBus.Fire(new ScoreChangedSignal(_score));
        }
        #endregion
    }
}
```

```csharp
// UI/ScoreView.cs
using MyGame.Signals;
using TMPro;
using UnityEngine;

namespace MyGame.UI
{
    public sealed class ScoreView : MonoBehaviour
    {
        #region Fields
        [Header("Score View Fields")]
        [SerializeField] private TMP_Text scoreText;
        private SignalBus.Runtime.SignalBus _signalBus;
        #endregion

        #region Core
        /// <summary>Called by the installer; subscribes immediately and unsubscribes in OnDestroy.</summary>
        public void Construct(SignalBus.Runtime.SignalBus signalBus)
        {
            _signalBus = signalBus;
            _signalBus.Subscribe<ScoreChangedSignal>(OnScoreChangedSignal);
        }
        #endregion

        #region Cycle
        private void OnDestroy() => _signalBus?.Unsubscribe<ScoreChangedSignal>(OnScoreChangedSignal);
        #endregion

        #region SignalReceivers
        private void OnScoreChangedSignal(ScoreChangedSignal signal) => scoreText.SetText(signal.Score.ToString());
        #endregion
    }
}
```

```csharp
// Installers/GameInstaller.cs
using MyGame.Handlers;
using MyGame.Signals;
using MyGame.UI;
using UnityEngine;

namespace MyGame.Installers
{
    [DefaultExecutionOrder(-100)] // before enemies that fire in their own Awake/Start
    public sealed class GameInstaller : MonoBehaviour
    {
        #region Fields
        [Header("Game Installer Fields")]
        [SerializeField] private ScoreView scoreView;
        private SignalBus.Runtime.SignalBus _signalBus;
        private ScoreHandler _scoreHandler;
        #endregion

        #region Getters
        public SignalBus.Runtime.SignalBus SignalBus => _signalBus; // enemies: FindAnyObjectByType<GameInstaller>().SignalBus or a serialized reference
        #endregion

        #region Cycle
        private void Awake()
        {
            _signalBus = new SignalBus.Runtime.SignalBus();
            _signalBus.DeclareSignal<EnemyKilledSignal>();
            _signalBus.DeclareSignal<ScoreChangedSignal>();

            _scoreHandler = new ScoreHandler(_signalBus);
            _scoreHandler.Initialize();

            scoreView.Construct(_signalBus);
        }
        private void OnDestroy() => _scoreHandler?.Dispose();
        #endregion
    }
}
```

## 3. VContainer: root scope, scene scope and handlers

The pattern used in real projects with VContainer: one singleton bus in the application (root) scope,
signals declared from scopes through a project-side extension, listeners as entry points.

Editor steps:
1. `ApplicationScope` on a root object in the first (bootstrap) scene; add it to *VContainer Settings
   → Root Lifetime Scope* (or make it the parent of scene scopes).
2. `GameScope` in the game scene with *Parent* = `ApplicationScope`.

```csharp
// Utilities/Extensions/SignalBusContainerBuilderExtension.cs
using VContainer;

namespace MyGame.Utilities.Extensions
{
    public static class SignalBusContainerBuilderExtension
    {
        #region Executes
        public static void RegisterSignalBus(this IContainerBuilder builder) =>
            builder.Register<SignalBus.Runtime.SignalBus>(Lifetime.Singleton).AsSelf();

        /// <summary>
        /// Declares TSignal on the (parent's) bus once the container is built. Safe on scene reloads.
        /// Call it BEFORE the scope's first RegisterEntryPoint (build callbacks run in order).
        /// </summary>
        public static void DeclareSignal<TSignal>(this IContainerBuilder builder) =>
            builder.RegisterBuildCallback(container =>
            {
                SignalBus.Runtime.SignalBus signalBus = container.Resolve<SignalBus.Runtime.SignalBus>();

                if (!signalBus.HasDeclared<TSignal>())
                    signalBus.DeclareSignal<TSignal>();
            });
        #endregion
    }
}
```

```csharp
// Signals/Game/GameSignals.cs
namespace MyGame.Signals.Game
{
    public readonly struct InitializeGameSignal { }
    public readonly struct PlayGameSignal { }

    public readonly struct GameOverSignal
    {
        #region Properties
        public bool IsSuccess { get; }
        #endregion

        #region Constructor
        public GameOverSignal(bool isSuccess) => IsSuccess = isSuccess;
        #endregion
    }

    public readonly struct LoadSceneSignal
    {
        #region Properties
        public string SceneName { get; }
        #endregion

        #region Constructor
        public LoadSceneSignal(string sceneName) => SceneName = sceneName;
        #endregion
    }
}
```

```csharp
// Handlers/SignalListener.cs
using System;
using VContainer.Unity;

namespace MyGame.Handlers
{
    /// <summary>
    /// Base class for plain C# listeners registered with RegisterEntryPoint.
    /// </summary>
    public abstract class SignalListener : IInitializable, IDisposable
    {
        #region ReadonlyFields
        protected readonly SignalBus.Runtime.SignalBus SignalBus;
        #endregion

        #region Constructor
        protected SignalListener(SignalBus.Runtime.SignalBus signalBus) => SignalBus = signalBus;
        #endregion

        #region Core
        public virtual void Initialize() => SetSubscriptions(true);
        public virtual void Dispose() => SetSubscriptions(false);
        protected abstract void SetSubscriptions(bool isSubscribed);
        #endregion
    }
}
```

```csharp
// Handlers/SceneManagementHandler.cs (root scope: lives for the whole application)
using MyGame.Signals.Game;
using UnityEngine.SceneManagement;

namespace MyGame.Handlers
{
    public sealed class SceneManagementHandler : SignalListener
    {
        #region Constructor
        public SceneManagementHandler(SignalBus.Runtime.SignalBus signalBus) : base(signalBus) { }
        #endregion

        #region Core
        protected override void SetSubscriptions(bool isSubscribed)
        {
            if (isSubscribed)
                SignalBus.Subscribe<LoadSceneSignal>(OnLoadSceneSignal);
            else
                SignalBus.Unsubscribe<LoadSceneSignal>(OnLoadSceneSignal);
        }
        #endregion

        #region SignalReceivers
        private void OnLoadSceneSignal(LoadSceneSignal signal) => SceneManager.LoadSceneAsync(signal.SceneName);
        #endregion
    }
}
```

```csharp
// Handlers/GameHandler.cs (game scene scope)
using MyGame.Signals.Game;

namespace MyGame.Handlers
{
    public sealed class GameHandler : SignalListener
    {
        #region Constructor
        public GameHandler(SignalBus.Runtime.SignalBus signalBus) : base(signalBus) { }
        #endregion

        #region Core
        protected override void SetSubscriptions(bool isSubscribed)
        {
            if (isSubscribed)
            {
                SignalBus.Subscribe<InitializeGameSignal>(OnInitializeGameSignal);
                SignalBus.Subscribe<GameOverSignal>(OnGameOverSignal);
            }
            else
            {
                SignalBus.Unsubscribe<InitializeGameSignal>(OnInitializeGameSignal);
                SignalBus.Unsubscribe<GameOverSignal>(OnGameOverSignal);
            }
        }
        #endregion

        #region SignalReceivers
        private void OnInitializeGameSignal(InitializeGameSignal signal) => SignalBus.Fire(new PlayGameSignal());
        private void OnGameOverSignal(GameOverSignal signal) =>
            SignalBus.Fire(new LoadSceneSignal(signal.IsSuccess ? "Victory" : "MainMenu"));
        #endregion
    }
}
```

```csharp
// Scopes/ApplicationScope.cs
using MyGame.Handlers;
using MyGame.Signals.Game;
using MyGame.Utilities.Extensions;
using VContainer;
using VContainer.Unity;

namespace MyGame.Scopes
{
    public sealed class ApplicationScope : LifetimeScope
    {
        #region Bindings
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterSignalBus();

            // Declarations first: entry points subscribe in Initialize().
            builder.DeclareSignal<LoadSceneSignal>();

            builder.RegisterEntryPoint<SceneManagementHandler>().AsSelf();
        }
        #endregion
    }
}
```

```csharp
// Scopes/GameScope.cs
using MyGame.Handlers;
using MyGame.Signals.Game;
using MyGame.Utilities.Extensions;
using VContainer;
using VContainer.Unity;

namespace MyGame.Scopes
{
    public sealed class GameScope : LifetimeScope
    {
        #region Bindings
        protected override void Configure(IContainerBuilder builder)
        {
            builder.DeclareSignal<InitializeGameSignal>();
            builder.DeclareSignal<PlayGameSignal>();
            builder.DeclareSignal<GameOverSignal>();

            builder.RegisterEntryPoint<GameHandler>().AsSelf();
        }
        #endregion

        #region Cycle
        private void Start() => Container.Resolve<SignalBus.Runtime.SignalBus>().Fire(new InitializeGameSignal());
        #endregion
    }
}
```

`MonoBehaviour` listeners in a VContainer scene receive the bus by method injection:

```csharp
// UI/WinBanner.cs
using MyGame.Signals.Game;
using UnityEngine;
using VContainer;

namespace MyGame.UI
{
    public sealed class WinBanner : MonoBehaviour
    {
        #region Fields
        [Header("Win Banner Fields")]
        [SerializeField] private GameObject banner;
        private SignalBus.Runtime.SignalBus _signalBus;
        #endregion

        #region PostConstruct
        [Inject]
        public void Construct(SignalBus.Runtime.SignalBus signalBus)
        {
            _signalBus = signalBus;
            _signalBus.Subscribe<GameOverSignal>(OnGameOverSignal);
        }
        #endregion

        #region Cycle
        private void OnDestroy() => _signalBus?.Unsubscribe<GameOverSignal>(OnGameOverSignal);
        #endregion

        #region SignalReceivers
        private void OnGameOverSignal(GameOverSignal signal) => banner.SetActive(signal.IsSuccess);
        #endregion
    }
}
```

Register it in `GameScope.Configure` with `builder.RegisterComponentInHierarchy<WinBanner>();` (or list
its GameObject in the scope's *Auto Inject Game Objects*).

## 4. ModelViewMediatorController: mediators listen, controllers fire

With the ModelViewMediatorController package: the **controller** fires, a **handler** changes the
model, the **mediator** listens and delegates to a controller. Features never reference each other.

```csharp
// Signals/CrossScene/CurrencySignals.cs
namespace MyGame.Signals.CrossScene
{
    public readonly struct ChangeCurrencySignal
    {
        #region Properties
        public int Amount { get; }
        #endregion

        #region Constructor
        public ChangeCurrencySignal(int amount) => Amount = amount;
        #endregion
    }

    public readonly struct RefreshCurrencyVisualSignal { }
}
```

```csharp
// Currency/CurrencyFeature.cs
using System;
using ModelViewMediatorController.Runtime;
using MyGame.Signals.CrossScene;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer.Unity;

namespace MyGame.Currency
{
    [CreateAssetMenu(fileName = "CurrencySettings", menuName = "MyGame/Currency Settings")]
    public sealed class CurrencySettings : ScriptableObject
    {
        #region Fields
        [Header("Currency Settings Fields")]
        [SerializeField, Min(1)] private int coinsPerClick = 10;
        #endregion

        #region Getters
        public int CoinsPerClick => coinsPerClick;
        #endregion
    }

    public sealed class CurrencyModel : Model<CurrencySettings>
    {
        #region Getters
        public int Coins { get; private set; }
        #endregion

        #region Constructor
        public CurrencyModel(CurrencySettings settings) : base(settings) => LoadData();
        #endregion

        #region Core
        public override void LoadData() => Coins = PlayerPrefs.GetInt("coins", 0);
        public override void SaveData() => PlayerPrefs.SetInt("coins", Coins);
        #endregion

        #region Executes
        public void Add(int amount)
        {
            Coins = Mathf.Max(0, Coins + amount);

            SaveData();
        }
        #endregion
    }

    public sealed class CurrencyView : View
    {
        #region Fields
        [Header("Currency View Fields")]
        [SerializeField] private TMP_Text coinText;
        [SerializeField] private Button addButton;
        #endregion

        #region Getters
        public TMP_Text CoinText => coinText;
        public Button AddButton => addButton;
        #endregion
    }

    /// <summary>Fires the request; doesn't touch the model itself.</summary>
    public sealed class AddCurrencyButtonController : Controller<CurrencyModel, CurrencySettings, CurrencyView>
    {
        #region ReadonlyFields
        private readonly SignalBus.Runtime.SignalBus _signalBus;
        #endregion

        #region Constructor
        public AddCurrencyButtonController(CurrencyModel model, CurrencyView view,
            SignalBus.Runtime.SignalBus signalBus) : base(model, view) => _signalBus = signalBus;
        #endregion

        #region Core
        public override void Execute(params object[] parameters) =>
            _signalBus.Fire(new ChangeCurrencySignal(Model.Settings.CoinsPerClick));
        #endregion
    }

    public sealed class CurrencyDisplayController : Controller<CurrencyModel, CurrencySettings, CurrencyView>
    {
        #region Constructor
        public CurrencyDisplayController(CurrencyModel model, CurrencyView view) : base(model, view) { }
        #endregion

        #region Core
        public override void Execute(params object[] parameters) => View.CoinText.SetText(Model.Coins.ToString());
        #endregion
    }

    public sealed class CurrencyMediator : Mediator<CurrencyModel, CurrencySettings, CurrencyView>, IInitializable,
        IDisposable
    {
        #region ReadonlyFields
        private readonly SignalBus.Runtime.SignalBus _signalBus;
        private readonly CurrencyDisplayController _currencyDisplayController;
        private readonly AddCurrencyButtonController _addCurrencyButtonController;
        #endregion

        #region Constructor
        public CurrencyMediator(CurrencyModel model, CurrencyView view, SignalBus.Runtime.SignalBus signalBus,
            CurrencyDisplayController currencyDisplayController,
            AddCurrencyButtonController addCurrencyButtonController) : base(model, view)
        {
            _signalBus = signalBus;
            _currencyDisplayController = currencyDisplayController;
            _addCurrencyButtonController = addCurrencyButtonController;
        }
        #endregion

        #region Core
        public override void Initialize()
        {
            base.Initialize();

            _currencyDisplayController.Execute();
        }
        public override void SetSubscriptions(bool isSubscribed)
        {
            if (isSubscribed)
            {
                _signalBus.Subscribe<RefreshCurrencyVisualSignal>(OnRefreshCurrencyVisualSignal);

                View.AddButton.onClick.AddListener(OnAddButtonClicked);
            }
            else
            {
                _signalBus.Unsubscribe<RefreshCurrencyVisualSignal>(OnRefreshCurrencyVisualSignal);

                View.AddButton.onClick.RemoveListener(OnAddButtonClicked);
            }
        }
        #endregion

        #region SignalReceivers
        private void OnRefreshCurrencyVisualSignal(RefreshCurrencyVisualSignal signal) =>
            _currencyDisplayController.Execute();
        #endregion

        #region ButtonReceivers
        private void OnAddButtonClicked() => _addCurrencyButtonController.Execute();
        #endregion
    }

    /// <summary>Owns currency changes from any feature (shop, rewards, cheats).</summary>
    public sealed class CurrencyHandler : IInitializable, IDisposable
    {
        #region ReadonlyFields
        private readonly SignalBus.Runtime.SignalBus _signalBus;
        private readonly CurrencyModel _currencyModel;
        #endregion

        #region Constructor
        public CurrencyHandler(SignalBus.Runtime.SignalBus signalBus, CurrencyModel currencyModel)
        {
            _signalBus = signalBus;
            _currencyModel = currencyModel;
        }
        #endregion

        #region Core
        public void Initialize() => _signalBus.Subscribe<ChangeCurrencySignal>(OnChangeCurrencySignal);
        public void Dispose() => _signalBus.Unsubscribe<ChangeCurrencySignal>(OnChangeCurrencySignal);
        #endregion

        #region SignalReceivers
        private void OnChangeCurrencySignal(ChangeCurrencySignal signal)
        {
            _currencyModel.Add(signal.Amount);

            _signalBus.Fire(new RefreshCurrencyVisualSignal());
        }
        #endregion
    }
}
```

Registration (VContainer, with the extension from example 3):

```csharp
// Scopes/CurrencyScope.cs
using MyGame.Currency;
using MyGame.Signals.CrossScene;
using MyGame.Utilities.Extensions;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace MyGame.Scopes
{
    public sealed class CurrencyScope : LifetimeScope
    {
        #region Fields
        [Header("Currency Scope Fields")]
        [SerializeField] private CurrencySettings currencySettings;
        #endregion

        #region Bindings
        protected override void Configure(IContainerBuilder builder)
        {
            builder.DeclareSignal<ChangeCurrencySignal>();
            builder.DeclareSignal<RefreshCurrencyVisualSignal>();

            builder.RegisterInstance(currencySettings).AsSelf();
            builder.Register<CurrencyModel>(Lifetime.Singleton).AsSelf();
            builder.RegisterComponentInHierarchy<CurrencyView>().AsSelf();
            builder.Register<CurrencyDisplayController>(Lifetime.Singleton).AsSelf();
            builder.Register<AddCurrencyButtonController>(Lifetime.Singleton).AsSelf();
            builder.RegisterEntryPoint<CurrencyHandler>().AsSelf();
            builder.RegisterEntryPoint<CurrencyMediator>().AsSelf();
        }
        #endregion
    }
}
```

## 5. Ordering listeners with priorities

Higher priority runs first; default is `0`. Use it when one listener depends on another's work
in the same fire. Keep the values in one place.

```csharp
// Signals/LevelSignals.cs
namespace MyGame.Signals
{
    public readonly struct LevelCompletedSignal
    {
        #region Properties
        public int LevelIndex { get; }
        public int Stars { get; }
        #endregion

        #region Constructor
        public LevelCompletedSignal(int levelIndex, int stars)
        {
            LevelIndex = levelIndex;
            Stars = stars;
        }
        #endregion
    }

    public static class SignalPriorities
    {
        #region Constants
        public const int Save = 100;      // persist first, so a crash in UI code can't lose progress
        public const int Progression = 50; // unlock the next level before the UI reads it
        public const int Default = 0;      // UI, audio, VFX
        public const int Analytics = -100; // observe the final state
        #endregion
    }
}
```

```csharp
// Handlers/ProgressSaveHandler.cs
using System;
using MyGame.Signals;
using UnityEngine;

namespace MyGame.Handlers
{
    public sealed class ProgressSaveHandler : IDisposable
    {
        #region ReadonlyFields
        private readonly SignalBus.Runtime.SignalBus _signalBus;
        #endregion

        #region Constructor
        public ProgressSaveHandler(SignalBus.Runtime.SignalBus signalBus)
        {
            _signalBus = signalBus;
            _signalBus.Subscribe<LevelCompletedSignal>(OnLevelCompletedSignal, SignalPriorities.Save);
        }
        #endregion

        #region Core
        // Same priority as the subscription, otherwise nothing is removed.
        public void Dispose() =>
            _signalBus.Unsubscribe<LevelCompletedSignal>(OnLevelCompletedSignal, SignalPriorities.Save);
        #endregion

        #region SignalReceivers
        private void OnLevelCompletedSignal(LevelCompletedSignal signal)
        {
            string key = $"level_{signal.LevelIndex}_stars";

            PlayerPrefs.SetInt(key, Mathf.Max(signal.Stars, PlayerPrefs.GetInt(key, 0)));
            PlayerPrefs.Save();
        }
        #endregion
    }
}
```

Other listeners subscribe the same way with `SignalPriorities.Progression`, no priority (UI) or
`SignalPriorities.Analytics`. Remember that a receiver that throws stops the ones after it.

## 6. One-shot listeners (tutorial step)

A receiver may unsubscribe itself while the signal is being fired (package 1.1.0+; 1.0.0 threw
`Collection was modified`). It must still be a method (or a stored delegate), not an inline lambda.

```csharp
// Tutorial/JumpTutorialStep.cs
using System;
using SignalBus.Runtime;
using UnityEngine;

namespace MyGame.Tutorial
{
    public readonly struct PlayerJumpedSignal { }

    public sealed class JumpTutorialStep : MonoBehaviour
    {
        #region Fields
        [Header("Jump Tutorial Step Fields")]
        [SerializeField] private GameObject hint;
        private bool _isWaiting;
        #endregion

        #region Events
        public event Action Completed;
        #endregion

        #region Executes
        public void Begin()
        {
            if (_isWaiting)
                return;

            _isWaiting = true;
            hint.SetActive(true);

            SignalBusUtilities.Subscribe<PlayerJumpedSignal>(OnPlayerJumpedSignal);
        }
        #endregion

        #region Cycle
        private void OnDestroy()
        {
            if (_isWaiting)
                SignalBusUtilities.Unsubscribe<PlayerJumpedSignal>(OnPlayerJumpedSignal);
        }
        #endregion

        #region SignalReceivers
        private void OnPlayerJumpedSignal(PlayerJumpedSignal signal)
        {
            SignalBusUtilities.Unsubscribe<PlayerJumpedSignal>(OnPlayerJumpedSignal);

            _isWaiting = false;
            hint.SetActive(false);

            Completed?.Invoke();
        }
        #endregion
    }
}
```

## 7. Base types, interfaces and generic signals

Routing uses the exact static type — there is no inheritance-based dispatch.

```csharp
// Achievements/AchievementSignals.cs
using SignalBus.Runtime;
using UnityEngine;

namespace MyGame.Achievements
{
    public interface IAchievementProgressSignal
    {
        string AchievementId { get; }
    }

    public readonly struct EnemyKilledProgressSignal : IAchievementProgressSignal
    {
        #region Properties
        public string AchievementId => "kill_100_enemies";
        #endregion
    }

    public readonly struct StatChangedSignal<TValue>
    {
        #region Properties
        public string StatId { get; }
        public TValue Value { get; }
        #endregion

        #region Constructor
        public StatChangedSignal(string statId, TValue value)
        {
            StatId = statId;
            Value = value;
        }
        #endregion
    }

    public static class AchievementSignalsExample
    {
        #region Executes
        public static void DeclareAll()
        {
            // One declaration per exact type that is fired / subscribed.
            SignalBusUtilities.DeclareSignal<IAchievementProgressSignal>();
            SignalBusUtilities.DeclareSignal<StatChangedSignal<int>>();
            SignalBusUtilities.DeclareSignal<StatChangedSignal<float>>();
        }

        public static void FireExamples()
        {
            // WRONG: TSignal is inferred as EnemyKilledProgressSignal → "has not been declared".
            // SignalBusUtilities.Fire(new EnemyKilledProgressSignal());

            // RIGHT: fire as the declared interface type (boxes the struct).
            SignalBusUtilities.Fire<IAchievementProgressSignal>(new EnemyKilledProgressSignal());

            // Generic signals: each closed type is its own signal.
            SignalBusUtilities.Fire(new StatChangedSignal<int>("coins", 250));
            SignalBusUtilities.Fire(new StatChangedSignal<float>("accuracy", 0.82f));
        }
        #endregion
    }

    public sealed class AchievementTracker : MonoBehaviour
    {
        #region Cycle
        private void OnEnable() =>
            SignalBusUtilities.Subscribe<IAchievementProgressSignal>(OnAchievementProgressSignal);
        private void OnDisable() =>
            SignalBusUtilities.Unsubscribe<IAchievementProgressSignal>(OnAchievementProgressSignal);
        #endregion

        #region SignalReceivers
        private void OnAchievementProgressSignal(IAchievementProgressSignal signal) =>
            Debug.Log($"Progress: {signal.AchievementId}");
        #endregion
    }
}
```

Log/exception messages use `Type.Name`, so a missing `StatChangedSignal<int>` declaration reads
``Signal 'StatChangedSignal`1' has not been declared. Please declare it.``

## 8. Replacing a singleton call with a signal

Before: gameplay code calls `AudioManager.Instance.PlaySfx(clip)` everywhere and can't run without
the audio manager. After: gameplay fires `PlaySfxSignal`; the audio manager listens.

```csharp
// Audio/AudioPlayer.cs
using SignalBus.Runtime;
using UnityEngine;

namespace MyGame.Audio
{
    public enum SfxTypes
    {
        Click,
        Coin,
        Hit
    }

    public readonly struct PlaySfxSignal
    {
        #region Properties
        public SfxTypes SfxType { get; }
        #endregion

        #region Constructor
        public PlaySfxSignal(SfxTypes sfxType) => SfxType = sfxType;
        #endregion
    }

    public sealed class AudioPlayer : MonoBehaviour
    {
        #region Fields
        [Header("Audio Player Fields")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip clickClip;
        [SerializeField] private AudioClip coinClip;
        [SerializeField] private AudioClip hitClip;
        #endregion

        #region Cycle
        private void OnEnable() => SignalBusUtilities.Subscribe<PlaySfxSignal>(OnPlaySfxSignal);
        private void OnDisable() => SignalBusUtilities.Unsubscribe<PlaySfxSignal>(OnPlaySfxSignal);
        #endregion

        #region SignalReceivers
        private void OnPlaySfxSignal(PlaySfxSignal signal)
        {
            AudioClip clip = signal.SfxType switch
            {
                SfxTypes.Click => clickClip,
                SfxTypes.Coin => coinClip,
                _ => hitClip
            };

            sfxSource.PlayOneShot(clip);
        }
        #endregion
    }

    public sealed class CoinPickup : MonoBehaviour
    {
        #region Cycle
        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            SignalBusUtilities.Fire(new PlaySfxSignal(SfxTypes.Coin)); // was: AudioManager.Instance.PlaySfx(coinClip)

            Destroy(gameObject);
        }
        #endregion
    }
}
```

Declare `PlaySfxSignal` in the bootstrap. Without an `AudioPlayer` in the scene the game still runs
(only the "No subscribers" warning is logged). Signals are not a replacement for every call: per-frame,
high-volume or request/response interactions (needing a return value) are better as direct calls.

## 9. Tests

EditMode tests for code that uses an injected bus, plus a facade-based test.

Test asmdef (`MyGame.Tests.EditMode.asmdef`): references `SignalBus.Runtime`, the project's runtime
assembly, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`; `includePlatforms: ["Editor"]`,
`overrideReferences: true`, `precompiledReferences: ["nunit.framework.dll"]`,
`defineConstraints: ["UNITY_INCLUDE_TESTS"]`.

```csharp
// Tests/EditMode/ScoreHandlerTests.cs
using System;
using System.Collections.Generic;
using MyGame.Handlers;
using MyGame.Signals;
using NUnit.Framework;
using SignalBus.Runtime;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyGame.Tests.EditMode
{
    public sealed class ScoreHandlerTests
    {
        #region Fields
        private SignalBus.Runtime.SignalBus _signalBus;
        private ScoreHandler _scoreHandler;
        private readonly List<int> _scores = new();
        #endregion

        #region SetUp
        [SetUp]
        public void SetUp()
        {
            _scores.Clear();

            _signalBus = new SignalBus.Runtime.SignalBus();
            _signalBus.DeclareSignal<EnemyKilledSignal>();
            _signalBus.DeclareSignal<ScoreChangedSignal>();
            _signalBus.Subscribe<ScoreChangedSignal>(OnScoreChangedSignal);

            _scoreHandler = new ScoreHandler(_signalBus);
            _scoreHandler.Initialize();
        }

        [TearDown]
        public void TearDown() => _scoreHandler.Dispose();
        #endregion

        #region Tests
        [Test]
        public void EnemyKilled_AddsRewardAndFiresScoreChanged()
        {
            _signalBus.Fire(new EnemyKilledSignal(10));
            _signalBus.Fire(new EnemyKilledSignal(5));

            Assert.AreEqual(15, _scoreHandler.Score);
            CollectionAssert.AreEqual(new[] { 10, 15 }, _scores);
        }

        [Test]
        public void Dispose_StopsListening()
        {
            _scoreHandler.Dispose();

            LogAssert.Expect(LogType.Warning, "No subscribers for signal 'EnemyKilledSignal'.");

            _signalBus.Fire(new EnemyKilledSignal(10));

            Assert.AreEqual(0, _scoreHandler.Score);
        }

        [Test]
        public void Fire_UndeclaredSignal_Throws() =>
            Assert.Throws<InvalidOperationException>(() => _signalBus.Fire(new PlayerDiedSignal(0)));

        [Test]
        public void Priorities_RunHighestFirst()
        {
            List<string> order = new();

            _signalBus.DeclareSignal<PlayerDiedSignal>();
            _signalBus.Subscribe<PlayerDiedSignal>(_ => order.Add("ui"));
            _signalBus.Subscribe<PlayerDiedSignal>(_ => order.Add("save"), 100);
            _signalBus.Subscribe<PlayerDiedSignal>(_ => order.Add("analytics"), -100);

            _signalBus.Fire(new PlayerDiedSignal(0));

            CollectionAssert.AreEqual(new[] { "save", "ui", "analytics" }, order);
        }

        [Test]
        public void StaticFacade_InitializeResetsEverything()
        {
            SignalBusUtilities.Initialize();
            SignalBusUtilities.DeclareSignal<PlayerDiedSignal>();

            SignalBusUtilities.Initialize();

            Assert.Throws<InvalidOperationException>(() => SignalBusUtilities.Fire(new PlayerDiedSignal(0)));
        }
        #endregion

        #region SignalReceivers
        private void OnScoreChangedSignal(ScoreChangedSignal signal) => _scores.Add(signal.Score);
        #endregion
    }
}
```
