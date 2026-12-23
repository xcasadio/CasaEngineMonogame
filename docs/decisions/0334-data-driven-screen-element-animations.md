# ADR-0334: Data-driven screens animate their elements with `animate` and `wait_animations`

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: [ui-transitions-and-input-actions-tasks.md](../tasks/ui-transitions-and-input-actions-tasks.md), points P1.1 to P1.5 and P2.2 (author approval of the plan's recommendations, 2026-12-22). Amends ADR-0078, ADR-0081 and ADR-0082.

## Context

Facts of the code at `521052afc`:

- A command of a `.uiscreen` envelope is a list of actions of a closed set: `open_screen`, `close_screen`, `change_world`, `play_sound`, `quit`, `fade_screen`, `wait_fade` (`CasaEngine/Framework/UI/MGUI/UIScreenCommandData.cs`). Nothing in that list can change an element of the XAML over time, so a menu cannot fade its choices in, slide a panel or tint a picture.
- MGUI already has a complete animation system (`MGUI/MGUI.Core/UI/Animation/`): `UIPropertyAnimation<T>` with `From`, `To`, `Duration`, `Delay` and `Easing`; one `UIAnimationManager` per desktop, advanced in `MGDesktop.Update` by the real frame time; property paths in a public registry, `UIAnimationTargets` (`Register<T>`, `GetValueType`, `IsApplicable`); named easings, `UIEasing.TryGet` (`Linear`, `QuadIn` to `ElasticInOut`). The engine uses none of it in `CasaEngine/`.
- The registered paths include `Opacity` (`float`), `RenderTransform.Translation` and `RenderTransform.Scale` (`Vector2`), `RenderTransform.Rotation` (`float`), and the colours `Background`, `Foreground`, `TextForeground`, `BorderBrush` (`Color`). `MGImage.TextureColor` is not registered.
- A delayed MGUI animation writes no value before its delay ends (`UIAnimation.Begin`, state `Delayed`). By default an animation holds its end value when it completes (`UIAnimationFillBehavior.HoldEnd`). Starting an animation on an element and path that already runs one replaces it, starting from the current value (`UIAnimationManager.Start`). Closing the window of an element cancels its animations (`UIAnimationManager.CancelOwnedByWindow`).
- The blend mode of a picture is already declared in XAML: `<Image BlendType="Additive" .../>` sets `MGImage.BlendMode` (`MGUI/MGUI.Core/UI/XAML/Controls.cs:1278-1308`, MGUI ADR-0024).

How modern engines do it (general knowledge, not read in their code): Godot's `Tween` animates one property to a value over a duration in seconds with a transition curve, tweeners run in sequence by default, and `finished` tells the end; Unity's UI Toolkit transitions take a property, a duration, a delay and a timing function; Unreal's UMG plays widget animations and reports `OnAnimationFinished`. All of them take a property, an optional start value, an end value, a duration in seconds, a delay and a curve, and let the caller wait for the end.

## Decision

- **Two actions join the list of ADR-0078.** `animate` starts an animation of one element; `wait_animations` holds the rest of the list until no animation started by the screen's `animate` actions is still active (delayed, running or paused).

  ```json
  { "type": "animate", "target": "Choices", "property": "Opacity", "from": 0, "to": 1, "duration_seconds": 0.4, "delay_seconds": 0.1, "easing": "QuadOut" },
  { "type": "wait_animations" }
  ```

- **Flat keys, played by MGUI's own animations** (P1.1 a). `target` is the `x:Name` of an element of the XAML; `property` a path of `UIAnimationTargets`; `from` is optional (absent, the animation starts from the current value); `to` and `duration_seconds` are required; `delay_seconds` is optional and defaults to 0; `easing` is optional, a name of `UIEasing`, and defaults to `Linear`. Durations are seconds of real time, zero or more. An embedded `UIAnimationSerializer` document (P1.1 b) is not used.
- **Values follow the type of the path** (P1.4 a). Any registered path whose value type is `float`, `Vector2` or `Color` is accepted: a `float` is a JSON number, a `Vector2` is `[x, y]`, a `Color` is `[r, g, b]` or `[r, g, b, a]`, each from 0 to 255, the form of `fade_screen`. A path of another type, a path that does not apply to the element (`UIAnimationTargets.IsApplicable`), an unknown element, an unknown easing or a malformed value is refused when the screen loads, with the command, the element and the path named. The animation is built once, at load.
- **Chaining by the order of the list** (P1.2 a). Several `animate` actions with no wait between them play together; a `wait_animations` separates two groups. There is no nested `sequence` or `parallel`.
- **Tint of a picture** (P1.3 a). The engine registers the path `Image.TextureColor` (`Color`, `MGImage` only) through `UIAnimationTargets.Register`, once, with no change to MGUI.
- **Blend mode** (P1.5 a). A blend mode is not interpolated: it stays declared in XAML with `BlendType`, which already exists. Nothing is added.
- **Where the actions may appear.** `animate` and `wait_animations` take part in `on_open_command` (ADR-0082) and may come before a wait, like `play_sound` and `fade_screen` (ADR-0081): neither changes the stack or the world.
- **A waiting command blocks the input** (P2.2 a). `wait_animations` suspends the screen's command exactly as `wait_fade` does, so ADR-0081 stops the navigation while it waits. There is no `blocking` flag on `animate`: an animation that nobody waits for does not block anything.
- **Lifetime.** The animations of a screen are cancelled when the screen is disposed. Running a command again restarts its animations from the start.

## Consequences

- A data-driven screen can fade, slide, scale or tint its elements, and wait for them, with no code; the engine does not reimplement interpolation, curves or time keeping.
- During its delay an animation writes nothing, as MGUI does: an element that must start invisible declares its start value in the XAML (`Opacity="0"`), not only in `from`.
- An animation ends on its `to` value and keeps it (`HoldEnd`). A second `animate` on the same element and path replaces the first, from the current value.
- Limits: no nested storyboard, no repeat or auto-reverse from data, no animation of a `Thickness`, an `int?` or a `double` path, one easing per action. Each of these would be an additive key or a new action later.
- An engine without this record refuses an envelope that uses the two actions (unknown action type, ADR-0078), so an old engine fails at load instead of ignoring them.
- Existing envelopes are read and run as before: no key changes meaning.

See also: ADR-0078, ADR-0081, ADR-0082, ADR-0335.
