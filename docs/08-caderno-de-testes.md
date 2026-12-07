# 08 — Caderno de testes

Campanha de testes à versão 1.0.0 (commit `93df28b`). O objetivo é descobrir, medir e documentar; não se corrige nada. Os resultados e os achados estão em [09-resultados-testes.md](09-resultados-testes.md).

## 0. Como correr

O código de apoio está em `src/Sim.Tests/Campaign/` e só corre quando se pede: `tools/test.sh` continua com os mesmos testes (a entrada é a do `BotSweep`).

```bash
tools/campaign.sh matrix        # ou invariants, saves, limits, systems, perf, trace, stuck
tools/campaign-matrix.sh        # a matriz de dificuldade completa (B2_PARTS=rest para só as secundárias)
tools/campaign-report.py out/campaign/core.csv --by difficulty,skill,climate
```

Os resultados vão para `out/campaign/` (fora do git). Variáveis comuns (listas separadas por vírgulas):

| Variável | Significado | Omissão |
|---|---|---|
| `B2_DIFF` | dificuldades | `easy,medium,hard` |
| `B2_SKILL` | habilidade do bot | `Expert,Average` |
| `B2_CLIMATE` | clima | `fair` |
| `B2_STYLE` | terreno (`Valleys`, `Mountains`) | `Valleys` |
| `B2_SIZE` | lado do mapa | `256` |
| `B2_DIS` / `B2_PER` | desastres / comida perecível (0 ou 1) | `0` / `1` |
| `B2_SEEDS` | sementes (`101-140`) | `101-140` |
| `B2_YEARS` | anos | `10` |
| `B2_STRATEGY` | estratégia (secção B) | `ref` |
| `B2_NAME` | nome do ficheiro de saída | |
| `B2_THREADS` | fios | núcleos − 1 |
| `B2_APPETITE`, `B2_OUTBREAK` | substituem a regra de um nível só nessa corrida (`hard:150`) | |
| `B2_SOIL` | substitui a fertilidade gasta por colheita (experiência) | 6 |

Definições usadas em todo o lado:

- **Colapso no fim**: população final inferior a metade do pico (a definição de `DifficultyBalanceTests`).
- **Já colapsou até ao ano N**: em algum mês antes do fim do ano N a população esteve abaixo de metade do pico até aí. Apanha aldeias que caem e recuperam.
- **Jogador de referência (`ref`)**: o `ReferenceBot` tal como está (Expert ou Average).
- **Jogador competente (`competent`)**: o bot, mais o que a ajuda e o painel do campo pedem a um jogador: um ferreiro, pousio dos campos gastos (abaixo de 35% de fertilidade) e um campo ativo por cada 7 pessoas.
- **Célula principal**: dificuldade × habilidade × clima × terreno × desastres, mapa 256, comida perecível ligada, 40 sementes (101 a 140), 10 anos. O tamanho do mapa e a comida não perecível variam um fator de cada vez, com 20 sementes (101 a 120) e só vales. A matriz inteira com todos os cruzamentos a 40 sementes demoraria várias horas por causa dos mapas grandes.

## A. Dificuldade

| Id | Objetivo | Preparação e comando | Resultado esperado | Passa / falha |
|---|---|---|---|---|
| DIF-01 | Matriz principal com o bot de referência | `tools/campaign-matrix.sh` (ficheiro `core.csv`, 2880 aldeias) | Fácil fácil de manter; Médio pede boas decisões; Difícil mais difícil | Aos 8 anos: Fácil ≤5% (Expert) e ≤15% (Average) de colapsos; Médio e Difícil por ordem crescente |
| DIF-02 | A mesma matriz com o jogador competente | idem (`competent.csv`, 2880 aldeias) | Colapsa menos que o de referência em todos os níveis | Mesmos limites de DIF-01 |
| DIF-03 | Efeito do tamanho do mapa | idem (`sizes.csv`: 384 e 512, vales) | O tamanho não muda a dificuldade | Diferença ≤10 pontos de colapso face a 256 |
| DIF-04 | Efeito da comida perecível | idem (`noperish.csv`) | Sem perecível é um pouco mais fácil | Diferença no sentido certo |
| DIF-05 | Aguentar para lá da janela dos testes (8 anos) | `B2_YEARS=12 B2_SEEDS=101-140 B2_NAME=soil-ref tools/campaign.sh matrix` | Sem queda brusca depois do ano 8 | Colapsos aos 12 anos perto dos dos 8 |
| DIF-06 | Causa dos colapsos tardios (solo, ferramentas, campos) | Como DIF-05 com `B2_STRATEGY=fallow` / `smith` / `farms` / `competent`, e com `B2_SOIL=0` | Identificar o fator dominante | Informativo |
| DIF-07 | Sensibilidade ao consumo de comida e aos surtos | `B2_STRATEGY=competent B2_CLIMATE=mild,fair,harsh B2_DIS=0,1 B2_APPETITE=medium:130,hard:155 tools/campaign.sh matrix` (e outros valores) | Cada subida de consumo aumenta os colapsos | Informativo (base para recomendações) |
| DIF-08 | Contrato existente | `tools/test.sh` | `DifficultyBalanceTests` passa | Passa |

Medidas de cada aldeia (uma linha do CSV): população final, pico e média; mês do primeiro colapso; mortes por causa; ano da primeira morte e do primeiro inverno sem mortes; no início de cada inverno, população, comida e lenha por pessoa, felicidade, saúde, fertilidade média dos campos e ferramentas; mortes de frio ou fome com lenha ou comida em armazém.

## B. Jogadores fracos e estratégias extremas

Comando: `B2_SKILL=Expert B2_SEEDS=101-130 B2_STRATEGY=<lista> B2_NAME=strategies tools/campaign.sh matrix` (fair, vales, 256, 10 anos). As que dependem de nómadas ou fogos correm com `B2_DIS=1`. Cada estratégia é o bot de referência com um hábito por cima, só por comandos. O arranque do bot espera pelas primeiras casas e pelo primeiro celeiro, por isso nenhum hábito os remove antes de essa fase passar.

Desde a tarefa 18.4, `smith`, `fallow` e `competent` são iguais a `ref`: os bots já fazem esses hábitos.

| Id | Estratégia | O que faz | Resultado esperado |
|---|---|---|---|
| EST-01 | `nothing` | Não faz nada | Todos morrem |
| EST-02 | `openonly` | Só joga o 1.º ano | Estagna ou morre |
| EST-03 | `fieldsonly` | Só campos (sem recolha, caça, pesca, pomar, gado) | Frágil |
| EST-04 | `nofields` | Sem campos | Pior que a referência |
| EST-05 | `nofirewood` | Cortador sem ninguém | Colapso no 1.º ou 2.º inverno |
| EST-06 | `nonewhouses` | Sem casas novas depois do 1.º ano | Envelhece e encolhe |
| EST-07 | `nohouses` | Nunca constrói casas (guião próprio: pilha, cortador, recolha, celeiro, campo) | Colapso no 1.º inverno |
| EST-08 | `nohealth` | Sem hospital nem ervanário | Mais mortes por doença |
| EST-09 | `nobarn` | Demole os celeiros depois do arranque | Pior que a referência |
| EST-10 | `morefields`, `farms` | Mais campos (1 por 5 ou 6 pessoas) | Melhor, sem dominar |
| EST-11 | `moregatherers` | Uma cabana de recolha por 15 pessoas | Não deve ser estratégia dominante |
| EST-12 | `housesrush` | Três casas sempre vazias | Boom e risco de fome |
| EST-13 | `fallow`, `smith`, `competent` | Hábitos de bom jogador | Melhor que a referência |
| EST-14 | `nomadsall`, `nomadsnone`, `nowells` | Aceita todos / recusa todos / sem poços (com desastres) | Aceitar todos tem risco; sem poços é pior |

Passa se as más decisões levam ao colapso e nenhuma estratégia simples for muito melhor que jogar bem.

## C. Bugs e invariantes

| Id | Objetivo | Preparação e comando | Verificações | Passa / falha |
|---|---|---|---|---|
| BUG-01 | Invariantes em 20 anos | `B2_YEARS=20 B2_SEEDS=201-216 B2_NAME=inv20 tools/campaign.sh invariants` (144 aldeias, desastres ligados, climas, terrenos e tamanhos 256/384 alternados) | Todos os meses: stocks e reservas ≥0; peso guardado = soma; reservas de obra = carregadores; população = moradores + sem-abrigo; lotação das casas; cônjuges mútuos; necessidades no intervalo; tarefas sem dono ou sem alvo; pegadas sobrepostas; estatísticas coerentes; eventos perdidos. Todos os dias: aldeão com a mesma ação parada ≥10 dias | Nenhuma violação |
| BUG-02 | Invariantes em 30 anos | `B2_YEARS=30 B2_SEEDS=221-226 B2_STRATEGY=competent,fallow,nomadsall B2_NAME=inv30 tools/campaign.sh invariants` | Idem | Idem |
| BUG-03 | Aldeões imóveis | Colunas `standstills` e `standstillDeaths` do CSV: aldeão em `MoveTo` sem avançar nada durante um dia inteiro | Contar episódios e mortes | Zero |
| BUG-04 | Isolar um caso | `B2_SEEDS=203 B2_CLIMATE=harsh B2_DIS=1 B2_YEARS=14 B2_WATCH=22 B2_EVERY=1 B2_WINDOW=13.0925,13.095 tools/campaign.sh trace` (ou `B2_WATCH=-2` para listar os imóveis) | Estado tick a tick | Informativo |
| BUG-05 | Confirmar a causa | Correção experimental numa **cópia** do repositório fora dele (o `src/Sim` não é alterado), mesma matriz: 3 climas × 3 níveis × 2 habilidades × 40 sementes, 12 anos | Menos imóveis e mortes | Informativo |
| BUG-06 | Mortes “evitáveis” | Colunas `coldStocked`, `coldHomeEmpty`, `hungerStocked`, `hungerHomeEmpty` e ficheiro `*-deaths.txt` | Poucas mortes com bens em armazém | Informativo |
| BUG-07 | Aldeões parados, tick a tick (tarefa 18.1) | `tools/campaign.sh stuck` (54 aldeias de 12 anos; `B2_SKILL`, `B2_DIS`, `B2_SEEDS`) | Nenhum plano refeito 20 ticks seguidos; ninguém parado um dia a meio de uma caminhada | Nenhum `replan loop` nem `walking without moving` |

## D. Determinismo e gravações

| Id | Objetivo | Preparação e comando | Passa / falha |
|---|---|---|---|
| DET-01 | Gravar em momentos difíceis | `B2_SEEDS=301-312 B2_NAME=saves tools/campaign.sh saves` (72 aldeias: `competent` e `nomadsall`, desastres ligados, 12 anos). Grava na 1.ª vez de cada momento: fogo, tornado, praga, gado doente, nómadas à porta, mercador atracado, ruínas pendentes, gravidez, doença, obra, comandos por aplicar, viragem de ano, meio do ano | Mesmo hash ao carregar e um ano depois com os mesmos comandos |
| DET-02 | Repetição | Mesmo comando: `Simulation.Replay` de todo o registo | Mesmo hash |
| DET-03 | Gravar o carregado | Mesmo comando: gravar a gravação carregada | Ficheiro igual byte a byte |
| DET-04 | Gravações de referência v7 a v32 | Mesmo comando: carregar, jogar 3 anos, gravar e voltar a carregar | Todas abrem e batem |

## E. Sistemas

Comando base: `B2_YEARS=25 tools/campaign.sh systems` (3 níveis × 30 sementes 401–430, jogador competente, desastres ligados).

| Id | Sistema | Medidas | Passa / falha |
|---|---|---|---|
| SIS-01 | Anos de graça e frequência | Desastres antes do ano 3; fogos, tornados e pragas por 100 anos-aldeia; mortes por tornado | Zero na graça; frequências perto do que `config.jsonc` anuncia |
| SIS-02 | Ruínas | Reconstruídas, abandonadas, pendentes, dias até à obra (`B2_YEARS=15 B2_DIFF=easy,hard B2_SEEDS=401-415 B2_NAME=ruins`) | A maioria reconstruída |
| SIS-03 | Comida perecível | Unidades perdidas por ano e % por mês | Perdas moderadas |
| SIS-04 | Doenças | Pessoas atingidas e mortes por episódio | Surtos limitados |
| SIS-05 | Nómadas | Grupos, aceites, ano do 1.º grupo | Chegam a aldeias com câmara |
| SIS-06 | Comércio | Mercadores por 100 anos-aldeia | Há visitas |
| SIS-07 | Escola | % de adultos com a escola completa | Informativo |
| SIS-08 | Conquistas | Quais se ganham e quando; análise das restantes | Nenhuma ganha no arranque; nenhuma impossível |
| SIS-09 | “Gente da serra” | `B2_YEARS=30 B2_DIFF=easy B2_SEEDS=501-530 B2_CLIMATE=harsh B2_STYLE=Mountains B2_DIS=0 B2_NAME=mountainmen` | Possível de ganhar |
| SIS-10 | Árvores | `B2_TREE_GROWTH=1 dotnet test src/Sim.Tests -c Release --filter TreeGrowthSweep --logger "console;verbosity=detailed"` | Adultas em cerca de 3 anos |
| SIS-11 | Felicidade, estações, clima | Séries anuais do CSV (DIF-01 e 02) | Valores no intervalo, clima duro mais difícil |
| SIS-12 | Pesca, pomares, gado, poços | Só pelos testes unitários e pelas invariantes | Informativo |

## F. Desempenho e orçamentos

| Id | Objetivo | Comando | Passa / falha |
|---|---|---|---|
| DES-01 | Orçamentos e variabilidade | `dotnet run --project src/Sim.Bench -c Release -- --check` 5 vezes, com a máquina parada | Todas dentro do orçamento |
| DES-02 | 300 e 500 aldeões, mapa 512, 3 anos | `tools/campaign.sh perf` | Tick médio ≤300 µs, pior ≤8 ms |
| DES-03 | 30 anos: memória, tamanho e tempos de gravação | idem | Gravação ≤2 MB, cópia ≤4 ms |
| DES-04 | Renderização | `tools/bench-render.sh` | Sem erros do motor, fps estáveis |

## G. Interface e texto

| Id | Objetivo | Como | Passa / falha |
|---|---|---|---|
| UI-01 | Passeio nas duas línguas | `tools/ui-tour.sh --lang=pt` e `--lang=en`; rever as 54 capturas de cada | `TOUR ok`; sem texto cortado, sobreposto ou na língua errada |
| UI-02 | Outros tamanhos de janela | `--window` (só vale com `--bench`) e `--resolution` do Godot | A janela fica do tamanho pedido e nada fica fora |
| UI-03 | Textos | Leitura de `locale/*.jsonc` e dos nomes em `data/` | Sem erros nem inconsistências |
| UI-04 | Letras do sistema em falta | Leitura de `GameTheme.cs` (não dá para as remover) | Há alternativa |
| UI-05 | A ajuda ensina o essencial | Leitura das chaves `help.*` | Solo, ferramentas e comida por pessoa explicados |

## H. Entradas inválidas e limites

Comando: `tools/campaign.sh limits`.

| Id | Objetivo | Casos | Passa / falha |
|---|---|---|---|
| LIM-01 | Tamanhos de mapa | 0, negativo, 16, 31, 32, 48, 64, 96, 128, 100×77, 640, 1024 | Recusa clara ou joga |
| LIM-02 | Comandos que a interface nunca manda | Demolir o que não existe, áreas fora do mapa, números extremos, 1000 e 20 000 num tick, matrizes incoerentes | Sem exceção; grava e carrega igual |
| LIM-03 | Nomes de gravação | Vazio, `..`, `/`, maiúsculas, `autosave`, emoji, 255+ letras | Grava sem esmagar outra gravação |
| LIM-04 | Ficheiros danificados | Truncados, um byte trocado (cabeçalho, corpo, versão antiga), versões futuras (`B2_FUZZ=4000`) | Só `InvalidDataException` ou `IOException` (as que o jogo apanha) |
| LIM-05 | Velocidades | Leitura de `SimRunner` (0, 1, 2, 5, 10, com o índice limitado) | Sem valores fora da lista |

## I. Coisas já conhecidas, a confirmar com números

| Id | Questão | Onde se mede |
|---|---|---|
| CON-01 | Adultos a gelar sozinhos com lenha em casa de outros | BUG-03 a BUG-06 |
| CON-02 | Fome e frio ao mesmo tempo | BUG-04, BUG-06 |
| CON-03 | Colapsos tardios nos anos 6 e 7 | DIF-01, DIF-05 |
| CON-04 | Difícil com desastres (150% e 140% de consumo) | DIF-07 |
| CON-05 | Montanhas como mancha cinzenta | UI-01, capturas de `bench-render` |
| CON-06 | Cunha de água onde o rio sai do mapa | idem |
| CON-07 | Sons nunca ouvidos | Não coberto: não há como ouvir nesta sessão |
