# PlayerInput dans CasaEngine

> **Status:** Implemented
> **Verified against:** `7bb760f7`
> **Summary:** `PlayerInput` is the per-player input facade that gates gameplay reads of keyboard, mouse, gamepad and input mappings behind input enabling, per-view routing and UI capture; an analog action or half axis can rescale the raw stick through an axial or radial `axis_dead_zone`.
> **Code:** `CasaEngine/Framework/Input/PlayerInput.cs`, `PlayerController.Input`, `World.CreateLocalPlayerController`, `CasaEngine/Framework/Input/AxisDeadZone.cs`

## Vue d'ensemble

Le gameplay ne doit pas lire directement `KeyboardManager`, `MouseManager`, `GamePadManager` ou `InputMappingManager` : cela contournerait le routage par vue (`InputRouter`, utile en multi-viewport/éditeur) et l'arbitrage UI-first de MGUI (une UI qui capture le clavier ou la souris passe avant le gameplay).

[`PlayerInput`](../../CasaEngine/Framework/Input/PlayerInput.cs) est une façade `sealed` par joueur qui applique systématiquement trois gates avant de renvoyer une valeur :

1. **`PlayerController.IsInputEnable`** — coupe tout (clavier, souris, gamepad, mappings) quand `false`. Vaut `true` par défaut.
2. **Routage par vue** (`InputRouter.CurrentInputContext`) — clavier et souris uniquement : la lecture n'est autorisée que si le snapshot d'input courant appartient à la vue du joueur (`InputRouter.GetRenderViewForPlayer`), ou si le contexte est le fallback partagé `ViewId.Empty`, ou s'il n'existe aucun `InputRouter` (contexte sans routage par vue).
3. **Arbitrage UI-first** — `InputRouter.IsKeyboardCapturedByUI` coupe le clavier, `InputRouter.IsMouseHandledByUI` coupe la souris, pour la vue du joueur.

Le gamepad est associé à `PlayerController.PlayerIndex` (dérivé de `LocalPlayer.ControllerId`) et n'est filtré que par le gate 1 : il n'y a pas de routage par vue ni de capture UI pour le gamepad aujourd'hui.

## Câblage

`World.CreateLocalPlayerController` (appelé par `World.InitializePlayerControllers()`) crée la façade automatiquement :

```csharp
playerController.Input = new PlayerInput(playerController, Game.InputComponent);
```

... mais seulement quand un `Game`/`InputComponent` existe. `PlayerController.Input` peut donc être `null` :

- en contexte headless ou preview éditeur (pas de `InputComponent`) ;
- pour un `PlayerController` créé manuellement en dehors de `CreateLocalPlayerController`.

Dans ces cas, le code appelant doit construire la façade lui-même avec le constructeur public :

```csharp
new PlayerInput(playerController, inputComponent);
```

## Utilisation

Le gameplay résout la façade via le `World`, avec un repli manuel si elle est absente (voir [`HumanPlayerController`](../../Projects/CasaEngine.RPGDemo/Controllers/HumanPlayerController.cs)) :

```csharp
var playerInput = world.GetPlayerController(entity)?.Input;

if (playerInput != null && playerInput.IsInputEnabled)
{
    if (playerInput.IsGamePadConnected)
    {
        var move = playerInput.ThumbStickLeft;
    }
    else if (playerInput.IsKeyPressed(Keys.Up))
    {
        // ...
    }

    var jump = playerInput.GetButtonState("Jump");
}
```

## Règles de disponibilité

| Source            | Gate 1 (`IsInputEnable`) | Gate 2 (routage par vue) | Gate 3 (capture UI) |
|--------------------|:---:|:---:|:---:|
| Clavier            | oui | oui | oui (clavier) |
| Souris              | oui | oui | oui (souris) |
| Gamepad             | oui | non | non |
| Mappings (`GetButtonState`) | oui | via clavier | via clavier, sauf si un gamepad est connecté (voir Limitations) |

## Limitations

- **Mapping mixte clavier+gamepad (V1)** : `GetButtonState(name)` ne renvoie un état neutre que si le clavier est indisponible **et** qu'aucun gamepad n'est connecté pour ce joueur. Un mapping mixte peut donc encore lire son côté gamepad alors que le clavier est capturé par l'UI.
- **Contrôleurs créés manuellement** : un `PlayerController` instancié en dehors de `World.CreateLocalPlayerController` n'a pas de `Input` câblé automatiquement ; l'appelant doit construire `PlayerInput` lui-même.

## Axis dead zone of an analog action

An analog entry of a `.buttonsMapping` (`"button_behavior": "AnalogInput"`), and a half axis of its `additional_bindings`, can take the optional object `axis_dead_zone` (ADR-0342):

```json
"axis_dead_zone": { "shape": "Radial", "lower": 0.2, "upper": 0.9 }
```

- **What it does.** Below `lower` the value is 0, from `upper` it is 1, in between it is rescaled linearly from 0 to 1; the sign is kept. `Axial` rescales the axis alone. `Radial` rescales the length of the whole stick of the axis (`LeftStickX` with `LeftStickY`) and keeps its direction, then returns the component of the entry's axis, so a stick pushed on a diagonal passes the dead zone as soon as its length does.
- **Which value it reads.** With the key, the axis is read raw, as MonoGame gives it with `GamePadDeadZone.None` (`GamePad.RawState`, `RawLeftStick`, `RawRightStick`, `RawLeftTrigger`, `RawRightTrigger`), so MonoGame's own dead zone does not add to it. Without the key, nothing changes: the entry reads the filtered state as before, and the raw state is not read at all. The raw state is read on demand, once per update.
- **Order.** Raw value, then `axis_dead_zone`, then `invert`, then the thresholds. For an analog entry, `Value` is the rescaled, inverted value and `Pressed` is `Value >= dead_zone`. For a half axis, the binding is pressed when the rescaled, inverted value reaches `dead_zone`, and once held it is released below `dead_zone * release_threshold` (ADR-0338): both thresholds apply to the rescaled value.
- **`dead_zone` is a press threshold.** Despite its name, `dead_zone` does not change `Value`; it only says from which value the entry or the half axis counts as pressed. `axis_dead_zone` is what changes the value.
- **Validation.** `shape` (`Axial` or `Radial`), `lower` and `upper` are required, with `0 <= lower < upper <= 1`. The key is refused on `MouseX`, `MouseY` and `MouseWheel`, `Triggers` (the right trigger minus the left one) accepts `Axial` only, and it is refused on an entry that is not `AnalogInput` and on a key or button binding. The error names the entry and the faulty key, such as `additional_bindings[0].axis_dead_zone.shape`.
- **Saving.** The editor writes the object only when it is set.
- **In code.** `InputMapping.AxisDeadZone`, `InputBinding.AxisDeadZone` and `InputBinding.ForHalfAxis(axis, invert, deadZone, releaseThreshold, axisDeadZone)`; `AxisDeadZone` is immutable, and its computations do not allocate.
- **Demo.** `PlayerInputDemo` draws the left stick raw, then through the actions `PlayerInput.AxialX/Y` and `PlayerInput.RadialX/Y` of `CasaEngine.Demos/Content/demos-input.buttonsMapping`, both with `lower` 0.2 and `upper` 0.9.

Limits:

- There is no 2D action: a radial dead zone is set on each of the two entries of a stick, which should give them the same thresholds.
- There is no project-wide dead zone, and no editor field for it.

## Tests

Voir [`CasaEngine.Tests/Input/PlayerInputTests.cs`](../../CasaEngine.Tests/Input/PlayerInputTests.cs) (7 tests couvrant les trois gates). The axis dead zone: [`AxisDeadZoneTests.cs`](../../CasaEngine.Tests/Input/AxisDeadZoneTests.cs) and [`GamePadRawStateTests.cs`](../../CasaEngine.Tests/Input/GamePadRawStateTests.cs).

Origine : [docs/audits/analysis-possession-gameplay-framework.md](../audits/analysis-possession-gameplay-framework.md), point 3 des recommandations. Possession et multi-joueur local : [gameplay-possession.md](gameplay-possession.md).
