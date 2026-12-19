# Contributing to Emberfold

Thanks for wanting to help. Bug reports, ideas and pull requests are all welcome, in English or Portuguese.

## How to take part

1. **Found a bug or have an idea?** [Open an issue](https://github.com/ManuelMouta/Emberfold/issues/new/choose).
2. **Want to work on something?** Look for [`good first issue`](https://github.com/ManuelMouta/Emberfold/labels/good%20first%20issue) or [`help wanted`](https://github.com/ManuelMouta/Emberfold/labels/help%20wanted), and leave a comment so nobody does the same work twice. For large changes, talk about it in an issue before writing code.
3. **Fork** the repository and create a branch from `main`.
4. **Open a pull request.** GitHub builds it and runs the tests on Linux, Windows and macOS. It can be merged once those pass and it has been reviewed.

## Getting set up

Follow [Play it](README.md#play-it) in the README. Then run every check:

```bash
tools/test.sh
```

It builds with warnings as errors, runs the tests and checks the performance budgets of the simulation. Please run it before opening a pull request. The scripts in `tools/` are written for macOS and also run on Linux (set `GODOT` to the Godot binary, see [docs/14-linux.md](docs/14-linux.md)); on Windows, use the equivalent commands in [docs/10-windows.md](docs/10-windows.md). The performance budgets were measured on an Apple M4, so they may fail on other machines without anything being wrong.

Other useful scripts:

| Script | What it does |
|---|---|
| `tools/editor.sh` | Opens the Godot editor with the right environment |
| `tools/ui-tour.sh` | Walks through menus and panels, screenshots to `out/`; must end with `TOUR ok` |
| `tools/bench-render.sh` | Measures rendering and photographs the seasons |
| `tools/art-shots.sh` | Close photographs of the world, to review art |
| `tools/build-models.sh` | Rebuilds people and animals with Blender |

## Rules that keep the game stable

1. `src/Sim` never references Godot. All game rules live there; `src/Game` only displays and sends commands.
2. The simulation is deterministic: no `System.Random`, no wall clock, no iterating a `Dictionary` or `HashSet` where order matters. Randomness only through `Rng.ForStream`. No `MathF.Sin`, `Pow` and the like in the simulation: their results can differ between systems.
3. The interface changes the game only through `Simulation.Commands`. A new command needs a fixed number in `CommandType`, `WriteBody`/`ReadBody` and a replay test.
4. New state goes into `ComputeStateHash` and `SaveGame` (bump `SaveGame.Version`), with a determinism test. Before changing the format, record a reference save of the current version (see `CompatibilityTests`).
5. Entities are stored as one array per field with a `SlotAllocator`. Iterate in slot order, and re-check state when an action runs: the world changes between the decision and the execution.
6. Hot paths (per tick or per frame): no LINQ and no allocations. In Godot code, cache `StringName` for shader parameters and actions.
7. Balance values and content go in `src/Game/data/*.jsonc`, not in code.
8. Code and comments in English. Every visible text exists in both languages, in `src/Game/locale/*.jsonc` or in the data files.
9. In the records of `Data/Definitions.cs`, `required` fields use `init` and optional ones use `set` (the JSON source generator loses the defaults of `init` fields).

The reasoning behind these rules is in [docs/05-arquitetura.md](docs/05-arquitetura.md) (Portuguese).

## Pull requests

- Keep them small and focused on one thing.
- Say what changed and how you checked it. For visual changes, add a screenshot.
- Only contribute code and assets that you have the right to share under the [MIT licence](LICENSE). Please do not add anything taken from *Banished* or other commercial games.
