# 11: Findings: idle buildings and villagers, and what the game says about it

Date: 13 December 2026. User request: see what happens when a building or the villagers are doing nothing, or nobody is assigned, check it against the original and give some kind of indication in our version. Sections 1 to 4 describe the game **before** the fixes; what was done is in section 7.

## Summary

1. **Whoever has no work does the same as in the original** in the main part: specialists with nothing to do take on free-labourer work, and go back when there is work.
2. **The big gap is the indication.** The original puts an icon over the building (or the person) that is idle. We only have hunger and cold icons; everything else requires clicking, and many reasons do not show even then.
3. **P1: someone left with a load in hand and nowhere to put it stops until there is room.** It only happens with the settlers' wagon full (or lost) and no other store with space. There is no warning.
4. **P4: the forester does not appear in the professions window.**

## Sources

The original game does not run on macOS, so nothing was tried in it. The main wiki (banished.fandom.com) refuses automated access (HTTP 402). Each fact carries the mark of its origin:

- **[D]** devlog and release notes by the author (shiningrocksoftware.com);
- **[W]** community wiki (banished-wiki.com); "excerpt" when only a search engine's summary was seen;
- **[J]** players' accounts (Steam forums), with no official confirmation;
- **[NC]** not confirmed.

## 1. Original: what someone with no work does

- A specialist with no task (a farmer in winter, a builder with no site) does the same as a free labourer and goes back to the profession when there is work [W: [Professions](http://banished-wiki.com/wiki/Professions), [Laborers](http://banished-wiki.com/wiki/Laborers)].
- Free labourers clear the land, take raw materials to the stores and from the stores to the sites [W]. With no room in the piles or with the limit reached, they stand still [J: [discussion](https://steamcommunity.com/app/242920/discussions/0/485624149162692087)].
- In their free time, people go to social places (well, cemetery) [D: [2013-07-18](https://shiningrocksoftware.com/2013-07-18-tweaks-changes-and-balance/), [2013-09-18](https://shiningrocksoftware.com/2013-09-18-cemeteries/)].
- Since 1.0.3, whoever has no workplace does tasks across the whole map; whoever has one stays near the workplace, unless a task has been waiting for months [D: [1.0.3](https://shiningrocksoftware.com/2014-06-20-banished-1-0-3/)].
- The game redistributes jobs to bring the workplace closer to home [D: [2013-11-07](https://shiningrocksoftware.com/2013-11-07-why-am-i-doing-more-than-just-fixing-bugs/)].

## 2. Original: what the screen shows

There are status icons over buildings and people; since 1.0.3 their size can be changed [D: [1.0.3](https://shiningrocksoftware.com/2014-06-20-banished-1-0-3/)]. A player's blog also mentions an opacity option that hides them [J: [banishedtips](http://banishedtips.blogspot.com/2014/03/HowToTurnOffLargeYellowStatusIconsInBanished.html)].

**On buildings.** The list comes mainly from [this discussion](https://steamcommunity.com/app/242920/discussions/0/1743395251241461259/) and from the excerpt of the page [Buildings and Construction](https://banished.fandom.com/wiki/Buildings_and_Construction), which gives the names `Noworkers`, `Noresource`, `Disabled`, `Limit`, `Pause` and `Build`.

| Icon | Meaning | Source |
|---|---|---|
| Question mark | No workers assigned | [J], several; [W, excerpt] |
| Crossed-out circle | Raw materials missing | [J]; [W, excerpt] |
| Stop sign | Work switched off by the player | [J] |
| Pause (two bars) | Site paused | The icon exists [D: [1.0.2](https://shiningrocksoftware.com/2014-04-30-want-to-help-test/)]; some accounts confuse it with the stop one [J] |
| Up arrow with a bar | Production limit reached (or barns full, one account) | [J] |
| Tools or demolition | Demolition or upgrade site | [J], [W, excerpt] |
| Snowflake | House with no firewood | [J] |
| Fork and knife | House with no food | doc 01, section 8.4 |

There are also icons that flag production: the one for livestock by-products (eggs, wool, milk) appears over the building and stops appearing when the limit is reached [D: [2015-10-30](https://shiningrocksoftware.com/2015-10-30-betabuild/)].

**On people** (same discussion, [J]): snowflake (cold), fork and knife (hungry), hammer (working without a tool), skull (ill) and yellow question mark (has a profession but there is no workplace for it). No icon was found for a free labourer with no task [NC].

**Off the map:** the professions window shows the number of free labourers, and the town hall the distribution by profession [W: [Town Hall](http://banished-wiki.com/wiki/Town_Hall)].

## 3. Comparison, cause by cause

| Cause | Banished | Us, today | Missing |
|---|---|---|---|
| Building with no workers (none free) | "?" on the building | Only in the panel: "Workers: 0 (wants 4 of 4)" | Icon and warning |
| Player set 0 workers | Switched-off icon | Only in the panel | Icon |
| Site paused | Pause icon | Only in the panel | Icon |
| Site with no builders | [NC] | Only in the panel | Warning |
| Production limit | Limit icon | Only in the panel ("Stopped: there is enough already") | Icon |
| Raw materials missing | Crossed-out circle icon | **Nothing**, not even in the panel | Icon and reason in the panel |
| Stores with no room | Workers stand still; icon [J] | **Nothing** (see P1) | Fix and warning |
| Deposit exhausted (mine, quarry) | [NC] | Only in the panel | Icon |
| No target (winter in the fields, snow, no deer, fish or trees) | They act as free labourers | Same, with no explanation | Reason in the panel; no icon, because it is normal |
| No tool | Hammer | Bar in the person's panel | Icon |
| Ill | Skull | Activity text | Icon |
| Hunger or cold | Fork and knife, snowflake | We have icons on people and houses | — |
| Profession with no workplace | Yellow "?" | Does not happen: the profession follows the building, and the builder with no site acts as a free labourer | — |
| Unhappy person who stops | Stands still more often (doc 01) | "Idle, with no drive" | — |
| Free adult with no task | Goes to social places | Stands where they are, "No work" | Clearer text |

In our code, the fall-back to free labour is in `VillagerSystem.cs` (`Decide`): workplace, then site (if a builder), then deliveries, abandoned goods and gathering. The icons are in `NeedIconView.cs`, which only knows hunger and cold.

## 4. Problems on our side

### P1 · medium · a load with no destination immobilises the person

Someone with something in hand who finds no store with room and no site that wants it stands still until there is space. They only eat and warm up: they do not work, do not fight fires and, when ill, do not go to be treated (`VillagerSystem.cs`, the `CarryAmount > 0` block of `Decide`). Gathering (`PlanGather`) does not check whether there is somewhere to store before cutting.

The settlers' wagon is the store of last resort (doc 05) and carries a lot (100,000 of weight, about 9,000 logs), so the case needs the wagon to be full, or a tornado to have taken it, **and** the piles or the barns to have no room.

Measured in temporary scenarios, with a flat map, one worker and 6 marked trees:

| Situation | Trees left uncut | Person |
|---|---|---|
| Wagon with room | 0 on day 20 | No load |
| Wagon full, no other store | 5 on day 20 (only the first was cut) | Stuck with 2 logs |
| No wagon and a single, nearly full pile | 5 on day 5 | Stuck with 2 logs |

In a fourth scenario, with no store at all, a woodcutter with 5 logs in hand stood still for 4 days even though there were logs in the building itself. The panel says "No work" and no warning appears. In a real village this would be a problem of long games, and it can spread to everyone who is free. How often it happens was not measured.

### P2 · medium · empty building with no sign

- A new workplace immediately wants the maximum number of people (the market starts with 4 of 25), but only receives them at the start of the next day (`AssignWorkers`).
- If there are no free workers, it stays at zero with no warning or icon. They are filled in internal order (generally, the oldest first).
- When a worker dies, the vacancy is filled the next day, if someone is free.

In the original there are accounts that vacancies do not fill themselves [J]; this is not confirmed.

### P3 · low · "No work" means several things

It is the text for anyone with nothing in progress: a free adult, a child, an elderly person, a blocked specialist and someone stuck with a load (P1). It reads as "unemployed".

### P4 · medium · the forester is missing from the professions window

`ProfessionPanel.Shown` does not include `Profession.Forester`. The lodge has 4 vacancies, but the player can only change them in the building's panel. There is no decision recorded in doc 05 that justifies it.

## 5. Proposal (Phase 24 of the plan, approved in full)

| # | What | Does it change behaviour? |
|---|---|---|
| 24.1 | P1: do not gather without somewhere to store, release those already stuck, and warn "stores full" | Yes: may affect the balance and the bot's tests |
| 24.2 | Icons on buildings (no workers, switched off, pause, limit, materials missing, deposit exhausted) and on people (no tool, ill) | No |
| 24.3 | A "Stopped because…" line in the building's panel | No |
| 24.4 | Warning "N buildings with no workers", forester in the professions window (P4) and own text for someone who is free (P3) | No |
| 24.5 | Option to change the size of the icons or hide them | No |

Tasks 24.2 to 24.5 read the state that already exists: they do not change the save or determinism.

**Recommended order:** first the indications (24.2 and 24.4, then 24.3), which answer the request and do not change behaviour; 24.1 next.

Two behaviour differences are left out of the proposal, to be decided at another time: free people going for a stroll to the well or the market, and the assignment of jobs by distance from home (today we pick the most competent).

## 6. To confirm

- The exact design of the original's icons and the difference between "pause" and "stop".
- Whether in the original the vacancies of a new building fill themselves.
- What the original does with someone who already has a load when the stores fill up.

Anyone who has the game on Windows can settle these three points in a few minutes.

## 7. What was done (13 December 2026)

All five tasks, at the user's request (decisions in doc 05, D66):

- **P1:** what nothing will accept is no longer gathered, and someone left with nowhere to put their load drops it (at their workplace; otherwise it is lost).
- **P2 and the table in section 3:** icons over idle sites and workplaces and over ill people or people with no tool; the building's panel says why; warnings for buildings with nobody and for full stores.
- **P3:** someone who is free appears as "Free, waiting for a task"; the others, "Nothing to do right now".
- **P4:** the forester is in the professions window.
- **Options:** large, normal, small or hidden icons.

The two behaviour differences outside the proposal were left undone (strolling in free time; jobs by distance from home).
