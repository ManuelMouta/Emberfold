# 02: Banished's original technology

> Research date: 6 December 2026

## How the research was done

- **Main source:** the Shining Rock Software devlog. I read it in full through the site's WordPress REST API (`/wp-json/wp/v2/posts`). There are 142 posts, from 16/05/2011 to 17/04/2022, and the last one is "Code Rot". I cite the canonical URL of each post.
- **Secondary sources read:**
  - the Mods/Mod Kit page on shiningrocksoftware.com, with the kit's README and changelog;
  - the site's About and In Development pages;
  - Wikipedia;
  - the Steam and GOG pages;
  - articles on Game Developer/Gamasutra, Gameranx, GameWatcher and GamingOnLinux;
  - the CodeWeavers compatibility page, only through a search summary.
- **Sources I could not read**, and which I therefore do not cite as read:
  - the PC Gamer articles (AMA and interview): the fetch returned only the site's navigation;
  - Prima Games/IncGamers: 403 error;
  - I did not find any Rock Paper Shotgun interview with Luke, only news items quoted on Wikipedia.
- **Legend:** **[C]** means confirmed by a source (with URL). **[I]** means my own inference.
- **Important note:** the blog runs from 2011 to 2022 and several early statements were revised later. I always give the final state in which the game shipped. I also keep separate what belongs to Banished's engine and what belongs to the engine of the next game, developed after 2017.

---

## 1. Engine: own or licensed, language, team, development time, tools

**Own engine, written from scratch in C++ [C]**
- March 2013 Q&A: "None, it's my own engine written from scratch using C++." https://shiningrocksoftware.com/2013-03-22-qa/
- In 2011 he wrote that "The code is all C++, and there is no third party software, other than device SDKs" and that he designed the engine to be cross-platform, although it supported only one platform. https://shiningrocksoftware.com/2011-06-01-the-story-so-far/
- He avoids third-party libraries on principle (mixed code styles, licences): https://shiningrocksoftware.com/2015-01-03-porting-utf-8/

**Known exceptions of third-party code [C]**
- FBX SDK (`libfbxsdk.dll`) to import models: https://shiningrocksoftware.com/game/mods/
- Platform APIs: DirectX 9/11, XAudio2.
- Steamworks: Steam Workshop: https://shiningrocksoftware.com/2014-09-26-steam-workshop-beta/
- In the 2016 port, a public-domain Ogg Vorbis decoder: https://shiningrocksoftware.com/2016-03-30-three-month-update/

**Origin of the code [C]**
- The engine started in January 2011 for a zombie game ("zAftermath"), abandoned after about 7 months.
- The Banished prototype was written in one month, in August 2011, on top of that engine.
- Sources: https://shiningrocksoftware.com/2012-01-17-where-did-the-last-six-months-go/ and https://shiningrocksoftware.com/2013-07-31-two-years-ago/

**Team [C]**
- One person: programming, 3D art, textures, animation, sound recorded by himself, UI and support.
- Examples: https://shiningrocksoftware.com/2012-08-27-creating-artwork/, https://shiningrocksoftware.com/2013-09-25-audio/ and https://shiningrocksoftware.com/2014-03-25-post-release-is-a-busy-time/
- He turned down outside help: "I want to finish it myself". https://shiningrocksoftware.com/2013-04-07-qa-ii/
- Development was partly funded by Handplane, a normal-map tool he created with an artist: https://shiningrocksoftware.com/2014-03-25-post-release-is-a-busy-time/

**Development time [C]**
- From August 2011 to 18/02/2014, about 2.5 years for Banished alone, or about 3 years counting the engine.
- The release date and the price of 19.99 USD are in https://shiningrocksoftware.com/2014-02-05-questions-and-answers/
- The figure of "over 5500 hours" comes from an AMA and I only found it in secondary sources: Wikipedia, which cites PC Gamer, and search excerpts. https://en.wikipedia.org/wiki/Banished_(video_game)
- Metrics at the two-year mark, in July 2013:
  - 3.3 MB of C++ in 915 files;
  - 1.35 MB of hand-written resource data, in 1397 files;
  - 4002 external resources;
  - 694 version-control commits.
  - His advice: "multiply your time estimate by 3". https://shiningrocksoftware.com/2013-07-31-two-years-ago/

**Development tools [C]**
- Visual Studio 2010. He tried VS2012 and the Windows SDK 8.0 and went back because of PIX and the D3D11 debug layer. https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/
- The mod kit requires the VS2012 redistributable, so later builds use that runtime [I regarding the compiler change]. https://shiningrocksoftware.com/game/mods/
- PIX for GPU debugging and GPU profilers: same 2013-05-29 post.
- 3ds Max for modelling; FBX is the interchange format. https://shiningrocksoftware.com/2017-02-06-mega-update/
- There was no level editor, object editor or model viewer. All data was text, images, WAV and models, and the "editor" was the IDE itself.
  - https://shiningrocksoftware.com/2012-11-19-developer-tools-and-iron-mines/
  - https://shiningrocksoftware.com/2013-04-01-tech-stuff/
- Hot-reload of resources while the game runs: it detects file changes and reloads textures and models. https://shiningrocksoftware.com/2012-11-19-developer-tools-and-iron-mines/
- Automated build scripts: they fetch the code from the repository, compile, build the resources, package and copy. https://shiningrocksoftware.com/2013-08-05-the-menu/
- Crash dumps and call stacks sent by testers, plus autosave to recover from asserts.
  - https://shiningrocksoftware.com/2013-11-15-adventures-in-debugging/
  - https://shiningrocksoftware.com/2012-06-11-assert-leads-to-autosave/
- He uses version control, but the name of the system is never mentioned [C/I]. https://shiningrocksoftware.com/2021-05-06-source-control-is-amazing/
- On Linux he used SlickEdit; on macOS, Xcode.
  - https://shiningrocksoftware.com/2016-04-09-thoughts-on-linux/
  - https://shiningrocksoftware.com/2015-11-10-osx-progress/

**Own low-level infrastructure [C]**
- Own memory allocator, because the MSVC2010 malloc was slow. It gave an overall performance gain and data parsing became much faster. https://shiningrocksoftware.com/2012-11-08-things-you-cant-see/
- Maths library in SSE (SIMD intrinsics). In 2015 it gained a portable C++ version. https://shiningrocksoftware.com/2015-01-16-porting-simd/
- Own String class, converted from UCS-2 to UTF-8 in 2015. https://shiningrocksoftware.com/2015-01-03-porting-utf-8/

---

## 2. Rendering

**APIs [C]**
- **DirectX 9** (Shader Model 2.0) and **DirectX 11**. The DX11 path runs on DX10-level hardware through feature levels; DX9 served SM2/3 cards and Windows XP.
  - https://shiningrocksoftware.com/2013-09-27-clarification/
  - https://shiningrocksoftware.com/2013-06-04-addendum-to-optimization/
- At first there were separate executables (dx9/dx11 × x32/x64). In September 2013 they became **video DLLs** (`VideoDX9`/`VideoDX11`) behind a common interface.
  - The engine loads whichever DLL it can and uses DX11 by default.
  - It is possible to switch API mid-game, in about 2 seconds, reusing the "device lost" recovery code.
  - https://shiningrocksoftware.com/2013-09-27-too-many-executables/
- **OpenGL 3.2** was implemented in 2015 with output identical to DX9/11: "not as fast as DX11, but faster than DX9". https://shiningrocksoftware.com/2015-05-01-opengl-data-conversion/
  - It stayed in the version 1.0.5 code but **was not included in the PC version**: "OpenGL is now supported (but isn't currently being released with the PC version)". https://shiningrocksoftware.com/2016-05-19-1-0-5/
  - The released Windows version exposes only DX9 and DX11 [C].
- Size of the API-specific code: about 44K (DX9), 65K (DX11) and about 80K (GL). https://shiningrocksoftware.com/2014-07-13-forward-compatiblity/ and https://shiningrocksoftware.com/2015-03-14-porting-opengl-and-shaders/
- The minimum requirements on Steam and GOG are still DX9.0c / SM 2.0 and Windows XP SP3 to 8 (GOG lists Vista to 10). https://store.steampowered.com/app/242920/Banished/ and https://www.gog.com/en/game/banished
  - Dropping SM2 only happened in the next game's engine (2017), not in Banished. https://shiningrocksoftware.com/2017-02-06-mega-update/

**Instancing: the central technique [C]**
- With the whole map in view, there were about 8000 visible objects, that is, 16,000 draw calls between the shadow pass and the main pass. In DX9 that was unworkable.
- In SM2 he did **pseudo-instancing through constants**, as in skinning: the mesh is replicated N times in memory with a per-vertex ID, up to **52 instances per draw call**. The worst case came down to about 400 draw calls instead of 16,000.
- The same method was applied to animated models, and common animations came to be shared between objects. https://shiningrocksoftware.com/2012-02-06-optimzation-instancing-and-supporting-older-gpus/
- He tested stream instancing in SM3: it saved about 100 MB of RAM but was 10–20% slower, because it loaded 72 bytes per vertex instead of 8 in a vertex-bound shadow pass. He did not ship it.
- In SM4/DX11 he used `SV_InstanceID` with 128 transforms in a cbuffer, without data replication.
- Benchmarks (i7 920 + GTX 280, 2409 objects / 817k triangles): 130 FPS in SM2, 100 in SM3 and 118 in SM4. On a laptop GeForce 610M, DX11 saved about 10–12 ms per frame. The CPU stayed under 4 ms in every case.
- For DX9, the number of copies per asset was tuned: 52 for trees and rocks, 2–5 for buildings. https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/
- **[I]** The limit of 51 bones per FBX model in the mod kit (https://shiningrocksoftware.com/game/mods/) seems to come from the same SM2 constants budget.

**Shadows [C]**
- A single shadow map: 2048 in the tests, with configurable scale and a 5-tap PCF. https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/
- In the 2019 post about the next game, he confirms that Banished used a camera that always looks down and "a single shadow map". https://shiningrocksoftware.com/2019-10-01-small-ideas-big-changes/
- In the shadow pass the game was vertex-bound, and so were the characters (skinning). https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/

**LOD [C]**
- Banished had **no model LOD**. The restricted camera (no view of the horizon, with the angle increasingly constrained as height grows) limited the number of objects and did away with the need for LOD, an elaborate sky and drawing beyond the mountains. https://shiningrocksoftware.com/2019-10-01-small-ideas-big-changes/

**Terrain [C]**
- Maps generated procedurally and deterministically from a seed, size and terrain type. The tutorial generates the map instead of storing it. https://shiningrocksoftware.com/2013-11-17-the-trials-of-using-c/
- Carved lakes and erosion: https://shiningrocksoftware.com/2013-06-28-reflections/
- The terrain colour is stored in a compressed texture.
- The terrain rendering code came from the prototype and took 28 MB; rewritten, it went down to 4.25 MB, with +10 FPS. https://shiningrocksoftware.com/2013-06-03-prototype-code/
- Each building has a ground "decal": an image projected onto the terrain, with an alpha channel that hides the snow, to show paths or areas with no snow accumulation. https://shiningrocksoftware.com/2012-08-27-creating-artwork/

**Trees and vegetation [C]**
- Low-poly models: the trunk and main branches are solid geometry, the thin branches are billboards expanded on the GPU.
- Own shaders and model formats handle the billboard expansion and the **removal of leaves in winter**.
- He used hand-made ambient occlusion textures per model, rather than a tree generator. https://shiningrocksoftware.com/2013-05-14-orchards-and-tree-generation/
- The models carry pre-computed (baked) ambient occlusion. https://shiningrocksoftware.com/2012-08-27-creating-artwork/
- The shaders have a snow texture slot (`texture2d snow`) in the SRSL example. https://shiningrocksoftware.com/2015-03-30-shading-languages/

**Seasons and weather [C]**
- Rain, snow, fog and lighting that vary throughout the year: https://shiningrocksoftware.com/2013-06-06-seasonal-effects/
- Particle systems, first used for smoke: https://shiningrocksoftware.com/2012-04-09-more-stuff/

**Water [C]**
- It had to fit in about 50 pixel shader instructions to stay within SM2. It includes:
  - darkening of the terrain according to depth (a scattering "fake");
  - an animated normal map built from several textures, with others specific to rivers;
  - refraction obtained by copying the frame and distorting it;
  - real reflection, rendered in an extra pass, without shadows;
  - a cubemap sky, with the overcast sky encoded in the lower half and blended according to season and weather;
  - a "sun + bloom" cubemap to simulate HDR, because the renderer works at 8 bits.
- Reflection quality is configurable. https://shiningrocksoftware.com/2013-06-28-reflections/

**Other rendering details [C]**
- Coloured mipmaps as a diagnostic tool to shrink textures; it saved 25 MB. https://shiningrocksoftware.com/2013-03-12-optimization-fun-with-mipmaps/
- Textures compiled to DXT: https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Robustness:
  - recovery from `DXGI_ERROR_DEVICE_REMOVED` by keeping a copy of all textures and meshes in RAM: https://shiningrocksoftware.com/2013-08-13-hardware-bugs/
  - many crashes in DX11 drivers after launch; the game ended up with a launcher and a DX9 option: https://shiningrocksoftware.com/2014-04-11-hardware-compatibility/
  - workarounds for startup crashes: renaming the DX11 DLLs or changing the registry (`VideoInterface` 0/1): https://shiningrocksoftware.com/2014-02-19-the-morning-after/

**Own shader language (SRSL) [C]**
- Developed in 2015 to avoid maintaining 50–60 shaders in HLSL2/3, HLSL4/5 and GLSL.
- It is a full compiler (parser, semantic checking, symbol table) that generates GLSL 3.2 and HLSL 2/3/4/5.
- It treats the vertex and pixel shader as a single "program" linked by streams and has no global variables. It later gained `inline`/`inout` because the macOS GLSL compiler was copying uniform arrays passed by value.
  - https://shiningrocksoftware.com/2015-03-14-porting-opengl-and-shaders/
  - https://shiningrocksoftware.com/2015-03-30-shading-languages/
  - https://shiningrocksoftware.com/2016-06-23-passing-values/
- It entered the game in version 1.0.5, with materials in SRSL instead of HLSL. https://shiningrocksoftware.com/2016-05-19-1-0-5/

**Performance and hardware [C]**
- It runs on a Pentium 4 with a GeForce 6600GT at 20–40 FPS, with low settings and 1024×768.
- Integrated Intel cards of the time were not enough: "definitely requires a dedicated Nvidia or AMD/ATI". https://shiningrocksoftware.com/2013-10-02-old-hardware/
- Memory: 250–350 MB in DX9 in 2013; DX11 reached 74–94 MB in test scenes.
  - https://shiningrocksoftware.com/2013-04-07-qa-ii/
  - https://shiningrocksoftware.com/2013-06-03-prototype-code/
- Version 1.0.5 raised the memory limit to 1 GB because of mods; 1.0.7 brought an allocator with no fixed limit.
  - https://shiningrocksoftware.com/2016-05-19-1-0-5/
  - https://shiningrocksoftware.com/2017-02-13-1-0-7-beta/

---

## 3. Simulation architecture

**Component-based, data-oriented entities [C]**
- There is, for example, no "Storage Barn" class in the code. There is a data file that joins components: visual model, pathfinding, UI, storage, state machine, effects. https://shiningrocksoftware.com/2012-01-20-component-based-game-architecture/
- The entities are of the class `Game::ComponentEntity`. A large map can have **more than 30,000** of these entities; the terrain is practically the only thing that is not one.
- Removals and additions are deferred to the end of the update. https://shiningrocksoftware.com/2013-11-15-adventures-in-debugging/
- Each component can have a partial state machine, hierarchically layered: construction, gathering, work distribution, fire, disease, destruction. In retrospect, the author himself says this was "a huge source of bugs". https://shiningrocksoftware.com/2018-11-09-game-code-design/
- A problem he acknowledges: professions and above all raw-material types were hard-coded in C++. Professions later moved to data; item types stayed in code. https://shiningrocksoftware.com/2018-11-09-game-code-design/

**How citizens decide what to do: the evolution [C]**
1. **Actions and behaviours (April 2013).** Atomic actions (`MoveTo`, `PlayAnimation`, `RetrieveFromStorage`, `DepositInventory`…) in a **FIFO queue per agent**. A sequence of actions forms a "Behavior". When the queue becomes empty, the agent decides again. https://shiningrocksoftware.com/2013-04-19-tech-stuff-2-ai/
2. **State machines per life stage** (child, student, adult) with "working" and "attain needs" states. Needs were met in a fixed order of severity (cold, illness, hunger, health, clothing, tools…). Job choice sorted tasks by urgency and distance. Same post.
3. **The state the game shipped in (July 2013).** The author removed the decision state machine and gave **weights to needs and desires** according to health, happiness, hunger, etc. When there are several nearby options, the citizen picks at random. According to him, it ended up as "much less code, easier to maintain". https://shiningrocksoftware.com/2013-07-18-tweaks-changes-and-balance/
4. **Retrospective (2018).** The decision-making was "a mess", hand-written and fragile code. The action lists came from several places (a global list of general work, the buildings' state machines). For the next game he planned utility AI with behaviour trees and more data. https://shiningrocksoftware.com/2018-11-09-game-code-design/

**Work assignment and distance heuristics [C]**
- The "March of Death" problem: on large maps, workers without a profession crossed the map for a task and starved on the way back.
  - Solution: a distance limit that **grows with the age of the task**, plus an adjustment when nobody picks up the task.
  - Hungry or cold citizens can eat at home from a distance, and in winter they walk less.
  - "Computing a perfect solution of who should do what takes too much CPU time".
  - https://shiningrocksoftware.com/2014-04-25-patch-coming-soon/
  - https://shiningrocksoftware.com/2014-04-30-want-to-help-test/
- Home–work placement was optimised with a visualisation tool: https://shiningrocksoftware.com/2013-11-07-why-am-i-doing-more-than-just-fixing-bugs/

**Pathfinding [C]**
- **A\*** over a fine grid, with dynamic costs: roads cheap, open terrain, fields, trees and rocks expensive, water and buildings impassable. Deer use different weights.
- Pre-allocated structures and a priority queue in an AVL tree with a constant-time allocator, which gave about a 20× gain.
- **Reachability map by flood fill:** each connected region gets an ID, and the question "can I get from A to B?" is an O(1) lookup. The flood fill is redone when a building or a bridge is placed.
- In total, about 350 lines of C++. https://shiningrocksoftware.com/2013-04-29-tech-stuff-3-pathfinding/
- **Coarse hierarchical graph:** the map is divided into blocks, split into connected regions, and a connectivity graph is updated locally. A\* over that graph is 60–100× faster and is used to estimate the **walking distance**, instead of the straight-line distance, in decisions (which house, which market, which job).
  - There is a short-lived cache for those distances.
  - Note: "A large map has about 250,000 nodes". https://shiningrocksoftware.com/2013-11-21-more-bugs-pathfinding-problems/
- **[I]** 250,000 nodes suggests a grid on the order of 500×500 on the large map, but the author never states dimensions.
- Everything rests on a grid: straight roads, aligned buildings. "Everything is on a grid", and changing that "would require massive effort". https://shiningrocksoftware.com/2013-04-07-qa-ii/

**Threading [C]**
- In April 2013: "it only uses a single CPU core". https://shiningrocksoftware.com/2013-04-07-qa-ii/
- After that came:
  - a loading thread (the slow-load bug came from the render thread not yielding time): https://shiningrocksoftware.com/2013-02-14-slow-load-time/
  - **fine pathfinding in its own thread** (September 2013): https://shiningrocksoftware.com/2013-09-16-feature-creep/
  - background audio streaming and file I/O (1.0.2 changelog): https://shiningrocksoftware.com/2014-04-30-want-to-help-test/
- The author's own summary (2018): only fine pathfinding was on another thread. "updating entities, drawing, coarse pathfinding, searching for locations, etc was done sequentially." He chose to limit multithreading to keep everything simple. https://shiningrocksoftware.com/2018-11-09-game-code-design/
- On the DX11 renderer path, the CPU stayed under 4 ms per frame in the test scenes: https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/

**Determinism [C/I]**
- **Confirmed** only for seeded terrain generation. It even had a bug: the evaluation order of arguments in C++ changed the result in the 32-bit Release build. https://shiningrocksoftware.com/2013-11-17-the-trials-of-using-c/
- **[I]** Nothing indicates a deterministic lockstep simulation. The game is single-player and the code "wasn't built with multiplayer in mind". https://shiningrocksoftware.com/2014-02-05-questions-and-answers/

**Saving and loading [C]**
- Serialisation is the same as for resources (see section 4), with a header, a footer and a per-block version.
- Saves compressed with LZ, about 50%: https://shiningrocksoftware.com/2012-11-08-things-you-cant-see/
- References between objects: each object gets an ID when written, and on load a dictionary translates old IDs to new addresses. The author says "that was it for my last game". https://shiningrocksoftware.com/2021-01-13-save-and-load/
- Autosave since 2012: https://shiningrocksoftware.com/2012-06-11-assert-leads-to-autosave/
- The main menu's background scene is the player's last view, stored in a file. https://shiningrocksoftware.com/2013-08-05-the-menu/
- After launch:
  - CRC and truncation checks on saves;
  - writing to a temporary file followed by a move;
  - saves came to record the active mods.
  - https://shiningrocksoftware.com/2014-04-16-checking-for-corruption/
  - https://shiningrocksoftware.com/2014-04-30-want-to-help-test/
  - https://shiningrocksoftware.com/2014-07-08-development-continues/
- Loading time: under 2 s after fixing the thread; about 2 s to load a save on a small map in the production build. https://shiningrocksoftware.com/2013-08-05-the-menu/

**Scale [C]**
- An achievement requires more than 200 inhabitants in good health for 10 years: https://shiningrocksoftware.com/2013-10-10-tutorials-achievements/
- About 8000 visible objects at maximum zoom: https://shiningrocksoftware.com/2012-02-06-optimzation-instancing-and-supporting-older-gpus/
- More than 30,000 entities on a large map: https://shiningrocksoftware.com/2013-11-15-adventures-in-debugging/
- **[I]** I did not find a stated population limit; the practical scale is in the hundreds of citizens.

---

## 4. Data pipeline, resource compiler and mod kit

**`.rsc` text format [C]**
- Resources are defined in text that mimics the C++ class. Example: `ImageDescription imageNewGame { SpriteSheet _spriteSheet = "SpriteSheet.rsc"; ... }`.
- There is **data inheritance**: `imageQuitGame : "imageNewGame"` overrides only a few fields.
- Missing fields are default-constructed, and enums accept names.
- A single `Serialize(IO::Stream&)` function per class, with the `_Field` and `_InternalField` macros, serves for text, binary, memory and compressed format, and also for reflection. https://shiningrocksoftware.com/2013-04-01-tech-stuff/
- Data inheritance and the UI using the same serialisation were introduced in 2012. Before that the UI used XML. https://shiningrocksoftware.com/2012-11-08-things-you-cant-see/
- The same serialiser was reused for an automatic property editor (post-Banished): https://shiningrocksoftware.com/2017-02-20-on-creating-tools/

**Compilation and cache [C]**
- When the text changes, the game (in the development build) parses it and writes a binary cache.
- Binary assets are converted to hardware-ready formats:
  - compiled shaders;
  - PNG/JPG to DXT;
  - WAV to xWMA (the XAudio2 format);
  - FBX to a GPU-ready vertex format.
- Compiling everything takes about 3 minutes; loading takes seconds.
  - https://shiningrocksoftware.com/2013-04-01-tech-stuff/
  - https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- All resources go into **a single compressed pack** (about 40% of the size), to avoid thousands of file opens. https://shiningrocksoftware.com/2013-02-14-slow-load-time/
- The raw data took about 700 MB; the shipped data, a little over 100 MB. https://shiningrocksoftware.com/2014-07-13-forward-compatiblity/
- In 1.0.5 data compilation moved into its own DLL (`CompileWin.dll`, replaceable per platform) and the shader compiler into another. https://shiningrocksoftware.com/2016-05-19-1-0-5/

**Mod kit [C]**
- It appeared as a beta in 1.0.4 (August 2014). The Steam Workshop entered beta in September 2014, and the final 1.0.4 came out in November 2014.
  - https://shiningrocksoftware.com/2014-08-26-mod-kit-beta/
  - https://shiningrocksoftware.com/2014-09-26-steam-workshop-beta/
  - https://shiningrocksoftware.com/2014-11-04-release-1-0-4/
- The kit is the author's own internal tool: "pretty much the perfect mod tool". https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Contents (README on the Mods page, kit 1.0.7 build 170910): https://shiningrocksoftware.com/game/mods/
  - `Tools-x64/x32.exe`:
    - `/build <resource>` compiles a resource and its dependencies;
    - `/mod <package>` packages only what differs from the original data;
    - `/texpad` prepares textures.
  - `Application-x64/x32-profile.exe`: the game's development build, with hot-reload and compilation on load.
  - DLLs: Runtime, VideoDX9, VideoDX11, CompileWin, VideoCompiler and libfbxsdk.
  - `xWMAEncode.exe` (from the June 2010 DirectX SDK).
  - The `BuildResources.bat`/`BuildExamples.bat` scripts and the `/resource` folder with almost all of the original data.
  - Examples: translation, apiary and beekeeper, lettuce, figs, white chicken, custom resources, more than 3 construction requirements.
- Extensions: `.rsc` (text source), `.crs` (compiled), `.pkg` (game package), `.pkm` (mod package) and `.fbx`, `.png`, `.jpg`.
  - A `PackageFile` resource describes the mod (name, author, 48×48 icon, `_preview`, include/exclude).
  - An `ExternalList` records the new resources.
- How it works:
  - mods **override or add** resources by name;
  - when two mods touch the same resource, the player is warned of a conflict and only one wins;
  - the author made lists that were static dynamic (professions, toolbar);
  - mods can be loaded and unloaded mid-game.
  - https://shiningrocksoftware.com/2014-07-08-development-continues/
- Limits: "You won't be able to change behaviors or add new ones". You cannot change AI, behaviours or UI logic, because that lives in C++ and there are no code plug-ins. https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Future compatibility:
  - binary mods depended on Windows-only data (HLSL bytecode, xWMA), which motivated SRSL and the concern about audio: https://shiningrocksoftware.com/2014-07-13-forward-compatiblity/
  - 1.0.5 forced custom materials to be redone in SRSL: https://shiningrocksoftware.com/2015-10-30-betabuild/
  - 1.0.7 added 10 flags and resource limits configurable by mods: https://shiningrocksoftware.com/2017-02-13-1-0-7-beta/

**Tutorials and achievements also in data [C]**
- For example, `TutorialChangeGameSpeed normalspeed { int _speed = 1; ... }`. https://shiningrocksoftware.com/2013-10-10-tutorials-achievements/

---

## 5. Audio, UI framework and platform layer

**Audio in the game released for Windows [C]**
- XAudio2 (2.7) with audio compressed in xWMA, about 30:1, decompressed during playback.
- Music is streamed and chosen according to the season and the population's health and happiness.
  - https://shiningrocksoftware.com/2013-04-04-audio-changes/
  - https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/
- Simple system: mono or stereo samples with pan and volume, attenuated by camera position. Action sounds are triggered by events in the animations.
- Ambient emitters:
  - of several river emitters, only the strongest plays;
  - an "ambient" emitter analyses the area (forest, field, water) and the season;
  - there is wind at altitude when the camera pulls away.
- Many sounds were recorded by the author in the basement and in nature. https://shiningrocksoftware.com/2013-09-25-audio/
- For the ports (2016) he wrote his own mixer with Ogg Vorbis decoded in a thread. The platform-specific audio code came to about 100 lines, delivering 5 ms PCM blocks. He considered FMOD in 2014 but did not adopt it. https://shiningrocksoftware.com/2016-03-30-three-month-update/ and https://shiningrocksoftware.com/2014-07-13-forward-compatiblity/
  - **[I / unconfirmed]** I found no proof that the Windows version moved to Ogg. The 1.0.7 mod kit still ships `xWMAEncode.exe` and warns that the audio "will likely need changes" for other platforms. https://shiningrocksoftware.com/game/mods/

**UI framework [C]**
- Own UI, with sprites, sprite sheets and widgets: tabs, sliders, clip regions, smooth scrolling, layout, combo and list boxes, edit fields, spinners.
- Entirely defined in the same `.rsc` data with inheritance: "I can now skin the entire UI with a change to a single file". https://shiningrocksoftware.com/2012-11-08-things-you-cant-see/
- Pixel-perfect, with no scaling: https://shiningrocksoftware.com/2021-11-05-ui-redo-part-4-scaling/
- About **20% of Banished's game code was UI**, event-driven and with "find control by name" in C++.
  - https://shiningrocksoftware.com/2018-11-09-game-code-design/
  - https://shiningrocksoftware.com/2021-10-05-ui-redo-part-1/
- There is a launcher in the operating system's native UI (Win32), because the game's UI needs the GPU. It only appears on first start, after a crash, with Ctrl or with `/launcher`.
  - https://shiningrocksoftware.com/2014-04-11-hardware-compatibility/
  - https://shiningrocksoftware.com/2014-04-16-checking-for-corruption/

**Platform layer [C]**
- Code split into common and platform-specific: video, window and screen mode, input, audio, files, memory, timers and threads. https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Input on Windows with DirectInput (changelog 141001 adds an option to disable it) and configurable key mapping.
  - https://shiningrocksoftware.com/game/mods/
  - https://shiningrocksoftware.com/2012-04-09-more-stuff/
- The Steam controller worked without remapping: https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Configuration in the Windows registry (`HKCU\Software\Shining Rock Software LLC\Banished`): https://shiningrocksoftware.com/2014-02-19-the-morning-after/
- Text in UCS-2/`wchar_t` until 1.0.5, then UTF-8. Types moved to `int32`/`uint8` with per-platform typedefs. https://shiningrocksoftware.com/2015-01-03-porting-utf-8/

---

## 6. Platforms and ports

**Windows only [C]**
- XP SP3 to Windows 8 at launch. Today Steam lists only Windows, and GOG says "Works on: Windows".
  - https://store.steampowered.com/app/242920/Banished/
  - https://www.gog.com/en/game/banished
  - https://shiningrocksoftware.com/2014-02-05-questions-and-answers/
- Distributed through Steam, GOG and Humble, in a DRM-free version.

**32 and 64 bits: there was no port [C]**
- The game was always compiled in 32 and 64 bits during development, for good practice and portability. https://shiningrocksoftware.com/2013-09-27-too-many-executables/
- The author thought of releasing only the x32 (maximum memory of about 320 MB) and changed his mind the same day: "you've all convinced me to include the 64 bit exe and dlls". https://shiningrocksoftware.com/2013-09-27-clarification/
- At launch there were two installers (32 and 64 bits) and `VideoDX11-x32/-x64` DLLs.
  - https://shiningrocksoftware.com/2014-02-12-crunch-time-compatibility-testing/
  - https://shiningrocksoftware.com/2014-02-19-the-morning-after/

**Attempts to port to Mac and Linux [C]**
- Planned since 2013 and prepared in 2014–2015: UTF-8, maths without SIMD, OpenGL 3.2, SRSL.
- **macOS (November 2015).** Xcode, Objective-C/Cocoa and OpenGL without SDL.
  - It started at 1 FPS: in Apple's driver, `glBufferSubData` and `glMapBufferRange` on uniform buffers caused stalls. The fix was to go back to loose uniforms (`glUniform*`), with different shaders for macOS.
  - clang caught template errors that MSVC let through.
  - https://shiningrocksoftware.com/2015-11-10-osx-progress/
  - https://shiningrocksoftware.com/2015-12-07-quick-update/
  - https://shiningrocksoftware.com/2015-12-13-graphics-drivers/
  - https://shiningrocksoftware.com/2016-06-23-passing-values/
- **Linux (2016).** Ubuntu 14.04, X11 and GLX directly, ALSA (with a polling thread), without SDL. Dependencies: X11, ALSA and OpenGL 3.2. https://shiningrocksoftware.com/2016-04-09-thoughts-on-linux/
- In March 2016 both were "fully playable", with polish still to do. https://shiningrocksoftware.com/2016-03-30-three-month-update/
- In 2017 he merged the Windows OpenGL code with the Mac and Linux code, and moved the whole toolchain to cross-platform: fonts, images, DXT compression, audio. https://shiningrocksoftware.com/2017-02-06-mega-update/ and https://www.gamingonlinux.com/2017/02/the-linux-port-of-banished-is-still-alive-the-developer-plans-their-next-game-to-launch-cross-platform-on-day-1/
- **Cancellation (13/09/2017):** "The OSX and Linux versions development has stopped, and won't be released." https://shiningrocksoftware.com/2017-09-13-1-0-7-released/

**It is confirmed: Banished never officially shipped for macOS (or for Linux) [C].**
- It only runs on Mac through unofficial emulation. CodeWeavers rates it "Runs Well" on CrossOver for Mac and "Will Not Install" on CrossOver Linux. Users disable D3D11 (by renaming `VideoDX11-*.dll` or in winecfg).
  - This comes only from search results; I did not open the page. https://codeweavers.com/compatibility/crossover/banished
- **Metal and Vulkan never went beyond hypotheticals:**
  - "Maybe one day I'll use Metal": https://shiningrocksoftware.com/2016-03-30-three-month-update/
  - "Metal and Vulcan may be implemented one day": https://shiningrocksoftware.com/2017-02-06-mega-update/
  - In 2022 the new engine had DirectX and OpenGL "for multi-platform purposes". He found "code rot" in the OpenGL path, which he had not used in a long time. https://shiningrocksoftware.com/2022-04-17-code-rot/

**Banished versions [C]**
- 1.0.2 and 1.0.3 in 2014.
- 1.0.4 in November 2014: mods and Workshop.
- 1.0.5 in May 2016: UTF-8, SRSL, 1 GB limit.
- 1.0.6 in May 2016: fixes.
- 1.0.7 in September 2017: custom flags and limits, allocator with no limit; "likely be the last update".
- Sources:
  - https://shiningrocksoftware.com/2014-06-20-banished-1-0-3/
  - https://shiningrocksoftware.com/2016-05-22-quick-fixes/
  - https://shiningrocksoftware.com/2017-09-13-1-0-7-released/

**What Luke Hodorowicz did after Banished (engine of the next game, not of Banished) [C]**
- **2017 (engine refactoring):**
  - CDLOD terrain out to the horizon (128 km × 128 km);
  - cross-platform toolchain;
  - end of SM2;
  - the "game" became a loadable DLL;
  - hierarchy and transforms system separated from rendering, collision and audio;
  - vertex formats per shader.
  - https://shiningrocksoftware.com/2017-02-06-mega-update/
- **Tools (2017):** a reflection-based property editor, using the serialiser. https://shiningrocksoftware.com/2017-02-20-on-creating-tools/
- **September 2018:** he announced a new project and said that **65% of Banished's code was being reused**. https://shiningrocksoftware.com/2018-09-19-new-stuff/
- **Navigation:** dynamic navmesh and path cache (https://shiningrocksoftware.com/2018-10-04-this-is-what-game-programming-is-like/). Then Fully Dynamic Constrained Delaunay Triangulation for free, gridless placement, with chronic floating-point bugs; maps with 20,000 objects and 175,000 triangles (https://shiningrocksoftware.com/2019-08-12-recurring-nightmares/).
- **Rendering (2019):** free camera with a horizon, cascaded shadow maps, model LOD and about 40,000 visible objects instead of 4000.
  - https://shiningrocksoftware.com/2019-01-30-art-test/
  - https://shiningrocksoftware.com/2019-10-01-small-ideas-big-changes/
- **2020:**
  - he abandoned a scripting language and behaviour trees ("I just deleted all the code");
  - terrain with binary triangle trees and geomorphing;
  - multi-scene for an open world of islands.
  - https://shiningrocksoftware.com/2020-12-16-lets-sum-up/
- **2021:**
  - per-region saves on a background thread, with 1 bit per unmodified procedural object (3.7 MB went down to about 1 KB): https://shiningrocksoftware.com/2021-01-13-save-and-load/
  - desire and utility AI with objects that "announce" actions: https://shiningrocksoftware.com/2021-02-16-designing-the-ai/
  - inertial motion capture with its own retargeting: https://shiningrocksoftware.com/2021-03-15-development-toys/
  - data-driven action mini-script: https://shiningrocksoftware.com/2021-05-06-source-control-is-amazing/
  - UI with data binding and reflection, new layout, SDF/MSDF fonts and SVG, controller support:
    - https://shiningrocksoftware.com/2021-10-05-ui-redo-part-1/
    - https://shiningrocksoftware.com/2021-11-05-ui-redo-part-4-scaling/
    - https://shiningrocksoftware.com/2021-11-17-ui-redo-part-5-controllers/
- **Current state:**
  - The last post is from 17/04/2022 ("Code Rot").
  - The In Development page describes a city builder about nomads who travel between islands, "deeper simulation and more focus on individuals", with no platforms or date: https://shiningrocksoftware.com/in-development/ and https://shiningrocksoftware.com/about/
  - Wikipedia mentions silence since then: https://en.wikipedia.org/wiki/Banished_(video_game)
  - I did not find any announcement between 2023 and 2026.

---

## 7. Lessons from the blog for anyone making a similar game today

1. **Scope grows; finishing is the hardest part.**
   - "If you decide to make a game on your own and write all your own tech, multiply your time estimate by 3": https://shiningrocksoftware.com/2013-07-31-two-years-ago/
   - The hardest part was finishing the game; for months it looked done without being so: https://shiningrocksoftware.com/2014-01-02-2043/
   - Feature creep is continuous: https://shiningrocksoftware.com/2013-09-16-feature-creep/
   - Post-release (support, compatibility) consumes most of the programming time: https://shiningrocksoftware.com/2014-03-25-post-release-is-a-busy-time/
2. **Many agents and many objects call for batching from the start.** The main problem was the volume of dynamic objects (thousands of trees, rocks, animals, people), not the complexity of each one. Instancing and shared animations solved the CPU side. https://shiningrocksoftware.com/2012-02-06-optimzation-instancing-and-supporting-older-gpus/
3. **In pathfinding, optimise the right question.**
   - Most queries are "is there a path?", which is solved with a connectivity flood fill; full A\* is only needed once the agent starts walking.
   - For decisions, use the estimated walking distance on a coarse graph rather than Euclidean distance.
   - It is the system that "constantly" needed fixes.
   - https://shiningrocksoftware.com/2013-04-29-tech-stuff-3-pathfinding/
   - https://shiningrocksoftware.com/2013-11-21-more-bugs-pathfinding-problems/
4. **Work assignment needs heuristics, not global optimisation.** Example: distance limits that grow with the age of the task. https://shiningrocksoftware.com/2014-04-25-patch-coming-soon/
5. **Put on screen what the agents are doing.** The camera that follows a citizen revealed a fisherman who only fished 2 months a year. https://shiningrocksoftware.com/2013-09-16-feature-creep/
6. **Game concepts should be data from day one.** Item types hard-coded in C++ became impossible to change. The author's rule of thumb: if you are creating variable names with nouns ("Pot", "Clay"), it should be data. https://shiningrocksoftware.com/2018-11-09-game-code-design/
7. **Deep hierarchies of per-component state machines breed bugs**, and AI decision-making spread across several places becomes fragile. Utility weights simplified the code in 2013. https://shiningrocksoftware.com/2013-07-18-tweaks-changes-and-balance/ and https://shiningrocksoftware.com/2018-11-09-game-code-design/
8. **Fast iteration over editors.** Text data with inheritance, cached compilation and hot-reload replaced a level editor. The author explicitly recommends automatic reload. https://shiningrocksoftware.com/2013-05-14-orchards-and-tree-generation/
9. **UI costs more than it seems.** About 20% of the game code; for the next game, data binding and resolution scaling. https://shiningrocksoftware.com/2021-10-05-ui-redo-part-1/
10. **Mods and ports require platform-independent formats from the start.** HLSL bytecode and xWMA in the binary packages forced SRSL and versioning, and "OpenGL is cross platform? Sorta".
    - https://shiningrocksoftware.com/2014-07-13-forward-compatiblity/
    - https://shiningrocksoftware.com/2015-12-13-graphics-drivers/
    - Portable code is only guaranteed by compiling with several compilers from the start: https://shiningrocksoftware.com/2015-11-10-osx-progress/
    - Rendering paths that go unused rot: https://shiningrocksoftware.com/2022-04-17-code-rot/
11. **Simple design decisions carry enormous technical costs.**
    - The grid and the downward-facing camera made Banished viable for one person: no LOD, a single shadow map, grid pathfinding.
    - Removing the grid and opening up the horizon multiplied the work on the next engine (10× more objects, LOD, cascades, a fragile navmesh).
    - https://shiningrocksoftware.com/2019-10-01-small-ideas-big-changes/
    - https://shiningrocksoftware.com/2019-08-12-recurring-nightmares/
12. **Do not write a generic engine without a game.** "Abstract" refactorings and an own scripting language cost the successor years.
    - "Writing a game engine really needs a game to go with it": https://shiningrocksoftware.com/2018-09-19-new-stuff/
    - https://shiningrocksoftware.com/2020-12-16-lets-sum-up/
    - **[I]** The successor is still unreleased almost a decade after Banished. It is the strongest warning for anyone building their own technology alone.
13. **Threading: start simple, but leave the seams prepared.** Banished was practically single-threaded and that was enough. To scale, the author planned to parallelise low-level systems (animation, pathfinding, spatial queries) rather than interdependent entity updates, with the render one frame behind. https://shiningrocksoftware.com/2018-11-09-game-code-design/

---

## Gaps and uncertainties

- I could not read the PC Gamer and Prima/IncGamers sources. The "5500 hours" figure comes only from Wikipedia and search excerpts.
- I did not find:
  - the exact dimensions of the map grid;
  - a population limit;
  - the simulation time step (fixed or variable);
  - the name of the version-control system.
- It is not confirmed whether the Windows version moved to Ogg Vorbis in 2016–2017.
- I did not open the CodeWeavers compatibility page; the rating comes from a search summary.
- The blog archive (the 142 posts as text, the index and the original API JSON) exists only as a local copy (`docs/fontes/`), kept out of Git for copyright reasons; it is not distributed.
