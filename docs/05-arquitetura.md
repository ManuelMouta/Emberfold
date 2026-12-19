# 05 — Arquitetura e decisões técnicas

> Estado: **em vigor** desde 6 de dezembro de 2026. Este documento descreve as fundações já implementadas.
> Qualquer mudança a uma decisão daqui deve ser registada na secção 7.

## 1. Visão geral

O jogo está dividido em duas partes que nunca se misturam:

```
┌──────────────────────────────┐  comandos   ┌──────────────────────────────┐
│  Game (Godot 4.7, C#)        │ ──────────▶ │  Sim (biblioteca C# pura)    │
│  câmara, terreno, árvores,   │             │  mapa, tempo, clima,         │
│  interface, som, input       │ ◀────────── │  ecossistema, aldeões, regras│
└──────────────────────────────┘ estado e    └──────────────────────────────┘
                                 eventos
```

- **Sim** contém todas as regras do jogo. Não conhece o Godot, o relógio do computador nem a taxa de fotogramas. Corre sozinha na linha de comandos.
- **Game** mostra o estado da Sim e envia-lhe as ações do jogador. Não contém regras.

Esta separação é a decisão mais importante do projeto. É ela que permite testar anos de jogo em milissegundos, medir o desempenho sem abrir uma janela e trocar toda a parte visual sem tocar nas regras.

## 2. Estrutura do repositório

```
Emberfold/
├── Emberfold.sln            Solução com os quatro projetos
├── Directory.Build.props    Regras de compilação comuns (avisos são erros)
├── global.json              Versão do .NET SDK
├── CLAUDE.md                Instruções para sessões de desenvolvimento com IA
├── docs/                    Documentação (este ficheiro, plano, pesquisa)
├── tools/                   Scripts: test.sh, run.sh, bench-render.sh, ui-tour.sh, editor.sh
└── src/
    ├── Sim/                 Simulação (sem dependências)
    │   ├── Core/            Rng, hashing, ruído
    │   ├── World/           WorldGrid, gerador de mapa
    │   ├── Time/            Calendário
    │   ├── Climate/         Tempo atmosférico
    │   ├── Ecology/         Florestas e arbustos
    │   ├── Navigation/      Conectividade e A*
    │   ├── Data/            Definições e carregamento dos dados
    │   ├── Diagnostics/     Tempos por sistema (só diagnóstico)
    │   ├── Simulation.cs    Estado completo, passo de simulação, repetição
    │   ├── Commands.cs      Comandos do jogador, registo de comandos, eventos
    │   ├── SaveGame.cs      Formato de gravação, cópia rápida + escrita em segundo plano
    │   └── SaveStore.cs     Pasta de gravações (escrita atómica, listagem)
    ├── Sim.Tests/           Testes automáticos (xUnit)
    ├── Sim.Bench/           Medições de desempenho com orçamentos
    └── Game/                Projeto Godot
        ├── project.godot
        ├── Main.tscn        Única cena; o resto é criado em código
        ├── data/            Conteúdo do jogo em .jsonc (vai dentro da app exportada)
        ├── shaders/         terrain, features, water e funções comuns
        └── scripts/         Main (aplicação), GameSession (um jogo), vistas, câmara…
            └── UI/          Tema, fábrica de elementos, ecrãs e painéis
```

## 3. Decisões de arquitetura

### D1 — Simulação determinística de passo fixo
- A Sim avança em passos ("ticks") de duração fixa: 10 por segundo a velocidade 1×. As velocidades 3× e 10× correm mais ticks por fotograma (D57).
- A mesma seed e os mesmos comandos dão sempre exatamente o mesmo jogo.
- **Porquê:** torna os bugs reproduzíveis, permite testes automáticos da economia e deixa a gravação ser verificada por hash.
- **Regras que isto impõe:**
  - proibido `System.Random`, `DateTime.Now` e qualquer dependência do tempo real dentro da Sim;
  - cada sistema tem o seu próprio gerador aleatório (`Rng.ForStream`), para que mexer num sistema não altere os outros;
  - nunca iterar sobre `Dictionary` ou `HashSet` quando a ordem influencia o resultado;
  - os sistemas correm numa ordem fixa, escrita em `Simulation.Tick()`.
- **Única exceção ao relógio real:** `SimTimings` mede o tempo de cada sistema para o painel de depuração. É só diagnóstico: o valor nunca volta a entrar no jogo, no hash nem na gravação.

### D2 — Comandos para dentro, estado e eventos para fora
- A interface só altera o jogo através de `Simulation.Commands` (por exemplo `ClearFeaturesCommand`). Os comandos são aplicados no início do tick seguinte.
- A interface lê o estado diretamente (só leitura) e consome `Simulation.Events` para notificações.
- **Porquê:** os testes conduzem o jogo exatamente como um jogador, e fica aberta a porta a repetições (replays) e a "bots" de equilíbrio.

### D3 — Mapa em camadas de arrays, com chunks de 32×32
- `WorldGrid` guarda um array por camada (elevação, terreno, fertilidade, elemento natural, dados do elemento), com um valor por célula. São 262 144 células num mapa de 512×512.
- O mapa divide-se em 256 chunks de 32×32. Cada chunk tem um número de versão, incrementado quando algo visível muda.
- **Porquê:** um sistema que só precisa de uma camada percorre memória contígua. As versões por chunk dizem ao renderer exatamente o que redesenhar.

### D4 — Árvores, arbustos e pedras são dados da célula, não entidades
- Um mapa tem cerca de 40 000 árvores no início. Cada uma ocupa 2 bytes nas camadas `Feature` e `FeatureData`.
- **Porquê:** não precisam de comportamento próprio. Como entidades custariam memória e tempo em cada tick. O autor do Banished tinha mais de 30 000 entidades num mapa grande, quase todas árvores.
- Entidades a sério ficam reservadas para o que tem comportamento: aldeões, animais, edifícios.

### D5 — Sistemas com frequências diferentes
- Aldeões (futuro): todos os ticks.
- Ecossistema: um chunk por tick, em rotação. Cada chunk é visitado a cada 256 ticks.
- Clima: uma vez por dia de jogo (100 ticks).
- **Porquê:** o custo por tick fica constante e pequeno, seja qual for o tamanho do mapa. Medido: 4,6 µs por tick com o mundo sem aldeões.

### D6 — Conteúdo em dados, validado ao arrancar
- Recursos, edifícios, climas, dificuldades e constantes de equilíbrio vivem em `src/Game/data/*.jsonc` (JSON com comentários).
- Ficam dentro do projeto Godot para irem na app exportada. O jogo lê-os pelo sistema de ficheiros do Godot (`GodotDataSource`, `res://data`); os testes e as medições leem-nos do disco (`DataLocator`).
- A extensão é `.jsonc` porque o Godot trataria `.json` como recurso JSON estrito e rejeitaria os comentários que documentam os valores.
- `GameData.Load` verifica todas as referências cruzadas e rejeita campos mal escritos. Um erro nos dados falha ao arrancar, com uma mensagem que lista todos os problemas.
- **Porquê:** o autor do Banished arrependeu-se de ter tipos de recurso e profissões no código (ver doc 02, secção 7). Aqui, acrescentar um recurso ou edifício não deve exigir C#.
- **Nota técnica:** nos registos de dados, só os campos `required` usam `init`. Os opcionais usam `set`, porque o gerador de código do `System.Text.Json` perde os valores por omissão dos campos `init`. Há um teste que protege isto.

### D7 — Navegação em três camadas
- `NavMap` calcula o custo de cada célula a partir do terreno, do elemento natural e dos edifícios que bloqueiam, sem cópia do mapa. Mantém também um mapa de conectividade (regiões ligadas), que responde a "existe caminho?" em tempo constante.
- `PathFinder` é um A* de 8 direções, sem cortar esquinas, com custos inteiros e memória reutilizada (zero lixo por pesquisa).
- `PathService` partilha o A* com um **orçamento por tick contado em nós expandidos, nunca em tempo** (um orçamento em tempo dependeria da velocidade do computador e quebraria o determinismo). Quem fica sem orçamento tenta no tick seguinte.
- `CoarseGraph` estima distâncias a pé para as decisões: cada chunk divide-se nas suas zonas ligadas (nós), ligadas às zonas vizinhas que se tocam. Se há linha de vista, usa a distância em linha reta; senão, A* sobre os nós e "esticar a corda" com linha de vista. Erro médio medido abaixo de 15% em mapas reais e com desvios.
- O grafo depende só do terreno, dos edifícios sólidos e das pontes (nunca de árvores nem de estradas de terra), por isso é função pura da topologia: não se grava e reconstrói-se ao carregar, sempre igual. **Regra:** tudo o que `GroundCostAt` lê tem de incrementar `TopologyVersion` quando muda. Uma versão anterior lia as estradas de terra sem as declarar e fazia os jogos carregados divergirem; um teste compara agora um grafo novo com o vivo depois de construir estradas, pontes e casas.

### D15 — Aldeões, tarefas e edifícios
- **Entidades em arrays por campo** (`VillagerStore`, `BuildingStore`, `TaskBoard`), com posições reutilizadas e identificadores com geração (`EntityId`), para que uma referência antiga nunca aponte para outra entidade. A lista de posições livres e as gerações fazem parte do estado (gravadas e no hash). Percorre-se sempre por ordem de posição, nunca por ordem de um dicionário.
- **Planos de ações:** cada aldeão tem uma pequena fila (andar, trabalhar, recolher, depositar). Com a fila vazia, decide um plano novo. Tudo o que pode mudar entretanto (a árvore morreu, o armazém encheu, o caminho ficou bloqueado) é verificado outra vez quando a ação corre.
- **Movimento inteiro:** cada passo custa o custo da célula × `ticksPerCell`; o aldeão avança 10 por tick. Terreno aberto = 1 célula por segundo a 1×, como no original. Sem colisões entre aldeões (o original também não as tem).
- **Escolha de tarefas:** só aceita tarefas dentro de um raio que cresce com a idade da tarefa (solução do original para a "marcha da morte"); entre as mais próximas em linha reta, escolhe pela distância a pé estimada. Tarefas inalcançáveis (outro lado do rio) ficam por fazer e aparecem a cinzento.
- **Armazéns por peso e categoria:** pilhas para matérias-primas (250 por célula), celeiro para comida e ferramentas; os colonos chegam com uma carroça que guarda os bens iniciais. Pesos e carga de 100 vêm do original.
- **Posição desenhada:** a simulação guarda a posição no fim do tick anterior; o desenho interpola com `SimRunner.Alpha`, para movimento suave a qualquer velocidade.
- **Gravação v3:** inclui aldeões (com caminhos e planos), edifícios e inventários, tarefas e reservas, ocupação e a fila de comandos ainda por aplicar.

### D16 — Construção, estradas e pontes
- **Estados:** a limpar o terreno → em construção → concluído (`BuildState`). Ao colocar um edifício, as árvores e pedras no local tornam-se tarefas de recolha **urgentes** (feitas antes das normais); os arbustos são simplesmente removidos. Edifícios sem custo (pilhas, campos) concluem-se assim que o terreno fica limpo.
- **Materiais:** os trabalhadores vão buscar o que falta a qualquer armazém (incluindo a carroça) e levam-no à obra. A quantidade é **prometida à obra** no momento da decisão (`ReservedAmount`), para que dois aldeões nunca tragam os mesmos toros; se a entrega falhar, a promessa é desfeita.
- **Trabalho:** só os construtores trabalham nas obras; 1 unidade de trabalho do original = 30 ticks (`laborTicksPerUnit`). Sem obras, os construtores fazem trabalho de trabalhador, como no original.
- **Profissões por número:** o jogador escolhe quantos construtores quer (`SetProfessionCommand`); a reatribuição faz-se pela ordem das posições, todos os dias e quando o número muda.
- **Pausar, cancelar e demolir:** cancelar devolve tudo o que foi entregue; demolir um edifício concluído devolve 50% do custo. As devoluções vão diretamente para o armazém mais próximo com espaço (ninguém as carrega).
- **Estradas e pontes** são obras em linha reta que, ao concluir, passam para a camada `Road` do mapa e a obra desaparece. Os custos de movimento passaram a relva 20 / estrada 17 (+17,6%, como os ~17% do original). A ponte de madeira (4 toros + 1 pedra por célula, pontas em terra, meio sobre água) liga as margens e muda a conectividade.
- **Regras de colocação** numa função pura partilhada pela simulação e pela pré-visualização: água, montanha, ocupação, estradas, declive (1,5 m; o dobro para edifícios que se pisam), forma em linha e forma de ponte.
- **Edifícios sólidos** só bloqueiam a passagem quando ficam concluídos; os aldeões que estejam lá dentro são postos na célula livre mais próxima.
- **Desempenho:** a heurística do A* usa o custo da estrada só quando já existem estradas (`RoadCellCount`), senão os caminhos ficariam 2,5× mais lentos; a escolha de armazém pré-filtra os 3 mais próximos em linha reta; a procura de tarefas salta a passagem das urgentes quando não há nenhuma.
- **Gravação v4:** estados de obra, materiais entregues e prometidos, rotação, profissões e metas, camada de estradas.

### D17 — Necessidades, casas, produção e animais
- **Necessidades em inteiros por tick** (`NeedsConfig`): saciedade (uma refeição de 5 de comida dura 1800 ticks: ~100 de comida por ano, como no original), calor (perde-se 1 por tick por grau abaixo de 7 °C) e saúde (fome ou frio a zero tiram saúde; com saúde a zero o aldeão morre). A temperatura de cada tick é arredondada para baixo a graus inteiros antes de entrar nas contas.
- **Fome com distância:** abaixo do limiar o aldeão larga o que está a fazer (fica com o que leva) e vai comer; longe da comida vai mais cedo (caminho estimado + metade da margem). Come em casa ou, se estiver mais perto, no celeiro; quem leva comida na mão come dela. O frio também conta com o caminho para casa.
- **Casas:** cada família ocupa uma casa livre (atribuição diária, por ordem de posição); a casa guarda comida e lenha (300 de peso), que os moradores vão buscar ao armazém quando baixa (a quantidade prometida conta, para não irem todos). A lareira só gasta lenha com moradores e frio: 1 lenha = 3600 graus·tick, ~25-40 por inverno.
- **Morte:** liberta a tarefa, a promessa à obra ou à casa e o que levava (vai para o armazém mais próximo); evento `VillagerDied` com o nome (o lugar é reutilizado).
- **Locais de trabalho como dados:** profissão, vagas, receita (lenhador 1 toro → 3 lenha; ferreiro 1 ferro + 1 toro → 1 ferramenta), caça ou recolha. Os trabalhadores saem dos trabalhadores comuns por ordem de posição; o jogador limita vagas por edifício (`SetWorkersCommand`) ou por profissão. Sem trabalho, os especialistas fazem trabalho de trabalhador.
- **Ferramentas:** cada aldeão vai buscar uma ao armazém; gastam-se com o trabalho (25 000 ticks); sem ferramenta trabalha a metade da velocidade.
- **Recolector:** colhe bagas dos arbustos no círculo da cabana sem os destruir; os arbustos voltam a crescer quando está quente (~90 por ano).
- **Veados** (`DeerSystem`): manadas que vagueiam em volta de um centro e o deslocam para floresta sossegada, longe de edifícios. O caçador mata um veado no círculo da cabana; cada abate dá 200 de carne e a cabana espera 2 meses (como no original).
- **Carroça como último recurso:** quando nenhum armazém pode receber um bem, a carroça dos colonos recebe-o. Sem isto todos podiam ficar com bens na mão enquanto o terreno da primeira pilha precisava de ser limpo.
- **Bot de referência** (`ReferenceBot`): uma abertura fixa que joga só por comandos (pilha, casas, lenhador, recolector, celeiro, e marca mais floresta ou pedra quando faltam). Prova o critério da fase: 4 famílias sobrevivem ao primeiro inverno (30 de 30 sementes testadas; 5 nos testes).
- **Gravação v5:** necessidades, casas, famílias, locais de trabalho, ferramentas, calor das casas, vagas, espera da caça e veados.

### D18 — Campos, solo, neve e ecossistema
- **Campos** (`FarmingSystem`, sem estado próprio; o estado vive em `BuildingStore`): um agricultor por 56 células (até 4), calculado pela área (`MaxWorkers`). Semeia-se célula a célula na primavera em dias acima de 4 °C; a cultura soma graus-dia acima de 5 °C e amadurece no fim do verão num clima temperado; colhe-se célula a célula e a colheita espera no campo até ser levada (15 por célula). Uma vez por dia o campo avança no ano.
- **Geada:** reduz o rendimento de uma cultura a crescer (5 por dia de geada) e mata depressa uma cultura madura por colher (34 por dia). O que fica no campo na viragem do ano perde-se.
- **Solo:** o rendimento de cada célula segue a sua fertilidade (referência: a média da relva nos mapas, 45), a saúde da cultura e o verão (seco 70%, chuvoso 85%). Cada colheita gasta 6 de fertilidade; um ano de pousio (`SetFallowCommand`, conta a partir do ano seguinte) devolve 20. A fertilidade é uma camada do mapa (já gravada e no hash) e as mudanças marcam o bloco para a sobreposição.
- **Neve:** a profundidade (do clima) torna-se, uma vez por tick, uma percentagem inteira: abranda o andar até 20% (também nas estimativas de caminho para comer e aquecer) e impede a recolha de bagas acima de 25%.
- **Florestador:** planta rebentos em células livres do círculo (nunca encostadas a edifícios) e abate árvores adultas não marcadas para os trabalhadores; alterna por dia.
- **Veados:** crias na primavera, mortes todos os meses e mais nos invernos rigorosos, teto de densidade e divisão de manadas grandes. Estável a 10 anos nos três climas.
- **Florestas:** cada bloco de 32×32 guarda uma capacidade (as árvores iniciais + 20%, pelo menos +16), gravada; as sementes só pegam abaixo dela. Sem pessoas, 20 anos estabilizam em cerca de +16%.
- **Gravação v6:** estado dos campos, pousio e capacidade de árvores por bloco.
- **Critério da fase:** o plano de referência (com campo e, quando há uma manada a 55 células ou menos, cabana de caça junto a ela) atravessa três anos sem mortes em 30 de 30 mapas; caça em 20 deles. Três mapas com inverno rigoroso e caça estão nos testes, que confirmam o inverno e a carne.
- **Testes de determinismo** gravam a meio de semear, colher, abater e plantar, e repetem um pousio através da viragem do ano. Um teste mede a lenha: 31 no outono e inverno temperados (original: 25-30).

### D8 — Gravação binária versionada com verificação
- Cabeçalho (assinatura, versão, hash do estado e um resumo: aldeia, ano, mês, clima, dificuldade, seed) seguido do corpo comprimido com zlib. O ecrã de carregar lê só o resumo.
- Grava o mapa completo e não apenas a seed, para que gravações antigas sobrevivam a mudanças no gerador.
- Ao carregar, o hash é recalculado. Se não coincidir, ou se o ficheiro estiver truncado, é rejeitado.
- **Sem pausas ao gravar:** `SaveGame.Capture` copia o estado no fio do jogo (0,1 ms medido). Depois `Snapshot.WriteTo` calcula o hash, comprime e escreve noutro fio (24 ms).
- **Escrita atómica:** `SaveStore` escreve num ficheiro temporário e só depois o renomeia, para que uma falha nunca destrua a gravação anterior. As gravações ficam em `~/Library/Application Support/Emberfold/saves` (em Windows, `%APPDATA%\Emberfold\saves`; em Linux, `~/.local/share/Emberfold/saves`).
- **Gravação automática** no início de cada estação. F5 grava e F9 carrega a gravação da aldeia.
- **Registo de comandos:** cada comando aplicado é guardado com o tick em que foi aplicado (`CommandQueue.Log`) e vai na gravação. `Simulation.Replay` volta a jogar o jogo desde o início e tem de chegar ao mesmo hash. Cada tipo de comando tem um número fixo (`CommandType`), que faz parte do formato.
- Versão atual do formato: **2**. A versão 1 (Fase 0) deixou de ser suportada; não existiam gravações guardadas.

### D9 — Apresentação criada em código
- Existe uma única cena (`Main.tscn`). Terreno, árvores, câmara, luz e interface são criados em C#.
- **Porquê:** tudo fica em ficheiros de texto fáceis de rever, comparar e gerar. Cenas feitas à mão no editor só entram quando houver arte que o justifique.

### D10 — Renderização por instâncias e por chunks
- Terreno: uma malha por chunk (33×33 vértices), com a cor por vértice.
- Elementos naturais: um `MultiMesh` por chunk e por tipo, desenhado numa única chamada. Só é reconstruído quando a versão do chunk muda, no máximo 24 chunks por fotograma.
- Variação visual (rotação, escala, tom) derivada de um hash da célula. Não é guardada.
- **Detalhe à distância:** como a câmara olha sempre para baixo, tudo no ecrã está a uma distância parecida. Um único interruptor global troca as árvores por modelos simplificados acima de 120 m de distância da câmara. Reduziu o pior caso de 2,7 para 0,9 milhões de triângulos.
- **Sombras:** o alcance das sombras acompanha o zoom (de 60 a 420 m).
- **Reconstruir sem lixo:** cada tipo de elemento tem um buffer reutilizável do tamanho de um chunk, enviado com `RenderingServer.MultimeshSetBuffer` a partir de um `ReadOnlySpan`. Cada `MultiMesh` tem limites (AABB) definidos à mão, para o motor não os recalcular.

### D13 — Estações e sobreposições nos shaders
- Há três materiais partilhados: `terrain.gdshader` (todo o terreno), `features.gdshader` (todas as árvores, arbustos e pedras) e `water.gdshader`.
- `SeasonController` transforma o calendário e o clima em poucos números (folhas, outono, inverno, neve, gelo) e passa-os aos materiais em cada fotograma. Mudar de estação não reconstrói nada no mapa.
- Os valores são funções suaves da posição no ano, não do nome da estação, para que a mudança seja gradual.
- Nos modelos, o alfa da cor de vértice indica a parte: 1 = folhagem caduca (muda de cor e cai), 0,5 = folhagem perene, 0 = tronco, pedra, bagas. Ao cair, a copa encolhe para o seu centro no shader de vértices; os ramos ficam à vista.
- Os shaders recebem cores sRGB e convertem-nas para linear; a neve usa um albedo moderado (0,6) para não ficar queimada com o tonemapping.
- **Textura de dados do mapa** (`MapDataTexture`), 512×512 RGBA8, um texel por célula, lida pelo shader do terreno: R = fertilidade, G = facilidade de passagem, B reservado para estradas (3.13), A reservado para campos (5.10). Atualiza-se pelas versões dos chunks e envia-se ao GPU no máximo 4 vezes por segundo.
- A grelha e o contorno da célula sob o cursor e da selecionada são desenhados no shader do terreno, sem malhas extra.

### D14 — Aplicação, sessões e interface
- `Main` é a aplicação: carrega os dados, mostra os menus e cria ou destrói sessões. `GameSession` é um jogo: tem a simulação e todos os nós que a mostram, e é libertada inteira quando o jogador sai.
- A interface usa um tema único (`GameTheme`) e uma pequena fábrica (`Ui`). Os ecrãs nunca definem cores ou tamanhos à mão. Textos em `Texts`, num só sítio.
- A escala da interface acompanha a resolução (`stretch mode = canvas_items`, base 1600×900).
- **Entrada por ações:** o código só pergunta por ações (`InputActions`), nunca por teclas, para o ecrã de teclas da tarefa 7.4. O botão esquerdo fica livre para ferramentas; o direito arrasta o mapa; no trackpad, dois dedos movem e o gesto de pinça faz zoom; o scroll faz zoom para o cursor.
- **Seleção sem física:** `TerrainPicker` encontra a célula sob o rato avançando ao longo do raio da câmara contra a altura do terreno e refinando por bisseção.
- **Regra de desempenho:** passar um `string` onde o Godot espera um `StringName` (parâmetros de shader, ações) cria um objeto novo em cada chamada. Nos caminhos críticos usam-se `StringName` em cache. Assim a alocação em jogo desceu de cerca de 80 KB/s para 4 KB/s.

### D19 — População e competências
- **Idades:** cada aldeão tem sexo e tick de nascimento; envelhece 5 anos de idade por ano de jogo (original). Criança até aos 10, idoso a partir dos 60, reformado aos 70; morte por velhice a partir dos 60, com probabilidade que cresce com a idade. Gerador aleatório próprio (`RngStream.Population`).
- **Capacidades num só sítio** (`CarryOf`, `SpeedOf`, `IsWorkingAdult`, `ProductivityPercent`): crianças a partir dos 6 recolhem perto de casa (20 células) com um terço da carga; idosos andam a 80% e carregam 60%; bebés e reformados esperam em casa; só adultos em idade de trabalhar têm profissão.
- **Casais e nascimentos:** um casal novo só se forma havendo uma casa vazia (original). Ordem diária: famílias sem casa, depois casais novos, depois solteiros. Um casal com espaço em casa e comida armazenada (20 por pessoa) concebe com 22% por mês; o bebé nasce 6 meses depois; a mulher até aos 40.
- **Condições iniciais:** casais com as crianças de cada dificuldade (difícil: 8 adultos e 5 crianças, como o original) e os edifícios da dificuldade já construídos.
- **Competências:** 0 a 100 por profissão; sobem 1 ponto por 400 unidades de trabalho, descem 1 a cada 30 dias sem prática. Produtividade de 60% a 130% por um acumulador de trabalho por aldeão (sem ferramenta, metade); os colonos começam com 57 (100%), por isso todas as calibrações anteriores se mantêm. Locais de trabalho e construtores escolhem os mais competentes; os recém-nascidos herdam 20% da competência dos pais na profissão destes.
- **Frio a caminho de casa:** a decisão de largar o trabalho por frio conta o caminho até casa (estimativa em linha reta com neve e idade), e o frio vem antes da fome.
- **Gravação v7:** sexo, nascimento, cônjuge, gravidez, competências, prática, acumulador de trabalho e o gerador da população.
- **Gravação v8 (Fase 7):** histórico mensal da aldeia (`Statistics/VillageStatistics`: população, comida, lenha e ferramentas, até 100 anos). As gravações v7 continuam a abrir, com o histórico vazio (o hash delas é verificado sem o histórico). Cada versão suportada tem um ficheiro de referência em `src/Sim.Tests/saves/` (teste `CompatibilityTests`).
- **Critério da fase:** o plano de referência joga 5 anos: os inícios difíceis chegam a 32-48 habitantes (cerca de 40), os médios a 40-60 e os fáceis a 48-72 (cerca de 10 por família inicial), sem mortes de fome ou de frio nos 7 casos dos testes. Em 30 mapas difíceis: 27 sem nenhuma morte, população no ano 5 entre 32 e 50 (média 40); as sementes 1, 18 e 30 perdem 1 a 4 pessoas. Médio e fácil só foram varridos com 10 sementes (médio, semente 3: 3 mortes de fome).
- **Desempenho:** sem interface, 300 aldeões custam 80 µs por tick (meta da fase: 0,5 ms). Dentro do jogo, com a multidão ao perto, o tick chega a 1,3-1,5 ms: acima da meta; a otimização é a tarefa 7.11.

### D11 — Câmara como no original
- Olha sempre para um ponto do chão e nunca mostra o horizonte. A inclinação vai de 38° (perto) a 66° (longe).
- **Porquê:** foi esta restrição que tornou o Banished viável (doc 02, lição 11). Dispensa paisagem distante e permite o interruptor global de detalhe.

### D12 — Convenções de código
- Código e comentários em inglês. Documentação e textos do jogo em português de Portugal.
- Avisos do compilador são erros. `Nullable` ativo. Estilo definido em `.editorconfig`.
- Nos caminhos críticos (tudo o que corre por tick ou por fotograma): sem LINQ, sem alocações, sem `foreach` sobre interfaces.
- Um ficheiro por conceito. Comentários explicam o porquê, não o quê.

### D20 — Arte gerada em código

Passagem de arte feita antes da Fase 7. Não há ficheiros de imagem nem de modelos: tudo é gerado no arranque, em `src/Game/scripts/Art/`.

- `TextureLibrary`: um `Texture2DArray` de superfícies de 256² que se repetem (tábuas, troncos, colmo, telha de madeira, pedra, reboco, casca, folhagem, ramos de folhas, agulhas, rocha...), com mapa de normais tirado de um relevo, e uma textura de ruído para o terreno. A paleta, a telha (agora de barro), a pedra e a luz mudaram na D68.
- `ModelBuilder`: constrói malhas com UV em unidades do mundo; UV2.x é a camada da textura, UV2.y a marca de animação e o alfa da cor a "parte" (folha caduca, perene, sólido).
- `BuildingModels`, `NatureModels`, `PeopleModels` (veados e cargas), `CropModels`: os modelos. Edifícios com 3 variantes por tipo, adereços, andaimes e pilhas de bens; árvores de folha com ramos de folhas recortadas (alfa) à volta de um miolo escuro; coníferas em andares de ramos; searas em três regos por célula.
- Shaders: `model` (edifícios, adereços, veados, searas; neve; `reveal_height` por instância para a obra), `features` (árvores e pedras), `villager`, `terrain` (relva, terra batida dos pátios e estradas, solo lavrado dos campos pelo canal A = 128 do `MapDataTexture`, neve).
- Luz: sol quente, cascatas de sombra adaptativas (4 perto, 2 longe), SSAO só perto, nevoeiro leve, FXAA. A exposição desce com a neve para o branco não estourar.
- `tools/art-shots.sh` fotografa a aldeia de teste (`DevScenarios.AddArtVillage`) para `out/bench-arte-*.png`: é a forma de rever a arte.
- Custo: com 300 aldeões a 2560×1440, 61 a 84 FPS (antes 110 a 120), acima dos 60 FPS pedidos em todas as vistas; recuperar mais margem fica na tarefa 7.11.
- Pessoas e veados: são a exceção, modelados no Blender por script (`tools/art/figures.py`, corrido por `tools/build-models.sh`). Cada figura é uma lista de peças feitas de sólidos simples, fundidas numa pele (remesh por voxels), alisadas e reduzidas; a oclusão ambiente fica cozida na cor dos vértices. O resultado vai para `src/Game/models/*.mdl` (formato próprio, lido por `Art/ModelFile.cs`), que fica no repositório: o jogo não precisa do Blender para correr. Dois aspetos por sexo (coifa e avental, ou véu e touca; capuz com cabeção, ou chapéu de palha e barba: D71), cerca de 2000 a 2500 triângulos cada. O veado (1500 triângulos) tem o seu shader (`animal.gdshader`, D70), com as pernas a trotar em pares diagonais.
- Árvores de folha em três níveis de detalhe, trocados pela distância da câmara (até 70, até 125, mais longe): copa completa, três tufos com ramos maiores, e uma só massa.
- Terreno: a relva e a terra batida usam camadas do mesmo `Texture2DArray` (prado e terra) a duas escalas; a neve tem ondulação de vento, mais azul nas covas.

### D21 — Interface, som e opções do MVP (Fase 7)

- **Histórico da aldeia na simulação.** As estatísticas (`Statistics/VillageStatistics`) guardam uma amostra por mês (população, comida, lenha, ferramentas), num anel de 100 anos. Ficam na simulação e não na interface para sobreviverem a gravar e carregar; entram no hash e na gravação v8.
- **Som gerado em código** (`scripts/Audio/`), como a arte: ambiente por estação (vento, vento frio, aves, grilos) em ciclos sem costura, sons de trabalho posicionais e sons de interface. Quatro grupos (`Master`, `Ambience`, `Effects`, `Interface`) com volume nas opções. Os sons de trabalho usam 10 vozes 3D reutilizadas; nada é alocado por fotograma.
- **Animação de trabalho no shader dos aldeões.** `WorkMotions.Of` lê da simulação o que cada aldeão está a fazer (cortar, picar, martelar, bigorna, apanhar, ceifar, pescar, caçar, trabalho de bancada). `VillagerView` escolhe o movimento e a fase do golpe; o som usa o mesmo relógio, ritmo e desfasamento, por isso o golpe soa quando o braço desce. Como o corpo se mexe está na D70.
- **Opções do jogador** em `user://settings.cfg` (`GameSettings`), fora das gravações: qualidade gráfica (Baixa, Média, Alta: sombras de contacto, cascatas de sombra e escala do 3D), ecrã inteiro, sincronização vertical, volumes e teclas. As corridas automáticas (`--bench`, `--ui-tour`) não leem nem escrevem este ficheiro.
- **Ajuda (F1)** com as teclas lidas do `InputMap` (acompanha a troca de teclas) e uma lista de primeiros passos que se marca sozinha pelo estado da aldeia; abre no início de cada jogo novo.
- **Duração do ano:** 30 minutos a 1× (20 ticks por segundo). Muda só o ritmo do relógio; todas as taxas são por tick, por isso o equilíbrio não muda.

### D22 — Variedade alimentar (Fase 8)

- **Sementes, rebentos e gado conhecidos** ficam num só sítio (`Farming/SeedBank`): cada dificuldade traz os seus (Fácil tudo, Médio parte, Difícil só trigo); os recolectores encontram de vez em quando sementes e rebentos, e os caçadores podem trazer um animal perdido. Decisão do utilizador: na Fase 11 o comércio será outra fonte. Ritmo (afinado com o utilizador): uma semente em cada 100 idas de um recolector; nos testes, uma aldeia em Difícil conhece 2 a 8 culturas ao fim de 5 anos.
- **Confirmado pelo utilizador:** par reprodutor grátis em cada pasto de um tipo que a aldeia tenha; árvores do pomar com a idade do pomar; fome extrema antes do frio.
- **Culturas** (`farming.crops` em `config.jsonc`): graus-dia, geada e rendimento por cultura. Cada campo guarda a cultura deste ano e a escolhida (comando `ChooseCrop`, número 10): muda logo se ainda nada foi semeado, senão no ano seguinte.
- **Pesca** (`Fishing/FishSystem`): peixe por bloco do mapa (capacidade pela água), crescimento logístico diário; o cais apanha conforme a água no círculo e o peixe que lá resta, por isso cais sobrepostos esgotam-no. O cais tem de ficar em terra com água encostada a um lado.
- **Dieta**: cada alimento tem um grupo (cereais, vegetais, fruta, proteína). Cada aldeão guarda o dia em que comeu cada grupo, escolhe o grupo comido há mais tempo e leva para casa o que lá falta. A saúde máxima é 60% mais 10% por grupo comido na última estação. Os recolectores trazem também raízes e cogumelos.
- **Pomares** (`Farming/OrchardSystem`): árvores a cada 3 células na largura e 2 na altura, plantadas pelos agricultores; todas têm a idade do pomar (contada da primeira plantação): fruto a partir dos 4 anos, colheita plena aos 6, quebra a partir dos 18, morte aos 25 e replantação. São edifício e não elementos do mapa, por isso lenhadores e silvicultores nunca lhes tocam.
- **Gado** (`Farming/LivestockSystem`): animais contados por pasto, não um a um. Reprodução e produtos acumulam sem dados aleatórios; o pastor abate o que passa da capacidade e recolhe ovos e lã. Um par reprodutor nunca é abatido. Mudar de animal num pasto faz o pastor abater o rebanho primeiro.
- **Estrume**: no início de cada ano, os campos a menos de 12 células de um pasto com animais recuperam 10 de fertilidade em todas as células.
- **Gravações v9 a v13**: cada versão acrescenta estado (peixe; culturas e sementes; dieta; pomares e rebentos; gado). O corpo da gravação passou a dizer quantos recursos e profissões tinha, para que recursos, edifícios e profissões novos se acrescentem sempre no fim das listas. As versões antigas migram ao carregar (sem novo estado, ou com o da dificuldade); o hash só é verificado na versão atual. Há gravação de referência de cada versão.
- **Correção de prioridades**: quem está quase a morrer de fome e ainda não está a gelar come primeiro (antes, o frio mandava-o buscar lenha longe e morria de fome); quem tem comida nas mãos come dela.

### D23 — Roupa, pedra e minério (Fase 9)

- **Pedreira e mina** (`ExtractionDef` nos edifícios): jazigo próprio que se esgota (pedreira 8000 de pedra; mina 7000 de reserva, ferro a 2 por unidade ou carvão a 3, escolhido no painel com o comando `ChooseCrop`). A mina tem de encostar à montanha. Ao remover uma delas fica um buraco (`TerrainType.Pit`) onde não se anda nem se constrói. Acidentes raros por ciclo de trabalho (5 e 8 em 10 000), contados como causa de morte própria (`DeathCause.Accident`).
- **Carvão e aço**: as casas queimam primeiro o combustível de `burnOrder` mais baixo (lenha antes de carvão). Ferramentas de aço (ferro, tronco e carvão) duram o dobro; o aldeão leva a ferramenta que mais dura. O ferreiro e o alfaiate têm várias receitas (`recipes`), escolhidas como a cultura de um campo.
- **Casacos** (categoria `Clothing`): de couro e de lã deixam passar 65% do frio, o quente 40%; gastam-se só enquanto o aldeão sente frio. Vão-se buscar ao celeiro como as ferramentas, o mais quente primeiro. O couro vem do gado e da caça (10 por veado), a lã das ovelhas. Cada dificuldade traz casacos de couro (60, 30, 20).
- **Casa de pedra** (`fuelUsePercent` 55): cada tronco aquece-a quase o dobro do tempo.
- **Pensão** (`households` 5, 25 lugares): recebe famílias sem casa quando não há casa vazia; não conta como casa vazia para casais novos; ali não há gravidezes; todas as manhãs uma família da pensão muda-se para a primeira casa vazia (antes dos casais novos). Os solteiros ficam.
- **Estrada de pedra** (`RoadKind.Stone`, custo 15 contra 17 da de terra e 20 da erva, ou seja +33% de velocidade contra +17%): pode-se pôr por cima da de terra; uma de terra por cima de uma de pedra não a estraga. **Túnel** (`RoadKind.Tunnel`, forma `Tunnel`): linha com terra firme nas pontas e só montanha no meio; as células continuam montanha mas passam a andar-se, como as pontes sobre a água (o grafo grosso conta-as como chão).
- **Gravações v14 a v16**: pedreiras, minas e buracos; ferramentas de aço; casacos. Casas de pedra, pensões, estradas de pedra e túneis não acrescentam estado (só valores novos em listas existentes).
- **Correção de prioridades**: um aldeão a gelar e com fome largava o plano por causa da fome e a decisão seguinte voltava a escolher o frio, a cada tick, até morrer parado. Agora a fome não interrompe quem está a gelar e já vai buscar lenha para casa; quem tem só algum frio continua a parar para comer (encontrado pelo bot em Difícil, semente 10, que serve de teste de regressão).
- **Bot de referência**: constrói pedreira, mina (se houver montanha perto), alfaiate (com couro ou lã e ferro), casas de pedra (com pedra e ferro de sobra), manda apanhar minério de ferro e faz outro celeiro quando os que há estão quase cheios. Nos testes, todas as aldeias têm pedreira e casas de pedra; as que têm couro ou lã têm alfaiate e gente de casaco. Duas aldeias de teste (semente 4) não têm caça nem gado, logo não fazem casacos.
- **Decisões nossas, para o utilizador confirmar**: casacos iniciais por dificuldade; força dos casacos (65% e 40%); acidentes (5 e 8 em 10 000 ciclos); estrada de pedra +33%; pensão sem nascimentos e sem solteiros a mudar-se; couro da caça (10 por veado); o celeiro guarda também roupa.

### D24 — Saúde e felicidade (Fase 10)

- **Felicidade** (0 a 100, `VillagerSystem.Mood`): cada aldeão tem um alvo calculado a partir da vida dele, e a felicidade aproxima-se 4 pontos por dia, uma vez por dia por aldeão, espalhado pelos ticks. Entram no alvo:
  - fome e frio;
  - estar sem casa;
  - luto (morte na família, 1 ano; metade se houve campa) e alegria (casamento ou nascimento, 1 ano);
  - casaco e variedade da dieta;
  - pedreira ou mina à porta;
  - poço, taberna e cemitério perto de casa (cada tipo conta uma vez);
  - capela com clérigo (todos, enquanto houver lugares; senão uma parte);
  - cerveja bebida há menos de 90 dias;
  - doença.
- **Efeito da felicidade:** a partir de 50 o aldeão está contente, trabalha a 100% e não para. Abaixo de 50 trabalha mais devagar (80% a 0) e, quando decide ir trabalhar, às vezes fica parado (até 30% das vezes). A fome e o frio continuam a passar à frente. Aldeias pequenas começam contentes (70), como o original foi reequilibrado.
- **Edifícios novos:** poço, capela (clérigo, 200 lugares), taberna (cervejeiro; 10 de cerveja de 100 trigo, 60 bagas ou 30 fruta), cemitério (1 trabalho e 1 pedra por célula; uma campa por célula do interior; as lápides desfazem-se em 4 a 6 anos), ervanário (2 trabalhadores, círculo de 62) e hospital (médico, 30 camas). Categoria de construção "Serviços"; categorias de recurso `Drink` e `Medicine` (o celeiro aceita ambas).
- **Ervas:** cada ida do ervanário traz ervas na proporção das árvores adultas no círculo (cheio com 200). Abaixo de 75% de saúde, um aldeão toma uma erva do armazém (no máximo uma a cada 10 dias): recupera meio coração (100) e, durante a janela da dieta, a erva conta como um grupo de comida em falta.
- **Doenças:** as 12 do original passam a dados, com as probabilidades de morte, raios e pesos da lista de um jogador; o "tempo entre transmissões" foi lido como décimos de 10 dias.
  - Surtos: no início de cada mês, 2,5% de probabilidade, mais até 15% conforme a parte da aldeia com pouca saúde.
  - A doença dura 20 dias. Em casa, o doente perde um coração de saúde.
  - Contágio: cada doente tem uma oportunidade por intervalo, dentro do raio; apanha-se com 15% de probabilidade com saúde cheia e 60% sem saúde. Depois fica-se imune a essa doença durante um ano.
  - O doente deixa de trabalhar. Se tiver menos de 70% de saúde e houver cama, vai para o hospital; senão descansa à porta de casa.
  - No hospital não contagia, é alimentado e aquecido, e morre a um terço; com uma erva do armazém, a metade disso.
  - A morte decide-se por sorteio no fim da doença e fica com causa própria (`DeathCause.Disease`).
- **Fluxos aleatórios novos:** `Mood` (pausas e lápides) e `Health` (surtos e contágio), guardados na gravação, para não baralhar os sorteios que já existiam.
- **Gravações v17 a v21:** felicidade, luto e alegria; campas e cerveja; ervas; doenças e imunidade; felicidade e saúde no histórico das estatísticas.
- **Interface:**
  - painel do aldeão com felicidade, razões e doença;
  - painéis dos edifícios novos;
  - avisos de surto;
  - gráficos de felicidade e saúde médias;
  - sobreposição de felicidade (tecla O): um círculo por casa, de vermelho a verde, com um anel roxo onde há doentes.
- **Correções encontradas pelo caminho:**
  - um lote de 1200 ticks na taberna nunca acabava, porque as refeições o interrompiam e o progresso perdia-se; passou a 600, como o ferreiro;
  - a cerveja passou a pesar 5, para sair da taberna de dois em dois lotes;
  - os doentes internados deixaram de sair para comer, o que os fazia contagiar pelo caminho.
- **Decisões nossas, para o utilizador confirmar:**
  - os valores da felicidade (base 60, limiar 50, penalizações);
  - pausas e produtividade abaixo de 50;
  - surtos a 2,5% por mês;
  - duração e contágio das doenças;
  - leitura do "tempo entre transmissões";
  - o hospital a um terço das mortes;
  - ervas a uma por 10 dias;
  - cerveja de 90 em 90 dias e com peso 5;
  - o luto a metade com campa.

### D25 — Línguas: pt-PT e EN (tarefa 11.0)

- **Pedido do utilizador (dezembro de 2026):** o jogo existe em português de Portugal e em inglês. A documentação continua só em pt-PT.
- **Textos da interface:** em `src/Game/locale/pt-PT.jsonc` e `en.jsonc`, um objeto plano de chave para texto, com marcadores `{0}`. `UI/Texts*.cs` mantém a mesma interface, mas cada texto vem de `Lang.T`/`Lang.F`. Frases inteiras, nunca bocados colados no código; o género e o plural do português têm chaves próprias.
- **Nomes dos dados:** cada recurso, edifício, clima, dificuldade e doença tem `name` (pt) e `nameEn` nos ficheiros de dados, e o carregamento recusa os que não o tiverem. No jogo passam sempre por `Lang.Name(def)`. Os nomes de aldeias e de pessoas são nomes próprios e não se traduzem.
- **Números:** cada língua escreve-os à sua maneira (pt "0,2" e "7,5 mil"; en "0.2" e "7.5k"). O projeto corre com globalização invariante, por isso o formato é construído à mão em `Lang`.
- **Escolha da língua:** a língua do sistema na primeira vez; depois, a das Opções (o ecrã é redesenhado logo). A simulação e as gravações nunca guardam texto traduzido. Nos testes automáticos usa-se `--lang=pt|en`.
- **Testes:** as duas línguas têm as mesmas chaves e os mesmos marcadores, sem textos vazios; todos os dados têm nome em inglês; uma varredura recusa texto escrito nos scripts fora dos ficheiros de língua (exceto mensagens para quem programa).

### D26 — Mercado e comércio (Fase 11)

- **Mercado** (`IsMarket`): armazém de 10 000 com vendedores (profissão nova, carrinho de 500). Os vendedores trazem dos armazéns um pouco de cada bem de consumo (comida, lenha, ferramentas, roupa, cerveja, ervas), até 250 de peso de cada. Regras de procura:
  - os produtores nunca entregam no mercado;
  - obras, ofícios, vendedores e comerciantes nunca vão buscar ao mercado;
  - quem consome (refeições, abastecer a casa, casacos, cerveja, ervas) usa o mercado mais próximo cujo círculo (90 de diâmetro) cobre o sítio onde está;
  - nada volta do mercado para os armazéns.
- **Posto de comércio** (`IsTradingPost`): não é armazém. Os bens ficam na capacidade de local de trabalho (20 000), por isso nenhuma procura de armazém o vê. Fica na margem de um rio grande: água ligada à borda do mapa com pelo menos 1500 células, calculada uma vez por mapa. Os comerciantes levam bens até ao alvo de cada um (comando `SetTradeTarget`) e devolvem aos armazéns o que passa do alvo, incluindo o que se comprou.
- **Mercadores** (`Trade/TradeSystem`, fluxo aleatório próprio):
  - o primeiro chega 60 dias depois de o posto acabar, os seguintes de 270 a 450 dias depois de o anterior partir, e cada um fica 90 dias;
  - há cinco tipos (comida, bens, geral, sementes, gado), com o que vendem e o que aceitam nos dados; só os de comida e o geral aceitam comida;
  - cada visita traz lotes de bens ao acaso (de 150 a 600 de valor cada), as sementes e rebentos que a aldeia não tem (vendedor de sementes) ou animais (vendedor de gado), e a encomenda feita;
  - há 5% de probabilidade de trazerem uma doença.
- **Troca** (comando `Trade`): bens do posto por linhas do mercador. Só passa se o mercador aceitar o que se dá e o valor cobrir o que se leva; os valores são os do original. As sementes ensinam a cultura. Os animais vão para pastos do mesmo tipo com espaço, depois para pastos vazios; sem espaço, a troca é recusada. Comandos `DismissMerchant` e `PlaceOrder` (encomenda para a visita seguinte, +25%, arredondado para baixo por unidade).
- **Gravações v22 e v23**: vendedores; comércio (alvos, mercador, oferta e encomenda de cada posto, e o fluxo aleatório).
- **Bot**: faz um mercado e, quando já tem uma casa de pedra, um posto de comércio num sítio alcançável. Guarda lá couro, lã, lenha e toros para pagar, encomenda as sementes que lhe faltam e compra sementes, rebentos ou gado (para pastos com espaço). Com os preços do original, uma aldeia pobre em Difícil só consegue pagar sementes ao fim de uns anos (no teste, por volta do ano 7).
- **Decisões nossas, para o utilizador confirmar:**
  - o rio grande (1500 células ligadas à borda);
  - a capacidade do posto (20 000, o original tem 60 000);
  - os intervalos entre visitas;
  - o tamanho dos lotes;
  - 5% de doença por visita;
  - os quatro vendedores com que o mercado começa;
  - os 250 de cada bem no mercado;
  - a cerveja e o hospital como antes.

### D27 — Escola, câmara e nómadas (Fase 12)

- **Escola** (`VillagerSystem.School`): professor (profissão nova) e 20 lugares. Os jovens dos 10 aos 15 anos com lugar vão às aulas em vez de trabalhar; sem professor, trabalham como os outros. Quem tem lugar é decidido em cada tick, por ordem de posição, numa lista derivada que não se grava (uma lista diária ficava diferente num jogo carregado a meio do dia, quando um aluno faz 16 anos).
- **Escolaridade** (melhoria escolhida pelo utilizador: não é um interruptor): cada tick de aula conta. Com escolaridade completa (20 000 ticks, cerca de dois terços de um ano), aprende-se pela prática até +50% mais depressa, para sempre e na proporção; cada 1500 ticks de aula dão um ponto em todas as competências (cerca de 13). A prática passou a guardar-se em centésimos para a proporção não se perder.
- **Câmara** (`IsTownHall`, sem trabalhadores): o histórico mensal passa a guardar adultos, estudantes e crianças e o stock de cada bem. A câmara desbloqueia os nómadas.
- **Nómadas** (`Villagers/NomadSystem`, fluxo aleatório próprio):
  - só com câmara: o primeiro grupo 180 dias depois, os seguintes de 300 a 600 dias depois;
  - cada grupo tem 10 a 30% da população (mínimo 2) e espera 30 dias à porta da câmara;
  - depois de cada recusa, o grupo seguinte é metade;
  - aceites (comando `AcceptNomads`), chegam em famílias (casal e até dois filhos), com competência 20, felicidade 90, sem escolaridade nem ferramentas; em 40% dos grupos, um vem doente.
- **Gravações v24 a v26**: escolaridade (e prática em centésimos); histórico por idade e stock; nómadas.
- **Bot**:
  - os edifícios que levam ferro fazem-se um de cada vez, por esta ordem: alfaiate, mercado, taberna, escola, capela, câmara, hospital, posto;
  - quando o ferro acaba, marca minério mais longe;
  - o lenhador para quando há lenha que chegue, e há mais lenhadores nas aldeias grandes;
  - só leva lenha e toros para o posto quando sobram;
  - com câmara, mantém casas vazias à espera e aceita um grupo quando há casa para cada família, comida e lenha.
- **Critério** (no plano): a câmara chega por volta dos anos 4 a 6, por isso a câmara e os nómadas têm teste próprio de 8 anos. A faixa de população dos 5 anos conta só o crescimento da própria aldeia.
- **Os alunos tiram mão de obra**, como no original: uma escola cheia são 20 jovens que não trabalham.
- **Decisões nossas, para o utilizador confirmar:**
  - idades da escola (10 a 15);
  - escolaridade completa em 20 000 ticks, +50% e um ponto por 1500 ticks;
  - quando chegam os nómadas: aos 180 dias, de 300 a 600 dias e 30 de espera;
  - tamanho dos grupos (10 a 30%, metade depois de cada recusa);
  - 40% de grupos com um doente;
  - competência 20 e felicidade 90 à chegada.

### D28 — Janela da câmara, escola e nómadas na interface (tarefa 12.4)

- **Janela da câmara** (`UI/TownHallPanel`, abre-se pelo botão do painel do edifício): quatro separadores.
  - Gráficos: as nove séries do histórico (população, adultos, alunos, crianças, comida, lenha, ferramentas, felicidade, saúde) com períodos de 1, 2, 5, 10, 25, 50 e 100 anos. Os gráficos são os mesmos do painel K (`SeriesCharts`).
  - Inventário: cada bem com o que os edifícios terminados guardam hoje e a tendência do mesmo período (sem eixos, para caber em linha).
  - Famílias e casas: famílias (agregados), casas, casas vazias, sem casa e pessoas por fase.
  - Nómadas: o grupo à porta, quanto tempo fica, e Aceitar e Recusar (comandos).
- **Relatórios**: a tecla K continua a abrir os gráficos sem depender da câmara, para não quebrar o percurso de interface. A câmara tem os mesmos gráficos com período escolhido.
- **Escola**: o painel do edifício mostra alunos de quantos lugares, se há professor e a escolaridade média dos alunos. Sem professor não há alunos.
- **Aldeão**: uma linha "Escolaridade X%", com "na escola" quando tem lugar.
- **Registo e avisos**: a chegada dos nómadas aparece como aviso e no registo; a saída e a entrada só no registo.
- **Modelos**: escola e câmara são feitas em código (`Art/BuildingModels`); os nómadas à espera são figuras à porta da câmara (`NomadsView`, até 12).
- **Percurso de UI**: `CheckTownHall` fotografa a escola, um aluno, a câmara e os seus quatro separadores, e aceita o grupo. Usa `DevScenarios.AddSchoolAndTownHall`, que põe um edifício de cada e um professor já no lugar (sem isto, um aldeão novo ia primeiro para outros postos).

### D29 — Desastres (Fase 13)

- **Opção no jogo novo** (`NewGameParams.Disasters`): fica gravada no jogo e não se muda a meio. As gravações antigas abrem sem desastres. No código vale desligado por omissão, para os testes antigos não mudarem; o ecrã de jogo novo traz-a ligada, como o original.
- **Três fluxos aleatórios próprios** (Disasters, Tornado, Blight): os desastres nunca mudam os números das outras partes do jogo.
- **Fogo** (`Disasters/FireSystem`):
  - começa ao acaso, por dia, nas casas, armazéns, mercado, alfaiate e ferreiro (`fireChance` nos dados);
  - arde até destruir o edifício e tudo o que tem lá dentro; a madeira arde em 1500 ticks e a pedra mais devagar (`flammability`);
  - salta para edifícios até 5 células, com a chance toda ao lado e menos a cada célula de distância e com a água que já levou; salta também para as árvores, que ardem de árvore em árvore até um limite de 300 por fogo;
  - nada custa enquanto nada arde: as listas de edifícios e árvores a arder estão pela ordem em que pegaram fogo.
- **Combate**: de 25 em 25 ticks, os adultos saudáveis (sem doença, frio ou fome) a até 50 células de um fogo com água perto vão combatê-lo, até 50 por fogo. Correm ao dobro da velocidade. A água vem de um poço a até 20 células do fogo ou da margem mais próxima. Cada balde atrasa o fogo 40 ticks e 20 baldes apagam-no. A doença, o frio e a fome tiram-nos do combate.
- **Destruição**: um edifício que arde ou que o tornado leva sai pelo mesmo caminho da demolição, mas sem devolver nada. Quem lá morava fica sem casa e as ações que apontavam para ele caem quando correm (regra 10).
- **Tornado** (`Disasters/TornadoSystem`):
  - cerca de um em cada nove anos;
  - entra por um ponto da borda em direção ao meio do mapa, em linha reta, com a posição em milésimos de célula;
  - destrói árvores, edifícios, aldeões (causa de morte nova) e veados num raio de 3;
  - campos, pomares, pastos e o cemitério ficam (escolha nossa: o original só fala de vegetação, edifícios e pessoas).
- **Pragas e doença do gado** (`Disasters/BlightSystem`, uma vez por dia):
  - um campo ou pomar infestado perde 20 de saúde por dia até a colheita do ano morrer;
  - a praga passa a campos e pomares com a mesma cultura a até 12 células (15% por dia);
  - cada ano seguido com a mesma cultura acrescenta 100% ao risco;
  - um pasto doente perde 6% dos animais por dia durante 15 dias e passa a doença a pastos com o mesmo animal.
- **Gravações v27 a v29**: opção e fogo (incluindo o fogo que cada aldeão combate); tornado; pragas, doença e anos da mesma cultura.
- **Bot**:
  - depois do primeiro fogo, faz um poço a até 16 células de tudo o que pode pegar fogo, um de cada vez, guardando 60 de pedra para as casas;
  - volta a fazer o que ardeu pelas regras de sempre;
  - confirma que o casebre do recolector ainda é o mesmo edifício.
- **Critério**: com os desastres ligados, a aldeia tem de chegar ao ano 5 sem mortes de frio nem de fome, dentro da faixa de população e com a felicidade acima do limite; as mortes por tornado contam à parte, até 6. O que a aldeia construiu até ao ano 5 só se verifica sem desastres: um fogo, um tornado ou uma praga atrasam o plano, e até as árvores e os veados que um tornado leva mudam o rumo da aldeia.
- **Decisões nossas, para o utilizador confirmar** (estão em `config.jsonc` e `buildings.jsonc`):
  - frequência dos fogos por edifício (casas 6 em 100 000 por dia, ferreiro 12) e inflamabilidade;
  - tempos de fogo, propagação, baldes e raios de combate e de água;
  - tornado: frequência, velocidade, raio, e o que deixa de pé;
  - pragas: frequência, dano por dia, propagação e o peso de repetir a cultura;
  - doença do gado: duração e perdas.

### D30 — Desastres na interface (tarefa 13.4)

- **Opção no jogo novo:** "Desastres", ligada por omissão, no ecrã de novo jogo. Vai para a simulação e fica na gravação. Não há comando para ligar ou desligar a meio do jogo. Os jogos antigos abrem desligados e a linha de estado mostra "Desastres desligados".
- **Fogo:** chamas e fumo em cada edifício a arder, mais fortes à medida que a percentagem sobe. Árvores a arder ganham chamas pequenas, no máximo 32 de cada vez (com mais, mostra-se uma amostra). Os emissores são um conjunto fixo, reutilizado.
- **Terreno queimado:** uma mancha escura onde um edifício ardeu ou foi levado pelo tornado. Desaparece ao fim de 90 dias. É só visual: não entra no jogo nem na gravação, por isso um jogo carregado começa sem manchas.
- **Combate:** os aldeões que combatem levam um balde na mão.
- **Tornado:** funil escuro e poeirento de 14 unidades de altura, que roda, com poeira e destroços à volta da base. Só aparece enquanto o tornado está no mapa.
- **Pragas e doenças:** um campo infestado fica com um tom ocre; um pomar infestado perde o fruto e as folhas ficam amarelas; um pasto doente tem os animais mais pálidos, parados e agachados.
- **Avisos:** incêndio, edifício destruído (aviso e registo), fogo apagado (só registo), tornado que entra e que sai (com contagens de edifícios e de mortos), praga e doença do gado. Os textos dos avisos estão nos dois idiomas.
- **Painéis:** "A arder (N%)", "Praga" (com "Mesma cultura há N" quando se repete), "Doença: o pasto perde animais durante uns dias".
- **Custo** (`tools/bench-render.sh 2560x1440`, sem e com um fogo, um tornado e uma praga ao mesmo tempo): 75 a 91 FPS com os desastres, 66 a 90 sem; a alocação é a mesma ordem de grandeza (11 a 37 KB/s). Dentro dos limites da D20.
- **Decisões nossas, para o utilizador confirmar:**
  - 24 edifícios e 32 árvores a arder ao mesmo tempo, no máximo;
  - manchas que duram 90 dias;
  - funil de 14 unidades de altura;
  - chamas com brilho aditivo (pouco realistas de perto, mas legíveis de longe);
  - o balde é um modelo simples, carregado no ombro como o saco.

### D31 — Tamanhos de mapa, lagos e afluentes (tarefa 14.1)

- **Tamanhos:** pequeno 256, médio 384 e grande 512 células. A lista e os nomes nas duas línguas estão em `config.jsonc` (`mapSizes`); cada tamanho tem de ser múltiplo de 32. O grande é o mapa do MVP e é o tamanho por omissão no ecrã de jogo novo (`--size=small|medium|large` na linha de comando). O tamanho já ia nos parâmetros do mapa (`MapGenParams`), por isso a gravação não muda de versão.
- **Gravações antigas:** guardam o terreno, não o regeneram. Mudar o gerador não toca nos jogos gravados. Só a repetição a partir da seed (usada nos testes) gera o mapa novo.
- **Afluentes:** um no mapa pequeno e no médio, dois no grande. Cada um nasce na borda oeste ou leste e serpenteia até ao rio principal. A água tem exatamente a largura do leito (cerca de 3 células) e as margens descem até pouco acima da água. As montanhas afastam-se dele, como do rio principal.
- **Lagos:** cerca de 1 a 2 no mapa pequeno, 2 a 3 no médio e 3 a 4 no grande, com raio de 8 a 20 células e contorno irregular. Ficam longe das bordas, do rio principal, dos afluentes e uns dos outros, por isso nunca se juntam à água grande.
- **Posto de comércio:** os barcos precisam de um canal com um quadrado de água de 5 × 5 (`bigRiverHalfWidth` 2) ligado à borda do mapa sem interrupção. O rio principal passa em todo o comprimento; os afluentes e os lagos, mesmo que um afluente os ligue ao rio, não recebem barcos. É o que o original diz: rios pequenos e lagos isolados não recebem barcos (doc 01, 4.4).
- **Ponto de partida:** numa zona de terra andável com pelo menos 15% do mapa (nunca numa bolsa fechada por rios e montanhas), e com pelo menos 200 árvores e 15 pedras a 32 células, do mesmo lado da água. Se nenhum sítio cumprir, fica o melhor pelo critério antigo. Esta regra nasceu de uma varrição do bot: as seeds que morriam de frio (também nos mapas antigos) começavam sem floresta à volta, e com os afluentes uma delas ficou separada da única floresta perto.
- **Custo:** gerar o mapa grande passou para cerca de 39 ms (orçamento 400 ms).
- **Testes do bot revistos (contrato de equilíbrio):** uma varrição de 60 corridas de 5 anos (3 dificuldades, 10 seeds, desastres ligados e desligados), nos mapas antigos e nos novos, mostrou que os limites anteriores tinham sido afinados em amostras com sorte:
  - mortes por acidente até 3 (eram 2) e por doença até 10 (eram 4) em 5 anos. Os surtos matam 5 a 10 com frequência nos dois tipos de mapa, com ou sem desastres;
  - a faixa de população soma de volta as mortes que já têm limite próprio (doença, acidentes, tornado), para não contarem duas vezes;
  - duas corridas novas, no mapa médio e no grande, verificam sobrevivência e crescimento. O que a aldeia constrói até ao ano 5 continua a verificar-se no mapa pequeno; nos mapas grandes, em Difícil, a escola às vezes só chega depois do ano 5;
  - três testes de gravação e de sementes passam de 3 ou 3,5 para 4 anos de preparação, porque nos mapas novos dessas seeds a aldeia chega lá um pouco mais tarde.
- **Limitação conhecida:** o bot de referência ainda falha em algumas seeds fora das que os testes usam (por exemplo, a seed 1 congela entre os anos 5 e 8, também nos mapas antigos; tratado em D35). Os tornados que passam pelo centro da aldeia chegam a matar 9 a 13 pessoas.
- **Decisões nossas, para o utilizador confirmar:** os três tamanhos, o grande por omissão, o número de lagos e afluentes, e a exigência de floresta e pedra perto do ponto de partida.

### D32 — Segunda passagem de arte e som (tarefa 14.2)

- **Tornado** (`shaders/funnel.gdshader`, `TornadoView`): funil de pó escuro, cinzento-acastanhado, estreito no chão e largo na nuvem, que gira em hélice. À base, uma saia de pó fina e transparente, de poucas células (`skirt`, 1,6 vezes o raio do tornado); no topo, uma nuvem de quatro blocos escuros. A opacidade desce do centro para as bordas, que é o que lhe dá volume de perto. Uma primeira versão tinha a saia com 2,4 vezes o raio e opaca, e nas fotografias de arte com a saia visível via-se um disco pálido à base; com a saia escondida esse disco desaparece. O disco grande que continua na captura de tour não é do tornado (ver abaixo).
- **Fogo** (`Art/Fire.cs`, `FireView`): as chamas são línguas de fogo, desenhadas por transparência e já não por brilho aditivo, que faz o branco da neve estourar. A folha de chamas (quatro quadros) é gerada em código: amarelo-branco na base, laranja no meio, vermelho-escuro na ponta, e a tremer entre quadros. Ângulo limitado a ±12°. O fumo é mais denso, mais escuro e mais alto (36 partículas por fogo, 5 segundos). Os limites de emissores ficam (24 edifícios, 32 árvores). Isto substitui a decisão de D30 sobre as chamas com brilho aditivo.
- **Pastos doentes** (`PastureView`, `shaders/sick_ground.gdshader`): os animais doentes ficam mais cinzentos e esverdeados (o tom multiplica a cor da roupa, que é a cor própria do animal), e o pasto doente ganha um manto de relva amarelada e pisada. O manto é uma malha por pasto doente (até 16, em nós reaproveitados), com vértices a meia célula, cada um pousado no terreno por baixo: segue o declive e cobre exatamente o retângulo do pasto, dentro da cerca. Reconstrói-se só quando o pasto doente muda ou muda de sítio (raro, fora do ciclo por fotograma). Usa só o `IsSick` que já existia: sem estado novo, sem alterar a simulação.
- **Lagos e afluentes:** verificados nos três tamanhos (`--lakes`). As margens de areia descem até à água sem costuras, e a junção de um afluente com o rio não mostra z-fighting nem degrau. Não foi preciso alterar o terreno. Limitação observada e não corrigida: onde o rio sai do mapa, a superfície da água acaba numa cunha visível contra o céu.
- **Disco pálido do tornado** (tarefa 14.2, ponto 5): identificado. É um bloco de montanha de cerca de 36 × 40 células logo a norte de onde o tornado do percurso começa (mapa 777). O terreno de montanha é desenhado como uma mancha cinzenta lisa, sem relevo que se leia de cima, e na captura parece um disco de nevoeiro. Já existia antes da 14.2 e com todas as vistas de desastres escondidas, o que bate com isto. Não é um defeito do tornado; é arte de montanha fraca, a rever numa passagem própria.
- **Som** (`Audio/SoundLibrary.cs`, `WorldSounds.cs`, `GameUi.cs`, `GameSession.cs`): três sons novos, sintetizados em código, no fim do enum `Sound` (`Crackle`, `Roar`, `Alarm`). Os sons em ciclo passam a ser listados explicitamente, e o caso por omissão (que tocava grilos) deixou de existir.
  - Crepitar em ciclo, junto dos fogos: o volume sobe com a proximidade do fogo mais próximo (árvores amostradas, não listadas) e com o número de fogos ativos.
  - Rugido em ciclo do tornado: enquanto estiver no mapa; alto perto, baixo ao longe.
  - Sino de alarme: uma vez quando começa um fogo, no lugar do aviso normal, no máximo de 6 em 6 segundos (os fogos espalham-se e disparam vários eventos).
- **Ferramentas:** o `--size` do bench, que era a janela (`WIDTHxHEIGHT`), passou a `--window`, para que `--size=small|medium|large` escolha o mapa também no bench. Novo `--lakes` no bench: fotografa o mapa inteiro e um lago (o maior que não toca na borda).
- **Custo** (`tools/bench-render.sh 2560x1440 --disasters=on`): 92, 75, 90, 79, 66 e 64 FPS, antes 91, 75, 89, 80, 66 e 65. Alocação com desastres: de 12 para cerca de 15 KB/s. Dentro dos limites de D20.
- **Testes:** `tools/test.sh` passa (334 testes, 0 avisos, orçamentos dentro do limite). Os percursos de interface em pt e EN terminam com `TOUR ok`. Os sons não foram ouvidos nesta passagem: foram sintetizados e revistos pelo código, mas falta ouvi-los no Mac.
- **Decisões nossas, para o utilizador confirmar:** o tom e a altura do funil e da nuvem; quatro quadros de chama e ângulo ±12°; 36 partículas de fumo por fogo, com 5 segundos; a cor dos animais doentes e o manto de até 16 pastos; os volumes dos três sons e os 6 segundos entre alarmes; o rugido do tornado audível em todo o mapa, mas baixo.

### D33 — Conquistas (tarefa 14.3)

- **Sim** (`src/Sim/Achievements/AchievementSystem.cs`; os dados estão em `config.jsonc`, em `achievements`, nos dois idiomas): 26 conquistas, verificadas uma vez por mês, depois da amostra das estatísticas. As que duram anos contam meses seguidos; as restantes contam o que há no momento.
- **Estado guardado** (gravação v30): o tick de cada vitória (-1 enquanto não ganha), os meses seguidos das que duram anos, os edifícios alguma vez terminados (para "sem nunca construir"), os nómadas acolhidos e o valor trocado com os mercadores, no total.
- **Evento** `AchievementWon` (26), com o índice da conquista. Chega ao jogo como aviso e como linha do registo, nos dois idiomas, e fica no perfil.
- **Deixadas de fora**, porque o jogo não tem o que pedem: contagens de ferramentas de aço por pessoa, pontes longas e totais produzidos em 100 anos.
- **Nossos limiares:** 95% para a saúde e a felicidade "cheias", com 100 ou mais habitantes durante 10 anos; os restantes números estão em `config.jsonc` e são nossos.
- **Perfil do jogador** (`GameSettings`, secção `achievements` do ficheiro de definições): guarda os identificadores das conquistas ganhas em qualquer jogo. Nunca vai para a gravação. As execuções automáticas usam o seu próprio ficheiro (`--settings`), e o percurso de interface escreve em `out/tour-settings.cfg`; nenhuma toca no perfil real.
- **Janela "Conquistas"** (botão no topo, ao lado de Profissões, e tecla **C**):
  - as 26 conquistas, cada uma com nome, o que pede e o estado;
  - ganha nesta aldeia: nome a dourado e o ano e o mês da vitória;
  - ganha noutro jogo e ainda não nesta: nome e estado a verde, com "Ganha noutro jogo";
  - por ganhar: "Por ganhar", e para as que duram anos o progresso em meses seguidos;
  - resumo: "Neste jogo: N de 26 · em todos os jogos: M".
  - Redesenha-se só quando uma vitória ou o progresso mudam.
- **Percurso de interface** (pt e EN): abre a janela com C (`conquistas`), fixa uma vitória de outro jogo, força a vitória "Bombeiro" com vinte poços e a verificação mensal (`DevScenarios.WinFirefighter`), mostra o aviso (`conquista-aviso`) e a janela com a vitória (`conquistas-ganha`).
- **Decisões nossas, para o utilizador confirmar:** os números dos limiares, a tecla C, e que as conquistas de uma aldeia são mostradas com a data mas não se apagam ao carregar outro jogo.

### D34 — Comida perecível (tarefa 14.4)

- **Escolha do utilizador:** das ideias em reserva da Fase 14, só a comida perecível. Ficam para depois o ciclo de dia e noite com rotinas, os laços familiares, as prioridades de construção e os alertas preditivos.
- **Opção no jogo novo:** "Comida perecível", ligada por omissão no ecrã de jogo novo e desligada nas medições (`--perishable=on|off`). Fica nos parâmetros do jogo (gravação v31) e não se muda a meio. Os jogos antigos abrem com ela desligada. O original não tem comida que se estrague; tudo isto é nosso.
- **Regra** (`Buildings/SpoilageSystem.cs`): no início de cada mês, cada edifício acabado perde parte de cada comida que guarda: `quantidade × ritmo × percentagem do edifício × frio`, em unidades inteiras (montes pequenos podem não perder nada).
  - Ritmo por alimento (`spoilPerMille` em `resources.jsonc`, por mês): carne, peixe e bagas 4%; ovos, fruta e cogumelos 3%; legumes 2%; batata, raízes e feijão 1,5%; cereais e frutos secos 0,8%.
  - Edifício (`spoilagePercent` em `buildings.jsonc`): o celeiro 50%, os outros 100%.
  - Frio (`spoilage.coldPercent` em `config.jsonc`): 50% depois de um mês com média abaixo de 0 °C, pela tabela do clima.
  - Um carregador a caminho leva o que lá estiver quando chegar.
- **Estado:** só o que se perdeu no último mês (para a interface), gravado e no hash. Evento `FoodSpoiled` (27) com a quantidade.
- **Interface:** opção no jogo novo, "comida perecível" na linha de estado, uma linha por mês no registo ("Estragaram-se N de comida este mês") e, nos armazéns e casas com comida, o ritmo desse edifício e a perda do último mês.
- **Efeito medido** (bot, 5 anos, mapa pequeno): perdem-se 3 500 a 7 000 unidades e o stock final de comida fica cerca de um terço abaixo, sem mortes de fome. O plano de construção do bot não mudou.
- **Decisões nossas, para o utilizador confirmar:** os ritmos por alimento, o celeiro a metade, o frio a metade, a opção ligada por omissão.

### D35 — Bot robusto e pais que não abandonam os filhos (tarefa 15.1)

- **Ferramenta** (`src/Sim.Tests/BotSweepTests.cs`, só corre com variáveis de ambiente):
  - `B2_BOT_SWEEP=anos,seeds`: uma linha por aldeia, com as mortes por causa e o ano em que aconteceram; `B2_BOT_SWEEP_DIFF` escolhe as dificuldades e `B2_BOT_SWEEP_DISASTERS=1` liga os desastres.
  - `B2_BOT_TRACE=dificuldade,seed`: uma linha por mês em `$TMPDIR/b2-trace.txt` (comida, lenha, troncos, obras, ofícios, o que fazem os trabalhadores livres).
  - `B2_BOT_COLD=1`: o estado de cada pessoa que morre de frio, no tick anterior.
  - `B2_BOT_CONTRACT=1-40`: os critérios de `TheVillageGrowsForFiveYears` em todas as seeds, com a contagem de falhas por critério.
- **Ponto de partida medido** (120 aldeias, 8 anos, sem desastres): 13 colapsos (10 ou mais mortes de frio e fome numa aldeia), 739 mortes de frio e fome no total. O contrato de 5 anos falha em cerca de metade das 120 aldeias, também com o bot antigo. Os testes passam porque as suas seeds foram escolhidas entre as que passam.
- **Causas encontradas e correções:**
  - **Defeito do jogo: pais que saíam de casa para casar.** Um pai ou mãe sem cônjuge podia ser escolhido para um casal novo e mudar-se, deixando filhos pequenos sozinhos. Como as crianças com menos de 6 anos não vão buscar lenha, gelavam ao lado do lume apagado com o armazém cheio. Agora quem deixaria uma criança pequena em casa sem ninguém com idade para trabalhar não sai para casar (`WouldLeaveChildAlone`, em `VillagerSystem.Population.cs`). Não há estado novo; a gravação não muda de versão.
  - **Bot: ninguém para cortar árvores.** O bot punha todos os adultos em ofícios, as árvores marcadas acumulavam-se e os troncos ficavam a zero a partir do ano 2 ou 3. A construção levava os poucos troncos antes do cortador de lenha, e a lenha descia até acabar. Correções:
    - **Florestador:** uma cabana na floresta mais densa perto da aldeia (2 trabalhadores), quando a aldeia tem 12 ou mais pessoas e a árvore mais próxima fora dos círculos dos florestadores está a mais de 30 células. Outra por cada 40 pessoas, até 3.
    - **Árvores dos florestadores:** o bot deixou de marcar para corte árvores dentro do círculo de um florestador. Marcadas, ficavam reservadas aos trabalhadores livres (que não havia) e os florestadores só plantavam.
    - **Lenha curta** (menos de 6 por pessoa, mínimo 150): sem obras novas de comida variada, pedreira, mina, posto nem doca, para os troncos irem para a lenha.
    - **Lenha crítica** (menos de 3 por pessoa): também param o alfaiate, a taberna, a capela, o posto, a escola, o mercado, a pedreira e a mina, e as suas pessoas voltam a trabalho livre. As obras únicas (escola, câmara, mercado, etc.) só esperam neste nível; com a trava no nível anterior, a câmara aparecia em 77 aldeias em vez de 97.
    - Cada nível só se desliga com mais um quinto de lenha, para não oscilar.
  - **Experimentado e posto de parte:**
    - Travar casas novas com pouca comida por pessoa e fazer campos extra: sem efeito medido.
    - Tornar as árvores mais rápidas a crescer (`treeGrowthChance` 0,30 → 0,68). Hoje uma árvore plantada fica adulta em cerca de 4,5 anos; no original leva cerca de 2 (doc 01, 6.4). Com 0,68 fica adulta em 2 anos, mas a varrição piorou: 8 colapsos contra 5. Ficou o valor de antes nesta tarefa; depois o utilizador escolheu 3 anos (D37).
- **Resultado** (120 aldeias, seeds 1 a 40):
  - **8 anos:** 6 colapsos em vez de 13; 254 mortes de frio e fome em vez de 739; câmara em 95 aldeias (antes 97); nómadas acolhidos em 44 (antes 44). Os colapsos que restam são todos nos anos 6 e 7.
  - **Contrato de 5 anos:** mortes de frio e fome em 1 aldeia (antes 3, e antes da correção dos casamentos 8). Os critérios de construção variam 3 ou 4 em 120 (mercado 24 contra 20, capela ou taberna 23 contra 19, escola 22 contra 23), o que está dentro do ruído de uma corrida caótica.
- **Testes revistos:**
  - O critério "casacos vestidos onde há alfaiate" passa a ver se houve casacos vestidos em algum momento dos 5 anos, e não só no último dia. Os casacos gastam-se, e o critério antigo falhava em cerca de 40% das seeds com qualquer bot. O novo não falha em nenhuma das 120.
  - O teste de determinismo da Fase 12 (escola e nómadas) passa da seed 4 para a 6 em Médio: com o plano novo, a seed 4 só acolhe nómadas depois do ano 5.
- **Limitações conhecidas:**
  - Com desastres, as mortes de frio são quase todas de pessoas sem casa depois de um fogo ou tornado; o bot não reconstrói casas para elas.
  - Restam mortes isoladas de adultos que gelam a trazer lenha de um armazém longe de casa.
- **Decisões nossas, para o utilizador confirmar:** os limiares do bot (6 e 3 de lenha por pessoa, florestador a partir de 12 pessoas e de 30 células), a regra de quem não sai para casar.

### D36 — Doenças menos contagiosas e comer ao lume (tarefa 15.2)

- **Medição** (`BotSweepTests`, 120 aldeias, 8 anos; a linha de cada aldeia passou a ter os infetados, o máximo de doentes ao mesmo tempo e o ano do hospital): cada surto infetava em média 33 pessoas, e no pior momento havia 39 doentes de uma vez, quase a aldeia inteira. Morriam cerca de 5% dos infetados: 539 mortes por doença nas 120 aldeias.
- **Causa:** cada doente, durante os 20 dias de doença, tenta a cada 5 a 9 dias contagiar todos os vizinhos num raio de 8 células, com 15% (saudável) a 60% (fraco) de cada vez. Numa aldeia compacta isso dá várias infeções novas por doente, e o surto só para quando já não há quem apanhar.
- **Afinação** (`config.jsonc`, `disease`): contágio de 3% (saudável) a 30% (fraco). Valores medidos:

  | Contágio | Infetados por surto | Mortes por doença (120 aldeias, 8 anos) |
  |---|---|---|
  | 15% a 60% (antes) | 33 | 539 |
  | 5% a 40% | 21 | 317 |
  | 3% a 30% (escolhido) | 10 | 154 |
  | 2% a 20% | 4 | 50 |

  Com 3% a 30% um surto atinge cerca de 10 pessoas, mata pouco mais de uma por aldeia em 8 anos e, numa aldeia com pouca saúde, ainda alastra. Com 2% a 20% os surtos quase deixavam de contar. O resto das regras (frequência dos surtos, hospital, ervas, imunidade) não mudou.
- **Defeito do jogo: morrer de fome ao lume.** Aquecer-se nunca era interrompido para comer, e demora cerca de 128 ticks. Quem chegava a casa a gelar e quase sem comer morria de fome junto do lume, com comida em casa. Agora quem se aquece com o estômago vazio (abaixo de `starvingAt`) come uma refeição da comida da casa sem largar o lume (`WarmUp`, em `VillagerSystem.Needs.cs`). Não há estado novo.
- **Resultado** (120 aldeias):
  - **Contrato de 5 anos:** de 64 para 54 aldeias com algum critério em falta. Escola em falta 22 → 13, mercado 24 → 15, capela ou taberna 23 → 12, fora da faixa de população 10 → 1, mortes por doença acima de 10 em 3 → 0. Mortes de frio ou fome: 5 aldeias (antes 1 a 2), todas com uma pessoa isolada, exceto uma.
  - **8 anos:** mortes por doença 541 → 155; colapsos 6 → 7; mortes de frio e fome 254 → 296, porque as aldeias ficam maiores; câmara em 97 aldeias, nómadas em 52 (antes 45).
- **Seeds dos testes escolhidas de novo:** as mudanças mexem em todas as corridas, e algumas seeds fixas deixaram de produzir o cenário que o teste precisa, embora as taxas gerais tenham melhorado:
  - câmara e nómadas em Difícil, 8 anos: seed 2 → 9 (os nómadas chegam a 12 de 40 aldeias em Difícil);
  - compra de sementes no posto, Difícil: 2 → 7;
  - determinismo da Fase 11 (mercado e posto em 4 anos, Fácil): 8 → 12;
  - determinismo da Fase 12 (escola e nómadas em 5 anos, Médio): 4 → 6 (15.1) → 4;
  - corrida de 5 anos no mapa médio: seed 2 → 3.
- **Limitações conhecidas** (mortes isoladas que restam):
  - quem leva lenha de um armazém longe de casa pode gelar pelo caminho;
  - quem fica com fome e frio no limite ao mesmo tempo pode morrer de fome a caminho de casa.
- **Decisões nossas, para o utilizador confirmar:** o contágio de 3% a 30%.

### D37 — Árvores adultas em 3 anos (tarefa 15.3)

- **Escolha do utilizador:** aproximar do original, com 3 anos. Disse também que a aldeia deve poder colapsar quando não se tomam decisões acertadas: o bot e o equilíbrio não precisam de eliminar todos os colapsos.
- **Valor** (`config.jsonc`, `ecology.treeGrowthChance`): 0,30 → 0,47. Medido com 400 rebentos (`B2_TREE_GROWTH=1`): os primeiros ficam adultos aos 2,5 anos, mais de metade aos 2,75 e todos aos 3,5. Antes eram 3,75 a 5,5 anos.
- Só o crescimento das árvores novas mudou; o envelhecimento das adultas, a queda e as sementes ficam iguais. Não há estado novo, por isso os jogos já gravados passam também a ter árvores a crescer a este ritmo.
- **Efeito medido** (120 aldeias): no contrato de 5 anos, aldeias com algum critério em falta 54 → 48, com mortes de frio ou fome 5 → 1; em 8 anos, colapsos 7 → 5, mortes de frio e fome 296 → 226, mortes por doença 155 → 174, câmara em 98 (era 97) e nómadas em 46 (eram 52).
- **Seeds dos testes escolhidas de novo:** corrida de 5 anos em Difícil 10 → 7; posto de comércio em Difícil 7 → 9; determinismo da Fase 11 em Fácil 12 → 2.

### D38 — Os três níveis de dificuldade (tarefa 16.1)

- **Pedido do utilizador:** Fácil, relativamente fácil de manter sem colapsar; Médio, mais difícil e a exigir boas decisões e gestão; Difícil, ainda mais difícil. E, antes: é um jogo, a aldeia deve poder colapsar se não se tomarem decisões acertadas.
- **Ponto de partida medido** (80 aldeias por nível, 8 anos, bot perito): quase nenhuma colapsava, nem em Difícil (menos de 5%). A dificuldade só mudava as condições iniciais (Difícil usa os valores do original; Fácil e Médio são nossos), e depois do início o jogo era igual nos três níveis.
- **Dois jogadores de referência** (`BotSkill`, em `ReferenceBot`): o **perito** é o plano completo (variedade de comida, comércio, florestador, lenha prevista, poços, câmara e nómadas), com mais uma perícia nova, prever a falta de comida (abaixo de 100 de comida por pessoa não faz casas novas, abaixo de 200 faz mais 2 campos). O **médio** é o jogador que trata do básico mas não gere a comida, a saúde nem a lenha: casas para as famílias novas, campos e recolectores à medida que a aldeia cresce, lenhadores, celeiros, e nada mais (sem variedade de comida, tecido, saúde, comércio, poços nem florestador). Cada nível tem de ser mais difícil para os dois, e o perito tem de se dar melhor do que o médio.
- **Regras por nível** (`difficulties.jsonc`; nossas, o original não tem nenhuma): quanto se come (`appetitePercent`, o consumo de comida de cada pessoa, em percentagem) e a frequência dos surtos (`outbreakPercent`). Os valores foram afinados com a varrição (`B2_BOT_SKILL`, `B2_BOT_FIRST`, `B2_BOT_SIZE`, `B2_BOT_SWEEP_DISASTERS`, `B2_BOT_PERISHABLE`):

  | Nível | Consumo | Surtos |
  |---|---|---|
  | Fácil | 100% | 100% |
  | Médio | 120% | 150% |
  | Difícil | 140% | 220% |

  Fácil tem as regras de base, e é por isso que os cenários dos testes unitários usam "easy" (as regras de dificuldade não são estado guardado: lêem-se dos dados pelo identificador do nível, por isso uma gravação carregada tem de ver as mesmas regras do jogo que a criou).
- **O que não resultou:** mexer só nos surtos (o jogador médio até colapsa menos, porque os surtos não são a causa dos colapsos: todos acabam em fome entre os anos 5 e 7); um consumo de 175% em Difícil (o perito e o médio colapsam ambos, 65% e 60%, e a habilidade deixa de contar); uma diferença de temperatura por nível (repete o clima e mexe nas estações, na neve e nas árvores).
- **Escolha do utilizador:** a primeira afinação usou 140% e 160% de consumo, com a diferença bem marcada (Médio: o jogador médio colapsava em metade das aldeias). O utilizador pediu **120% e 140%**, que dão níveis mais suaves, e depois os surtos em **150% e 200%**, com Difícil subido a pedido para 150% e 220% e depois, a pedido, o consumo de Difícil baixado outra vez para **140%** (surtos 220%) (com 140% e 200% o jogador médio colapsava em 22% das aldeias em Difícil e 14% em Médio; agora 38% e 14%) (a afinação inicial tinha 180% e 220%; houve uma passagem por 125% e 150%). Os surtos pesam pouco: entre 125% e 220% os resultados mal mudam.
- **Resultado** (clima Temperado, mapa pequeno, comida perecível ligada, desastres desligados, 8 anos; colapso = população final abaixo de metade do pico):

  | Nível | Perito: colapsos / população | Médio: colapsos / população |
  |---|---|---|
  | Fácil | 0% / 105 | 6% / 74 |
  | Médio | 5% / 77 | 14% / 59 |
  | Difícil | 32% / 43 | 38% / 35 |

  Valores com 80 seeds (1 a 80). A ordem entre níveis e entre jogadores mantém-se nas duas. Com 140% e 160% (a primeira afinação) as diferenças eram maiores: médio com 50% de colapsos em Médio e perito com 37% em Difícil. A medição com mapa grande e com desastres foi feita nessa primeira afinação; com desastres ligados todos os níveis pioraram 10 a 25 pontos (o primeiro ano, com 18 pessoas, é muito frágil a um tornado, e o bot não reconstrói casas), sem inverter a ordem.
- **Contraste entre Médio e Difícil:** com Difícil em 140% e 200% as diferenças eram curtas (jogador médio: 14% e 22% de colapsos em 80 seeds, 59 e 44 pessoas), o utilizador pediu que Difícil subisse ligeiramente e ficou 150% e 220%: perito 5% e 32%, médio 14% e 38%. O consumo pesa muito: de 140% para 150% a taxa de colapso do perito quase duplica.
- **Comércio em Difícil:** com Difícil assim, só 2 de 80 aldeias do bot constroem o posto e comerciam em 8 anos; o teste do posto passou para Médio.
- **Teste** (`DifficultyBalanceTests`): 30 seeds por nível e por jogador, 8 anos, em paralelo (cerca de 40 segundos, o teste mais pesado do conjunto). Verifica a ordem entre níveis, a ordem entre jogadores e bandas de colapso e de população com margem. Substitui, na prática, a exigência de zero mortes de fome em seeds fixas para dizer que o nível está certo; os testes fixos de 5 anos continuam e usam seeds em que o perito sobrevive.
- **Testes revistos:** seeds escolhidas de novo na corrida de 5 anos em Médio com comida perecível (4 → 5), na câmara em Médio (4 → 15), no posto de comércio em Difícil (9 → 13) e na procura de sementes em Difícil (2 → 3). O teste "aldeia deixada sozinha" passa a aceitar a fome como causa (em Difícil comem mais e a fome chega antes do frio).
- **Jogos já gravados:** não há estado novo, mas as regras vêm do nível guardado, por isso um jogo Médio ou Difícil já gravado passa a comer mais e a ter mais surtos quando é carregado.
- **Decisões nossas, para o utilizador confirmar:** as bandas do teste, o que é o "jogador médio" e a escolha de medir sem desastres. O ecrã de jogo novo descreve os níveis e as regras que mudam (D39).

### D39 — Descrição dos níveis no ecrã de jogo novo (tarefa 16.2)

- Ao lado do formulário (um segundo painel, para o formulário não crescer além do ecrã) aparece a descrição do nível escolhido, atualizada ao mudar a escolha. Tem uma frase escrita à mão por nível (`description` e `descriptionEn` em `difficulties.jsonc`) e, a seguir, linhas geradas a partir dos dados: famílias e crianças, comida, lenha e casacos, o que já está construído, sementes, árvores de fruto e tipos de animais, e as regras do nível (consumo e surtos). Assim os números nunca ficam desatualizados em relação aos dados.
- Os textos fixos estão em `locale/*.jsonc` (`newGame.difficulty*`), e as frases por nível nos dados, como as das conquistas. O teste das línguas verifica que cada nível tem nome e descrição nas duas.

### D40 — Anos de graça e reparação dos desastres (tarefas 17.1 e 17.2)

- **Pedido do utilizador:** sem desastres naturais intensos nos primeiros anos, e depois de um desastre os danos devem ser reparados.
- **Anos de graça** (`disasters.graceYears`, 3, em `config.jsonc`): antes do fim do 3.º ano nenhum fogo, tornado nem praga (campos e doença do gado) começa sozinho. Medido antes: um tornado no primeiro ano, com 18 pessoas, matava a aldeia em qualquer nível. As provocações à mão (testes, percurso de UI) continuam a funcionar. Não é estado novo.
- **Reparação** (`Disasters/RuinsSystem.cs`; `disasters.ruins`): cada edifício acabado que um fogo ou um tornado destrói deixa uma ruína (sítio, tamanho, rotação). Uma vez por dia, a aldeia põe um estaleiro novo na mesma ruína se a ruína está livre e há em armazém todos os materiais do edifício, até 2 por dia e com no máximo 6 estaleiros abertos; as casas vão primeiro. Os materiais só se gastam quando os construtores os levam, como num estaleiro posto pelo jogador, que também o pode demolir. Uma ruína que fica 120 dias bloqueada ou sem materiais é esquecida; guardam-se no máximo 48.
- **Estado:** a lista de ruínas, gravada (versão 32) e no hash. Evento `RuinRebuilt` (28) e uma linha no registo ("Reconstrução começada: X"). Gravação de referência v32.
- **Não repara** (o jogo já recupera ou não há o que reparar): as árvores que o tornado ou o fogo levam (voltam a crescer), os campos com praga e os pastos doentes (recuperam com o tempo).
- **Efeito medido** (bot, 40 seeds, 8 anos, desastres e comida perecível ligados; antes → depois): colapsos do perito 10% → 2% em Fácil, 27% → 10% em Médio, 55% → 50% em Difícil; do jogador médio 22% → 30% em Fácil, 70% → 45% em Médio, 70% → 72% em Difícil. Os desastres continuam a pesar nas aldeias que não têm poços nem variedade, e Difícil com desastres continua muito duro (o perito colapsa em metade).
- **Testes:** `RuinsTests` (seis). O teste de determinismo da Fase 13 passa a jogar 5 anos (os primeiros 3 não têm fogos).
- **Decisões nossas, para o utilizador confirmar:** 3 anos de graça, que a pragas e a doença do gado também esperem, e que a reconstrução seja automática (sem pedir ao jogador).

### D41 — Ajuda e interface mais modernas (tarefas 17.3 e 17.4)

- **Pedido do utilizador:** rever menus e tipos de letra, que pareciam pouco modernos; algo alinhado com o estilo do jogo mas com ar mais atual; melhor tipo de letra e tamanhos revistos.
- **Tipos de letra** (`UI/GameTheme.cs`; não se descarrega nem se instala nada: o jogo é só para Mac e usa fontes do próprio macOS):
  - **Texto:** San Francisco, a fonte do sistema (`/System/Library/Fonts/SFNS.ttf`), lida como ficheiro e usada como fonte variável: peso 450 e tamanho óptico 22 (o desenho para texto, que dá o espaçamento certo; o do título, por omissão, aperta as letras). Se o ficheiro não existir, usa Avenir Next ou Helvetica Neue.
  - **Títulos:** Iowan Old Style, uma serifada quente, no tom dourado do jogo (títulos dos painéis e o nome do jogo, este com as letras um pouco afastadas). Fallback: New York ou Georgia.
  - O pedido de peso da `SystemFont` do Godot não faz efeito no macOS (a fonte escolhida é sempre a mesma), por isso o texto não usa `SystemFont` mas o ficheiro variável.
- **Tamanhos:** texto 16 → 17, legendas 13 → 14, títulos 24 → 28, nome do jogo 54 → 68. Os tamanhos que estavam escritos no ecrã de jogo (12, 14, 15, 17) passam a usar as constantes do tema. A janela base é 1600 × 900, com ampliação automática.
- **Estilo:** painéis com cantos de 9 px, borda mais discreta e sombra suave; botões planos, com o dourado ao passar o rato e um anel visível quando têm o foco do teclado (antes não havia nenhum); separadores, abas (sem caixas, a escolhida marcada por uma linha dourada), barras de deslocamento e cursores com o mesmo estilo; o menu das opções, a partir do menu principal, tem o mesmo fundo do menu.
- **Disposição:** com letra maior, a barra de edifícios ficava por baixo do painel do edifício escolhido; agora o painel do lado direito fica acima da barra, e os botões da barra têm um ponto menos de letra. A ajuda tem os controlos em duas colunas, para não ficar maior do que o ecrã.
- **Ajuda (F1):** passo novo "guardar comida para o inverno" (feito quando há 150 de comida por pessoa), o passo do florestador com o nome do edifício, e as dicas em linhas: o inverno, os trabalhadores livres, onde ver o estado (J, L e C), a variedade de comida e a comida perecível, e os desastres (três anos de descanso, reconstrução e poços).
- **Testes:** `tools/ui-tour.sh` nas duas línguas, com as capturas antes e depois revistas (menu principal, jogo novo, opções, painéis, ajuda, conquistas); o teste "nenhum texto no código" só deixa passar os nomes das fontes (marcados com comentário).
- **Decisões nossas, para o utilizador confirmar:** as fontes (San Francisco e Iowan Old Style), o peso, os tamanhos, os cantos e as sombras. Dependem de o Mac ter as fontes do sistema, o que é sempre verdade no macOS atual.

### D42 — Uma necessidade só interrompe o plano se a decisão seguinte puder agir (tarefa 18.1)

- **Problema (doc 09, F-001):** aldeões com frio ou fome largavam o plano, a decisão seguinte não conseguia fazer nada por essa necessidade e criava o mesmo plano. Isto repetia-se a cada tick: ficavam parados até morrer ou até a situação mudar.
- **Causa:** a regra que interrompe (`MustDropPlanForNeeds`) e a que decide (`Decide`) faziam perguntas diferentes. Exemplos: a gelar sem lenha em lado nenhum; com frio e fome a caminho da lenha; uma criança pequena a gelar, que nunca vai buscar lenha; comida que existe mas não se alcança.
- **Decisão:** a interrupção segue a ordem da decisão e usa **as mesmas verificações que os planos** (`FindMeal`, `FindRestock`, `CanPlanWarmUp`). Se nada se pode fazer, o aldeão continua o que está a fazer. Não há estado novo nem muda o formato da gravação.
- **Custo:** a procura só corre para quem tem fome ou está a gelar e ainda não trata disso; a pergunta "há lenha nalgum armazém?" é feita uma vez por tick. Em corridas alternadas do `Sim.Bench` (6 de cada), o tick com 300 aldeões fica em 87–92 µs antes e 90–95 µs depois, dentro da variação da máquina.
- **Regra para o futuro:** uma interrupção nova tem de ter a mesma condição que o plano que a vai substituir, e um cenário em `NeedsReplanTests`.
- **Efeito medido:** em 162 aldeias de 12 anos, verificadas tick a tick (`tools/campaign.sh stuck`), não há um único ciclo de replaneamento nem um aldeão parado um dia inteiro a meio de uma caminhada; no código anterior, 54 aldeias tinham centenas de cada. As taxas de colapso não mudam (720 aldeias: 72,8% antes, 73,1% depois): onde falta comida ou lenha morre-se na mesma.

### D43 — Bugs pequenos da campanha (tarefa 18.2)

- **Gravações danificadas (F-004, F-009):** tudo o que a leitura de bytes errados pode lançar passa a `InvalidDataException`, na lista e no carregamento. Um cabeçalho estragado deixa de impedir o menu de abrir.
- **Nomes de gravação (F-010):** a gravação rápida de uma aldeia leva um número (`Vila-2`) quando o ficheiro com o seu nome é a gravação automática ou é de outra aldeia (maiúsculas ou caracteres trocados). **Fica por decidir:** duas partidas de aldeias com o nome exatamente igual continuam a partilhar o ficheiro; distingui-las pede um identificador de partida na gravação (formato v33).
- **Aluno (F-007):** o painel do aldeão diz “Aluno” ou “Aluna”.
- **Fora do mapa (F-017):** a verificação deixa de transbordar com coordenadas enormes.
- **Troca desencontrada (F-018):** o comando recusa-se a nascer; recusá-lo ao aplicar não bastava, porque já estaria no registo.
- **Carga perdida (F-026):** quem vai buscar lenha com as mãos cheias guarda primeiro o que traz, no armazém onde levanta a lenha ou no mais próximo com lugar. A correção está no ato de levantar, não no plano, para não criar outra pergunta que o plano e a interrupção tenham de partilhar (D42).
- **Marcas órfãs (F-019):** uma árvore marcada que morre de velha leva a marca. O abate do florestador, também apontado no finding, não precisava de nada: o florestador não corta árvores marcadas.

### D44 — Explicar o solo e avisar quando um campo está gasto (tarefa 18.3)

- **Problema (doc 09, F-002):** cada colheita gasta o solo, o rendimento cai com ele e nada no jogo o dizia. Sem pousio, ferreiro e campos suficientes, quase todas as aldeias colapsam até ao ano 12.
- **Aviso anual**, no primeiro dia do inverno (`farming.soilWarningMonth`): quantos campos estão abaixo de `tiredFertility` (35%) e quantos, em pousio, já voltaram a `restedFertility` (50%). Os dois num só acontecimento. A data é depois da colheita e a tempo de decidir o que descansa na primavera. A segunda contagem existe porque o pousio não acaba sozinho: quem seguisse o aviso e se esquecesse ficava sem o campo.
- **Sem estado novo:** o aviso é calculado nesse dia e não muda a simulação nem o formato da gravação.
- **Painel do campo:** uma linha quando o solo está fraco ou gasto, e outra quando um campo em pousio já recuperou.
- **Ajuda (F1):** duas dicas com os números deste jogo, lidos dos dados: quantas pessoas um agricultor alimenta no nível escolhido, e o que gasta a colheita e devolvem o pousio e o estrume. As dicas passaram para debaixo dos controlos, para a ajuda não ficar mais alta que o ecrã.
- **O número de pessoas** (`FarmingSystem.PeopleFedPerFarmer`) é o rendimento de 56 células de solo médio num verão normal, com `typicalHarvestPercent` (80%) para geadas e maus verões; o teste `AFarmerYieldsWhatTheHelpSays` compara-o com um campo a sério em três climas.
- **Fica para decidir** (F-002, pontos c e d): pousio automático e o custo de 6 por colheita. Os valores 35, 50 e 80% são estimativas nossas.

### D45 — Bot com ferreiro e pousio, contrato de dificuldade a 12 anos (tarefa 18.4)

- **Problema (doc 09, F-003):** o bot de referência nunca fazia um ferreiro nem punha campos em pousio, e o contrato parava no ano 8. Media um jogador pior do que quem siga a ajuda.
- **Os dois bots** fazem agora o que a ajuda e os avisos pedem: ferreiro (com o ferro marcado desde o primeiro ano), um campo por cada 7 pessoas e, no mês do aviso, pousio dos campos gastos, que voltam quando recuperam. Procuram terreno para campos até mais longe.
- **Jogador médio (escolha do utilizador):** o básico mais o que a ajuda e os avisos pedem, sem variedade de comida, roupa, saúde, comércio nem previsão de lenha ou de comida. A alternativa (ignorar ferreiro e pousio) colapsava em 65 / 83 / 90% e teria obrigado a baixar a dificuldade do jogo.
- **Ferramentas do perito:** o ferreiro descansa com uma ferramenta de reserva por pessoa quando há 80 de ferro, senão por cada cinco. Uma reserva sempre grande tirava o ferro a escola, câmara e comércio; sempre pequena piorava o Difícil.
- **Contrato** (`DifficultyBalanceTests`): 30 aldeias por caso, **12 anos**, sementes 1–30. As bandas vêm de 180 aldeias por caso (sementes 1–60, 101–160, 201–260), e só se afirmam relações que se mantiveram nos seis grupos de 30. O teste demora cerca de 2 minutos (antes 40 s).
- **Medido** (clima normal, vales, sem desastres, 180 aldeias, colapso no ano 12 / população):

| | Fácil | Médio | Difícil |
|---|---|---|---|
| Perito | 1% / 131 | 5% / 111 | 35% / 60 |
| Médio | 2% / 70 | 11% / 64 | 39% / 47 |

- **Todos os climas** (120 aldeias por caso, mesmos 12 anos):

| Colapso | Fácil | Médio | Difícil |
|---|---|---|---|
| Perito, sem / com desastres | 7 / 16% | 17 / 20% | 46 / 53% |
| Médio, sem / com desastres | 8 / 48% | 27 / 60% | 43 / 80% |
| Perito, clima duro sem desastres (40) | 20% | 50% | 78% |
| Médio, clima duro sem desastres (40) | 15% | 48% | 62% |

- **Leitura:** sem mudar um valor do jogo, os três níveis ficam distintos no clima normal. Continuam a pesar mais do que o nível o clima duro (F-005) e, para o jogador médio, os desastres (F-006). A habilidade nota-se sobretudo no tamanho da aldeia; no colapso separa pouco no Médio (5 contra 11%) e no Difícil (35 contra 39%), e aí há grupos de 30 em que se inverte. Duas verificações do contrato estão no limite nas sementes 1–30 (população no Difícil, 60 contra 58; colapso do jogador médio no Médio, 3,3% para um mínimo de 3): serão as primeiras a falhar depois de uma mudança na simulação.
- **Efeito nos testes do bot:** aos 5 anos, 49 de 120 aldeias falham algum critério (antes 58): há mais casacos, mas mercado e escola chegam mais tarde. As aldeias são maiores, encontram quase todas as sementes na natureza e quase não têm o que comprar: só 1 semente em 80 no Difícil comercia. Sementes de oito casos escolhidas de novo pela varrição.
- **Campanha:** as estratégias `smith`, `fallow` e `competent` já não acrescentam nada aos bots.

### D46 — Frequência dos desastres por nível e estudo do clima rigoroso (tarefa 18.5)

- **Mecanismo:** `disasterPercent` em `difficulties.jsonc` escala a probabilidade de começarem fogos, tornados, pragas e doença do gado. O que cada um faz e como alastra não muda. Não é estado gravado. A 100% o jogo é exatamente o de antes.
- **Desastres** (clima normal, 12 anos, 60 aldeias por caso; colapso Fácil / Médio / Difícil):

| Frequência | Perito | Jogador médio |
|---|---|---|
| 100% (hoje) | 7 / 12 / 38% | 37 / 53 / 82% |
| 50% | 3 / 10 / 37% | 17 / 35 / 58% |
| 25% | 2 / 12 / 43% | 5 / 27 / 48% |
| sem desastres | 0 / 3 / 28% | 2 / 13 / 40% |

- **Clima rigoroso** (sem desastres, 40 aldeias por caso):

| Variante | Perito | Jogador médio |
|---|---|---|
| hoje | 20 / 50 / 78% | 15 / 48 / 62% |
| invernos +3 °C | 20 / 45 / 80% | 15 / 42 / 65% |
| primavera a outono +2 °C | 5 / 8 / 50% | 2 / 25 / 62% |
| as duas | 0 / 18 / 42% | 2 / 20 / 58% |
| (clima normal, para comparar) | 0 / 0 / 30% | 2 / 18 / 40% |

- **Leitura:** no clima rigoroso o que mata não é o inverno, é a época de crescimento curta: aquecer os invernos não muda nada. Dar mais lenha ao bot também não (menos mortes de frio, mais de fome), por isso não é um defeito do bot.
- **Escolha do utilizador:** `disasterPercent` 25 / 50 / 75 e o clima rigoroso 2 °C mais quente da primavera ao outono (os invernos iguais). O ecrã de jogo novo diz a frequência de desastres de cada nível. Os mundos de teste feitos à mão (`CreateEmpty`) ficam na probabilidade base.
- **Medido com os valores finais** (12 anos; colapso Fácil / Médio / Difícil):

| Cenário | Perito | Jogador médio |
|---|---|---|
| clima normal, desastres ligados (60) | 2 / 10 / 42% | 5 / 35 / 72% |
| rigoroso, sem desastres (40) | 5 / 8 / 50% | 2 / 25 / 62% |
| rigoroso, desastres ligados (40) | 12 / 30 / 62% | 15 / 55 / 80% |

### D47 — Erros de interface, textos e gravação rápida (tarefa 19.1)

- **Gravação rápida (F-010):** cada partida tem o seu ficheiro; distinguem-se por nome, semente do mapa, clima e dificuldade, que já estavam no cabeçalho. Sem formato novo.
- **Sobreposições (F-011):** a barra de recursos passou para a direita e quebra em duas linhas se precisar; a lista de profissões desliza em vez de sair do ecrã, e o registo de acontecimentos espera enquanto está aberta; os painéis da direita escondem-se com uma janela aberta; o texto do painel tem largura fixa.
- **Pormenores (F-024):** eixos dos gráficos com quatro passos iguais; barras de deslizamento visíveis (não tinham largura); lista de gravações mais larga; avisos por cima das janelas, mais abaixo para não taparem o botão de fechar; o separador "Gráficos", onde está a língua, chama-se "Geral".
- **Textos (F-016):** tratamento por "tu" em todo o lado; "recoletor"; "toros"; receitas como "lenha ×3"; "A troca pode fazer-se" em vez de "Troca justa"; a dica da ferramenta com fundo.
- **Percurso de UI (F-022):** aceita `--window=LARGURAxALTURA`; as capturas foram revistas a 1600×900, o tamanho base.

### D48 — Fome a caminho de casa e comida presa (tarefa 19.2)

- **Morrer de fome ao lado da comida (F-013):** quem ia a casa aquecer-se não podia ser interrompido, mesmo quase morto de fome e a passar junto a um celeiro. Agora, abaixo de `starvingAt` e ainda sem gelar, se houver uma refeição mais perto do que a de casa, come-a primeiro (a decisão seguinte escolhe o mesmo, por isso não há ciclo; D42).
- **Comida presa (F-020):** os trabalhadores livres levam para o armazém a comida de locais sem trabalhadores e a comida e a lenha de casas sem moradores. As outras matérias ficam onde estão: são com o que o local vai trabalhar.
- **Mortes de frio com lenha (F-014):** sem alteração. Com o código atual, 61% das mortes de frio são sem lenha em lado nenhum e 33% de gente sem casa (consequências de jogo); só 5% acontecem com lenha em armazém e casa, contra 15–37% antes da tarefa 18.1.
- **Equilíbrio** (180 aldeias por caso, 12 anos, sem desastres), colapso antes → depois: perito 1/5/35% → 1/8/32%; jogador médio 2/11/39% → 2/11/41%. Dentro do ruído.
- **Com desastres e em clima rigoroso** (medições da D46 repetidas): dentro da margem de erro de 40 a 60 aldeias; as escolhas da D46 mantêm-se.
- **Contrato:** saem duas verificações que, nos grupos de 30 aldeias, não se mantêm sempre (o jogador médio colapsar no Fácil não mais que no Médio, e colapsar pelo menos 3% no Médio): nas sementes do teste o Médio deu 0%. Três testes mudam de semente.

### D49 — Gravações antigas detetam danos (tarefa 20.1)

- **F-021:** o hash do estado só se confere na versão atual, e uma troca de byte no corpo de uma gravação antiga carregava um jogo diferente (49 em 300 na v31). O zlib guarda no fim do corpo a sua própria soma (Adler-32), mas só a confere quem lê até ao fim; o carregamento parava antes. Agora lê até ao fim e exige que nada sobre: a soma confere-se em todas as versões, também nas gravações que já existem. Sem formato novo.

### D50 — "Lavrador" pede cultivar tudo (tarefa 20.2)

- **F-012:** "Lavrador" pedia conhecer todas as sementes, árvores e animais, e no Fácil o arranque já os traz: ganhava-se no primeiro mês. Agora pede, ao mesmo tempo, um campo a semear cada cultura (em pousio não conta), um pomar de cada árvore e um pasto com cada animal: 8 + 8 + 3 edifícios. Os níveis mais difíceis continuam a ter de comprar primeiro o que falta. Conquistas já ganhas mantêm-se.

### D51 — Pousio automático (tarefa 20.3)

- **F-002 (c):** cada campo tem a opção «Pousio automático» no painel, desligada por omissão (o pousio continua a ser uma decisão do jogador). No mês do aviso do solo (`farming.soilWarningMonth`, depois da colheita), um campo com a opção entra em pousio se a fertilidade média estiver abaixo de `tiredFertility` e volta a ser semeado se, em pousio, já chegou a `restedFertility`; as duas mudanças valem a partir do ano seguinte, como o botão. Os campos com a opção não entram no aviso anual.
- **Estado e formato:** um booleano por edifício, no hash e na gravação (versão 33; as anteriores carregam com a opção desligada). Comando novo `SetAutoFallow = 17`.
- **Equilíbrio:** sem efeito nos bots, que já faziam o mesmo por conta própria (D45).

### D52 — Relevo das montanhas e fim das sombras (tarefa 20.4)

- **Montanhas lisas (F-023):** a altitude da simulação é uma cúpula suave. O `TerrainView` junta-lhe, só para mostrar, cristas e ravinas (ruído "ridged" em três escalas, até 7 de altura), que crescem do zero no sopé (onde ficam minas e caminhos) até à altura toda seis células para dentro; o `HeightAt` inclui-as. Os pedaços de terreno com montanha projetam sombra. No shader, a rocha (chão cinzento sem saturação) escurece e aquece nas faces íngremes, com estratos ao longo da altura e líquenes nos patamares. A câmara sobe o olho quando uma crista se mete entre ele e o ponto para onde olha.
- **"Cunha" clara junto ao rio (F-023):** não era o rio, era a sombra. Com as duas cascatas usadas de longe, as sombras suaves (sol com largura, `LightAngularDistance`) clareavam uma zona do mapa com aresta reta. Agora a largura do sol desce a zero entre as distâncias 30 e 44, antes de se passar para duas cascatas; de perto mantêm-se as sombras suaves.
- **Desempenho:** sem mudança mensurável em `tools/bench-render.sh` (120 fps nas quatro vistas). `--no-shadows` junta-se às opções de diagnóstico.

### D53 — Limites de produção (tarefa 21.1)

- **Pedido do utilizador**, a partir do F-015. Como no original (doc 01, secção 3.3): um limite por categoria (toros, pedra, ferro, carvão, lenha, ferramentas, casacos, comida, cerveja, ervas), em `config.jsonc` (`limits`; só se acrescenta no fim).
- **Regra:** com o limite em armazém, o local de trabalho não começa mais um ciclo (e o ofício não vai buscar matérias-primas). O que já está feito continua a ser levado para o armazém. Quem fica sem que fazer segue para obras, transportes e recolhas.
- **Não param:** campos, pomares e pastos (uma colheita madura ou um animal adulto perdiam-se) nem a recolha marcada pelo jogador.
- **O que conta:** pilhas, celeiros, mercados e carroça. O posto de comércio não conta (são bens para trocar); casas e locais de trabalho também não.
- **Por omissão não há limites**, por isso o equilíbrio e os jogadores automáticos não mudam. Escolha nossa.
- **Estado:** `ProductionLimits`, gravado (versão 34) e no hash; comando `SetProductionLimit` (18). As quantidades contam-se no máximo uma vez por tick, só quando alguém pergunta.
- **Interface:** botão "Limites" na barra de recursos; o painel do edifício diz "Parado: já há o suficiente".

### D54 — A aplicação para macOS (tarefa 7.12)

- `tools/export.sh` cria `build/Emberfold.app` (universal, cerca de 335 MB, leva o .NET consigo). Pede o modelo de exportação de macOS do Godot 4.7.2 .NET (instalado só o `macos.zip`).
- `export_presets.cfg` passa a estar no repositório; `data/`, `locale/` e `models/` vão no filtro de inclusão. Ícone próprio em `src/Game/icon.svg`.
- **Assinatura:** a assinatura ad hoc do Godot escreve permissões que o macOS não consegue ler e a app é morta ao arrancar; o script volta a assinar com o `codesign` da Apple.
- **Verificado:** copiada para fora do repositório e sem `DOTNET_ROOT`, faz o passeio completo (`TOUR ok`). Usa as mesmas gravações que o jogo corrido do projeto. Não é notarizada: é só para este Mac.

### D55 — O rato (tarefa 21.2)

**Pedido do utilizador:** a seleção de menus falhava em muitos casos. Duas causas:

- **Cliques engolidos.** O contentor de cada janela central ocupa o ecrã todo, mesmo com a janela fechada, e apanhava o rato: os botões das barras de cima e de baixo e os cliques no mapa não chegavam ao destino. `Ui.Centered` passa a ignorar o rato.
- **Ordens em pausa.** Os comandos só se aplicavam no tick seguinte, por isso em pausa nada acontecia. `Simulation.ApplyCommands` aplica-os sem o tempo andar, no mesmo ponto em que o tick o faria; `Replay` trata os dados no último tick (`PausedOrderTests`).

Também: o Escape fecha a janela de comércio.

**Porque o passeio não viu:** chamava as funções diretamente. Agora (`UiTour.Mouse.cs`, `MouseProbe`) clica e arrasta pelo caminho de entrada do motor, e a cada fotografia verifica que todos os botões visíveis são alcançáveis. Não substitui um rato verdadeiro: não houve permissão de gravação do ecrã para o usar.

### D56 — Janelas e menus mais densos (tarefa 21.3)

- **Pedido do utilizador:** as janelas pareciam pouco refinadas, umas com muito espaço vazio, outras com a letra um pouco grande. Continua a D41 (as mesmas fontes e cores).
- **Tamanhos:** texto 17 → 15, legendas 14 → 13, títulos 28 → 23, nome do jogo 68 → 60. Botões, listas e caixas de quantidade com 32 px de altura (eram 38), margens laterais confortáveis e pouca altura. Janelas com uma margem só (18 px, `Ui.Window`).
- **Disposição:** botões das janelas à direita, como nos diálogos do macOS (`Ui.Footer`); as abas têm a mesma altura em todas as páginas, para a janela não saltar; a câmara e o posto de comércio passam de 1000 para 840 px, e o inventário da câmara tem duas colunas; o painel do edifício ajusta a largura ao texto (230 a 360 px); o formulário de jogo novo não deixa uma linha vazia para o erro.
- **Caixas de seleção:** sem o botão à volta, com caixas desenhadas pelo jogo (as do motor quase não se viam vazias).
- **Profissões:** a lista desenha-se logo ao abrir (antes ficava vazia até ao refrescamento seguinte).
- **Decisões nossas, para o utilizador confirmar:** os tamanhos e o alinhamento à direita.

### D57 — Desbloqueios, cartão de construção e velocidade (tarefas 21.4 e 21.5)

- **Pedido do utilizador:** ver com facilidade os materiais e requisitos de cada edifício; regras para construir certos edifícios, com mais desbloqueios à medida que a população cresce, ajustadas à dificuldade; um controlo de velocidade no ecrã com três níveis.
- **Regras** (`buildings.jsonc`, campo `unlock`; regra nossa, o original tem tudo desde o início): habitantes e edifícios acabados. Por omissão (Médio):

  | Edifício | Habitantes | Edifício acabado |
  |---|---|---|
  | Pedreira, Ervanário | 15 | — |
  | Mina, Alfaiate | 20 | — |
  | Posto de comércio | 20 | — |
  | Escola, Taberna, Câmara municipal | 25 | — |
  | Mercado | 25 | Celeiro |
  | Casa de pedra | 25 | Pedreira |
  | Estrada de pedra | — | Pedreira |
  | Túnel | — | Mina |
  | Pensão, Capela | 40 | — |
  | Hospital | 50 | Ervanário |

  O resto (casas de madeira, armazéns, comida, lenha, ferreiro, estradas de terra, pontes, poço, cemitério) está disponível desde o início.
- **Dificuldade** (`difficulties.jsonc`, `unlockPercent`): Fácil 75%, Médio 100%, Difícil 125% dos habitantes (a capela pede 30, 40 e 50).
- **Comportamento:** verifica-se uma vez por dia; um edifício desbloqueado fica disponível mesmo que a aldeia encolha. Aviso "Já podes construir: X". A ordem de construir recusa o que está bloqueado (`PlacementResult.Locked`); o jogador automático espera pelo desbloqueio.
- **Estado:** `UnlockSystem`, gravado (versão 35) e no hash; evento `BuildingUnlocked` (30). Gravações antigas ficam com tudo o que já construíram e com o que cumprem. Mundos de teste feitos à mão têm tudo desbloqueado.
- **Ajuste:** câmara, posto de comércio e mercado começaram em 30 a 40 habitantes. Desceram (25, 20 e 25) porque, no Difícil, a câmara (que traz os nómadas) e o mercado ficavam fora do alcance de uma aldeia de 5 anos, e o posto, aberto ao mesmo tempo que o mercado, perdia para ele o ferro.
- **Cartão de construção:** ao apontar para um edifício do menu (ou enquanto se coloca) aparece por cima da barra: materiais com o que há em armazém (a vermelho o que falta), trabalho de construção, trabalhadores e, se bloqueado, o que falta (✓ cumprido, ○ por cumprir). Os edifícios bloqueados aparecem esbatidos.
- **Velocidade:** pausa, 1×, 3× e 10× (antes 1×, 2×, 5× e 10×), em botões debaixo da data; teclas 1 a 3 e Espaço. A tecla 4 deixou de existir.

### D58 — Exigências de uma aldeia que cresce (tarefa 21.6)

- **Pedido do utilizador:** à medida que a população cresce, as exigências devem aumentar, sobretudo de bens não essenciais. Antes, uma aldeia com comida e casa ficava contente (felicidade média de 76 a 94 nas aldeias automáticas) e os bens não essenciais eram um extra.
- **Exigências** (`config.jsonc`, `demands`; regra nossa). Contam a partir de um número de habitantes, ajustado ao nível como os desbloqueios (`unlockPercent`), e sempre depois de o edifício de que precisam estar desbloqueado:

  | Habitantes (Médio) | Exigência | Quando está satisfeita |
  |---|---|---|
  | 20 | Comida variada | 3 grupos de comida na janela da dieta |
  | 20 | Casaco | o aldeão tem casaco |
  | 30 | Poço perto de casa | um poço no raio de felicidade da casa |
  | 30 | Cerveja | bebeu cerveja nos últimos 90 dias |
  | 45 | Lugar na capela | lugares em capelas com clérigo para toda a aldeia |
  | 45 | Escola | todas as crianças em idade escolar na escola |
  | 60 | Hospital | um hospital com médico |
  | 60 | Ervas | ervas em armazém |

- **Efeito:** cada exigência em vigor e por satisfazer tira 10 de felicidade a cada adulto que não a tem (a soma pode passar os 80). O descontentamento já abrandava o trabalho; agora também os nascimentos: a probabilidade de conceber desce de 100% (contente) até 60% (felicidade 0; começou em 25%, ver D59).
- **Por nível** (`difficulties.jsonc`, `demandPercent`): as exigências chegam aos 140% dos habitantes em Fácil, 100% em Médio e 80% em Difícil — ao contrário dos desbloqueios, que em Fácil chegam mais cedo. Com a mesma escala dos desbloqueios, o Fácil pedia mais cedo do que o Médio e ficava com aldeias mais pequenas.
- **Casaco:** só falta a quem não o tem quando está frio.
- **Sem estado novo:** as exigências calculam-se a partir da população e da aldeia, e a gravação não muda. Uma aldeia que encolhe pede logo menos. O sorteio da conceção é o mesmo; só muda a probabilidade, por isso o determinismo mantém-se.
- **Medido** (60 aldeias, jogador Perito, 20 por nível, 10 anos; antes → depois): habitantes 128 → 126 (Fácil), 103 → 105 (Médio), 62 → 59 (Difícil); colapsos iguais (1, 1 e 6); felicidade média 94 → 80, 89 → 73, 76 → 67.
- **Dois jogadores** (`DifficultyBalanceTests`, 30 aldeias, 12 anos; habitantes e colapsos): Fácil 134 e 3% (Perito), 68 e 3% (Médio); Médio 121 e 7%, 61 e 3%; Difícil 60 e 40%, 41 e 37%.
- **Jogador automático:** faz o poço e a taberna seis habitantes antes de serem exigidos, sem esperar pela primeira casa de pedra.
- **Testes revistos:** o chão de felicidade dos testes de crescimento desceu de 55 para 50 (o limiar de descontentamento); uma semente de Difícil (6 → 13) e a do comércio (2 → 13) foram trocadas. Em Difícil, o contrato de 5 anos cumpre-se agora em poucas sementes (1 de 9 candidatas), em boa parte porque a casa de pedra só desbloqueia aos 32 habitantes.
- **Interface:** janela "Exigências" na barra de cima (cada exigência, a partir de quantos habitantes e quantos adultos a têm); o painel do aldeão diz o que lhe falta; uma dica na ajuda.
- **Decisões nossas, para o utilizador confirmar:** a lista, os limiares, a penalização de 10 e os 60% de nascimentos.

### D59 — O Médio volta a exigir boas decisões (tarefa 21.7)

- **Pedido do utilizador:** com as exigências, quase não havia colapsos em Médio. Alvo acordado: jogador Médio com 15 a 25% de colapsos em Médio, Perito até 10%, Difícil como estava.
- **Medido** (Médio, 90 aldeias por jogador, 12 anos, comida perecível, sem desastres; colapsos Perito / Médio):

  | Configuração | Colapsos |
  |---|---|
  | Como estava (consumo 120%, nascimentos 25%) | 7% / 7% |
  | Consumo 130% | 22% / 34% |
  | Sem a regra dos nascimentos | 7% / 29% |
  | Nascimentos 60% (**escolhido**) | 8% / 16% |
  | Nascimentos 75% | 8% / 14% |

- **Causa:** a regra dos nascimentos com 25% protegia quem ignorava as exigências: a aldeia descontente crescia menos e passava menos fome. O consumo de comida não mudou.
- **Três níveis depois** (`DifficultyBalanceTests`, 30 aldeias; habitantes e colapsos, Perito / Médio): Fácil 132 e 3% / 68 e 3%; Médio 121 e 7% / 60 e 13%; Difícil 61 e 43% / 42 e 50% (o jogador Médio em Difícil subiu de 37% para 50%, dentro dos limites do teste).

### D60 — Árvore de competências (tarefa 21.8)

- **Pedido do utilizador:** uma ficha a cada X habitantes novos; uma árvore de 6 níveis com dois ramos iniciais exclusivos, vários caminhos dentro do escolhido, 12 fichas para um caminho completo. Bónus à nossa escolha (proposta aprovada).
- **Dados** (`config.jsonc`, `skillTree`): 34 nós, um efeito por nó (`SkillEffect`), custos 1, 1, 2, 2, 3, 3. Só se acrescenta no fim.
- **Fichas:** uma por cada 8 habitantes acima do número de partida (2 × famílias + crianças), contando o máximo que a aldeia já teve. Não se guardam: calculam-se desse máximo e dos nós comprados.
- **Regras:** só um dos dois ramos iniciais, para sempre; um nó precisa do anterior; enquanto não houver um caminho completo, um só filho por nó.
- **Estado:** `Progress/SkillTree` (nós comprados e máximo de habitantes), gravado (versão 36) e no hash; comando `BuySkill` (19); evento `SkillTokenEarned` (31). Gravações antigas ganham as fichas do crescimento que já têm.
- **Baralhada em cada jogo** (pedido do utilizador: "para não escolhermos sempre o mesmo caminho"): a forma, os custos e os dois ramos ficam; dentro de cada ramo, as competências de cada nível (2 a 6) trocam de lugar ao acaso, a partir da semente do mapa (fluxo `SkillTree`, 15). A mesma semente dá a mesma árvore, e a ordem guarda-se na gravação (versão 37). Gravações anteriores ficam com a árvore original. Só os ramos têm título: os nomes de caminho ("Lavoura", "Gado") deixaram de fazer sentido. Medido com a árvore baralhada (Médio, 90 aldeias por jogador, o jogador automático a comprar um caminho; colapsos Perito / Médio e habitantes): Filhos da Terra 4% / 8% (124 / 63); Mestres de Ofício 3% / 10% (120 / 61). **Nenhum ramo é claramente mais forte**; a diferença vista antes (abaixo) era entre dois caminhos concretos, não entre os ramos. Nenhum valor foi alterado.
- **Bónus:** os de velocidade passam por `WorkUnits`; quantidades pequenas arredondam-se repartidas no tempo (`SkillTree.Spread`), para a percentagem ser certa em média. Ferramentas e casacos mais duradouros valem para os que se vão buscar depois da compra.
- **Interface:** botão "Competências" (com as fichas livres) e aviso ao ganhar ficha. A janela (pedido do utilizador: "design mais bonito") tem um separador por ramo, com a árvore em cartões ligados por linhas (douradas no que já tens) numa área que desliza. Cada cartão tem nome próprio, ícone, efeito curto, custo e um "i". Um cabeçalho mostra as fichas livres, gastas e ganhas, com uma barra até à próxima, e um painel lateral os pormenores (descrição, efeito, estado, botão de compra; o ramo inicial pede confirmação). Os 34 ícones são desenhados em código (`UI/SkillIcon.cs`); nomes e descrições estão nos dados, nas duas línguas.
- **Efeito no equilíbrio** (Médio, 90 aldeias por jogador, o jogador automático a comprar um caminho; colapsos Perito / Médio): sem árvore 8% / 16%; ramo A, lavoura e gado, 3% / 8%; ramo B, pedra e forja, 7% / 14%. Eram caminhos fixos da árvore original. Com a árvore, o Médio fica abaixo do alvo de colapsos da D59 (sem árvore 16%). Os testes de equilíbrio não usam a árvore.

### D61 — Pares de competências e Médio um pouco mais difícil (tarefa 21.9)

- **Pedido do utilizador:** combinações que beneficiem mais do que outras a partir do mesmo ponto, para o jogador ter de analisar a árvore; e dificultar o Médio, com o jogador básico a perder mais 5 a 10 pontos de aldeias e o perito metade disso.
- **Pares** (`config.jsonc`, `skillTree.combos`): 5 por ramo; com as duas competências, um bónus extra. São entre competências, não entre lugares, por isso a árvore baralhada junta-os no mesmo caminho nuns jogos e em caminhos diferentes noutros (em pelo menos 7 de 10 jogos há caminhos com mais pares que outros). Sem estado novo: o bónus calcula-se dos nós comprados.
- **Interface:** o painel de pormenores diz o par, o bónus e se o parceiro está no mesmo caminho; o parceiro fica contornado a verde; o cabeçalho conta os pares ativos.
- **Médio:** consumo de comida de 120% para 125%. Medido (90 aldeias por jogador, árvore com pares, metade em cada ramo; colapsos Perito / Médio): 120% 6% / 9%; 123% 6% / 11%; **125% 7% / 17%**; 127% 10% / 26%. O básico sobe 8 pontos; o perito só 1, abaixo do pedido, porque nenhum valor acerta nos dois.
- **Três níveis sem árvore** (`DifficultyBalanceTests`, 30 aldeias; Perito / Médio): Fácil 3% / 3%; Médio 3% / 20%; Difícil 43% / 50%.

### D62 — Nome do jogo: Emberfold

- **Decisão do utilizador:** o jogo chama-se **Emberfold** (antes, "Banished 2", nome provisório que era o do jogo original). Escolhido entre vários nomes por não ter encontrado nenhum jogo igual no Steam, no itch.io nem na web (pesquisa simples; confirmar antes de publicar).
- **Mudou:** namespaces e projetos (`Emberfold.*`), solução, título da janela, pasta de dados do utilizador (`~/Library/Application Support/Emberfold`), identificador da aplicação (`local.emberfold`), `build/Emberfold.app`, scripts, documentação e o ícone (chama numa "dobra" sobre uma aldeia com neve).
- **Não mudou:** as referências ao Banished original (docs 01 a 03) e o código mágico das gravações (`B2SV`), para os ficheiros continuarem a abrir. A pasta do projeto no disco continua com o nome antigo.

### D63 — Botão direito e seleção de objetos inteiros (tarefas 22.1 e 22.2)

- **Pedido do utilizador:** um clique direito sem arrastar deve fazer o mesmo que Esc; selecionar os objetos como um todo, não os quadrados por baixo.
- **Botão direito:** `CameraRig` distingue o clique do arrasto (até 6 px ainda é clique, e o mapa não mexe). O clique chama `GameSession.GoBack`, a mesma função do Esc: fecha a janela aberta, ou larga a ferramenta, ou limpa a seleção. **Diferença:** sem nada para cancelar, o Esc abre o menu de pausa e o botão direito não faz nada.
- **Seletor** (`ObjectPicker`): o raio do cursor é testado contra as faces dos modelos desenhados (`PickMesh`, cópia das faces em arrays, feita uma vez por modelo) e ganha o que está à frente. O telhado e a copa contam como a casa e a árvore. Pátios, campos e estradas em obra contam pelo chão. Uma árvore num estaleiro por limpar conta como o estaleiro. As pessoas têm prioridade, salvo com um edifício à frente; ao longe, e só sobre chão livre, têm uma folga de 28 px.
- **Consequência:** uma copa ou um telhado à frente de um edifício apanha o clique, como se vê no ecrã.
- **Realce:** o objeto sob o cursor acende um pouco e o selecionado mais. Edifícios: parâmetro `highlight` por instância e contorno da área inteira no chão; árvores e pedras: o shader compara o pé da instância com o escolhido, sem refazer blocos; pessoas: um anel no chão (`SelectionRings`). O quadrado só aparece em chão livre ou com uma ferramenta na mão. Com o cursor sobre a interface nada se realça.
- **Custo:** 0,1 ms por fotograma e 0 B, medido no passeio (1000 pontos, a 60 m).

### D64 — Barras da pessoa e visão geral da aldeia (tarefas 22.3 e 22.4)

- **Pessoa** (`VillagerPanel`): saciedade, calor, saúde e felicidade em barras; depois competência, ferramenta e casaco. O resto continua em texto. Na saciedade e no calor, a cor muda nos limiares em que o próprio aldeão reage (`NeedsConfig`).
- **Aldeia:** as quatro médias estão sempre no canto superior esquerdo; a janela (botão "Visão geral" ou V) junta quantos estão com fome, com frio, doentes ou descontentes, as reservas e quem tem casa, ferramenta e casaco.
- **Contas** em `Sim/Statistics/VillageOverview.cs`: calculadas ao pedir, sem estado novo; a gravação não muda. A comida em meses usa o consumo da dificuldade e das competências. A lenha compara-se com 40 por casa habitada, o máximo medido num inverno (D17): é uma estimativa.
- **Decisões nossas, para o utilizador confirmar:** os limiares das cores, a barra da comida cheia aos 12 meses e a tecla V.

### D65 — Windows (Fase 23)

- **Pedido do utilizador:** preparar a compatibilidade com Windows, num ramo à parte. O macOS continua a ser a máquina de desenvolvimento e não muda. Como compilar e jogar: doc 10.
- **Exportação feita no Mac** (`tools/export-windows.sh`, preset "Windows Desktop", só x86_64): `.exe`, `.pck` e a pasta do .NET, sem assinatura. Pede os modelos de exportação de Windows do Godot 4.7.2 .NET.
- **Determinismo entre processadores:** a simulação só usa vírgula flutuante em somas, produtos, divisões e raízes, que o IEEE 754 define por completo, e corre com globalização invariante. `Sim.Bench -- --fingerprint` deu os mesmos valores em ARM64 e em x64 (Rosetta). Uma função nova como `MathF.Sin` ou `Pow` na simulação pode dar resultados diferentes entre sistemas: não usar.
- **Nomes de gravações:** seguem as regras do Windows nos dois sistemas, para os ficheiros se poderem copiar. Um ficheiro que já exista com o nome antigo continua a abrir.
- **Letras:** Segoe UI e Georgia onde as do macOS não existem.
- **Renderizador, som e teclas:** sem alterações. Os valores por omissão do Godot em Windows são Vulkan e WASAPI, e nenhum atalho usa Cmd ou Ctrl.

### D66 — Dizer o que está parado, e ninguém preso com carga (Fase 24)

- **Pedido do utilizador** (doc 11): saber no mapa o que não está a trabalhar, como no original.
- **Carga sem destino (P1).** Só se recolhe o que algum armazém ou obra aceite (`HasDestination`, uma pergunta por recurso e por tick): vale para a recolha marcada, as bagas, o abate do florestador e as ervas. Limpar o terreno de uma obra é a exceção, senão o chão da primeira pilha nunca se limpava. Quem mesmo assim fica sem onde pôr o que leva larga-o (`SetDownLoad`): no próprio local de trabalho, se couber; senão perde-se, como quando alguém morre. **Confirmado pelo utilizador** (13 de dezembro de 2026). Sem estado novo nem mudança da gravação (versão 37).
- **Porque está parado** (`VillagerSystem.StopOf`): consulta só de leitura, com o motivo mais básico primeiro. Não planeia, não tira números aleatórios nem enche caches das regras; um teste compara o hash de um jogo perguntado com o de outro igual.
- **Ícones** (`NeedIconView`, `StatusIconAtlas`): por cima de obras e locais de trabalho quando há algo que o jogador pode resolver; neve, falta de arbustos ou de veados explicam-se só no painel. Nas pessoas, um só ícone: fome, frio, doença, falta de ferramenta (só quando não há nenhuma em armazém). Tamanho ou esconder nas opções (`GameSettings`, não vai na gravação).
- **Avisos** (uma vez por mês): edifícios sem ninguém e sem trabalhadores livres; pilhas ou celeiros sem lugar para mais uma carga (100 de peso).
- **Limite conhecido:** um local de trabalho acabado de construir mostra "?" até à manhã seguinte, quando se atribuem as pessoas.
- **Desempenho** (`tools/bench-render.sh 2560x1440 --crowd`, antes → depois): FPS e chamadas de desenho iguais (83, 87, 80 e 68 FPS); tick médio com 300 aldeões no `Sim.Bench` 58 a 59 → 59 a 61 µs.
- **Efeito no equilíbrio** (240 aldeias de 8 anos, jogadores perito e médio, três níveis, com e sem celeiro), antes → depois: população final 17 281 → 17 353; colapsos 13 → 14; mortes de fome 673 → 711; mortes de frio 52 → 62. Duas aldeias de Difícil explicam quase toda a diferença (perito, sementes 109 e 106). Nas duas, a regra nova só atuou nas ervas: com o celeiro cheio, o ervanário deixa de ficar preso com elas e passa a fazer outro trabalho, e a partir daí a aldeia segue outro caminho. O colapso da 109 (fome ao mês 86) e o frio da 106 (lenha a zero) vêm depois, pelas crises já conhecidas; não são efeito direto da regra.
- **Tamanho dos ícones:** "Normal" é cerca de 14% maior do que os ícones de fome e frio anteriores. **Decisão nossa, para o utilizador confirmar.**

### D67 — Uma versão mais moderna e os pequenos gestos (Fase 25)

- **Pedido do utilizador:** mudar os ícones e outros elementos visuais demasiado parecidos com o original, para uma versão mais moderna, e desenhar os pormenores que faltam ao trabalho (usar machado, picareta…).
- **O que era cópia:** os ícones de estado. Eram círculos de cor com um sinal branco e o mesmo vocabulário do original: ponto de interrogação amarelo, stop, pausa, seta contra uma barra, círculo cortado, floco de neve, garfo e faca, martelo. Edifícios, árvores e terreno são do género (aldeia medieval de madeira e colmo) e não cópias: ficaram como estavam.
- **Ícones (25.1, `StatusIconAtlas`).** Marcadores escuros, com um ponteiro para o que assinalam e um anel com a cor da urgência: vermelho para o que faz mal às pessoas, âmbar para o que o jogador deve ver, ardósia para o que o jogador escolheu. Os sinais são de traço:
  - tigela a fumegar (fome), termómetro baixo (frio), micróbio (doença; a cruz vermelha é um emblema protegido);
  - figura com um "+" (falta quem trabalhe), chave inglesa (sem ferramenta);
  - símbolo de ligar (desligado), pausa, manómetro no máximo (limite);
  - caixa tracejada (faltam materiais), caixote cheio até cima (sem lugar), picareta sobre o chão (jazigo esgotado).
  - A pausa fica com as duas barras, por ser o sinal universal.
  - São desenhados em SVG escrito no código (`Image.LoadSvgFromString`), a 128 px por ícone e com mipmaps: lisos a qualquer distância. Continua a não haver ficheiros de imagem (D20). O passeio de interface grava `out/tour-icones.png` (em relva e em neve, grandes e no tamanho de longe). O teste de textos no código passa a ignorar marcação SVG.
- **Ferramentas nas mãos (25.2, `Art/ToolModels`, `WorkMotions.Read`).**
  - Machado (lenhador, florestador, cortador de lenha), picareta (pedreira, mina, pedra e ferro), martelo (obras, ferreiro), gadanha (colheita), cana (pesca), arco (caça), cutelo (abate).
  - No chão, ao lado de quem trabalha: cesto (recolha, ervas, fruta), saco de semente (sementeira), balde de leite (pastor).
  - As ferramentas de ferro só aparecem a quem tem ferramenta; quem não tem trabalha de mãos vazias, como diz o ícone.
  - O caçador vira-se para o veado e leva o arco quando vai atrás dele.
  - Gestos novos: apontar o arco e trabalho de mãos (alfaiate, cervejeiro, que antes faziam o gesto do machado). Ervas, fruta e plantação de pomar passam a ter o gesto de apanhar (antes ficavam de pé, parados).
  - Correção: o recolector a apanhar bagas e o florestador a cortar ou a plantar faziam o gesto do martelo, porque o tempo deles corre numa ação genérica de trabalho; agora apanham, cortam e plantam.
  - Com o jogo em pausa, quem trabalha fica parado a meio do gesto, com a ferramenta na mão (antes ficavam todos de pé). O relógio dos gestos (`WorkRhythm.Now`) para na pausa e é o mesmo dos sons.
  - No golpe saltam lascas de madeira (machado), pó de pedra (picareta) e faíscas (bigorna): `chips.gdshader`, um só desenho por trabalhador, escondido fora do golpe.
  - **Técnica:** uma MultiMesh por ferramenta, com o shader e os dados de instância da pessoa, para o braço levar a ferramenta. Cada ferramenta é modelada na pose do golpe e levada para a pose de repouso desfazendo as rotações do ombro e da anca. Os braços passam a dobrar-se inteiros com o tronco (antes as mãos ficavam para trás). As ferramentas não fazem sombra.
  - Fotografias para rever: `arte-golpe` e `arte-golpe-lado` (todos parados no fim do golpe, de frente e de lado).
- **Marcação de recolha (25.3).** As árvores e pedras marcadas deixavam de se ver como árvores: ficavam pintadas de laranja liso. Agora guardam as cores sob um tom violeta leve, e o contorno brilha e respira, como um plano desenhado por cima. O violeta não aparece em nenhuma estação: nem o verde das folhas, nem o laranja do outono, nem o cinzento-azulado da neve e das agulhas no inverno (um primeiro tom azul-frio confundia-se com as coníferas nevadas). O anel de seleção e o resto da interface já seguiam a D41 e não mudaram.
- **Limites conhecidos:** a gadanha vista de frente parece só o cabo no fim do varrimento (a lâmina fica de topo); os gestos continuam a rodar o braço inteiro, sem cotovelo; as lascas são pequenas e só se notam de perto.
- **Custo** (`tools/bench-render.sh 2560x1440 --crowd`, antes → depois): FPS iguais (83, 87, 80, 68 e 68); mais 11 chamadas de desenho (uma por ferramenta e uma das lascas, por exemplo 353 → 364 perto) e cerca de mil triângulos; memória alocada igual.

### D68 — Identidade visual própria (Fase 26)

- **Pedido do utilizador:** "Revê tudo", depois da Fase 25. Os edifícios, as árvores e o terreno tinham ficado como estavam por serem "do género"; o critério passa a ser parecer moderno e próprio, não só "não ser cópia". A comparação está no doc 12: a paleta de castanhos e cinzentos sob luz de fim de tarde fazia uma rua nossa ler-se como uma rua do original.
- **Luz e cor (26.1, `GameSession`).** Manhã clara em vez de fim de tarde: sol quase branco, céu azul que enche as sombras (ambiente 0,62), curva AgX (branco 8, contraste 1,4) em vez de Filmic, saturação 1,12 e contraste neutro. A exposição passa de 1,05 para 1,8 porque o AgX não multiplica a luz por 2 como o Filmic. A neve continua a fechar a exposição.
  - O nevoeiro também é multiplicado pela exposição: com a força toda, a vista de longe ficava lavada. Passa a metade da energia (0,5) e a densidade desce de 0,0009 para 0,0008.
  - Com contraste 1,18 a imagem ficava baça, sobretudo de longe; 1,4 devolve a nitidez sem escurecer as sombras azuladas.
- **Materiais (26.2, `TextureLibrary`, `BuildingModels`).**
  - Telhados: as tabuinhas de madeira passam a telha de barro (`Surface.Tiles`), clara e quase neutra, pintada pela cor do telhado de cada edifício (`ModelBuilder.RoofColour`, que `BuildingModels.RoofOf` escolhe):
    - barro cor de brasa, tijolo ou barro claro (por variante) nas casas; barro cor de brasa na pensão e na taberna;
    - verde-musgo nos armazéns e no comércio (celeiro, posto de comércio, alfaiate);
    - ardósia nos edifícios públicos e nos ofícios (capela, câmara, escola, hospital, ferreiro, poço, portão do cemitério);
    - colmo dourado e aparado só nos abrigos de trabalho junto ao bosque e à água (recolector, caçador, florestador, ervanário, lenhador, pesca).
  - A cumeeira é do material do telhado, um pouco mais escura.
  - Paredes: tábuas e troncos cor de mel, reboco caiado limpo, pedra aparelhada clara em fiadas (antes pedra irregular cinzenta), vigas castanho-médio. Menos relevo nas superfícies dos edifícios.
- **Formas (26.3).** Portas e portadas pintadas numa cor de destaque que responde ao telhado: azul-petróleo nas casas, vermelho-sangue-de-boi sob ardósia e verde, salva nos abrigos de colmo. As portas têm almofadas. Caixilhos, molduras e beirados das empenas são pintados de claro, e os vidros mostram o céu em vez de um buraco preto. Mudou só nas peças comuns (`Door`, `Frame`, `Window`, `Roof`), por isso chegou aos 25 edifícios.
- **Terreno e natureza (26.4).** Prado verde em manchas largas e suaves, do esmeralda ao verde-amarelo, com pouca textura fina (antes uma relva fotográfica escura e manchada); caminhos de areia clara; calçada clara; terra dos campos mais quente. Folhas e agulhas mais claras, e cada árvore de folha com o seu tom de verde.
- **Interface (26.5).** Os ícones de estado leem-se no chão novo (passeio de interface, verão e inverno). A marcação de recolha (25.3) puxou um pouco para o magenta (0,92; 0,34; 1,0, e um pouco mais forte): com a luz ambiente mais azul e as agulhas mais azuis, o violeta de antes confundia-se, de longe, com as coníferas nevadas e com as árvores sem folha da primavera. Verificado em `bench-longe` e `bench-estacao-inverno-longe`. As imagens do README foram refeitas.
- **O que ficou igual:** pessoas e animais, água, câmara (D11, de propósito), interface (D41 e Fase 25).
- **Windows:** o jogo usa o Forward+ (Vulkan ou Direct3D 12), onde o AgX existe. Se o Godot recorrer ao OpenGL, a imagem pode ficar diferente; por confirmar, como o resto do doc 10.
- **Decisões nossas, para o utilizador confirmar:** a cor do telhado por tipo de edifício e as cores de destaque das portas; o AgX com exposição 1,8 e contraste 1,4; a luz ambiente mais azul; o prado liso, com pouca textura; o violeta mais magenta da recolha.
- **Custo** (`tools/bench-render.sh 2560x1440 --crowd`, antes → depois): nenhum. FPS 83, 87, 80, 68 e 68 → 84, 87, 79, 67 e 67 (dentro do ruído entre corridas); as mesmas chamadas de desenho (364 perto, 1052 no máximo) e a mesma memória alocada. As cores e as texturas continuam a ser geradas no arranque; as malhas só ganham as almofadas das portas e a metade de cima dos vidros.
- Substitui, na D20, a telha de madeira, a pedra irregular e o sol quente de tarde.

### D69 — Fogo próprio de cada coisa (Fase 27)

- **Pedido do utilizador:** o fogo estava simples, com o mesmo padrão, tamanho e forma em todo o lado; num edifício devia ver-se de outra maneira.
- **O que havia (D30, D32):** três emissores iguais, a 2,4 de altura, sobre qualquer edifício; as mesmas línguas de fogo nas árvores, à altura dos pés; o edifício por baixo intacto, com neve no telhado e portadas pintadas; o fumo quase não se via.
- **O edifício arde (27.1, `model.gdshader`, `BuildingView`).** Parâmetro de instância `burn` (0 a 1), ligado ao progresso do fogo:
  - carboniza aos bocados, de cima e das aberturas para dentro, e a neve derrete;
  - brasas em fendas curtas e partidas, a tremer, e um calor vermelho baço sobre a madeira queimada;
  - as janelas e a porta (marcadas com UV2.y = 1 em `BuildingModels`) acendem-se por dentro;
  - a partir de 70 % ardido o edifício cai de cima para baixo: o `reveal_height` desce do topo do modelo (primeiro a torre e as chaminés) até um terço da altura da cumeeira, com a borda irregular e em brasa. O cursor deixa de acertar no que já caiu.
  - Apagado o fogo, o edifício volta ao que era: a simulação não guarda estragos.
- **Chamas à medida de cada edifício (27.2, `FireView`).**
  - Assentam na cumeeira do telhado principal do modelo, à altura dela e com a rotação do edifício, em vez de a uma altura fixa. `BuildingModels.RidgeOf` guarda a cumeeira do maior telhado de cada modelo, quando é construído (como as janelas e as chaminés). Com a caixa do modelo, as chamas da capela e da câmara subiam à altura da torre, e as do posto de comércio e do cais saíam para cima da água (a caixa inclui o pontão). Guardam-se todos os telhados de cada modelo; ardem o principal e os que tenham pelo menos metade do tamanho dele. No mercado são os toldos das seis bancas (uma faixa ao longo do meio de cada toldo, que só tem uma água), e as chamas repartem-se por elas em vez de ficarem no ar por cima da praça.
  - De 3 a 6 chamas, consoante o tamanho do edifício. Começam num sítio (o mesmo para cada edifício) e alastram ao longo do telhado até meio do incêndio; as mais antigas são maiores.
  - A partir de 15 % ardido, saem labaredas pelas janelas e pela porta (até três). `BuildingModels.OpeningsOf` diz onde estão, como as chaminés dizem de onde sai o fumo.
  - Quando o telhado cai, as chamas descem com ele e alargam.
- **Toda a chama nasce de um objeto** (pedido do utilizador, depois de ver chamas a começar no ar):
  - As chamas subiam (até duas unidades durante a vida) e o desenho estava centrado na partícula: a base ficava no ar. Agora a raiz do desenho é o ponto da partícula (`CenterOffset` do quadrado) e a chama quase não sobe: cresce e encolhe a partir da raiz.
  - No telhado, cada chama assenta na superfície: numa água ou na outra, à altura que a água tem nesse ponto (a cumeeira guarda a meia-largura e a altura do beiral), e não à altura da cumeeira por cima da água. Os emissores rodam com a cumeeira, para a caixa ficar ao longo dela e rente ao telhado. Com o telhado caído, assentam nas paredes partidas.
  - Pelas janelas e pela porta, a caixa é fina na espessura da parede: a chama começa na própria abertura.
  - Nas árvores, as chamas nascem dentro da copa daquela árvore: no sítio e com o tamanho com que é desenhada (`FeatureView.PlacementOf`), por isso uma árvore nova tem chamas baixas e pequenas. As árvores de folha caduca sem folhas ardem junto à forquilha dos ramos, não na copa vazia.
  - As faíscas e o fumo sobem soltos, como devem.
  - Um edifício sem modelo (não devia acontecer) arde no chão do seu terreno, e não a 2,4 de altura.
  - Ficam desenhos de frente para a câmara: vistos de cima, parecem mais altos do que as coisas a direito ao lado (numa árvore nova, a chama parece maior do que a árvore), mas a raiz está nela.
  - Faíscas que sobem às voltas; fumo negro e espesso, à medida do edifício (o de antes, cinzento e transparente, quase não se via com a luz da D68).
  - Clarão quente no chão à volta, a tremer (`firelight.gdshader`, que soma luz). Foram experimentadas luzes verdadeiras (`OmniLight3D`), mas custavam cerca de 1,4 ms por fotograma de perto (75 → 68 FPS com desastres): ficou o clarão pintado.
- **Variedade (27.3, `Art/Fire`).**
  - Duas formas. Línguas altas que oscilam ao subir, com o bordo recortado e, em metade dos quadros, uma língua menor ao lado. Labaredas largas com três ou quatro pontas de alturas diferentes.
  - Turbulência ligeira; cor, tamanho e ritmo próprios em cada chama.
  - O pé da chama desvanece onde toca no telhado (proximity fade), em vez de o cortar a direito.
- **Árvores:** as chamas sobem para a copa (copa redonda, cone das coníferas, arbusto baixo), com tamanho próprio por árvore. As árvores não carbonizam: para isso seria preciso refazer pedaços do mapa de árvores a cada mudança. Fica por fazer.
- **Fotografias:** `arte-fogo-inicio`, `arte-fogo` e `arte-fogo-fim` (o mesmo fogo a 12 %, 50 % e 88 %, fixado por `FireView.ShowcaseBurn`), `arte-fogo-lado` e `arte-fogo-arvore` (de perto e baixo, para ver onde nascem as chamas), `arte-fogo-verao`, e um fogo em cada um destes: capela, posto de comércio, cais de pesca, cabana de recolector, celeiro e mercado (`arte-fogo-capela`… com `DevScenarios.StartFireIn`). A câmara municipal não foi vista a arder: a aldeia de arte não a tem; a sua torre segue a regra da capela.
- **Custo** (`tools/bench-render.sh 2560x1440 --disasters=on`, antes → depois): 75, 100, 90, 76 e 74 FPS → 75, 101, 90, 75 e 74; chamadas de desenho iguais (350 → 348 perto).
- Substitui as decisões de D32 sobre as chamas (uma só folha de quatro quadros) e sobre o fumo.
- **Decisões nossas, para o utilizador confirmar:** as cores do carvão e das brasas; o telhado a cair aos 70 %; as labaredas pelas janelas; o clarão pintado no chão em vez de luz verdadeira.

### D70 — Aldeões com articulações (Fase 28)

- **Pedido do utilizador:** os movimentos e as ações estavam muito robóticos.
- **O que havia:** cada perna rodava na anca e cada braço no ombro como um pau; o andar corria no relógio do shader, com a mesma cadência a qualquer velocidade; parados ficavam imóveis; as mudanças eram saltos; as cargas não estavam nas mãos.
- **Esqueleto (28.2, `Art/PersonRig`).** Anca, joelho, ombro, cotovelo, pulso, tronco, pescoço. Os modelos (`tools/art/figures.py`) são feitos de peças rígidas que partilham uma bola na articulação: dobrar não rasga nem estica. A marca UV2.y diz o membro e a peça (perna, abaixo do joelho, sapato sob a saia, mão, saia, o que vai no tronco, o que está no chão). O formato `.mdl` não mudou.
- **Movimentos num só sítio (`Art/PoseLibrary`).** 21 ciclos escritos como fotogramas-chave por articulação (curva sem ultrapassagens, ou golpe que acelera e recuo que assenta), amostrados para uma textura de 245×21. A anca desce ou sobe para o pé mais baixo ficar no chão, calculado ao amostrar. O shader (`person.gdshader`) lê a textura, mistura o movimento anterior com o atual e faz a cinemática; a CPU faz a mesma conta só para as cargas e para modelar as ferramentas, que assim ficam presas à mão no instante do golpe.
- **Por instância:** roupa (índice numa paleta; +8 para idosos, que se curvam), movimento atual, movimento anterior e a mistura, cada movimento como ciclo + fase num só número. Continua a haver um `MultiMesh` por corpo e nenhuma alocação por fotograma.
- **Andar (28.3):** a passada avança com o chão percorrido no ecrã (0,95 células por ciclo num adulto, menos nas crianças), por isso os pés acompanham a velocidade, a neve e a pausa; acima de 3,2 ciclos por segundo (velocidades altas) deixam de acompanhar. Cada um começa no seu pé. Quem carrega segura a carga: pedra e ferro ao peito, troncos ao ombro, sacos às costas (curvado sob o peso), balde na mão. Parados respiram, passam o peso de perna e olham em volta. A rotação deixou de ser instantânea.
- **Gestos (28.4):** preparação, golpe e recuperação com o corpo todo; semear e ordenhar passaram a ter gesto próprio (o saco de sementes vai à anca, o balde fica à frente).
- **Os animais** ficam com o desenho antigo, agora em `animal.gdshader`.
- **Como rever:** `tools/anim-shots.sh` fotografa cada movimento em oito instantes, filma-os todos e filma dez segundos de uma aldeia a trabalhar (`--stage=sheet|film`, `--bench --film`), em `out/anim/`.
- **Custo** (`tools/bench-render.sh 2560x1440 --crowd`, 300 aldeões; versão anterior e nova alternadas, duas corridas cada): 0,1 a 0,2 ms a mais por fotograma (1 a 2 %): 12,0 → 12,2 ms de perto e 14,8 → 14,9 ms no zoom máximo; percentil 99 igual dentro da variação, salvo cerca de 0,8 ms a mais na vista afastada. O desenho dos aldeões leva 0,2 a 0,4 ms de CPU e não aloca memória por fotograma. 6,1 → 6,4 milhões de triângulos; chamadas de desenho e memória alocada iguais.
- **Limites:** as mãos não seguem o cabo das ferramentas ao milímetro; a corda do arco não dobra ao puxar; os nómadas à porta da câmara continuam imóveis.

### D71 — Aspeto medieval (Fase 29)

- **Pedido do utilizador:** "tornar o aspeto dos edifícios e pessoas mais Idade Média".
- **Direção (decisão nossa, para o utilizador confirmar):** o ar medieval vem das formas e da construção, não de voltar à paleta do original. Ficam a luz clara de manhã, a curva AgX, as cores vivas, o prado e o código de cor dos telhados de barro e de ardósia da D68 (doc 12; os telhados mudaram depois, na D72). Substitui partes da D68 e do doc 12: os caixilhos e beirados brancos, os vidros com o céu, as portas e portadas pintadas, o telhado verde-musgo e a pedra aparelhada em todo o lado.
- **Peças comuns (29.1, `BuildingModels`, `TextureLibrary`).** Mudam os 25 edifícios de uma vez:
  - janelas pequenas e sem vidro, escuras por dentro (castanho quente, não preto), com moldura, lintel, peitoril e mainel de carvalho velho, e portadas de tábuas abertas, com ferragens;
  - portas de tábuas ao alto, com dobradiças de ferro e argola, numa moldura de madeira;
  - nas paredes de pedra (capela, câmara, casa de pedra, hospital, ferreiro), portas e janelas de volta perfeita, com aduelas e peitoril de pedra aparelhada;
  - a capela tem vitrais: vidro azul, rubi, ouro e verde em chumbo;
  - beirados das empenas, molduras e enxaimel em carvalho escuro, em vez de branco;
  - pedra tosca (`Surface.Rubble`, nova camada no fim da lista): pedras arredondadas de tamanhos diferentes, em cinzentos e ocres quentes, com argamassa de cal mais clara. Nos socos, nas chaminés, nos muros e nas paredes de pedra comuns; a pedra aparelhada fica nos cunhais, nos arcos e na câmara;
  - chaminés de pedra tosca, mais largas em baixo, com uma laje sobre duas pedras;
  - enxaimel denso nos edifícios de reboco com vigas: prumos a cada 0,42, travessa a meia altura, escoras nos painéis dos cantos, cruz de Santo André nas paredes compridas e prumos pela empena acima. É desenhado no fim, quando já se sabe onde estão as portas e janelas, e nenhuma viga as atravessa.
- **Edifícios (29.2).**
  - Casas de madeira: duas das três variantes com colmo, mais inclinado; a terceira, de enxaimel sob telha de barro. Em vez do alpendre com postes, uma pala sobre mãos-francesas.
  - Celeiro de dízimo: tábuas sobre um soco alto de pedra tosca, colmo íngreme, portas de tábuas com travessas e escora (antes um celeiro à americana, com molduras brancas, portas em X e telhado verde).
  - Capela românica: nave de pedra tosca com contrafortes, janelas de volta perfeita com vitrais, torre com cordões de pedra, frestas no campanário e porta em arco.
  - Câmara: sem as colunas e o frontão (neoclássicos); a porta passa para a torre, em arco, com degraus, e a torre ganha cordões e janelas.
  - Taberna e pensão: rés-do-chão de pedra tosca e andar de enxaimel saliente sobre a rua (0,26), com vigas à vista e escoras curvas nos cantos. Mesa de cavaletes em vez da mesa de piquenique.
  - Escola de enxaimel; hospital, ferreiro e casa de pedra em pedra tosca; posto de comércio de enxaimel; muro do cemitério de pedra tosca.
  - Telhados: o verde-musgo sai (celeiro de colmo, posto de comércio de tijolo, alfaiate de barro claro); a ardósia fica um pouco menos azul.
  - As fotografias de arte passam a ter a câmara e a escola (`arte-camara`, `arte-escola`), postas só no fim, para não mudar as outras.
- **Pessoas (29.3, `tools/art/figures.py`, `person.gdshader`, `PersonLook`).**
  - Homens: túnica até acima do joelho, meias-calças na cor da segunda peça, sapatos baixos de cano virado, bolsa ao cinto. Um aspeto com capuz com cauda e cabeção; o outro com chapéu de palha e barba.
  - O capuz tem uma tinta própria (parte 0,85 no alfa da cor): a cor de outra família, desbotada nos idosos. É o costume da época, e dá mais cor à multidão.
  - Mulheres: coifa de linho sobre o carrapito, com o cabelo à vista à frente e dos lados (com avental); ou véu até aos ombros e touca à volta do pescoço e do queixo, sem cabelo à vista. Cinto de couro.
  - Cores das roupas: tintas da época e lã crua (garança, pastel-dos-tintureiros, lírio-dos-tintureiros, castanho-avermelhado, cinzento e pardo). Oito famílias, que se distinguem.
  - As articulações da D70 não mudaram: as alturas da anca, do joelho, do ombro, do cotovelo e do pulso, as marcas dos membros e as mãos (as ferramentas continuam na mão).
- **O fogo** continua a nascer nos telhados e nas aberturas: os telhados registam as cumeeiras como antes, e cada porta e janela continua marcada como abertura.
- **Imagens do README** refeitas. As fotografias de arte desta passagem saíram a 2560×1018 (a janela não ficou com a altura pedida); as do README e as comparações foram cortadas à proporção de antes.
- **Custo** (`tools/bench-render.sh 2560x1440 --crowd`, 300 aldeões; versão anterior e nova alternadas, duas corridas cada): 0,15 a 0,2 ms a mais por fotograma (cerca de 1,5 %): 11,7 → 11,9 ms de perto, 13,4 → 13,55 ms de longe e 15,4 → 15,55 ms no zoom máximo; percentil 99 igual dentro da variação. Mais 5 % de triângulos de perto (6,55 → 6,86 milhões: enxaimel, aduelas, portadas e capuzes); as mesmas chamadas de desenho e a mesma memória alocada. As malhas continuam a ser feitas uma vez, no arranque.
- **Limites:** o capuz e a touca rodam com a cabeça e o cabeção com o tronco, por isso o pescoço dobra um pouco quando olham para o lado; as janelas escuras não têm profundidade de verdade; as pessoas dos nómadas à porta da câmara também mudaram de roupa, mas continuam paradas.

### D72 — Telhados medievais (tarefa 29.4)

- **Pedido do utilizador**, depois da D71: "os telhados atuais não são medievais. Melhora". A D71 tinha guardado de propósito o código de cor dos telhados da D68 (telha de canudo cor de brasa e ardósia azul); é essa parte que muda. A telha de canudo é mediterrânica e mais tardia, e com aquelas cores parecia um bairro de hoje.
- **O material diz o que o edifício é, em vez da cor** (doc 12): colmo velho nas casas de madeira, no celeiro e nos abrigos de trabalho; telha de barro feita à mão nas casas de enxaimel e de pedra e no comércio; lajes de pedra nos edifícios públicos e nos ofícios; tabuinhas de carvalho nas cabanas da floresta, nas torres e no poço. Os quatro distinguem-se de longe pela textura e pela forma.
- **Texturas (`TextureLibrary`).** Duas camadas novas no fim da lista, `StoneSlates` e `Shingles`, e duas refeitas:
  - telha (`Tiles`): pequena e lisa, em fiadas desencontradas, cada uma no seu tom e no seu calor, uma em sete mais queimada, com a borda de baixo irregular e uma sombra funda debaixo de cada fiada. Continua quase neutra, e a cor do edifício dá-lhe o tom: três vermelhos gastos (ferrugem, tijolo, barro claro) em vez de cor de brasa, tijolo vivo e barro alaranjado;
  - lajes de pedra: grandes, de bordos irregulares, em cinzento-acastanhado, com manchas de líquen amarelo e cinzento-claro;
  - tabuinhas: estreitas, desencontradas ao acaso, cada uma entre o castanho e o cinzento-prata, com o veio a descer;
  - colmo: palha comprida penteada pela encosta abaixo, cor de mel a ficar cinzenta por manchas, em camadas de bordo irregular e pouco marcado (antes: dourado vivo, aparado em quatro fiadas certas).
- **Musgo e sujidade (`model.gdshader`).** Nas camadas de telhado (colmo, telha, lajes, tabuinhas), acima de 1,2 de altura e nas faces viradas para cima, manchas largas mais escuras e esverdeadas, pela posição no mundo: cada telhado é diferente e a textura deixa de se ver a repetir nos telhados grandes. Um ruído a mais por pixel, só nessas faces.
- **Forma do colmo (`Roof`, `ThatchEdges`, `ModelBuilder.Plate`).**
  - Mais grosso (0,32 em vez de 0,2), com rolos de palha nos beirados, nas empenas e nas arestas da meia-água, em vez de arestas a direito e de tábuas de empena.
  - Meia-água: o cimo de cada empena (42 % da altura do telhado) é recolhido num pequeno telhado inclinado. A parede da empena acaba onde a meia-água lhe passa por cima; a janela da empena das casas de madeira e a porta do palheiro do celeiro ficam abaixo. A trave da roldana do celeiro desceu para 3,62.
  - Cumeeira recortada: uma faixa de palha levantada sobre o cimo dos dois lados, com a borda de baixo cortada em bicos, e um rolo ao longo do cume.
  - O enxaimel das empenas acaba onde acaba a parede (não há hoje nenhum edifício de colmo com enxaimel, mas fica certo se houver).
- **Telha:** telhas de cumeeira de meia-cana em vez da viga direita.
- **O fogo** continua a nascer no telhado: a cumeeira registada para as chamas é a que se desenha, já encurtada pela meia-água, por isso nenhuma chama fica no ar sobre as empenas. A altura da cumeeira e a do beirado não mudaram de fórmula.
- **Custo** (`tools/bench-render.sh 2560x1440 --crowd`, 300 aldeões; versão anterior e nova alternadas, duas corridas cada): 0,37 ms a mais por fotograma de perto (11,3 → 11,65 ms, cerca de 3 %: o musgo é um ruído a mais em cada pixel de telhado, e de perto os telhados enchem o ecrã), 0,2 ms a meia distância (10,8 → 11,0), 0,1 ms de longe (13,05 → 13,2) e no zoom máximo (15,0 → 15,1); percentil 99 igual dentro da variação. Mais 0,9 % de triângulos de perto (6,86 → 6,91 milhões: rolos e cumeeiras do colmo), uma chamada de desenho a mais (387 → 388) e a mesma memória alocada. O arranque demora mais 0,1 s a gerar as duas texturas novas.
- **Limites:** o colmo não tem trapeiras nem acompanha as chaminés (a chaminé atravessa-o); a meia-água só existe no colmo; as telhas, as lajes e as tabuinhas continuam a ser só textura (sem relevo na silhueta), a não ser a cumeeira.

### D73 — Destinos a que se chega (Fase 30)

- **Problemas:** os dos testes de jogo de 16 de dezembro (doc 13). A maior parte tinha a mesma raiz: um destino era escolhido pela distância em linha reta e só depois, ou nunca, se perguntava se havia caminho.
- **A porta é uma célula a que se chega** (`BuildingStore.AccessCell`): só conta uma célula da mesma região de quem pergunta, e -1 quer dizer "não se chega lá". Para pôr uma coisa junto de um edifício, sem ir a pé, usa-se `NearestFreeCell`.
- **Regra para o futuro:** qualquer procura de um edifício para onde alguém vá andar filtra por `AccessCell(edifício, célula) >= 0` **antes** de ficar com os mais próximos. O resultado de `FindStock`, `FindStorage` e `FindStockOfCategory` pode ser -1 mesmo havendo stock na aldeia.
- **Devoluções** (demolições, obras canceladas, carga de quem morre): primeiro um armazém deste lado, depois a carroça se estiver deste lado, e só sem nenhum dos dois um armazém fora de alcance, para os bens não se perderem.
- **Emparedados:** quando um edifício sólido fica pronto, quem está no terreno sai para a maior região à volta, e quem estava ligado a ele e ficou num bolso com menos de 256 células sai também. Um edifício que corta o mapa em duas partes grandes não move ninguém. Os ids de região mudam a cada reconstrução: nunca se guardam.
- **Locais de trabalho fora de alcance** não recebem trabalhadores e perdem os que tinham. O motivo `StopReason.OutOfReach` calcula-se ao perguntar, sem estado; o painel diz porquê e o mapa mostra o ícone de "falta quem trabalhe" (um ícone próprio fica por fazer).
- **Caches por tick e ordens:** o que é calculado "uma vez por tick" não vai na gravação. Se sobrevivesse até às ordens aplicadas depois do tick, o jogo vivo decidia com um valor antigo e o carregado com um novo. `VillagerSystem.ForgetTickCaches` esquece-as todas no início de cada tick e antes e depois de cada ordem. **Uma cache nova por tick entra nessa função.**
- **Sem estado novo** nem mudança do formato da gravação (versão 37). Os orçamentos ficam iguais (300 aldeões: 63 µs por tick).
- **Sementes:** só o teste do posto de comércio do bot mudou de semente (2 → 28), com os mesmos critérios.

### D74 — Linux (Fase 31)

- **Pedido:** issue #2 do repositório. Jogar em Linux x86_64 sem mudar nada no macOS nem no Windows. Como compilar e jogar: doc 14.
- **Exportação** (`tools/export-linux.sh`, preset "Linux", só x86_64): executável, `.pck` e a pasta do .NET, num `.tar.gz` para o executável manter a permissão de execução. Corre no Mac ou no Linux e pede os modelos de exportação de Linux do Godot 4.7.2 .NET.
- **Scripts:** os de `tools/` passam a correr em Linux; o caminho do Godot vem de `GODOT` ou de um comando `godot-mono`/`godot` no PATH. No macOS nada muda.
- **Letras:** Noto Sans e Noto Serif (as da maior parte das distribuições), depois DejaVu Sans e DejaVu Serif, depois as genéricas do sistema. Ficam no fim das listas, por isso o macOS e o Windows não mudam.
- **Gravações:** `~/.local/share/Emberfold/saves`, a pasta que o Godot dá a `user://` com `custom_user_dir_name` (segue `XDG_DATA_HOME`). Sem alterações no código.
- **Renderizador e som:** sem alterações. Os valores por omissão do Godot em Linux são Vulkan e PulseAudio (servido também pelo PipeWire), com ALSA como recurso.

## 4. Orçamentos de desempenho

Medidos neste Mac (Apple M4, 10 núcleos, 24 GB, ecrã a 120 Hz), a 6 de dezembro de 2026.
`tools/test.sh` falha se algum orçamento da simulação for excedido.

### Simulação (`src/Sim.Bench`)

| Medição | Valor atual | Orçamento |
|---|---|---|
| Gerar mapa 512×512 | 55 ms | 400 ms |
| Tick médio, mundo sem aldeões | 4,6 µs | 20 µs |
| Pior tick | 0,5 ms | 2 ms |
| Um ano de jogo (36 000 ticks) | 166 ms | 800 ms |
| Memória alocada por ano de jogo | 1 KB | 64 KB |
| Hash do estado | 1,5 ms | 10 ms |
| Gravar: cópia no fio do jogo | 0,1 ms | 2 ms |
| Gravar: escrita em segundo plano | 24 ms (1,1 MB) | 100 ms (2 MB) |
| Carregar jogo | 3,8 ms | 100 ms |
| Carregar dados (a frio, com compilação) | 124 ms | 150 ms (era 100 até à tarefa 14.3 e 120 até à 21.9) |
| Mapa de conectividade | 1,8 ms | 20 ms |
| Caminho curto (até 60 células), médio | 67 µs | 150 µs |
| Caminho longo (mapa inteiro), médio | 0,7 ms | 8 ms |
| **300 aldeões a trabalhar (com casas, comida e lenha): tick médio** | 82 µs | 300 µs |
| 300 aldeões: pior tick | 1,2 ms | 8 ms |
| 300 aldeões: memória alocada, 1.º ano (buffers a crescer) | 446 KB | 512 KB |
| **300 aldeões: memória alocada, 2.º ano** | **2 KB** | 64 KB |
| 300 aldeões: mortos em 2 anos (a aldeia tem de viver) | 2 | 6 |
| 300 aldeões: cópia para gravar | 1,6 ms | 4 ms |
| Pensões (12, com 60 famílias): uma manhã de atribuição de casas | 0,21 ms | 3 ms |
| Pensões: memória por manhã | 4 B | 64 B |
| Felicidade de 300 aldeões: um dia | 0,08 ms | 3 ms |
| Felicidade: memória por dia | 0 B | 0 B |
| Surto: contágio de 30 doentes entre 300 | 0,14 ms | 2 ms |
| Surto: memória por ronda | 0 B | 0 B |
| Mercado com 20 vendedores: tick médio da aldeia | 9 µs | 300 µs |
| Mercadores (10 postos): um dia | 0,3 µs | 100 µs |
| Mercadores: memória por dia | 0,2 B | 0,5 B |
| Escola com 20 alunos (100 aldeões): tick médio | 7 µs | 300 µs |
| Nómadas: um dia | < 0,1 µs | 50 µs |
| Nómadas: memória por dia | 0 B | 0,5 B |
| Nómadas: aceitar um grupo (14 pessoas) | 0,3 ms | 2 ms |
| Fogo numa casa com 60 aldeões perto (até 50 a combatê-lo): tick médio | 13 µs | 300 µs |
| Fogo na floresta (90×90 árvores): pior tick | 0,1 ms | 2 ms |
| Tornado na aldeia: tick médio | 13 µs | 300 µs |
| Ícones: estado de todos os edifícios (300 aldeões, 58 edifícios; 4 vezes por segundo) | 3,4 µs | 2 ms |
| Ícones: memória por varredura | 0 B | 0 B |

No fim da Fase 4, com 300 aldeões, casas, celeiros e veados (`tools/bench-render.sh 2560x1440 --crowd`): 110 a 120 FPS, 7 a 15 KB/s alocados; o tick dentro do jogo custa 0,2 a 1,3 ms (cache fria entre fotogramas; a otimizar na tarefa 7.11). Com 300 aldeões a trabalhar no ecrã: 112 a 120 FPS no fim da Fase 2; 115 a 207 FPS no fim da Fase 3 (nesta execução a janela já não estava limitada a 120 Hz, por isso os números acima de 120 dependem do ecrã onde a janela abre). 4 a 9 KB/s de memória alocada. Dentro do jogo o tick custa 128 µs quando corre seguido e 0,2 a 0,8 ms quando corre isolado entre fotogramas (cache fria).

### Renderização no fim da Fase 7 (`tools/bench-render.sh 2560x1440 --crowd`, 300 aldeões)

Com a arte da D20, o som, as animações de trabalho e o relógio a 20 ticks por segundo.

| Vista | FPS | p99 (ms) | Triângulos | Chamadas de desenho | Simulação por tick dentro do jogo |
|---|---|---|---|---|---|
| Perto | 84 | 16,7 | 6,0 M | 240 | 1,2 ms |
| Médio | 80 | 15,6 | 4,0 M | 332 | 0,9 ms |
| Longe | 72 | 16,8 | 4,5 M | 670 | 0,5 ms |
| Zoom máximo | 61 | 19,3 | 3,9 M | 882 | 0,6 ms |
| Zoom máximo a 10× | 61 | 19,8 | 4,1 M | 877 | 0,5 ms |

- Todas as vistas ficam acima dos 60 FPS. O limite é o GPU (o CPU prepara o desenho em 0,6 a 1,2 ms). 8 a 21 KB/s alocados.
- A simulação custa 190 µs por tick quando corre seguida dentro do jogo (80 µs no `Sim.Bench`) e 0,5 a 1,2 ms quando corre isolada entre fotogramas (cache fria). A 1× são 20 ticks por segundo (menos de 0,5 ms por fotograma); a 10× são 200 (cerca de 2 ms por fotograma). Cabe no orçamento; correr a simulação noutro fio fica como melhoria futura.

### Renderização no fim da Fase 1 (`tools/bench-render.sh`, 2560×1440, Metal)

Medido no fim da Fase 1, com os shaders de estações, água animada e ramos nas árvores.

| Vista | FPS | FPS a 2× a resolução (5120×2880) | Triângulos | Chamadas de desenho |
|---|---|---|---|---|
| Perto | 120 | 57 | 0,45 M | 82 |
| Médio | 120 | 51 | 1,08 M | 211 |
| Longe | 120 | 49 | 0,91 M | 568 |
| Zoom máximo | 113 | 45 | 1,18 M | 790 |
| Zoom máximo a 10× | 114 | — | 1,18 M | 790 |

- Os 120 FPS são o limite do ecrã (sincronização vertical). Para ver a margem real, `tools/bench-render.sh 2560x1440 --render-scale=2` desenha o 3D com o dobro da resolução. Isso põe o GPU como limite: a 1440p o GPU gasta cerca de 4,5 a 5,5 ms por fotograma.
- O zoom máximo desceu de 120 para cerca de 113 FPS na Fase 1 (mais triângulos dos ramos e shaders novos). Fica para a passagem de desempenho (7.11).
- Tempo de CPU a preparar o desenho: 0,1 a 1,1 ms por fotograma.
- Memória alocada em regime normal: 0 a 8 KB/s.
- Custo de um tick dentro do jogo: 5 a 22 µs, contra 4,6 µs no `Sim.Bench`. A diferença vem de a cache do processador estar fria entre fotogramas e da medição em si, não de falta de otimização: desde a Fase 1, `Directory.Build.props` otimiza também a build Debug que o Godot usa.
- Construir as vistas de um mapa novo: terreno 90 ms, árvores 30 a 40 ms, textura de dados 5 ms.

### Metas para o MVP completo

| Meta | Valor |
|---|---|
| Fotogramas por segundo, 300 aldeões, zoom máximo | 60 no mínimo |
| Tick médio com 300 aldeões | 0,5 ms no máximo |
| Jogo a 10× sem abrandar (100 ticks por segundo) | 50 ms de simulação por segundo no máximo |
| Alocações por tick em regime normal | zero |

`SimRunner` protege a taxa de fotogramas: se a simulação gastar mais de 8 ms num fotograma, o jogo abranda em vez de congelar, e o HUD mostra "LIMITADA".

## 5. Como trabalhar no projeto

| Tarefa | Comando |
|---|---|
| Verificar tudo (compilar, testes, orçamentos) | `tools/test.sh` |
| Jogar | `tools/run.sh` (abre o menu; `--play` salta-o; opções: `--seed=42 --climate=harsh --style=mountains --difficulty=hard`) |
| Medir a renderização e fotografar as estações | `tools/bench-render.sh` (opcional: `3024x1964`, `--render-scale=2`) |
| Testar a interface (menus, câmara, gravar, carregar) | `tools/ui-tour.sh` (termina com `TOUR ok`; capturas em `out/`) |

As ferramentas automáticas usam `--saves=out/saves` e nunca tocam nas gravações reais.
| Abrir o editor do Godot | `tools/editor.sh` |
| Só os testes | `dotnet test src/Sim.Tests -c Release` |
| Só as medições | `dotnet run -c Release --project src/Sim.Bench` |

Controlos no jogo: WASD ou setas para mover, botão direito para arrastar o mapa, Q/E ou botão do meio para rodar, scroll ou pinça para zoom, Espaço para pausa, 1 a 4 para a velocidade, clique esquerdo para ver uma célula, O para mudar a sobreposição, G para a grelha, F3 para o painel de depuração, F5/F9 para gravar e carregar, Esc para o menu.

### Definição de "feito"
Uma tarefa só está concluída quando:
1. `tools/test.sh` passa (compilação sem avisos, testes, orçamentos);
2. o que é novo na Sim tem testes, incluindo um de determinismo se houver estado novo;
3. o estado novo entra em `ComputeStateHash` e em `SaveGame` (com a versão do formato incrementada);
4. se mexeu na renderização, `tools/bench-render.sh` foi corrido, as capturas revistas e os números registados;
5. se mexeu na interface, `tools/ui-tour.sh` termina com `TOUR ok`;
6. a documentação afetada foi atualizada.

## 6. Ferramentas instaladas

- Godot 4.7.2 (versão .NET), em `/Applications/Godot_mono.app`, instalado com Homebrew.
- .NET SDK 10.0.403 (Homebrew). Todos os projetos usam `net10.0`.
- Renderer: Forward+ sobre Metal 4.0 (confirmado no arranque: `Metal 4.0 - Forward+ - Apple M4`).

## 7. Limitações conhecidas e registo de alterações

- **Documentação do Godot:** a quota do Context7 esgotou-se. A referência das classes do Godot 4.7.2 está localmente em `GodotSharp.xml` (dentro da app) e pode ser gerada com `Godot --doctool`. As chamadas são confirmadas por compilação e execução.
- **Exportação (tarefa 7.12):** feita (D54).
- **Rio sem travessia:** o rio divide o mapa em duas regiões e as pontes estão fora do MVP. Ver questão em aberto no plano.
- **Florestas a crescer:** no mapa de teste, as árvores aumentam cerca de 17% em 3 anos. Aceitável por agora; será afinado quando houver lenhadores.
- **Tempo de GPU:** o Metal não devolve o tempo de GPU pela API de medição do Godot. Usamos FPS, tempo de CPU e triângulos.

| Data | Alteração |
|---|---|
| 2026-12-06 | Versão inicial: fundações implementadas. |
| 2026-12-06 | Fase 1: dados em `src/Game/data`, gravação v2 com registo de comandos e escrita em segundo plano, decisões D13 (shaders) e D14 (aplicação e interface), novos números de desempenho. |
| 2026-12-06 | Fase 2: aldeões, edifícios, tarefas, `PathService` e `CoarseGraph` (D7, D15), gravação v3, medição com 300 aldeões. |
| 2026-12-06 | Fase 3: construção, construtores, estradas e pontes (D16), custos de movimento 20/17, gravação v4. |
| 2026-12-06 | Fase 4: necessidades, casas, morte, locais de trabalho, ferramentas, recolector, veados e caçador, bot de referência (D17), gravação v5. A carroça passa a receber bens quando nenhum armazém pode. A memória do 1.º ano da multidão está perto do orçamento (446 de 512 KB). |
| 2026-12-06 | Fase 5: campos, geada, solo e pousio, neve, florestador, população de veados, capacidade das florestas, campos no ecrã (D18), gravação v6. Calibrações: lenha a 25-30 por casa por inverno (como o original), neve até -20%. |
| 2026-12-06 | Fase 6: idades, casais e nascimentos, crianças e idosos, competências pela prática, condições iniciais por dificuldade (D19), gravação v7. |
| 2026-12-06 | Passagem de arte (D20): modelos e texturas gerados em código; pessoas e veados no Blender por script. |
| 2026-12-06 | Fase 7: estatísticas, painéis, raios de trabalho, ajuda, opções, som, animações de trabalho, testes de derrota e de compatibilidade (D21), gravação v8, ano de 30 minutos. |
| 2026-12-06 | Fase 8: pesca, oito culturas, dieta por grupos, pomares, gado e estrume (D22), gravações v9 a v13. |
| 2026-12-06 | Fase 11: o jogo em pt-PT e EN (D25), mercado, posto de comércio, mercadores, sementes, gado e encomendas (D26), gravações v22 e v23. |
| 2026-12-06 | Fase 12: escola e escolaridade, câmara, histórico por idade e stock, nómadas (D27), gravações v24 a v26. |
| 2026-12-06 | Fase 13: opção de desastres, fogo e combate, tornado, pragas e doença do gado (D29), gravações v27 a v29. |
| 2026-12-06 | Fase 10: felicidade, poço, capela, taberna, cemitério, ervanário, doenças e hospital, indicadores (D24), gravações v17 a v21. |
| 2026-12-06 | Fase 9: pedreira e mina, carvão e aço, casacos e alfaiate, casa de pedra e pensão, estrada de pedra e túnel (D23), gravações v14 a v16. |
| 2026-12-06 | Tarefa 13.4: desastres na interface, opção no jogo novo, percurso de interface com desastres e capturas (D30). |
| 2026-12-07 | Tarefa 14.1: tamanhos de mapa, lagos, afluentes, posto só em água larga, ponto de partida com floresta, limites dos testes do bot revistos (D31). Gerar o mapa grande: 39 ms. |
| 2026-12-07 | Tarefa 14.2: segunda passagem de arte e som: funil do tornado, chamas e fumo, pastos doentes, sons de fogo, tornado e alarme (D32). O `--size` do bench passa a `--window`. |
| 2026-12-07 | Tarefa 14.3: conquistas, 26 objetivos opcionais do original, verificação mensal, gravação v30 (estado das conquistas), janela, perfil do jogador, aviso e registo (D33). |
| 2026-12-08 | Orçamento de "Carregar dados" sobe de 120 para 150 ms: as exigências, a árvore de competências e os pares em `config.jsonc` (com os seus tipos novos no leitor de JSON) puseram a carga a frio em 120 a 128 ms (antes 107 a 118). Só acontece uma vez, ao abrir o jogo. |
| 2026-12-07 | Orçamento de "Carregar dados" sobe de 100 para 120 ms: a lista de conquistas em `config.jsonc` pôs a primeira carga, a frio e com a compilação do leitor de JSON, entre 100 e 104 ms (antes 94 a 95). Só acontece uma vez, ao abrir o jogo. |
| 2026-12-07 | Tarefa 14.4: comida perecível, opção no jogo novo, gravação v31 (D34). Fase 14 concluída. |
| 2026-12-07 | Tarefa 15.1: varrição do bot em 120 aldeias, florestador e travões de lenha no bot, pais que não abandonam filhos pequenos para casar (D35). Colapsos em 8 anos: 13 → 6. |
| 2026-12-07 | Tarefa 15.2: contágio das doenças de 15–60% para 3–30% (33 → 10 infetados por surto, 539 → 155 mortes em 120 aldeias de 8 anos), comer ao lume, seeds de cinco testes escolhidas de novo (D36). Fase 15 concluída. |
| 2026-12-07 | Tarefa 15.3: árvores adultas em cerca de 3 anos em vez de 4,5 (D37). |
| 2026-12-07 | Tarefa 16.1: três níveis de dificuldade com regras de consumo e de surtos, dois jogadores de referência, teste de dificuldade (D38). |
| 2026-12-07 | Tarefa 16.2: descrição dos níveis no ecrã de jogo novo (D39). |
| 2026-12-07 | Tarefas 17.1 e 17.2: três anos sem desastres e reconstrução do que o fogo e o tornado destroem, gravação v32 (D40). |
| 2026-12-07 | Tarefas 17.3 e 17.4: ajuda atualizada, San Francisco e Iowan Old Style, tamanhos, painéis, botões, abas e cursores novos (D41). Fase 17 concluída. |
| 2026-12-07 | Tarefa 18.1: fim dos aldeões parados a replanear (D42); seed do teste do posto de comércio escolhida de novo (14 → 7). |
| 2026-12-07 | Tarefa 18.2: bugs pequenos da campanha (D43). |
| 2026-12-07 | Tarefa 18.3: aviso anual do solo, linha no painel do campo e dicas na ajuda (D44). |
| 2026-12-07 | Tarefa 18.4: bots com ferreiro e pousio, contrato de dificuldade a 12 anos (D45). |
| 2026-12-07 | Tarefa 18.5: frequência dos desastres por nível (a 100%) e medições do clima rigoroso (D46). |
| 2026-12-07 | Tarefa 19.1: erros de interface, textos e gravação rápida da campanha (D47). |
| 2026-12-07 | Tarefa 19.2: refeição a caminho do lume e recolha de comida presa (D48). |
| 2026-12-08 | Fase 23: o jogo passa a exportar também para Windows (D65). Substitui o "só para Mac" de D41 e D54. |
| 2026-12-10 | O jogo passa a chamar-se Emberfold; novo ícone (D62). |
| 2026-12-12 | Tarefas 22.1 a 22.4: botão direito como Esc, seleção de objetos inteiros (D63), barras da pessoa e visão geral da aldeia (D64). |
| 2026-12-13 | Fase 24 (D66): quem não tem onde pôr a carga deixa de ficar preso, motivo de paragem, ícones de estado e opção de tamanho, avisos; orçamento novo para a varredura dos ícones. Sem mudança da gravação. |
| 2026-12-13 | Fase 25 (D67): ícones de estado próprios, ferramentas nas mãos e gestos de cada ofício, lascas no golpe, marcação de recolha nova. Sem mudança da gravação. |
| 2026-12-13 | Fase 26 (D68, doc 12): identidade visual própria: luz de manhã com curva AgX, telhados de barro, ardósia e colmo dourado com cor por tipo de edifício, paredes claras, portas e janelas pintadas, prado verde, árvores mais vivas, caminhos de areia. Sem mudança da gravação. |
| 2026-12-13 | Fase 27 (D69): o edifício a arder carboniza, acende as janelas e perde o telhado; chamas à medida de cada edifício, a alastrar e pelas janelas, em duas formas e com ritmo próprio; faíscas, fumo negro, clarão no chão; árvores a arder na copa. Sem mudança da gravação. |
| 2026-12-14 | Fase 28 (D70): aldeões com joelhos, cotovelos e pulsos; andar ligado ao chão percorrido, cargas nas mãos, parados que respiram, transições; gestos de trabalho refeitos. Sem mudança da gravação. |
| 2026-12-14 | Fase 29 (D71): aspeto medieval. Janelas sem vidro com portadas de tábua, portas de tábuas, arcos de pedra, carvalho em vez de branco, pedra tosca, enxaimel denso, celeiro de dízimo, capela românica com vitrais, câmara sem colunas, andares salientes; capuz, coifa, véu e touca, túnica, meias-calças e cores de tintas da época. Sem mudança da gravação. |
| 2026-12-14 | Tarefa 29.4 (D72): telhados medievais. Telha de barro feita à mão, lajes de pedra com líquenes, tabuinhas de carvalho e colmo velho em vez da telha de canudo cor de brasa e da ardósia azul; colmo grosso com beirados arredondados, meia-água e cumeeira recortada; musgo e sujidade por manchas. Sem mudança da gravação. |
| 2026-12-17 | Fase 30 (D73): correções dos testes de jogo. Só destinos a que se chega a pé, ninguém emparedado por uma obra, locais de trabalho fora de alcance sem trabalhadores, caches por tick esquecidas antes das ordens. Sem mudança da gravação. |
| 2026-12-18 | Fase 31 (D74): o jogo passa a exportar também para Linux. |
