# MiHordeCrowd

Crowd behaviour for large numbers of `NavMeshAgent`s. Agents keep the agent for what it is good at - path calculation, path following, staying on the mesh - and hand everything about *being in a crowd* to Burst jobs on
the worker threads.

Four pieces, each optional:

- **Separation** replaces the built-in local avoidance with a reactive push-apart pass.
- **Settling** lets a crowd come to rest instead of grinding against itself forever.
- **Detour** sends agents stuck behind a jam around it rather than queueing.
- **Path scheduling** paces repathing by distance to goal, so the ranks reaching the player update far more often than the ones still crossing the map.

## Be honest about performance first

**This is not primarily a performance package.** Measured at 2000 agents on one machine, separation costs about the same as Unity's built-in avoidance - roughly 1 ms either way. The built-in solver is native C++ already spread across job threads; it was never main-thread work waiting to be parallelised, and Burst has nothing to do with it because Burst compiles C#.

What you get instead:

- **The crowd stops snapping.** Built-in avoidance is *predictive*: it tries to stop agents ever overlapping, and when it fails - which in a dense horde is constantly - it resolves the overlap by displacing agents hard in one frame. That reads as popping, and at high density as agents visibly teleporting past each other. This is *reactive*: agents may overlap, and are pushed out by a clamped force proportional to overlap depth. Such a force cannot produce a discontinuity, so a crowd squeezing through a doorway compresses and relaxes.
- **The cost is yours to tune.** Update interval, push strength, per-group settings, repath budget. The built-in solver's cost is not.

Settling costs about **0.6 ms** at 2000 agents rather than saving it - `isStopped` stops an agent moving, not being simulated. Keep it because a crowd that comes to rest looks right, not because it buys frames. Measure before you believe any of these numbers on your own content.

## Setup

1. Drop `SeparationSystem` on any always-loaded manager object.
2. On the enemy prefab, add `NavMeshSeparationAgent` next to the `NavMeshAgent`.
3. Optionally add `HordeEntity` for chase behaviour, arrival, and freeze/resume.
4. Optionally drop `HordePathScheduler` on the same manager object.

Nothing else is required. With no settings asset assigned the system builds defaults in memory. If bodies register into a scene with no `SeparationSystem` you get a warning rather than silence.

## NavMeshSeparationAgent

Turns off the agent's own avoidance and feeds the separation push back in. It does not wrap or replace whatever drives the agent's destination, so existing enemy code keeps working untouched.

`separationRadius` is its own value rather than a read of `NavMeshAgent.radius`, because that radius is also the clearance the pathfinder keeps from walls - shrink it to pack a horde tighter and you quietly change how everything paths around corners. `Reset` and the *Match Radius To Agent* context menu seed it from the agent.

Pushes go back through `agent.Move`, which projects them onto the navmesh, so agents can never be pushed through a wall or off the mesh. `SeparationApplyMode.NEXT_POSITION` skips that projection and `NONE` discards the push; both exist for measurement rather than for shipping.

## HordeEntity

Chase behaviour and nothing else.

```csharp
entity.SetTarget(player);        // chase a transform
entity.SetDestination(point);    // walk to a fixed point instead
entity.ForceRepath();            // ignore the interval and threshold
entity.Freeze();                 // stop moving and repathing
entity.Resume();                 // start again, pathing fresh next frame
```

`Freeze` sets `isStopped` rather than disabling the agent. A disabled agent leaves the navmesh and has to be warped back, and anything standing on it during those frames pathed straight through where it used to be.

Repathing starts at a random point inside its own interval, so a wave spawned in one frame does not then repath in lockstep forever - which turns a smooth cost into a spike every interval.

## Settling

A crowd converging on one point never settles on its own: every agent steers at the target, the ones in front are in the way, separation pushes back, and the pack churns because neither side can win.

The fix is the one RTS games have used for decades. An agent settles when enough of the neighbours it is already overlapping are **closer to its goal than it is** and have **settled themselves**. The rank that genuinely arrived settles first, the rank behind sees settled neighbours ahead and settles, and it spreads outward a ring per tick. It carries the same information a carved navmesh would, without touching the navmesh - which matters, because `NavMeshObstacle` carving is built for tens of obstacles, not thousands.

What seeds it is the body saying so, through `WantsToMove`, not the system guessing from an arrival radius. A body knows whether it is trying to advance; inferring it is wrong for anything that stopped for a reason other thanh arriving. `HordeEntity` reports `!frozen && hasTarget && !arrived`.

Two details that are not optional:

- **Settled agents take `settledPushScale` of the push, not zero.** Zero leaves two agents that settled while overlapping stuck inside each other forever.
- **Settled agents keep turning to face the target.** A stopped agent does not rotate, and standing in the right place facing where the target used to be reads as having lost track of it even though staying put is correct. Facing is latched - it only turns when the target has actually moved, so a crowd already facing right costs nothing.

Goal refresh keeps running while settled and only the path request is skipped. An entity that stopped reporting where its goal is would believe it had arrived long after the target walked away, and the crowd would stay standing in the shape of a target that is no longer there.

## Crowd detour

Optional, off by default. An agent that settled while **still wanting to advance** is stuck, not arrived - and without this it simply waits, which is what makes the back of a long thin crowd look frozen.

With `detourEnabled`, such an agent scores the adjacent grid cells against the one it is standing in and slides towards whichever is emptier or nearer the goal. Cells further from the goal are never considered, so this is a way *around* the jam rather than a way out of it. It reaches the agent as another push term through the same `agent.Move`, so the navmesh projects it and an agent steered at a wall slides along it.

`detourDensityWeight` is how many metres of progress one occupant of a cell is worth giving up to avoid. Higher sends agents further out of their way to find room; lower keeps them pressing forwards.

**What this does not do:** route across a genuinely different path - a second bridge, say. That needs crowd density inside the pathfinding cost, which means A* over `NavMeshQuery` rather than `NavMeshAgent`. This fixes agents fanning out around a jam and circling a target instead of queueing behind the front rank.

## Path scheduling

Optional. `HordePathScheduler` decides when each `HordeEntity` repaths; without one, entities pace themselves.

Repathing a horde on one shared interval wastes most of it - agents about to reach the player and agents still crossing the map get the same share of a budget only the first group can use. Each entity's interval is instead a function of its distance to goal, so **priority falls out with no sorting anywhere**: an entity ten metres out is due ten times as often as one sixty metres out. Ranking them each frame would only change which entities win a frame that ran out of budget, and rotating where the scan starts spreads that more evenly than a sort would.

`guaranteedInterval` runs as a **separate first pass** and is not decoration: distance pacing alone can starve the far ranks indefinitely if the near ones keep filling the budget, and an entity that never repaths is one walking at where the player used to be.

Settled entities report themselves as infinitely far away, so they drop to the slow interval and free the budget for the ranks still walking.

The scheduler asks each entity for its distance as a *return value* from the repath rather than polling up front. Measuring distance means reading two transforms, and asking all of them to choose a hundred would cost more than repathing them.

`IRepathBody` is the contract, so anything with a destination can be paced by this.

## Groups

A group is one independent crowd. **The settings asset is the group identity**: bodies pointing at the same `SeparationSettings` push against each other, bodies pointing at different assets never meet. No registry to keep in sync, no way to typo a body into a group that does not exist. Leave the field empty for the default group.

| | Plane | Interval | Why |
| --- | --- | --- | --- |
| Flyers | `FULL_3D` | 1 | Genuinely need to separate vertically |
| Melee horde | `XZ` | 1 | Dense, and the thing you actually look at |
| Slow ranged | `XZ` | 3 | Barely moves, a third of the solves is unnoticeable |

Smaller groups are also cheaper than one big one, because a spatial hash gets cheaper faster than linearly as the population in it drops. The cost is that a flyer and a walker in the same spot will not push each other out - usually what you want for flyers. Where it is not, put them in one group with a plane that suits both.

## Settings

`Assets > Create > MiHordeCrowd > Separation Settings`.

**Scheduling** - `updateInterval` frames between solves; `completionMode` (`NEXT_FRAME` never blocks and uses last frame's positions, `LATE_UPDATE` joins in the same frame and can stall, `POLLED` joins only if already finished); `reusePushBetweenTicks`, which you want on with an interval above 1 or the crowd stutters.

**Grid** - `plane` (`XZ`, `XY` for 2D setups such as NavMeshPlus, `FULL_3D` for flyers; inactive axes are not scanned at all, so `XZ` is a third of the cell lookups of `FULL_3D`); `cellSize`, where 0 derives it from the largest radius each tick; `initialCapacity` so a spawn wave does not reallocate.

**Crowding** - `blockingEnabled`, `blockingNeighbours` (lower spreads the stop further out and packs looser), `settledHoldTicks` (hysteresis; without it an agent on a crowd's edge starts and stops several times a second), `settledPushScale`.

**Crowd Detour** - `detourEnabled`, `detourStrength`, `detourDensityWeight`.

**Push** - `pushStrength` in world units per second per unit of overlap; `maxPushSpeed` so an agent buried in a crowd is not launched.

All of these are read fresh each frame, so **changing them at runtime takes effect on the next tick**. `CaptureTuning` and `ApplyTuning` snapshot and restore the safe subset, which is what a quality scaler that backs the crowd off when the frame budget slips would use.

## Profiling

- `MiHordeCrowd.Separation.Tick` - sampling the roster and scheduling.
- `MiHordeCrowd.Separation.Complete` - joining the job. Near zero in `NEXT_FRAME` mode; if it is not, the solve is not finishing inside a frame.
- `MiHordeCrowd.Separation.Apply` - handing pushes back to the agents.
- `MiHordeCrowd.Pathing.Schedule` - deciding who repaths.

The solve itself appears in none of them, because it runs on the worker threads. `Apply` is the expensive one and is main-thread by necessity: one native call per agent per frame into `NavMeshAgent`.

`SeparationSystem` runs a Burst probe once at startup and warns if the jobs fell back to plain IL - the failure that looks like success, where everything still runs and the numbers are just several times worse.

Profile a **development build**, not the editor. `ENABLE_UNITY_COLLECTIONS_CHECKS` puts an atomic safety handle in front of every `NativeArray` and hash map access in these jobs, which is exactly the hot path.

## Requirements

Unity 6, plus `com.unity.burst`, `com.unity.collections` and `com.unity.mathematics`. The runtime assembly references no project code and no navigation package beyond `NavMeshAgent` itself.

## Extending

`ISeparationBody` is the contract: position, radius, goal and intent in; push and settled out. It mentions no `Rigidbody` and no number of dimensions, which is what lets a 3D navmesh scene and a 2D NavMeshPlus scene share one system. `NavMeshSeparationAgent` is just the implementation that ships with it.

## Relationship to MiHordeFlow

[MiHordeFlow](https://github.com/innocentmiau/MiHordeFlow) is the smaller one: separation, groups and path scheduling, and nothing that changes how agents behave. If all you want is a crowd that stops snapping, use that. This one adds settling, facing, arrival and detour - behaviour, with the tuning that comes with it.