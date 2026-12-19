# Banished (Shining Rock Software, 2014): reference for game and simulation systems

> Goal: to serve as a specification baseline for a team reimplementing a game inspired by *Banished*.
> Language: English (translated from European Portuguese).
> Research date: December 2026.

## 0. Notes on sources and reliability

**Access to sources.** The main wiki (banished.fandom.com) and banished-archive.fandom.com returned HTTP 402 for every request, and archive.org was blocked. The factual base therefore came mostly from:

- **banished-wiki.com**, an independent community wiki based on MediaWiki. The content was read through the API (`/w/api.php`). The infoboxes of this wiki give costs in "labor/log/stone/iron".
- **Shining Rock Software** (shiningrocksoftware.com): the devlog of the author, Luke Hodorowicz ("Dukus"), and the release notes.
- The **GamePressure guide** (last updated in 2016).
- The **GOG changelog forum**.
- **Forums** (Steam, worldofbanished.com) and Steam guides.

**Confidence levels used in this document:**

- **[C] Confirmed.** The value comes from the wiki infobox or from the official changelog or devlog. It can be cross-checked against a second source.
- **[Com] Community or anecdotal.** Player observations from forums and guides, with no official confirmation.
- **[Conf] Conflict.** The sources disagree and all the values are presented.
- **[NC] Not confirmed.** No source was found. No numbers were invented.

**Premises of the request that need correcting:**

1. **Date of the mod kit.** Official mod support and the mod kit are not from 2016. They were announced in July 2014 and released in November 2014, with version 1.0.4.
2. **New buildings in patches.** None of the changelogs consulted (1.0.1 to 1.0.7) adds new buildings to the base game. The updates were fixes, balance changes (mainly firefighting and feeding behaviour in 1.0.2) and infrastructure for mods. Version 1.0.5 added the "textile" resource limit and configurable limits.
3. **"Storage Yard".** On banished-wiki it is a redirect to *Stock Pile*. It is not a distinct building of the base game.
4. **Terraforming.** No source mentions terraforming. The only documented permanent changes to the terrain are the holes or pits left by removed mines and quarries, which stay unusable for the rest of the game.

---

## 1. Game setup (New Game)

### 1.1 Parameters of the new game screen [C, GamePressure and banished-wiki]

| Parameter | Options | Notes |
|---|---|---|
| Town name | Free text or random | — |
| Map Seed | Number. Random by default, but it can be set | The seed determines the size and position of mountains, lakes, forests and rivers (banished-wiki, "Map Seeds"). It makes it possible to repeat and share maps. |
| Terrain Type | **Valleys** or **Mountains** | Mountains means less usable flat area. There is an achievement ("Mountain Men") tied to a small, mountainous map with a harsh climate. |
| Terrain Size | **Small / Medium / Large** | The dimensions in tiles were not found [NC]. The wiki FAQ says that in about eight hours of play, about 1/8 of a map gets filled. |
| Climate | **Mild / Fair / Harsh** | Affects how harsh the winters are and the temperature (and therefore the risk to crops and hypothermia). The numeric temperature values per climate are not confirmed [NC]. |
| Disasters | On / Off | The toggle turns off only the "disasters" proper: tornadoes, fires, blights on fields and orchards, and livestock diseases. It does **not** turn off starvation, hypothermia, epidemics among citizens, harsh winters, dry summers or work accidents (banished-wiki, "Disasters"). Since 1.0.2, disasters are disabled in the tutorials. |
| Starting Conditions | **Easy / Medium / Hard** | See 1.2. |

In the devlog of 18/07/2013, the developer described the starting parameters as "map size, climate type, and terrain type", meant to regulate difficulty.

### 1.2 Starting conditions by difficulty

| Difficulty | Families | Resources | Pre-built buildings | Seeds and animals |
|---|---|---|---|---|
| **Easy** | 6 families | Large amount of clothing, food, firewood, building materials and tools | Houses and storage | Seeds (the wiki says they depend on the map seed; GamePressure says "all") and **livestock** (one herd) |
| **Medium** | 5 families | Medium amounts of food, firewood, tools, materials and coats | Only a **Storage Barn** | "Some" seeds (GamePressure says 2 crop types and 2 fruit types; the wiki says they depend on the seed). **No livestock**: it can only be obtained by trading. |
| **Hard** | 4 families (8 adults and 5 children, according to the wiki tutorial) | Little clothing, food, firewood and tools. Values from the wiki tutorial: **100 firewood, 1200 food, 20 tools, 20 coats, 0 logs, 0 stone, 0 iron** | None | **No seeds**. Seeds and livestock only after building a Trading Post and trading. |

Sources: banished-wiki (Achievements/Tutorials, Getting Started Guide, Seeds, Pasture) and GamePressure ("Starting the game", "Crops", "Orchards").

---

## 2. Citizens

### 2.1 Life cycle

**Time and ageing [C, wiki "Seasons"/"Citizens"].** Citizens age **5 times per calendar year**, that is, about one "year of age" every 2.4 months.
- Derivation [medium confidence]: a modder writes, in a mod file, "`_adultAge = 2.0` → vanilla default (age 10)". With 5 years of age per game year, adult age (10) is reached after 2 calendar years. This is consistent.
- There is a popular mod, "One year is one year", that exists precisely to change this pace.
- For the reimplementation: displayed age = 5 × game years elapsed since birth.

**Life stages:**

| Stage | Age (years of age, not calendar years) | Notes |
|---|---|---|
| Child | 0–9 | Does not work. Consumes food and takes up space in the house. |
| Student | From 10, if there is a school with a teacher and a free place | Leaves school at around **17**, or later if the house is far from the school [C, wiki]. Players report graduations between 15 and 18, or even at 20+ when the school is far away [Com]. GamePressure says "at 20" [Conf]. |
| Adult / worker | **10** without a school. After graduation with a school | Without a school with a free place, the child becomes an uneducated worker at 10. Someone who becomes a worker can **never** be educated afterwards. If the school loses its teacher or work at the school stops, the students are expelled and become uneducated workers [C, wiki "School House"]. |
| Elderly | [NC] | There is no confirmed "elderly" milestone in the base game. One player states "adult at 16, old at 45" [Com, unconfirmed]. |
| Death from old age | [NC] | Players report that the 1st generation starts dying around game year 15 [Com]. With the 5× factor, this corresponds to about 75 years of ageing since the start of the game; the age at death would be the settler's starting age plus about 75. This does not confirm the 5× factor, it just does not contradict it. There are citizens above 80 [Com]. A mod mentions a default "max age" of 50 or 65 in its own options. It is not vanilla. |

**Causes of death [C, wiki "Death"]:** disease, hypothermia, starvation, childbirth complications (women only), old age, "weak heart" and work accidents. The accidents include collapses (mine), falls, drowning (fishing) and forge burns (blacksmith, rare). Disasters (tornado, fire) also kill.

### 2.2 Families, couples and births

**Core rule [C and Com, consistent across sources].** A **new couple only forms when there is an empty house** for it to move into. A single adult living with their parents moves into the empty house, preferably with a partner of the opposite sex.
- If too many houses are built, an adult may move out alone, the couple does not form and there are no children [Com].
- If there are too few houses, young adults stay at their parents' home and have no children. The population stagnates [Com].

**Births.** A family with room in the house (capacity of 8 people per house) can have children.
- Pregnancy [Com]: the pregnancy shows up in the season after the couple forms and the birth happens about 2 seasons later.
- Fertility [Com]: women stop having children at around 40 years of age, with reports of births at 40 or 41. Male fertility lasts longer.
- Factors [Com]: fertility depends on overall well-being, a moderate workload and the number of adult women.
- Death in childbirth: women only [C].
- A 2017 mod changelog mentions "pregnancy and birth delay values", which indicates that the engine has pregnancy and birth delay parameters.

**Pairing adjustments [Com].** A student pairs with an adult, but two students do not pair with each other. With a school, young people become available to marry at around 18.

**"Families" panel in the Town Hall [Com].** It shows the number of potential families if all single adults paired up. If it falls below the number of houses, families are splitting to fill houses.

**Typical demographic dynamics.** Building many houses at once creates a generation of the same age. That generation dies at the same time, the so-called "death waves" [Com]. The players' heuristic is to build houses at a steady pace and keep an adult/student/child ratio of about 4:1:1 to 6:1:1.

### 2.3 Citizen attributes and state

The citizen panel shows name, sex, age, profession, clothing, education, health and happiness [C, wiki]. Girls always wear skirts and boys trousers (cosmetic). Sex does not affect the profession.

| Attribute | UI representation | Notes |
|---|---|---|
| Health | Hearts (up to 5) | Depends on diet, herbs, disease, cold and hunger. See section 8. |
| Happiness | Stars | Low happiness makes the citizen stay idle longer, which reduces production. |
| Hunger | Fork-and-knife icon over the citizen or over the house with no food | See hunger in section 8. |
| Warmth | Snowflake icon over the citizen at risk and over the house with no fuel | Hypothermia below **45 °F (about 7 °C)** if the citizen does not reach a house with firewood or coal [C, wiki "Hypothermia"]. |
| Clothing | Excellent / Fair / Ragged | Wears out over time. |
| Education | Educated or not | Affects productivity. |
| Tool | Has one or not; iron or steel | Without a tool, productivity drops sharply. |

### 2.4 Behaviour and AI (needs)

**Architecture [C, devlog 18/07/2013].** The state machine was replaced by **weighted desires and needs** computed from health, happiness, hunger, etc. When several actions are possible, the citizen chooses randomly based on those weights, instead of following a strict priority.

**Documented behaviours** (mostly from the 1.0.2 notes):

- **Eating.** A hungry citizen away from home eats from their own house's stock without interrupting the task. If the house has no food, they go to the nearest market or barn. A starving citizen on a long walk stops at the nearest market or barn.
- **Warming up.** They go to their own house first. If it has no fuel, or if the citizen has no house, they go to the nearest house [C, "Hypothermia"]. In very cold winters citizens limit the distance they travel (1.0.2). Clothing extends how long they can stay outdoors, but does not prevent death.
- **Supplying the house.** Citizens bring food and firewood to the house from the market (if they are within its radius) or from the nearest storehouse or barn.
- **Idleness.** Sad, cold or sick citizens go idle more often. The devlog mentions "time spent idling at common locations", such as the well.
- **Disease.** The sick person stops working, goes to the hospital if there is one (only when very sick) or home, and infects those nearby [Com].
- **Work distance.** Since 1.0.2, citizens do not receive distant unspecialised tasks, unless the task is old or no local citizen has taken it. Version 1.0.3 restored the behaviour where citizens without a workplace do any task on the map. Those with a workplace stay nearby, except when a task has been sitting for several months.
- **"Food dance" [Com].** When food is scarce, workers carry small quantities (about 8 fish) instead of full loads.

### 2.5 Professions and job assignment

**Model.** It is a **command economy** model, with no money. The player sets **how many** citizens hold each profession in the "Professions" panel (Tools & Reports, or key F2 and then 4). Each row shows "current / maximum" (the maximum is the sum of the buildings' slots). The player can also limit the workers of each building individually.

**Laborer.** This is the default profession. It clears land (trees, stones, iron), carries materials to construction sites and between storehouses, and helps with fires. Since 1.0.2, non-laborers also fight fires.

**Idle specialists.** Farmers in winter, builders with no construction and other specialists with no task behave like laborers until there is work [C, wiki].

**List of base-game professions** (wiki and GamePressure): Laborer, Builder, Farmer (fields and orchards), Herder/Herdsman (pastures), Fisherman, Hunter, Gatherer, Forester, Woodcutter, Stonecutter (quarry), Miner, Herbalist, Blacksmith, Tailor, Brewer (tavern), Vendor (market), Trader (trading post), Teacher, Physician (hospital), Cleric (chapel).

**Builder.** Laborers first deliver all the logs, stone and iron to the site. Only then does the builder carry out the "labor" (construction work). Construction can be paused, which frees the laborers [C, wiki "Builder"].

**Education [C, wiki and GamePressure; FAQ].** It improves production by between 33% and 50%, depending on the profession. Examples:

| Profession | Uneducated | Educated |
|---|---|---|
| Woodcutter (logs to firewood) | 1 log → 3 firewood | 1 log → 4 firewood |
| Tree felling | 2 logs per adult tree | 3 logs per adult tree |
| Blacksmith | 1 tool per cycle | 2 tools per cycle |
| Tailor | 1 coat per cycle | 2 coats per cycle |
| Miner | 1 iron or 3 coal per cycle | 2 iron or 4 coal per cycle |
| Herbalist | Heals 0.5 heart | Heals 1 heart |

Teachers and physicians also work faster when educated (FAQ).

**Overall efficiency.** It depends on:
- tools (a miner with a tool produces almost 5× more than without one [C, wiki "Mine"]);
- distance between home, work and storehouse;
- happiness (idle);
- health;
- clothing (time outdoors).

Community estimates [Com]: half a heart of health costs less than 5% of productivity and half a star of happiness costs less than 10%. The distance to barns and houses weighs more than this.

---

## 3. Resources

### 3.1 Complete list of base-game resources

**Foods (4 nutritional groups, see section 8):**

| Group | Resources | Source |
|---|---|---|
| Grain | Wheat, corn | Fields (farming only) |
| Vegetables | Beans, cabbage, peppers, potato, pumpkin, squash | Fields |
| Vegetables (foraged) | Roots, wild onions, mushrooms | Gatherers |
| Fruit | Apple, cherry, pear, plum, peach | Orchards |
| Fruit (foraged) | Berries | Gatherers |
| Protein (nuts) | Chestnut, pecan, walnut | Orchards |
| Protein (meat and fish) | Venison, fish, beef, mutton, chicken | Hunting, fishing, pastures |
| Protein (eggs) | Eggs | Chicken pasture |

There is no **milk** in the base game: cows give meat and leather, not milk.

**Note [Conf] on the list of crops.** The table on the banished-wiki "Seeds" page lists only 6 crops and 7 trees (beans, peppers and peach are missing). The "Farming" page of the same wiki, the Steam guide and the "Farmer" and "Food Variety" achievements (which require **8 crops and 8 types of fruit tree**) confirm **8 + 8**. The correct list is:
- Field: beans, cabbage, corn, peppers, potato, pumpkin, squash, wheat.
- Orchard: apple, cherry, chestnut, peach, pear, pecan, plum, walnut.

**Materials:**
- Logs.
- Firewood.
- Stone.
- Iron.
- Coal: an alternative fuel to firewood and an ingredient of steel.

**Derived products and others:**
- **Tools:** iron or steel.
- **Textiles:** leather, wool.
- **Clothing:**
  - Hide Coat (leather): warmth "Fair".
  - Wool Coat (wool): warmth "Fair".
  - Warm Coat (leather and wool): warmth "Excellent".
- **Alcohol:** beer or ale, made at the tavern.
- **Herbs:** from the herbalist.
- **Live livestock:** cows, sheep, chickens. It is not a storable resource; it is bought from the trader.
- **Seeds:** unlock crops and trees and are **not consumed** (one per type is enough).

### 3.2 Weight, transport and storage [C, wiki "Weight"]

**Weight per unit:**

| Resource | Weight |
|---|---|
| Most foods, herbs and ale | 1 |
| Firewood | 4 |
| Mushrooms | 4 |
| Tools, leather, clothing, wool | 10 |
| Logs | 11 |
| Stone | 15 |
| Coal | 15 |
| Iron | 25 |

**Carrying capacity:**

| Carrier | Capacity |
|---|---|
| Citizen (includes children, according to the Tips page) | 100 |
| Trader or vendor (wheelbarrow) | 500 |

**Capacity of structures:**

| Structure | Total capacity | Density per tile |
|---|---|---|
| Stock Pile | 250 per square (2×2 = 1000) | 250 |
| Storage Barn | 6000 | 200 (5×6) |
| Market | 10 000 | about 69.4 |
| Trading Post | 20 000 (60 000 since 1.0.2; old posts have to be rebuilt) | 166.7 (500 in 1.0.2) |
| "Storage Cart" | 2500 | 625 |

The "Storage Cart" appears in the wiki table but in no documented build menu. It is probably pre-release or does not exist in the base game [NC].

A 2×2 Stock Pile only holds 40 units of iron (1000 / 25).

**Storage types:**
- **Stock Pile:** raw materials (logs, firewood, stone, iron, coal).
- **Storage Barn:** finished goods (food, hides, tools, clothing, herbs, ale, textiles).
- **Market:** both.
- **Trading Post:** keeps goods for trading. Ordinary citizens do **not** restock from there.

### 3.3 Resource limits (Resource Limits)

In the Tools & Reports menu (key 5), the player sets limits per category. When the stock reaches the limit, the producing building stops producing that resource and the workers go idle or do general work.

- Base categories: firewood, logs, stone, iron, coal, tools, clothing, food, ale, herbs, etc.
- Version 1.0.5 added the **textile** limit and configurable limits for fields, fishing, foresters, hunters, orchards, pastures and livestock by-products.
- Version 1.0.7 added 10 flags and resource limits usable by mods ("Custom0..9").

### 3.4 Deterioration and durability

- **Food:** reportedly **does not spoil** [C, wiki "Food": "food spoilage is reportedly not an issue"].
- **Tools:** wear out with use and have to be replaced. Steel ones last **2×** as long as iron ones, but do not increase work speed. The numeric durability was not found [NC].
- **Clothing:** all citizens start with "Fair" clothing. Clothing wears down to "Ragged" and has to be replaced. Warm Coats give "Excellent". The numeric durability was not found [NC].
- **Firewood:** consumed in houses during the cold months.
- **Trees:** eventually fall from old age and no longer yield logs.
- **Gravestones:** decay. See Cemetery.

### 3.5 Trade values

The game has no money: goods have a fixed value and are traded directly.

| Resource | Base value | Custom order (+25%, truncated) |
|---|---|---|
| Crops, fruit, mushrooms, fish, roots, onions | 1 | 1 |
| Eggs | 2 | 2 |
| Meats (venison, beef, mutton, chicken) | 3 | 3 |
| Logs | 2 | 2 |
| Firewood | 4 | 5 |
| Herbs | 4 | 5 |
| Iron | 5 | 6 |
| Wool | 5 | 6 |
| Coal | 6 | 7 |
| Stone | 7 | 8 |
| Ale | 8 | 10 |
| Iron tools | 8 | 10 |
| Leather | 10 | 12 |
| Steel tools | 10 | 12 |
| Hide Coat | 15 [Conf: the wiki Clothing page says 10] | 18 |
| Wool Coat | 15 | 18 |
| Warm Coat | 20 | 25 (derived from the +25% rule) |
| Chickens (live livestock) | 400 | 500 |
| Sheep | 600 | 750 |
| Cows | 800 | 1000 |
| Seeds (each) | 2500 | 3125 |

Sources: banished-wiki ("Currency", "Livestock", "Seeds") and the GamePressure table ("Trade").

The wiki says that ordering food does not make it more expensive, but the table applies the increase to herbs and ale. In practice, items of value 1–3 stay the same because of truncation.

---

## 4. Buildings

### 4.1 Conventions

- **Construction cost:** "labor" is construction work, in units of work. Logs, stone and iron are delivered by the laborers before construction starts.
- **Radius:** the wiki gives the values as "squares (diameter)" of the yellow circle of influence. It most likely corresponds to the diameter of the circle shown [NC as to the exact convention].
- **Demolition:** a community comment suggests that demolition returns about 50% of the resources [Com/NC]. Replacing a wooden house with a stone one wastes 8 logs and 4 stone [Com].
- **Keys:** F3 to F9 open the categories (see section 11). When building, R and T rotate the building and F cycles through the house styles.
- **Dimensions:** they are only confirmed for some buildings (barn 5×6, fields, orchards, pastures, cemeteries and piles). The others were not found [NC].

### 4.2 Housing (Homes and Housing, F3)

| Building | Labor | Logs | Stone | Iron | Capacity | Notes |
|---|---|---|---|---|---|---|
| **Wooden House** | 10 | 16 | 8 | 0 | 1 family, up to 8 people | 6 styles. Firewood per winter: about 25 (wiki "Housing") or about 30 (wiki "Tips") [Conf]. |
| **Stone House** | 10 | 24 | 40 | 10 | 1 family, up to 8 people | 6 styles. Uses about **1/3 less** firewood (wiki "Housing") or about 15 per winter, half that of wood (wiki "Tips") [Conf]. It pays for itself in about 5 years [Com]. GamePressure gives 16/8/10, a probable copy error from the wooden house, so it was discarded. |
| **Boarding House** | 150 | 100 | 45 (GamePressure gives 40) [Conf] | 0 | 5 families | The building burns as much firewood as a wooden house. Per family, it burns 20% of what a wooden house does and 30% of what a stone one does. It stores more fuel. It serves to house nomads and families waiting for a home of their own. |

Each family needs a house, and a new couple needs an **empty** house. The tutorial recommends planning 4 to 5 houses before the first winter in a Hard start.

### 4.3 Roads, bridges and tunnels (Roads and Bridges, F4)

| Element | Cost | Effect | Notes |
|---|---|---|---|
| Normal terrain | — | About 1 square per second at 1× | Random variation of 0% to −10%. When walking without working (idle, eating, warming up) the speed is about 15% lower. |
| **Dirt Road** | Free (labor only) | About **+17%** speed | The "Tips" page suggested 25%, an old estimate. |
| **Stone Road** | 1 stone per unit of length | About **+37%** speed | The stone is not recovered on removal. Since 1.0.2, a dirt road covered with a pending stone road reverts to dirt and has to be removed with labor. |
| **Wooden Bridge** | 4 logs + 1 stone per unit of length, 3 labor per unit | Crosses rivers | No documented length limit. It cannot enter a mountain. The "Golden Gate" achievement requires a bridge of 50 or more units. |
| **Stone Bridge** | [NC] | — | It was not confirmed whether a distinct stone bridge exists in the base game. The wiki only documents "Wooden Bridge/Bridges". |
| **Tunnel** | 4 stone per unit, 3 labor per unit | Dirt road speed | Crosses mountains. No documented length limit. |

Diagonal roads use twice the squares but shorten the route by about 41% [Com].

### 4.4 Storage, markets and trade (F5)

| Building | Labor | Logs | Stone | Iron | Workers | Size | Capacity | Radius |
|---|---|---|---|---|---|---|---|---|
| **Stock Pile** | [NC, free according to GamePressure] | 0 | 0 | 0 | 0 | 2×2 to 10×10 | 250 per square | — |
| **Storage Barn** | 60 | 48 | 16 | 0 | 0 | 5×6 | 6000 | — |
| **Market** | 100 | 58 | 62 | 40 | Up to **25 vendors** | [NC] | 10 000 | **90** (diameter) |
| **Trading Post** | [NC] | 82 | 80 | 40 | Workers ("traders") needed, exact number [NC] | [NC] | 20 000, then 60 000 (1.0.2) | — |

- **Storage Barn:** producers deliver their output to the nearest storehouse. The closer it is, the sooner they get back to work.
- **Market:**
  - Vendors bring goods from the storehouses to the market in carts of 500.
  - Citizens inside the radius prefer to restock at the market.
  - The market evens out food variety, which affects health.
  - The decorative well of the market does **not** put out fires.
  - It counts as a "happiness" building (shopping).
- **Trading Post:**
  - It has to be next to a **large river** connected to the main river. Small rivers and isolated lakes do not receive boats.
  - Workers carry goods from the storehouses to the post, according to the stock targets set by the player.
  - More posts means more visits.

### 4.5 Town services (Town Services, F6)

| Building | Labor | Logs | Stone | Iron | Workers | Capacity | Effect |
|---|---|---|---|---|---|---|---|
| **Well** | 80 | 4 | 40 | 0 | 0 | — | Water source for fighting fires. Citizens stop next to it (idle). The "Firefighter" achievement requires 20 wells. |
| **School House** | 80 | 50 | 16 | 16 | 1 teacher | 20 students | Education. GamePressure gives 82/80/40, a probable copy error from the Trading Post [Conf]. |
| **Hospital** | 150 | 52 | 78 | 32 (GamePressure gives 40) [Conf] | 1 physician | 30 patients | Cures diseases. Uses herbs, when available, to heal better. Quarantines the sick while it has a physician [Com]. |
| **Town Hall** | 160 | 63 (GamePressure gives 62) | 124 | 48 | 0 | — | Statistics, ledger and charts. Needed to receive nomads. |
| **Chapel** | 150 | 50 | 130 | 30 | 1 cleric | Happiness for up to 200 citizens | With enough chapels, everyone goes to church. Raises happiness "quickly". |
| **Cemetery** | 1 per unit of area | 0 | 1 per unit of area | 0 | 0 | Depends on the area | Flat terrain, 7 to 20 units per side. See section 8. |

**Herbalist** is in the resource production category. See 4.7.

### 4.6 Food production (Food Production, F7)

| Building | Labor | Logs | Stone | Iron | Workers | Size | Radius |
|---|---|---|---|---|---|---|---|
| **Crop Field** | 0 | 0 | 0 | 0 | Automatic by area (see table), adjustable | 4 to 15 per side | — |
| **Orchard** | [NC, probably free] | — | — | — | Automatic by area | Up to 15×15 | — |
| **Pasture** | [NC] | — | — | — | Herders, automatic by area | Up to 20×20 | — |
| **Fishing Dock** | 45 | 30 | 16 | 0 | Up to 4 (1 is enough) | [NC] | Water area inside the circle; numeric radius [NC] |
| **Hunting Cabin** | 45 | 54 | 12 | 0 | 4 (infobox) or 3 (text) [Conf] | [NC] | **67.5** (diameter) |
| **Gatherer's Hut** | 45 | 30 | 12 | 0 | 4 | [NC] | **60** (diameter) |

**Workers assigned by field area** [C, wiki "Crop Field"]:

| Area | Shape | Farmers | Squares per farmer |
|---|---|---|---|
| 16 | 4×4 or 2×8 | 1 | 16 |
| 56 | 4×14 or 7×8 | 1 | 56 |
| 60 | 4×15, 5×12 or 6×10 | 2 | 30 |
| 112 | 8×14 | 2 | 56 |
| 117 | 9×13 | 3 | 39 |
| 168 | 12×14 | 3 | 56 |
| 169 | 13×13 | 4 | 42.25 |
| 225 | 15×15 | 4 | 56.25 |

- Implicit rule: about 1 farmer for every 56 squares.
- Under optimal conditions (next to a barn and a house), one farmer serves 80–90 squares and produces about 600 food per year [C, wiki].
- Players suggest 2 farmers per 15×15 in mild climates and 3 in harsh ones [Com]. Another guide recommends 11×11 fields [Com].

**Workers assigned by orchard area** [C, wiki "Orchard"]:

| Area | Shape | Farmers |
|---|---|---|
| 16 | 4×4 | 1 |
| 72 | 6×12 or 8×9 | 1 |
| 75 | 5×15 | 2 |
| 144 | 12×12 | 2 |
| 150 | 10×15 | 3 |
| 225 | 15×15 | 3 |

- Trees are spaced 2 tiles apart in the north-south direction and 1 tile apart in the west-east direction.
- Example: a 15×13 orchard has 45 trees, whereas nine 5×4 orchards in a 15×12 area have 54.
- 15×4 is recommended over 4×15 because of the orientation [Com and wiki].

**Pastures: space per animal and capacity** [C, wiki "Pasture" and GamePressure]. Each animal needs 20 tiles (cow), 16 (sheep) or 6 (chicken).

| Area | Shape | Herders | Cows | Sheep | Chickens |
|---|---|---|---|---|---|
| 49 | 7×7 | 1 | 2 | 3 | 8 |
| 180 | 9×20 / 10×18 / 12×15 | 1 | 9 | 11 | 30 |
| 192 | 12×16 | 1 | 9 | 12 | 32 |
| 198 | 11×18 | 1 | 9 | 12 | 33 |
| 200 | 10×20 | 2 | 10 | 12 | 33 |
| 400 | 20×20 | 2 | 20 | 25 | 66 |

Only one type of animal can be kept per pasture.

### 4.7 Resource production and trades (Resource Production, F8)

| Building | Labor | Logs | Stone | Iron | Workers | Radius | Function |
|---|---|---|---|---|---|---|---|
| **Wood Cutter** | 45 | 24 | 8 | 0 | **1** | — | 1 log → 3 firewood (uneducated) or 4 (educated). |
| **Forester Lodge** | 45 | 32 | 12 | 0 | 4 | **61** (diameter) | Plants and fells trees. Modes: plant, fell or both. Since 1.0.2 it does not fell orchards. Newly planted trees can only be felled after "a few years". |
| **Herbalist** | 45 | 30 | 12 | 0 | 2 | **62** (diameter) | Gathers herbs in the forest. Output depends on the **density of mature trees**, not on age. |
| **Blacksmith** | 90 | 55 | 32 | 32 | 1 | — | See recipes below. |
| **Tailor** | 80 | 32 | 48 | 16 (GamePressure gives 18) [Conf] | 1 | — | See recipes below. |
| **Tavern** | 90 | 52 | 12 | 20 | 1 brewer | — | See recipes below. It is also a happiness building (entertainment). |
| **Mine** | 100 | 48 | 68 | 0 | Up to **30** miners, no diminishing returns | — | Iron or coal. Next to mountains. |
| **Quarry** | 100 | 80 | 40 | 0 | Up to **30** stonecutters (infobox). The text says "15 by default" [Conf] | — | Stone. |

**Herbalist notes:**
- Herbs only appear under fully grown trees and in older natural forest. Trees planted by the forester have no herbs ("Forest" page) [Conf with "Tips", which says they work under any mature tree].

**Blacksmith recipes:**
- Iron tool: 1 iron + 1 log.
- Steel tool: 1 iron + 1 log + 1 coal.
- Produces 1 tool per cycle (uneducated) or 2 (educated).
- Steel production stops if firewood is scarce, because citizens burn coal for heating.
- There is a rare risk of death by burns.

**Tailor recipes:**
- Hide Coat: 2 leather.
- Wool Coat: 2 wool.
- Warm Coat: 2 leather + 2 wool.
- Produces 1 coat per cycle (uneducated) or 2 (educated).

**Tavern recipes:** each batch produces **10 ale** from:
- 100 wheat, or
- 60 berries, or
- 30 of an orchard fruit (apple, cherry, plum, pear or peach).

Having more variety of drinks raises happiness more [Com, GamePressure].

**Mine notes:**
- Educated: 2 iron or 4 coal per cycle. Uneducated: 1 iron or 3 coal.
- With tools, the miner produces about 5× faster.
- The infobox states "max production 3500 iron / 7000 coal". Most likely this is the total capacity of the deposit before it is exhausted [NC as to the interpretation].
- Removing the mine leaves a hole, and the terrain is unusable forever.

**Quarry notes:**
- The stone runs out.
- Removing the quarry leaves a hole, and the terrain is unusable forever.

**Manual gathering** (buttons of the removal and gathering menu, F9) [C, wiki]:
- Adult tree: 2 logs (uneducated) or 3 (educated). Partially grown trees give less.
- Loose stone: 2 stone per rock tile.
- Surface iron deposit: 2 iron.

These surface resources run out. After that, only mines and quarries produce them.

### 4.8 Removal and destruction (F9)

Tools for:
- felling trees;
- gathering stone and iron;
- clearing;
- demolishing buildings;
- cancelling or recovering ("reclaim").

Since 1.0.2, "cancel removal" and "reclaim" no longer restore damaged buildings.

---

## 5. Economy and logistics

### 5.1 Movement of goods

**Principle.** There is no automatic transport. **Everything is carried by citizens on foot**: 100 weight per trip, and 500 for vendors and traders with a wheelbarrow.

**Typical chain:**
1. The producer (for example, the hunter) takes the output to the nearest suitable storehouse (barn or pile).
2. Laborers redistribute materials to construction sites and workshops.
3. Vendors take goods from the storehouses to the market.
4. Citizens carry food and firewood home from the market (if the house is within the radius) or from the nearest storehouse.

**Design consequences:**
- The location of the storehouses dominates productivity. The wiki says a producer near a barn "returns to work faster".
- Good practice is to spread barns and piles next to houses and workshops.
- The blacksmith's efficiency explicitly depends on the distance to the nearest pile and barn.

**Pathfinding [C, banished-wiki technical article "Pathfinding"].**
- The game uses **A\*** for movement.
- It also uses a **flood-fill accessibility map** to quickly know whether two points are connected. This map is recalculated when buildings or bridges change.
- Path costs, from cheapest to most expensive: roads, open terrain, field and pile areas, trees and rocks.
- Water and buildings are impassable.
- The author mentions about 350 lines of C++ for this system.
- There is a "Paths" tool (F2, then 7) to visualise routes.

### 5.2 Market

The market is a centralised depot with a radius of 90 (diameter) and up to 25 vendors.
- More vendors means more flow of goods from the storehouse to the market.
- Inside the radius, citizens prefer to restock at the market: food, firewood, clothing, tools, herbs and ale.
- Health effect [Com, worldofbanished]: a barn that only has a few types of food leaves the citizens who depend on it with less health. The market aggregates all types and evens out health. Citizens outside any market radius can drop to 1–2 hearts even in a "5-heart" town.

### 5.3 Trading post and traders

**Arrival.**
- Traders arrive by **boat**, along the large river.
- Frequency: "every year or two" (GamePressure). Another estimate is about 1 visit per year per post [Com].
- Each post has its own timer, so more posts means more visits [Com].
- The boat stays about **one season (3 months)** [Com].
- A blue icon in the bottom-right corner announces the arrival.

**Trader types** (5, according to a Steam guide and the GOG forum) [Com]:

| Trader | Sells | Buys |
|---|---|---|
| Food | Food | "Everything". Buys pile goods (raw materials) at a reduced price. |
| Goods / Resource | Ale, coats, fuel, iron, logs, stone, textiles, tools (and coal) | The same |
| General | Everything except seeds and livestock | "Everything" |
| Seed | Seeds | Coats, fuel, iron, logs, stone, textiles, tools. **Does not accept food.** |
| Livestock | Cows, sheep, chickens | Same as seed. **Does not accept food.** |

Only the General and Food traders accept food as payment.

**Post interface** (4 tabs, according to GamePressure):
1. **Post storage.** The player sets how much of each resource the workers should bring to the post. Targets can go up to 9999.
2. **Trade.** The trader's goods on the left and the player's on the right. Value has to balance, and there is a warning if the player is overpaying. The **Dismiss** button sends the trader away.
3. **Auto-buy.** Bulk buying done automatically, on the trader's arrival or departure.
4. **Orders.** Asks the trader for an item that they bring on that trader's **next visit**. The order costs +25% (truncated). Since 1.0.4, the UI expands automatically for orders.

**Risks and other effects.**
- Traders can bring **diseases**, less likely than nomads do [Com].
- Structures in the water (the post itself, bridges) reduce fishing in the area [Com].
- The Trading Post counts as a happiness building (shopping).

**Trade-related achievements:** Trader (50 000 goods traded), Master Trader (100 000), Isolationist (300 inhabitants without a trading post) and Exports (500 ale, 300 steel tools and 200 Warm Coats at the post).

### 5.4 Reference production and consumption

All these values are from the community and unverified: they come from the banished-wiki "Tips" page, which warns that they are estimates.

| Source | Production per year |
|---|---|
| **Consumption of one citizen** (including children) | About 100 food |
| Well-placed fishing dock | 500–600 per fisherman. About 2400 with 4 workers. |
| Optimal gatherer | About 750 per person. About 3000 per hut of 4. The same page also says "up to 3000 per season" [Conf]. |
| Hunter | About 1200 per cabin (3 workers). Limited to **1 kill every 2 months per cabin** [C, wiki]. |
| Hunting + gathering + herbalist combination | About 4200 |
| 15×15 field | About 1200 (4 workers). In optimal conditions, about 600 per farmer [C, wiki "Crop Field"]. |
| Pasture | About 1000 (2 workers). Table values with 4 workers: chickens 3634, sheep 4580, cows 3880. |
| First farm harvest | 2–4 years after planting (wiki "Food"). Includes the time to obtain seeds and prepare the field. |

---

## 6. Agriculture

### 6.1 Fields (Crop Fields)

**Seeds.**
- They unlock the crop type and are **not consumed**.
- On Easy and Medium difficulty, some come at the start (they depend on the seed). On Hard there are none.
- The rest are bought from the seed trader or the general trader for 2500 each.

**Yearly cycle:**
1. Planting starts at the **beginning of spring**. You cannot plant before spring.
2. Crops grow during spring and summer.
3. Harvesting is done in **late summer and autumn**. Farm work "starts in early spring and ends in late autumn" (GamePressure).
4. In winter there is no farming, and the farmers become laborers.

**Early harvest.** There is a button to harvest ahead of time if the farmers cannot finish before winter, but the yield is lower. In a blight, you should harvest immediately to save part of the food.

**Frost and temperature** [C, wiki "Weather"]:
- The weather is partly random. It can be above about 65–69 °F until the end of autumn, and there can be sub-zero cold snaps until mid-spring.
- A seedling planted at too low a temperature **freezes and reduces the yield**.
- An early frost in late autumn **kills unharvested crops**.

**Differences between crops** [C and Com]:
- **Beans:** grow faster, reach about 100% in summer and are harvested in early autumn. They have the highest yield [Com].
- **Squash:** very cold-hardy. It survives down to about −2 °C or the late-autumn frost, but is not immune.
- **Cabbage:** benefits from early warmth that lasts until mid-autumn [Com].
- **Pumpkin:** grows more slowly [Com].
- The numeric growth time of each crop was not found [NC].

**Recommended strategy.** Growing several types protects against cold snaps and blights.

**Soil and rotation.**
- Soil degradation is **not implemented** (confirmed by the developer, according to the wiki).
- There is no crop rotation as a mechanic either.
- **However**, replanting the same crop in the same place **greatly increases the probability of a blight** [C, wiki "Infestation"].

### 6.2 Orchards

- 8 trees: apple, cherry, chestnut, pear, pecan, peach, plum and walnut.
- About **4 years** until they bear fruit.
- Older trees produce more, but eventually die and have to be replanted (the farmers do it).
- They are subject to blights.
- **Warning:** the circle of a woodcutter or forester that covers an orchard can fell the trees. Version 1.0.2 fixed this for foresters.
- The 3 nuts (chestnut, pecan, walnut) count as protein. The rest count as fruit.

### 6.3 Livestock (Pastures)

**Animals and products:**

| Animal | Products | Price (random / order) |
|---|---|---|
| Cow | Beef + leather | 800 / 1000 |
| Sheep | Mutton + wool | 600 / 750 |
| Chicken | Eggs + chicken meat | 400 / 500 |

**Obtaining.** On Medium and Hard difficulty, livestock can only be obtained at the Trading Post. On Easy you start with a herd.

**Reproduction and management:**
- The herd grows up to the capacity of the pasture.
- Herders slaughter the surplus and collect the products (eggs and wool continuously).
- The numeric breeding rate was not found [NC].

**Splitting a herd (Split):**
- Requires at least 10 animals, or more than 10 according to another source [Conf].
- Requires another pasture with space.
- Version 1.0.3 fixed a bug where splitting or emptying herds overcrowded small pastures.

**Emptying or slaughtering.** Setting the animal counter to 0 makes the herder slaughter the herd [Com].

**Livestock disease.** It is a "disaster" (can be turned off). It is recommended to move the animals to another pasture and isolate them [GamePressure].

**"Livestock" achievement:** 60 cows, 75 sheep and 180 chickens.

### 6.4 Forests, gathering, hunting and fishing

**Trees:**
- A tree takes **2 years** to grow to its maximum size (wiki "Tree"). Another wiki page says "a few years" before it can be felled.
- They spawn naturally next to mature trees and eventually fall from old age.
- It is recommended to put the forester back in "plant" mode every 5–10 years [Com].

**Gatherer:**
- Gathers berries, mushrooms, roots and onions.
- Output depends on the **density of mature trees** within the radius, not on age. Saplings do not count.

**Hunting:**
- Deer live in the forest and avoid populated areas, so the cabin should be far from the town [Com].
- Each kill gives venison and leather.
- The limit is 1 kill every 2 months per cabin, so 2 hunters per cabin are enough [Com].
- **[Conf]** The "Food" page says deer are finite and that overhunting wipes them out. The "Deer" page says overhunting does not occur.
- Deer that enter fields and orchards are cosmetic.

**Fishing:**
- Works all year round.
- The yield increases with the number of water tiles in the circle and with the type of water: stream (worst), river, lake (best).
- Other docks, trading posts and bridges in the area reduce output.
- Overlapping areas can deplete the fish ("extinction").

---

## 7. Seasons and weather

### 7.1 Calendar

The year has **12 season-months**:

| Season | Months |
|---|---|
| Spring | Early Spring, Spring, Late Spring |
| Summer | Early Summer, Summer, Late Summer |
| Autumn | Early Autumn, Autumn, Late Autumn |
| Winter | Early Winter, Winter, Late Winter |

The new year starts after Late Winter.

**Duration.** The wiki says that at 10× a year lasts about 10 minutes without pauses [C, wiki, but with medium confidence: the value at 1× was not confirmed].

**Available speeds:** pause, 1×, 2×, 5× and 10×.

### 7.2 Characteristics of the seasons [C, wiki "Seasons"]

- **Spring:** planting. It can still snow until "Spring" and there can be frost until mid-spring. Hypothermia stops occurring.
- **Summer:** food reserves are at their **minimum**, especially in late summer. It is the season of highest starvation risk. There can be "dry summers" (not a disaster).
- **Autumn:** harvests, the "easiest" season. An early frost in Late Autumn kills unharvested crops and prolongs the winter.
- **Winter:**
  - There is no farming and food goes down.
  - There is a risk of freezing, which demands firewood, reserves and houses.
  - Clothing helps outdoors, but without a heated house citizens end up freezing.
  - There can be "harsh winters" (not a disaster).
  - Workers limit long trips (1.0.2).

### 7.3 Temperature, warmth and fuel

**Temperature.** The game shows the temperature (in °F by default). The hypothermia threshold is **45 °F** [C].

**Climate.** The chosen climate (Mild, Fair, Harsh) shifts the temperatures and the duration of the cold [NC as to the values].

**Firewood per house and per winter [Conf]:**
- Wooden house: about 25–30.
- Stone house: about 15–20 (between half and 1/3 less).
- Boarding house: the same as a wooden house for the whole building.

**Coal.** It is also a household fuel. Citizens burn coal when firewood runs out, which can block steel production.

**Warmth of clothing:**
- Hide Coat and Wool Coat: "Fair".
- Warm Coat: "Excellent".
- "Ragged" clothing: less protection.
- The numeric values (extra time in the cold) were not found [NC].

**Weather.** Includes rain, snow and tornadoes.

---

## 8. Health, happiness, disease and death

### 8.1 Health (hearts)

**Diet.** There are 4 food groups: protein, grain, vegetables and fruit. To have **5 hearts**, the citizen needs to eat regularly from all 4 groups [strong Com; a Steam guide and the worldofbanished forum agree].
- Having several foods from the **same** group probably does not add up ("counts as 1") [Com].
- Intermittent lack of a group lowers health.

**Herbs.**
- They compensate for the lack of food groups.
- A citizen with low health goes to the herbalist (which has to be **staffed**) if they can get an herb from a storehouse. They recover 0.5 heart (uneducated herbalist) or 1 heart (educated).
- Herb consumption goes down as the diet improves.

**Hospital and physician.** They reduce the spread of diseases and the probability of death, and cure diseases. They use herbs to heal better.

**Other factors that lower health:** cold, hunger and disease.

**Effect of health.**
- High health increases **resistance to outbreaks**: unhealthy citizens raise the probability of disease.
- Low health causes more idling and more death from disease.

**"Healthy" achievement:** 10 years of full health with 100 or more inhabitants.

### 8.2 Happiness (stars)

**Factors** (developer's list in the devlog of 18/07/2013, prior to release, plus the wiki).

What is confirmed by the wiki ("Citizens"): markets, wells, taverns, trading posts, cemeteries and chapels raise happiness; mines and quarries near houses lower it; births and marriages raise it; deaths, disease, hunger and cold lower it.

Two parts of the table below are **[inferred]**:
- The association of buildings with categories (for example, well = safety, tavern = entertainment). The devlog lists the categories, but does not assign buildings to each.
- The direction of effect of several devlog factors (job changes, work time, construction near home, distance to work). The devlog lists them without saying whether they raise or lower happiness.

| Raises | Lowers |
|---|---|
| Getting married | Death of a family member. Lasts "a few years" and depends on the cause. It is mitigated by a cemetery with room. |
| Having children (births) | Disease, hunger, cold |
| Better clothing | Frequent job changes |
| Food variety (slight effect [Com]) | Long working hours and a house far from work |
| "Entertainment" (tavern, ale), "spirituality" (chapel, cemetery), "shopping" (market, trading post), "safety" (well), "health" buildings | "Eye sore" buildings near houses: **mines and quarries** |
| Availability of goods | New construction near the house |
| House type and location | Disasters |
| Visiting or living near service buildings | — |

**Details:**
- Some factors count by **proximity** and others by **visit** (devlog).
- **Ale:** consuming it raises happiness.
- **Chapel:** gives happiness to up to 200 citizens each.
- **Cemetery:** living near a cemetery raises happiness (wiki "Citizens"). If there is no burial space when someone dies, the family is sadder for a while and recovers after a few years.
- **Effect on production.** Low happiness means more idleness and lower output. The exact values were not found [NC].
- **"Smiles all Around" achievement:** 10 years of full happiness with 100 or more inhabitants.

**Design note.** The developer rebalanced the system in 2013 because "happiness was too low until the town was very mature". The goal became for small towns to start out relatively happy.

### 8.3 Diseases and epidemics

**Origin:**
- Spontaneous: a disease can always arise.
- The probability rises with **unhealthy citizens**, with the **Trading Post** (traders) and above all with **nomads** ("significantly raises the risk", wiki).

**Spread.** By **proximity** between citizens and depending on each one's health.
- The sick who walk around the town (to their home or to the hospital) infect others along the way.
- Player recommendations: hospitals on the outskirts and several hospitals to shorten distances.

**Treatment:**
- The hospital (30 places, 1 physician) quarantines the sick and cures them, more effectively with herbs.
- Herbalists do **not** cure epidemics; they only improve health, which reduces the probability of an outbreak [Com].
- A citizen normally does not catch the same disease again in the same outbreak, but may catch it in a later outbreak [Com].

**Identified diseases** [Com: a player's list, citing a 2015 YouTube video. The parameters seem to come from game data files, but are not officially confirmed. The wiki only names influenza and plague]:

| # | Disease | Probability of death | Time between transmissions | Infection radius | "Chance of acquiring" (weight) |
|---|---|---|---|---|---|
| 1 | Plague | 1 in 3 | 0.85 | 12 | 1 |
| 2 | Cholera | 1 in 4 | 0.9 | 12 | 5 |
| 3 | Smallpox | 1 in 5 | 0.85 | 8 | 50 |
| 4 | Tuberculosis | 1 in 8 | 0.8 | 8 | 20 |
| 5 | Measles | 1 in 10 | 0.75 | 8 | 30 |
| 6 | Typhus | 1 in 12 | 0.75 | 8 | 40 |
| 7 | Scarlet fever | 1 in 15 | 0.7 | 8 | 50 |
| 8 | Yellow fever | 1 in 20 | 0.65 | 8 | 60 |
| 9 | Dysentery | 1 in 25 | 0.55 | 8 | 80 |
| 10 | Mumps | 1 in 35 | 0.5 | 8 | 90 |
| 11 | Influenza | 1 in 50 | 0.6 | 8 | 100 |
| 12 | Diphtheria | 1 in 80 | 0.55 | 8 | 80 |

Tuberculosis is reported to spread very quickly [Com].

### 8.4 Starvation

- With insufficient food, citizens first "desire" food, with the fork-and-knife icon over the citizen or the house. If the situation does not improve, they die.
- Hunger reduces happiness and health.
- In 1.0.2, an infinite loop of hungry or cold citizens stuck on the same task was fixed.

### 8.5 Freezing (hypothermia)

Below 45 °F, without reaching a house with fuel, the citizen risks dying. Clothing only extends the time. See 2.3 and 7.3.

### 8.6 Cemetery and gravestones

- **Cost:** 1 labor and 1 stone per unit of area. It has to be on flat terrain, 7 to 20 units per side.
- **Effect:** if there is room at the time of death, it reduces the family's loss of happiness. Living nearby also helps.
- **Gravestone decay:**
  - In version 1.0 they decayed in 13–17 years.
  - In **1.0.2** they started decaying in **4–6 years**, and existing gravestones were left with half the time.
  - The wiki says "approximately one generation".
- **Demolition:** destroying the cemetery removes the walls, but not the gravestones.
- **"Tombstone" achievement:** 400 graves.

---

## 9. Disasters

The "Disasters" toggle only affects the items marked as disasters.

| Event | Disaster? | Mechanics |
|---|---|---|
| **Fire** | Yes | Starts in houses, barns, markets, tailors and blacksmiths. There are reports of fire even in empty houses. See rules below. |
| **Tornado** | Yes | Destroys vegetation, buildings and citizens in its path, leaving a "trail of destruction". Numeric frequency [NC]. |
| **Crop blight** (infestation/blight) | Yes | Destroys the **whole** harvest of the field or orchard. It spreads to neighbouring fields with the **same** crop. The probability rises when the same crop is repeated in the same place. Mitigation: alternate crops and separate identical fields. Reaction: harvest immediately. |
| **Livestock disease** | Yes | Isolate the herd in another pasture. |
| Epidemics among citizens | No | See 8.3. |
| Starvation, hypothermia | No | — |
| Harsh winters, dry summers | No | — |
| Work accidents | No | Mine collapses, drowning, forge burns, falls, etc. |

**Fire rules:**

- **Jumping between buildings.** Fire jumps between buildings up to about 4–5 tiles, so larger spacing reduces the risk.
- **Spreading.** It is more likely when the building is surrounded by fire on several sides. Wood burns more easily than stone, which is well supported for houses.
- **Buildings that probably do not burn:** piles, fields, orchards and pastures.
- **Firefighting:** citizens carry water from wells and from nearby rivers or lakes. Since 1.0.2:
  - firefighters run at high speed;
  - anyone working nearby stops what they are doing to help;
  - non-workers also fight fires;
  - up to **50 citizens** can fight the same fire;
  - only disease, cold or hunger take them out of the fight;
  - water is sought **only near the fire**, so fires in the interior need wells;
  - carrying enough water reduces the probability of spreading;
  - the burning building gets high priority.
- **Manual priority.** The "Increase Priority" tool can mark the burning building or the well.
- **"Firefighter" achievement:** 20 wells.

---

## 10. Nomads, population growth, Town Hall and achievements

### 10.1 Nomads

- **Requirement:** a **Town Hall** is needed. The Trading Post is also mentioned in the 2012 devlog as a means of deciding on immigrants, but in the released game this is done at the Town Hall.
- **Arrival:** groups appear periodically and wait in front of the Town Hall. The player accepts or refuses in the "Nomads" tab.
- **Group size:** about **10–30% of the current population** [C, wiki]. GamePressure says "at most 30%". After a refusal, the next group tends to be smaller.
- **Nomad profile:**
  - they arrive happy;
  - **uneducated** and **without tools**;
  - with "Fair" or "Ragged" clothing;
  - with a high risk of bringing **diseases**.
- **Recommendations:** have a hospital before accepting, and have enough food and houses. A boarding house serves as temporary lodging.
- **"Immigrants" achievement:** 200 nomads in a single town.

### 10.2 Population growth

- Growth comes from **births** (they require empty houses and good conditions, see 2.2) and from **nomads**.
- Typical risks:
  - synchronised ageing ("death waves");
  - growing too fast for the available food and firewood;
  - growing too slowly and the town dying of old age.
- The main difficulty of the game is **demographic and logistical**, not monetary. Critics praised the absence of money.

### 10.3 Town Hall: statistics

- Cost: 160 labor, 63 logs, 124 stone, 48 iron. Needs no workers.
- It unlocks records and a ledger with time series of **1, 2, 5, 10, 25, 50 and 100 years**:
  - population (adults, students, children);
  - resource and food reserves;
  - production;
  - current state (jobs, health, happiness, education, food production).
- It also has the nomads panel and the trade panel (animals and crops bought).
- It shows families and houses.
- Version 1.0.5 added textiles to the Town Hall UI and charts.

### 10.4 Achievements (summary)

The wiki list dates from 2013. Achievements are progression guides and have no effect on the game.

- **Population:**
  - Settlement, Village, Town: 300, 600 and 900 inhabitants.
  - Immigrants: 200 nomads.
  - Established: 300 inhabitants after 100 years.
  - Tenure: 500 inhabitants after 200 years.
  - Uneducated: 300 inhabitants without schools.
  - Isolationist: 300 inhabitants without a trading post.
  - One with Nature: 400 inhabitants without fields, orchards or pastures.
- **Well-being:** Healthy and Smiles all Around: 10 years of full health or happiness with 100 or more inhabitants.
- **Trade:** Trader (50 000), Master Trader (100 000), Exports.
- **Food:**
  - Farmer: 3 types of livestock, 8 field seeds and 8 orchard seeds.
  - Foodie: 2000 food from each source in one year.
  - Food Variety: 8 crops and 8 trees in one year.
  - Livestock: 60 cows, 75 sheep, 180 chickens.
- **Construction:**
  - Builder: one of each building.
  - Master Builder: 3 churches, 5 boarding houses, 4 markets, 5 hospitals, 2 trading posts, 6 taverns and a town hall.
  - Built from Stone: 100 stone houses.
  - Golden Gate: a bridge of 50 or more.
  - Highwaymen: 2000 tiles of stone road.
  - Firefighter: 20 wells.
- **Resources:**
  - Smelter: 10 000 iron in 100 years.
  - Stonework: 10 000 stone in 100 years.
  - Lumberjack: 50 000 logs in 100 years.
  - Ready for Anything: simultaneous stock of 2000 firewood, 2000 logs, 500 stone, 500 iron, 200 tools, 200 coats and 30 000 food.
- **Workforce:**
  - Jack of all Trades: all professions filled for 5 years, with 200 or more inhabitants.
  - Mason and Miner: 2 quarries or mines with 30 workers for 3 years.
  - Blacksmith: 200 or more adults with steel tools for 4 years.
  - Educated: 200 educated adults for 4 years.
  - Stylish: 200 or more with Warm Coats for 4 years.
  - Mountain Men: 50 people for 20 years on a small, mountainous map with a harsh climate.
  - Tombstone: 400 graves.

---

## 11. Controls, interface and terrain

### 11.1 Controls (default) [C, wiki "Controls"]

**Camera:**
- W, A, S, D: move.
- Q, E: rotate.
- PgUp, PgDn: pitch.

**Construction:**
- R, T: rotate the building footprint.
- F: cycle the house designs.

**Time:**
- 1: slow down.
- 2: pause.
- 3: resume.
- 4: speed up.
- Speeds: 1×, 2×, 5×, 10×.

**Toolbar menus** (bottom-right corner):

| Key | Menu |
|---|---|
| F1 | Simulation Speed |
| F2 | Tools & Reports |
| F3 | Homes & Housing |
| F4 | Roads & Bridges |
| F5 | Storage, Markets & Trade |
| F6 | Town Services |
| F7 | Food Production |
| F8 | Resource Production |
| F9 | Removal & Destruction |
| Esc | Options |

**Tools & Reports** (keys 1–0 inside the F2 menu):
1. Town statistics.
2. Event log.
3. Overhead map.
4. Profession assignment.
5. Resource limits.
6. Priority.
7. Paths.
8. Saved camera positions.
9. Town Hall panel.
10. Help.

**Mouse.** Since 1.0.2 there are configurable mouse actions, with up to 8 buttons.

### 11.2 Interface overview

**Status bar.** Shows the resource summary: population, food, firewood, logs, stone, iron, tools, clothing, etc. Since 1.0.5 it also includes textiles.

**Building panels.** They show the workers (current and maximum), the output, the stock and buttons to:
- pause or resume;
- set priority;
- choose production (at the blacksmith, tailor, forester and tavern);
- split or empty the herd (pastures);
- early harvest (fields).

**Other elements:**
- **Citizen panel:** see 2.3.
- **Notifications:** arrival of traders and nomads, deaths, disease, disasters and hunger and cold alerts.
- **Icon scale:** since 1.0.3, the scale of the status icons is configurable.
- **Status icons:** appear over buildings (no workers, no raw materials, switched off, paused, limit reached, no firewood) and over people (cold, hungry, no tool, sick, profession without a workplace) [Com, except for the existence of the pause icon, C]. List and sources in doc 11.
- **Windows:** are draggable.
- **Goals:** can be turned off (FAQ).
- **Modes:** there is no campaign or multiplayer. There are tutorials: Getting Started, Survival, Food Production and Trade.

### 11.3 Terrain and terraforming

- The terrain is procedurally generated from the seed: mountains, valleys, rivers (large and small), lakes and forests.
- **There is no documented terraforming.**
- **Rivers:** can only be crossed with bridges.
- **Mountains:** are crossed with tunnels. Bridges cannot enter a mountain.
- **Placement zones:** mines next to slopes and mountains; quarries in areas with stone; trading posts only on a large river; fishing docks next to water; cemeteries only on flat terrain.
- **Permanent changes:** removing a mine or quarry leaves a hole that makes the terrain unusable forever.
- **Land clearing:** trees, stones and iron at the construction site are removed by the laborers and become resources.
- **Planned and unimplemented features:** fences, walls and trees planted manually by the player ("List of planned features" page).
- **Water and thirst system:** it was considered in the 2013 devlog (watering, well yield, irrigation ditches) and **was not implemented**.

---

## 12. Version history, mod kit and mods

### 12.1 Versions

| Version | Date | Main changes |
|---|---|---|
| **1.0** | 18 Feb 2014 | Release (Windows). Release date announced on 9 Jan 2014; the game had been publicised in the devlog since 2012. Developed solo since August 2011, with over 5500 hours of work. |
| **1.0.1** | early 2014 | Fix for a crash when saving. Fix for a music player crash. Fix for a crash on cards without depth textures. Command-line switches /dx9, /dx11 and /windowed. |
| **1.0.2** | beta on 30 Apr 2014; final release approx. May 2014 [NC] | **Major balance overhaul**: firefighting (see section 9) and feeding and warming behaviour (see 2.4). Gravestones decay in 4–6 years instead of 13–17. **Trading Post goes to 60 000** capacity. Fix for auto-buy overcrowding posts. Foresters stop felling orchards. Builders stop taking the long way round on bridges and tunnels. Road fixes (removal, dirt and stone). Disasters turned off in the tutorials. Graphical launcher, refresh rate and graphics adapter selection. CRC verification of saves. Temporary files when saving. |
| **1.0.3** | 20 Jun 2014 | Fix for a crash with overlapping buildings. Fix for splitting and emptying herds. Status icon scale. Fix for random unassignment of workers in large towns and for the pause when reassigning professions. Fix for overlapping tunnels. Fix for an infinite loop in the paths tool. Citizens without a workplace go back to doing any task on the map. |
| **1.0.4** | 4 Nov 2014 | **First official version with mod support** and public Steam Workshop. More memory for saves. Trade UI expands automatically for orders. Fixes for mods (references and unloading) and for tutorials. Mod kit build 141103. |
| **1.0.5** | 19–20 May 2016 (betas since Oct/Dec 2015) | Text in UTF-8. 1 GB of memory for mods. HLSL shaders replaced by the in-house SRSL language. Non-SIMD math library and internal OpenGL support (not included in the PC release). **"Textile" resource limit** and configurable limits for fields, fishing, foresters, hunters, orchards, pastures and by-products. Textiles in the status bar, in the limits and in the Town Hall. Dedicated GPU by default on laptops. Several fixes. |
| **1.0.6** | 23 May 2016 | Fix for a Town Hall crash with 1.0.4 translation mods. Fix for orchards and pastures dropping items outside their bounds. A user reports that the same seed generates a different map compared with 1.0.4 [Com]. |
| **1.0.7** | betas in Feb, Mar and Jun 2017; final on 14 Sep 2017 (GOG) | 10 flags and resource limits for mods (Custom0..9), visible in the status bar, in the limits and in the Town Hall. New memory allocator with no hard ceiling. Documentation of limits and a sample mod. On GOG: cloud saves and Galaxy overlay. Fixes for modders. |

**Conclusion.** In the changelogs consulted, no version adds buildings to the base game. The lists consulted are not all complete: the 1.0.2 notes were read up to about 100 000 of 131 000 characters, the 1.0.4 post only lists changes since the beta and the 1.0.1 source is a wiki stub. The new content came from mods. The developer announced a new project in September 2018, and the last devlog post ("Code Rot") is from April 2022.

### 12.2 Mod kit and mods (brief)

**Mod kit.**
- It was announced in July 2014 and released with 1.0.4 in November 2014.
- It allows adding buildings, professions, crops, animals and resources, and changing the game's balance.
- It includes an ExternalList that references all the altered resources and a readme.html with the documentation.
- It was updated with versions 1.0.5 and 1.0.7.

**Popular mods** (authors and details not verified in this research):
- **Colonial Charter (CC)**, with the "CC: New Frontier" variant: dozens of professions, crops, terrains and starting conditions. It is one of the most complete mods.
- **Mega Mod**: a compilation of many community mods in a single package.
- **"One year is one year"**: changes the ageing pace.
- Mods for larger maps and new terrains: swamp, caldera, plain, big lake, flooded plain, "Waterworld".

---

## 13. Gaps for the reimplementation

The parameters below were not confirmed by accessible sources. The team will have to define them, ideally through in-game tests or with the mod kit files:

- Dimensions of the Small, Medium and Large maps.
- Temperature curves per climate.
- Exact duration of a month at 1×.
- Fertility and livestock breeding rates.
- Growth time of each crop and its cold tolerance.
- Durability of tools and clothing.
- Warmth gain of clothing.
- Happiness and health formulas.
- Frequency of tornadoes, fires and blights.
- Maximum age or old-age death curve.
- Service radius of the school, hospital and chapel.
- Number of workers at the Trading Post.
- Dimensions of buildings other than the Storage Barn (5×6).

---

## Sources

### Pages actually consulted

**banished-wiki.com:**
- https://banished-wiki.com/wiki/Storage_Barn
- https://banished-wiki.com/w/api.php (queries `action=query&prop=revisions` and `list=allpages`). Pages read: Wooden House, Stone House, Boarding House, Housing, Stock Pile/Storage Yard, Market, Trading post (missing page), Well, School House/Education, Hospital, Town Hall, Chapel, Cemetery/Tombstone, Crop Field, Orchard, Pasture, Fishing Dock, Hunting Cabin, Gatherer's Hut, Forester Lodge/Foresting, Wood Cutter, Herbalist, Mine, Quarry, Blacksmith (Building), Tailor (Building), Tavern, Bridges, Road, Tunnel, Citizens (Citizen/Happiness/Health), Disease/Sickness, Seasons, Weather, Fire, Tornado, Disasters, Nomad, Food, Version history, Livestock, Crop/Pest/Infestation, Seeds, Tools, Clothing, Alcohol/Ale, Herbs, Weight, Starvation, Hypothermia, Achievements, Controls, Tutorials/Getting Started Guide, Tutorials/First Year on Hard Difficulty, Tutorials/Tips, Professions, Currency/Trade, Pathfinding, Builder, Vendor, Laborer, Death, Fishing, Hunting/Deer, Farming/Agriculture, Iron, Coal, Stone, Firewood, Log, Leather, Wool, Resources, Gatherer, FAQ, Map Seeds, Physician, Tree, Forest, River, List of planned features.

**Shining Rock Software:**
- https://shiningrocksoftware.com/
- https://shiningrocksoftware.com/2012-11-15-trade/
- https://shiningrocksoftware.com/2013-07-18-tweaks-changes-and-balance/
- https://shiningrocksoftware.com/2014-04-30-want-to-help-test/ (1.0.2 notes)
- https://shiningrocksoftware.com/2014-06-20-banished-1-0-3/
- https://shiningrocksoftware.com/2014-11-04-release-1-0-4/
- https://shiningrocksoftware.com/2017-02-13-1-0-7-beta/

**Other references:**
- https://gog.com/forum/banished/changelog (1.0.5, 1.0.6, 1.0.7)
- https://en.wikipedia.org/wiki/Banished_(video_game)

**GamePressure:**
- https://www.gamepressure.com/banished/buildings/z56087
- https://www.gamepressure.com/banished/storing-and-trading/zf608a
- https://www.gamepressure.com/banished/public-services/z0608b
- https://www.gamepressure.com/banished/production-of-resources/z2608d
- https://www.gamepressure.com/banished/houses-and-housing/z66088
- https://www.gamepressure.com/banished/trade/z46086
- https://www.gamepressure.com/banished/breeding-animals/z26093
- https://www.gamepressure.com/banished/crops/z46095
- https://www.gamepressure.com/banished/orchards/z36094
- https://www.gamepressure.com/banished/starting-the-game-basic-gameplay/zf6081
- https://www.gamepressure.com/banished/basic-gameplay/ze6080
- https://www.gamepressure.com/banished/interface/z06082
- https://www.gamepressure.com/banished/assigning-professions/z16083
- https://www.gamepressure.com/banished/setting-resource-limits/z26084
- https://www.gamepressure.com/banished/nomads/z36085

**Community guides and forums:**
- https://steamah.com/banished-trader-guide/
- https://worldofbanished.com/index.php?topic=1026.0
- https://steamcommunity.com/sharedfiles/filedetails/?id=2733784352 (guide "The Essentialest of Food Guides for Banished"; the page states that the guide was removed from the community and is visible only to the author)
- https://steamcommunity.com/app/242920/discussions/0/1519260397781215217/ (ageing and houses)
- https://steamcommunity.com/app/242920/discussions/0/1699417068295393607/ (cholera, hospitals)
- https://steamcommunity.com/app/242920/discussions/0/483366528912772189/ (list of diseases)

### Sources seen only in search result excerpts (not opened; data marked [Com])

- https://gog.com/forum/banished/trading_post_wont_make_purchases (trader types, per-post timer)
- https://steamcommunity.com/app/242920/discussions/0/451851477874716379 (traders that accept food)
- https://steamcommunity.com/app/242920/discussions/0/540741130931054322/ and other discussions about schools (graduation age)
- Steam and GOG discussions about births and empty houses, and the TV Tropes page on Banished (the excerpt confirms the empty-house rule; the page returned 403)
- Excerpts about the "One year is one year" mod / `_adultAge` (banishedinfo.com, catalogue.smods.ru)
- https://shiningrocksoftware.com/2015-12-14-beta-1-0-5-version-2/ and https://shiningrocksoftware.com/2016-05-22-quick-fixes/ (betas 1.0.5 and 1.0.6)
- https://shiningrocksoftware.com/2017-03-21-1-0-7-beta-version-2/ and https://shiningrocksoftware.com/2017-06-12-1-0-7-beta-version-3/
- https://www.gogdb.org/product/1207660783 (build 1.0.7 of 14/09/2017)

### Inaccessible

- banished.fandom.com and banished-archive.fandom.com (HTTP 402)
- archive.org (blocked)
- silisoftware.com (HTTP 401)
- tvtropes.org (HTTP 403)
