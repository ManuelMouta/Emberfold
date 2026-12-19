# 08: Test notebook

Test campaign for version 1.0.0 (commit `c883963`). The goal is to discover, measure and document; nothing is fixed. The results and findings are in [09-resultados-testes.md](09-resultados-testes.md).

## 0. How to run

The support code is in `src/Sim.Tests/Campaign/` and only runs when asked: `tools/test.sh` keeps the same tests (the entry point is `BotSweep`).

```bash
tools/campaign.sh matrix        # or invariants, saves, limits, systems, perf, trace, stuck
tools/campaign-matrix.sh        # the full difficulty matrix (B2_PARTS=rest for the secondary ones only)
tools/campaign-report.py out/campaign/core.csv --by difficulty,skill,climate
```

The results go to `out/campaign/` (outside git). Common variables (comma-separated lists):

| Variable | Meaning | Default |
|---|---|---|
| `B2_DIFF` | difficulties | `easy,medium,hard` |
| `B2_SKILL` | bot skill | `Expert,Average` |
| `B2_CLIMATE` | climate | `fair` |
| `B2_STYLE` | terrain (`Valleys`, `Mountains`) | `Valleys` |
| `B2_SIZE` | side of the map | `256` |
| `B2_DIS` / `B2_PER` | disasters / perishable food (0 or 1) | `0` / `1` |
| `B2_SEEDS` | seeds (`101-140`) | `101-140` |
| `B2_YEARS` | years | `10` |
| `B2_STRATEGY` | strategy (section B) | `ref` |
| `B2_NAME` | name of the output file | |
| `B2_THREADS` | threads | cores − 1 |
| `B2_APPETITE`, `B2_OUTBREAK` | override the rule of a single level for that run only (`hard:150`) | |
| `B2_SOIL` | overrides the fertility spent per harvest (experiment) | 6 |

Definitions used throughout:

- **Collapse at the end**: final population below half the peak (the definition in `DifficultyBalanceTests`).
- **Already collapsed by year N**: in some month before the end of year N the population was below half of the peak up to then. It catches villages that fall and recover.
- **Reference player (`ref`)**: the `ReferenceBot` as it is (Expert or Average).
- **Competent player (`competent`)**: the bot, plus what the help and the field panel ask of a player: a blacksmith, fallow for worn fields (below 35% fertility) and one active field for every 7 people.
- **Main cell**: difficulty × skill × climate × terrain × disasters, map 256, perishable food on, 40 seeds (101 to 140), 10 years. Map size and non-perishable food vary one factor at a time, with 20 seeds (101 to 120) and valleys only. The whole matrix with every crossing at 40 seeds would take several hours because of the large maps.

## A. Difficulty

| Id | Goal | Setup and command | Expected result | Pass / fail |
|---|---|---|---|---|
| DIF-01 | Main matrix with the reference bot | `tools/campaign-matrix.sh` (file `core.csv`, 2880 villages) | Easy easy to keep going; Medium asks for good decisions; Hard harder | At 8 years: Easy ≤5% (Expert) and ≤15% (Average) of collapses; Medium and Hard in increasing order |
| DIF-02 | The same matrix with the competent player | same (`competent.csv`, 2880 villages) | Collapses less than the reference at every level | Same limits as DIF-01 |
| DIF-03 | Effect of map size | same (`sizes.csv`: 384 and 512, valleys) | Size does not change the difficulty | Difference ≤10 collapse points against 256 |
| DIF-04 | Effect of perishable food | same (`noperish.csv`) | Without perishable food it is a little easier | Difference in the right direction |
| DIF-05 | Holding out beyond the test window (8 years) | `B2_YEARS=12 B2_SEEDS=101-140 B2_NAME=soil-ref tools/campaign.sh matrix` | No sharp drop after year 8 | Collapses at 12 years close to those at 8 |
| DIF-06 | Cause of late collapses (soil, tools, fields) | As DIF-05 with `B2_STRATEGY=fallow` / `smith` / `farms` / `competent`, and with `B2_SOIL=0` | Identify the dominant factor | Informative |
| DIF-07 | Sensitivity to food consumption and to outbreaks | `B2_STRATEGY=competent B2_CLIMATE=mild,fair,harsh B2_DIS=0,1 B2_APPETITE=medium:130,hard:155 tools/campaign.sh matrix` (and other values) | Each rise in consumption increases collapses | Informative (basis for recommendations) |
| DIF-08 | Existing contract | `tools/test.sh` | `DifficultyBalanceTests` passes | Passes |

Measures for each village (one CSV row): final, peak and average population; month of the first collapse; deaths by cause; year of the first death and of the first winter without deaths; at the start of each winter, population, food and firewood per person, happiness, health, average fertility of the fields and tools; deaths from cold or hunger with firewood or food in storage.

## B. Weak players and extreme strategies

Command: `B2_SKILL=Expert B2_SEEDS=101-130 B2_STRATEGY=<list> B2_NAME=strategies tools/campaign.sh matrix` (fair, valleys, 256, 10 years). Those that depend on nomads or fires run with `B2_DIS=1`. Each strategy is the reference bot with a habit on top, through commands only. The bot's opening waits for the first houses and the first barn, so no habit removes them before that phase has passed.

Since task 18.4, `smith`, `fallow` and `competent` are the same as `ref`: the bots already have those habits.

| Id | Strategy | What it does | Expected result |
|---|---|---|---|
| EST-01 | `nothing` | Does nothing | Everyone dies |
| EST-02 | `openonly` | Only plays the 1st year | Stagnates or dies |
| EST-03 | `fieldsonly` | Only fields (no gathering, hunting, fishing, orchard, livestock) | Fragile |
| EST-04 | `nofields` | No fields | Worse than the reference |
| EST-05 | `nofirewood` | Wood cutter with nobody in it | Collapse in the 1st or 2nd winter |
| EST-06 | `nonewhouses` | No new houses after the 1st year | Ages and shrinks |
| EST-07 | `nohouses` | Never builds houses (own script: stockpile, wood cutter, gathering, barn, field) | Collapse in the 1st winter |
| EST-08 | `nohealth` | No hospital or herbalist | More deaths from disease |
| EST-09 | `nobarn` | Demolishes the barns after the opening | Worse than the reference |
| EST-10 | `morefields`, `farms` | More fields (1 per 5 or 6 people) | Better, without dominating |
| EST-11 | `moregatherers` | One gatherer's hut per 15 people | Must not be a dominant strategy |
| EST-12 | `housesrush` | Three houses always empty | Boom and risk of hunger |
| EST-13 | `fallow`, `smith`, `competent` | Habits of a good player | Better than the reference |
| EST-14 | `nomadsall`, `nomadsnone`, `nowells` | Accepts all / refuses all / no wells (with disasters) | Accepting all is risky; no wells is worse |

It passes if bad decisions lead to collapse and no simple strategy is much better than playing well.

## C. Bugs and invariants

| Id | Goal | Setup and command | Checks | Pass / fail |
|---|---|---|---|---|
| BUG-01 | Invariants over 20 years | `B2_YEARS=20 B2_SEEDS=201-216 B2_NAME=inv20 tools/campaign.sh invariants` (144 villages, disasters on, climates, terrains and sizes 256/384 alternating) | Every month: stocks and reserves ≥0; stored weight = sum; construction reserves = carriers; population = residents + homeless; house occupancy; spouses mutual; needs in range; tasks with no owner or no target; overlapping footprints; consistent statistics; lost events. Every day: villager with the same action stopped for ≥10 days | No violation |
| BUG-02 | Invariants over 30 years | `B2_YEARS=30 B2_SEEDS=221-226 B2_STRATEGY=competent,fallow,nomadsall B2_NAME=inv30 tools/campaign.sh invariants` | Same | Same |
| BUG-03 | Immobile villagers | Columns `standstills` and `standstillDeaths` of the CSV: villager in `MoveTo` making no progress for a whole day | Count episodes and deaths | Zero |
| BUG-04 | Isolate a case | `B2_SEEDS=203 B2_CLIMATE=harsh B2_DIS=1 B2_YEARS=14 B2_WATCH=22 B2_EVERY=1 B2_WINDOW=13.0925,13.095 tools/campaign.sh trace` (or `B2_WATCH=-2` to list the immobile ones) | State tick by tick | Informative |
| BUG-05 | Confirm the cause | Experimental fix on a **copy** of the repository outside it (`src/Sim` is not changed), same matrix: 3 climates × 3 levels × 2 skills × 40 seeds, 12 years | Fewer immobile villagers and deaths | Informative |
| BUG-06 | "Avoidable" deaths | Columns `coldStocked`, `coldHomeEmpty`, `hungerStocked`, `hungerHomeEmpty` and file `*-deaths.txt` | Few deaths with goods in storage | Informative |
| BUG-07 | Stuck villagers, tick by tick (task 18.1) | `tools/campaign.sh stuck` (54 villages of 12 years; `B2_SKILL`, `B2_DIS`, `B2_SEEDS`) | No plan redone 20 ticks in a row; nobody stopped for a day in the middle of a walk | No `replan loop` or `walking without moving` |

## D. Determinism and saves

| Id | Goal | Setup and command | Pass / fail |
|---|---|---|---|
| DET-01 | Saving at difficult moments | `B2_SEEDS=301-312 B2_NAME=saves tools/campaign.sh saves` (72 villages: `competent` and `nomadsall`, disasters on, 12 years). Saves the 1st time each moment occurs: fire, tornado, blight, sick livestock, nomads at the door, merchant moored, pending ruins, pregnancy, illness, construction, commands not yet applied, turn of the year, middle of the year | Same hash on loading and a year later with the same commands |
| DET-02 | Replay | Same command: `Simulation.Replay` of the whole log | Same hash |
| DET-03 | Saving the loaded game | Same command: save the loaded save | File identical byte for byte |
| DET-04 | Reference saves v7 to v32 | Same command: load, play 3 years, save and load again | All open and match |

## E. Systems

Base command: `B2_YEARS=25 tools/campaign.sh systems` (3 levels × 30 seeds 401–430, competent player, disasters on).

| Id | System | Measures | Pass / fail |
|---|---|---|---|
| SIS-01 | Grace years and frequency | Disasters before year 3; fires, tornadoes and blights per 100 village-years; tornado deaths | Zero in the grace period; frequencies close to what `config.jsonc` announces |
| SIS-02 | Ruins | Rebuilt, abandoned, pending, days until construction (`B2_YEARS=15 B2_DIFF=easy,hard B2_SEEDS=401-415 B2_NAME=ruins`) | Most rebuilt |
| SIS-03 | Perishable food | Units lost per year and % per month | Moderate losses |
| SIS-04 | Diseases | People affected and deaths per episode | Limited outbreaks |
| SIS-05 | Nomads | Groups, accepted, year of the 1st group | They arrive at villages with a town hall |
| SIS-06 | Trade | Merchants per 100 village-years | There are visits |
| SIS-07 | School | % of adults with complete schooling | Informative |
| SIS-08 | Achievements | Which are earned and when; analysis of the rest | None earned at the start; none impossible |
| SIS-09 | “Hearths in the Heights” (id `mountain_men`) | `B2_YEARS=30 B2_DIFF=easy B2_SEEDS=501-530 B2_CLIMATE=harsh B2_STYLE=Mountains B2_DIS=0 B2_NAME=mountainmen` | Possible to win |
| SIS-10 | Trees | `B2_TREE_GROWTH=1 dotnet test src/Sim.Tests -c Release --filter TreeGrowthSweep --logger "console;verbosity=detailed"` | Mature in about 3 years |
| SIS-11 | Happiness, seasons, climate | Yearly series from the CSV (DIF-01 and 02) | Values in range, harsh climate harder |
| SIS-12 | Fishing, orchards, livestock, wells | Only through unit tests and invariants | Informative |

## F. Performance and budgets

| Id | Goal | Command | Pass / fail |
|---|---|---|---|
| DES-01 | Budgets and variability | `dotnet run --project src/Sim.Bench -c Release -- --check` 5 times, with the machine idle | All within budget |
| DES-02 | 300 and 500 villagers, map 512, 3 years | `tools/campaign.sh perf` | Average tick ≤300 µs, worst ≤8 ms |
| DES-03 | 30 years: memory, size and save times | same | Save ≤2 MB, copy ≤4 ms |
| DES-04 | Rendering | `tools/bench-render.sh` | No engine errors, stable fps |

## G. Interface and text

| Id | Goal | How | Pass / fail |
|---|---|---|---|
| UI-01 | Tour in both languages | `tools/ui-tour.sh --lang=pt` and `--lang=en`; review the 54 captures of each | `TOUR ok`; no text cut off, overlapping or in the wrong language |
| UI-02 | Other window sizes | `--window` (only valid with `--bench`) and Godot's `--resolution` | The window is the requested size and nothing falls outside |
| UI-03 | Texts | Reading `locale/*.jsonc` and the names in `data/` | No errors or inconsistencies |
| UI-04 | Missing system fonts | Reading `GameTheme.cs` (they cannot be removed) | There is a fallback |
| UI-05 | The help teaches the essentials | Reading the `help.*` keys | Soil, tools and food per person explained |

## H. Invalid inputs and limits

Command: `tools/campaign.sh limits`.

| Id | Goal | Cases | Pass / fail |
|---|---|---|---|
| LIM-01 | Map sizes | 0, negative, 16, 31, 32, 48, 64, 96, 128, 100×77, 640, 1024 | Clear refusal or it plays |
| LIM-02 | Commands the interface never sends | Demolishing what does not exist, areas outside the map, extreme numbers, 1000 and 20,000 in one tick, inconsistent matrices | No exception; saves and loads the same |
| LIM-03 | Save names | Empty, `..`, `/`, capitals, `autosave`, emoji, 255+ letters | Saves without overwriting another save |
| LIM-04 | Damaged files | Truncated, one byte swapped (header, body, old version), future versions (`B2_FUZZ=4000`) | Only `InvalidDataException` or `IOException` (the ones the game catches) |
| LIM-05 | Speeds | Reading `SimRunner` (0, 1, 2, 5, 10, with the index clamped) | No values outside the list |

## I. Things already known, to confirm with numbers

| Id | Question | Where it is measured |
|---|---|---|
| CON-01 | Adults freezing alone with firewood in other people's houses | BUG-03 to BUG-06 |
| CON-02 | Hunger and cold at the same time | BUG-04, BUG-06 |
| CON-03 | Late collapses in years 6 and 7 | DIF-01, DIF-05 |
| CON-04 | Hard with disasters (150% and 140% consumption) | DIF-07 |
| CON-05 | Mountains as a grey blotch | UI-01, `bench-render` captures |
| CON-06 | Water wedge where the river leaves the map | same |
| CON-07 | Sounds never heard | Not covered: there is no way to listen in this session |
