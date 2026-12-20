# 06: Detailed development plan

> Status: **in force**, 6 December 2026.
> MVP scope: [04-ambito-mvp.md](04-ambito-mvp.md). Architecture and rules: [05-arquitetura.md](05-arquitetura.md).

## How to read this plan

- The work is divided into **phases**. Each phase ends with something you can see and play.
- Each task has an identifier (for example `2.4`), what must be done, and how it is verified.
- **S** marks work in the simulation, **J** in the Godot project, **D** in data or documentation.
- Every task follows the "definition of done" in doc 05 (tests, budgets, saving, documentation).
- Phases 1 to 7 are the MVP. Phase 8 onwards are the later versions.

| Phase | Outcome | Status |
|---|---|---|
| 0 | Foundations | **Completed** |
| 1 | Interactive world | **Completed** (real export done in 7.12) |
| 2 | First villager | **Completed** |
| 3 | Construction | **Completed** |
| 4 | Needs and survival | **Completed** |
| 5 | Seasons, farming and soil | **Completed** |
| 6 | Population and skills | **Completed** |
| 7 | Complete MVP | **Completed** (export 7.12 done in Phase 21) |
| 8 | Food variety | **Completed** |
| 9 | Clothing, stone and ore | **Completed** |
| 10 | Health and happiness | **Completed** |
| 11 | Languages, trade and markets | **Completed** |
| 12 | Education, nomads and town hall | **In progress** |
| 13 and 14 | Later versions | |

---

## Phase 0: Foundations (completed)

| # | Task | Verification |
|---|---|---|
| 0.1 | Install Godot 4.7.2 .NET; confirm .NET 10 | `Godot --version` |
| 0.2 | Git repository, solution, build rules, `.editorconfig` | `tools/test.sh` |
| 0.3 | **S** Deterministic random generator per system, hashing, noise | `RngTests` tests |
| 0.4 | **S** Layered `WorldGrid`, with chunks and versions | `MapGeneratorTests` tests |
| 0.5 | **S** Map generator: relief, river, mountains, fertility, forest, stone, iron, berries, starting location | 4 seeds validated at 512×512 |
| 0.6 | **S** Calendar (12 months, 4 seasons) | `SimClockTests` |
| 0.7 | **S** Climate: personality of the year, daily temperature, snow | `ClimateTests` |
| 0.8 | **S** Ecosystem: growth, seeds and death of trees; bushes | `EcologyTests` |
| 0.9 | **S** Data in JSON with validation (8 resources, 10 buildings, 3 climates, 3 difficulties) | `GameDataTests` |
| 0.10 | **S** Simulation cycle, commands, events, state hash | `DeterminismTests` |
| 0.11 | **S** Save and load with verification | `SaveGameTests` |
| 0.12 | **S** Connectivity and A* | `NavigationTests` |
| 0.13 | **S** Measurements with budgets | `Sim.Bench --check` |
| 0.14 | **J** Terrain by chunks, water, light and shadows | Screenshot |
| 0.15 | **J** Trees and stones through `MultiMesh`, with simplified models at a distance | 120 FPS at 2560×1440 |
| 0.16 | **J** Camera, HUD, speed control | Play with `tools/run.sh` |
| 0.17 | **J** Automatic rendering benchmark | `tools/bench-render.sh` |
| 0.18 | **D** Architecture and plan documents | This file |

---

## Phase 1: Interactive world

**Goal:** the player explores the map, watches the seasons go by, understands the terrain, and starts, saves and loads games.

| # | Task | Verification |
|---|---|---|
| 1.1 | **J** Convert the mouse position into a map cell (ray against the relief) and show a cell cursor | The cursor follows the mouse at any zoom and rotation |
| 1.2 | **J** Cell information panel: terrain, fertility, natural element and its state | Clicking a tree shows species and age |
| 1.3 | **J** Overlay system: a 512×512 data texture read by a terrain shader. First overlays: grid, fertility, walkable | Key to toggle; cost below 0.2 ms |
| 1.4 | **J** Own shaders for terrain and trees, with global season and snow parameters | They replace the default materials without losing FPS |
| 1.5 | **J** Visible seasons: autumn tones, broadleaf trees bare in winter, snow on the ground and on the canopies according to `SnowDepth` | Run a year at 10× and see the four seasons |
| 1.6 | **J** Water with animated ripples and a smoothed shoreline | Screenshot |
| 1.7 | **J** Camera: zoom centred on the cursor, drag the map with the mouse, limits at the edges | Manual test |
| 1.8 | **J** Interface base: theme (font, panels, colours), automatic scaling by resolution | Legible at 1440p and on a Retina screen |
| 1.9 | **J** Main menu and new game screen: name, seed, terrain, climate, difficulty | Create games with different options |
| 1.10 | **J** Package `data/` in the game and read it through Godot when exported | An exported `.app` starts without the repository |
| 1.11 | **J** Save, load and autosave, in `~/Library/Application Support/Emberfold` | Save, quit, load and continue |
| 1.12 | **S** Command log in the save, to replay a game from the start | Test: replaying the commands gives the same hash |
| 1.13 | **J** Debug panel (F3 key): times per system, rebuilt chunks, memory | Visible in game |

**Done when:** you start a game from the menu, travel around the map for a game year with the seasons changing, and save and load without differences.
**Performance:** 120 FPS at 1440p in all views, with the new shaders.

**Result (6 December 2026):**
- All tasks done and verified by `tools/test.sh` (42 tests), `tools/bench-render.sh` (photographs of the four seasons and of the overlays) and `tools/ui-tour.sh` (menus, camera controls, save, load).
- **To be confirmed by the user:** the real trackpad gestures (two fingers and pinch). The tests send the events macOS should generate, but only the hardware can confirm.
- **Deviations:**
  - 1.10: the data goes inside the project and is read through `res://`. Exporting a real `.app` was left for 7.12, because it requires the Godot export templates.
  - Performance: 113 FPS at maximum zoom (target 120). The GPU has headroom (see doc 05); left for 7.11.
- **Extra:** automatic interface test (`tools/ui-tour.sh`), allocation measurement in the benchmark and GPU stress mode (`--render-scale=2`).

---

## Phase 2: First villager

**Goal:** a villager walks around the map, fells the trees marked by the player and carries the logs to a pile.
This phase defines the architecture of the agents. It is the most important one after the foundations.

| # | Task | Verification |
|---|---|---|
| 2.1 | **S** Entity store for villagers: arrays per field, stable identifiers with generation, creation and removal deferred to the end of the tick | Tests for creation, removal and reuse of identifiers |
| 2.2 | **S** Inventories: quantities per resource, with a weight limit | Tests for adding, removing and exceeding |
| 2.3 | **S** Occupancy layer on the map (which building occupies each cell) and connectivity invalidation | Placing a pile blocks the path and updates the regions |
| 2.4 | **S** Movement along a path: position in cell plus progress in integers; speed according to the terrain cost | Test: covers 100 cells in the expected number of ticks |
| 2.5 | **S** Path service: request queue with a budget per tick; the response always arrives on the same relative tick, to preserve determinism | Test with 300 simultaneous requests |
| 2.6 | **S** Coarse graph by chunks to estimate walking distances, updated locally | Mean error below 15% against A* |
| 2.7 | **S** Task board: tasks with location, type and age; reservation by a villager; distance limit that grows with the age of the task (lesson from the original) | Test: the nearest task is chosen first |
| 2.8 | **S** Action queue per villager: go to, work for N ticks, pick up, drop | Full sequence test |
| 2.9 | **S** "Mark gathering" command (trees, stone, iron in an area) and "place pile" command. **Warning:** today the save does not include commands still in the queue; saving right after an order would lose it. Also save the pending queue (or apply it before saving) | Scenario test, including saving with a pending command |
| 2.10 | **S** Worker behaviour: choose a task, go, fell (2 logs per adult tree), carry to the nearest pile | **Scenario:** 1 villager, 10 marked trees, the pile ends up with 20 logs |
| 2.11 | **J** Draw villagers with `MultiMesh`, interpolating between ticks | Smooth movement at 120 FPS and at any speed |
| 2.12 | **J** Select a villager, follow with the camera, panel with name and "what they are doing" | Manual test |
| 2.13 | **J** Gathering tool: drag a rectangle; marked trees are highlighted | Manual test |
| 2.14 | **J** Debug overlays: path of the selected villager, pending tasks | Debug key |
| 2.15 | **S** Measurement with 300 villagers executing random tasks | Mean tick below 0.3 ms; zero allocations |

**Done when:** scenario 2.10 passes in the tests and can be seen happening in the game.

**Result (6 December 2026):**
- All tasks done. 65 tests, including 1 villager + 10 trees = 20 logs, saving in the middle of work with a pending command and continuing identically, and replay with villagers.
- `tools/ui-tour.sh` runs the full circuit through the interface: places a pile and marks trees with the mouse, lets the villagers work and confirms that the logs reach the store; selects a villager by clicking on them.
- 300 villagers working: 79 µs per tick on average (target 300 µs); **zero memory allocated in the second game year** (the first year allocates 332 KB while the buffers grow to working size).
- Rendering with 300 villagers working (`tools/bench-render.sh 2560x1440 --crowd`): 112 to 120 FPS.
- Inside the game a tick with 300 villagers costs 128 µs when run back to back and 0.2 to 0.8 ms when run alone between frames (cold cache). In the worst case at 10× that is about 0.4 ms per frame; left for 7.11 (for example, a task index per chunk instead of walking through all of them).
- **Differences from the plan:**
  - all settlers are adult workers; children and complete families come in Phase 6;
  - the starting goods stay in a settlers' cart (not buildable) that only gives out goods: villagers never deliver to it, so piles are needed from the start;
  - the flaw in 2.9 (pending commands not saved) was resolved.
- **For Phase 3:** the buildings of the Easy and Medium difficulties (houses, barn) are not yet placed at the start (task 6.4).
**Risks:** the cost of A* with many requests (mitigated by 2.5 and 2.6); determinism if paths are ever computed on another thread (which is why 2.5 fixes the response tick).

---

## Phase 3: Construction

**Goal:** the player places buildings; the workers bring the materials and the builders put them up.

| # | Task | Verification |
|---|---|---|
| 3.1 | **S** Entity store for buildings: type, position, rotation, state (planned, under construction, completed) | Tests |
| 3.2 | **S** Placement rules: terrain, slope, occupancy, distance from the edges; resizable buildings. **Warning:** (a) a building that blocks must not trap villagers standing on its cells (push them out or refuse); (b) when the topology changes, increment the version of the affected chunks, so that the grey "unreachable" tint of marked trees is updated | Tests with valid and invalid cases, including a villager inside the area |
| 3.3 | **S** Building sites: list of missing materials, delivery tasks, construction work after everything is delivered | **Scenario:** wooden house built with 16 logs and 8 stones |
| 3.4 | **S** Builder profession (the first profession besides worker) | Only builders do construction work |
| 3.5 | **S** Pause and cancel building sites; demolish with partial return of materials | Tests |
| 3.6 | **S** Storage: pile (materials) and barn (food and goods), with capacity and accepted types | Capacity tests |
| 3.7 | **S** Dirt road: own layer on the map, reduces the movement cost (+17% speed) | A* prefers the road |
| 3.8 | **S** Automatic clearing of the building site terrain (trees and stones on the spot) | Scenario |
| 3.9 | **J** Build menu by categories, with keyboard shortcuts | Manual test |
| 3.10 | **J** Placement preview: green or red, cost, rotation with R | Manual test |
| 3.11 | **J** Provisional models for the 10 MVP buildings, generated in code, with construction states | Screenshot |
| 3.12 | **J** Building panel: construction state, materials delivered, pause and demolish buttons | Manual test |
| 3.13 | **J** Draw roads on the terrain (through the data texture from 1.3) | Screenshot |

**Done when:** you build a house, a barn and a road connecting them, and the village is saved and loaded correctly.

**Result (6 December 2026):**
- All tasks done. 82 tests, including: house built with exactly 16 logs and 8 stones; terrain cleared before building; pause and resume; cancelling returns everything; demolishing returns half; a villager inside the building does not get trapped; road 17.6% faster; bridge connects the banks; trees do not sprout on roads; coarse graph rebuilt identical to the live one after building; saving in the middle of construction and continuing identically.
- **Criterion met in the real game:** `tools/ui-tour.sh` (Medium game) places a house and a road with the tools, adds a barn, lets the village work until house and barn are completed and connected by the road (day 36), opens the building panel and confirms that saving and loading gives the same state.
- `tools/bench-render.sh` photographs all the completed MVP buildings (`out/bench-edificios.png`).
- The barn has no function yet: nothing produces food or tools, and the goods do not leave the cart. It is marked "function in the next phase".
- **User decisions:** wooden bridge already in this phase (Q1); all buildings in the menu, those that do nothing yet marked "function in the next phase" (Q5).
- **Differences from the plan:**
  - roads and bridges are built by the builders (in the original, builders make the bridges; who makes the roads is not documented);
  - refunds from demolitions go straight to the store, without transport;
  - Hard mode comes without stone: the first house waits for stones to be gathered (as in the original).
- Performance maintained: 300 villagers at 80 µs per tick; 115 FPS at maximum zoom.

---

## Phase 4: Needs and survival

**Goal:** villagers need to eat and keep warm, and they die if the village fails. This is where the game is born.

| # | Task | Verification |
|---|---|---|
| 4.1 | **S** Needs per villager: hunger, warmth, health; constants in `config.jsonc` | Tests |
| 4.2 | **S** Houses: assignment of residents, house inventory (food and firewood) | Tests |
| 4.3 | **S** Decision by priorities with thresholds: eat, keep warm, supply the house, fetch a tool, work ("rest" is left for happiness, outside this phase) | Test: a hungry villager interrupts work |
| 4.4 | **S** Eating: from the house; if empty, from the nearest barn; emergency meal on long walks | Scenario |
| 4.5 | **S** Heating: the house consumes firewood according to the temperature; hypothermia below 7 °C without a heated shelter | **Scenario:** without firewood in winter, the villagers die of cold |
| 4.6 | **S** Death by hunger and by cold; removal of the entity; event | Scenario |
| 4.7 | **S** Woodcutter: 1 log gives 3 firewood | Scenario |
| 4.8 | **S** Gatherer: berries from the bushes within the work radius; the bushes get depleted and regenerate | Scenario |
| 4.9 | **S** Deer as entities: herds that move around in quiet forest | Population test |
| 4.10 | **S** Hunter: hunts deer within the work radius | Scenario |
| 4.11 | **S** Tools: wear with use; reduced productivity without a tool | Test |
| 4.12 | **S** Blacksmith: 1 iron plus 1 log gives 1 tool | Scenario |
| 4.13 | **S** Professions of the production buildings and assignment of workers to buildings | Tests |
| 4.14 | **J** Icons over villagers and houses (hunger, cold), as in the original | Manual test |
| 4.15 | **J** Event log and notifications (out of firewood, starved to death…) | Manual test |
| 4.16 | **J** Resource panel with totals | Manual test |
| 4.17 | **J** Professions panel (more and fewer per profession) | Manual test |
| 4.18 | **S** Test "bot": a fixed build order that plays on its own | **Scenario:** 4 families survive the first winter with the reference plan |

**Done when:** scenario 4.18 passes and, without firewood or food, the village dies.
**Performance:** mean tick below 0.3 ms with 100 villagers.

---

## Phase 5: Seasons, farming and soil

**Goal:** the complete yearly cycle, with the improvements to climate, soil and ecosystem.

| # | Task | Verification |
|---|---|---|
| 5.1 | **S** Crop fields: sow in spring, grow, harvest in autumn; 1 farmer per 56 cells | **Scenario:** one field gives about 600 food per farmer |
| 5.2 | **S** Frost: kills crops not yet harvested; late frost kills seedlings | Test with harsh climate |
| 5.3 | **S** Soil: each harvest uses up fertility; fallow recovers it; yield proportional to fertility | Test over 5 years |
| 5.4 | **S** Command to switch a field between crop and fallow | Test |
| 5.5 | **S** Climate effects: dry and rainy summers change the yield | Test |
| 5.6 | **S** Snow on the ground slows movement and prevents berry gathering | Test |
| 5.7 | **S** Forester: plants and fells trees within the work radius | Sustainable forest scenario |
| 5.8 | **S** Deer: breeding in spring, deaths in harsh winters, migration, depletion by hunting | 10-year population test |
| 5.9 | **S** Tune the ecology of the forests with active woodcutters (20-year balance) | Test |
| 5.10 | **J** Visible fields: growth stages, crop colour, fallow | Screenshot |
| 5.11 | **J** Fertility overlay when placing a field; field panel | Manual test |
| 5.12 | **J** Indicator of the character of the year (winter and summer) in the HUD | Manual test |

**Done when:** a village with fields, gatherers and hunters gets through three years, including a harsh winter.

---

## Phase 6: Population and skills

**Goal:** the village grows by itself, with families, generations and the improvements to skills and ages.

| # | Task | Verification |
|---|---|---|
| 6.1 | **S** Ages: 5 years of age per game year; child, adult, elder; death by old age | Test |
| 6.2 | **S** Families: a couple only forms if there is an empty house | Test: with no free houses, the population stagnates |
| 6.3 | **S** Births: pregnancy, space in the house, enough food | Test |
| 6.4 | **S** Starting conditions per difficulty: families, resources, buildings already built | Three start scenarios |
| 6.5 | **S** Skills: level from 0 to 100 per profession, rises with practice, falls without it; productivity from 60% to 130% | Test |
| 6.6 | **S** Profession assignment prefers whoever has the most skill; changing profession loses experience | Test |
| 6.7 | **S** Children inherit a small bonus in their parents' profession | Test |
| 6.8 | **S** Children from age 6: light tasks near home, reduced load | Test |
| 6.9 | **S** Elders: slower, carry less, keep their skill, may retire | Test |
| 6.10 | **S** Requirements per task (strength, maximum distance from home, minimum age) | Test |
| 6.11 | **J** Villager panel: age, family, house, skills | Manual test |
| 6.12 | **J** Professions panel shows the average skill and who is best at what | Manual test |
| 6.13 | **J** Distinct provisional models for children, adults and elders | Screenshot |
| 6.14 | **S** Test "bot" over 5 years | **Scenario:** from 4 families to about 40 inhabitants in year 5 |

**Done when:** scenario 6.14 passes on the three difficulties.
**Performance:** mean tick below 0.5 ms with 300 villagers.

---

## Phase 7: Complete MVP (completed)

**Goal:** a game that can be played from start to finish, balanced and presentable.

| # | Task | Verification |
|---|---|---|
| 7.1 | **J** Statistics panel with charts: population, food, firewood | Manual test · **done** (K; history in save v8) |
| 7.2 | **J** Panels for all buildings: workers, production, inventory | Manual test · **done** |
| 7.3 | **J** Overlay of the work radii when placing and when selecting buildings | Manual test · **done** |
| 7.4 | **J** Options screen: graphics quality, volume, keys | Manual test · **done** |
| 7.5 | **J** In-game help: list of controls and tips for the first steps | Manual test · **done** (F1) |
| 7.6 | **J** First art pass: generated models for buildings, villagers, trees and animals, in the style of the original | Screenshots · **done** before the phase (doc 05, D20) |
| 7.7 | **J** Simple animations: walk, work, carry | Manual test · **done** (no tools in hands) |
| 7.8 | **J** Sound: ambience per season, work sounds, interface | Manual test · **done** (generated in code) |
| 7.9 | **S** Balance: adjust the data until the reference "bots" survive on Hard and thrive on Easy | Automatic scenarios on the three difficulties: the bot reaches year 5 with no deaths (Hard 32 to 48 inhabitants, Medium 40 to 60, Easy 48 to 72) and an abandoned village dies (`LosingTests`) · **done** |
| 7.10 | **S** Decide the length of the year (was 60 minutes at 1×) based on real play | **Decided:** 30 minutes at 1× (3 to 10×), 20 ticks per second; the balance does not change |
| 7.11 | **S+J** Performance pass with 300 villagers and a large village; profiling and fixes | Doc 05 targets met · **done**: 61 to 84 FPS, three levels of tree detail. **Postponed:** the cost of the tick run alone between frames (cold cache, 0.5 to 1.2 ms; under 2 ms per frame at 10×); running the simulation on another thread is left for later |
| 7.12 | **J** Export the `.app` for macOS, with icon; local signing for personal use. Install the Godot 4.7.2 (.NET) export templates and add `data/*.jsonc` to the export inclusion filter (Godot does not export extensions it does not know) | The app opens with a double click, outside the repository, and loads the data · Postponed by user decision; **done in Phase 21** (`tools/export.sh`, doc 05, D54) |
| 7.13 | **S** Save compatibility: a test that loads a reference save of each version | Test (`CompatibilityTests`, files in `src/Sim.Tests/saves/`) · **done** (v7 and v8) |
| 7.14 | **D** Update all the documentation and write the release notes | Review · **done** ([07-notas-da-versao.md](07-notas-da-versao.md)) |

**Done when:** the criterion in doc 04 is met: start with 4 families, reach year 5 with about 40 inhabitants, and be possible to lose.

---

## Later versions

Each phase adds a system from the original that was left out of the MVP. The order may change.

### Phase 8: Food variety (completed)

**Goal:** eat from several food groups (cereals, vegetables, fruit, protein) with crops, orchards, fishing and livestock, and a varied diet that counts towards health.

**Decision (user, December 2026):** besides what each difficulty brings (Easy: everything; Medium: some; Hard: only wheat), gatherers occasionally find wild seeds and fruit-tree shoots, and hunters may bring back a stray animal. In Phase 11 trade becomes another source.

| # | Task | Verification |
|---|---|---|
| 8.3 | **S** Fishing: fishing dock on the shore, yield by the water in the circle, fish that get depleted and recover | Test: more water gives more fish; two overlapping docks deplete the fish; the fish recover · **done** |
| 8.1 | **S** More crops (beans, cabbage, corn, potatoes, squash…) with their own degree-days, frost resistance and yield; crop chosen per field (new command); seeds per difficulty and found by gatherers | Tests: each crop ripens in its own time; the squash withstands the frost that kills wheat; command with replay test · **done** |
| 8.6 | **S** Food groups and diet: each villager eats the group they ate longest ago; missing groups lower the maximum health | Test: with four groups health reaches the maximum, with only one it stays below; bots with no deaths · **done** |
| 8.2 | **S** Orchards: fruit trees that take years to bear fruit, age and are replanted; woodcutters and foresters never fell them | Tests: no fruit in the first years, fruit afterwards; the forester does not touch the orchard · **done** |
| 8.4 | **S** Livestock: pastures with cows, sheep or chickens (count per pasture), breeding up to capacity, slaughter of the surplus; meat, eggs, wool and leather | Tests: the herd grows up to the pasture limit; the herder slaughters and collects the products · **done** |
| 8.5 | **S** Manure: fields near a pasture recover fertility every year | Test: a field next to a pasture keeps its fertility; far away, it loses it · **done** |
| 8.7 | **J** Models (crops, fruit trees, dock, animals in Blender), corresponding panels and overlays, delivered with each task | `--art` captures and UI tour · **done** |

**Done when:** the reference bot reaches year 5 with no deaths on the three difficulties using at least two crops and a second source of protein; the defeat tests keep passing; saves from earlier versions open.
**Performance:** each new system has a measurement and budget in `Sim.Bench`; mean tick with 300 villagers below 0.3 ms.

### Phase 9: Clothing, stone and ore (completed)

**Goal:** materials and comfort from the original: quarry and mine (which get depleted), coal and steel tools, coats that protect against the cold, stone houses and boarding house, stone roads and tunnels.

| # | Task | Verification |
|---|---|---|
| 9.3 | **S** Quarry and mine: next to the mountain, deposit that gets depleted (iron or coal in the mine, player's choice), rare work accidents; when removed a permanent hole is left | Tests: production until depleted; placement only next to the mountain; the hole cannot be walked on or built on; accidents rare and counted separately |
| 9.4 | **S** Coal as fuel (houses prefer firewood) and steel tools that last twice as long; the blacksmith chooses the recipe | Tests: houses only burn coal without firewood; a steel tool lasts twice as long; recipe command with replay test |
| 9.1 | **S** Coats (leather, wool, warm): reduce the cold lost outside the house, wear out in the cold, are fetched from the store like tools; tailor | Tests: with a coat one lasts longer in the cold; the coat wears out; the tailor makes coats; the defeat tests keep passing |
| 9.2 | **S** Stone house (uses less firewood) and boarding house (several families, does not count as an empty house for new couples) | Tests: the stone house uses less firewood; the boarding house lodges several families; a couple does not form just because there is room in the boarding house |
| 9.5 | **S** Stone road (faster, 1 stone per cell, over the dirt one) and tunnel (crosses a mountain) | Tests: the stone road is faster; a tunnel connects the two sides of the mountain and before there was no path |
| 9.6 | **J** Models, corresponding panels and overlays, delivered with each task | `--art` captures and UI tour |

**Done when:** the reference bot reaches year 5 on the three difficulties with no deaths (apart from old age and accidents, these limited), building a quarry or mine, tailor and stone houses; the defeat tests keep passing; saves from earlier versions open.
**Performance:** each new system with a measurement and budget in `Sim.Bench`; mean tick with 300 villagers below 0.3 ms.

### Phase 10: Health and happiness (completed)

**Goal:** the well-being from the original: happiness that makes people work more or less, herbs and diet for health, diseases that spread by proximity, hospital, and the buildings that cheer up the village.

Work order: 10.1, 10.4, 10.2, 10.3, 10.5 (the happiness buildings before the diseases; the hospital goes with the diseases).

| # | Task | Verification |
|---|---|---|
| 10.1 | **S** Happiness (0 to 100) per villager, recalculated per house over the course of the day: hunger, cold, grief (longer without a cemetery), marriage and birth, coat, food variety, quarry or mine near the house. Affects idle time and productivity (half a star costs less than 10%). Small villages start content | Tests: each factor raises or lowers happiness; an unhappy villager produces less and idles more; cold and hunger still take precedence; the bot stays within the population ranges |
| 10.4 | **S** Well (rest place and happiness nearby), chapel (priest, up to 200 people), tavern (brewer; 10 ale from 100 wheat, 60 berries or 30 fruit; drinking cheers people up), cemetery (1 job and 1 stone per cell, 7 to 20 per side; graves decay in 4 to 6 years) | Tests: each building cheers up whoever lives nearby or uses it; the dead occupy graves, which decay; without room in the cemetery grief lasts longer; the ale is stored and drunk |
| 10.2 | **S** Herbalist (2 workers, diameter 62, herbs under adult trees); herbs count as a missing diet group and heal half a heart | Tests: production depends on the adult trees; a villager with low health goes to fetch herbs and improves |
| 10.3 | **S** Diseases (the 12 from the original as data): spontaneous outbreaks more likely with low health, contagion by proximity at intervals, a sick villager stops working and goes home or to the hospital; hospital (doctor, 30 patients) quarantines, cures more and uses herbs | Tests: contagion depends on distance and health; the hospital reduces deaths from disease; quarantine cuts contagion; death from disease with its own cause |
| 10.5 | **J** Indicators: happiness and health in the villager panel and in the statistics, happiness overlay, outbreak warnings; models and panels delivered with each task | `--art` captures and UI tour |

**Done when:** the reference bot reaches year 5 on the three difficulties with no deaths (apart from old age, accidents and diseases, these limited), building a herbalist, chapel or tavern, and cemetery; average happiness never falls below 55 (declared in the test); in a test the hospital reduces deaths from disease; the defeat tests keep passing; saves from earlier versions open.
**Performance:** happiness of 300 villagers in a day and an outbreak among 300 villagers measured in `Sim.Bench`; mean tick with 300 villagers below 0.3 ms.

### Phase 11: Languages, trade and markets (completed)

**Goal:** the game in European Portuguese and in English (user request, December 2026); then the market and trade from the original: boat merchants with types, prices and orders, and the seeds and livestock that can only be bought.

| # | Task | Verification |
|---|---|---|
| 11.0 | **J** Languages pt-PT and EN: interface texts in one file per language (`src/Game/locale`), names of the data in both languages in the data files, numbers and dates in the style of each language, language in Options (by default the system's). The simulation and the saves never store translated text | Tests: both languages have the same keys and the same placeholders, with no empty values; all resources, buildings, diseases, professions, activities, causes of death and months have text in both; no text written outside the language files; UI tour in both languages |
| 11.1 | **S** Market (radius of 90 diameter, capacity 10,000, up to 25 vendors with carts of 500): the vendors bring everything from the stores; houses in the radius stock up there first. From the market things are only taken for consumption (never back to the stores) | Tests: the vendor fills the market with several food groups; a house in the radius stocks up at the market and eats more varied food; goods do not go back and forth |
| 11.2 | **S** Trading post on the bank of a large river (water connected to the map edge, with a minimum width); stock targets per good (command), workers bring goods there; boat merchants (about one visit per year per post, they stay one season), five types with what they sell and buy; exchange by value (values from the original in the data), exchange and dismiss command; villagers never stock up at the post; merchants may bring diseases | Tests: placement only next to a large river; the post fills up to the target and does not serve as a store; a merchant arrives, stays and leaves; the exchange only goes through with balanced value; commands with replay test |
| 11.3 | **S** Buy seeds (2500) and livestock (400, 600 and 800; the animals go to a pasture with room) and orders (+25%, brought on that merchant's next visit) | Tests: buying seeds teaches the crop; the bought livestock appears in a pasture; an order arrives on the next visit and costs 25% more |
| 11.4 | **J** Interface for the post (store, exchange, orders), for the market, and arrival warnings; models (market, post, boat) delivered with each task | `--art` captures and UI tour in both languages |

**Done when:** the whole game works in both languages; the reference bot reaches year 5 on the three difficulties with no deaths (apart from old age, accidents and diseases, limited) and builds a market; where there is a large river within reach, it builds a trading post where it buys seeds or livestock (with the original's prices, on Hard this only happens around year 7: dedicated 10-year test); the defeat tests keep passing; saves from earlier versions open.
**Performance:** vendors and merchants measured in `Sim.Bench`; mean tick with 300 villagers below 0.3 ms.

### Phase 12: Education, nomads and town hall (completed)

**Goal:** the school, the town hall and the nomads from the original, with the improvement chosen by the user: education speeds up learning by practice, instead of being a switch.

Work order: 12.1, 12.2, 12.3, 12.4.

| # | Task | Verification |
|---|---|---|
| 12.1 | **S** School (teacher, 20 students): young people aged 10 to 15 with a place go to school instead of working and accumulate schooling day by day; schooling permanently increases the pace at which one learns by practice (up to +50%) and gives a little starting skill. Without a teacher, the students go to work and keep what they learned | Tests: a student spends the day at school and does not work; more schooling, faster learning, in proportion; without a teacher there are no classes; places reach 20 per school |
| 12.2 | **S** Town hall (no workers): the monthly history now records adults, students and children, and the stock of each good; the town hall unlocks the reports and the nomads | Tests: the new series are saved and loaded; the monthly inventory matches what is in the village |
| 12.3 | **S** Nomads (only with a town hall): from time to time a group of 10 to 30% of the population arrives and waits at the town hall's door; accept or refuse by command; they arrive content, without schooling, with few skills, without tools and often sick; after a refusal the next group is smaller | Tests: without a town hall there are no nomads; a group arrives, waits and leaves if nobody answers; accepting adds them to the village with the right profile; commands with replay test |
| 12.4 | **J** Town hall window: charts for 1, 2, 5, 10, 25, 50 and 100 years, inventory, families and houses, nomads tab; school panel; models (school, town hall, waiting nomads) | `--art` captures and UI tour in both languages |

**Done when:** the reference bot reaches year 5 on the three difficulties with no deaths (apart from old age, accidents and diseases, limited) and builds a school; it builds the town hall and accepts at least one group of nomads, with no deaths from cold or hunger (the town hall arrives around years 4 to 6, hence a dedicated 8-year test, on Hard and Medium); the 5-year population range counts only the village's own growth, without the accepted nomads; the defeat tests keep passing; saves from earlier versions open.
**Performance:** school and nomads measured in `Sim.Bench`; mean tick with 300 villagers below 0.3 ms.

### Phase 13: Disasters (completed)

**Goal:** the disasters from the original (fire, tornado, pests on crops and orchards, livestock disease), which can be turned off when starting the game.

Work order: 13.1, 13.2, 13.3, 13.4.

| # | Task | Verification |
|---|---|---|
| 13.1 | **S** Disasters option in the new game (saved; old games open without disasters). Fire: starts at random in houses, stores, market, tailor and blacksmith; burns until the building is destroyed (wood faster than stone); jumps to buildings up to 5 cells away and to the forest, and from tree to tree, with a limit. Fighting: healthy adults in a radius run to it (up to 50 per fire), draw water from wells or from the shore near the fire and pour it; the water slows the fire, reduces its spread and eventually puts it out | Tests: without disasters there are no fires; a fire without water destroys the building and whoever lived there is left homeless; with a well nearby the villagers put it out; the fire jumps to a near neighbour and not to a distant one; the forest burns and the fire ends; saving in the middle of a fire and replaying gives the same game |
| 13.2 | **S** Tornado: rare; crosses the map along a path and destroys trees, buildings, villagers and animals in its way | Tests: a forced tornado destroys what is in its path and nothing outside it; it ends on leaving the map; saving in the middle and replaying gives the same game |
| 13.3 | **S** Pests: an infested field or orchard loses that year's harvest; it spreads to neighbouring fields with the same crop; repeating the crop in the same field increases the risk. Livestock disease: a sick pasture loses animals for a few days and spreads to neighbouring pastures with the same animal | Tests: the pest destroys the harvest and spreads to the identical neighbour, not to the different one; repeating the crop increases the risk; the sick pasture loses animals and the disease ends |
| 13.4 | **J** Fire, smoke, ruins and fighting on screen; tornado; sick fields and pastures; warnings; option in the new game | `--art` captures, `tools/bench-render.sh` with fire and tornado, UI tour in both languages |

**Done when:** the reference bot reaches year 5 on the three difficulties with disasters turned on, with no deaths from cold or hunger, within the population range; deaths by disaster are counted separately, with a limit, like accidents; the bot rebuilds what burns and builds wells near houses after the first fire; what the village builds up to year 5 is checked with disasters turned off, and there everything stays as before; saves from earlier versions open.
**Performance:** in `Sim.Bench`, a fire in a building with 50 fighting it, the worst tick of a forest fire and a tornado; mean tick with 300 villagers below 0.3 ms and no cost without active disasters.

### Phase 14: World and polish (completed)

**Goal:** more varied maps (three sizes, lakes and tributaries), the second art and sound pass over what turned out weak, and the achievements from the original as optional goals. The achievements were outside the MVP (doc 04); this plan replaces that decision.

Work order: 14.1, 14.2, 14.3, 14.4.

| # | Task | Verification |
|---|---|---|
| 14.1 | **S** Map sizes in the new game: small 256, medium 384 and large 512 cells (the list and the names are in the data; the large one is the current map). Lakes: a few per map, according to the area, far from the main river and from the edges. Tributaries: narrow rivers that start at an edge and join the main river. The trading post only accepts wide water connected to the edge; it does not accept tributaries or lakes. The starting point is in a large land area, never in a pocket closed off by rivers | Tests: each size generates a playable map with lakes and tributaries; the same seed gives the same map; the post accepts the main river and refuses lakes and tributaries; the starting point has enough land around it; old saves open with the terrain they had |
| 14.2 | **J** Second art and sound pass: tornado funnel, flames on buildings, sick pastures, sounds of fire, of the tornado and of the alarm bell, lakes and tributaries on screen | `--art` captures and `tools/bench-render.sh` reviewed; UI tour in both languages |
| 14.3 | **S+J** Achievements from the original (only those that make sense here) as optional goals, with no effect on the game. The counters that last for years are game state (saved, evaluated once a month); achievements already earned stay in the player's profile, outside the saves. Achievements window and a notice when one is earned | Tests: each achievement is earned in the right scenario and not before; the counters are saved, loaded and replayed; UI tour in both languages |
| 14.4 | **S+J** Perishable food (user's choice among the ideas held in reserve; left for later are the day and night cycle with routines, family bonds, construction priorities and predictive alerts). Option in the new game, saved; old games open without it. Food spoils once a month, at a rate per food (meat, fish and berries faster; cereals and dried fruit slowly); in the barn it lasts twice as long; in cold months it spoils at half the rate. Line in the panel of buildings with food and in the history | Tests: without the option nothing spoils; with it, each food loses at its own rate, less in the barn and in the cold; saving and loading gives the same game; the bot reaches year 5 with the option on, with no deaths from hunger |

**Done when:** the reference bot reaches year 5 on the three difficulties on the new maps (the main runs on the small map, plus one on the medium and one on the large), with no deaths from cold or hunger, within the population range, also with perishable food turned on; the defeat tests keep passing; saves from earlier versions open.
**Performance:** generating the large map measured in `Sim.Bench`; mean tick with 300 villagers below 0.3 ms; the achievements with no cost per tick.

### Phase 15: Bot robustness and diseases (completed)

**Goal:** that the reference bot (the safety net of the balance tests) holds up outside the test seeds, and that outbreaks stop killing 5 to 10 people every 5 years. User request after Phase 14.

Work order: 15.1, 15.2, 15.3.

| # | Task | Verification |
|---|---|---|
| 15.1 | **S** Robust bot: sweep of 120 villages (3 difficulties, seeds 1 to 40) over 8 years, causes of the collapses and fixes in the bot and in the game | `BotSweepTests` sweep (variables `B2_BOT_SWEEP`, `B2_BOT_CONTRACT`): fewer collapses from cold and hunger, 5-year contract no worse than before; `tools/test.sh` and UI tours |
| 15.2 | **S** Diseases: measure contagion per outbreak and tune so that an outbreak does not take the whole village | Sweep with deaths from disease per run before and after; disease tests; the hospital and the herbs keep reducing deaths |
| 15.3 | **S** Trees closer to the original: they become adult in about 3 years (were 4.5; in the original about 2). User request | Growth measurement (`B2_TREE_GROWTH=1`), bot sweep and `tools/test.sh` |

**Done when:** in the 8-year sweep the collapses from cold and hunger clearly drop and the 5-year contract does not worsen on any criterion; deaths from disease drop to the original's order of magnitude; the tests and the UI tours pass; saves from earlier versions open.

### Phase 16: Difficulty levels

**Goal:** that the three levels feel different. User request: Easy, relatively easy to keep going without collapsing; Medium, harder, demanding good decisions and management; Hard, harder still. Until now the difficulty only changed the starting conditions, and the reference bot almost never collapsed on any of them.

| # | Task | Verification |
|---|---|---|
| 16.1 | **S** Two reference players (expert and average, `BotSkill`), food consumption rules and outbreak frequency per level, the bot's skill at predicting food shortages, balance bands per level | `DifficultyBalanceTests` (30 seeds per level and player, 8 years): each level harder than the previous and the expert better than the average one on all of them; collapse bands per level. Sweep of 80 seeds (`B2_BOT_SKILL`, `B2_BOT_FIRST`); `tools/test.sh`; UI tours |
| 16.2 | **J** Description of the levels on the new game screen: text for each level (in the data, in both languages), the start it gives (people, provisions, buildings, seeds, animals) and the rules it changes, read from the data; panel beside the form | `menu-novo-jogo` capture in both languages; test that all levels have a description in both languages |


**Done when:** the difficulty test passes with margin (the bands also hold on other seeds and other map sizes, with the order kept with disasters turned on); the bot tests that depended on fixed seeds pass on newly chosen seeds; saved games open.

### Phase 17: Fairer disasters, help and interface (completed)

**Goal:** user request after Phase 16: no intense disasters in the first years; what a disaster destroys should be repaired; then, the help (F1) up to date and a more modern interface and typeface, in the style of the game.

| # | Task | Verification |
|---|---|---|
| 17.1 | **S** Grace years: no fire, tornado or pest starts on its own in the first 3 years | Tests: nothing starts in the grace years and it starts afterwards; measurement with bot and disasters turned on |
| 17.2 | **S** Repair: the buildings that a fire or tornado destroys leave a ruin, and the village sets up a building site on the same spot when the materials are available (houses first). Save v32 | Tests: rebuilds on the same spot, waits for the materials, gives up after 120 days, saves and loads identically; reference save v32 |
| 17.3 | **J** Help (F1) updated | UI tour in both languages |
| 17.4 | **J** Interface and typeface: modern typeface and revised sizes, more current panels | Captures of the UI tour before and after, in both languages |

### Phase 18: Fixes from the test campaign

18.1 to 18.5 completed.

**Goal:** fix what the v1.0.0 test campaign found (doc 09), in the order proposed there and accepted by the user: first the bugs; then the soil (help and warning), the bot and the difficulty contract; only then the balance.

| # | Task | Verification |
|---|---|---|
| 18.1 | **S** Villagers standing idle replanning until they die (F-001): a need only interrupts the plan when the next decision can do something else for it | `NeedsReplanTests` (one scenario per variant); measurement of idle villagers in 720 villages of 12 years before and after; `tools/test.sh`; UI tours |
| 18.2 | **J** Small bugs: corrupted saves (F-004, F-009), name collisions (F-010), student as retiree (F-007), building outside the map (F-017), exchange with mismatched lists (F-018), orphaned gathering marks (F-019), load lost when going to fetch firewood (F-026) | One test per bug; `tools/test.sh`; UI tours |
| 18.3 | **J** Explain the soil in the help and warn when a field is worn out (F-002, points a and b) | `SoilWarningTests`; captures of the help and of a worn-out field; `tools/test.sh`; UI tours |
| 18.4 | **S** Bot with blacksmith and fallow; difficulty contract at 12 years (F-003) | `DifficultyBalanceTests` (30 villages per case, 12 years); sweep of 180 villages per case; `tools/test.sh`; UI tours |
| 18.5 | **J** Frequency of disasters per level; measure disasters and harsh climate to choose values | `DisasterFrequencyTests`; measurements in D46; `tools/test.sh`; UI tours |

### Phase 19: Remaining errors from the campaign

User request: deal with the errors identified in the tests (the version stays 1.0.0).

| # | Task | Verification |
|---|---|---|
| 19.1 | **J** Interface, texts and quick save (F-010, F-011, F-016, F-022, F-024) | `CampaignBugTests`; captures at 1600×900; `tools/test.sh`; UI tours |
| 19.2 | **S** Deaths next to food or firewood and stuck goods (F-013, F-014, F-020) | Scenario tests; measurements before and after; difficulty contract |

Phase 19 completed. To be decided: the "Lavrador" achievement (F-012), production limits (F-015), automatic fallow and soil wear (F-002).

### Phase 20: Pending decisions from the campaign

User request: "Lavrador" more demanding, automatic fallow, improve the art and resolve the old saves.

| # | Task | Verification |
|---|---|---|
| 20.1 | **S** Old saves detect damage (F-021) | `CampaignBugTests` with the v12 and v31 references; `CompatibilityTests` |
| 20.2 | **S** "Lavrador" (the `farmer` achievement, "Nothing Left Unsown" in the English game): grow everything at the same time (F-012) | `AchievementTests` |
| 20.3 | **S** Automatic fallow per field (F-002 c) | Scenario tests, command replay, determinism and save v33 |
| 20.4 | **J** Art: mountain relief and the light band of the shadows (F-023) | Captures from `tools/bench-render.sh` and `tools/art-shots.sh` |

Phase 20 completed. To be decided: production limits (F-015) and the fertility cost per harvest (F-002 d).

### Phase 21: Limits, application and mouse

| # | Task | Criterion |
|---|---|---|
| 21.1 | **S+J** Production limits per category (F-015), with their own window; save v34 (D53) | `ProductionLimitTests`; tour with the `limites` step · **done** |
| 7.12 | **J** Export the `.app` (postponed since Phase 7) | The app opens outside the repository and loads data, models and saves · **done** (D54) |
| 21.2 | **J** Test every action with the mouse and fix whatever fails (user request) | Tour with real clicks on the buttons · **done** (D55) |
| 21.3 | **J** Denser, more current windows and menus (user request: empty spaces and slightly large lettering) | Captures of the tour at 1280×720 and 1600×900, in both languages · **done** (D56) |
| 21.4 | **S+J** Unlocking of buildings by population and by buildings constructed, adjusted to the difficulty; card in the build menu with materials, what is in store and what is missing; save v35 (D57) | `UnlockTests`; automatic player tests; tour with the card · **done** |
| 21.5 | **J** On-screen speed control: pause and three levels (1×, 3×, 10×) (D57) | The tour clicks the buttons · **done** |
| 21.6 | **S+J** Demands that grow with the population and fewer births with discontent; "Demands" window (D58) | `DemandTests`; 60 villages before and after · **done** |
| 21.7 | **S** Tune Medium: average player with 15 to 25% collapses, expert up to 10% (D59) | 90 villages per player; `DifficultyBalanceTests` · **done** |
| 21.8 | **S+J** Skill tree: tokens from growth, two branches, 34 bonuses, save v36 (D60) | `SkillTreeTests`; tour with the tree · **done**; shuffled in every new game (v37) |
| 21.9 | **S+J** Skill pairs with an extra bonus; Medium with consumption at 125% (D61) | `SkillTreeTests`; 90 villages per player · **done** |

### Phase 22: Mouse, selection and parameters in view (user request)

| # | Task | Criterion |
|---|---|---|
| 22.1 | **J** Right click without dragging does the same as Esc (without opening the pause menu) | Tour with real clicks · **done** (D63) |
| 22.2 | **J** Select and highlight whole objects (building, tree, stone, person) instead of the cell underneath | The tour clicks on a roof and on a canopy; cost per frame measured · **done** (D63) |
| 22.3 | **J** Person panel with bars | The tour compares the bar with the state · **done** (D64) |
| 22.4 | **S+J** Village overview: averages in the corner of the screen and a window (V) | `VillageOverviewTests`; tour · **done** (D64) |

### Phase 23: Windows

Goal: play on Windows x86_64 without changing anything on macOS. The export continues to be done on the Mac.

| # | Task | Verification |
|---|---|---|
| 23.1 | Fixed line endings in the repository (`.gitattributes`) | `git ls-files --eol` with no changes to the current files · **done** |
| 23.2 | **S** Save names valid on both systems | `SaveStore` tests · **done** |
| 23.3 | **J** Text typeface on Windows (Segoe UI) | `LanguageTests`; on the Mac nothing changes · **done**, still to be seen on Windows |
| 23.4 | **S** Fingerprint of the simulation, to compare ARM64 and x64 (`Sim.Bench --fingerprint`) | Same output in two runs; compare with x64 · **done** (x64 with Rosetta) |
| 23.5 | **J** Windows x86_64 export preset and `tools/export-windows.sh` | `Emberfold.exe` with `.pck` and data folder; the macOS export keeps working · **done** |
| 23.6 | Documentation: how to build and play on Windows (doc 10, D65) | Review · **done** |

To be confirmed on a Windows machine: the list at the end of doc 10.

### Phase 24: Show what is idle (user request)

Goal: the player sees on the map what is not working and why. Basis: doc 11.

| # | Task | Verification |
|---|---|---|
| 24.1 | **S+J** A load with no destination does not immobilise (doc 11, P1): do not gather without somewhere to store, release those who are stuck, warning for full stores | Scenario tests; determinism; bot measurements before and after · **done** (D66) |
| 24.2 | **J** Status icons on buildings and people | Captures; cost per frame measured · **done** |
| 24.3 | **S+J** "Idle because…" line in the building panel (read-only query in the simulation) | Query tests; tour · **done** |
| 24.4 | **J** Warning for buildings without workers, forester in the professions window, text for who is free | Tour in both languages and `LanguageTests` · **done** |
| 24.5 | **J** Size or visibility of the icons in the options | Tour through the options · **done** |

### Phase 25: A more modern version and the small gestures (user request)

Goal: remove what looks too much like the original and add the details missing from the people's work.

| # | Task | Verification |
|---|---|---|
| 25.1 | **J** Status icons with their own shape, colours and drawings, without the original's language (colour circle, question mark, stop, fork and knife, snowflake, hammer); smooth, sharp drawing at any distance | Image of the icons before and after; captures from the tour · **done** (D67) |
| 25.2 | **J** Tools in the hands of those who work (axe, pickaxe, hammer, sickle, rod, bow, basket…) and the right gestures for each trade | Close-up captures of each gesture; cost per frame measured · **done** |
| 25.3 | **J** Other elements similar to the original or dated (gathering mark) | Captures before and after · **done** |

### Phase 26: Own visual identity (user request)

Goal: the whole game with a modern look of its own, far from the original's brown palette. Basis: doc 12.

| # | Task | Verification |
|---|---|---|
| 26.1 | **J** Light and colour: bright light, bluish shadows, AgX curve, livelier colour; snow reviewed | Photographs of the four seasons before and after · **done** (D68) |
| 26.2 | **J** Materials: clay tile, slate and golden thatch with colour per building type; honey-coloured wood, whitewashed plaster, light stone | Art photographs before and after · **done** |
| 26.3 | **J** Common building shapes: trims, eaves, windows, chimneys, plinths | Close-up photographs · **done** |
| 26.4 | **J** Terrain, trees, fields and paths in the new palette | Photographs of the seasons and of the map from afar · **done** |
| 26.5 | **J** Interface on the new ground: status icons, gathering mark, README captures | Tour in both languages; cost per frame the same · **done** |

### Phase 27: Each thing's own fire (user request)

Goal: a burning building should look like one, and the fire should stop having the same pattern, size and shape everywhere.

| # | Task | Verification |
|---|---|---|
| 27.1 | **J** The building burns: coal, embers, windows lit from inside, roof collapsing | Photographs of the same fire in three stages · **done** (D69) |
| 27.2 | **J** Flames sized to each building, spreading from one spot, through the windows, with sparks, smoke and a glow on the ground | Photographs; cost with disasters measured · **done** |
| 27.3 | **J** Varied flames (two shapes, own size and rhythm) and trees burning in the canopy | Winter and summer photographs; tour · **done** |
| 27.4 | **J** Every flame is born from an object: roof, opening or canopy, never in mid-air (user request) | Close-up and side photographs; tour in both languages · **done** |

### Phase 28: Villagers who move like people (user request)

Goal: remove the robotic look. Limbs gain joints and each movement gets weight, preparation and recovery. It is drawing only: the simulation does not change.

| # | Task | Verification |
|---|---|---|
| 28.1 | **J** Animation stage: each movement filmed and photographed in sequence, to compare before and after | `tools/anim-shots.sh` produces pose sheets and a film · **done** |
| 28.2 | **J** Knees and elbows in the models and in the drawing; tools attached to the hand | Pose sheets with no holes at the joints · **done** |
| 28.3 | **J** Walking with weight and stride tied to distance, standing still breathing, loads held firmly with the arms, smooth transitions | Film; cost with 300 villagers measured · **done** |
| 28.4 | **J** Work gestures with preparation, impact and recovery, with the whole body | Sheets and film of each gesture; the sound stays on the stroke · **done** (D70) |

### Phase 29: Medieval look (user request)

Goal: buildings and people with a Middle Ages air, through shapes and construction, without losing the light and colour of Phase 26's own (doc 12).

| # | Task | Verification |
|---|---|---|
| 29.1 | **J** Common building parts: small unglazed windows with plank shutters, plank doors with ironwork, arches on the stone ones, wood instead of white, rough stone, rustic chimneys, dense half-timbering | Art photographs before and after · **done** |
| 29.2 | **J** The buildings that most recalled another era: barn, town hall, chapel, tavern and boarding house with an overhanging upper floor, school, hospital; roofs in period materials | Close-up photographs; the fire still starts on the roofs and openings · **done** |
| 29.3 | **J** People: hood, coif and veil, longer tunic, hose and low shoes, belt pouch; colours from plant dyes and raw wool | Pose sheets and film; tools in hand · **done** (D71) |
| 29.4 | **J** Medieval roofs (the user: "the current roofs are not medieval"): handmade clay tile, stone slabs, oak shingles and old thatch instead of the orange barrel tile and the blue slate; thick thatch with rounded eaves, a notched ridge and a half-hip; moss and dirt in patches | Photographs before and after; the fire still starts on the roofs; snow; cost measured · **done** (D72) |

### Phase 30: Fixes from the game tests

Goal: fix what the game tests of 16 December found (doc 13). F-036 (marked trees far away) stays as it is, by decision of the user.

| # | Task | Verification |
|---|---|---|
| 30.1 | **J** Only destinations that can be reached on foot: building door, stores, market, building site materials, returns and gathering (F-030, F-032 to F-035) | One test per finding, which fails before; no replanning loops; budgets · **done** (D73) |
| 30.2 | **J** Saving and loading does not change the game: per-tick caches forgotten before the orders (F-038) | Determinism test that fails before; `tools/campaign.sh saves` · **done** (D73) |
| 30.3 | **J** Nobody ends up walled in when a building is finished (F-031) | Scenarios of both forms, which fail before · **done** (D73) |
| 30.4 | **J** The interface tour ends with `TOUR ok` again (F-039) | `tools/ui-tour.sh` in pt and en · **done** |
| 30.5 | **J** A workplace that cannot be reached does not get workers, and says why (F-037) | Test; text in the panel in both languages (on the map, the "nobody to work" icon); tour · **done** (D73) |

### Phase 31: Linux (issue #2)

Goal: play on Linux x86_64 without changing anything on macOS or Windows.

| # | Task | Verification |
|---|---|---|
| 31.1 | **J** Linux x86_64 export preset and `tools/export-linux.sh`; `tools/` scripts running on Linux | Executable with `.pck` and data folder; exported on Ubuntu 24.04 and Bluefin 45, played on the latter · **done** |
| 31.2 | **J** Typefaces for text and titles on Linux (Noto, DejaVu) | On the Mac and on Windows nothing changes · **done** |
| 31.3 | Documentation: how to build and play on Linux (README, doc 14, D74) | Review · **done** |

To be confirmed on other Linux machines: the list at the end of doc 14.

### Phase 32: Engine depth (user request: "the engine is very basic")

Goal: give the simulation the consequences it lacked: a village can be lost, bad living conditions make people ill and unhappy people leave, and buildings need looking after. One feature per decision (D75 to D78); the other ideas of the survey (second-level production chains, winter fodder, seasonal events, trade depth, control commands, skill-gated recipes) are not part of this phase.

| # | Task | Verification |
|---|---|---|
| 32.1 | **S** Defeat: a village that had people and has none is lost (`VillageEnd`, `VillageEnded` event, save v38); legacy score from population, years, achievements and stock value, weights in `config.jsonc` | `VillageEndTests` (ends once, score adds up, save/load/replay, old save) · **done** (D75) |
| 32.2 | **J** End screen with the cause and the legacy; best score per level and climate in the player's profile; play can continue watching | Interface tour shows the end screen in pt and en · **done** (D75) |
| 32.3 | **S** Sanitation and crowding: waterborne diseases caught more where there is no well and in full houses, computed from positions (no new state) | `SanitationTests`; balance sweeps before and after · **to do** (D76) |
| 32.4 | **S** Emigration: villagers unhappy for long enough leave, with a floor against death spirals; contented villages draw more nomads (save v39) | `EmigrationTests`; balance sweeps · **to do** (D77) |
| 32.5 | **J** Notification of who leaves and why | Interface tour · **to do** (D77) |
| 32.6 | **S** Building wear and upkeep: a condition that decays, builders repair it with materials, poor condition costs fuel and output, neglected buildings fall into ruin (save v40) | `WearTests`; budgets; balance sweeps · **to do** (D78) |
| 32.7 | **J** Condition in the building panel and a warning icon and notice | Interface tour · **to do** (D78) |


---

## Cross-cutting work (in all phases)

### Performance
- Run `tools/test.sh` before every commit. The budgets are a contract: they only go up on purpose and with a record in doc 05.
- Each new system adds its measurement to `Sim.Bench`, with a budget.
- From Phase 2, `Sim.Bench` includes a standard scenario with 300 villagers.
- Points to watch and the planned solution:

| Risk | When | Planned solution |
|---|---|---|
| Many path requests in the same tick | Phase 2 | Budget per tick, path cache, coarse graph |
| Searching for "the nearest store with X" | Phases 3 and 4 | Indices by building type and by chunk; distances through the coarse graph |
| Villagers all deciding on the same tick | Phase 4 | Stagger the decisions: each villager re-evaluates every N ticks, offset |
| Memory garbage when rebuilding chunks | Phase 1 | Reuse the instance buffers by size |
| Snow and seasons forcing everything to be rebuilt | Phase 1 | Global shader parameters; nothing is rebuilt |
| Hundreds of animated villagers | Phases 2 and 7 | `MultiMesh` with animation in the vertex shader |
| Save growing | Phase 6 | Measure in `Sim.Bench`; compress by blocks if it exceeds 100 ms |

### Quality
- Scenario tests ("bots") for each mechanic: they are the safety net of the balance.
- One determinism test for each new type of state.
- Increment `SaveGame.Version` whenever the format changes, with a migration test.
- Small commits, one per plan task, with the task identifier in the message.

### Data
- Every new balance value goes in `src/Game/data/` and not in the code.
- Values coming from the original cite the section of doc 01. Our own values are marked as estimates.

---

## Open questions

| # | Question | To decide by |
|---|---|---|
| Q1 | **The river splits the map in two and bridges are outside the MVP.** Options: bring the wooden bridge into Phase 3; guarantee a ford (a place to cross on foot) in the generator; or accept half a map in the MVP | Phase 3 |
| Q2 | ~~Length of the year~~ **Closed:** 30 minutes at 1× (3 to 10×) | Phase 7 (task 7.10) |
| Q3 | ~~Starting values of Easy and Medium~~ **Closed:** the current ones, validated by the balance tests of task 7.9 | Phase 7 (task 7.9) |
| Q4 | ~~How to generate the art~~ **Closed:** models in code; people and deer in Blender by script (doc 05, D20) | Phase 7 (task 7.6) |
| Q5 | Is the list of MVP buildings closed? | Phase 3 |
