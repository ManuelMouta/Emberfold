# 10 — Findings: pessoas paradas na rua que morrem de frio

Data: 12 de dezembro de 2026. Pedido do utilizador: em Médio, "as pessoas do nada ficaram paradas na rua e morreram de frio". Nada em `src/Sim`, `src/Game` ou nos dados foi alterado; só se acrescentou a ferramenta `tools/campaign.sh savewatch` (`src/Sim.Tests/Campaign/SaveWatch.cs`).

## Resumo

1. **F-027 · bug de desenho · alta: quem não tem casa não faz nada contra o frio.** Sem casa, a decisão "aquecer-se" nunca existe (`CanPlanWarmUp` devolve falso quando `HomeOf < 0`). O aldeão fica parado, sem plano, até a saúde chegar a zero, **mesmo com lenha nos armazéns, casas meio vazias e comida de sobra**. É exatamente o que descreveste.
2. **F-028 · regra · alta: uma família sem casa só pode ocupar uma casa totalmente vazia** (`AssignHomes`: `_residents == 0`). Casas com 4/8 ou 3/8 moradores não recebem a segunda família, por isso o jogador vê casas com espaço e gente na rua.
3. **F-029 · bug · baixa: crianças de 3 e 4 anos presas a replanear `MoveTo>WarmUp`** (progresso 20/240 sem mudar), vistas em 2 de 60 aldeias de Médio. Não aparece em Fácil nem em Difícil. Falta reproduzir à mão e corrigir.
4. O bot de referência quase nunca cai em F-027 porque constrói casas a tempo. Só um jogador com **menos casas do que famílias** (o normal a meio de um jogo) vê o problema.

## Testes feitos

### A. A tua gravação real (`autosave.b2save`, Médio, 27 002 ticks ≈ dia 9, 17 pessoas)

Avançada 90 dias sem jogador (`B2_SAVE=... B2_DAYS=90 tools/campaign.sh savewatch`):

- Ao início: 3 casas de madeira com 4, 4 e 3 moradores (capacidade 8), **6 pessoas sem casa** (3 agricultores/lenhador/recolector adultos e 2 crianças de 6 e 8 anos). Lenha nos armazéns: 225.
- Dia 1 a 19: os sem-casa ficam com `front None, actions 0`, parados no mesmo sítio, o calor desce de 20 585 para 0.
- **Dias 32 e 33: morrem os 6** de frio, todos com a barriga cheia (`full` 2000–2900) e a lenha por gastar.
- Os 11 com casa sobrevivem sem problemas.

### B. Matriz de estratégias de jogador, **todas as dificuldades**

Fácil, Médio e Difícil × bot Expert e Average × clima ameno, normal e duro × 12 seeds × desastres ligados e desligados = 72 aldeias por linha, 8 anos. Estratégias: `ref`, `competent`, `nonewhouses`, `nohouses`, `nofirewood`, `openonly`, `nobarn`, `housesrush`. Dados em `out/campaign/medio-estrategias.csv` e `facil-dificil-estrategias.csv` (mais os `-deaths.txt`).

Mortes de frio por aldeia (Expert), colapso no fim entre parênteses:

| Estratégia | Fácil | Médio | Difícil |
|---|---|---|---|
| ref / competent | 0,5 (0%) | 5,5 (7%) | 6,0 (15%) |
| housesrush | 10,3 (8%) | 8,7 (15%) | 10,1 (21%) |
| nonewhouses | 0,0 (0%) | 0,5 (0%) | 0,7 (4%) |
| nohouses | 0,8 (88%, fome) | **14,9 (100%)** | **11,8 (100%)** |
| nofirewood | 43,8 (100%) | 33,0 (100%) | 23,4 (100%) |
| openonly | 17,5 (36%) | 16,9 (47%) | 11,4 (44%) |

- **Médio e Difícil morrem de frio sem casas; Fácil morre de fome.** Em Fácil o frio é mais brando, por isso as pessoas aguentam até à fome.
- Mortes de frio onde **havia lenha na aldeia** (`storeFuel > 50`) e a pessoa **não tinha casa**: dominam em `nohouses` (Médio: 2 140 mortes registadas; Difícil: 1 706) e aparecem até em `ref` e `competent` (Médio: 50; Fácil: 48), sempre de gente sem casa. Com casa, as mortes de frio dão-se quase sempre com a aldeia **sem lenha** (crise de lenha, outra causa, já conhecida: doc 09).
- `housesrush` (casas depressa, sem o resto) é o pior caso com casa: 9–10 mortes de frio por aldeia em todas as dificuldades, por falta de lenha.

### C. Aldeões parados (`tools/campaign.sh stuck`, 20 seeds × 3 climas, 12 anos, desastres ligados)

| Dificuldade | Ciclos de replaneamento | Parados a andar |
|---|---|---|
| Fácil | 0 | 0 |
| Médio | 2 | 2 |
| Difícil | 0 | 0 |

Os 4 casos de Médio são crianças de 3 e 4 anos em `MoveTo>WarmUp`, `path set`, progresso 20/240 constante, `nextDecision = tick + 1` (seeds 118 normal e 101 duro). O F-001 antigo (adultos) continua corrigido.

### D. Bot de referência, Médio, 40 seeds, 6 anos

Sem colapsos e uma única morte de fome/frio (seed 20, rapaz de 14 anos a 0 de saúde). O bot não reproduz o problema, o que confirma que é preciso um jogador a falhar casas.

## Causa

- `src/Sim/Villagers/VillagerSystem.Needs.cs`, `CanPlanWarmUp`: devolve falso sem casa, e `Decide`/`MustDropPlanForNeeds` seguem a mesma regra (D42). O aldeão sem casa fica sem nenhuma ação contra o frio (nem lume comunitário, nem casa de outra família, nem ir buscar lenha).
- `AssignHomes`: só entrega casas com `_residents == 0` (ou a casa da própria família), e as casas de madeira têm capacidade 8 mas recebem uma família. Os "pais com casa" ficam com espaço, os outros na rua.

## Correções propostas (por decidir contigo)

1. **Sem casa, aquecer-se na casa mais próxima com lume e espaço** (ou num edifício de aquecimento) e, no mínimo, ir buscar lenha para uma fogueira. Resolve a morte mesmo quando faltam casas.
2. **Deixar uma família sem casa ocupar o espaço livre de uma casa já habitada** (como as pensões, que já têm `Households`), antes de a deixar na rua.
3. **Aviso ao jogador** quando há pessoas sem casa e a temperatura desce (existe `mood.Homeless`, mas não um alerta antes do inverno).
4. F-029: reproduzir as crianças presas com o cenário das seeds 118/101 e acrescentar um cenário a `NeedsReplanTests`.

Qualquer uma pede decisão de desenho, e a 2 pode mudar o formato da gravação (versão), por isso não mexi no código.

## Correções feitas (12 de dezembro de 2026)

Decididas com o utilizador: 1, 3 e 4. **A 2 (famílias a partilhar casas já habitadas) ficou de fora**, por isso uma família sem casa continua a precisar de uma casa vazia e a gravação não mudou de versão.

- **F-027 (proposta 1):** quem não tem casa vai aquecer-se à casa acabada mais próxima com lume aceso ou lenha (`FindShelter`, em `VillagerSystem.Needs.cs`), e larga o que está a fazer a tempo, como os que têm casa. Crianças pequenas sem casa também. Sem nenhuma casa com lume (ou sem lenha), continua a não haver o que fazer, sem ciclo de replaneamento.
- **Aviso (proposta 3):** "N pessoas sem casa vão passar frio. Constrói mais casas." agora aparece como aviso no ecrã (antes só ficava no registo) e logo que há frio, não só a partir do outono. Texto em pt-PT e EN.
- **F-029 (proposta 4):** uma criança pequena quase a morrer de fome, a caminho do lume, passa a comer primeiro no armazém mais perto (como os adultos). Antes o caminho era largado e refeito a cada tick.
- Testes novos em `NeedsReplanTests`: criança a caminho do lume com um armazém mais perto; adulto e criança sem casa que se aquecem noutra casa; sem casa e sem lume, sem replaneamento.
- `TheBotBuysSeedsAtItsTradingPost` passou da seed 13 para a 72: a mudança de comportamento alterou a aldeia caótica e só poucas seeds em 80 compram sementes. 443 testes passam e os orçamentos estão ok.

**Efeito medido**

- Gravação real do utilizador, 360 dias sem jogador: **0 mortes** (antes, 6 mortes de frio aos dias 32 e 33). Os 6 sem casa sobrevivem o ano inteiro.
- Matriz (bot Expert, 3 dificuldades × 3 climas × 12 seeds × desastres 0/1, 8 anos, `out/campaign/depois-correcao.csv`): mortes de frio por aldeia em Médio `ref` 5,5 → 4,5 e Fácil `ref` 0,5 → 0,3; Difícil e `housesrush` variam dentro do ruído. As mortes de frio que restam são de gente **com casa e sem lenha** (crise de lenha, doc 09), que estas correções não tocam.
- `nohouses` não muda (Médio 14,9, Difícil 11,8): o jogador não constrói nenhuma casa, logo não há lume nenhum onde se aquecer.
- Limite conhecido: a casa de refúgio gasta a lenha da família que lá mora. Um grupo grande de sem-casa pode esvaziá-la.
