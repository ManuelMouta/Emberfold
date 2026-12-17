# 13 — Findings: testes de jogo à versão atual

Data: 16 de dezembro de 2026, commit `e4513b6`. Pedido do utilizador: correr testes que reproduzam de várias formas como um jogador joga e ver se há comportamento anormal dos aldeões ou de outra parte do jogo.

Os testes foram uma passagem de descoberta, sem alterar `src/`. As correções vieram depois, na Fase 30 do plano (17 de dezembro), e cada finding diz em que tarefa ficou; os cenários de cada um estão agora em `ReachabilityTests`, `CacheDeterminismTests` e `WalledInTests`. Os testes correram numa cópia do projeto. O código de apoio (cenários, jogador "humano", verificações novas) não foi acrescentado ao repositório; só o F-038 e o F-039 se reproduzem com o que já cá está.

## 1. O que foi corrido

| Bloco | Volume | Resultado |
|---|---|---|
| `tools/test.sh` | 474 testes e os orçamentos | Tudo passa |
| Gravação real do jogador (cópia), 1 ano sem tocar | 17 → 21 pessoas | Sem mortes |
| `campaign.sh stuck` | 90 aldeias de 12 anos, tick a tick | Nenhum ciclo de replaneamento, ninguém parado um dia a meio de uma caminhada |
| `campaign.sh invariants` | 126 aldeias de 18 anos | Contas de armazéns, casas, reservas e tarefas certas |
| `campaign.sh saves` | 48 aldeias, 461 gravações a meio do jogo, 31 gravações antigas | **1 gravação diverge** (F-038) |
| Jogador "humano": o bot, mais uma ordem ao acaso de 9 em 9 dias (demolir casas habitadas, cancelar e pausar obras, mudar trabalhadores, limites, competências, culturas, marcar e desmarcar) | 90 aldeias de 15 anos; mais 24 aldeias e 201 gravações a meio | Apanhou o F-031 e o F-036; gravações todas certas |
| Bot normal com verificações de comportamento novas | 120 aldeias de 15 anos; mais 42 de 10 anos a classificar a fome | Ninguém ficou emparedado. Fome com comida armazenada é frequente, quase sempre breve e grave sobretudo com a distância (ver F-036) |
| Cenários dirigidos, com controlo | Mapas pequenos feitos à mão e 40 mapas gerados | F-030 a F-037 |
| `tools/ui-tour.sh`, pt e en | As duas línguas | Falha na última parte, igual nas duas (F-039) |

## 2. Resumo

| Id | Problema | Gravidade | Como se confirmou |
|---|---|---|---|
| F-030 | Aldeão morre de fome à porta de um celeiro cheio, se uma célula ao lado do celeiro for um vão fechado | Alta | Cenário com controlo |
| F-031 | Aldeão fica emparedado quando um edifício fica pronto, e morre lá dentro | Alta | Cenário com controlo e uma aldeia gerada |
| F-032 | Aldeão morre de fome com um celeiro cheio ao alcance, se houver 4 celeiros mais perto do outro lado do rio | Alta | Cenário com 0, 3 e 4 celeiros |
| F-033 | Uns toros do outro lado do rio param a entrega de materiais a uma obra | Alta | Cenário com controlo |
| F-034 | Demolir manda os materiais para uma pilha do outro lado do rio | Média | Cenário e mapas gerados |
| F-035 | Se o único espaço livre está do outro lado do rio, cortam as árvores e os toros desaparecem | Média | Cenário com controlo |
| F-036 | Marcar árvores longe: passam o tempo a andar, não cortam e chegam a morrer de fome | Média | Cenário com 6 distâncias |
| F-037 | Um campo do outro lado do rio prende o agricultor e não há aviso | Média | Cenário com dois controlos |
| F-038 | Gravar e carregar pode pôr alunos da escola a trabalhar, e o jogo deixa de ser o mesmo | Média | Reproduz sempre; causa provada |
| F-039 | O passeio de interface já não termina com `TOUR ok` | Baixa | pt e en |

F-030 e F-032 a F-035 têm a mesma raiz: **há sítios onde o jogo escolhe um destino pela distância em linha reta e só depois (ou nunca) pergunta se se chega lá a pé.** A recolha de tarefas (`FindTask`) já filtra por `Reachable` antes de escolher; a porta dos edifícios, os armazéns e as devoluções não.

## 3. Findings

### F-030 · alta · A "porta" de um edifício pode ser uma célula onde não se chega

**Como acontece.** Um celeiro (ou uma casa) tem à volta uma célula livre, mas fechada por todos os lados: um vão entre casas, ou entre uma casa e a água. Quem vem desse lado tem essa célula como a mais próxima.

**Medido.** Celeiro com 400 de comida, um aldeão com fome a 8 células.

| | Células livres à volta a que se chega | Resultado |
|---|---|---|
| Terreno limpo | 26 de 26 | Come, vivo aos 60 dias |
| Um vão fechado num canto | 23 de 24 | **Morre de fome ao dia 13**, com os 400 de comida intactos |

**Causa.** `BuildingStore.AccessCell` (`src/Sim/Buildings/BuildingStore.cs:1045`) devolve a célula não bloqueada mais próxima do aldeão, sem verificar `Reachable`. O caminho falha, o plano é largado e a decisão seguinte escolhe a mesma célula.

**Correção proposta.** `AccessCell` só considerar células na mesma região de `fromCell`. É uma alteração num sítio e serve todos os edifícios.

**Corrigido na tarefa 30.1** (doc 05, D73).

### F-031 · alta · Ficar emparedado quando um edifício fica pronto

Duas formas:

1. **Estava dentro do terreno da obra.** Uma obra não bloqueia; ao ficar pronta, quem está lá em cima é posto na célula livre mais próxima. Se essa célula for um vão fechado, fica preso. Cenário: aldeão no canto do terreno, vão de uma célula ao lado → posto no vão, **morre de fome ao dia 12**. O mesmo aldeão no canto oposto sai para o lado certo e vive.
2. **Estava do lado de fora, e o edifício fechou a saída.** Visto numa aldeia gerada, sem nada montado: jogador humano, Fácil, clima rigoroso, montanhas, 384, desastres, semente 530, ano 14,14. Um construtor de 41 anos acaba a obra em 211,229; no tick em que ela fica pronta deixa de ter caminho até à aldeia. Fica parado, sem plano, e morre de fome com comida em casa.

**Frequência.** 1 em 90 aldeias com o jogador humano; 0 em 120 com o bot, que deixa espaço entre edifícios. Depende de construir apertado.

**Causa.** `ConstructionSystem.Complete` e `EvictVillagers` (`src/Sim/Buildings/ConstructionSystem.cs:160`): nada verifica se as pessoas continuam ligadas ao resto da aldeia.

**Correção proposta.** Ao concluir um edifício sólido, mover quem tiver ficado fora da região da aldeia para uma célula dessa região junto ao edifício. A correção do F-030 não chega para nenhuma das duas formas: na 1 a pessoa está numa célula que acabou de ficar sólida, e na 2 já está do lado errado.

**Corrigido na tarefa 30.3** (doc 05, D73).

### F-032 · alta · Celeiros inalcançáveis escondem o celeiro bom

**Como acontece.** Rio sem ponte. Há 4 celeiros com comida na outra margem, mais perto em linha reta do que o celeiro da aldeia.

**Medido.** Um aldeão com fome, 400 de comida num celeiro na margem dele.

| Celeiros do outro lado | Resultado |
|---|---|
| 0 | 4 refeições, vivo aos 60 dias |
| 3 | 4 refeições, vivo aos 60 dias |
| 4 | **0 refeições, morre de fome ao dia 13** |

**Causa.** `FindStockOfCategory`, `FindStock` e `FindStorage` guardam os 4 armazéns mais próximos em linha reta (`candidatesToRank: 4`) e só depois calculam o caminho. Se os 4 forem inalcançáveis, a resposta é "não há". `AddBuildingCandidate`, `src/Sim/Villagers/VillagerSystem.cs:897`.

O mesmo defeito afeta guardar bens: com 4 pilhas vazias na outra margem, 12 de 16 toros cortados foram parar à carroça, com a pilha da aldeia meio vazia (sem as pilhas, os 16 vão para a pilha).

**Correção proposta.** Saltar em `AddBuildingCandidate` os edifícios sem caminho a partir de `cell`.

**Corrigido na tarefa 30.1**, também na escolha do mercado onde se come.

### F-033 · alta · Material inalcançável trava a obra

**Como acontece.** Uma casa em obra precisa de toros e pedra. Na margem da aldeia há 200 de pedra e nenhum toro. Há 5 toros numa pilha do outro lado do rio.

**Medido**, 200 dias, um trabalhador livre:

| | Pedra entregue à obra |
|---|---|
| Sem toros em lado nenhum | 8 de 8 |
| Sem toros deste lado, 5 do outro | **0 de 8** |

**Causa.** `MissingResourceInStock` (`src/Sim/Villagers/VillagerSystem.cs:693`) escolhe o primeiro material em falta que exista em *qualquer* armazém. Depois `FindStock` não o alcança e `PlanDelivery` devolve `false` (linha 667), sem tentar o material seguinte nem as outras obras. Se essa for a obra mais próxima, o trabalhador não leva nada a nenhuma.

**Correção proposta.** Só contar stock alcançável e, se um material falhar, tentar o seguinte.

**Corrigido na tarefa 30.1.**

### F-034 · média · Demolir manda os materiais para a outra margem

**Como acontece.** O jogo deixa colocar uma pilha do outro lado do rio; como não custa nada, fica pronta sozinha. Mais tarde demolimos uma pilha nossa, perto do rio, com toros.

**Medido.** Cenário: 300 toros → os 300 foram para a pilha do outro lado, apesar de haver uma pilha vazia na nossa margem. Em mapas gerados (Fácil, sementes 1 a 8; as duas pilhas colocadas e a demolição feita por ordens de jogador, a limpeza do terreno e os toros postos à mão): os 150 toros foram para a outra margem em 7 de 8. Nos 40 mapas experimentados há terreno construível a que não se chega.

**Causa.** `BuildingStore.DistributeToStorage` (`src/Sim/Buildings/BuildingStore.cs:528`) escolhe por distância em linha reta. É a mesma função das devoluções de obras canceladas.

**Correção proposta.** Só armazéns na mesma região do edifício demolido. Junto com o F-033, a situação atual é pior do que parece: uma demolição pode acabar por travar obras.

**Corrigido na tarefa 30.1.**

### F-035 · média · Toros que se evaporam

**Como acontece.** Não há pilha com espaço na nossa margem, mas há uma pilha vazia na outra. Marcamos 8 árvores.

**Medido**, 80 dias:

| | Árvores cortadas | Toros que existem no fim |
|---|---|---|
| Nenhuma pilha em lado nenhum | 0 de 8 (certo: não há onde guardar) | 0 |
| Pilha vazia do outro lado | **8 de 8** | **0** |

**Causa.** `HasDestination` (`src/Sim/Villagers/VillagerSystem.Storage.cs:35`) pergunta se *algum* armazém tem espaço, alcançável ou não. Cortam, não conseguem guardar, e `SetDownLoad` apaga a carga.

**Correção proposta.** A pergunta ser feita por região.

**Corrigido na tarefa 30.1.**

### F-036 · média · Árvores marcadas longe

**Como acontece.** Marcamos um bosque longe da aldeia. As tarefas antigas aceitam trabalhadores de cada vez mais longe; a viagem passa a durar mais do que uma refeição (1800 ticks), e voltam para trás com fome antes de acabar.

**Medido.** 10 aldeões com casa, celeiro com 6000 de comida, lenha de sobra, clima normal, 2 anos, 240 árvores marcadas. Só muda a distância.

| Árvores marcadas a | Árvores cortadas | Saúde mais baixa | Mortes |
|---|---|---|---|
| nada marcado | — | 500 | 0 |
| 40 células | 240 | 500 | 0 |
| 80 células | 130 | 500 | 0 |
| 120 células | 50 | 500 | 0 |
| 160 células | 5 | 263 | 0 |
| 220 células | **0** | 1 | **1 de fome**, com 4515 de comida na aldeia |

**Também em jogo normal.** 42 aldeias do bot (10 anos, mapa 256, sem desastres), todas as vezes que alguém chegou a saciedade zero com 500 ou mais de comida armazenada:

| Comida mais próxima (linha reta) | Vezes | Saúde desceu abaixo de 30% | Morreu |
|---|---|---|---|
| A menos de 40 células | 5697 | 5 (0,1%) | 1 |
| Entre 40 e 79 células | 570 | 25 (4,4%) | 0 |
| (à parte: já estava também a gelar) | 90 | 10 (11%) | 5 |

Chegar a zero por momentos é normal. Ficar em risco é cerca de 50 vezes mais provável quando a comida está a 40 células ou mais. O mesmo se viu com um agricultor a trabalhar a mais de 100 células do celeiro, por isso o problema não é só das árvores marcadas: vale para qualquer trabalho longe.

**Causa.** `FindTask` (`src/Sim/Villagers/VillagerSystem.cs:757`): o raio cresce com a idade da tarefa sem limite, e não se compara a ida e volta com o tempo que a pessoa aguenta sem comer.

**Correção proposta.** Não aceitar uma tarefa cuja ida, trabalho e volta não caibam na saciedade máxima, e mostrá-la ao jogador como "demasiado longe" (como já se mostram a cinzento as inalcançáveis). É em parte uma decisão de desenho.

**Por decidir**: recusar o trabalho longe ou só avisar. Não foi alterado.

### F-037 · média · Campo do outro lado do rio

**Como acontece.** Um campo não custa nada, por isso fica pronto do outro lado do rio. O jogo atribui-lhe um agricultor.

**Medido.** O mesmo aldeão, 8 árvores marcadas ao lado dele, 60 dias na época da sementeira:

| | Árvores cortadas |
|---|---|
| Sem o campo | 8 de 8, ao dia 33 |
| Com o campo do outro lado | **3 de 8** |
| Com o campo, e o jogador põe-lhe 0 trabalhadores | 8 de 8, ao dia 33 |

**Causa.** `PlanFarm` (`src/Sim/Villagers/VillagerSystem.Farming.cs:34`) planeia semear sem ver se se chega ao campo. O aldeão não chega a andar: o plano cai logo e ele fica parado muito mais tempo, em vez de ir cortar as árvores. `StopOf` não tem um motivo "não se chega lá", por isso nem o ícone nem o painel dizem nada.

**Correção proposta.** Não atribuir trabalhadores a um local inalcançável e juntar o motivo "Não se chega lá" aos avisos da Fase 24.

**Corrigido na tarefa 30.5** (doc 05, D73).

### F-038 · média · Gravar e carregar muda o jogo

**Reproduzir** (falha sempre, cerca de 1 minuto):

```bash
B2_THREADS=1 B2_STRATEGY=competent B2_DIFF=easy B2_SEEDS=301 B2_YEARS=12 tools/campaign.sh saves
```

`out/campaign/saves.txt`: `turn of the year: ... differs a year after loading (saved at tick 108000)`. A repetição pelo registo de comandos dá igual; só diverge o jogo carregado.

**Medido.** Logo após carregar, o hash bate e o ficheiro regravado é igual. No momento de gravar, o jogo vivo ainda tem em cache 6 alunos, calculados a meio do tick; o jogo carregado recalcula e dá 0. A ordem seguinte (mudar o número de trabalhadores de um edifício) faz o jogo carregado pôr a trabalhar, como lenhadores, pedreiros, mineiros e agricultores, miúdos de 10 a 12 anos que no jogo vivo continuam alunos.

**Causa.** Duas caches por tick, `_staffed` (`VillagerSystem.Services.cs:67`) e `_pupilSchool` (`VillagerSystem.School.cs:94`), ficam com o valor calculado a meio do tick. O jogo vivo continua a usá-lo nas ordens aplicadas antes do tick seguinte; o carregado recalcula. O comentário em `School.cs` diz que o resultado não depende de quando se pergunta, mas depende.

**Correção proposta, já experimentada.** Invalidar as duas caches no início de `Simulation.Tick` e de `Simulation.ApplyCommands`. Numa cópia com essa alteração: 48 aldeias, 463 gravações a meio, **0 falhas**. A alteração também muda ligeiramente o rumo de jogos sem gravações, e com ela falham 2 dos 474 testes, ambos do bot com semente fixa: `TheBotBuildsATownHallAndTakesInNomads` (Difícil, semente 4) e `TheBotBuysSeedsAtItsTradingPost`. É preciso escolher as sementes de novo e acrescentar o caso aos testes de determinismo.

**Corrigido na tarefa 30.2** (doc 05, D73): repetido o mesmo teste nas 48 aldeias, 459 gravações a meio e nenhuma diverge.

### F-039 · baixa · O passeio de interface falha

**Reproduzir**: `tools/ui-tour.sh --lang=pt` (ou `en`).

```
TOUR  mouse  FAIL  the number of builders changes while paused (2 of 0)
```

**Causa.** O passeio deixa a aldeia correr ano e meio sem jogador, em clima rigoroso e depois dos desastres que ele próprio provoca. Morrem todos. A verificação seguinte carrega em "−" nos construtores e espera passar de 2 para 1, mas o painel limita o alvo à população, que é 0. É um problema do teste: as verificações seguintes correm na mesma, mas o passeio acaba sempre em vermelho e o `TOUR ok` deixa de servir de critério de "feito". A aldeia antes de gravar corre um número de ticks que depende dos fotogramas, por isso noutra máquina pode passar.

**Correção proposta.** Fazer a verificação do rato numa aldeia com gente (antes do ano e meio, ou com aldeões acrescentados).

**Corrigido na tarefa 30.4**: as verificações com o rato fazem-se na aldeia recarregada da gravação. `TOUR ok` em pt e en.

### F-040 · alta · O jogo crasha com um mercado ou um posto de comércio

Encontrado ao corrigir o F-032. Um vendedor ou um comerciante que procurasse um bem existente só num armazém fora de alcance recebia -1 da procura de armazém e usava-o como índice: `IndexOutOfRangeException` em `PlanVend` e em `PlanTrade`. Reproduzido nos dois casos antes da correção.

**Corrigido na tarefa 30.1.** Testes em `ReachabilityTests`.

## 4. Notas

- **Quando morre toda a gente, o jogo não diz nada.** A aldeia fica a 0 aldeões, continuam a chegar mercadores e nómadas e o aviso é "12 edifícios sem ninguém: não há trabalhadores livres". Não é um bug, mas um ecrã ou aviso de fim de aldeia fazia sentido.
- **Alertas não explicados**, um ou dois casos cada em centenas de aldeias, sem causa confirmada: um vendedor com a mesma ação à vista em 10 verificações diárias seguidas, e comida um ano num edifício sem trabalhadores. O alerta igual de uma recoletora foi visto tick a tick depois das correções: é uma apanha de bagas demorada, não um bloqueio.
- **Não coberto:** som, Windows, desempenho gráfico, e rato ou trackpad verdadeiros. As capturas do passeio de interface não foram revistas uma a uma. O equilíbrio da dificuldade não foi reavaliado.

## 5. Ordem sugerida

1. F-030, F-032, F-033, F-034 e F-035 juntos: é a mesma correção ("só destinos a que se chega") em cinco sítios.
2. F-038: correção pequena, mais a escolha de sementes para dois testes do bot.
3. F-031.
4. F-039, para o passeio voltar a valer.
5. F-037 e F-036, que têm uma parte de desenho (avisos, o que é "demasiado longe").

As correções 1 e 3 mudam o comportamento dos aldeões: convém repetir `DifficultyBalanceTests` e confirmar as sementes fixas dos testes.
