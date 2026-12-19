# 09 — Test campaign results

Version tested: 1.0.0 (commit `c883963`). Machine: Apple M4, 10 cores. Dates: the runs were made in a single session (system date: 7 December 2026). `src/Sim`, `src/Game` and the data were **not changed**. The cases are in [08-caderno-de-testes.md](08-caderno-de-testes.md).

## 1. Summary

1. **There is one serious bug**: villagers who are cold and hungry stand still re-planning every tick until they die or the situation passes, even with food at home (F-001).
2. **Almost all the reference bot's villages collapse between year 8 and year 12**, on every difficulty. The main cause is soil that is exhausted without fallow, which the help does not explain (F-002).
3. **The difficulty contract measures little**: it stops at year 8, uses a bot with no blacksmith and no fallow and, on other seeds, already fails two limits (F-003).
4. For a good player (blacksmith, fallow and fields), **Hard is clearly harder**, but Easy and Medium collapse equally in mild and normal climates. Harsh climate and disasters weigh more than the level (F-005, F-006).
5. A save file with a damaged header **stops the main menu from opening** (F-004).
6. Determinism and saves: **not a single failure**.

### Verdict per level

- **Easy, "easy to keep going"**: only for a good player, without disasters (5–10% collapse at 10 years). For the reference bot it is not: 32–44% without disasters, 38–55% across the whole matrix.
- **Medium, "demands good decisions"**: yes (reference 35–56% → competent 11–15%, without disasters), but Easy demands the same (32–44% → 5–10%). For a good player, Medium differs from Easy mainly in population (74 against 90 at the end) and in harsh climate.
- **Hard, "even harder"**: yes on every measure (competent 34–36% without disasters, against 11–15% on Medium).

## 2. What was run

| Block | Command | Runs |
|---|---|---|
| Main matrix and competent player | `tools/campaign-matrix.sh` | 2 × 2880 villages of 10 years |
| Map sizes and non-perishable food | same (`B2_PARTS=rest`) | 1440 + 720 villages |
| Soil, blacksmith, fields (12 years) | `tools/campaign.sh matrix` with `B2_STRATEGY`, `B2_SOIL` | 7 × 240 |
| Strategies | same | 1530 + 450 + 90 (`nobarn` repeated) |
| Blocking, before and after (12 years) | same, plus fixed copy | 4 × 720 |
| Sensitivity to consumption and outbreaks | same, `B2_APPETITE`, `B2_OUTBREAK` (section 5) | 8 sets of 480 to 720, plus 1000 |
| Invariants | `tools/campaign.sh invariants` | 144 villages of 20 years and 54 of 30 |
| Saves | `tools/campaign.sh saves` | 72 villages, 721 mid-game saves, 26 reference saves |
| Systems | `tools/campaign.sh systems` | 90 villages of 25 years, plus 60 |
| Limits | `tools/campaign.sh limits` | about 11,000 damaged files |
| Performance | `Sim.Bench` 5×, `campaign.sh perf` 3×, `bench-render.sh` 3× | |

In all, more than 20,000 villages in the matrix. In every one, the final population matched start + births + nomads − deaths, and no run ended in an exception (the exceptions in section H are provoked on purpose).

**Margin of error** (95%, for percentages near 30%): n = 480 → ±4 points; n = 240 → ±6; n = 120 → ±8; n = 60 → ±12; n = 30 → ±17. Differences smaller than this are noise.

## 3. Results

### A. Difficulty

**Main matrix** (reference bot, map 256, perishable on, 3 climates × 2 terrains × disasters 0/1, 10 years, n = 480 per row):

| Level / bot | Collapse at the end | Already collapsed by year 8 | Population in winter 8 | Deaths per village: hunger / cold / disease | Extinct villages |
|---|---|---|---|---|---|
| Easy Expert | 38% | 23% | 76 | 24 / 14 / 2.5 | 7% |
| Easy Average | 55% | 35% | 55 | 33 / 2 / 5 | 12% |
| Medium Expert | 39% | 29% | 55 | 17 / 13 / 3 | 14% |
| Medium Average | 65% | 41% | 43 | 36 / 1 / 6 | 20% |
| Hard Expert | 64% | 44% | 36 | 24 / 9 / 2.5 | 33% |
| Hard Average | 79% | 50% | 32 | 35 / 1 / 5 | 27% |

**Competent player** (same matrix, n = 480):

| Level / bot | Collapse at the end | By year 8 | Without disasters | With disasters |
|---|---|---|---|---|
| Easy Expert | 9% | 11% | 5% | 13% |
| Easy Average | 31% | 20% | 10% | 51% |
| Medium Expert | 16% | 15% | 11% | 20% |
| Medium Average | 39% | 30% | 15% | 63% |
| Hard Expert | 41% | 29% | 36% | 47% |
| Hard Average | 51% | 37% | 34% | 68% |

**By climate** (competent player, without disasters, collapse at the end, n = 80):

| | Mild | Normal | Harsh |
|---|---|---|---|
| Easy Expert / Average | 2% / 6% | 0% / 5% | 11% / 20% |
| Medium Expert / Average | 1% / 10% | 2% / 6% | 30% / 28% |
| Hard Expert / Average | 20% / 22% | 28% / 29% | 61% / 51% |

- **Terrain** (without disasters): valleys and mountains give equal results within the noise. The mountains are not badly calibrated.
- **Map size** (valleys only, n = 120): 384 and 512 are equal to 256 or slightly easier (the largest difference is Medium Average, 72% → 61%).
- **Perishable food**: turning it off reduces collapse by 9 to 24 points (Medium Average 72% → 48%, Hard Expert 62% → 43%). It is a big lever.
- **First winter**: in 2874 of 2880 villages there are no deaths from hunger or cold. The start is not a test.
- **When they collapse** (main matrix, year of the first fall): year 4: 48, 5: 126, 6: 259, 7: 307, 8: 302, 9: 361, 10: 401. In harsh climate the peak is in years 6 and 7 (CON-03 confirmed); in the others it keeps rising.

**12-year horizon** (normal climate, valleys, without disasters, n = 40 per cell). Percentage that had already collapsed by year 12:

| Player | Easy E / A | Medium E / A | Hard E / A |
|---|---|---|---|
| Reference | 72 / 82 | 85 / 95 | 88 / 98 |
| + blacksmith | 45 / 85 | 32 / 98 | 75 / 95 |
| + 1 field per 6 people | 10 / 52 | 28 / 80 | 65 / 90 |
| + fallow | 18 / 20 | 30 / 50 | 70 / 90 |
| Competent (all three) | 2 / 5 | 0 / 18 | 38 / 45 |
| Reference, soil wears down by half (`B2_SOIL=3`) | 52 / 35 | 55 / 78 | 82 / 85 |
| Reference, soil does not wear down (`B2_SOIL=0`) | 32 / 8 | 38 / 32 | 55 / 72 |

**Contract redone out of sample** (seeds 101–130, normal climate, 8 years, without disasters, n = 30):

| `DifficultyBalanceTests` criterion | Measured | |
|---|---|---|
| Easy Expert collapses 0–5% | 3% | passes |
| Easy Average collapses 0–15% | **27%** | **fails** |
| Easy final average > Medium + 10 (Average) | **60 against 56** | **fails** |
| Medium Expert 0–20% / Average 3–35% | 3% / 20% | passes |
| Medium Average, final average 40–70 | 56 | passes |
| Hard Expert 5–40% / Average 10–55% | 20% / 20% | passes |
| Expert > average + 5 at each level | 103/60, 81/56, 54/43 | passes |

### B. Strategies

Normal climate, valleys, without disasters, 10 years, n = 30. Collapse at the end on Easy / Medium / Hard:

| Strategy | Collapse | Remark |
|---|---|---|
| Reference | 20 / 27 / 63% | |
| Do nothing | 100 / 100 / 100% | They die in the 1st year |
| No firewood | 100 / 100 / 100% | Year 2 to 3, of cold |
| No houses | 83 / 100 / 100% | |
| Fields only | 83 / 97 / 97% | |
| No fields | 83 / 83 / 87% | |
| Open only (stop after 1 year) | 83 / 83 / 67% | They die mostly of cold, around year 9 |
| No barn (after the 1st year) | 33 / 47 / 70% | |
| No hospital or herbalist | 17 / 23 / 60% | Within the noise |
| Houses in a hurry | 13 / 17 / 43% | More deaths from cold |
| More gatherers | 7 / 13 / 37% | |
| No new houses | 0 / 3 / 0% | Never "collapses", but shrinks (pop. 46 → 37 on Easy) |
| More fields (1 per 5) | 0 / 0 / 23% | As good as the competent player |
| Competent | 0 / 0 / 23% | |

With disasters: accept all nomads 53 / 40 / 67%, refuse all 33 / 20 / 60%, no wells 30 / 53 / 60%, reference 33 / 23 / 60%, competent 10 / 23 / 40%.

Conclusions: serious bad decisions lead to collapse, as they should. There are no dead ends. **"Many fields" is the safe choice with no trade-off**: the bot's village has dozens of idle workers and a field costs no materials.

### C. Bugs and invariants

In 198 villages of 20 and 30 years there was **no**: negative stock or reservation, wrongly stored weight, construction reservations without a carrier, population different from residents + homeless, houses above capacity, inconsistent spouses, needs out of range, overlapping buildings, statistics out of range, lost events.

There was: stuck villagers (F-001), orphan tasks (F-019) and food stuck in empty workplaces (F-020).

### D. Determinism and saves

| Check | Result |
|---|---|
| Replay from the command log (12 years) | 72 of 72 equal |
| Save mid-game and continue for a year (13 difficult moments) | 721 saves, 0 failures |
| Save what was loaded | Always byte-for-byte equal |
| References v7 to v32 (load, 3 years, save, load) | 26 of 26 |
| The same villages in different processes and thread counts | 480 of 480 identical |

Moments saved: fire (66), tornado (48), blight (67), sick livestock (24), nomads (30), merchant (26), ruins (28), pregnancy, disease, construction, pending commands, turn of the year and mid-year (72 each).

### E. Systems (90 villages, 25 years, competent player, disasters)

| Measure per 100 village-years | Easy | Medium | Hard |
|---|---|---|---|
| Fires / put out / buildings burnt | 99 / 83 / 16 | 133 / 113 / 19 | 118 / 99 / 19 |
| Tornadoes / buildings destroyed / dead | 11 / 59 / 39 | 11 / 46 / 39 | 10 / 47 / 31 |
| Fields and orchards with blight | 201 | 156 | 90 |
| Merchant visits | 23 | 17 | 7 |

- **Grace years**: zero disasters in the first 3 years. One tornado every 9 years, as `config.jsonc` announces.
- **Ruins** (30 villages, 15 years): 207 recorded, 128 rebuilt, 53 abandoned (26%), 26 pending at the end. When there are materials, the construction almost always appears on the same day.
- **Diseases**: an episode affects a median of 2 to 3 people (p90 27 to 50, maximum 98) and kills fewer than 1 on average.
- **Nomads**: on Easy, 17 of 30 villages end up receiving a group (median year 5); on Hard, 3 (year 12).
- **School**: about half of the adults end up with full schooling.
- **Perishable food**: about 1% of what is stored is lost per month.
- **Trees** (400 planted): adult between 2.5 and 3.5 years, as expected.
- **Achievements**: only "Lavrador" (Farmer) and "Bombeiro" (Firefighter) were won (once). See F-012.
- Fishing, orchards, pastures and wells: no measurement of their own beyond the unit tests and the invariants.

### F. Performance

| Measure | Result | Budget |
|---|---|---|
| `Sim.Bench --check`, 5 times | 5 of 5 pass; typical variation < 10% | |
| Load data | 98–107 ms | 120 (the tightest, 89%) |
| 300 villagers: memory in the 1st year | 490 KB | 512 (96%) |
| 300 villagers, map 512: average / worst tick | 66 µs / 2.5 ms | 300 µs / 8 ms |
| 500 villagers, map 512: average / worst tick | 111–127 µs / 2.7 ms | (no budget) |
| 30 years, map 256 / 512: save | 312 KB / 1.17 MB, nearly constant | 2 MB |
| 30 years: managed memory | 28 / 37 MB, stable | |
| 30 years: copy / write / load | 1–2.5 / 7–27 / 3–9 ms | 4 ms for the copy |
| Rendering 2560×1440 | 65 to 90 FPS, the same in the 3 runs | ≥ 60 |

The artificial villagers of 300 and 500 run out of food in the 3rd year (the scenario only provides two), so only years 1 and 2 count.

### G. Interface and text

Tour in pt and en: `TOUR ok` in both, 54 captures each, matching keys (574) and no text in the wrong language. The problems are in F-007, F-011, F-016, F-022 to F-024. Two effects seen in the captures are **artefacts of the tour**, not bugs: disasters in year 1 (the tour forces them with `DevScenarios`) and several spoiled-food messages in the same month (it runs a year and a half in a single frame).

System fonts (read in the code, not measured): without San Francisco it uses Avenir Next or Helvetica Neue; without Iowan Old Style it uses New York or Georgia. There is a fallback in both cases.

### H. Invalid inputs and limits

| Case | Result |
|---|---|
| Maps < 32 or that are not multiples of 32 | Refused with a clear message |
| 32×32 | Creates, but nobody survives 2 years (the interface does not offer it) |
| 64 to 1024 | Playable |
| 29 groups of invalid commands, including 20,000 in one tick | No exception, except F-018; but F-017 accepts a building outside the map |
| Save names | Collisions (F-010); names of 255+ letters give `PathTooLongException` (unreachable: a village name has at most 32) |
| Truncated files (379) and future or old versions | Always `InvalidDataException` |
| Body with 1 byte swapped (4000) | 3984 refused, 12 equal, 4 with an uncaught exception (F-009) |
| Header (list of saves) | `FormatException` in 35 of 4000 (F-004) |
| Speeds | 0, 1, 2, 5, 10, with the index clamped (read in the code) |

## 4. Findings

Ordered by severity. When a finding has no command of its own: F-009, F-010, F-017 and F-018 are reproduced with `tools/campaign.sh limits`; F-007, F-011, F-016 and F-024 can be seen in the captures from `tools/ui-tour.sh --lang=pt` (and `--lang=en`); F-011 and F-023 also with `tools/bench-render.sh 1280x720`; F-022 with `tools/ui-tour.sh --window=1280x720`.

### F-001 · bug · high · Villagers stand still re-planning until they die

**Reproduce**

```bash
B2_DIFF=easy B2_CLIMATE=harsh B2_SEEDS=203 B2_DIS=1 B2_YEARS=14 B2_WATCH=22 B2_EVERY=1 B2_WINDOW=13.0925,13.095 tools/campaign.sh trace
```

**Evidence.** Villager 22 (forester) stays more than 1000 ticks at `161,223 → 161,222`, step `16/200`, plan `MoveTo>Eat`, with `nextDecision = tick + 1` (re-plans every tick). He dies with 78 food at home; there is no firewood in the village.

```
t471600 … 161,223->161,222 step 16/200 plan MoveTo>Eat  full 1016 warmth 4847 home food 78 fuel 0
t472600 … 161,223->161,222 step 16/200 plan MoveTo>Eat  full   16 warmth  861 home food 78 fuel 0
t473600 #22 not alive
```

Second form, in mild climate (`B2_DIFF=medium B2_CLIMATE=mild B2_SEEDS=140 B2_WATCH=-2`): a cold (not freezing) and hungry villager, with a plan to fetch food home, stands still for 6 days.

Measured in 720 villages of 12 years (reference bot):

| Climate | Stuck one-day episodes per village | Deaths from hunger or cold among those who were stuck |
|---|---|---|
| Mild | 3.3 | 330 of 11,827 (3%) |
| Normal | 5.4 | 803 of 13,892 (6%) |
| Harsh | 20.0 | 3714 of 13,021 (29%) |

The invariants show the same in other actions (`stuck-Eat`, `Fish`, `Serve`, `Craft`, `Work`), even in the woodcutter, who thus does not produce the firewood that would save him.

**Cause** (confirmed by experiment). `MustDropPlanForNeeds` (`src/Sim/Villagers/VillagerSystem.Needs.cs`) drops the plan under different conditions from those `Decide` uses to create the next one. (1) When freezing, with no fire at home: it always drops; but if there is no firewood, or a colleague is already bringing it (the reserved amount counts), or the house has no room, heating is not planned and the same plan returns. (2) When cold and hungry: it plans to fetch firewood, drops it because it is hungry, and `Decide` chooses the cold again. The comment in the method itself describes this cycle, found on seed 10 of Hard, but it only closed it in one of the branches.

**Proposed fix** (tested on a copy outside the repository; the "fixed" runs have **both** changes):

```csharp
// (1) drop because of cold only if something can be done
if (freezing && (CanWarmUpAtHome(slot) || (store.SiteSlot[slot] != home && CouldFetchFuel(slot, home))))
    return true;

// (2) before the hunger rule: someone who is cold and is already going to fetch for home carries on
if (_coldDegrees > 0 && !starving && store.Warmth[slot] < needs.ColdAt
    && HomeOf(slot) >= 0 && store.SiteSlot[slot] == HomeOf(slot))
    return false;

// new method
private bool CouldFetchFuel(int slot, int home)
{
    NeedsConfig needs = Needs;
    if (_buildings.AmountOfCategory(home, ResourceCategory.Fuel) + _buildings.ReservedOfCategory(home, ResourceCategory.Fuel) >= needs.HomeFirewoodLow)
        return false;

    int storage = FindStockOfCategory(Store.FromCell[slot], ResourceCategory.Fuel);
    return storage >= 0 && _buildings.FreeWeight(home) >= _data.Resources[_buildings.PreferredFuel(storage)].Weight;
}
```

**Measured effect.** The episodes fall from 20.0 to 2.8 (harsh) and from 5.4 to 3.5 (normal); deaths of stuck villagers in harsh climate from 3714 to 382. **Total deaths and collapses barely change**: where firewood or food is lacking, they die all the same. The exception is the competent player on harsh Easy (21% → 12%, n = 80, at the edge of the noise). There remain 3 to 4 unexplained episodes per village. Fixing it changes behaviour, so the balance has to be repeated.

**Fixed in task 18.1** (doc 05, D42). The final fix also covers the cases the proposal above did not (small children and out-of-reach food). The "3 to 4 remaining episodes" were a measurement error: the matrix counts as stuck anyone who is in the same place at two instants a day apart, and that happens to anyone making round trips. The tick-by-tick check (`tools/campaign.sh stuck`) finds none. So the "stuck" numbers in this section are slightly inflated.

### F-002 · balance · high · The soil wears out and almost everything collapses between years 8 and 12

**Reproduce**: `B2_YEARS=12 B2_SEEDS=101-140 tools/campaign.sh matrix` and `tools/campaign-report.py … --yearly`.

**Evidence.** Each harvest takes 6 fertility (starting at about 60, minimum 5) and the yield is proportional. In the reference bot the average fertility falls from 60 to 36–40 in 8 to 10 years even with new fields, and to 10 in an Average bot at 12 years. The population of Easy Expert rises to 100 in year 9 while food per person falls from 329 to 84. Without fallow, blacksmith and enough fields, 72–98% collapse by year 12; with all three, 0–45% (table in section A). Neither the help (F1) nor any warning mentions the soil; only the field panel and the fertility overlay do.

**Cause**: a mixture of game rule (soil, intended mechanic) and lack of communication. The bot's part is in F-003. Even without the soil wearing out, the reference bot collapses in 8–72%, because it plans few fields (1 per 10 people, one farmer each).

**Proposed fix**: (a) a step in the help about fallow and manure and another about how many people a field feeds; (b) a warning when a field drops below, for example, 35%; (c) consider optional automatic fallow; (d) decide whether 6 per harvest is the right value (3 helps, but is not enough on its own).

**Partly addressed in task 18.3** (doc 05, D44): points (a) and (b). Automatic fallow (c) and the cost per harvest (d) remain undecided. The effect on collapses was not measured: the bots do not read the help or the warnings.

Point (c), optional automatic fallow per field, **was done in task 20.3** (doc 05, D51). The cost per harvest (d) remains.

### F-003 · balance · high · The difficulty contract does not see the problems

**Evidence.** (a) `DifficultyBalanceTests` stops at year 8; collapse is concentrated from 8 onward. (b) The `ReferenceBot` never builds a blacksmith: tools reach **zero in year 4** and everyone works at half speed. (c) It never puts fields into fallow. (d) On seeds 101–130 two limits fail (table in section A).

**Cause**: the bands were tuned on seeds 1–30, with a player weaker than someone who follows the help.

**Proposed fix**: teach the bot to use a blacksmith and fallow (the code is in `src/Sim.Tests/Campaign/Players.cs`), measure at 12 years and with more seeds, and only then retune.

**Addressed in task 18.4** (doc 05, D45): both bots use a blacksmith and fallow and the contract measures at 12 years, with bands taken from 180 villages per case.

### F-004 · bug · high (low probability) · A damaged file stops the menu from opening

**Reproduce**: put in the saves folder a `.b2save` with bytes 16–21 set to `0xFF` and open the game.

**Evidence** (real game): `System.FormatException` in `SaveStore.List()` → `MainMenuScreen.Create` → `Main.ShowMainMenu`. The menu does not appear.

**Cause**: `List()` only catches `InvalidDataException` and `IOException`; `BinaryReader.ReadString` can throw `FormatException`. Writes are atomic, so it only happens with a corrupted disk or a foreign file.

**Proposed fix**: in `ReadSummary` and `Load`, convert `FormatException`, `OverflowException` and `IndexOutOfRangeException` into `InvalidDataException`.

**Fixed in task 18.2** (doc 05, D43).

### F-005 · balance · high · Harsh climate weighs more than difficulty

**Reproduce**: `tools/campaign-matrix.sh`; `tools/campaign-report.py out/campaign/core.csv --by difficulty,skill,climate --where disasters=0` (and the same with `competent.csv`).

**Evidence**: with the reference bot, harsh Easy collapses 66% by year 10 (Expert) against 29–32% in mild and normal; 39 people per village die of cold against fewer than 1. With the competent player: harsh Medium 30% against 1–2%; harsh Hard 61% against 20–28%.

**Hypothesis**: the firewood is not enough (without tools the woodcutter yields half) and F-001 makes it worse. The Expert bot dies more of cold than the Average because it stops the woodcutter when there is firewood to spare and welcomes nomads.

**Proposed fix**: fix F-001 first; then evaluate a "firewood for the winter" warning in harsh climate, or a firewood rule per level.

**Addressed in task 18.5** (doc 05, D46): the growing season of the harsh climate rose by 2 °C.

### F-006 · balance · high · With disasters, Easy stops being easy

**Reproduce**: `tools/campaign-matrix.sh`; `tools/campaign-report.py out/campaign/competent.csv --by difficulty,skill,disasters`.

**Evidence** (competent player, n = 240): Easy Average 10% → **51%**; Medium Average 15% → 63%; Hard Average 34% → 68%. The Expert, who builds wells, rises little (5% → 13% on Easy). Each tornado kills on average 3 to 4 people and destroys 4 to 5 buildings, the same at every level. Lowering consumption barely helps (47% → 35% with 85%).

**Cause**: disasters have the same rules at the three levels.

**Proposed fix**: frequency and strength of disasters per level (new field in `difficulties.jsonc`), for example half on Easy.

**Addressed in task 18.5** (doc 05, D46): the frequency of disasters now depends on the level (25 / 50 / 75%).

### F-007 · bug · medium · A pupil appears as "Reformado" (Retired)

**Evidence**: "Nuno Machado, 10 anos (homem) / Reformado" (`tour-aldeao-na-escola.png`). `IsWorkingAdult` excludes pupils and `GameUi.cs` (villager panel) shows "Reformado" for any adult who does not work.

**Proposed fix**: handle `IsPupil` first ("Aluno").

**Fixed in task 18.2.**

### F-008 · balance · medium · The outbreak rule hardly counts

**Reproduce**: sets `base` and `ill` of section 5; `tools/campaign-report.py <file> --by difficulty --where skill=Expert --where disasters=0`.

**Evidence** (n = 60 per level, without disasters, Expert, competent player): Hard with outbreaks 400% instead of 220%: 33% against 35% collapse; Medium 250% instead of 150%: 12% against 13%; Easy 50% instead of 100%: 7% against 7%.

**Cause**: an episode affects few people (median 2–3) and the base is one outbreak every three years.

**Proposed fix**: do not rely on `outbreakPercent` to differentiate levels; or make it act also on contagion or mortality.

### F-009 · bug · medium · Damaged saves can throw uncaught exceptions

**Evidence**: `IndexOutOfRangeException` and `OverflowException` in 4 of 4000 swapped bytes; `FormatException` in the header. `Main.LoadGame` only catches `InvalidDataException` and `IOException`.

**Proposed fix**: the one from F-004.

**Fixed in task 18.2**: with the 4000 swaps repeated, only `InvalidDataException` or the same state come out.

### F-010 · bug · medium · Saves overwrite one another

**Evidence** (`limits.txt`): 19 names give 14 files. `Aldeia`/`aldeia` collide (the disk does not distinguish case), `a/b`/`a_b`, and a village called `autosave` uses the autosave file. Quick save uses the village name: two games with the same name share it, without warning.

**Proposed fix**: reserve `autosave`, append a number when the file belongs to another game, or ask for confirmation.

**Partly fixed in task 18.2** (D43): case, swapped characters and `autosave`. The case of two games with exactly the same name remains open.

**Remainder fixed in task 19.1**: two villages with the same name on different maps now have different files.

### F-011 · bug · medium · Overlapping panels

**Evidence**: the building panel sits on top of the help and the trade dialogs; the resource bar covers the status panel (visible already at 1920 and clear at 1280×720, where "normal summer" is cut off); the professions panel runs off the bottom; the building panel reaches 900 px in width.

**Proposed fix**: hide the building panel when a dialog is open, a maximum width with line wrapping, scrolling in the professions, and reserve the width of the status panel.

**Fixed in task 19.1** (doc 05, D47).

### F-012 · balance · medium · Achievements that are trivial or out of reach

**Reproduce**: `B2_YEARS=25 tools/campaign.sh systems` (line `achievements won`) and `B2_YEARS=30 B2_DIFF=easy B2_SEEDS=501-530 B2_CLIMATE=harsh B2_STYLE=Mountains B2_DIS=0 B2_NAME=mountainmen tools/campaign.sh systems`.

**Evidence**: "Lavrador" (Farmer) is won **in year 0 in 30 of 30 villages on Easy** (the start already brings all the seeds, trees and animals). "Hearths in the Heights" (Mountain folk): 0 of 30 (the bot does not reach it; it does not prove it is impossible). Analysis, not measured: "Campo santo" (Hallowed ground) asks for 400 graves at the same time and they crumble in 4 to 6 years, which requires about 80 deaths a year.

**Proposed fix**: exclude what the village brought at the start (or do not count it on Easy); review "Campo santo" to count accumulated graves.

**"Lavrador" fixed in task 20.2** (doc 05, D50): it now asks for cultivating everything at the same time. "Campo santo" and "Hearths in the Heights" unchanged.

### F-013 · balance · medium · Starving next to food

**Reproduce**: `tools/campaign-matrix.sh`; the sampled deaths are in `out/campaign/core-deaths.txt` (columns `homeFood`, `warmth`). The example: `B2_DIFF=easy B2_SEEDS=109 B2_YEARS=12 B2_AT=4.78 tools/campaign.sh trace`.

**Evidence**: in the samples from the main matrix (up to 40 deaths per village), 3027 of 59,079 deaths from hunger (5%) had food at home; of the total 59,079, 2442 were also freezing. Example: Easy, seed 109, year 4.79, with 14,934 food in the village and 125 at home, plan `MoveTo>WarmUp` (CON-02 confirmed).

**Cause**: when freezing, warming up always takes priority over the meal, even with hunger at zero; part of it is F-001.

**Proposed fix**: eat first when the house they are going to warm up in has food and hunger is at zero.

**Fixed in task 19.2** (doc 05, D48).

### F-014 · balance · medium · Deaths from cold with firewood in storage

**Reproduce**: `tools/campaign-matrix.sh`; `storeFuel` and `homeFuel` in `core-deaths.txt` and `competent-deaths.txt`; empty houses: `B2_YEARS=20 B2_SEEDS=201-216 tools/campaign.sh invariants` (section `totals`).

**Evidence** (CON-01): 2298 of 15,391 sampled deaths from cold (15%) with 50 or more fuel outside the houses; with the competent player, 3154 of 8584 (37%). Almost all had a house without firewood. Empty houses hold on average about 10 firewood and 9 food each, which nobody uses.

**Hypothesis**: only one resident goes to fetch at a time (the reserved amount counts), the trip is long, and F-001 stops whoever is waiting.

**Proposed fix**: after F-001, measure again; allow someone who is freezing to warm up in another house with a fire; empty houses with no residents.

**Reviewed in task 19.2** (doc 05, D48): it almost disappeared with the earlier fixes; no change of its own.

### F-015 · improvement · medium · There are no production limits

**Reproduce**: `B2_STRATEGY=competent B2_SEEDS=101-140 B2_YEARS=12 B2_NAME=soil-competent tools/campaign.sh matrix`; `tools/campaign-report.py out/campaign/soil-competent.csv --yearly` (column `tools`).

**Evidence**: with a blacksmith always working, a village of 55 people piles up 150 to 240 tools; the woodcutter produces endlessly. There is no command to limit it (`CommandType`). The original has limits per resource.

**Proposed fix**: a limit per resource (new command and panel).

**Fixed in task 21.1** (doc 05, D53): a limit per category, as in the original.

### F-016 · improvement · medium · Texts

**Evidence** (review of the files and captures): missing plurals and "de" ("3 lenha a partir de 1 toros", "1 ferramentas", "1 vazias"); mixed forms of address ("Clica" and "Clique"); "toros" and "troncos"; "Recolector" (old spelling norm) next to "selecionado"; "Troca justa" when the village gives 40 and receives 3; an "Armazém" tab next to "O posto não é armazém"; a gathering hint in small text with no background.

**Proposed fix**: singular and plural forms, a single form of address, a glossary.

**Fixed in task 19.1** (doc 05, D47).

### F-017 · bug · low · Building accepted outside the map

`PlaceBuildingCommand("wooden_house", int.MaxValue, int.MaxValue, 4, 4)` creates a building: `x + width` wraps around in `CheckPlacement`. The interface does not send it. Fix: compare `x > Width - width`.

**Fixed in task 18.2.**

### F-018 · bug · low · A trade with mismatched lists breaks saves

A `TradeCommand` with resources and quantities of different sizes stays in the log and makes `SaveGame.Capture` throw `IndexOutOfRangeException` (in `TradeCommands.WritePairs`). The interface does not send it. Fix: reject it in the constructor or when applying.

**Fixed in task 18.2.**

### F-019 · bug · low · Orphan gathering marks

**Reproduce**: `B2_YEARS=20 B2_SEEDS=201-216 tools/campaign.sh invariants` (`task-without-feature`; first case: Easy, seed 202, mountains 384, year 10.5).

64 cases, in 24 of the 144 villages of 20 years, of tasks on a cell that already has nothing. Read in the code: the forester's felling (`VillagerSystem.Forestry.cs`, `Fell`) and the death of old trees (`EcologySystem`) clear the cell without removing the task; fire and tornado do remove it. Fix: remove the task in both places.

Related: there are many marks older than 2 years on unreachable cells, which will never be done.

**Fixed in task 18.2**: from 64 cases to 0 in the same 144 villages. The cause was only the death of old trees; the forester does not cut marked trees, contrary to what is said above. In the same villages, the `stuck-*` (F-001) come to 4, all firefighters on bucket trips that last exactly one day (confirmed tick by tick in one of them).

### F-020 · improvement · low · Food stuck in places with no workers

**Reproduce**: the same command as F-019 (`food-stranded-a-year`).

In 100 of 144 villages, a dock, tavern or other place stayed 12 months or more with food and nobody there. Nobody goes to fetch it. Fix: carriers empty places with no workers.

**Fixed in task 19.2** (doc 05, D48).

### F-021 · limitation · low · Old saves do not detect damage

**Reproduce**: `tools/campaign.sh limits` (lines `oldversion`).

In a v31 file, 633 of 2000 one-byte swaps load without error with a different state. `SaveGame` explains why (the hash is only checked in the current version). Possible fix: store a CRC of the body from now on.

**Fixed in task 20.1** (doc 05, D49): loading reads the body to the end and zlib checks its checksum, in all versions.

### F-022 · limitation · low · The window size cannot be chosen in the tour

`--window` only works with `--bench`; the window always opens maximized (`window/size/mode=2`), even with `--resolution`. The tour captures are always 1920×1018.

**Fixed in task 19.1** (doc 05, D47).

### F-023 · improvement · low · Flat mountains and a wedge in the river

Confirmed in the captures (CON-05, CON-06): mountains as grey patches without relief at the far zoom (better in winter) and a lighter strip with a straight edge where the river leaves the map (`bench-longe.png`).

**Fixed in task 20.4** (doc 05, D52): visual relief on the mountains; the strip was a defect of the soft shadows at a distance, not of the river.

### F-024 · improvement · low · Other interface details

Chart axes with repeated or truncated ticks; lists without a visible scroll bar; "Carregar jogo" (Load game) cuts off the date and difficulty; toasts underneath the dialogs; "Língua" (Language) in the "Gráficos" (Graphics) tab.

**Fixed in task 19.1** (doc 05, D47).

### F-025 · balance · low · Abandoned ruins and blights to watch

**Reproduce**: `B2_YEARS=25 tools/campaign.sh systems` and `B2_YEARS=15 B2_DIFF=easy,hard B2_SEEDS=401-415 B2_NAME=ruins tools/campaign.sh systems`.

At least a quarter of the ruins (53 of 207, 26%) are abandoned after 120 days; the count of those recorded misses the cases created and rebuilt in the same tick, so it is approximate. Separately, an Easy village with about 12 fields has 2 blights a year, contagion included: it was not shown to contradict `config.jsonc` (about 0.8 a year before contagion), but it is worth confirming that this is the desired rate.

### F-026 · bug · low · Load lost when fetching firewood

Found while fixing F-001 and **fixed in task 18.2**. A cold villager who is carrying something in the hands and goes to fetch firewood for home picks up the firewood over what he was carrying: the load disappears. Reproduced in a hand-made scenario (5 logs in hand become 20 of firewood). The frequency in play was not measured. Now he stores what he carries first.

## 5. Difficulty recommendations

> **Partly out of date since task 18.4.** These numbers are from game 1.0.0 with the old bot and the campaign's "competent". The current ones are in doc 05, D45: with them, changing Hard's consumption is no longer recommended. The observations on disasters (F-006) and harsh climate (F-005) remain valid.

**Order of work.** Retuning now would be tuning on top of a bug and a weak bot:

1. Fix F-001.
2. Explain and warn about the soil (F-002).
3. Give the bot a blacksmith and fallow, and widen the contract to 12 years (F-003).
4. Only then adjust values.

**Levers measured** (competent player in the current game; with the F-001 fix the values are equal within the noise; valleys, 3 climates, 10 years). Collapse at the end, Expert **without disasters** / with disasters:

| Consumption | Easy | Medium | Hard |
|---|---|---|---|
| 85% | 3 / 8 | | |
| 100% | **7 / 17** (current) | | |
| 105% | | 8 / 17 | |
| 120% | | **13 / 27** (current) | |
| 125% | | | 17 / 25 |
| 135% | | 20 / 33 | |
| 140% | | | **35 / 50** (current) |
| 150% | | | 42 / 55 |
| 155% | | | 57 / 60 |
| 165% | | | 70 / 73 |

(n = 60 per cell, ±12 points.) As the difference 140% → 150% fitted within the noise, it was repeated on Hard, without disasters, with n = 240 (±6): **140% → 37%, 150% → 44%** collapse; by year 8, 23% → 32%; final population 48 → 40; in harsh climate only, 62% → 71%. It is a real but small increase.

The sets (all `tools/campaign.sh matrix`):

```bash
# common: B2_STRATEGY=competent B2_CLIMATE=mild,fair,harsh B2_DIS=0,1 B2_SEEDS=101-120 B2_YEARS=10
# base:   (nothing else)
# low:    B2_APPETITE=easy:85,medium:105,hard:125
# high:   B2_APPETITE=medium:135,hard:165 B2_DIFF=medium,hard
# ill:    B2_OUTBREAK=easy:50,medium:250,hard:400
# 150, 155: B2_DIFF=hard B2_APPETITE=hard:150 (or hard:155)
# n = 240: B2_DIFF=hard B2_SKILL=Expert B2_DIS=0 B2_SEEDS=121-180 B2_APPETITE=hard:140 (and hard:150)
# CON-04:  B2_DIFF=hard B2_SKILL=Expert B2_DIS=1 B2_SEEDS=101-180 B2_YEARS=8 B2_APPETITE=hard:140 (and hard:150)
```

The known case (CON-04), with the reference bot, Hard, disasters, normal climate, 8 years, 80 seeds: 140% → 31%, 150% → 41%.

**Other levers**: outbreaks, no effect (F-008). Perishable food, 9 to 24 points. Harsh climate, 30 to 40 points (F-005). Disasters, up to 48 points for those who do not build wells (F-006).

**Suggestion**, for the goal "Easy hardly collapses, Medium near 10–20%, Hard near 40–50%" for a good player without disasters (the goal is the user's decision):

| Level | Consumption | Outbreaks | Disasters (new, per level) | Why |
|---|---|---|---|---|
| Easy | 100% (keep) | 100% | half the frequency | Already at 0–7%; what fails is the disasters |
| Medium | 120% (keep; 130% if more demand is wanted) | 150% | current | 13% for a good player, against 35–56% for the reference bot |
| Hard | **150%** (from 140%), optional | 220% | current | Rises from 37% to 44% (n = 240). 155% gives about 57% (n = 60, uncertain) |

If consumption is not to be touched: Hard at 140% is already clearly harder than Medium (35% against 13%).

**Badly calibrated cells**: harsh climate at every level (above all harsh Easy with the reference bot, and harsh Hard, 61%); Easy and Medium with disasters for average players. Mountains and map size are fine.

## 6. What was not covered

- **Sound**: there is no way to listen in this session (CON-07).
- **Windows and other Macs**: the game is only for this Mac.
- **Missing system fonts**: code reading only.
- **Window sizes**: only code analysis and one capture at 1280×720 through `bench-render`; the dialogs were not seen in small windows.
- **Achievements of 300 or more inhabitants or of 100 years**: the bot does not get there (maximum observed about 170).
- **Full matrix with every crossing at 40 seeds**: sizes and perishable only one factor at a time, with 20.
- **Fishing, orchards, livestock**: no yield measurement of their own.
- **Real mouse interaction** (dragging, clicking in sequence): only the automatic tour.
- **Human players**: the "competent" player is a bot with three habits; a good player will do better (for example, rotating crops and choosing sites better).
- **Remaining stuck-villager episodes** after the experimental fix: unexplained.
- **Crowds of 300 and 500** beyond the 2nd year.
