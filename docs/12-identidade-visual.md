# Visual identity: what still recalls the original

User request (13 December 2026), after Phase 25: "Review everything". Phase 25 replaced the icons, but left buildings, trees and terrain alone because they were "of the same kind". The criterion is now different: the game has to look **modern and its own**, not just "not copied".

Basis of comparison: the store screenshots of Banished and from guides (see the sources at the end of doc 11), and the Emberfold art photographs from before this pass (`tools/art-shots.sh`, kept outside the repository).

## What is recognisable

Banished has a late-afternoon light, low-saturation colour and a palette of browns and greys: roofs of old thatch or shingles, walls of dark logs and planks, irregular stone, dark grass and dirt paths. Emberfold was in the same palette. Seen from above, a street of our houses read like a street from the original.

| Area | What recalls the original | New direction | Where it changes | Cost |
|---|---|---|---|---|
| Light and colour | Low, warm sun, grey-blue sky, desaturated colour (0.96), film curve | Clear morning light, bluish shadows, vivid but not garish colour, AgX curve | `GameSession.CreateEnvironment` and `CreateSun` | none |
| Roofs | Grey-brown thatch and brown wooden shingles: the most recognisable trait | Ember-coloured clay tile on houses, blue slate on stone and public buildings, golden trimmed thatch only on work shelters; the colour says the building type | `TextureLibrary` and roof colour per building in `BuildingModels` | none |
| Walls | Dark logs and planks, stained plaster, irregular grey stone | Honey-coloured wood, clean whitewashed plaster, light warm stone; less dirt and less relief | `TextureLibrary` | none |
| Shapes | Gabled boxes with thin eaves, small dark windows | Bolder roof trims and eaves, windows with light frames, chimneys and light plinths: changed in the shared parts, which serve all 25 buildings | `Hall`, `Roof`, `Window`, `Chimney`, `Footing` | low |
| Terrain | Dark realistic grass, brown earth, grey cobbles | Light green meadow with broad soft patches, light sand paths, light cobbles | `terrain.gdshader` | none |
| Trees | Realistic dark-green crowns | Lighter crowns with varied tones per tree; livelier autumn | `features.gdshader` | none |
| Fields, fences, piles of goods | Dark ploughed earth, log fences | Warmer soil, light wood | `terrain.gdshader`, `BuildingModels` | none |
| Water | Already turquoise and stylised | Stays; only follows the new light | — | — |
| People and animals | No: coloured clothes, own models (Phase 7 and 25) | Stay | — | — |
| Interface | No: modernised in D41, own icons in Phase 25 | Check that the icons and the violet of gathering read on the new ground | tour screenshots | — |
| Camera | Same on purpose (D11): it is what makes the game viable | Stays | — | — |

## Rules of the new palette

- Colours that already have a meaning in the game stay reserved: the gold of the selection and cursor, the violet of gathering, the red and amber of the status icons.
- The roof colour says what the building is, from afar:
  - **ember-coloured clay** (with brick and light clay as variants): where people live and socialise (wooden and stone houses, boarding house, tavern);
  - **slate**: public buildings and crafts (chapel, town hall, school, hospital, blacksmith, well, cemetery gate);
  - **golden thatch**: work shelters close to nature (gatherer, hunter, forester, herbalist, woodcutter, fishing);
  - **moss-green tile**: stores and trade (barn, trading post, tailor).
- Doors and shutters in an accent colour that answers the roof: teal under the clay, ox-blood red under the slate and the green, sage under the thatch.
- No pure black or dark brown on large surfaces: the shadows give the depth. Glass shows the sky.

## Phase 29: medieval look (D71)

User request (14 December 2026): buildings and people with more of a Middle Ages air. The medieval air comes from the shapes and the construction; the light, the vivid colour and the meadow of this document stay. These rules change:

- Roofs still say what the building is, but golden thatch also moves to the wooden houses and the barn, and the moss green goes: clay houses (half-timber and stone), work and barn in thatch, public and crafts in slate, trade in clay. (Superseded in task 29.4, below.)
- No accent paint on doors and shutters: they are oak, with ironwork. No white frames or eaves: the wood is dark oak.
- Windows have no glass: they are small and dark inside, in a warm brown (never pure black). Only the chapel has glass, as stained glass.
- Irregular stone returns, but warm and with light lime mortar: nothing of the original's dark grey stone.

### Roofs (task 29.4, D72)

The user felt the roofs were still not medieval: the ember-coloured barrel tile and the blue slate recalled modern houses. Roofs stop saying the building type through colour and say it through material, which can be told apart from afar by shape and texture:

- **old thatch** (honey-coloured straw turning grey, thick, with rounded eaves, half-hips on the gables and a ridge cut into points): wooden houses, barn, gatherer, herbalist, woodcutter and fishing;
- **hand-made clay tile** (small, smooth, each in its own tone, some more fired, with half-round ridge tiles), in three worn reds: half-timber and stone houses, boarding house, tavern, trading post and tailor;
- **stone slabs** (grey-brown sandstone, irregular edges, with yellow and grey lichens): public buildings and crafts (chapel, town hall, school, hospital, blacksmith, cemetery gate);
- **oak shingles** (narrow, from brown to silver-grey): forest huts (hunter and forester), the towers of the chapel, town hall and school, and the well.

All roofs have broad patches of moss and dirt, which change from place to place, so that none looks freshly made and the texture is not seen repeating on large roofs.

## Result (Phase 26)

Done as in the table, in five tasks (D68). Before and after photographs with `tools/art-shots.sh`; the README images were redone with the new look.

What is left to do, if the user wants to go further:

- The conifers are still dark and striped up close (the needle texture repeats in bands).
- The building shapes changed only in the shared parts; no building was redesigned from scratch.
- People and animals stayed as they were.
