# ADR-0589: Sixty updates per second is the reference of the settings that were per update

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-follow-elapsed-time-everywhere/design.md` (D2, D5, D6), approved by the author

## Context

The author's rule of 2026-12-22 is that everything advances with the elapsed time. The steering force was added to the velocity once per update, the wander steering drew a new direction once per update, and an analog mouse entry was pressed by the movement of one update. Their settings were all chosen at 60 updates per second.

## Decision

A setting that was read per update is now read per sixtieth of a second, so nothing changes at 60 updates per second and no setting has to be redone:

- A mouse X or Y entry of an input mapping compares its `dead_zone` with the movement over 1/60 s, that is the movement of the update divided by the elapsed time times 60. Its `Value` stays the movement of the update, so the sum over a gesture is the distance whatever the frame rate. The wheel stays in notches. With no elapsed time, a mouse axis is not pressed.
- A steering agent computes its command once per accumulated 1/60 s, four times at most in one update, and keeps the last command in an update that holds no step. The first update with elapsed time computes one at once. One step is what an update at 60 did: the velocity plus the force divided by the mass, limited. In desired velocity mode, `SteeringPhysicsBridgeComponent` writes the velocity of the body only in an update that computed a command: a kept command was already given, and writing it again would erase a velocity the game gave the body since (a recoil, a hit). It still moves a kinematic body and turns it at every update; in force mode it computes the velocity from the one of the body at every update.
- Between two steps of one update the body has not moved yet, so the agent estimates the velocity and position the command would give it (the desired velocity). The estimate stays in `Kinematics` and is never written to the body. No estimate is made for an entity with no kinetic or dynamic body, or with a character controller and no physics bridge: their velocity does not follow the command, as at 60. None is made either in the force mode of `SteeringPhysicsBridgeComponent`: that bridge integrates the force over the elapsed time, so the force stays the one of the velocity the body has, as before.
- The `IdleBrakingFactor` of the physics bridge is what remains of the velocity after 1/60 s (the factor raised to the elapsed time times 60).
- The wander steering draws once per accumulated 1/60 s, four times at most in one update.
- The 2D layers demo sends four ticks at most in one update.

The steering is not moved to physical units (force per second), which would have meant redoing every setting. Scaling the force of one update by the elapsed time was rejected: a behaviour that returns `wanted velocity - velocity` then overshoots under 60 and oscillates, and an agent that drives a character controller, whose velocity it does not read, changes speed with the frame rate.

## Consequences

A game tuned at 60 updates per second behaves as before. At other rates the steering and the mouse thresholds now behave as at 60, within what one step of delay makes: the command of an update is computed before the body moves and is applied to the whole update. Under 15 updates per second the steps beyond four are dropped. What a single update cannot follow still depends on the rate: the back and forth of `Seek` over a still target (wider behind a controller at 15, as before), and in the force mode of the physics bridge the time a very slow approach ends (`FollowPath` within 0.3 of its last point 5 s later at 15 than at 60, the same before this change). `CalculateCommand` computes one step; its `elapsedTime` only goes to the behaviours.
