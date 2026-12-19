# Emberfold — Documentação

Jogo inspirado no *Banished* (Shining Rock Software, 2014), para macOS, Windows e Linux (as versões de Windows e Linux estão por confirmar, docs 10 e 11). Projeto aberto a contribuições (ver [CONTRIBUTING](../CONTRIBUTING.md)).

| Documento | Conteúdo | Estado |
|---|---|---|
| [01 — Mecânicas do Banished](01-mecanicas-banished.md) | Referência completa dos sistemas do jogo original: cidadãos, recursos, edifícios, estações, saúde, comércio e desastres, com números e níveis de confiança | Pesquisa concluída |
| [02 — Tecnologia original](02-tecnologia-original-banished.md) | Motor próprio em C++, DirectX 9/11, instancing, pathfinding, dados `.rsc`, mod kit, ports cancelados e lições do autor | Pesquisa concluída |
| [03 — Avaliação de tecnologia para a v2](03-avaliacao-tecnologia-v2.md) | Comparação entre Godot, Unity, Swift/RealityKit, Bevy e C++ próprio. Recomendação: Godot 4.7 + C# | Proposta |
| [04 — Âmbito do MVP](04-ambito-mvp.md) | O que entra e o que fica de fora na primeira versão jogável, etapas M1 a M7 e valores de partida | Rascunho para discussão |
| [05 — Arquitetura e decisões técnicas](05-arquitetura.md) | Como o código está organizado, as decisões D1 a D21, orçamentos de desempenho medidos e regras de trabalho | Em vigor |
| [06 — Plano detalhado](06-plano.md) | Todas as fases, tarefa a tarefa, com verificação: MVP (fases 1 a 7) e versões seguintes (8 a 14) | Em vigor |
| [07 — Notas da versão](07-notas-da-versao.md) | O que o MVP tem, equilíbrio, desempenho e limitações | Em vigor |
| [10 — Windows](10-windows.md) | Como criar o pacote, jogar, compilar e o que falta confirmar numa máquina Windows | Em vigor |
| [11 — Parados e indicações](11-findings-parados-e-indicacoes.md) | O que acontece a edifícios e aldeões parados, o que o Banished mostra, o que nós mostramos e o que propomos | Feito (Fase 24) |
| [14 — Linux](14-linux.md) | Como criar o pacote, jogar, compilar e o que falta confirmar | Em vigor |
| [Devlog da Shining Rock](https://shiningrocksoftware.com/) | Fonte de referência; a cópia local dos posts não é distribuída (direitos de autor) | Referência |

## Decisões tomadas (Fase 0)

- Versão melhorada do Banished. As melhorias ainda estão em discussão.
- Mesmo estilo visual (3D, câmara fixa a olhar para baixo), melhorado onde possível.
- Arte gerada com base no estilo do original.
- Começou como projeto de uso pessoal, só em macOS; passou a ser aberto (licença MIT) e a exportar também para Windows (doc 05, D65).
- MVP: uma aldeia que cresce sozinha ao longo de 5 anos.
- Tecnologia: **Godot 4.7 + C#** (confirmada).
- Mapa de 512×512; dificuldade Easy, Medium ou Hard escolhida no início.
- Melhorias ao motor no MVP: competências pela prática, crianças e idosos úteis, clima variável, ecossistema vivo, solo e fertilidade (doc 04, secção 6).
