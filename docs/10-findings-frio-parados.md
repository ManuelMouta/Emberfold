# 10: Findings: people standing idle in the street who die of cold

Date: 12 December 2026. User request: on Medium, "people suddenly stood still in the street and died of cold". Nothing in `src/Sim`, `src/Game` or the data was changed; the only addition was the tool `tools/campaign.sh savewatch` (`src/Sim.Tests/Campaign/SaveWatch.cs`).

## Summary

1. **F-027 · design bug · high: someone with no house does nothing about the cold.** Without a house, the "warm up" decision never exists (`CanPlanWarmUp` returns false when `HomeOf < 0`). The villager stands still, with no plan, until health reaches zero, **even with firewood in the stores, half-empty houses and plenty of food**. This is exactly what you described.
2. **F-028 · rule · high: a family with no house can only occupy a completely empty house** (`AssignHomes`: `_residents == 0`). Houses with 4/8 or 3/8 residents do not take a second family, so the player sees houses with room and people in the street.
3. **F-029 · bug · low: 3- and 4-year-old children stuck replanning `MoveTo>WarmUp`** (progress 20/240, never changing), seen in 2 of 60 Medium villages. It does not appear on Easy or Hard. Still to be reproduced by hand and fixed.
4. The reference bot almost never hits F-027 because it builds houses in time. Only a player with **fewer houses than families** (normal in the middle of a game) sees the problem.

## Tests run

### A. Your real save (`autosave.b2save`, Medium, 27,002 ticks ≈ day 9, 17 people)

Advanced 90 days with no player (`B2_SAVE=... B2_DAYS=90 tools/campaign.sh savewatch`):

- At the start: 3 wooden houses with 4, 4 and 3 residents (capacity 8), **6 people with no house** (3 adult farmers/woodcutter/gatherer and 2 children aged 6 and 8). Firewood in the stores: 225.
- Days 1 to 19: the homeless have `front None, actions 0`, standing in the same spot, and their warmth falls from 20,585 to 0.
- **Days 32 and 33: all 6 die** of cold, all with full stomachs (`full` 2000–2900) and the firewood unspent.
- The 11 with a house survive without problems.

### B. Matrix of player strategies, **all difficulties**

Easy, Medium and Hard × Expert and Average bot × mild, fair and harsh climate × 12 seeds × disasters on and off = 72 villages per row, 8 years. Strategies: `ref`, `competent`, `nonewhouses`, `nohouses`, `nofirewood`, `openonly`, `nobarn`, `housesrush`. Data in `out/campaign/medio-estrategias.csv` and `facil-dificil-estrategias.csv` (plus the `-deaths.txt` files).

Cold deaths per village (Expert), collapse at the end in brackets:

| Strategy | Easy | Medium | Hard |
|---|---|---|---|
| ref / competent | 0.5 (0%) | 5.5 (7%) | 6.0 (15%) |
| housesrush | 10.3 (8%) | 8.7 (15%) | 10.1 (21%) |
| nonewhouses | 0.0 (0%) | 0.5 (0%) | 0.7 (4%) |
| nohouses | 0.8 (88%, hunger) | **14.9 (100%)** | **11.8 (100%)** |
| nofirewood | 43.8 (100%) | 33.0 (100%) | 23.4 (100%) |
| openonly | 17.5 (36%) | 16.9 (47%) | 11.4 (44%) |

- **Medium and Hard die of cold without houses; Easy dies of hunger.** On Easy the cold is milder, so people hold out until hunger gets them.
- Cold deaths where **there was firewood in the village** (`storeFuel > 50`) and the person **had no house**: they dominate in `nohouses` (Medium: 2,140 recorded deaths; Hard: 1,706) and appear even in `ref` and `competent` (Medium: 50; Easy: 48), always of people with no house. With a house, cold deaths almost always happen with the village **out of firewood** (a firewood crisis, a different, already known cause: doc 09).
- `housesrush` (houses quickly, without the rest) is the worst case with a house: 9–10 cold deaths per village on every difficulty, for lack of firewood.

### C. Stuck villagers (`tools/campaign.sh stuck`, 20 seeds × 3 climates, 12 years, disasters on)

| Difficulty | Replanning cycles | Stuck while walking |
|---|---|---|
| Easy | 0 | 0 |
| Medium | 2 | 2 |
| Hard | 0 | 0 |

The 4 Medium cases are 3- and 4-year-old children in `MoveTo>WarmUp`, `path set`, constant progress 20/240, `nextDecision = tick + 1` (seeds 118 fair and 101 harsh). The old F-001 (adults) remains fixed.

### D. Reference bot, Medium, 40 seeds, 6 years

No collapses and a single death from hunger/cold (seed 20, a 14-year-old boy at 0 health). The bot does not reproduce the problem, which confirms that it takes a player who falls short on houses.

## Cause

- `src/Sim/Villagers/VillagerSystem.Needs.cs`, `CanPlanWarmUp`: returns false with no house, and `Decide`/`MustDropPlanForNeeds` follow the same rule (D42). The villager with no house is left with no action at all against the cold (no communal fire, no other family's house, no fetching firewood).
- `AssignHomes`: only hands out houses with `_residents == 0` (or the family's own house), and wooden houses have capacity 8 but receive one family. The "parents with a house" are left with room, the others in the street.

## Proposed fixes (to be decided with you)

1. **With no house, warm up in the nearest house with a fire and room** (or in a heating building) and, at the very least, go and fetch firewood for a bonfire. This solves the death even when houses run short.
2. **Let a family with no house occupy the free room of an already inhabited house** (like the boarding houses, which already have `Households`), before leaving it in the street.
3. **Warn the player** when there are people with no house and the temperature drops (`mood.Homeless` exists, but there is no alert before winter).
4. F-029: reproduce the stuck children with the seed 118/101 scenario and add a scenario to `NeedsReplanTests`.

Any of these calls for a design decision, and 2 may change the save format (version), so I did not touch the code.

## Fixes made (12 December 2026)

Decided with the user: 1, 3 and 4. **Number 2 (families sharing already inhabited houses) was left out**, so a family with no house still needs an empty house and the save did not change version.

- **F-027 (proposal 1):** whoever has no house goes to warm up at the nearest finished house with a lit fire or firewood (`FindShelter`, in `VillagerSystem.Needs.cs`), and drops what they are doing in time, like those who have a house. Small children with no house too. With no house with a fire (or with no firewood), there is still nothing to be done, with no replanning loop.
- **Warning (proposal 3):** "{0} people have no house and will go cold. Build more houses." now appears as an on-screen warning (before, it only went to the log) and as soon as it is cold, not only from autumn. Text in pt-PT and EN.
- **F-029 (proposal 4):** a small child close to starving, on the way to the fire, now eats first at the nearest store (like adults). Before, the path was dropped and redone every tick.
- New tests in `NeedsReplanTests`: a child on the way to the fire with a nearer store; an adult and a child with no house who warm up in another house; no house and no fire, no replanning.
- `TheBotBuysSeedsAtItsTradingPost` moved from seed 13 to 72: the behaviour change altered the chaotic village, and only a few seeds in 80 buy seeds. 443 tests pass and the budgets are fine.

**Measured effect**

- The user's real save, 360 days with no player: **0 deaths** (before, 6 cold deaths on days 32 and 33). The 6 with no house survive the whole year.
- Matrix (Expert bot, 3 difficulties × 3 climates × 12 seeds × disasters 0/1, 8 years, `out/campaign/depois-correcao.csv`): cold deaths per village on Medium `ref` 5.5 → 4.5 and Easy `ref` 0.5 → 0.3; Hard and `housesrush` vary within the noise. The cold deaths that remain are of people **with a house and no firewood** (a firewood crisis, doc 09), which these fixes do not touch.
- `nohouses` does not change (Medium 14.9, Hard 11.8): the player builds no house at all, so there is no fire anywhere to warm up at.
- Known limit: the shelter house spends the firewood of the family that lives there. A large group of homeless people can empty it.
