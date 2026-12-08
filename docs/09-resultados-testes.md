# 09 — Resultados da campanha de testes

Versão testada: 1.0.0 (commit `93df28b`). Máquina: Apple M4, 10 núcleos. Datas: as corridas foram feitas numa só sessão (data do sistema: 7 de dezembro de 2026). `src/Sim`, `src/Game` e os dados **não foram alterados**. Os casos estão em [08-caderno-de-testes.md](08-caderno-de-testes.md).

## 1. Resumo

1. **Há um bug sério**: aldeões com frio e fome ficam parados a replanear a cada tick, até morrerem ou a situação passar, mesmo com comida em casa (F-001).
2. **Quase todas as aldeias do bot de referência colapsam entre o ano 8 e o 12**, em todas as dificuldades. A causa principal é o solo que se esgota sem pousio, que a ajuda não explica (F-002).
3. **O contrato de dificuldade mede pouco**: para no ano 8, usa um bot sem ferreiro nem pousio e, noutras sementes, já falha em dois limites (F-003).
4. Para um bom jogador (ferreiro, pousio e campos), **o Difícil é claramente mais difícil**, mas Fácil e Médio colapsam o mesmo em clima ameno e normal. O clima duro e os desastres pesam mais que o nível (F-005, F-006).
5. Um ficheiro de gravação com o cabeçalho estragado **impede o menu principal de abrir** (F-004).
6. Determinismo e gravações: **sem uma única falha**.

### Veredicto por nível

- **Fácil, “fácil de manter”**: só para um bom jogador, sem desastres (5–10% de colapso aos 10 anos). Para o bot de referência não é: 32–44% sem desastres, 38–55% na matriz inteira.
- **Médio, “exige boas decisões”**: sim (referência 35–56% → competente 11–15%, sem desastres), mas o Fácil também exige as mesmas (32–44% → 5–10%). Para um bom jogador, o Médio distingue-se do Fácil sobretudo pela população (74 contra 90 no fim) e pelo clima duro.
- **Difícil, “ainda mais difícil”**: sim em todas as medidas (competente 34–36% sem desastres, contra 11–15% no Médio).

## 2. O que foi corrido

| Bloco | Comando | Corridas |
|---|---|---|
| Matriz principal e jogador competente | `tools/campaign-matrix.sh` | 2 × 2880 aldeias de 10 anos |
| Tamanhos de mapa e comida não perecível | idem (`B2_PARTS=rest`) | 1440 + 720 aldeias |
| Solo, ferreiro, campos (12 anos) | `tools/campaign.sh matrix` com `B2_STRATEGY`, `B2_SOIL` | 7 × 240 |
| Estratégias | idem | 1530 + 450 + 90 (`nobarn` repetido) |
| Bloqueio, antes e depois (12 anos) | idem, mais cópia corrigida | 4 × 720 |
| Sensibilidade a consumo e surtos | idem, `B2_APPETITE`, `B2_OUTBREAK` (secção 5) | 8 conjuntos de 480 a 720, mais 1000 |
| Invariantes | `tools/campaign.sh invariants` | 144 aldeias de 20 anos e 54 de 30 |
| Gravações | `tools/campaign.sh saves` | 72 aldeias, 721 gravações a meio, 26 de referência |
| Sistemas | `tools/campaign.sh systems` | 90 aldeias de 25 anos, mais 60 |
| Limites | `tools/campaign.sh limits` | cerca de 11 000 ficheiros danificados |
| Desempenho | `Sim.Bench` 5×, `campaign.sh perf` 3×, `bench-render.sh` 3× | |

Ao todo, mais de 20 000 aldeias na matriz. Em todas, a população final bateu certo com início + nascimentos + nómadas − mortes, e nenhuma corrida terminou em exceção (as exceções da secção H são provocadas de propósito).

**Margem de erro** (95%, para percentagens perto de 30%): n = 480 → ±4 pontos; n = 240 → ±6; n = 120 → ±8; n = 60 → ±12; n = 30 → ±17. Diferenças menores que isto são ruído.

## 3. Resultados

### A. Dificuldade

**Matriz principal** (bot de referência, mapa 256, perecível ligado, 3 climas × 2 terrenos × desastres 0/1, 10 anos, n = 480 por linha):

| Nível / bot | Colapso no fim | Já colapsou até ao ano 8 | População no inverno 8 | Mortes por aldeia: fome / frio / doença | Aldeias extintas |
|---|---|---|---|---|---|
| Fácil Expert | 38% | 23% | 76 | 24 / 14 / 2,5 | 7% |
| Fácil Average | 55% | 35% | 55 | 33 / 2 / 5 | 12% |
| Médio Expert | 39% | 29% | 55 | 17 / 13 / 3 | 14% |
| Médio Average | 65% | 41% | 43 | 36 / 1 / 6 | 20% |
| Difícil Expert | 64% | 44% | 36 | 24 / 9 / 2,5 | 33% |
| Difícil Average | 79% | 50% | 32 | 35 / 1 / 5 | 27% |

**Jogador competente** (mesma matriz, n = 480):

| Nível / bot | Colapso no fim | Até ao ano 8 | Sem desastres | Com desastres |
|---|---|---|---|---|
| Fácil Expert | 9% | 11% | 5% | 13% |
| Fácil Average | 31% | 20% | 10% | 51% |
| Médio Expert | 16% | 15% | 11% | 20% |
| Médio Average | 39% | 30% | 15% | 63% |
| Difícil Expert | 41% | 29% | 36% | 47% |
| Difícil Average | 51% | 37% | 34% | 68% |

**Por clima** (jogador competente, sem desastres, colapso no fim, n = 80):

| | Ameno | Normal | Duro |
|---|---|---|---|
| Fácil Expert / Average | 2% / 6% | 0% / 5% | 11% / 20% |
| Médio Expert / Average | 1% / 10% | 2% / 6% | 30% / 28% |
| Difícil Expert / Average | 20% / 22% | 28% / 29% | 61% / 51% |

- **Terreno** (sem desastres): vales e montanhas dão resultados iguais dentro do ruído. As montanhas não estão mal calibradas.
- **Tamanho do mapa** (só vales, n = 120): 384 e 512 são iguais a 256 ou ligeiramente mais fáceis (a maior diferença é Médio Average, 72% → 61%).
- **Comida perecível**: desligá-la reduz o colapso em 9 a 24 pontos (Médio Average 72% → 48%, Difícil Expert 62% → 43%). É uma alavanca grande.
- **Primeiro inverno**: em 2874 de 2880 aldeias não há mortes de fome nem de frio. O arranque não é um teste.
- **Quando colapsam** (matriz principal, ano da primeira queda): ano 4: 48, 5: 126, 6: 259, 7: 307, 8: 302, 9: 361, 10: 401. No clima duro o pico é nos anos 6 e 7 (CON-03 confirmado); nos outros continua a subir.

**Horizonte de 12 anos** (clima normal, vales, sem desastres, n = 40 por célula). Percentagem que já colapsou até ao ano 12:

| Jogador | Fácil E / A | Médio E / A | Difícil E / A |
|---|---|---|---|
| Referência | 72 / 82 | 85 / 95 | 88 / 98 |
| + ferreiro | 45 / 85 | 32 / 98 | 75 / 95 |
| + 1 campo por 6 pessoas | 10 / 52 | 28 / 80 | 65 / 90 |
| + pousio | 18 / 20 | 30 / 50 | 70 / 90 |
| Competente (os três) | 2 / 5 | 0 / 18 | 38 / 45 |
| Referência, solo gasta metade (`B2_SOIL=3`) | 52 / 35 | 55 / 78 | 82 / 85 |
| Referência, solo não se gasta (`B2_SOIL=0`) | 32 / 8 | 38 / 32 | 55 / 72 |

**Contrato refeito fora da amostra** (sementes 101–130, clima normal, 8 anos, sem desastres, n = 30):

| Critério de `DifficultyBalanceTests` | Medido | |
|---|---|---|
| Fácil Expert colapsa 0–5% | 3% | passa |
| Fácil Average colapsa 0–15% | **27%** | **falha** |
| Média final Fácil > Médio + 10 (Average) | **60 contra 56** | **falha** |
| Médio Expert 0–20% / Average 3–35% | 3% / 20% | passa |
| Médio Average, média final 40–70 | 56 | passa |
| Difícil Expert 5–40% / Average 10–55% | 20% / 20% | passa |
| Perito > médio + 5 em cada nível | 103/60, 81/56, 54/43 | passa |

### B. Estratégias

Clima normal, vales, sem desastres, 10 anos, n = 30. Colapso no fim em Fácil / Médio / Difícil:

| Estratégia | Colapso | Observação |
|---|---|---|
| Referência | 20 / 27 / 63% | |
| Não fazer nada | 100 / 100 / 100% | Morrem no 1.º ano |
| Sem lenha | 100 / 100 / 100% | Ano 2 a 3, de frio |
| Sem casas | 83 / 100 / 100% | |
| Só campos | 83 / 97 / 97% | |
| Sem campos | 83 / 83 / 87% | |
| Só abrir (parar ao fim de 1 ano) | 83 / 83 / 67% | Morrem sobretudo de frio, perto do ano 9 |
| Sem celeiro (depois do 1.º ano) | 33 / 47 / 70% | |
| Sem hospital nem ervanário | 17 / 23 / 60% | Dentro do ruído |
| Casas à pressa | 13 / 17 / 43% | Mais mortes de frio |
| Mais recolectores | 7 / 13 / 37% | |
| Sem casas novas | 0 / 3 / 0% | Nunca “colapsa”, mas encolhe (pop. 46 → 37 no Fácil) |
| Mais campos (1 por 5) | 0 / 0 / 23% | Tão boa como o jogador competente |
| Competente | 0 / 0 / 23% | |

Com desastres: aceitar todos os nómadas 53 / 40 / 67%, recusar todos 33 / 20 / 60%, sem poços 30 / 53 / 60%, referência 33 / 23 / 60%, competente 10 / 23 / 40%.

Conclusões: as más decisões graves levam ao colapso, como devem. Não há becos sem saída. **“Muitos campos” é a escolha segura sem contrapartida**: a aldeia do bot tem dezenas de trabalhadores livres e o campo não custa materiais.

### C. Bugs e invariantes

Em 198 aldeias de 20 e 30 anos **não houve**: stock ou reserva negativos, peso guardado errado, reservas de obra sem carregador, população diferente de moradores + sem-abrigo, casas acima da lotação, cônjuges incoerentes, necessidades fora do intervalo, edifícios sobrepostos, estatísticas fora do intervalo, eventos perdidos.

Houve: aldeões parados (F-001), tarefas órfãs (F-019) e comida presa em locais de trabalho vazios (F-020).

### D. Determinismo e gravações

| Verificação | Resultado |
|---|---|
| Repetição pelo registo de comandos (12 anos) | 72 de 72 iguais |
| Gravar a meio e continuar um ano (13 momentos difíceis) | 721 gravações, 0 falhas |
| Gravar o que se carregou | Sempre igual byte a byte |
| Referências v7 a v32 (carregar, 3 anos, gravar, carregar) | 26 de 26 |
| As mesmas aldeias em processos e números de fios diferentes | 480 de 480 idênticas |

Momentos gravados: fogo (66), tornado (48), praga (67), gado doente (24), nómadas (30), mercador (26), ruínas (28), gravidez, doença, obra, comandos pendentes, viragem e meio do ano (72 cada).

### E. Sistemas (90 aldeias, 25 anos, jogador competente, desastres)

| Medida por 100 anos-aldeia | Fácil | Médio | Difícil |
|---|---|---|---|
| Fogos / apagados / edifícios ardidos | 99 / 83 / 16 | 133 / 113 / 19 | 118 / 99 / 19 |
| Tornados / edifícios destruídos / mortos | 11 / 59 / 39 | 11 / 46 / 39 | 10 / 47 / 31 |
| Campos e pomares com praga | 201 | 156 | 90 |
| Visitas de mercadores | 23 | 17 | 7 |

- **Anos de graça**: zero desastres nos 3 primeiros anos. Um tornado a cada 9 anos, como o `config.jsonc` anuncia.
- **Ruínas** (30 aldeias, 15 anos): 207 registadas, 128 reconstruídas, 53 abandonadas (26%), 26 pendentes no fim. Quando há materiais, a obra aparece quase sempre no mesmo dia.
- **Doenças**: um episódio atinge em mediana 2 a 3 pessoas (p90 27 a 50, máximo 98) e mata em média menos de 1.
- **Nómadas**: no Fácil, 17 de 30 aldeias chegam a receber um grupo (ano mediano 5); no Difícil, 3 (ano 12).
- **Escola**: cerca de metade dos adultos acaba com a escola completa.
- **Comida perecível**: perde-se cerca de 1% do que está guardado por mês.
- **Árvores** (400 plantadas): adultas entre 2,5 e 3,5 anos, como previsto.
- **Conquistas**: ganharam-se só “Lavrador” e “Bombeiro” (1 vez). Ver F-012.
- Pesca, pomares, pastos e poços: sem medição própria além dos testes unitários e das invariantes.

### F. Desempenho

| Medida | Resultado | Orçamento |
|---|---|---|
| `Sim.Bench --check`, 5 vezes | 5 de 5 passam; variação típica < 10% | |
| Carregar dados | 98–107 ms | 120 (o mais apertado, 89%) |
| 300 aldeões: memória no 1.º ano | 490 KB | 512 (96%) |
| 300 aldeões, mapa 512: tick médio / pior | 66 µs / 2,5 ms | 300 µs / 8 ms |
| 500 aldeões, mapa 512: tick médio / pior | 111–127 µs / 2,7 ms | (sem orçamento) |
| 30 anos, mapa 256 / 512: gravação | 312 KB / 1,17 MB, quase constante | 2 MB |
| 30 anos: memória gerida | 28 / 37 MB, estável | |
| 30 anos: cópia / escrita / carga | 1–2,5 / 7–27 / 3–9 ms | 4 ms de cópia |
| Renderização 2560×1440 | 65 a 90 FPS, igual nas 3 corridas | ≥ 60 |

Os aldeões artificiais de 300 e 500 ficam sem comida no 3.º ano (o cenário só traz dois), por isso só os anos 1 e 2 contam.

### G. Interface e texto

Passeio em pt e en: `TOUR ok` nas duas, 54 capturas cada, chaves coincidentes (574) e nenhum texto na língua errada. Os problemas estão em F-007, F-011, F-016, F-022 a F-024. Dois efeitos vistos nas capturas são **artefactos do passeio**, não bugs: desastres no ano 1 (o passeio força-os com `DevScenarios`) e várias mensagens de comida estragada no mesmo mês (corre ano e meio num só fotograma).

Letras do sistema (lido no código, não medido): sem San Francisco usa Avenir Next ou Helvetica Neue; sem Iowan Old Style usa New York ou Georgia. Há alternativa em ambos os casos.

### H. Entradas inválidas e limites

| Caso | Resultado |
|---|---|
| Mapas < 32 ou que não são múltiplos de 32 | Recusados com mensagem clara |
| 32×32 | Cria, mas ninguém sobrevive 2 anos (a interface não o oferece) |
| 64 a 1024 | Jogam |
| 29 grupos de comandos inválidos, incluindo 20 000 num tick | Sem exceção, exceto F-018; mas F-017 aceita um edifício fora do mapa |
| Nomes de gravação | Colisões (F-010); nomes de 255+ letras dão `PathTooLongException` (inalcançável: a aldeia tem no máximo 32) |
| Ficheiros truncados (379) e versões futuras ou antigas | Sempre `InvalidDataException` |
| Corpo com 1 byte trocado (4000) | 3984 recusados, 12 iguais, 4 com exceção não apanhada (F-009) |
| Cabeçalho (lista de gravações) | `FormatException` em 35 de 4000 (F-004) |
| Velocidades | 0, 1, 2, 5, 10, com o índice limitado (lido no código) |

## 4. Findings

Ordenados por gravidade. Quando um finding não traz comando próprio: F-009, F-010, F-017 e F-018 reproduzem-se com `tools/campaign.sh limits`; F-007, F-011, F-016 e F-024 veem-se nas capturas de `tools/ui-tour.sh --lang=pt` (e `--lang=en`); F-011 e F-023 também com `tools/bench-render.sh 1280x720`; F-022 com `tools/ui-tour.sh --window=1280x720`.

### F-001 · bug · alta · Aldeões ficam parados a replanear até morrer

**Reproduzir**

```bash
B2_DIFF=easy B2_CLIMATE=harsh B2_SEEDS=203 B2_DIS=1 B2_YEARS=14 B2_WATCH=22 B2_EVERY=1 B2_WINDOW=13.0925,13.095 tools/campaign.sh trace
```

**Evidência.** O aldeão 22 (florestador) fica mais de 1000 ticks em `161,223 → 161,222`, passo `16/200`, plano `MoveTo>Eat`, com `nextDecision = tick + 1` (replaneia a cada tick). Morre com 78 de comida em casa; não há lenha na aldeia.

```
t471600 … 161,223->161,222 step 16/200 plan MoveTo>Eat  full 1016 warmth 4847 home food 78 fuel 0
t472600 … 161,223->161,222 step 16/200 plan MoveTo>Eat  full   16 warmth  861 home food 78 fuel 0
t473600 #22 not alive
```

Segunda forma, em clima ameno (`B2_DIFF=medium B2_CLIMATE=mild B2_SEEDS=140 B2_WATCH=-2`): aldeão com frio (não a gelar) e fome, plano de ir buscar para casa, parado 6 dias.

Medido em 720 aldeias de 12 anos (bot de referência):

| Clima | Episódios de um dia parado por aldeia | Mortes de fome ou frio de quem esteve parado |
|---|---|---|
| Ameno | 3,3 | 330 de 11 827 (3%) |
| Normal | 5,4 | 803 de 13 892 (6%) |
| Duro | 20,0 | 3714 de 13 021 (29%) |

As invariantes mostram o mesmo noutras ações (`stuck-Eat`, `Fish`, `Serve`, `Craft`, `Work`), até no cortador de lenha, que assim não produz a lenha que o salvaria.

**Causa** (confirmada pela experiência). `MustDropPlanForNeeds` (`src/Sim/Villagers/VillagerSystem.Needs.cs`) larga o plano com condições diferentes das que `Decide` usa para criar o seguinte. (1) A gelar, sem lume em casa: larga sempre; mas se não há lenha, ou um colega já a traz (a reservada conta), ou a casa não tem espaço, o aquecimento não se planeia e volta o mesmo plano. (2) Com frio e fome: planeia ir buscar lenha, larga porque tem fome, e `Decide` escolhe outra vez o frio. O comentário no próprio método descreve este ciclo, encontrado na semente 10 do Difícil, mas só o fechou num dos ramos.

**Correção proposta** (testada numa cópia fora do repositório; as corridas “corrigidas” têm **as duas** alterações):

```csharp
// (1) larga por causa do frio só se algo se puder fazer
if (freezing && (CanWarmUpAtHome(slot) || (store.SiteSlot[slot] != home && CouldFetchFuel(slot, home))))
    return true;

// (2) antes da regra da fome: quem tem frio e já vai buscar para casa continua
if (_coldDegrees > 0 && !starving && store.Warmth[slot] < needs.ColdAt
    && HomeOf(slot) >= 0 && store.SiteSlot[slot] == HomeOf(slot))
    return false;

// método novo
private bool CouldFetchFuel(int slot, int home)
{
    NeedsConfig needs = Needs;
    if (_buildings.AmountOfCategory(home, ResourceCategory.Fuel) + _buildings.ReservedOfCategory(home, ResourceCategory.Fuel) >= needs.HomeFirewoodLow)
        return false;

    int storage = FindStockOfCategory(Store.FromCell[slot], ResourceCategory.Fuel);
    return storage >= 0 && _buildings.FreeWeight(home) >= _data.Resources[_buildings.PreferredFuel(storage)].Weight;
}
```

**Efeito medido.** Os episódios caem de 20,0 para 2,8 (duro) e de 5,4 para 3,5 (normal); as mortes de parados em clima duro de 3714 para 382. **O total de mortes e de colapsos quase não muda**: onde falta lenha ou comida, morre-se na mesma. A exceção é o jogador competente no Fácil duro (21% → 12%, n = 80, no limite do ruído). Sobram 3 a 4 episódios por aldeia que não foram explicados. Corrigir muda o comportamento, por isso há que repetir o equilíbrio.

**Corrigido na tarefa 18.1** (doc 05, D42). A correção final cobre também os casos que a proposta acima não cobria (crianças pequenas e comida fora de alcance). Os “3 a 4 episódios que sobram” eram um erro da medida: a matriz conta como parado quem está no mesmo sítio em dois instantes separados por um dia, e isso acontece a quem faz viagens de ida e volta. A verificação tick a tick (`tools/campaign.sh stuck`) não encontra nenhum. Por isso os números de “parados” desta secção estão um pouco inflacionados.

### F-002 · equilíbrio · alta · O solo esgota-se e quase tudo colapsa entre os anos 8 e 12

**Reproduzir**: `B2_YEARS=12 B2_SEEDS=101-140 tools/campaign.sh matrix` e `tools/campaign-report.py … --yearly`.

**Evidência.** Cada colheita tira 6 de fertilidade (partida cerca de 60, mínimo 5) e o rendimento é proporcional. No bot de referência a fertilidade média cai de 60 para 36–40 em 8 a 10 anos mesmo com campos novos, e para 10 num bot Average aos 12 anos. A população do Fácil Expert sobe até 100 no ano 9 enquanto a comida por pessoa cai de 329 para 84. Sem pousio, ferreiro e campos suficientes colapsam 72–98% até ao ano 12; com os três, 0–45% (tabela da secção A). Nem a ajuda (F1) nem qualquer aviso falam do solo; só o painel do campo e a sobreposição de fertilidade.

**Causa**: mistura de regra do jogo (solo, mecânica pretendida) e falta de comunicação. A parte do bot está em F-003. Mesmo sem o solo se gastar, o bot de referência colapsa em 8–72%, porque planeia poucos campos (1 por 10 pessoas, um agricultor cada).

**Correção proposta**: (a) um passo na ajuda sobre pousio e estrume e outro sobre quantas pessoas um campo alimenta; (b) aviso quando um campo desce abaixo de, por exemplo, 35%; (c) considerar pousio automático opcional; (d) decidir se 6 por colheita é o valor certo (3 ajuda, mas não chega sozinho).

**Em parte tratado na tarefa 18.3** (doc 05, D44): pontos (a) e (b). O pousio automático (c) e o custo por colheita (d) continuam por decidir. O efeito nos colapsos não foi medido: os bots não leem a ajuda nem os avisos.

O ponto (c), pousio automático opcional por campo, **foi feito na tarefa 20.3** (doc 05, D51). O custo por colheita (d) mantém-se.

### F-003 · equilíbrio · alta · O contrato de dificuldade não vê os problemas

**Evidência.** (a) `DifficultyBalanceTests` para no ano 8; o colapso concentra-se do 8 em diante. (b) O `ReferenceBot` nunca constrói um ferreiro: as ferramentas chegam a **zero no ano 4** e todos trabalham a metade da velocidade. (c) Nunca põe campos em pousio. (d) Nas sementes 101–130 falham dois limites (tabela da secção A).

**Causa**: as bandas foram afinadas nas sementes 1–30, com um jogador mais fraco que alguém que siga a ajuda.

**Correção proposta**: ensinar o bot a usar ferreiro e pousio (o código está em `src/Sim.Tests/Campaign/Players.cs`), medir aos 12 anos e com mais sementes, e só depois reafinar.

**Tratado na tarefa 18.4** (doc 05, D45): os dois bots usam ferreiro e pousio e o contrato mede aos 12 anos, com bandas tiradas de 180 aldeias por caso.

### F-004 · bug · alta (probabilidade baixa) · Um ficheiro estragado impede o menu de abrir

**Reproduzir**: pôr na pasta de gravações um `.b2save` com os bytes 16–21 a `0xFF` e abrir o jogo.

**Evidência** (jogo real): `System.FormatException` em `SaveStore.List()` → `MainMenuScreen.Create` → `Main.ShowMainMenu`. O menu não aparece.

**Causa**: `List()` só apanha `InvalidDataException` e `IOException`; `BinaryReader.ReadString` pode lançar `FormatException`. As escritas são atómicas, por isso só acontece com disco corrompido ou ficheiro alheio.

**Correção proposta**: em `ReadSummary` e `Load`, converter `FormatException`, `OverflowException` e `IndexOutOfRangeException` em `InvalidDataException`.

**Corrigido na tarefa 18.2** (doc 05, D43).

### F-005 · equilíbrio · alta · O clima duro pesa mais que a dificuldade

**Reproduzir**: `tools/campaign-matrix.sh`; `tools/campaign-report.py out/campaign/core.csv --by difficulty,skill,climate --where disasters=0` (e o mesmo com `competent.csv`).

**Evidência**: com o bot de referência, Fácil duro colapsa 66% até ao ano 10 (Expert) contra 29–32% em ameno e normal; morrem de frio 39 pessoas por aldeia contra menos de 1. Com o jogador competente: Médio duro 30% contra 1–2%; Difícil duro 61% contra 20–28%.

**Hipótese**: a lenha não chega (sem ferramentas o cortador rende metade) e F-001 agrava. O bot Expert morre mais de frio que o Average porque pára o cortador quando há lenha de sobra e acolhe nómadas.

**Correção proposta**: corrigir F-001 primeiro; depois avaliar um aviso de “lenha para o inverno” em clima duro, ou uma regra de lenha por nível.

**Tratado na tarefa 18.5** (doc 05, D46): a época de crescimento do clima rigoroso subiu 2 °C.

### F-006 · equilíbrio · alta · Com desastres, o Fácil deixa de ser fácil

**Reproduzir**: `tools/campaign-matrix.sh`; `tools/campaign-report.py out/campaign/competent.csv --by difficulty,skill,disasters`.

**Evidência** (jogador competente, n = 240): Fácil Average 10% → **51%**; Médio Average 15% → 63%; Difícil Average 34% → 68%. O Expert, que faz poços, sobe pouco (5% → 13% no Fácil). Cada tornado mata em média 3 a 4 pessoas e destrói 4 a 5 edifícios, igual em todos os níveis. Baixar o consumo quase não ajuda (47% → 35% com 85%).

**Causa**: os desastres têm as mesmas regras nos três níveis.

**Correção proposta**: frequência e força dos desastres por nível (campo novo em `difficulties.jsonc`), por exemplo metade no Fácil.

**Tratado na tarefa 18.5** (doc 05, D46): a frequência dos desastres passou a depender do nível (25 / 50 / 75%).

### F-007 · bug · média · Aluno aparece como “Reformado”

**Evidência**: “Nuno Machado, 10 anos (homem) / Reformado” (`tour-aldeao-na-escola.png`). `IsWorkingAdult` exclui alunos e `GameUi.cs` (painel do aldeão) mostra “Reformado” a qualquer adulto que não trabalha.

**Correção proposta**: tratar `IsPupil` antes (“Aluno”).

**Corrigido na tarefa 18.2.**

### F-008 · equilíbrio · média · A regra dos surtos quase não conta

**Reproduzir**: conjuntos `base` e `ill` da secção 5; `tools/campaign-report.py <ficheiro> --by difficulty --where skill=Expert --where disasters=0`.

**Evidência** (n = 60 por nível, sem desastres, Expert, jogador competente): Difícil com surtos 400% em vez de 220%: 33% contra 35% de colapso; Médio 250% em vez de 150%: 12% contra 13%; Fácil 50% em vez de 100%: 7% contra 7%.

**Causa**: um episódio atinge poucas pessoas (mediana 2–3) e a base é de um surto a cada três anos.

**Correção proposta**: não contar com `outbreakPercent` para diferenciar níveis; ou fazê-lo atuar também no contágio ou na mortalidade.

### F-009 · bug · média · Gravações danificadas podem lançar exceções não apanhadas

**Evidência**: `IndexOutOfRangeException` e `OverflowException` em 4 de 4000 bytes trocados; `FormatException` no cabeçalho. `Main.LoadGame` só apanha `InvalidDataException` e `IOException`.

**Correção proposta**: a de F-004.

**Corrigido na tarefa 18.2**: repetidas as 4000 trocas, só saem `InvalidDataException` ou o mesmo estado.

### F-010 · bug · média · Gravações esmagam-se umas às outras

**Evidência** (`limits.txt`): 19 nomes dão 14 ficheiros. Colidem `Aldeia`/`aldeia` (o disco não distingue maiúsculas), `a/b`/`a_b`, e uma aldeia chamada `autosave` usa o ficheiro da gravação automática. A gravação rápida usa o nome da aldeia: duas partidas com o mesmo nome partilham-na, sem aviso.

**Correção proposta**: reservar `autosave`, acrescentar um número quando o ficheiro é de outra partida, ou pedir confirmação.

**Corrigido em parte na tarefa 18.2** (D43): maiúsculas, caracteres trocados e `autosave`. Continua em aberto o caso de duas partidas com o nome exatamente igual.

**Resto corrigido na tarefa 19.1**: duas aldeias com o mesmo nome em mapas diferentes já têm ficheiros diferentes.

### F-011 · bug · média · Painéis sobrepostos

**Evidência**: o painel do edifício fica por cima da ajuda e dos diálogos de comércio; a barra de recursos tapa o painel de estado (visível já a 1920 e claro a 1280×720, onde “normal summer” fica cortado); o painel de profissões sai pelo fundo; o painel do edifício chega a 900 px de largura.

**Correção proposta**: esconder o painel do edifício com um diálogo aberto, largura máxima com quebra de linha, deslizamento nas profissões, e reservar a largura do painel de estado.

**Corrigido na tarefa 19.1** (doc 05, D47).

### F-012 · equilíbrio · média · Conquistas triviais ou fora de alcance

**Reproduzir**: `B2_YEARS=25 tools/campaign.sh systems` (linha `achievements won`) e `B2_YEARS=30 B2_DIFF=easy B2_SEEDS=501-530 B2_CLIMATE=harsh B2_STYLE=Mountains B2_DIS=0 B2_NAME=mountainmen tools/campaign.sh systems`.

**Evidência**: “Lavrador” ganha-se **no ano 0 em 30 de 30 aldeias no Fácil** (o arranque já traz todas as sementes, árvores e animais). “Gente da serra”: 0 de 30 (o bot não a alcança; não prova que seja impossível). Análise, não medida: “Campo santo” pede 400 sepulturas ao mesmo tempo e elas desfazem-se em 4 a 6 anos, o que exige cerca de 80 mortes por ano.

**Correção proposta**: excluir o que a aldeia trouxe de início (ou não contar no Fácil); rever “Campo santo” para sepulturas acumuladas.

**“Lavrador” corrigido na tarefa 20.2** (doc 05, D50): pede cultivar tudo ao mesmo tempo. “Campo santo” e “Gente da serra” sem alteração.

### F-013 · equilíbrio · média · Morrer de fome ao lado da comida

**Reproduzir**: `tools/campaign-matrix.sh`; as mortes amostradas estão em `out/campaign/core-deaths.txt` (colunas `homeFood`, `warmth`). O exemplo: `B2_DIFF=easy B2_SEEDS=109 B2_YEARS=12 B2_AT=4.78 tools/campaign.sh trace`.

**Evidência**: nas amostras da matriz principal (até 40 mortes por aldeia), 3027 de 59 079 mortes de fome (5%) tinham comida em casa; do total das 59 079, 2442 estavam também a gelar. Exemplo: Fácil, semente 109, ano 4,79, com 14 934 de comida na aldeia e 125 em casa, plano `MoveTo>WarmUp` (CON-02 confirmado).

**Causa**: a gelar, o aquecimento passa sempre à frente da refeição, mesmo com fome a zero; parte é F-001.

**Correção proposta**: comer primeiro quando a casa para onde se vai aquecer tem comida e a fome está a zero.

**Corrigido na tarefa 19.2** (doc 05, D48).

### F-014 · equilíbrio · média · Mortes de frio com lenha em armazém

**Reproduzir**: `tools/campaign-matrix.sh`; `storeFuel` e `homeFuel` em `core-deaths.txt` e `competent-deaths.txt`; casas vazias: `B2_YEARS=20 B2_SEEDS=201-216 tools/campaign.sh invariants` (secção `totals`).

**Evidência** (CON-01): 2298 de 15 391 mortes de frio amostradas (15%) com 50 ou mais de combustível fora das casas; com o jogador competente, 3154 de 8584 (37%). Quase todas tinham a casa sem lenha. As casas vazias guardam em média cerca de 10 de lenha e 9 de comida cada, que ninguém usa.

**Hipótese**: um só morador vai buscar de cada vez (a reservada conta), a viagem é longa, e F-001 pára quem espera.

**Correção proposta**: depois de F-001, voltar a medir; permitir que quem gela aqueça noutra casa com lume; esvaziar casas sem moradores.

**Revisto na tarefa 19.2** (doc 05, D48): quase desapareceu com as correções anteriores; sem alteração própria.

### F-015 · melhoria · média · Não há limites de produção

**Reproduzir**: `B2_STRATEGY=competent B2_SEEDS=101-140 B2_YEARS=12 B2_NAME=soil-competent tools/campaign.sh matrix`; `tools/campaign-report.py out/campaign/soil-competent.csv --yearly` (coluna `tools`).

**Evidência**: com um ferreiro sempre a trabalhar, uma aldeia de 55 pessoas junta 150 a 240 ferramentas; o cortador produz sem fim. Não há comando para limitar (`CommandType`). O original tem limites por recurso.

**Correção proposta**: limite por recurso (comando e painel novos).

**Corrigido na tarefa 21.1** (doc 05, D53): limite por categoria, como no original.

### F-016 · melhoria · média · Textos

**Evidência** (revisão dos ficheiros e capturas): plurais e “de” em falta (“3 lenha a partir de 1 toros”, “1 ferramentas”, “1 vazias”); tratamento misturado (“Clica” e “Clique”); “toros” e “troncos”; “Recolector” (norma antiga) junto de “selecionado”; “Troca justa” quando a aldeia dá 40 e recebe 3; separador “Armazém” ao lado de “O posto não é armazém”; dica de recolha em texto pequeno sem fundo.

**Correção proposta**: formas singular e plural, um só tratamento, um glossário.

**Corrigido na tarefa 19.1** (doc 05, D47).

### F-017 · bug · baixa · Edifício aceite fora do mapa

`PlaceBuildingCommand("wooden_house", int.MaxValue, int.MaxValue, 4, 4)` cria um edifício: `x + width` dá a volta em `CheckPlacement`. A interface não o envia. Correção: comparar `x > Width - width`.

**Corrigido na tarefa 18.2.**

### F-018 · bug · baixa · Troca com listas desencontradas estraga as gravações

Um `TradeCommand` com recursos e quantidades de tamanhos diferentes fica no registo e faz `SaveGame.Capture` lançar `IndexOutOfRangeException` (em `TradeCommands.WritePairs`). A interface não o envia. Correção: rejeitar no construtor ou ao aplicar.

**Corrigido na tarefa 18.2.**

### F-019 · bug · baixa · Marcas de recolha órfãs

**Reproduzir**: `B2_YEARS=20 B2_SEEDS=201-216 tools/campaign.sh invariants` (`task-without-feature`; primeiro caso: Fácil, semente 202, montanhas 384, ano 10,5).

64 casos, em 24 das 144 aldeias de 20 anos, de tarefas sobre uma célula já sem nada. Lido no código: o abate do florestador (`VillagerSystem.Forestry.cs`, `Fell`) e a morte de árvores velhas (`EcologySystem`) limpam a célula sem retirar a tarefa; o fogo e o tornado retiram. Correção: retirar a tarefa nos dois sítios.

Relacionado: há muitas marcas com mais de 2 anos em células não alcançáveis, que nunca serão feitas.

**Corrigido na tarefa 18.2**: de 64 casos para 0 nas mesmas 144 aldeias. A causa era só a morte das árvores velhas; o florestador não corta árvores marcadas, ao contrário do que diz acima. Nas mesmas aldeias, os `stuck-*` (F-001) ficam em 4, todos bombeiros em viagens de balde que duram exatamente um dia (confirmado tick a tick num deles).

### F-020 · melhoria · baixa · Comida presa em locais sem trabalhadores

**Reproduzir**: o mesmo comando de F-019 (`food-stranded-a-year`).

Em 100 de 144 aldeias, uma doca, taberna ou outro local ficou 12 meses ou mais com comida e sem ninguém. Ninguém a vai buscar. Correção: os carregadores esvaziarem locais sem trabalhadores.

**Corrigido na tarefa 19.2** (doc 05, D48).

### F-021 · limitação · baixa · Gravações antigas não detetam danos

**Reproduzir**: `tools/campaign.sh limits` (linhas `oldversion`).

Num ficheiro v31, 633 de 2000 trocas de um byte carregam sem erro com um estado diferente. O `SaveGame` explica porquê (o hash só se verifica na versão atual). Correção possível: guardar um CRC do corpo a partir de agora.

**Corrigido na tarefa 20.1** (doc 05, D49): o carregamento lê o corpo até ao fim e o zlib confere a sua soma, em todas as versões.

### F-022 · limitação · baixa · O tamanho da janela não se pode escolher no passeio

`--window` só funciona com `--bench`; a janela abre sempre maximizada (`window/size/mode=2`), mesmo com `--resolution`. As capturas do passeio são sempre 1920×1018.

**Corrigido na tarefa 19.1** (doc 05, D47).

### F-023 · melhoria · baixa · Montanhas lisas e cunha no rio

Confirmados nas capturas (CON-05, CON-06): montanhas como manchas cinzentas sem relevo no zoom afastado (melhor no inverno) e uma faixa mais clara de aresta reta onde o rio sai do mapa (`bench-longe.png`).

**Corrigido na tarefa 20.4** (doc 05, D52): relevo visual nas montanhas; a faixa era um defeito das sombras suaves de longe, não do rio.

### F-024 · melhoria · baixa · Outros pormenores da interface

Eixos dos gráficos com marcas repetidas ou truncadas; listas sem barra de deslizamento visível; “Carregar jogo” corta a data e a dificuldade; toasts por baixo dos diálogos; “Língua” no separador “Gráficos”.

**Corrigido na tarefa 19.1** (doc 05, D47).

### F-025 · equilíbrio · baixa · Ruínas abandonadas e pragas a vigiar

**Reproduzir**: `B2_YEARS=25 tools/campaign.sh systems` e `B2_YEARS=15 B2_DIFF=easy,hard B2_SEEDS=401-415 B2_NAME=ruins tools/campaign.sh systems`.

Pelo menos um quarto das ruínas (53 de 207, 26%) é abandonado passados 120 dias; a contagem das registadas falha os casos criados e reconstruídos no mesmo tick, por isso é aproximada. À parte, uma aldeia Fácil com cerca de 12 campos tem 2 pragas por ano, contágio incluído: não se demonstrou que contradiga o `config.jsonc` (cerca de 0,8 por ano antes do contágio), mas vale a pena confirmar que é o ritmo desejado.

### F-026 · bug · baixa · Carga perdida ao ir buscar lenha

Encontrado ao corrigir o F-001 e **corrigido na tarefa 18.2**. Um aldeão com frio que leva alguma coisa nas mãos e vai buscar lenha para casa levanta a lenha por cima do que trazia: a carga desaparece. Reproduzido num cenário à mão (5 troncos na mão, passam a 20 de lenha). A frequência em jogo não foi medida. Agora guarda primeiro o que traz.

## 5. Recomendações de dificuldade

> **Desatualizado em parte desde a tarefa 18.4.** Estes números são do jogo 1.0.0 com o bot antigo e o “competente” da campanha. Os atuais estão no doc 05, D45: com eles já não se recomenda mexer no consumo do Difícil. Continuam válidas as observações sobre desastres (F-006) e clima duro (F-005).

**Ordem de trabalho.** Reafinar agora seria afinar sobre um bug e um bot fraco:

1. Corrigir F-001.
2. Explicar e avisar o solo (F-002).
3. Dar ao bot ferreiro e pousio, e alargar o contrato a 12 anos (F-003).
4. Só então ajustar valores.

**Alavancas medidas** (jogador competente no jogo atual; com a correção de F-001 os valores são iguais dentro do ruído; vales, 3 climas, 10 anos). Colapso no fim, Expert **sem desastres** / com desastres:

| Consumo | Fácil | Médio | Difícil |
|---|---|---|---|
| 85% | 3 / 8 | | |
| 100% | **7 / 17** (atual) | | |
| 105% | | 8 / 17 | |
| 120% | | **13 / 27** (atual) | |
| 125% | | | 17 / 25 |
| 135% | | 20 / 33 | |
| 140% | | | **35 / 50** (atual) |
| 150% | | | 42 / 55 |
| 155% | | | 57 / 60 |
| 165% | | | 70 / 73 |

(n = 60 por célula, ±12 pontos.) Como a diferença 140% → 150% cabia no ruído, foi repetida no Difícil, sem desastres, com n = 240 (±6): **140% → 37%, 150% → 44%** de colapso; até ao ano 8, 23% → 32%; população final 48 → 40; só em clima duro, 62% → 71%. É um aumento real mas pequeno.

Os conjuntos (todos `tools/campaign.sh matrix`):

```bash
# comum: B2_STRATEGY=competent B2_CLIMATE=mild,fair,harsh B2_DIS=0,1 B2_SEEDS=101-120 B2_YEARS=10
# base:  (sem mais nada)
# low:   B2_APPETITE=easy:85,medium:105,hard:125
# high:  B2_APPETITE=medium:135,hard:165 B2_DIFF=medium,hard
# ill:   B2_OUTBREAK=easy:50,medium:250,hard:400
# 150, 155: B2_DIFF=hard B2_APPETITE=hard:150 (ou hard:155)
# n = 240: B2_DIFF=hard B2_SKILL=Expert B2_DIS=0 B2_SEEDS=121-180 B2_APPETITE=hard:140 (e hard:150)
# CON-04:  B2_DIFF=hard B2_SKILL=Expert B2_DIS=1 B2_SEEDS=101-180 B2_YEARS=8 B2_APPETITE=hard:140 (e hard:150)
```

O caso conhecido (CON-04), com o bot de referência, Difícil, desastres, clima normal, 8 anos, 80 sementes: 140% → 31%, 150% → 41%.

**Outras alavancas**: surtos, efeito nulo (F-008). Comida perecível, 9 a 24 pontos. Clima duro, 30 a 40 pontos (F-005). Desastres, até 48 pontos para quem não faz poços (F-006).

**Sugestão**, para a meta “Fácil quase não colapsa, Médio perto de 10–20%, Difícil perto de 40–50%” para um bom jogador sem desastres (a meta é decisão do utilizador):

| Nível | Consumo | Surtos | Desastres (novo, por nível) | Porquê |
|---|---|---|---|---|
| Fácil | 100% (manter) | 100% | metade da frequência | Já está nos 0–7%; o que falha são os desastres |
| Médio | 120% (manter; 130% se se quiser mais exigência) | 150% | atual | 13% para um bom jogador, contra 35–56% do bot de referência |
| Difícil | **150%** (de 140%), opcional | 220% | atual | Sobe de 37% para 44% (n = 240). 155% dá cerca de 57% (n = 60, incerto) |

Se não se quiser mexer no consumo: Difícil a 140% já é claramente mais difícil que o Médio (35% contra 13%).

**Células mal calibradas**: clima duro em todos os níveis (sobretudo Fácil duro com o bot de referência, e Difícil duro, 61%); Fácil e Médio com desastres para jogadores médios. Montanhas e tamanho do mapa estão bem.

## 6. O que não foi coberto

- **Som**: não há como ouvir nesta sessão (CON-07).
- **Windows e outros Macs**: o jogo é só para este Mac.
- **Letras do sistema em falta**: só leitura do código.
- **Tamanhos de janela**: apenas a análise do código e uma captura a 1280×720 pelo `bench-render`; os diálogos não foram vistos em janelas pequenas.
- **Conquistas de 300 ou mais habitantes ou de 100 anos**: o bot não chega lá (máximo observado cerca de 170).
- **Matriz completa com todos os cruzamentos a 40 sementes**: tamanhos e perecível só um fator de cada vez, com 20.
- **Pesca, pomares, gado**: sem medição de rendimento própria.
- **Interação real com o rato** (arrastar, clicar em sequência): só o passeio automático.
- **Jogadores humanos**: o “competente” é um bot com três hábitos; um bom jogador fará melhor (por exemplo, rodar culturas e escolher melhor os sítios).
- **Episódios de aldeões parados que sobram** depois da correção experimental: não explicados.
- **Crowds de 300 e 500** para lá do 2.º ano.
