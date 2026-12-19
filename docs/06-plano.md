# 06 — Plano detalhado de desenvolvimento

> Estado: **em vigor**, 6 de dezembro de 2026.
> Âmbito do MVP: [04-ambito-mvp.md](04-ambito-mvp.md). Arquitetura e regras: [05-arquitetura.md](05-arquitetura.md).

## Como ler este plano

- O trabalho divide-se em **fases**. Cada fase termina com algo que se pode ver e jogar.
- Cada tarefa tem um identificador (por exemplo `2.4`), o que deve ser feito e como se verifica.
- **S** indica trabalho na simulação, **J** no projeto Godot, **D** em dados ou documentação.
- Toda a tarefa segue a "definição de feito" do doc 05 (testes, orçamentos, gravação, documentação).
- As fases 1 a 7 são o MVP. As fases 8 em diante são as versões seguintes.

| Fase | Resultado | Estado |
|---|---|---|
| 0 | Fundações | **Concluída** |
| 1 | Mundo interativo | **Concluída** (exportação real feita em 7.12) |
| 2 | Primeiro aldeão | **Concluída** |
| 3 | Construção | **Concluída** |
| 4 | Necessidades e sobrevivência | **Concluída** |
| 5 | Estações, agricultura e solo | **Concluída** |
| 6 | População e competências | **Concluída** |
| 7 | MVP completo | **Concluída** (exportação 7.12 feita na Fase 21) |
| 8 | Variedade alimentar | **Concluída** |
| 9 | Roupa, pedra e minério | **Concluída** |
| 10 | Saúde e felicidade | **Concluída** |
| 11 | Línguas, comércio e mercados | **Concluída** |
| 12 | Educação, nómadas e câmara | **Em curso** |
| 13 e 14 | Versões seguintes | |

---

## Fase 0 — Fundações (concluída)

| # | Tarefa | Verificação |
|---|---|---|
| 0.1 | Instalar Godot 4.7.2 .NET; confirmar .NET 10 | `Godot --version` |
| 0.2 | Repositório git, solução, regras de compilação, `.editorconfig` | `tools/test.sh` |
| 0.3 | **S** Gerador aleatório determinístico por sistema, hashing, ruído | Testes `RngTests` |
| 0.4 | **S** `WorldGrid` em camadas, com chunks e versões | Testes `MapGeneratorTests` |
| 0.5 | **S** Gerador de mapa: relevo, rio, montanhas, fertilidade, floresta, pedra, ferro, bagas, local de início | 4 seeds validadas a 512×512 |
| 0.6 | **S** Calendário (12 meses, 4 estações) | `SimClockTests` |
| 0.7 | **S** Clima: personalidade do ano, temperatura diária, neve | `ClimateTests` |
| 0.8 | **S** Ecossistema: crescimento, sementes e morte de árvores; arbustos | `EcologyTests` |
| 0.9 | **S** Dados em JSON com validação (8 recursos, 10 edifícios, 3 climas, 3 dificuldades) | `GameDataTests` |
| 0.10 | **S** Ciclo de simulação, comandos, eventos, hash do estado | `DeterminismTests` |
| 0.11 | **S** Gravar e carregar com verificação | `SaveGameTests` |
| 0.12 | **S** Conectividade e A* | `NavigationTests` |
| 0.13 | **S** Medições com orçamentos | `Sim.Bench --check` |
| 0.14 | **J** Terreno por chunks, água, luz e sombras | Captura de ecrã |
| 0.15 | **J** Árvores e pedras por `MultiMesh`, com modelos simplificados à distância | 120 FPS a 2560×1440 |
| 0.16 | **J** Câmara, HUD, controlo de velocidade | Jogar com `tools/run.sh` |
| 0.17 | **J** Benchmark automático de renderização | `tools/bench-render.sh` |
| 0.18 | **D** Documentos de arquitetura e plano | Este ficheiro |

---

## Fase 1 — Mundo interativo

**Objetivo:** o jogador explora o mapa, vê as estações passar, percebe o terreno e começa, grava e carrega jogos.

| # | Tarefa | Verificação |
|---|---|---|
| 1.1 | **J** Converter a posição do rato em célula do mapa (raio contra o relevo) e mostrar um cursor de célula | O cursor segue o rato em qualquer zoom e rotação |
| 1.2 | **J** Painel de informação da célula: terreno, fertilidade, elemento natural e respetivo estado | Clicar numa árvore mostra espécie e idade |
| 1.3 | **J** Sistema de sobreposições: textura de dados 512×512 lida por um shader do terreno. Primeiras sobreposições: grelha, fertilidade, transitável | Tecla para alternar; custo abaixo de 0,2 ms |
| 1.4 | **J** Shaders próprios para terreno e árvores, com parâmetros globais de estação e neve | Substituem os materiais padrão sem perder FPS |
| 1.5 | **J** Estações visíveis: tons de outono, folhosas sem folhas no inverno, neve no chão e nas copas conforme `SnowDepth` | Correr um ano a 10× e ver as quatro estações |
| 1.6 | **J** Água com ondulação animada e margem suavizada | Captura de ecrã |
| 1.7 | **J** Câmara: zoom centrado no cursor, arrastar o mapa com o rato, limites nas margens | Teste manual |
| 1.8 | **J** Base da interface: tema (tipo de letra, painéis, cores), escala automática por resolução | Legível a 1440p e num ecrã Retina |
| 1.9 | **J** Menu principal e ecrã de novo jogo: nome, seed, terreno, clima, dificuldade | Criar jogos com opções diferentes |
| 1.10 | **J** Empacotar `data/` no jogo e lê-los através do Godot quando exportado | Uma `.app` exportada arranca sem o repositório |
| 1.11 | **J** Gravar, carregar e gravação automática, em `~/Library/Application Support/Emberfold` | Gravar, sair, carregar e continuar |
| 1.12 | **S** Registo de comandos na gravação, para repetir um jogo desde o início | Teste: repetir os comandos dá o mesmo hash |
| 1.13 | **J** Painel de depuração (tecla F3): tempos por sistema, chunks reconstruídos, memória | Visível em jogo |

**Pronto quando:** se começa um jogo pelo menu, se percorre o mapa durante um ano de jogo com as estações a mudar, e se grava e carrega sem diferenças.
**Desempenho:** 120 FPS a 1440p em todas as vistas, com os shaders novos.

**Resultado (6 de dezembro de 2026):**
- Todas as tarefas feitas e verificadas por `tools/test.sh` (42 testes), `tools/bench-render.sh` (fotografias das quatro estações e das sobreposições) e `tools/ui-tour.sh` (menus, controlos da câmara, gravar, carregar).
- **Por confirmar pelo utilizador:** os gestos reais do trackpad (dois dedos e pinça). Os testes enviam os eventos que o macOS deveria gerar, mas só o hardware confirma.
- **Desvios:**
  - 1.10: os dados vão dentro do projeto e são lidos por `res://`. A exportação de uma `.app` real ficou para 7.12, porque exige os modelos de exportação do Godot.
  - Desempenho: 113 FPS no zoom máximo (meta 120). O GPU tem margem (ver doc 05); fica para 7.11.
- **Extra:** teste automático da interface (`tools/ui-tour.sh`), medição de alocações no benchmark e modo de stress do GPU (`--render-scale=2`).

---

## Fase 2 — Primeiro aldeão

**Objetivo:** um aldeão anda pelo mapa, abate as árvores marcadas pelo jogador e leva os toros para uma pilha.
Esta fase define a arquitetura dos agentes. É a mais importante depois das fundações.

| # | Tarefa | Verificação |
|---|---|---|
| 2.1 | **S** Armazém de entidades para aldeões: arrays por campo, identificadores estáveis com geração, criação e remoção adiadas para o fim do tick | Testes de criação, remoção e reutilização de identificadores |
| 2.2 | **S** Inventários: quantidades por recurso, com limite por peso | Testes de adicionar, retirar e exceder |
| 2.3 | **S** Camada de ocupação no mapa (que edifício ocupa cada célula) e invalidação da conectividade | Colocar uma pilha bloqueia o caminho e atualiza as regiões |
| 2.4 | **S** Movimento ao longo de um caminho: posição em célula mais progresso em inteiros; velocidade conforme o custo do terreno | Teste: percorre 100 células no número de ticks esperado |
| 2.5 | **S** Serviço de caminhos: fila de pedidos com orçamento por tick; resposta sempre no mesmo tick relativo, para manter o determinismo | Teste com 300 pedidos simultâneos |
| 2.6 | **S** Grafo grosseiro por chunks para estimar distâncias a pé, atualizado localmente | Erro médio abaixo de 15% face ao A* |
| 2.7 | **S** Quadro de tarefas: tarefas com local, tipo e idade; reserva por um aldeão; limite de distância que cresce com a idade da tarefa (lição do original) | Teste: a tarefa mais próxima é escolhida primeiro |
| 2.8 | **S** Fila de ações por aldeão: ir para, trabalhar durante N ticks, apanhar, largar | Teste de sequência completa |
| 2.9 | **S** Comando "marcar recolha" (árvores, pedra, ferro numa área) e comando "colocar pilha". **Atenção:** hoje a gravação não inclui comandos ainda na fila; gravar logo a seguir a uma ordem perdê-la-ia. Gravar também a fila pendente (ou aplicá-la antes de gravar) | Teste de cenário, incluindo gravar com um comando pendente |
| 2.10 | **S** Comportamento de trabalhador: escolher tarefa, ir, abater (2 toros por árvore adulta), levar à pilha mais próxima | **Cenário:** 1 aldeão, 10 árvores marcadas, a pilha fica com 20 toros |
| 2.11 | **J** Desenhar aldeões com `MultiMesh`, interpolando entre ticks | Movimento suave a 120 FPS e a qualquer velocidade |
| 2.12 | **J** Selecionar um aldeão, seguir com a câmara, painel com nome e "o que está a fazer" | Teste manual |
| 2.13 | **J** Ferramenta de recolha: arrastar um retângulo; árvores marcadas ficam assinaladas | Teste manual |
| 2.14 | **J** Sobreposições de depuração: caminho do aldeão selecionado, tarefas pendentes | Tecla de depuração |
| 2.15 | **S** Medição com 300 aldeões a executar tarefas aleatórias | Tick médio abaixo de 0,3 ms; zero alocações |

**Pronto quando:** o cenário 2.10 passa nos testes e se vê a acontecer no jogo.

**Resultado (6 de dezembro de 2026):**
- Todas as tarefas feitas. 65 testes, incluindo 1 aldeão + 10 árvores = 20 toros, gravar a meio do trabalho com um comando pendente e continuar igual, e repetição com aldeões.
- `tools/ui-tour.sh` faz o circuito completo pela interface: coloca uma pilha e marca árvores com o rato, deixa os aldeões trabalhar e confirma que os toros chegam ao armazém; seleciona um aldeão clicando nele.
- 300 aldeões a trabalhar: 79 µs por tick em média (meta 300 µs); **zero memória alocada no segundo ano de jogo** (o primeiro ano aloca 332 KB enquanto os buffers crescem até ao tamanho de trabalho).
- Renderização com 300 aldeões a trabalhar (`tools/bench-render.sh 2560x1440 --crowd`): 112 a 120 FPS.
- Dentro do jogo um tick com 300 aldeões custa 128 µs seguido e 0,2 a 0,8 ms quando corre isolado entre fotogramas (cache fria). No pior caso a 10× são cerca de 0,4 ms por fotograma; fica para 7.11 (por exemplo, um índice de tarefas por chunk em vez de percorrer todas).
- **Diferenças face ao plano:**
  - todos os colonos são trabalhadores adultos; crianças e famílias completas vêm na Fase 6;
  - os bens iniciais ficam numa carroça dos colonos (não construível) que só dá bens: os aldeões nunca entregam nela, por isso as pilhas são necessárias desde o início;
  - a falha de 2.9 (comandos pendentes não gravados) ficou resolvida.
- **Para a Fase 3:** os edifícios das dificuldades Fácil e Médio (casas, celeiro) ainda não são colocados no início (tarefa 6.4).
**Riscos:** o custo do A* com muitos pedidos (mitigado por 2.5 e 2.6); o determinismo se algum dia os caminhos forem calculados noutra thread (por isso 2.5 fixa o tick de resposta).

---

## Fase 3 — Construção

**Objetivo:** o jogador coloca edifícios; os trabalhadores levam os materiais e os construtores erguem-nos.

| # | Tarefa | Verificação |
|---|---|---|
| 3.1 | **S** Armazém de entidades para edifícios: tipo, posição, rotação, estado (planeado, em obra, concluído) | Testes |
| 3.2 | **S** Regras de colocação: terreno, declive, ocupação, distância às margens; edifícios redimensionáveis. **Atenção:** (a) um edifício que bloqueia não pode prender aldeões que estejam nas células (empurrá-los para fora ou recusar); (b) quando a topologia muda, incrementar a versão dos chunks afetados, para o tom cinzento de "inalcançável" das árvores marcadas se atualizar | Testes com casos válidos e inválidos, incluindo aldeão dentro da área |
| 3.3 | **S** Obras: lista de materiais em falta, tarefas de entrega, trabalho de construção depois de tudo entregue | **Cenário:** casa de madeira construída com 16 toros e 8 pedras |
| 3.4 | **S** Profissão de construtor (a primeira profissão além de trabalhador) | Só construtores fazem o trabalho de obra |
| 3.5 | **S** Pausar e cancelar obras; demolir com devolução parcial de materiais | Testes |
| 3.6 | **S** Armazenamento: pilha (materiais) e celeiro (comida e bens), com capacidade e tipos aceites | Testes de capacidade |
| 3.7 | **S** Estrada de terra: camada própria no mapa, reduz o custo de movimento (+17% de velocidade) | O A* prefere a estrada |
| 3.8 | **S** Limpeza automática do terreno da obra (árvores e pedras no local) | Cenário |
| 3.9 | **J** Menu de construção por categorias, com atalhos de teclado | Teste manual |
| 3.10 | **J** Pré-visualização de colocação: verde ou vermelho, custo, rotação com R | Teste manual |
| 3.11 | **J** Modelos provisórios para os 10 edifícios do MVP, gerados em código, com estados de obra | Captura de ecrã |
| 3.12 | **J** Painel do edifício: estado da obra, materiais entregues, botões de pausar e demolir | Teste manual |
| 3.13 | **J** Desenhar estradas no terreno (pela textura de dados de 1.3) | Captura de ecrã |

**Pronto quando:** se constrói uma casa, um celeiro e uma estrada a ligá-los, e a aldeia fica gravada e carregada corretamente.

**Resultado (6 de dezembro de 2026):**
- Todas as tarefas feitas. 82 testes, incluindo: casa construída com exatamente 16 toros e 8 pedras; terreno limpo antes de construir; pausar e retomar; cancelar devolve tudo; demolir devolve metade; aldeão dentro do edifício não fica preso; estrada 17,6% mais rápida; ponte liga as margens; árvores não nascem em estradas; grafo grosseiro reconstruído igual ao vivo depois de construir; gravar a meio de obras e continuar igual.
- **Critério cumprido no jogo real:** `tools/ui-tour.sh` (jogo Médio) coloca uma casa e uma estrada com as ferramentas, junta um celeiro, deixa a aldeia trabalhar até casa e celeiro ficarem concluídos e ligados pela estrada (dia 36), abre o painel do edifício e confirma que gravar e carregar dá o mesmo estado.
- `tools/bench-render.sh` fotografa todos os edifícios do MVP concluídos (`out/bench-edificios.png`).
- O celeiro ainda não tem função: nada produz comida ou ferramentas, e os bens não saem da carroça. Está marcado "função na próxima fase".
- **Decisões do utilizador:** ponte de madeira já nesta fase (Q1); todos os edifícios no menu, os que ainda não fazem nada marcados "função na próxima fase" (Q5).
- **Diferenças face ao plano:**
  - estradas e pontes são feitas pelos construtores (no original, os construtores fazem as pontes; quem faz as estradas não está documentado);
  - as devoluções de demolições vão diretas para o armazém, sem transporte;
  - o modo Difícil não traz pedra: a primeira casa espera pela recolha de pedras (como no original).
- Desempenho mantido: 300 aldeões a 80 µs por tick; 115 FPS no zoom máximo.

---

## Fase 4 — Necessidades e sobrevivência

**Objetivo:** os aldeões precisam de comer e de se aquecer, e morrem se a aldeia falhar. É aqui que nasce o jogo.

| # | Tarefa | Verificação |
|---|---|---|
| 4.1 | **S** Necessidades por aldeão: fome, calor, saúde; constantes em `config.jsonc` | Testes |
| 4.2 | **S** Casas: atribuição de moradores, inventário da casa (comida e lenha) | Testes |
| 4.3 | **S** Decisão por prioridades com limiares: comer, aquecer-se, abastecer a casa, ir buscar ferramenta, trabalhar ("descansar" fica para a felicidade, fora desta fase) | Teste: um aldeão com fome interrompe o trabalho |
| 4.4 | **S** Comer: da casa; se vazia, do celeiro mais próximo; refeição de emergência em caminhadas longas | Cenário |
| 4.5 | **S** Aquecimento: a casa consome lenha conforme a temperatura; hipotermia abaixo de 7 °C sem abrigo aquecido | **Cenário:** sem lenha no inverno, os aldeões morrem de frio |
| 4.6 | **S** Morte por fome e por frio; remoção da entidade; evento | Cenário |
| 4.7 | **S** Cortador de lenha: 1 toro dá 3 de lenha | Cenário |
| 4.8 | **S** Recolector: bagas dos arbustos no raio de trabalho; os arbustos esgotam-se e regeneram | Cenário |
| 4.9 | **S** Veados como entidades: manadas que se deslocam em floresta tranquila | Teste de população |
| 4.10 | **S** Caçador: caça veados no raio de trabalho | Cenário |
| 4.11 | **S** Ferramentas: desgaste com o uso; produtividade reduzida sem ferramenta | Teste |
| 4.12 | **S** Ferreiro: 1 ferro mais 1 toro dão 1 ferramenta | Cenário |
| 4.13 | **S** Profissões dos edifícios de produção e atribuição de trabalhadores a edifícios | Testes |
| 4.14 | **J** Ícones sobre aldeões e casas (fome, frio), como no original | Teste manual |
| 4.15 | **J** Registo de acontecimentos e notificações (falta lenha, morreu de fome…) | Teste manual |
| 4.16 | **J** Painel de recursos com totais | Teste manual |
| 4.17 | **J** Painel de profissões (mais e menos por profissão) | Teste manual |
| 4.18 | **S** "Bot" de teste: uma ordem de construção fixa que joga sozinha | **Cenário:** 4 famílias sobrevivem ao primeiro inverno com o plano de referência |

**Pronto quando:** o cenário 4.18 passa e, sem lenha ou comida, a aldeia morre.
**Desempenho:** tick médio abaixo de 0,3 ms com 100 aldeões.

---

## Fase 5 — Estações, agricultura e solo

**Objetivo:** o ciclo anual completo, com as melhorias de clima, solo e ecossistema.

| # | Tarefa | Verificação |
|---|---|---|
| 5.1 | **S** Campos agrícolas: semear na primavera, crescer, colher no outono; 1 agricultor por 56 células | **Cenário:** um campo dá cerca de 600 de comida por agricultor |
| 5.2 | **S** Geada: mata culturas por colher; geada tardia mata sementeiras | Teste com clima rigoroso |
| 5.3 | **S** Solo: cada colheita gasta fertilidade; o pousio recupera-a; rendimento proporcional à fertilidade | Teste ao longo de 5 anos |
| 5.4 | **S** Comando para alternar um campo entre cultura e pousio | Teste |
| 5.5 | **S** Efeitos do clima: verão seco e chuvoso alteram o rendimento | Teste |
| 5.6 | **S** Neve no chão abranda o movimento e impede a recolha de bagas | Teste |
| 5.7 | **S** Florestador: planta e abate árvores no raio de trabalho | Cenário de floresta sustentável |
| 5.8 | **S** Veados: reprodução na primavera, mortes em invernos rigorosos, migração, esgotamento por caça | Teste de população a 10 anos |
| 5.9 | **S** Afinar a ecologia das florestas com lenhadores ativos (equilíbrio a 20 anos) | Teste |
| 5.10 | **J** Campos visíveis: fases de crescimento, cor da cultura, pousio | Captura de ecrã |
| 5.11 | **J** Sobreposição de fertilidade ao colocar um campo; painel do campo | Teste manual |
| 5.12 | **J** Indicador do carácter do ano (inverno e verão) no HUD | Teste manual |

**Pronto quando:** uma aldeia com campos, recolectores e caçadores atravessa três anos, incluindo um inverno rigoroso.

---

## Fase 6 — População e competências

**Objetivo:** a aldeia cresce sozinha, com famílias, gerações e as melhorias de competências e idades.

| # | Tarefa | Verificação |
|---|---|---|
| 6.1 | **S** Idades: 5 anos de idade por ano de jogo; criança, adulto, idoso; morte por velhice | Teste |
| 6.2 | **S** Famílias: um casal só se forma havendo uma casa vazia | Teste: sem casas livres, a população estagna |
| 6.3 | **S** Nascimentos: gravidez, espaço na casa, comida suficiente | Teste |
| 6.4 | **S** Condições iniciais por dificuldade: famílias, recursos, edifícios já construídos | Três cenários de arranque |
| 6.5 | **S** Competências: nível de 0 a 100 por profissão, sobe com a prática, desce sem ela; produtividade de 60% a 130% | Teste |
| 6.6 | **S** Atribuição de profissões prefere quem tem mais competência; mudar de profissão perde experiência | Teste |
| 6.7 | **S** Os filhos herdam um pequeno bónus na profissão dos pais | Teste |
| 6.8 | **S** Crianças a partir dos 6 anos: tarefas leves perto de casa, carga reduzida | Teste |
| 6.9 | **S** Idosos: mais lentos, menos carga, mantêm competência, podem reformar-se | Teste |
| 6.10 | **S** Requisitos por tarefa (força, distância máxima a casa, idade mínima) | Teste |
| 6.11 | **J** Painel do aldeão: idade, família, casa, competências | Teste manual |
| 6.12 | **J** Painel de profissões mostra a competência média e quem é melhor em quê | Teste manual |
| 6.13 | **J** Modelos provisórios distintos para crianças, adultos e idosos | Captura de ecrã |
| 6.14 | **S** "Bot" de teste a 5 anos | **Cenário:** de 4 famílias a cerca de 40 habitantes no ano 5 |

**Pronto quando:** o cenário 6.14 passa nas três dificuldades.
**Desempenho:** tick médio abaixo de 0,5 ms com 300 aldeões.

---

## Fase 7 — MVP completo (concluída)

**Objetivo:** um jogo que se joga do início ao fim, equilibrado e apresentável.

| # | Tarefa | Verificação |
|---|---|---|
| 7.1 | **J** Painel de estatísticas com gráficos: população, comida, lenha | Teste manual · **feito** (K; histórico na gravação v8) |
| 7.2 | **J** Painéis de todos os edifícios: trabalhadores, produção, inventário | Teste manual · **feito** |
| 7.3 | **J** Sobreposição dos raios de trabalho ao colocar e ao selecionar edifícios | Teste manual · **feito** |
| 7.4 | **J** Ecrã de opções: qualidade gráfica, volume, teclas | Teste manual · **feito** |
| 7.5 | **J** Ajuda no jogo: lista de controlos e dicas dos primeiros passos | Teste manual · **feito** (F1) |
| 7.6 | **J** Primeira passagem de arte: modelos gerados para edifícios, aldeões, árvores e animais, no estilo do original | Capturas de ecrã · **feita** antes da fase (doc 05, D20) |
| 7.7 | **J** Animações simples: andar, trabalhar, transportar | Teste manual · **feito** (sem ferramentas nas mãos) |
| 7.8 | **J** Som: ambiente por estação, sons de trabalho, interface | Teste manual · **feito** (gerado em código) |
| 7.9 | **S** Equilíbrio: ajustar os dados até os "bots" de referência sobreviverem em Hard e prosperarem em Easy | Cenários automáticos nas três dificuldades: o bot chega ao ano 5 sem mortes (Difícil 32 a 48 habitantes, Médio 40 a 60, Fácil 48 a 72) e uma aldeia abandonada morre (`LosingTests`) · **feito** |
| 7.10 | **S** Decidir a duração do ano (era 60 minutos a 1×) com base em jogo real | **Decidido:** 30 minutos a 1× (3 a 10×), 20 ticks por segundo; o equilíbrio não muda |
| 7.11 | **S+J** Passagem de desempenho com 300 aldeões e aldeia grande; perfil e correções | Metas do doc 05 cumpridas · **feito**: 61 a 84 FPS, três níveis de detalhe das árvores. **Adiado:** o custo do tick isolado entre fotogramas (cache fria, 0,5 a 1,2 ms; menos de 2 ms por fotograma a 10×); correr a simulação noutro fio fica para depois |
| 7.12 | **J** Exportar a `.app` para macOS, com ícone; assinatura local para uso pessoal. Instalar os modelos de exportação do Godot 4.7.2 (.NET) e acrescentar `data/*.jsonc` ao filtro de inclusão da exportação (o Godot não exporta extensões que não conhece) | A app abre com duplo clique, fora do repositório, e carrega os dados · Adiada por decisão do utilizador; **feita na Fase 21** (`tools/export.sh`, doc 05, D54) |
| 7.13 | **S** Compatibilidade de gravações: teste que carrega uma gravação de referência de cada versão | Teste (`CompatibilityTests`, ficheiros em `src/Sim.Tests/saves/`) · **feito** (v7 e v8) |
| 7.14 | **D** Atualizar toda a documentação e escrever as notas da versão | Revisão · **feito** ([07-notas-da-versao.md](07-notas-da-versao.md)) |

**Pronto quando:** se cumpre o critério do doc 04: começar com 4 famílias, chegar ao ano 5 com cerca de 40 habitantes, e ser possível perder.

---

## Versões seguintes

Cada fase acrescenta um sistema do original que ficou fora do MVP. A ordem pode mudar.

### Fase 8 — Variedade alimentar (concluída)

**Objetivo:** comer de vários grupos de alimentos (cereais, vegetais, fruta, proteína) com culturas, pomares, pesca e gado, e uma dieta variada a contar para a saúde.

**Decisão (utilizador, dezembro de 2026):** além do que cada dificuldade traz (Fácil: tudo; Médio: parte; Difícil: só trigo), os recolectores encontram de vez em quando sementes selvagens e rebentos de fruteira, e os caçadores podem trazer um animal perdido. Na Fase 11 o comércio passa a ser outra fonte.

| # | Tarefa | Verificação |
|---|---|---|
| 8.3 | **S** Pesca: cais de pesca na margem, rendimento pela água no círculo, peixe que se esgota e recupera | Teste: mais água dá mais peixe; dois cais sobrepostos esgotam o peixe; o peixe recupera · **feito** |
| 8.1 | **S** Mais culturas (feijão, couve, milho, batata, abóbora…) com graus-dia, resistência à geada e rendimento próprios; cultura escolhida por campo (comando novo); sementes por dificuldade e encontradas pelos recolectores | Testes: cada cultura amadurece no seu tempo; a abóbora aguenta a geada que mata o trigo; comando com teste de repetição · **feito** |
| 8.6 | **S** Grupos de alimentos e dieta: cada aldeão come o grupo que comeu há mais tempo; a falta de grupos baixa a saúde máxima | Teste: com quatro grupos a saúde chega ao máximo, com um só fica abaixo; bots sem mortes · **feito** |
| 8.2 | **S** Pomares: árvores de fruto que levam anos a dar fruta, envelhecem e são replantadas; lenhadores e silvicultores nunca as cortam | Testes: sem fruta nos primeiros anos, fruta depois; o silvicultor não toca no pomar · **feito** |
| 8.4 | **S** Gado: pastos com vacas, ovelhas ou galinhas (contagem por pasto), reprodução até à capacidade, abate do excedente; carne, ovos, lã e couro | Testes: o rebanho cresce até ao limite do pasto; o pastor abate e recolhe os produtos · **feito** |
| 8.5 | **S** Estrume: os campos perto de um pasto recuperam fertilidade todos os anos | Teste: campo junto a um pasto mantém a fertilidade; longe, perde-a · **feito** |
| 8.7 | **J** Modelos (culturas, fruteiras, cais, animais no Blender), painéis e sobreposições correspondentes, entregues com cada tarefa | Capturas `--art` e percurso de UI · **feito** |

**Pronto quando:** o bot de referência chega ao ano 5 sem mortes nas três dificuldades usando pelo menos duas culturas e uma segunda fonte de proteína; os testes de derrota continuam a passar; as gravações das versões anteriores abrem.
**Desempenho:** cada sistema novo tem medição e orçamento no `Sim.Bench`; tick médio com 300 aldeões abaixo de 0,3 ms.

### Fase 9 — Roupa, pedra e minério (concluída)

**Objetivo:** materiais e conforto do original: pedreira e mina (que se esgotam), carvão e ferramentas de aço, casacos que protegem do frio, casas de pedra e pensão, estradas de pedra e túneis.

| # | Tarefa | Verificação |
|---|---|---|
| 9.3 | **S** Pedreira e mina: junto à montanha, jazigo que se esgota (ferro ou carvão na mina, à escolha), acidentes de trabalho raros; ao remover fica um buraco permanente | Testes: produção até esgotar; colocação só junto à montanha; o buraco não se pisa nem se constrói; acidentes raros e contados à parte |
| 9.4 | **S** Carvão como combustível (as casas preferem lenha) e ferramentas de aço que duram o dobro; o ferreiro escolhe a receita | Testes: as casas só queimam carvão sem lenha; uma ferramenta de aço dura o dobro; comando de receita com teste de repetição |
| 9.1 | **S** Casacos (couro, lã, quente): reduzem o frio perdido fora de casa, gastam-se no frio, vão-se buscar ao armazém como as ferramentas; alfaiate | Testes: com casaco aguenta-se mais tempo ao frio; o casaco gasta-se; o alfaiate faz casacos; os testes de derrota continuam a passar |
| 9.2 | **S** Casa de pedra (gasta menos lenha) e pensão (várias famílias, não conta como casa vazia para casais novos) | Testes: a casa de pedra gasta menos lenha; a pensão aloja várias famílias; um casal não se forma só por haver lugar na pensão |
| 9.5 | **S** Estrada de pedra (mais rápida, 1 pedra por célula, sobre a de terra) e túnel (atravessa montanha) | Testes: a estrada de pedra é mais rápida; um túnel liga os dois lados da montanha e antes não havia caminho |
| 9.6 | **J** Modelos, painéis e sobreposições correspondentes, entregues com cada tarefa | Capturas `--art` e percurso de UI |

**Pronto quando:** o bot de referência chega ao ano 5 nas três dificuldades sem mortes (fora velhice e acidentes, estes limitados), construindo pedreira ou mina, alfaiate e casas de pedra; os testes de derrota continuam a passar; as gravações das versões anteriores abrem.
**Desempenho:** cada sistema novo com medição e orçamento no `Sim.Bench`; tick médio com 300 aldeões abaixo de 0,3 ms.

### Fase 10 — Saúde e felicidade (concluída)

**Objetivo:** o bem-estar do original: felicidade que faz trabalhar mais ou menos, ervas e dieta para a saúde, doenças que se espalham por proximidade, hospital, e os edifícios que alegram a aldeia.

Ordem de trabalho: 10.1, 10.4, 10.2, 10.3, 10.5 (os edifícios de felicidade antes das doenças; o hospital vai com as doenças).

| # | Tarefa | Verificação |
|---|---|---|
| 10.1 | **S** Felicidade (0 a 100) por aldeão, recalculada por casa ao longo do dia: fome, frio, luto (mais longo sem cemitério), casamento e nascimento, casaco, variedade de comida, pedreira ou mina perto de casa. Afeta o tempo parado e a produtividade (meia estrela custa menos de 10%). Aldeias pequenas começam contentes | Testes: cada fator sobe ou desce a felicidade; um aldeão infeliz produz menos e para mais; o frio e a fome continuam a passar à frente; o bot continua dentro dos intervalos de população |
| 10.4 | **S** Poço (lugar de pausa e felicidade perto), capela (clérigo, até 200 pessoas), taberna (cervejeiro; 10 de cerveja de 100 trigo, 60 bagas ou 30 fruta; beber alegra), cemitério (1 trabalho e 1 pedra por célula, 7 a 20 de lado; campas decaem em 4 a 6 anos) | Testes: cada edifício alegra quem mora perto ou o usa; os mortos ocupam campas, que decaem; sem lugar no cemitério o luto dura mais; a cerveja é guardada e bebida |
| 10.2 | **S** Ervanário (2 trabalhadores, diâmetro 62, ervas debaixo de árvores adultas); ervas contam como um grupo da dieta em falta e curam meio coração | Testes: a produção depende das árvores adultas; um aldeão com pouca saúde vai buscar ervas e melhora |
| 10.3 | **S** Doenças (as 12 do original como dados): surtos espontâneos mais prováveis com pouca saúde, contágio por proximidade em intervalos, doente para de trabalhar e vai para casa ou para o hospital; hospital (médico, 30 doentes) põe de quarentena, cura mais e usa ervas | Testes: o contágio depende da distância e da saúde; o hospital reduz as mortes por doença; quarentena corta o contágio; morte por doença com causa própria |
| 10.5 | **J** Indicadores: felicidade e saúde no painel do aldeão e nas estatísticas, sobreposição de felicidade, avisos de surto; modelos e painéis entregues com cada tarefa | Capturas `--art` e percurso de UI |

**Pronto quando:** o bot de referência chega ao ano 5 nas três dificuldades sem mortes (fora velhice, acidentes e doenças, estes limitados), construindo ervanário, capela ou taberna, e cemitério; a felicidade média nunca desce abaixo de 55 (declarado no teste); num teste o hospital reduz as mortes por doença; os testes de derrota continuam a passar; as gravações das versões anteriores abrem.
**Desempenho:** felicidade de 300 aldeões num dia e um surto entre 300 aldeões medidos no `Sim.Bench`; tick médio com 300 aldeões abaixo de 0,3 ms.

### Fase 11 — Línguas, comércio e mercados (concluída)

**Objetivo:** o jogo em português de Portugal e em inglês (pedido do utilizador, dezembro de 2026); depois o mercado e o comércio do original: mercadores de barco com tipos, preços e encomendas, e as sementes e o gado que só se compram.

| # | Tarefa | Verificação |
|---|---|---|
| 11.0 | **J** Línguas pt-PT e EN: textos da interface em ficheiros por língua (`src/Game/locale`), nomes dos dados nas duas línguas nos ficheiros de dados, números e datas à maneira de cada língua, língua nas Opções (por omissão a do sistema). A simulação e as gravações nunca guardam texto traduzido | Testes: as duas línguas têm as mesmas chaves e os mesmos marcadores, sem valores vazios; todos os recursos, edifícios, doenças, profissões, atividades, causas de morte e meses têm texto nas duas; nenhum texto escrito fora dos ficheiros de língua; percurso de UI nas duas línguas |
| 11.1 | **S** Mercado (raio de 90 de diâmetro, 10 000 de capacidade, até 25 vendedores com carrinhos de 500): os vendedores trazem de tudo dos armazéns; as casas no raio abastecem-se lá primeiro. Do mercado só se tira para consumo (nunca volta para os armazéns) | Testes: o vendedor enche o mercado com vários grupos de comida; uma casa no raio abastece-se no mercado e come mais variado; os bens não andam para trás e para a frente |
| 11.2 | **S** Posto de comércio na margem de um rio grande (água ligada à borda do mapa, com largura mínima); alvos de stock por bem (comando), trabalhadores levam bens até lá; mercadores de barco (cerca de uma visita por ano por posto, ficam uma estação), cinco tipos com o que vendem e compram; troca por valor (valores do original nos dados), comando de troca e de dispensar; os aldeões nunca se abastecem no posto; mercadores podem trazer doenças | Testes: colocação só junto a rio grande; o posto enche até ao alvo e não serve de armazém; um mercador chega, fica e parte; a troca só passa com valor equilibrado; comandos com teste de repetição |
| 11.3 | **S** Comprar sementes (2500) e gado (400, 600 e 800; os animais vão para um pasto com espaço) e encomendas (+25%, trazidas na visita seguinte desse mercador) | Testes: comprar sementes ensina a cultura; o gado comprado aparece num pasto; uma encomenda chega na visita seguinte e custa mais 25% |
| 11.4 | **J** Interface do posto (armazém, troca, encomendas), do mercado e avisos de chegada; modelos (mercado, posto, barco) entregues com cada tarefa | Capturas `--art` e percurso de UI nas duas línguas |

**Pronto quando:** o jogo inteiro funciona nas duas línguas; o bot de referência chega ao ano 5 nas três dificuldades sem mortes (fora velhice, acidentes e doenças, limitados) e constrói um mercado; onde há rio grande ao alcance, constrói um posto de comércio onde compra sementes ou gado (com os preços do original, em Difícil isso só acontece por volta do ano 7: teste próprio de 10 anos); os testes de derrota continuam a passar; as gravações das versões anteriores abrem.
**Desempenho:** vendedores e mercadores medidos no `Sim.Bench`; tick médio com 300 aldeões abaixo de 0,3 ms.

### Fase 12 — Educação, nómadas e câmara (concluída)

**Objetivo:** a escola, a câmara municipal e os nómadas do original, com a melhoria escolhida pelo utilizador: a educação acelera a aprendizagem pela prática, em vez de ser um interruptor.

Ordem de trabalho: 12.1, 12.2, 12.3, 12.4.

| # | Tarefa | Verificação |
|---|---|---|
| 12.1 | **S** Escola (professor, 20 alunos): os jovens dos 10 aos 15 anos com lugar vão à escola em vez de trabalhar e juntam escolaridade dia a dia; a escolaridade aumenta para sempre o ritmo a que se aprende pela prática (até +50%) e dá um pouco de competência de partida. Sem professor, os alunos vão trabalhar e guardam o que aprenderam | Testes: um aluno passa o dia na escola e não trabalha; mais escolaridade, aprendizagem mais rápida, na proporção; sem professor não há aulas; os lugares chegam a 20 por escola |
| 12.2 | **S** Câmara municipal (sem trabalhadores): o histórico mensal passa a guardar adultos, estudantes e crianças, e o stock de cada bem; a câmara desbloqueia os relatórios e os nómadas | Testes: as séries novas gravam-se e carregam-se; o inventário mensal bate com o que há na aldeia |
| 12.3 | **S** Nómadas (só com câmara): de vez em quando chega um grupo de 10 a 30% da população e espera à porta da câmara; aceitar ou recusar por comando; chegam contentes, sem escolaridade, com poucas competências, sem ferramentas e muitas vezes doentes; depois de uma recusa o grupo seguinte é mais pequeno | Testes: sem câmara não há nómadas; um grupo chega, espera e vai-se embora se ninguém responder; aceitar junta-os à aldeia com o perfil certo; comandos com teste de repetição |
| 12.4 | **J** Janela da câmara: gráficos por 1, 2, 5, 10, 25, 50 e 100 anos, inventário, famílias e casas, separador dos nómadas; painel da escola; modelos (escola, câmara, nómadas à espera) | Capturas `--art` e percurso de UI nas duas línguas |

**Pronto quando:** o bot de referência chega ao ano 5 nas três dificuldades sem mortes (fora velhice, acidentes e doenças, limitados) e constrói uma escola; constrói a câmara e aceita pelo menos um grupo de nómadas, sem mortes de frio nem de fome (a câmara chega por volta dos anos 4 a 6, por isso teste próprio de 8 anos, em Difícil e Médio); a faixa de população dos 5 anos conta só o crescimento da aldeia, sem os nómadas aceites; os testes de derrota continuam a passar; as gravações das versões anteriores abrem.
**Desempenho:** escola e nómadas medidos no `Sim.Bench`; tick médio com 300 aldeões abaixo de 0,3 ms.

### Fase 13 — Desastres (concluída)

**Objetivo:** os desastres do original (fogo, tornado, pragas nas culturas e pomares, doença do gado), que se podem desligar ao começar o jogo.

Ordem de trabalho: 13.1, 13.2, 13.3, 13.4.

| # | Tarefa | Verificação |
|---|---|---|
| 13.1 | **S** Opção de desastres no jogo novo (gravada; os jogos antigos abrem sem desastres). Fogo: começa ao acaso em casas, armazéns, mercado, alfaiate e ferreiro; arde até destruir o edifício (a madeira mais depressa do que a pedra); salta para edifícios até 5 células e para a floresta, e de árvore em árvore, com limite. Combate: os adultos saudáveis num raio vão a correr (até 50 por fogo), tiram água de poços ou da margem perto do fogo e despejam-na; a água atrasa o fogo, reduz a propagação e acaba por apagá-lo | Testes: sem desastres não há fogos; um fogo sem água destrói o edifício e quem lá morava fica sem casa; com um poço perto os aldeões apagam-no; o fogo salta para um vizinho próximo e não para um distante; a floresta arde e o fogo acaba; gravar a meio de um fogo e repetir dá o mesmo jogo |
| 13.2 | **S** Tornado: raro; atravessa o mapa num percurso e destrói árvores, edifícios, aldeões e animais no caminho | Testes: um tornado forçado destrói o que está no caminho e nada fora dele; acaba ao sair do mapa; gravar a meio e repetir dá o mesmo jogo |
| 13.3 | **S** Pragas: um campo ou pomar infestado perde a colheita desse ano; passa para campos vizinhos com a mesma cultura; repetir a cultura no mesmo campo aumenta o risco. Doença do gado: um pasto doente perde animais durante uns dias e passa a pastos vizinhos com o mesmo animal | Testes: a praga destrói a colheita e passa ao vizinho igual, não ao diferente; repetir a cultura aumenta o risco; o pasto doente perde animais e a doença acaba |
| 13.4 | **J** Fogo, fumo, ruínas e combate no ecrã; tornado; campos e pastos doentes; avisos; opção no jogo novo | Capturas `--art`, `tools/bench-render.sh` com fogo e tornado, percurso de UI nas duas línguas |

**Pronto quando:** o bot de referência chega ao ano 5 nas três dificuldades com os desastres ligados, sem mortes de frio nem de fome, dentro da faixa de população; as mortes por desastre contam à parte, com limite, como os acidentes; o bot reconstrói o que arde e faz poços perto das casas depois do primeiro fogo; o que a aldeia constrói até ao ano 5 verifica-se com os desastres desligados, e aí tudo fica como antes; as gravações das versões anteriores abrem.
**Desempenho:** no `Sim.Bench`, um fogo num edifício com 50 a combatê-lo, o pior tick de um fogo na floresta e um tornado; tick médio com 300 aldeões abaixo de 0,3 ms e nenhum custo sem desastres ativos.

### Fase 14 — Mundo e polimento (concluída)

**Objetivo:** mapas mais variados (três tamanhos, lagos e afluentes), a segunda passagem de arte e de som sobre o que ficou fraco, e as conquistas do original como objetivos opcionais. As conquistas estavam fora do MVP (doc 04); este plano substitui essa decisão.

Ordem de trabalho: 14.1, 14.2, 14.3, 14.4.

| # | Tarefa | Verificação |
|---|---|---|
| 14.1 | **S** Tamanhos de mapa no jogo novo: pequeno 256, médio 384 e grande 512 células (a lista e os nomes ficam nos dados; o grande é o mapa atual). Lagos: alguns por mapa, conforme a área, longe do rio principal e das bordas. Afluentes: rios estreitos que nascem numa borda e se juntam ao rio principal. O posto de comércio só aceita água larga ligada à borda; não aceita afluentes nem lagos. O ponto de partida fica numa zona de terra grande, nunca numa bolsa fechada por rios | Testes: cada tamanho gera um mapa jogável com lagos e afluentes; a mesma seed dá o mesmo mapa; o posto aceita o rio principal e recusa lagos e afluentes; o ponto de partida tem terra suficiente à volta; as gravações antigas abrem com o terreno que tinham |
| 14.2 | **J** Segunda passagem de arte e de som: funil do tornado, chamas nos edifícios, pastos doentes, sons do fogo, do tornado e do sino de alarme, lagos e afluentes no ecrã | Capturas `--art` e `tools/bench-render.sh` revistas; percurso de UI nas duas línguas |
| 14.3 | **S+J** Conquistas do original (só as que fazem sentido aqui) como objetivos opcionais, sem efeito no jogo. Os contadores que duram anos são estado do jogo (gravados, avaliados uma vez por mês); as conquistas já ganhas ficam no perfil do jogador, fora das gravações. Janela de conquistas e aviso quando se ganha uma | Testes: cada conquista ganha-se no cenário certo e não antes; os contadores gravam-se, carregam-se e repetem-se; percurso de UI nas duas línguas |
| 14.4 | **S+J** Comida perecível (escolha do utilizador entre as ideias em reserva; ficam para depois o ciclo de dia e noite com rotinas, os laços familiares, as prioridades de construção e os alertas preditivos). Opção no jogo novo, gravada; os jogos antigos abrem sem ela. A comida estraga-se uma vez por mês, a um ritmo por alimento (carne, peixe e bagas mais depressa; cereais e frutos secos devagar); no celeiro dura o dobro; nos meses frios estraga-se a metade. Linha no painel dos edifícios com comida e no histórico | Testes: sem a opção nada se estraga; com ela, cada alimento perde ao seu ritmo, menos no celeiro e no frio; gravar e carregar dá o mesmo jogo; o bot chega ao ano 5 com a opção ligada, sem mortes de fome |

**Pronto quando:** o bot de referência chega ao ano 5 nas três dificuldades nos mapas novos (as corridas principais no mapa pequeno, mais uma no médio e outra no grande), sem mortes de frio nem de fome, dentro da faixa de população, também com a comida perecível ligada; os testes de derrota continuam a passar; as gravações das versões anteriores abrem.
**Desempenho:** gerar o mapa grande medido no `Sim.Bench`; tick médio com 300 aldeões abaixo de 0,3 ms; as conquistas sem custo por tick.

### Fase 15 — Robustez do bot e doenças (concluída)

**Objetivo:** que o bot de referência (a rede de segurança dos testes de equilíbrio) aguente fora das seeds dos testes, e que os surtos deixem de matar 5 a 10 pessoas em cada 5 anos. Pedido do utilizador depois da Fase 14.

Ordem de trabalho: 15.1, 15.2, 15.3.

| # | Tarefa | Verificação |
|---|---|---|
| 15.1 | **S** Bot robusto: varrição de 120 aldeias (3 dificuldades, seeds 1 a 40) durante 8 anos, causas dos colapsos e correções no bot e no jogo | Varrição `BotSweepTests` (variáveis `B2_BOT_SWEEP`, `B2_BOT_CONTRACT`): menos colapsos por frio e fome, contrato de 5 anos não pior que antes; `tools/test.sh` e percursos de UI |
| 15.2 | **S** Doenças: medir o contágio por surto e afinar para que um surto não leve a aldeia inteira | Varrição com mortes por doença por corrida antes e depois; testes das doenças; o hospital e as ervas continuam a reduzir as mortes |
| 15.3 | **S** Árvores mais perto do original: ficam adultas em cerca de 3 anos (eram 4,5; no original cerca de 2). Pedido do utilizador | Medição do crescimento (`B2_TREE_GROWTH=1`), varrição do bot e `tools/test.sh` |

**Pronto quando:** na varrição de 8 anos os colapsos por frio e fome descem de forma clara e o contrato de 5 anos não piora em nenhum critério; as mortes por doença descem para a ordem do original; os testes e os percursos de UI passam; as gravações das versões anteriores abrem.

### Fase 16 — Níveis de dificuldade

**Objetivo:** que os três níveis se sintam diferentes. Pedido do utilizador: Fácil, relativamente fácil de manter sem colapsar; Médio, mais difícil, a exigir boas decisões e gestão; Difícil, ainda mais difícil. Até aqui a dificuldade só mudava as condições iniciais, e o bot de referência quase nunca colapsava em nenhuma.

| # | Tarefa | Verificação |
|---|---|---|
| 16.1 | **S** Dois jogadores de referência (perito e médio, `BotSkill`), regras de consumo de comida e de frequência dos surtos por nível, perícia do bot em prever a falta de comida, bandas de equilíbrio por nível | `DifficultyBalanceTests` (30 seeds por nível e jogador, 8 anos): cada nível mais difícil que o anterior e o perito melhor que o médio em todos; bandas de colapso por nível. Varrição de 80 seeds (`B2_BOT_SKILL`, `B2_BOT_FIRST`); `tools/test.sh`; percursos de UI |
| 16.2 | **J** Descrição dos níveis no ecrã de jogo novo: texto de cada nível (nos dados, nas duas línguas), o arranque que dá (pessoas, provisões, edifícios, sementes, animais) e as regras que muda, lidos dos dados; painel ao lado do formulário | Captura `menu-novo-jogo` nas duas línguas; teste de que todos os níveis têm descrição nas duas línguas |


**Pronto quando:** o teste de dificuldade passa com margem (as bandas valem também noutras seeds e noutros tamanhos de mapa, com a ordem mantida com desastres ligados); os testes do bot que dependiam de seeds fixas passam em seeds escolhidas de novo; os jogos gravados abrem.

### Fase 17 — Desastres mais justos, ajuda e interface (concluída)

**Objetivo:** pedido do utilizador depois da Fase 16: sem desastres intensos nos primeiros anos; o que um desastre destrói deve ser reparado; depois, a ajuda (F1) em dia e uma interface e um tipo de letra mais modernos, no estilo do jogo.

| # | Tarefa | Verificação |
|---|---|---|
| 17.1 | **S** Anos de graça: nenhum fogo, tornado ou praga começa sozinho nos primeiros 3 anos | Testes: nada começa nos anos de graça e começa depois; medição com bot e desastres ligados |
| 17.2 | **S** Reparação: os edifícios que um fogo ou tornado destrói deixam uma ruína, e a aldeia põe um estaleiro no mesmo sítio quando há os materiais (casas primeiro). Gravação v32 | Testes: reconstrói no mesmo sítio, espera pelos materiais, desiste ao fim de 120 dias, grava e carrega igual; gravação de referência v32 |
| 17.3 | **J** Ajuda (F1) atualizada | Percurso de UI nas duas línguas |
| 17.4 | **J** Interface e tipo de letra: tipo de letra moderno e tamanhos revistos, painéis mais atuais | Capturas do percurso de UI antes e depois, nas duas línguas |

### Fase 18 — Correções da campanha de testes

18.1 a 18.5 concluídas.

**Objetivo:** corrigir o que a campanha de testes da v1.0.0 encontrou (doc 09), pela ordem proposta lá e aceite pelo utilizador: primeiro os bugs; depois o solo (ajuda e aviso), o bot e o contrato de dificuldade; só então o equilíbrio.

| # | Tarefa | Verificação |
|---|---|---|
| 18.1 | **S** Aldeões parados a replanear até morrer (F-001): uma necessidade só interrompe o plano quando a decisão seguinte consegue fazer outra coisa por ela | `NeedsReplanTests` (um cenário por variante); medição dos aldeões parados em 720 aldeias de 12 anos antes e depois; `tools/test.sh`; percursos de UI |
| 18.2 | **J** Bugs pequenos: gravações danificadas (F-004, F-009), colisões de nomes (F-010), aluno como reformado (F-007), edifício fora do mapa (F-017), troca com listas desencontradas (F-018), marcas de recolha órfãs (F-019), carga perdida ao ir buscar lenha (F-026) | Um teste por bug; `tools/test.sh`; percursos de UI |
| 18.3 | **J** Explicar o solo na ajuda e avisar quando um campo está gasto (F-002, pontos a e b) | `SoilWarningTests`; capturas da ajuda e de um campo gasto; `tools/test.sh`; percursos de UI |
| 18.4 | **S** Bot com ferreiro e pousio; contrato de dificuldade a 12 anos (F-003) | `DifficultyBalanceTests` (30 aldeias por caso, 12 anos); varrição de 180 aldeias por caso; `tools/test.sh`; percursos de UI |
| 18.5 | **J** Frequência dos desastres por nível; medir desastres e clima rigoroso para escolher valores | `DisasterFrequencyTests`; medições em D46; `tools/test.sh`; percursos de UI |

### Fase 19 — Restantes erros da campanha

Pedido do utilizador: tratar dos erros identificados nos testes (a versão continua 1.0.0).

| # | Tarefa | Verificação |
|---|---|---|
| 19.1 | **J** Interface, textos e gravação rápida (F-010, F-011, F-016, F-022, F-024) | `CampaignBugTests`; capturas a 1600×900; `tools/test.sh`; percursos de UI |
| 19.2 | **S** Mortes ao lado de comida ou lenha e bens presos (F-013, F-014, F-020) | Testes de cenário; medições antes e depois; contrato de dificuldade |

Fase 19 concluída. Por decidir: a conquista "Lavrador" (F-012), limites de produção (F-015), pousio automático e desgaste do solo (F-002).

### Fase 20 — Decisões pendentes da campanha

Pedido do utilizador: "Lavrador" mais exigente, pousio automático, melhorar a arte e resolver as gravações antigas.

| # | Tarefa | Verificação |
|---|---|---|
| 20.1 | **S** Gravações antigas detetam danos (F-021) | `CampaignBugTests` com as referências v12 e v31; `CompatibilityTests` |
| 20.2 | **S** "Lavrador": cultivar tudo ao mesmo tempo (F-012) | `AchievementTests` |
| 20.3 | **S** Pousio automático por campo (F-002 c) | Testes de cenário, repetição do comando, determinismo e gravação v33 |
| 20.4 | **J** Arte: relevo das montanhas e faixa clara das sombras (F-023) | Capturas de `tools/bench-render.sh` e `tools/art-shots.sh` |

Fase 20 concluída. Por decidir: limites de produção (F-015) e o custo de fertilidade por colheita (F-002 d).

### Fase 21 — Limites, aplicação e rato

| # | Tarefa | Critério |
|---|---|---|
| 21.1 | **S+J** Limites de produção por categoria (F-015), com janela própria; gravação v34 (D53) | `ProductionLimitTests`; passeio com o passo `limites` · **feito** |
| 7.12 | **J** Exportar a `.app` (adiada desde a Fase 7) | A app abre fora do repositório e carrega dados, modelos e gravações · **feito** (D54) |
| 21.2 | **J** Testar todas as ações com o rato e corrigir o que falhar (pedido do utilizador) | Passeio com cliques verdadeiros nos botões · **feito** (D55) |
| 21.3 | **J** Janelas e menus mais densos e atuais (pedido do utilizador: espaços vazios e letra um pouco grande) | Capturas do passeio a 1280×720 e 1600×900, nas duas línguas · **feito** (D56) |
| 21.4 | **S+J** Desbloqueio de edifícios pela população e por edifícios construídos, ajustado à dificuldade; cartão no menu de construção com materiais, o que há em armazém e o que falta; gravação v35 (D57) | `UnlockTests`; testes do jogador automático; passeio com o cartão · **feito** |
| 21.5 | **J** Controlo de velocidade no ecrã: pausa e três níveis (1×, 3×, 10×) (D57) | Passeio clica nos botões · **feito** |
| 21.6 | **S+J** Exigências que crescem com a população e menos nascimentos com descontentamento; janela "Exigências" (D58) | `DemandTests`; 60 aldeias antes e depois · **feito** |
| 21.7 | **S** Afinar o Médio: jogador médio com 15 a 25% de colapsos, perito até 10% (D59) | 90 aldeias por jogador; `DifficultyBalanceTests` · **feito** |
| 21.8 | **S+J** Árvore de competências: fichas pelo crescimento, dois ramos, 34 bónus, gravação v36 (D60) | `SkillTreeTests`; passeio com a árvore · **feito**; baralhada em cada jogo novo (v37) |
| 21.9 | **S+J** Pares de competências com bónus extra; Médio com consumo a 125% (D61) | `SkillTreeTests`; 90 aldeias por jogador · **feito** |

### Fase 22 — Rato, seleção e parâmetros à vista (pedido do utilizador)

| # | Tarefa | Critério |
|---|---|---|
| 22.1 | **J** Clique direito sem arrastar faz o mesmo que Esc (sem abrir o menu de pausa) | Passeio com cliques verdadeiros · **feito** (D63) |
| 22.2 | **J** Selecionar e realçar objetos inteiros (edifício, árvore, pedra, pessoa) em vez da célula por baixo | Passeio clica num telhado e numa copa; custo por fotograma medido · **feito** (D63) |
| 22.3 | **J** Painel da pessoa com barras | Passeio compara a barra com o estado · **feito** (D64) |
| 22.4 | **S+J** Visão geral da aldeia: médias no canto do ecrã e janela (V) | `VillageOverviewTests`; passeio · **feito** (D64) |

### Fase 23 — Windows

Objetivo: jogar em Windows x86_64 sem mudar nada no macOS. A exportação continua a fazer-se no Mac.

| # | Tarefa | Verificação |
|---|---|---|
| 23.1 | Fins de linha fixos no repositório (`.gitattributes`) | `git ls-files --eol` sem alterações aos ficheiros atuais · **feito** |
| 23.2 | **S** Nomes de gravações válidos nos dois sistemas | Testes de `SaveStore` · **feito** |
| 23.3 | **J** Tipo de letra do texto em Windows (Segoe UI) | `LanguageTests`; no Mac nada muda · **feito**, por ver em Windows |
| 23.4 | **S** Impressão digital da simulação, para comparar ARM64 e x64 (`Sim.Bench --fingerprint`) | Mesma saída em duas corridas; comparar com x64 · **feito** (x64 com Rosetta) |
| 23.5 | **J** Preset de exportação Windows x86_64 e `tools/export-windows.sh` | `Emberfold.exe` com `.pck` e pasta de dados; a exportação macOS continua a funcionar · **feito** |
| 23.6 | Documentação: como compilar e jogar em Windows (doc 10, D65) | Revisão · **feito** |

Por confirmar numa máquina Windows: a lista no fim do doc 10.

### Fase 24 — Indicar o que está parado (pedido do utilizador)

Objetivo: o jogador ver no mapa o que não está a trabalhar e porquê. Base: doc 11.

| # | Tarefa | Verificação |
|---|---|---|
| 24.1 | **S+J** Carga sem destino não imobiliza (doc 11, P1): não recolher sem onde guardar, soltar quem está preso, aviso de armazéns cheios | Testes de cenário; determinismo; medições do bot antes e depois · **feito** (D66) |
| 24.2 | **J** Ícones de estado em edifícios e pessoas | Capturas; custo por fotograma medido · **feito** |
| 24.3 | **S+J** Linha "Parado porque…" no painel do edifício (consulta só de leitura na simulação) | Testes da consulta; passeio · **feito** |
| 24.4 | **J** Aviso de edifícios sem trabalhadores, florestador na janela de profissões, texto de quem está livre | Passeio nas duas línguas e `LanguageTests` · **feito** |
| 24.5 | **J** Tamanho ou visibilidade dos ícones nas opções | Passeio nas opções · **feito** |

### Fase 25 — Uma versão mais moderna e os pequenos gestos (pedido do utilizador)

Objetivo: tirar o que se parece demasiado com o original e acrescentar os pormenores que faltam ao trabalho das pessoas.

| # | Tarefa | Verificação |
|---|---|---|
| 25.1 | **J** Ícones de estado com forma, cores e desenhos próprios, sem a linguagem do original (círculo de cor, ponto de interrogação, stop, garfo e faca, floco, martelo); desenho liso e nítido a qualquer distância | Imagem dos ícones antes e depois; capturas do passeio · **feito** (D67) |
| 25.2 | **J** Ferramentas nas mãos de quem trabalha (machado, picareta, martelo, foice, cana, arco, cesto…) e gestos certos para cada ofício | Capturas de perto de cada gesto; custo por fotograma medido · **feito** |
| 25.3 | **J** Outros elementos parecidos com o original ou datados (marcação de recolha) | Capturas antes e depois · **feito** |

### Fase 26 — Identidade visual própria (pedido do utilizador)

Objetivo: o jogo inteiro com aspeto moderno e próprio, longe da paleta castanha do original. Base: doc 12.

| # | Tarefa | Verificação |
|---|---|---|
| 26.1 | **J** Luz e cor: luz clara, sombras azuladas, curva AgX, cor mais viva; neve revista | Fotografias das quatro estações antes e depois · **feito** (D68) |
| 26.2 | **J** Materiais: telha de barro, ardósia e colmo dourado com cor por tipo de edifício; madeira cor de mel, reboco caiado, pedra clara | Fotografias de arte antes e depois · **feito** |
| 26.3 | **J** Formas comuns dos edifícios: remates, beirados, janelas, chaminés, socos | Fotografias de perto · **feito** |
| 26.4 | **J** Terreno, árvores, campos e caminhos na nova paleta | Fotografias das estações e do mapa de longe · **feito** |
| 26.5 | **J** Interface no novo chão: ícones de estado, marcação de recolha, capturas do README | Passeio nas duas línguas; custo por fotograma igual · **feito** |

### Fase 27 — Fogo próprio de cada coisa (pedido do utilizador)

Objetivo: um edifício a arder ver-se como tal, e o fogo deixar de ter o mesmo padrão, tamanho e forma em todo o lado.

| # | Tarefa | Verificação |
|---|---|---|
| 27.1 | **J** O edifício arde: carvão, brasas, janelas acesas por dentro, telhado a cair | Fotografias do mesmo fogo em três fases · **feito** (D69) |
| 27.2 | **J** Chamas à medida de cada edifício, a alastrar a partir de um sítio, pelas janelas, com faíscas, fumo e clarão no chão | Fotografias; custo com desastres medido · **feito** |
| 27.3 | **J** Chamas variadas (duas formas, tamanho e ritmo próprios) e árvores a arder na copa | Fotografias de inverno e de verão; passeio · **feito** |
| 27.4 | **J** Toda a chama nasce de um objeto: telhado, abertura ou copa, nunca no ar (pedido do utilizador) | Fotografias de perto e de lado; passeio nas duas línguas · **feito** |

### Fase 28 — Aldeões que se mexem como pessoas (pedido do utilizador)

Objetivo: tirar o ar robótico. Os membros ganham articulações e cada movimento passa a ter peso, preparação e recuperação. É só desenho: a simulação não muda.

| # | Tarefa | Verificação |
|---|---|---|
| 28.1 | **J** Palco de animação: cada movimento filmado e fotografado em sequência, para comparar antes e depois | `tools/anim-shots.sh` produz folhas de poses e um filme · **feito** |
| 28.2 | **J** Joelhos e cotovelos nos modelos e no desenho; ferramentas presas à mão | Folhas de poses sem buracos nas articulações · **feito** |
| 28.3 | **J** Andar com peso e passada ligada à distância, parados a respirar, cargas seguras com os braços, transições suaves | Filme; custo com 300 aldeões medido · **feito** |
| 28.4 | **J** Gestos de trabalho com preparação, impacto e recuperação, com o corpo todo | Folhas e filme de cada gesto; o som continua no golpe · **feito** (D70) |

### Fase 29 — Aspeto medieval (pedido do utilizador)

Objetivo: edifícios e pessoas com ar de Idade Média, pelas formas e pela construção, sem perder a luz e a cor próprias da Fase 26 (doc 12).

| # | Tarefa | Verificação |
|---|---|---|
| 29.1 | **J** Peças comuns dos edifícios: janelas pequenas sem vidro com portadas de tábua, portas de tábuas com ferragens, arcos nos de pedra, madeira em vez de branco, pedra tosca, chaminés rústicas, enxaimel denso | Fotografias de arte antes e depois · **feito** |
| 29.2 | **J** Os edifícios que mais lembravam outra época: celeiro, câmara, capela, taberna e pensão com andar saliente, escola, hospital; telhados em materiais da época | Fotografias de perto; o fogo continua a nascer nos telhados e nas aberturas · **feito** |
| 29.3 | **J** Pessoas: capuz, coifa e véu, túnica mais comprida, meias-calças e sapatos baixos, bolsa ao cinto; cores de tintas vegetais e de lã crua | Folhas de poses e filme; ferramentas na mão · **feito** (D71) |
| 29.4 | **J** Telhados medievais (o utilizador: "os telhados atuais não são medievais"): telha de barro feita à mão, lajes de pedra, tabuinhas de carvalho e colmo velho em vez da telha de canudo laranja e da ardósia azul; colmo grosso com beirados arredondados, cumeeira recortada e meia-água; musgo e sujidade por manchas | Fotografias antes e depois; o fogo continua a nascer nos telhados; neve; custo medido · **feito** (D72) |

### Fase 30 — Correções dos testes de jogo

Objetivo: corrigir o que os testes de jogo de 16 de dezembro encontraram (doc 13). O F-036 (árvores marcadas longe) fica como está, por decisão do utilizador.

| # | Tarefa | Verificação |
|---|---|---|
| 30.1 | **J** Só destinos a que se chega a pé: porta dos edifícios, armazéns, mercado, materiais das obras, devoluções e recolha (F-030, F-032 a F-035) | Um teste por finding, que falha antes; sem ciclos de replaneamento; orçamentos · **feito** (D73) |
| 30.2 | **J** Gravar e carregar não muda o jogo: caches por tick esquecidas antes das ordens (F-038) | Teste de determinismo que falha antes; `tools/campaign.sh saves` · **feito** (D73) |
| 30.3 | **J** Ninguém fica emparedado quando um edifício fica pronto (F-031) | Cenários das duas formas, que falham antes · **feito** (D73) |
| 30.4 | **J** O passeio de interface volta a terminar com `TOUR ok` (F-039) | `tools/ui-tour.sh` em pt e en · **feito** |
| 30.5 | **J** Um local de trabalho a que não se chega não fica com trabalhadores, e diz porquê (F-037) | Teste; texto no painel nas duas línguas (no mapa, o ícone de "falta quem trabalhe"); passeio · **feito** (D73) |

### Fase 31 — Linux (issue #2)

Objetivo: jogar em Linux x86_64 sem mudar nada no macOS nem no Windows.

| # | Tarefa | Verificação |
|---|---|---|
| 31.1 | **J** Preset de exportação Linux x86_64 e `tools/export-linux.sh`; scripts de `tools/` a correr em Linux | Executável com `.pck` e pasta de dados; exportado em Ubuntu 24.04 e Bluefin 45, jogado neste último · **feito** |
| 31.2 | **J** Tipos de letra do texto e dos títulos em Linux (Noto, DejaVu) | No Mac e em Windows nada muda · **feito** |
| 31.3 | Documentação: como compilar e jogar em Linux (README, doc 14, D74) | Revisão · **feito** |

Por confirmar noutras máquinas Linux: a lista no fim do doc 14.

---

## Trabalho transversal (em todas as fases)

### Desempenho
- Correr `tools/test.sh` antes de cada commit. Os orçamentos são um contrato: só sobem de propósito e com registo no doc 05.
- Cada sistema novo acrescenta a sua medição ao `Sim.Bench`, com orçamento.
- A partir da Fase 2, o `Sim.Bench` passa a incluir um cenário padrão com 300 aldeões.
- Pontos a vigiar e solução prevista:

| Risco | Quando | Solução prevista |
|---|---|---|
| Muitos pedidos de caminho no mesmo tick | Fase 2 | Orçamento por tick, cache de caminhos, grafo grosseiro |
| Procurar "o armazém mais próximo com X" | Fases 3 e 4 | Índices por tipo de edifício e por chunk; distâncias pelo grafo grosseiro |
| Aldeões a decidir todos no mesmo tick | Fase 4 | Escalonar as decisões: cada aldeão reavalia a cada N ticks, desfasado |
| Lixo de memória ao reconstruir chunks | Fase 1 | Reutilizar os buffers de instâncias por tamanho |
| Neve e estações a obrigar a reconstruir tudo | Fase 1 | Parâmetros globais de shader; nada é reconstruído |
| Centenas de aldeões animados | Fases 2 e 7 | `MultiMesh` com animação no shader de vértices |
| Gravação a crescer | Fase 6 | Medir no `Sim.Bench`; comprimir por blocos se passar dos 100 ms |

### Qualidade
- Testes de cenário ("bots") para cada mecânica: são a rede de segurança do equilíbrio.
- Um teste de determinismo por cada novo tipo de estado.
- Incrementar `SaveGame.Version` sempre que o formato mudar, com teste de migração.
- Commits pequenos, um por tarefa do plano, com o identificador da tarefa na mensagem.

### Dados
- Todo o valor de equilíbrio novo entra em `src/Game/data/` e não no código.
- Valores vindos do original citam a secção do doc 01. Valores nossos são marcados como estimativa.

---

## Questões em aberto

| # | Questão | Para decidir até |
|---|---|---|
| Q1 | **O rio divide o mapa em dois e as pontes estão fora do MVP.** Opções: trazer a ponte de madeira para a Fase 3; garantir um vau (passagem a pé) no gerador; ou aceitar meio mapa no MVP | Fase 3 |
| Q2 | ~~Duração do ano~~ **Fechada:** 30 minutos a 1× (3 a 10×) | Fase 7 (tarefa 7.10) |
| Q3 | ~~Valores de partida de Easy e Medium~~ **Fechada:** os atuais, validados pelos testes de equilíbrio da tarefa 7.9 | Fase 7 (tarefa 7.9) |
| Q4 | ~~Como gerar a arte~~ **Fechada:** modelos em código; pessoas e veados no Blender por script (doc 05, D20) | Fase 7 (tarefa 7.6) |
| Q5 | A lista de edifícios do MVP está fechada? | Fase 3 |
