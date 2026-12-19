# 13: Findings: playtests of the current version

Date: 16 December 2026, commit `e4513b6`. User request: run tests that reproduce in several ways how a player plays and see whether there is abnormal behaviour in the villagers or in any other part of the game.

The tests were a discovery pass, with no change to `src/`. The fixes came afterwards, in Phase 30 of the plan (17 December), and each finding says in which task it was fixed; the scenarios of the fixed findings are in `ReachabilityTests`, `CacheDeterminismTests` and `WalledInTests`. The "human" player, the behaviour checks and the F-036 measurements were done separately and are not in the repository. The tests ran on a copy of the project.

## 1. What was run

| Block | Volume | Result |
|---|---|---|
| `tools/test.sh` | 474 tests and the budgets | All pass |
| The player's real save (copy), 1 year untouched | 17 → 21 people | No deaths |
| `campaign.sh stuck` | 90 villages of 12 years, tick by tick | No replanning cycle, nobody stuck for a day in the middle of a walk |
| `campaign.sh invariants` | 126 villages of 18 years | Accounts of stores, houses, reservations and tasks correct |
| `campaign.sh saves` | 48 villages, 461 mid-game saves, 31 old saves | **1 save diverges** (F-038) |
| "Human" player: the bot, plus a random order every 9 days (demolish inhabited houses, cancel and pause sites, change workers, limits, skills, crops, mark and unmark) | 90 villages of 15 years; plus 24 villages and 201 mid-game saves | Caught F-031 and F-036; saves all correct |
| Normal bot with new behaviour checks | 120 villages of 15 years; plus 42 of 10 years to classify hunger | Nobody was walled in. Hunger with food in store is frequent, almost always brief, and serious mainly with distance (see F-036) |
| Directed scenarios, with a control | Small hand-made maps and 40 generated maps | F-030 to F-037 |
| `tools/ui-tour.sh`, pt and en | Both languages | Fails in the last part, the same in both (F-039) |

## 2. Summary

| Id | Problem | Severity | How it was confirmed |
|---|---|---|---|
| F-030 | A villager starves at the door of a full barn, if a cell next to the barn is an enclosed gap | High | Scenario with a control |
| F-031 | A villager gets walled in when a building is finished, and dies in there | High | Scenario with a control and a generated village |
| F-032 | A villager starves with a full barn within reach, if there are 4 barns nearer on the other side of the river | High | Scenario with 0, 3 and 4 barns |
| F-033 | A few logs on the other side of the river stop the delivery of materials to a site | High | Scenario with a control |
| F-034 | Demolishing sends the materials to a pile on the other side of the river | Medium | Scenario and generated maps |
| F-035 | If the only free space is on the other side of the river, the trees are cut and the logs vanish | Medium | Scenario with a control |
| F-036 | Marking trees far away: they spend their time walking, do not cut, and even starve | Medium | Scenario with 6 distances |
| F-037 | A field on the other side of the river traps the farmer and there is no warning | Medium | Scenario with two controls |
| F-038 | Saving and loading can put school pupils to work, and the game stops being the same | Medium | Always reproduces; cause proven |
| F-039 | The interface tour no longer ends with `TOUR ok` | Low | pt and en |
| F-040 | The game crashes with a market or trading post, if the good they look for only exists out of reach (found during the fixes) | High | Scenario, in both |

F-030 and F-032 to F-035 have the same root: **there are places where the game chooses a destination by straight-line distance and only then (or never) asks whether it can be walked to.** The task search (`FindTask`) already filters by `Reachable` before choosing; the building door, the stores and the returns do not.

## 3. Findings

### F-030 · high · The "door" of a building can be a cell that cannot be reached

**How it happens.** A barn (or a house) has a free cell around it, but closed off on all sides: a gap between houses, or between a house and the water. Someone coming from that side has that cell as the nearest.

**Measured.** Barn with 400 food, a hungry villager 8 cells away.

| | Free cells around that can be reached | Result |
|---|---|---|
| Clear terrain | 26 of 26 | Eats, alive at 60 days |
| One enclosed gap in a corner | 23 of 24 | **Starves on day 13**, with the 400 food untouched |

**Cause.** `BuildingStore.AccessCell` (`src/Sim/Buildings/BuildingStore.cs:1045`) returns the nearest unblocked cell to the villager, without checking `Reachable`. The path fails, the plan is dropped and the next decision picks the same cell.

**Proposed fix.** `AccessCell` should only consider cells in the same region as `fromCell`. It is a change in one place and serves every building.

**Fixed in task 30.1** (doc 05, D73).

### F-031 · high · Getting walled in when a building is finished

Two forms:

1. **Was inside the site's land.** A site does not block; when it is finished, whoever is on top of it is placed on the nearest free cell. If that cell is an enclosed gap, they are trapped. Scenario: villager in the corner of the land, a one-cell gap next to it → placed in the gap, **starves on day 12**. The same villager in the opposite corner exits on the right side and lives.
2. **Was outside, and the building closed the exit.** Seen in a generated village, with nothing set up: human player, Easy, harsh climate, mountains, 384, disasters, seed 530, year 14,14. A 41-year-old builder finishes the site at 211,229; on the tick it is finished he no longer has a path to the village. He stands still, with no plan, and starves with food at home.

**Frequency.** 1 in 90 villages with the human player; 0 in 120 with the bot, which leaves space between buildings. It depends on building tightly.

**Cause.** `ConstructionSystem.Complete` and `EvictVillagers` (`src/Sim/Buildings/ConstructionSystem.cs:160`): nothing checks that people are still connected to the rest of the village.

**Proposed fix.** On completing a solid building, move anyone left outside the village's region to a cell of that region next to the building. The fix for F-030 is not enough for either form: in 1 the person is on a cell that has just become solid, and in 2 they are already on the wrong side.

**Fixed in task 30.3** (doc 05, D73).

### F-032 · high · Unreachable barns hide the good barn

**How it happens.** A river with no bridge. There are 4 barns with food on the other bank, nearer in a straight line than the village's barn.

**Measured.** One hungry villager, 400 food in a barn on their bank.

| Barns on the other side | Result |
|---|---|
| 0 | 4 meals, alive at 60 days |
| 3 | 4 meals, alive at 60 days |
| 4 | **0 meals, starves on day 13** |

**Cause.** `FindStockOfCategory`, `FindStock` and `FindStorage` keep the 4 nearest stores in a straight line (`candidatesToRank: 4`) and only then compute the path. If all 4 are unreachable, the answer is "there is none". `AddBuildingCandidate`, `src/Sim/Villagers/VillagerSystem.cs:897`.

The same defect affects storing goods: with 4 empty piles on the other bank, 12 of 16 cut logs ended up in the wagon, with the village's pile half empty (without those piles, all 16 go to the pile).

**Proposed fix.** In `AddBuildingCandidate`, skip buildings with no path from `cell`.

**Fixed in task 30.1**, also in the choice of the market where people eat.

### F-033 · high · Unreachable material stalls the site

**How it happens.** A house under construction needs logs and stone. On the village's bank there are 200 stone and no logs. There are 5 logs in a pile on the other side of the river.

**Measured**, 200 days, one free worker:

| | Stone delivered to the site |
|---|---|
| No logs anywhere | 8 of 8 |
| No logs on this side, 5 on the other | **0 of 8** |

**Cause.** `MissingResourceInStock` (`src/Sim/Villagers/VillagerSystem.cs:693`) picks the first missing material that exists in *any* store. Then `FindStock` cannot reach it and `PlanDelivery` returns `false` (line 667), without trying the next material or the other sites. If this is the nearest site, the worker takes nothing to any of them.

**Proposed fix.** Only count reachable stock and, if one material fails, try the next.

**Fixed in task 30.1.**

### F-034 · medium · Demolishing sends the materials to the other bank

**How it happens.** The game lets you place a pile on the other side of the river; as it costs nothing, it finishes by itself. Later we demolish a pile of ours, near the river, with logs in it.

**Measured.** Scenario: 300 logs → all 300 went to the pile on the other side, even though there was an empty pile on our bank. On generated maps (Easy, seeds 1 to 8; both piles placed and the demolition done by player orders, the land cleared and the logs put in by hand): the 150 logs went to the other bank in 7 of 8. On the 40 maps tried there is buildable land that cannot be reached.

**Cause.** `BuildingStore.DistributeToStorage` (`src/Sim/Buildings/BuildingStore.cs:528`) chooses by straight-line distance. It is the same function as the returns from cancelled sites.

**Proposed fix.** Only stores in the same region as the demolished building. Together with F-033, the current situation is worse than it looks: a demolition can end up stalling sites.

**Fixed in task 30.1.**

### F-035 · medium · Logs that evaporate

**How it happens.** There is no pile with space on our bank, but there is an empty pile on the other. We mark 8 trees.

**Measured**, 80 days:

| | Trees cut | Logs that exist at the end |
|---|---|---|
| No pile anywhere | 0 of 8 (correct: nowhere to store) | 0 |
| Empty pile on the other side | **8 of 8** | **0** |

**Cause.** `HasDestination` (`src/Sim/Villagers/VillagerSystem.Storage.cs:35`) asks whether *any* store has space, reachable or not. They cut, cannot store, and `SetDownLoad` deletes the load.

**Proposed fix.** Ask the question per region.

**Fixed in task 30.1.**

### F-036 · medium · Trees marked far away

**How it happens.** We mark a grove far from the village. Older tasks accept workers from further and further away; the trip comes to last longer than a meal (1800 ticks), and they turn back hungry before finishing.

**Measured.** 10 villagers with a house, barn with 6000 food, plenty of firewood, fair climate, 2 years, 240 trees marked. Only the distance changes.

| Trees marked at | Trees cut | Lowest health | Deaths |
|---|---|---|---|
| nothing marked | — | 500 | 0 |
| 40 cells | 240 | 500 | 0 |
| 80 cells | 130 | 500 | 0 |
| 120 cells | 50 | 500 | 0 |
| 160 cells | 5 | 263 | 0 |
| 220 cells | **0** | 1 | **1 from hunger**, with 4515 food in the village |

**Also in normal play.** 42 bot villages (10 years, map 256, no disasters), every time someone reached zero satiety with 500 or more food in store:

| Nearest food (straight line) | Times | Health fell below 30% | Died |
|---|---|---|---|
| Less than 40 cells away | 5697 | 5 (0.1%) | 1 |
| Between 40 and 79 cells | 570 | 25 (4.4%) | 0 |
| (aside: also already freezing) | 90 | 10 (11%) | 5 |

Reaching zero for a moment is normal. Being at risk is about 50 times more likely when the food is 40 cells or more away. The same was seen with a farmer working more than 100 cells from the barn, so the problem is not only about marked trees: it holds for any work far away.

**Cause.** `FindTask` (`src/Sim/Villagers/VillagerSystem.cs:757`): the radius grows with the task's age with no limit, and the round trip is not compared with how long the person can last without eating.

**Proposed fix.** Do not accept a task whose trip out, work and return do not fit in the maximum satiety, and show it to the player as "too far" (as unreachable ones are already shown in grey). It is partly a design decision.

**To be decided**: refuse far work or only warn. Not changed.

### F-037 · medium · Field on the other side of the river

**How it happens.** A field costs nothing, so it is finished on the other side of the river. The game assigns it a farmer.

**Measured.** The same villager, 8 trees marked next to them, 60 days in the sowing season:

| | Trees cut |
|---|---|
| Without the field | 8 of 8, by day 33 |
| With the field on the other side | **3 of 8** |
| With the field, and the player sets it to 0 workers | 8 of 8, by day 33 |

**Cause.** `PlanFarm` (`src/Sim/Villagers/VillagerSystem.Farming.cs:34`) plans to sow without checking whether the field can be reached. The villager never gets to walk: the plan falls through at once and they stand still much longer, instead of going to cut the trees. `StopOf` has no "cannot be reached" reason, so neither the icon nor the panel says anything.

**Proposed fix.** Do not assign workers to an unreachable workplace and add the reason "Cannot be reached" to the Phase 24 warnings.

**Fixed in task 30.5** (doc 05, D73).

### F-038 · medium · Saving and loading changes the game

**Reproduce** (always fails, about 1 minute):

```bash
B2_THREADS=1 B2_STRATEGY=competent B2_DIFF=easy B2_SEEDS=301 B2_YEARS=12 tools/campaign.sh saves
```

`out/campaign/saves.txt`: `turn of the year: ... differs a year after loading (saved at tick 108000)`. Replaying from the command log gives the same result; only the loaded game diverges.

**Measured.** Right after loading, the hash matches and the re-saved file is identical. At the moment of saving, the live game still has 6 pupils in cache, computed mid-tick; the loaded game recalculates and gets 0. The next order (changing the number of workers of a building) makes the loaded game put to work, as woodcutters, stonecutters, miners and farmers, children of 10 to 12 who in the live game remain pupils.

**Cause.** Two per-tick caches, `_staffed` (`VillagerSystem.Services.cs:67`) and `_pupilSchool` (`VillagerSystem.School.cs:94`), keep the value computed mid-tick. The live game keeps using it in orders applied before the next tick; the loaded one recalculates. The comment in `School.cs` says the result does not depend on when it is asked, but it does.

**Proposed fix, already tried.** Invalidate both caches at the start of `Simulation.Tick` and `Simulation.ApplyCommands`. On a copy with that change: 48 villages, 463 mid-game saves, **0 failures**. The change also slightly alters the course of games without saves, and with it 2 of the 474 tests fail, both of the bot with a fixed seed: `TheBotBuildsATownHallAndTakesInNomads` (Hard, seed 4) and `TheBotBuysSeedsAtItsTradingPost`. The seeds have to be chosen again and the case added to the determinism tests.

**Fixed in task 30.2** (doc 05, D73): the same test repeated on the 48 villages, 459 mid-game saves and none diverges.

### F-039 · low · The interface tour fails

**Reproduce**: `tools/ui-tour.sh --lang=pt` (or `en`).

```
TOUR  mouse  FAIL  the number of builders changes while paused (2 of 0)
```

**Cause.** The tour lets the village run a year and a half with no player, on a harsh climate and after the disasters it causes itself. Everyone dies. The next check presses "−" on the builders and expects to go from 2 to 1, but the panel caps the target at the population, which is 0. It is a problem with the test: the following checks run anyway, but the tour always ends in red and `TOUR ok` no longer works as a criterion for "done". The village before saving runs a number of ticks that depends on frames, so on another machine it may pass.

**Proposed fix.** Do the mouse check in a village with people (before the year and a half, or with villagers added).

**Fixed in task 30.4**: the mouse checks are done in the village reloaded from the save. `TOUR ok` in pt and en.

### F-040 · high · The game crashes with a market or a trading post

Found while fixing F-032. A vendor or a trader looking for a good that exists only in an unreachable store received -1 from the store search and used it as an index: `IndexOutOfRangeException` in `PlanVend` and in `PlanTrade`. Reproduced in both cases before the fix.

**Fixed in task 30.1.** Tests in `ReachabilityTests`.

## 4. Notes

- **When everyone dies, the game says nothing.** The village is left with 0 villagers, merchants and nomads keep arriving and the warning is "12 buildings stand empty: there are no free workers". It is not a bug, but a village-end screen or warning would make sense.
- **Unexplained alerts**, one or two cases each in hundreds of villages, with no confirmed cause: a vendor with the same action in sight for 10 daily checks in a row, and food for a year in a building with no workers. The same alert on a gatherer was watched tick by tick after the fixes: it is a long berry pick, not a blockage.
- **Not covered:** sound, Windows, graphics performance, and real mouse or trackpad. The interface tour screenshots were not reviewed one by one. The balance of the difficulty was not reassessed.

## 5. What is left

- **F-036**: stays as it is, by decision of 17 December. Villagers still accept far-away work and the game does not warn.
- A dedicated icon for "cannot be reached" (today it uses the one for "nobody to work").
