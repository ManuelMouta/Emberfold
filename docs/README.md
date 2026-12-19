# Emberfold: Documentation

A game inspired by *Banished* (Shining Rock Software, 2014), for macOS, Windows and Linux (the Windows and Linux versions are still to be confirmed, docs 10 and 14). The project is open to contributions (see [CONTRIBUTING](../CONTRIBUTING.md)). The documentation is written in English.

| Document | Contents | Status |
|---|---|---|
| [01: Banished mechanics](01-mecanicas-banished.md) | Complete reference of the original game's systems: citizens, resources, buildings, seasons, health, trade and disasters, with numbers and confidence levels | Research complete |
| [02: Original technology](02-tecnologia-original-banished.md) | Custom C++ engine, DirectX 9/11, instancing, pathfinding, `.rsc` data, mod kit, cancelled ports and the author's lessons | Research complete |
| [03: Technology assessment for v2](03-avaliacao-tecnologia-v2.md) | Comparison between Godot, Unity, Swift/RealityKit, Bevy and a custom C++ engine. Recommendation: Godot 4.7 + C# | Proposal |
| [04: MVP scope](04-ambito-mvp.md) | What is in and what is left out of the first playable version, stages M1 to M7 and starting values | Draft for discussion |
| [05: Architecture and technical decisions](05-arquitetura.md) | How the code is organised, decisions D1 to D21, measured performance budgets and working rules | In force |
| [06: Detailed plan](06-plano.md) | All the phases, task by task, with verification: MVP (phases 1 to 7) and later versions (8 to 14) | In force |
| [07: Release notes](07-notas-da-versao.md) | What the MVP has, balance, performance and limitations | In force |
| [10: Windows](10-windows.md) | How to build the package, play, compile and what is still to be confirmed on a Windows machine | In force |
| [11: Idle buildings and indications](11-findings-parados-e-indicacoes.md) | What happens to idle buildings and villagers, what Banished shows, what we show and what we propose | Done (Phase 24) |
| [14: Linux](14-linux.md) | How to build the package, play, compile and what is still to be confirmed | In force |
| [Shining Rock devlog](https://shiningrocksoftware.com/) | Reference source; the local copy of the posts is not distributed (copyright) | Reference |

## Decisions made (Phase 0)

- An improved version of Banished. The improvements are still under discussion.
- The same visual style (3D, fixed camera looking down), improved where possible.
- Art generated based on the style of the original.
- It started as a personal-use project, macOS only; it became open (MIT licence) and also exports to Windows (doc 05, D65).
- MVP: a village that grows by itself over 5 years.
- Technology: **Godot 4.7 + C#** (confirmed).
- 512×512 map; difficulty Easy, Medium or Hard chosen at the start.
- Engine improvements in the MVP: skills through practice, useful children and elders, variable climate, living ecosystem, soil and fertility (doc 04, section 6).
