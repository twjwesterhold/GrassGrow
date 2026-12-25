# Slice 1: Island Restoration

Design doc for the first playable slice of **Archipelago**, to be built in a new 3D (URP) project. This is the
document a fresh Claude Code instance should read first. Status labels:

- **Decided**: the designer has settled it.
- **Proposed**: Claude's suggestion, open to change.
- **Guess**: a starting number to be playtested, not a decision.

## Vision

A rustic, relaxing game. The player travels from a hub town (with a field office, and locals to work with) out to an
island chain. The long-term goal is islands that grow into **thriving ecosystems with a life of their own**: many
species, many interactions, and an island that keeps developing without the player once it passes a tipping point.

This slice is one island that proves the core loop is fun: a partly barren, partly vine-covered island that the
player restores.

## Pillars

1. **No player-facing time pressure** *(Decided)*. No calendar, no daily deadline. The world keeps moving whether or not
   the player acts, and that is the only pressure.
2. **What limits the player is logistics and biology, not a clock** *(Decided)*. Pack capacity, hauling and plant
   growth time pace the game. Rushing is inefficient and does not get blocked by a rule.
3. **Natural growth over manual planting** *(Decided)*. The player starts things and the ecosystem finishes them.
4. **Surveying and planning over repetition**. No tedium: no inventory chores without something else to do meanwhile.

## The slice

An island that is part barren dirt and part covered by an invasive vine that is spreading. The player clears the vine
and gets a native plant established that spreads by itself.

**Goal: stability** *(Proposed)*. The island counts as restored when native plants cover at least X% of the growable
land and the vine has been at 0% (or under Y%) for N consecutive days. This rewards a self-sustaining island and not a
coverage race, and it cannot be finished on day one.

## Species (placeholders; ecology comes later)

There is dirt plus two plants in this slice. Neither climbs, and neither depends on trees.

| | Role | Behavior | Real-world inspiration |
|---|---|---|---|
| **Vine** | Invasive | Fast spread across open ground by runners. Matures quickly, lives long. Smothers immature natives. Big seed bank. | Himalayan blackberry, ice plant, kudzu as a ground carpet |
| **Native** | Pioneer, nitrogen-fixing | Grows on bare dirt, slower than the vine, shorter-lived. Spreads naturally. Its mature plants are the source of seeds. | Lupine |

The names are data, so a generic "vine" and "grass" is fine to start with. *(Decided: ship the slice with two plants.)*

**\* Third species (deferred, not in slice 1):** a slow, long-lived **climax native** (cedar or similar). Mature climax
plants shade out the vine, produce the most valuable seeds, and take over as the pioneer dies back. This is what would
turn the pioneer's short life into succession. Keep the data model open for it, but do not build it yet.

## Time

- A continuous day/night cycle that runs on its own *(Decided)*. The player can stay up at night.
- The sim steps on a clock tick *(Proposed)*: starting at **one step per day, at dawn**, with ticks per day as a
  tuning knob. Overnight change reads clearly. More ticks per day is smoother.
- **Later, not now:** sleeping gives a benefit, and night expeditions for nocturnal species (the cycle is continuous so
  these work).
- **Later, not now:** actions that cost in-game time (planting 5 min, clearing vine 10 min, pulling a root 2 hours).
  Without a deadline competing for the player's time this is only a slowdown, so it needs something to compete with
  (crew pickups at dusk, daylight to work in). Design actions with a data field for time cost so adding it later is a
  number change. Do not enforce it yet.

## Plant lifecycle

All growth is a **per-day probability that rises with age** *(Decided)*.

Stages: **Immature, Mature, Senescent, then dead (cell becomes empty)**.

Each cell stores its species and its **age in days within the current stage**. For each stage a species defines
`minDays` and `maxDays` *(Proposed)*:

- Before `minDays` the chance of advancing is 0.
- After that it rises (linearly to start) and reaches 1 at `maxDays`.
- Advancing resets the age counter. Senescent advancing means death.

This makes cohorts thin out over a window with no lifespan assigned at planting, and it bounds the extremes (nothing
lives forever in a stage and nothing advances instantly). A planting wave that all dies at once is possible but spread
over several days. Dying plants should be visibly senescent before they die, and should leave seeds behind.

All randomness here uses the sim's seeded RNG and is reproducible. Visual-only variation (variants, jitter) keeps using a
position hash and never touches the sim RNG.

## Interactions *(Proposed)*

- Vine and native both spread into empty neighboring cells with a chance per mature neighbor per day.
- A cell holds one species, so the vine **blocks** native spread and planting into cells it occupies.
- The vine can **smother immature natives** with some probability. It cannot smother mature ones.
- Mature natives **suppress** vine spread into neighboring cells (reduce the spread chance per mature native neighbor).

Together these make planting a wall of natives along a cleared strip better than scattered clearing and planting.

## Vine removal

The vine can be **fully removed** from the island *(Decided)*.

- **Cut** removes the top growth. The root stays and the vine regrows from it with some chance per day.
- **Pull root** ends the cell permanently. More effort (and more clippings).
- Each cell can also hold a **seed bank** counter that decays over N days. Once the vine and its seed banks are gone, it
  stays gone, because the island is a closed system.
- **Surveying reveals** vine cells and roots, so the last sprouts can be found. This avoids a hunt for the last cell.

## Logistics (the main pacing constraint)

*(Proposed)*

- One **pack** with limited capacity. **Clippings and seeds share it**, so carrying one means not carrying the other.
- Clearing produces clippings. The **crew hauls clippings away at fixed times** (for example dawn and dusk). Nothing is
  lost by missing a pickup, so there is no deadline.
- The pack fills, the player works elsewhere (surveying, planting, collecting seeds) until the next pickup.
- Capacity can be upgraded.
- **Seeds** come from mature native plants.
- Constraint rule: a limit should **redirect** the player to other useful work, and never leave them waiting with
  nothing to do. Keep the drop-off close and the hauling quick.

## Planting vs. natural spread

- Hand planting puts a single immature plant in one cell. It is **deliberately weak**.
- Natural spread from mature natives is where scale comes from. The player's job is to establish it and protect it.
- Surveying: walk the island, identify and **mark** good spots to plant.

## Parked ideas (not in slice 1)

- **Fertilizer / compost** *(idea)*: made from vine clippings, which turns the hauling burden into a resource. It
  multiplies the spread chance **from existing mature natives** in an area for some days. It does nothing on empty
  ground, so planting a few seeds and then fertilizing beats planting everything by hand. Needs a second per-cell layer
  and is the first piece of the soil system.
- **Processing plant parts into items** *(idea; the designer had not considered it before)*: clippings, seeds and other
  plant parts can be turned into usable things (compost is the first, see above), probably by the crew or at the field
  office. This is a general system and not a one-off, so it is a natural place for the hub, the locals and more species
  to plug in later. Keep items and recipes data-driven when the time comes.
- **Soil quality and composition**, including nitrogen from the pioneer.
- Action time costs and sleep benefits (see Time).
- Night expeditions and nocturnal species.
- The third species above, then more species and relationships.
- A vine that climbs trees, and dead forests.
- Hub town, locals, field office, a second island, and boat travel.
- Canopy fade (see-through foliage above the player) with a fixed isometric-style camera.

## Tuning knobs and starting guesses *(Guess; playtest these)*

The three ratios that define the game are in bold.

| Knob | Starting guess |
|---|---|
| Real-time length of a day | 10 minutes |
| Sim steps per day | 1 (at dawn) |
| Vine: immature to mature (min to max days) | 1 to 3 |
| Vine: spread per mature neighbor per day | 0.15 |
| Native: immature to mature (min to max days) | 3 to 8 |
| Native: mature to senescent (min to max days) | 15 to 30 |
| Native: senescent to dead (min to max days) | 2 to 6 |
| Native: spread per mature neighbor per day | 0.05 |
| Native suppression of vine, per mature neighbor | 0.1 |
| Pack capacity | 20 |
| Clippings per cut / per root pulled | 1 / 2 |
| Crew pickups | dawn and dusk |
| Stability goal (X% natives, N days) | 60% for 5 days |

**Ratios to watch:**
1. Vine spread rate vs. the player's clearing rate. At full pack capacity the player should clear faster than the
   vine spreads, roughly 1.5 to 2 times.
2. Native maturity time vs. vine regrowth time.
3. Pack capacity vs. crew pickup frequency.

## Architecture notes (for the 3D port)

- Keep `Assets/Scripts/Simulation` as plain C# with no `UnityEngine` dependency. It moves over unchanged apart from the
  data changes below.
- **Cell data becomes:** species id (0 = empty), stage, age in days within the stage. Plus layers: vine root, vine seed
  bank. Species behavior is data (a `PlantType` asset in Unity, a plain class in the sim), not hard-coded `if`s.
  Keep the sim deterministic and serializable (cells, extra layers, RNG state, step count).
- A `DayClock` (separate from the sim clock) drives the day/night cycle and tells the sim when to step.
- **One serializable `GameState`:** pack contents, seeds, day count, the sim snapshot, player position.
- Rendering: the island on the XZ plane, grass drawn with GPU instancing (tens of thousands of cells; no GameObjects per
  cell). A 3D renderer replaces `GrassRunner` and `GrassBender`.
- Interaction logic lives on the thing being interacted with (a cell or plant exposes cut, pull, plant).
- Input through Input System actions. UI is display-only, in UI Toolkit.

## Build order

1. New URP 3D project: git and LFS, copy `.gitattributes`, `.gitignore`, `.editorconfig`, CLAUDE.md (updated for 3D) and
   the `Simulation` folder.
2. Multi-species sim with age and per-day lifecycle probabilities, with tests for determinism and expected stage
   durations.
3. Render the island in 3D with instancing. Player with CharacterController and a fixed isometric camera.
4. Interactions: cut, pull root, plant, collect seeds.
5. `DayClock`, lighting, pack and crew hauling, `GameState` with save and load.
6. Surveying and marking, the stability goal, HUD.

## Open questions

- Real setting and species names (placeholders for now).
- How should the player find out what the stability goal needs? (A field office report?)
- How much of the vine's seed bank is visible to the player?
- Is sim step frequency one per day or more?
