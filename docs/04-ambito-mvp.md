# 04 — Âmbito do MVP (proposta para discussão)

> Estado: **rascunho v0.1**, 6 de dezembro de 2026. Todas as decisões abaixo estão abertas a discussão.
> Base: opção **B** — uma aldeia que cresce sozinha ao longo de 5 anos.

## 1. Objetivo do MVP

Provar que o **loop central** do Banished funciona e é divertido na nossa tecnologia:

> Colocar edifícios → os aldeões trabalham sozinhos → os recursos acumulam → o inverno põe a aldeia à prova → a população cresce ou morre.

**Critério de sucesso:** começar com 4 famílias e conseguir chegar ao ano 5 com cerca de 40 habitantes. Também tem de ser possível perder (por fome ou frio) se o jogador gerir mal.

## 2. Pilares (o que não pode faltar)

1. **Autonomia:** o jogador nunca controla um aldeão diretamente. Só constrói e atribui profissões.
2. **Sobrevivência sazonal:** o inverno é a ameaça principal, não há inimigos.
3. **Economia legível:** o jogador percebe porque falta alguma coisa (painéis e números claros).
4. **Visual calmo e bonito:** câmara fixa a olhar para baixo, estações visíveis (neve, folhas).

## 3. O que entra

### Mundo
| Elemento | MVP |
|---|---|
| Mapa | Um tamanho, **512×512 células** (equivalente ao mapa grande do original), gerado por seed, com rio, floresta, pedra e ferro à superfície. O terreno e a renderização são divididos em chunks de 32×32 |
| Novo jogo | Seed, nome da aldeia e dificuldade **Easy, Medium ou Hard** (ver 3.1) |
| Terreno | Altura variável; água e declives intransitáveis; **sem** terraformação |
| Recursos naturais | Árvores (cortáveis e regeneráveis), pedras soltas, minério de ferro solto, arbustos de bagas |
| Câmara | Pan, zoom e rotação; inclinação limitada como no original |
| Tempo | Pausa, 1×, 2×, 5× e 10×; 12 meses por ano, 4 estações |

### Aldeões
| Elemento | MVP |
|---|---|
| Idades | Criança → adulto → idoso → morte por velhice |
| Necessidades | **Fome**, **calor** (casa com lenha) e **saúde** simples (baixa com fome ou frio) |
| Famílias | Casais vivem numa casa; nascem filhos se houver casa livre e comida |
| Trabalho | Profissões atribuídas pelo jogador (com números como no Banished); os sem profissão são **trabalhadores** que transportam e constroem |
| IA | Pesos de utilidade: comer, aquecer-se, trabalhar, ir para casa |
| Morte | Fome, frio e velhice |

### Recursos (cerca de 8)
- Materiais: **toros**, **lenha**, **pedra**, **ferro**
- Ferramentas: **ferramentas** (desgastam-se e baixam a produtividade sem elas)
- Comida: **bagas/raízes** (recoleção), **trigo** (campo agrícola), **carne de veado** (caça)

### Edifícios (cerca de 12)
| Categoria | Edifícios |
|---|---|
| Casa | Casa de madeira |
| Armazenamento | Pilha de armazenamento (materiais), celeiro (comida e bens) |
| Comida | Cabana de recolector, cabana de caçador, campo agrícola |
| Materiais | Cortador de lenha (toros → lenha), cabana do florestador (planta e abate árvores, gera toros). Como no original, os trabalhadores também abatem as árvores marcadas pelo jogador |
| Indústria | Ferreiro (ferro + toros → ferramentas) |
| Infraestrutura | Estrada de terra, ferramenta de recolha de recursos naturais (marcar árvores/pedras) |
| Gestão | Painel de profissões e painel de estatísticas (sem Town Hall físico) |

### Estações e clima
- Temperatura por mês; no inverno os aldeões consomem mais lenha e arrefecem fora de casa.
- Culturas: semear na primavera, crescer no verão, colher no outono, perder com geada.
- Visual: neve no inverno, árvores sem folhas, cores de outono.

### Interface
- Barra de construção por categorias; pré-visualização de colocação com custo.
- Painel de edifício: trabalhadores, produção, inventário.
- Painel de profissões (+/− por profissão).
- Painel de recursos com totais e um gráfico simples de população e comida.
- Notificações: "falta lenha", "aldeão morreu de fome", "nasceu um bebé".

### Técnico
- Gravar e carregar desde o primeiro dia.
- Simulação headless com testes ("4 famílias sobrevivem ao primeiro inverno com o plano X").
- Todos os edifícios e recursos definidos em ficheiros de dados.

## 3.1 Valores de partida (retirados do original, ver doc 01)

Servem como ponto de partida para o equilíbrio do jogo. Depois afinamos.

**Condições iniciais** (escolhidas no ecrã de novo jogo, adaptadas do original):

| Dificuldade | Famílias | Recursos | Edifícios | Sementes |
|---|---|---|---|---|
| Easy | 6 | Muita comida, lenha, ferramentas e materiais de construção (valores a afinar) | Casas e celeiro já construídos | Trigo |
| Medium | 5 | Quantidades médias (valores a afinar) | Um celeiro | Trigo |
| Hard | 4 (8 adultos e 5 crianças) | 1200 de comida, 100 de lenha, 20 ferramentas, 0 toros, pedra e ferro | Nenhum | Trigo |

Diferenças em relação ao original:
- todas as dificuldades começam com sementes de trigo, porque o MVP não tem comércio para as obter;
- os casacos iniciais do original não existem, porque o MVP não tem roupa;
- o MVP não tem gado.

Os valores exatos de Easy e Medium não foram encontrados nas fontes (ver doc 01, secção 1.2). Vão ser definidos nos testes de equilíbrio.

**Custos dos edifícios** (trabalho / toros / pedra / ferro):

| Edifício | Custo | Trabalhadores | Notas |
|---|---|---|---|
| Casa de madeira | 10 / 16 / 8 / 0 | — | 1 família, até 8 pessoas. Gasta 25 a 30 de lenha por inverno |
| Pilha de armazenamento | gratuita | — | 250 por quadrado, de 2×2 a 10×10 |
| Celeiro | 60 / 48 / 16 / 0 | — | 5×6, capacidade 6000 |
| Cabana de recolector | 45 / 30 / 12 / 0 | 4 | Raio 60 (diâmetro) |
| Cabana de caçador | 45 / 54 / 12 / 0 | 3 a 4 | Raio 67,5 (diâmetro) |
| Campo agrícola | gratuito | 1 por cada 56 quadrados | De 4 a 15 por lado. Cerca de 600 de comida por agricultor por ano |
| Cortador de lenha | 45 / 24 / 8 / 0 | 1 | 1 toro → 3 lenha |
| Cabana do florestador | 45 / 32 / 12 / 0 | 4 | Raio 61 (diâmetro) |
| Ferreiro | 90 / 55 / 32 / 32 | 1 | 1 ferro + 1 toro → 1 ferramenta |
| Estrada de terra | só trabalho | — | +17% de velocidade |

**Constantes da simulação:**
- Velocidade de um aldeão: cerca de 1 quadrado por segundo a 1×. Fora de serviço é 15% mais lenta.
- Envelhecimento: 5 anos de idade por cada ano de jogo. Adulto aos 10 (não há escola no MVP).
- Hipotermia abaixo de 7 °C (45 °F) se o aldeão não chegar a uma casa com lenha.
- Abater uma árvore adulta dá 2 toros (3 se o lenhador for educado).
- Sem ferramentas a produtividade cai muito (os mineiros, por exemplo, ficam cerca de 5× mais lentos).
- Um casal só se forma quando há uma casa vazia. Este é o controlo de população central do jogo.

## 4. O que fica de fora (para versões seguintes)

| Fica para depois | Porquê |
|---|---|
| Comércio, mercados e vendedores | Um sistema inteiro de logística extra |
| Roupa, curtumes, alfaiate | Segunda camada da sobrevivência ao frio |
| Doenças, ervanário, hospital | Exige um modelo de saúde mais rico |
| Felicidade, igreja, taberna, cemitério | O MVP mede só sobrevivência |
| Escola e educação | Modificador de eficiência; fácil de acrescentar |
| Pomares, gado, pesca | Variedade de comida; entram na v0.2 |
| Nómadas | Crescimento alternativo da população |
| Desastres (fogo, tornados) | Camada de tensão extra |
| Casas de pedra, minas, pedreiras, túneis, pontes | Progressão do mid-game |
| Vários tamanhos de mapa e climas | Variedade de partida |
| Mods, achievements | Fora de âmbito em uso pessoal |

## 5. Etapas dentro do MVP

| Etapa | Resultado visível |
|---|---|
| M1 — Mundo | Mapa gerado com terreno, rio, árvores e câmara a funcionar |
| M2 — Um aldeão | Um aldeão anda pelo mapa, corta uma árvore e guarda o toro numa pilha |
| M3 — Construção | Colocar edifícios; trabalhadores transportam materiais e constroem |
| M4 — Necessidades | Fome, calor, casa, lenha; aldeões morrem se faltar |
| M5 — Estações | Calendário, temperatura, campos agrícolas, visual sazonal |
| M6 — População | Famílias, nascimentos, envelhecimento, profissões |
| M7 — Jogo completo | UI completa, gravar/carregar, equilíbrio, critério de sucesso cumprido |

## 6. Melhorias ao motor de jogo (decididas para o MVP)

São melhorias de **profundidade da simulação**, não ajudas de interface. Cada uma tem de ser visível e compreensível para o jogador, mesmo sem tutoriais.

### 6.1 Competências pela prática (substitui a educação binária do original)
- Cada aldeão tem um nível de competência por profissão, de 0 a 100, que sobe enquanto trabalha nela e desce lentamente quando não a pratica.
- A produtividade escala com a competência: um principiante produz cerca de 60% e um mestre cerca de 130% (a afinar). O original dava +33% a +50% a quem fosse "educado".
- Mudar alguém de profissão tem custo real: perde-se a experiência acumulada.
- Os pais transmitem um pequeno bónus inicial aos filhos na profissão que exercem.
- **Fica preparado para depois:** a escola (fora do MVP) acelera a aprendizagem em vez de ser um interruptor.
- **Consequência no motor:** a atribuição de profissões deve preferir quem já tem experiência, e o painel de profissões mostra quem é bom em quê.

### 6.2 Crianças e idosos úteis
- **Crianças** a partir dos 6 anos de idade fazem tarefas leves perto de casa: recolher bagas, transportar cargas pequenas (cerca de 1/3 da capacidade de um adulto). Ganham experiência nessas tarefas.
- **Idosos** a partir dos 60 anos de idade (a afinar): ficam mais lentos e cansam-se mais, perdem força de carga mas mantêm a competência, e podem deixar de trabalhar.
- **Consequência no motor:** as tarefas passam a ter requisitos (força, distância máxima a casa, idade mínima), e a IA de utilidade tem de os respeitar.

### 6.3 Clima variável
- Cada ano tem uma "personalidade" sorteada: inverno suave, normal ou rigoroso; verão normal, seco ou chuvoso.
- A temperatura diária é a média do mês mais uma variação aleatória correlacionada (vagas de frio de vários dias, não ruído dia a dia).
- Neve acumulada no chão abranda o movimento (por exemplo −20% a −40%) e impede a recolha de bagas.
- A seca reduz o rendimento das colheitas; a chuva em excesso também. Geadas tardias na primavera podem matar culturas acabadas de semear.
- **Consequência no motor:** o sistema de clima é uma fonte de eventos para o resto da simulação (crescimento, temperatura das casas, velocidade). Tem de ser determinístico por seed, para ser reproduzível nos testes.

### 6.4 Ecossistema vivo
- **Florestas:** as árvores crescem por fases (rebento → jovem → adulta → velha → morre), espalham sementes para as células vizinhas livres e recuperam sozinhas áreas abandonadas. A floresta densa abranda o movimento.
- **Veados:** manadas com população própria que se reproduzem na primavera, morrem no inverno rigoroso e migram para zonas de floresta tranquilas. Caça a mais esgota a zona, e a cabana de caçador perde rendimento.
- **Arbustos de bagas:** regeneram a cada ano e podem esgotar se colhidos em excesso.
- **Consequência no motor:** é preciso um sistema de "mundo" que atualize milhares de entidades naturais a baixo custo. Usa-se uma atualização espaçada por chunks (por exemplo um chunk de 32×32 por tick, em rotação), e não uma por entidade por tick.

### 6.5 Solo e fertilidade
- Cada célula tem fertilidade de 0 a 100, gerada com o mapa (vales e margens de rios são mais férteis).
- Cada colheita gasta fertilidade; deixar o campo em pousio um ano recupera-a. No futuro, gado e estrume também (fora do MVP).
- O rendimento do campo é proporcional à fertilidade média das células.
- **Consequência no motor:** os campos ganham um estado por estação (cultura plantada ou em pousio), definido pelo jogador, e a UI de colocação mostra a fertilidade do terreno.

### 6.6 O que estas melhorias exigem da arquitetura
- Uma **grelha de dados por célula** (altura, tipo de terreno, fertilidade, neve, ocupação) em arrays compactos, para ser rápida em 512×512 (262 144 células).
- Uma **simulação em camadas com frequências diferentes:** aldeões a cada tick, ecossistema e solo por chunk em rotação, clima uma vez por dia de jogo.
- Um **gerador aleatório por sistema, com seed**, para que um teste reproduza exatamente a mesma partida.

## 7. Questões em aberto

1. **Primeira lista de edifícios:** falta ou sobra algum?
2. **Duração de um ano de jogo** em tempo real a 1×. O wiki diz que a 10× um ano dura cerca de 10 minutos, mas o valor a 1× não está confirmado (doc 01, secção sobre tempo).
3. **Valores de partida de Easy e Medium.**
