# 07: Release notes

## v1.2.0, December 2026

Engine depth (Phase 32): a village can be lost, and neglect, crowding and unhappiness now have consequences. Save format 40: saves from 1.1.x open.

- **Defeat and legacy score (D75):** a village with nobody left is lost. An end screen shows how it went and a legacy score (people, years, achievements, stock); best scores are kept per difficulty and climate.
- **Sanitation (D76):** cholera, typhus and dysentery spread faster without a well nearby and in crowded houses; a well cuts the risk. House panels say which applies.
- **Emigration and unrest (D77):** households unhappy for about eight months can leave, rarely, with floors and a monthly cap; those who are hungry or cold stay. Nomads arrive sooner in a content village and later in a sad one.
- **Wear and repair (D78):** buildings wear down; a worn workshop works slower and burns more fuel, builders repair them with logs, stone or iron, and a building left to rot collapses into a ruin. New icon and panel line show the condition.

## v1.1.1, December 2026

Fixes from playtesting (Phase 30). Save format 37, as in 1.1.0: saves open.

- Villagers no longer starve with a full barn within reach because of a closed gap next to it or barns on the other side of the river.
- A construction site keeps receiving the materials that exist, even if others are on the other side of the river, and whatever is demolished stays on our bank.
- Nobody is walled in when a building is finished.
- A field or workshop that cannot be reached no longer gets workers, and the panel says why.
- Fixed a crash with markets and trading posts next to a river with no bridge.
- Saving and loading can no longer put school pupils to work.

## v1.1.0, December 2026

A look of its own, a reworked fire and warnings about what is standing still. Save format 37, as in 1.0.1: saves open.

- **New look (Phases 25 and 26):** morning light, clay, slate, green and thatch roofs depending on the type of building, light walls, painted doors, green meadow and livelier trees. Status icons of their own, tools in the hands of those who work, chips flying at each blow and a violet gathering mark.
- **Fire (Phase 27):** the building chars, lights up its windows and loses its roof; the flames are born on the roof, in the openings and in the treetops and spread; there is black smoke, sparks and a glare.
- **What is standing still (Phase 24):** icons over buildings and people, the reason in the building's panel, warnings about buildings with no workers and full storehouses. Anyone with nowhere to put their load is no longer stuck (the load is lost).
- **Fixes:** two saves can no longer have names that differ only in capitalisation.

## Phase 22: Mouse, selection and parameters at a glance, December 2026

- **Right button:** a click without dragging cancels, like Esc: it closes the window, drops the building or the tool, or clears the selection. Dragging still moves the map.
- **Selecting objects:** click any part of a building, a tree or a stone. The whole object lights up, and the chosen person has a ring at their feet.
- **Bars:** a person's panel shows satiety, warmth, health, happiness, competence, tool and coat as bars.
- **Village overview:** the averages are always in the corner of the screen; the V key opens the window with the stocks and with who has no home, tool or coat.

## v1.0.0, December 2026

First complete version: Phases 0 to 17 of the plan (`docs/06-plano.md`). A village that grows and survives winters, trade, school, town hall and nomads, disasters with rebuilding, achievements, perishable food, three map sizes and three difficulty levels, in Portuguese and English, for macOS (Apple Silicon) only. Save format 32. The notes for each phase follow.

## Phase 17: Fairer disasters, December 2026

- **Three years of rest:** no fire, tornado or blight starts by itself in the first 3 years of a village.
- **More modern interface:** system typeface (San Francisco) for text and Iowan Old Style for titles, larger sizes, new panels and buttons, tabs and cursors in the same style. The help (F1) has the controls in two columns, and the steps and tips are updated.
- **Rebuilding:** whatever a fire or a tornado destroys is rebuilt in the same place when there are materials (houses first); a line appears in the log. The construction site can be demolished like any other. New save (v32); earlier ones open.

## Phase 16: Difficulty levels, December 2026

- **Three levels you can feel:** on Easy, a village keeps going without much effort. On Medium and on Hard people eat more (20% and 40%) and there are more outbreaks, so you have to manage food, firewood and health, and a village without good decisions collapses. Easy has the usual rules.
- **Games already saved** at Medium or Hard level get these rules when they are loaded.
- **Level descriptions:** the new game screen shows, next to the form, what each level gives and the rules it changes.

## Phase 15: Robustness and diseases, December 2026

- **Parents who do not abandon their children:** a single parent no longer moves away to marry while that would leave a small child at home with nobody to fetch firewood. Before, those children could freeze with the storehouse full.
- **Less contagious diseases:** an outbreak now reaches about 10 people, instead of almost the whole village. In a village with poor health it still spreads easily, so food variety, herbs and the hospital still matter.
- **Trees grow faster:** a planted tree can be cut after about 3 years (before, 4 to 5). This also applies to games already saved.
- **Eating by the fire:** someone who gets home frozen and hungry eats from the household's food while warming up, instead of starving next to the fire.

## Phase 14: World and polish, December 2026

- **Map size:** small, medium or large, on the new game screen. The large one is the map as it always was.
- **Lakes and tributaries:** new maps have lakes and narrower rivers that flow into the main river. Merchants' boats do not enter the tributaries or the lakes; the trading post still needs the big river.
- **Better place to start:** the settlers always start with forest and stone nearby, on the same side of the water.
- Saved games keep the terrain they had.
- **More visible tornado and fire:** the funnel is a dark pillar of dust that narrows at the ground and widens up to the cloud, with a skirt of dust at the base. The flames are flickering tongues, and the smoke is denser.
- **Sick pastures:** the animals turn greyer and there is a patch of yellowed grass in the pasture.
- **Sounds:** crackling near fires, a roar while there is a tornado on the map, and an alarm bell when a fire starts.

- **Achievements:** 26 optional goals from the original, in a window (button at the top and the C key). Each victory shows a notice and a line in the log. Earned achievements are kept in the player's profile, not in the save, and those from other games appear marked in green.
- **Perishable food:** a new option in the new game (on by default). Food spoils a little every month: meat, fish and berries quickly, grains and dried fruit slowly. It lasts twice as long in the barn, and in the cold too. Games saved before this version stay without it.

## Phase 13: Disasters, December 2026

- **Disasters:** chosen when starting a new game (on by default) and not changed midway. Games saved before this version stay without disasters.
- **Fire:** starts from time to time in houses, storehouses, market, tailor and blacksmith. It burns until it destroys the building and everything inside it; stone holds out longer than wood. It jumps to the neighbours, more often the closer they are, and to the forest.
- **Fighting fire:** healthy villagers nearby run with buckets of water from a well or the river, up to 50 per fire. Without water nearby, the building burns. Build wells among the houses.
- **Tornado:** rare. It crosses the map and takes trees, buildings, people and deer in its path.
- **Blights:** an infested field or orchard loses the year's harvest, and the blight passes to neighbouring fields with the same crop. Sowing the same thing in the same field every time raises the risk.
- **Livestock disease:** a sick pasture loses animals for a few days and can infect neighbouring pastures with the same animal.
- On screen: flames and smoke, scorched ground, villagers with buckets, the tornado, sick fields and pastures, and warnings for each disaster.
- Saves from earlier versions still open.

## Phase 12: Education, nomads and town hall, December 2026

- **School:** with a teacher, up to 20 young people aged 10 to 15 go to lessons instead of working.
- **Schooling:** every day of lessons counts. Whoever went to school learns by practice up to 50% faster for the rest of their life and starts with a little more competence. Without a teacher, the young go to work and do not lose what they learned.
- **Town hall:** the town hall window has four tabs:
  - charts from 1 to 100 years, including adults, pupils and children;
  - the inventory of each good, with the trend;
  - families and homes;
  - nomads.
- **Nomads:** with a town hall, groups of 10 to 30% of the population arrive from time to time and wait a month at the door. Accepting joins them to the village: they arrive content, but without schooling, with few skills, without tools and sometimes with a sick person. After a group is refused, the next one is smaller.
- **Note:** a full school is 20 young people who do not work, as in the original.
- Saves from earlier versions still open.

## Phase 11: Languages, trade and markets, December 2026

- **Portuguese and English:** the whole game exists in both languages (menus, panels, help, warnings and the names of everything). It is chosen in Options; the first time it follows the computer's language. Numbers and dates are written the way each language does it.
- **Market:** the vendors bring a little of each good from the storehouses. The houses around stock up there and eat a more varied diet. Nothing goes back from the market to the storehouses.
- **Trading post:** built on the bank of a large river. You choose how much of each good the traders take there.
- **Merchants:** they arrive by boat about once a year and stay for a season. There are five types: food, goods, general, seeds and livestock.
- **Trading:** goods for goods, by value. The trade window shows what you give, what you take and whether the trade is fair.
- **Seeds and livestock:** you buy seeds and saplings that the village does not have, and animals for pastures with room.
- **Orders:** you ask for something for the next visit, 25% more expensive.
- **Note:** merchants may bring diseases.
- The resource bar shows only what the village has (plus the five basic goods).
- Saves from earlier versions still open.

## Phase 10: Health and happiness, December 2026

- **Happiness:** each villager has a happiness from 0 to 100. Hunger, cold, illness, mourning and a quarry at the door bring it down; weddings, births, a coat, varied food and new buildings bring it up. Below 50 people work more slowly and stand idle more often.
- **Well, chapel, tavern and cemetery:**
  - the well cheers the houses around it;
  - the chapel, with a cleric, cheers up to 200 people;
  - the tavern makes ale from wheat, berries or fruit, and whoever drinks it is happier;
  - the dead are buried in the cemetery, which shortens the families' mourning; the headstones crumble away after a few years.
- **Herbalist:** gathers herbs under mature trees, more the denser the forest. Anyone in poor health takes one and gets better.
- **Diseases and hospital:**
  - the original's twelve diseases can appear, more often when the village is weak;
  - they pass from the sick to their neighbours, and more easily to the weak;
  - the hospital, with a doctor, isolates the sick and saves many of them, especially with herbs.
- **Indicators:** happiness and illness in the villager's panel, happiness and health charts, a happiness overlay (O key) and outbreak warnings.
- Saves from earlier versions still open.

## Phase 9: Clothing, stone and ore, December 2026

- **Quarry and mine:** the quarry gives stone and the mine, built against the mountain, iron or coal. Both run out and, when removed, leave a pit where nothing can be built any more. There are rare accidents.
- **Coal and steel:** houses burn coal when firewood runs short; the blacksmith makes steel tools, which last twice as long.
- **Coats:** the tailor makes leather, wool or warm coats, which protect from the cold outdoors and wear out in winter. Leather comes from livestock and now also from hunting.
- **Stone house:** uses a little over half the firewood.
- **Boarding house:** shelters up to 5 homeless families; they move out when a house is empty, and no children are born there.
- **Stone road:** a third faster than grass; it can be laid over the dirt road. **Tunnel:** opens a way through a mountain.
- **Fix:** villagers who were cold and hungry at the same time could stand still until they died.
- Saves from earlier versions still open.

## Phase 8: Food variety, December 2026

- **Fishing:** a fishing dock on the bank; the catch depends on the water in the circle and on the fish left there, which runs out with too many docks and recovers with time.
- **Eight crops:** wheat, corn, beans, cabbage, potatoes, squash, pumpkin and pepper, each with its own growing time and frost resistance. You choose each field's crop in the panel.
- **Orchards:** apple, cherry, pear, plum, peach, chestnut, pecan and walnut. The trees bear fruit after 4 years, grow old and are replanted.
- **Livestock:** pastures of cows, sheep or chickens; meat, eggs, wool and leather. Manure fertilises the fields around.
- **Diet:** four groups (grains, vegetables, fruit, protein); eating from all of them keeps health at the maximum. Gatherers also bring roots and mushrooms.
- **Seeds and animals:** each difficulty brings its own; gatherers find seeds and saplings and hunters find lost animals.
- **Fix:** villagers no longer starve on the way to fetch firewood, or with food in their hands.
- Saves from earlier versions still open.


## MVP (Phase 7), December 2026

First version playable from start to finish: start with a few families, get through the winters and make the village grow, or lose it to hunger and cold.

### What you can do

- **Start a game** with a village name, map seed, terrain (valleys or mountains), climate (mild, fair, harsh) and difficulty (Easy: 6 families with houses and a barn; Medium: 5 families and a barn; Hard: 4 families and only the cart).
- **Gather** trees, stone, iron and berries; **build** houses, stockpiles, barns, gatherer's huts and hunting cabins, fields, wood cutter, forester, blacksmith, roads and wooden bridges.
- **Manage people:** professions with a number of places, workers per building, skills that rise with practice, families, births, children and the elderly.
- **Survive the seasons:** food, firewood, cold, snow, frost on the crops, fertility and fallow, forests and deer that run out and recover.
- **Save and load**, with automatic and quick saving (F5/F9). Saves from the previous version (v7) still open.

### New in this phase

- **Statistics (K):** monthly charts of population, food, firewood and tools, saved with the game.
- **Building panels:** what they produce, who works there (competence and what they are doing), what they have stored, who lives in each house.
- **Work radius** drawn on the terrain when placing and selecting huts, foresters and the like.
- **Help (F1):** all the keys and a list of first steps that ticks itself off; it opens at the start of each game.
- **Options:** graphics quality (Low, Medium, High), full screen, vertical sync, volumes and key remapping.
- **Sound:** wind, birds and crickets depending on the season, axe, pickaxe, hammer, anvil and sickle blows near the camera, interface sounds. All generated by the game, with no sound files.
- **Work animations** following the sound's blows.
- **Art:** buildings, trees, fields, terrain and snow with generated textures; people and deer modelled in Blender.
- **Pace:** a year lasts 30 minutes at 1× (3 minutes at 10×).

### Balance

- The reference "bot" reaches year 5 with no deaths on all three difficulties: about 40 inhabitants on Hard (32 to 48), 40 to 60 on Medium, 48 to 72 on Easy.
- An abandoned village dies of cold in the first winter (Hard and Medium); with no food production, even the easy start starves.

### Performance (Apple M4, 2560×1440, 300 villagers)

- 61 to 84 FPS in all views, including maximum zoom at 10×.

### Known limitations

- Villagers work without visible tools in their hands.
- There is no exported `.app` yet (task 7.12, postponed): play with `tools/run.sh`.
- Outside the MVP (see the plan, Phases 8 to 14): more crops, orchards, fishing, livestock, clothing, stone houses, quarries and mines, health and happiness, trade, school, nomads and disasters.
