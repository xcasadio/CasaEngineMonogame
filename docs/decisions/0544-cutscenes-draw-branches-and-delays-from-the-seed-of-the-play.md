# ADR-0544: Cutscenes draw branches and delays from the seed of the play

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: the OpenSpec change [`add-cutscene-random`](../../openspec/changes/add-cutscene-random/design.md), decisions D1 to D11 and its review of 2026-12-26.

## Context

- A looping cutscene plays the same lap every time. An irregular light or puffs of smoke needed game code, or a long hand-written lap that still repeats.
- The editor previews a cutscene by playing it again up to the requested instant (ADR-0138). A generator that gives new values at each play would change the cutscene each time the author moves the playhead.
- Two loops of a `Parallel` share the director. With one generator for all, what a loop draws would depend on what the other did before, so on the frame rate.
- Delays are written with `At`, and `Wait` only holds an end ([ADR-0542](0542-cutscene-delays-are-written-with-at.md)).

## Decision

- **A new action, `RandomChoice`, plays one of its children**, drawn at each run with a chance proportional to the child's `weight` (default 1; 0 is never drawn). It then behaves as a `Sequence` of that child alone. The other children neither start nor are notified.
- **`Wait` and `At` take `random_extra_seconds`**: each run adds a time drawn evenly between 0, excluded, and this value. There is no separate random wait action.
- **A draw is a function of the seed of the play, the rank of the action among those that draw, and the number of its run.** The function is shared with the screen transitions (`SeededDraw`). The same seed gives the same draws at any frame rate, on the world's clock and on a game-driven one.
- **The seed belongs to the play, not to the file.** `CutsceneDirector.RandomSeed` sets it; null takes a new one at each play. `CutsceneDirector.PlayRandomSeed` returns the one in use.
- **Every branch is checked before the play starts**: roles, play parameters, game-driven clock. A draw never reveals a missing reference.
- **The validator refuses an endless `Repeat` when a branch that can be drawn makes a lap instant**, and only when every action of that lap is known to take no time. Such a loop would fail at a random moment.
- **The file format stays version 2.** The defaults are not written.
- **The editor preview keeps one seed**, 0 when a document opens. Only `Restart` changes it. The timeline shows the draws of the first pass for that seed, with the other branches dimmed.

Rejected:

- A `random` field on `Repeat`: it would mix the number of laps and the choice of a branch.
- One generator per director: the order of the draws would depend on the frame rate as soon as two loops run together.
- Bars of the shortest or of the average length on the timeline: the playhead would not match the bars.

## Consequences

- Adding, removing or moving an action that draws changes the draws of the ones after it in the tree. An action that does not draw changes nothing.
- An older engine refuses `RandomChoice` as an unknown type, but ignores `random_extra_seconds` without a message. An older editor that saves the file erases that field; a `Wait` of 0 seconds alone in an endless loop then fails the play.
- `PlayRandomSeed` also gives the seeds of the visual effects a `PlayEffect` action starts, when they ask for a new one at each play ([ADR-0416](0416-visual-effect-beam-element.md)). The `PlayEffect` actions have ranks of their own, so an effect changes neither a branch nor a delay.
- After the first lap of a loop, the timeline no longer shows what plays.
- Two directors given the same seed draw the same values for the same cutscene.
