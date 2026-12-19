# Technology assessment for Banished 2 (macOS only)

> Date of analysis: 6 December 2026
> Development machine checked: Apple Silicon (arm64), macOS 27.0.1, Xcode 27.0. Godot, Rust/Cargo and .NET are not yet installed.

## 1. What the game demands of the technology

A Banished-style city builder has a very specific technical profile. It demands little in cutting-edge graphics and a lot in simulation:

| Requirement | Why it matters | Weight |
|---|---|---|
| Simulation of hundreds of agents with needs, tasks and paths | It is the heart of the game (villagers, animals, merchants) | Very high |
| Large terrain grid with pathfinding (in Banished a large map has about 250,000 nodes, with more than 30,000 entities; see doc 02) | Movement, construction and logistics | Very high |
| Thousands of static objects (trees, stones, fields): about 8000 visible at maximum zoom in the original | Requires *instancing* in rendering | High |
| Seasons, snow and crop growth | Global visual changes (shaders) | Medium |
| Dense interface (panels, tables, charts, build menus) | A city builder lives in its UI | High |
| Reliable saving and loading, deterministic simulation | Long games, debugging and tests | High |
| Declarative data (buildings and resources defined in files) | Game balance and future mods | High |
| Exporting and signing a macOS app (.app, notarisation) | Distribution (Steam or direct) | Medium |
| **AI-assisted development** (this project is made with Claude Code) | The code and scenes must be readable text, testable from the command line | Very high |

The last point weighs heavily in the choice. An engine whose work happens mostly in text files and on the command line, and less in a graphical editor, lets the AI do much more of the work reliably.

## 2. Candidates evaluated

### A. Godot 4.7 (GDScript + C#): **recommended**

- **Current status:** stable Godot 4.7 came out on 18 June 2026 and has already had maintenance releases 4.7.1 and 4.7.2. Since Godot 4.4 (March 2025) there is a **native Metal** driver for Apple Silicon, which replaced MoltenVK (Vulkan translated to Metal) and is equal or faster. It also includes MetalFX upscaling.
- **Licence:** MIT. No royalties or fees, and no risk of pricing changes like those Unity had in 2023.
- **Pros for this game:**
  - Scenes (`.tscn`) and resources (`.tres`) are text files, great for the AI to edit and for comparing versions in git.
  - `MultiMeshInstance3D` handles thousands of trees and stones with a single draw call. There are also Terrain3D (plugin), custom shaders for seasons and snow, and a complete UI system (Control, Container, Theme, Tree, ItemList, charts).
  - It can run without an interface (`--headless`), which allows automated tests and accelerated simulations on the command line.
  - **C# (.NET 8+)** gives near-native performance for the simulation core. GDScript is left for UI and scene glue. If needed, GDExtension in C++ or Rust serves for critical points.
  - Export to macOS with signing and notarisation built into the editor.
- **Cons:**
  - GDScript is slow for heavy simulation, so the core must be written in C# from the start.
  - The graphical editor is still useful for some visual work (lighting, materials), which is done by you and not by the AI.
  - Smaller community than Unity's in ready-made city-builder tools.

### B. Unity 6

- **Licence:** Unity Personal is free up to 200,000 USD in revenue and funding, with the optional splash screen in Unity 6. Pro costs about 2,310 USD per year per seat (a 5% increase in January 2026).
- **Pros:** a mature engine and the largest asset ecosystem, such as terrain tools, UI tools and pathfinding (A* Pathfinding Project). DOTS/ECS scales to tens of thousands of agents. C# is fast. Native Metal for many years.
- **Cons for this project:**
  - Scene and prefab files are large YAML with GUIDs, hard for the AI to edit without breaking references. In practice the work gets stuck in the editor.
  - It is a proprietary engine, with a history of commercial policy changes.
  - The editor is heavy and compile and reimport times are longer.
  - DOTS adds a lot of complexity that a Banished (hundreds, not tens of thousands, of agents) does not need.

### C. Swift + RealityKit / Metal (100% native Apple)

- **Status:** at WWDC 2025 Apple soft-deprecated SceneKit and points to **RealityKit** as the modern 3D engine (ECS, macOS, iOS, visionOS and tvOS). SpriteKit (2D) was not deprecated. Metal 4 is available for anyone who wants a custom renderer. Xcode 27 is already installed.
- **Pros:** maximum performance and integration with macOS (SwiftUI for menus, Game Center, controls, MetalFX). Code that is 100% text and Swift, which the AI knows well. No third-party dependencies.
- **Cons:**
  - RealityKit was designed for AR and small scenes, not for an isometric RTS with enormous terrain and thousands of objects. It lacks terrain, automatic LOD, level tools and game UI.
  - With raw Metal an engine has to be built from scratch (terrain, shadows, instancing, picking, UI, audio, tools). That is what Luke Hodorowicz did in C++: about 3 years for one person, including the engine, with 3.3 MB of code. He himself advises "multiply your time estimate by 3".
  - Small game ecosystem in Swift, with few libraries and examples.

### D. Bevy 0.20 (Rust)

- **Status:** version 0.20 came out on 8 October 2026 (WESL shaders, rendering and UI improvements). It has not yet reached 1.0, and releases bring breaking changes every 3 to 4 months.
- **Pros:** high-performance ECS, ideal for simulation. Everything is code, perfect for the AI. Metal via wgpu.
- **Cons:** no mature visual editor, game UI still immature (critical in a city builder) and an unstable API, which forces frequent migrations. Rust has slow compilation and a steep learning curve. Cargo and Rust are not installed.

### E. C++ with a custom engine (like the original)

- True to the spirit of Banished and with total control, but it is the longest path. It only makes sense if the goal is to learn how to make engines, not to finish the game.

### F. Unreal Engine 5

- Excessive for this visual style. Very heavy editor, projects of many GB and binary Blueprints that are not AI-friendly. Development support on macOS is second-class. Discarded.

## 3. Decision matrix

Score from 1 (bad) to 5 (excellent), weighted by the requirements in section 1.

| Criterion (weight) | Godot 4.7 + C# | Unity 6 | Swift + RealityKit/Metal | Bevy 0.20 | Custom C++ |
|---|---|---|---|---|---|
| Simulation performance (3) | 4 | 5 | 5 | 5 | 5 |
| Rendering of terrain and thousands of objects (2) | 4 | 5 | 2 | 4 | 3 |
| Dense city-builder UI (3) | 4 | 4 | 4 (overlaid SwiftUI) | 2 | 1 |
| AI-development friendly (3) | 5 | 2 | 4 | 5 | 4 |
| Speed to a playable prototype (3) | 5 | 4 | 2 | 3 | 1 |
| macOS integration and quality (2) | 4 | 4 | 5 | 4 | 4 |
| Cost, licence and commercial risk (1) | 5 | 3 | 5 | 5 | 5 |
| Platform stability (1) | 4 | 4 | 3 | 2 | 5 |
| **Weighted total (max. 90)** | **80** | **69** | **63** | **67** | **52** |

## 4. Recommendation

**Godot 4.7 with C# for the simulation core and GDScript/C# for presentation and UI.**

> **Update (6 December 2026):** the recommendation was accepted and the foundations are implemented. The real structure of the code and the final decisions are in [05-arquitetura.md](05-arquitetura.md); the layout below is the original proposal.

Proposed architecture, inspired by the separation that Banished itself uses between simulation and rendering:

```
banished2/
├── sim/                 # Pure C# library (no Godot dependencies)
│   ├── World/           # Terrain grid, cell occupancy, natural resources
│   ├── Agents/          # Villagers, needs, task state machine
│   ├── Jobs/            # Professions, work assignment, priorities
│   ├── Economy/         # Inventories, warehouses, markets, trade
│   ├── Pathfinding/     # Hierarchical A* over the grid + road costs
│   ├── Seasons/         # Calendar, temperature, crop growth
│   └── Save/            # Deterministic serialisation
├── sim.tests/           # xUnit tests: run years of play without graphics
├── data/                # Definitions of buildings, resources and professions (JSON/TOML)
└── game/                # Godot project: camera, terrain, MultiMesh, UI, input, audio
```

Principles (several come directly from the lessons of Banished's author, see doc 02, section 7):
0. **Keep the simplifications that made Banished viable:** everything on a grid, a camera that always looks down with no horizon (no LOD and a single shadow map), a population in the hundreds. It was by abandoning these simplifications that the author's next game went years without being finished.
1. **Fixed-step, deterministic simulation** (for example 10 to 20 ticks per game second, with speeds 1×/2×/5×/10×), independent of the frame rate. Godot only reads the state and interpolates.
2. **Data outside the code:** every building, resource and profession is defined in a file, just like Banished's `.rsc`. It makes game balance easier, and future mod support.
3. **Automated tests without graphics:** the AI can validate the economy (for example, "a village of 5 families survives the 1st winter") with `dotnet test`, without opening the game.
4. **Instanced rendering:** trees, stones, crops and villagers in `MultiMeshInstance3D` grouped by map *chunks*.
5. **Two-layer pathfinding, as in the original:** a connectivity map by flood fill answers "is there a path?" in O(1), a coarse graph by blocks estimates walking distances for decisions, and the fine A* runs on its own thread.
6. **AI by utility weights** (needs with weights) instead of hierarchical state machines, and **professions, resources and item types always in data**, never in code. Banished's author explicitly regretted having done the opposite.

### Tools to install when we move forward

- Godot 4.7.x **.NET version** (macOS universal)
- .NET SDK 8 or higher
- (optional) Blender for low-poly models and Terrain3D for the terrain

### When to choose another option

- **Unity 6:** if you prefer to work mostly in a visual editor and want to buy ready-made assets (terrain, UI, pathfinding).
- **Swift + Metal:** if the main goal is to learn Apple's graphics programming and the deadline does not matter.

## Sources

- [Godot 4.4 dev 1: Metal backend (Stuart Carnie, GH-88199)](https://godotengine.org/article/dev-snapshot-godot-4-4-dev-1/)
- [Godot 4.4 release](https://godotengine.org/releases/4.4)
- [CG Channel: Godot 4.4 uses Metal natively](https://www.cgchannel.com/2025/03/5-key-features-for-cg-artists-in-godot-4-4)
- [Godot 4.7 release](https://godotengine.org/releases/4.7/) · [Phoronix: Godot 4.7 released](https://phoronix.com/news/godot-4.7-released) · [Godot 4.7.1](https://godotengine.org/article/maintenance-release-godot-4-7-1/)
- [Unity: plan and pricing changes](https://unity.com/products/pricing-updates)
- [WWDC25 session 288: Bringing your SceneKit projects to RealityKit](https://developer.apple.com/videos/play/wwdc2025/288/)
- [Apple: SceneKit soft-deprecated, no removal date](https://developer.apple.com/forums/thread/795520) · [SpriteKit remains supported](https://developer.apple.com/forums/thread/830810)
- [Bevy 0.20](https://bevy.org/news/bevy-0-20/) · [Bevy 0.19](https://bevy.org/news/bevy-0-19/)
