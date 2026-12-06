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
Banished 2/
├── Banished2.sln            Solução com os quatro projetos
├── Directory.Build.props    Regras de compilação comuns (avisos são erros)
├── global.json              Versão do .NET SDK
├── CLAUDE.md                Instruções para sessões de desenvolvimento com IA
├── data/                    Conteúdo do jogo em JSON (recursos, edifícios, climas…)
├── docs/                    Documentação (este ficheiro, plano, pesquisa)
├── tools/                   Scripts: test.sh, run.sh, bench-render.sh, editor.sh
└── src/
    ├── Sim/                 Simulação (sem dependências)
    │   ├── Core/            Rng, hashing, ruído
    │   ├── World/           WorldGrid, gerador de mapa
    │   ├── Time/            Calendário
    │   ├── Climate/         Tempo atmosférico
    │   ├── Ecology/         Florestas e arbustos
    │   ├── Navigation/      Conectividade e A*
    │   ├── Data/            Definições e carregamento dos JSON
    │   ├── Simulation.cs    Estado completo e passo de simulação
    │   ├── Commands.cs      Comandos do jogador e eventos
    │   └── SaveGame.cs      Gravar e carregar
    ├── Sim.Tests/           Testes automáticos (xUnit)
    ├── Sim.Bench/           Medições de desempenho com orçamentos
    └── Game/                Projeto Godot
        ├── project.godot
        ├── Main.tscn        Única cena; o resto é criado em código
        └── scripts/         Main, SimRunner, TerrainView, FeatureView, CameraRig, Hud…
```

## 3. Decisões de arquitetura

### D1 — Simulação determinística de passo fixo
- A Sim avança em passos ("ticks") de duração fixa: 10 por segundo a velocidade 1×. As velocidades 2×, 5× e 10× correm mais ticks por fotograma.
- A mesma seed e os mesmos comandos dão sempre exatamente o mesmo jogo.
- **Porquê:** torna os bugs reproduzíveis, permite testes automáticos da economia e deixa a gravação ser verificada por hash.
- **Regras que isto impõe:**
  - proibido `System.Random`, `DateTime.Now` e qualquer dependência do tempo real dentro da Sim;
  - cada sistema tem o seu próprio gerador aleatório (`Rng.ForStream`), para que mexer num sistema não altere os outros;
  - nunca iterar sobre `Dictionary` ou `HashSet` quando a ordem influencia o resultado;
  - os sistemas correm numa ordem fixa, escrita em `Simulation.Tick()`.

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
- Recursos, edifícios, climas, dificuldades e constantes de equilíbrio vivem em `data/*.json`.
- `GameData.Load` verifica todas as referências cruzadas e rejeita campos mal escritos. Um erro nos dados falha ao arrancar, com uma mensagem que lista todos os problemas.
- **Porquê:** o autor do Banished arrependeu-se de ter tipos de recurso e profissões no código (ver doc 02, secção 7). Aqui, acrescentar um recurso ou edifício não deve exigir C#.
- **Nota técnica:** nos registos de dados, só os campos `required` usam `init`. Os opcionais usam `set`, porque o gerador de código do `System.Text.Json` perde os valores por omissão dos campos `init`. Há um teste que protege isto.

### D7 — Navegação em duas camadas
- `NavMap` calcula o custo de cada célula a partir do terreno e do elemento natural, sem cópia do mapa. Mantém também um mapa de conectividade (regiões ligadas), que responde a "existe caminho?" em tempo constante.
- `PathFinder` é um A* de 8 direções, sem cortar esquinas, com custos inteiros e memória reutilizada (zero lixo por pesquisa).
- **Por fazer (Fase 2):** grafo grosseiro por chunks para estimar distâncias a pé nas decisões dos aldeões, e orçamento de pesquisas por tick.

### D8 — Gravação binária versionada com verificação
- Cabeçalho (assinatura, versão, hash do estado) seguido do corpo comprimido com zlib.
- Grava o mapa completo e não apenas a seed, para que gravações antigas sobrevivam a mudanças no gerador.
- Ao carregar, o hash é recalculado. Se não coincidir, o ficheiro é rejeitado.

### D9 — Apresentação criada em código
- Existe uma única cena (`Main.tscn`). Terreno, árvores, câmara, luz e interface são criados em C#.
- **Porquê:** tudo fica em ficheiros de texto fáceis de rever, comparar e gerar. Cenas feitas à mão no editor só entram quando houver arte que o justifique.

### D10 — Renderização por instâncias e por chunks
- Terreno: uma malha por chunk (33×33 vértices), com a cor por vértice.
- Elementos naturais: um `MultiMesh` por chunk e por tipo, desenhado numa única chamada. Só é reconstruído quando a versão do chunk muda, no máximo 24 chunks por fotograma.
- Variação visual (rotação, escala, tom) derivada de um hash da célula. Não é guardada.
- **Detalhe à distância:** como a câmara olha sempre para baixo, tudo no ecrã está a uma distância parecida. Um único interruptor global troca as árvores por modelos simplificados acima de 120 m de distância da câmara. Reduziu o pior caso de 2,7 para 0,9 milhões de triângulos.
- **Sombras:** o alcance das sombras acompanha o zoom (de 60 a 420 m).

### D11 — Câmara como no original
- Olha sempre para um ponto do chão e nunca mostra o horizonte. A inclinação vai de 38° (perto) a 66° (longe).
- **Porquê:** foi esta restrição que tornou o Banished viável (doc 02, lição 11). Dispensa paisagem distante e permite o interruptor global de detalhe.

### D12 — Convenções de código
- Código e comentários em inglês. Documentação e textos do jogo em português de Portugal.
- Avisos do compilador são erros. `Nullable` ativo. Estilo definido em `.editorconfig`.
- Nos caminhos críticos (tudo o que corre por tick ou por fotograma): sem LINQ, sem alocações, sem `foreach` sobre interfaces.
- Um ficheiro por conceito. Comentários explicam o porquê, não o quê.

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
| Gravar jogo | 24 ms (1,1 MB) | 100 ms (2 MB) |
| Carregar jogo | 3,8 ms | 100 ms |
| Mapa de conectividade | 1,8 ms | 20 ms |
| Caminho curto (até 60 células), médio | 67 µs | 150 µs |
| Caminho longo (mapa inteiro), médio | 0,7 ms | 8 ms |

### Renderização (`tools/bench-render.sh`, 2560×1440, Metal)

| Vista | FPS | Triângulos | Chamadas de desenho |
|---|---|---|---|
| Perto | 120 | 0,33 M | 77 |
| Médio | 120 | 0,80 M | 186 |
| Longe | 120 | 0,71 M | 493 |
| Zoom máximo | 120 | 0,92 M | 681 |
| Zoom máximo a 10× | 120 | 0,92 M | 681 |

Os 120 FPS são o limite do ecrã (sincronização vertical). O tempo de CPU gasto a preparar o desenho ficou entre 0,7 e 1,3 ms por fotograma.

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
| Jogar | `tools/run.sh` (opções: `--seed=42 --climate=harsh --style=mountains`) |
| Medir a renderização | `tools/bench-render.sh` (opcional: `3024x1964`) |
| Abrir o editor do Godot | `tools/editor.sh` |
| Só os testes | `dotnet test src/Sim.Tests -c Release` |
| Só as medições | `dotnet run -c Release --project src/Sim.Bench` |

Controlos no jogo: WASD ou setas para mover, Q/E para rodar, scroll ou gesto de pinça para zoom, Espaço para pausa, 1 a 4 para a velocidade.

### Definição de "feito"
Uma tarefa só está concluída quando:
1. `tools/test.sh` passa (compilação sem avisos, testes, orçamentos);
2. o que é novo na Sim tem testes, incluindo um de determinismo se houver estado novo;
3. o estado novo entra em `ComputeStateHash` e em `SaveGame` (com a versão do formato incrementada);
4. se mexeu na renderização, `tools/bench-render.sh` foi corrido e os números registados;
5. a documentação afetada foi atualizada.

## 6. Ferramentas instaladas

- Godot 4.7.2 (versão .NET), em `/Applications/Godot_mono.app`, instalado com Homebrew.
- .NET SDK 10.0.403 (Homebrew). Todos os projetos usam `net10.0`.
- Renderer: Forward+ sobre Metal 4.0 (confirmado no arranque: `Metal 4.0 - Forward+ - Apple M4`).

## 7. Limitações conhecidas e registo de alterações

- **Documentação do Godot não consultada pelo Context7:** a quota mensal do serviço esgotou-se. As chamadas à API do Godot foram validadas pela compilação e por execução real, não pela documentação.
- **Dados em desenvolvimento:** o jogo lê `data/` da raiz do repositório. Para exportar uma `.app` é preciso empacotar estes ficheiros (tarefa 1.10 do plano).
- **Rio sem travessia:** o rio divide o mapa em duas regiões e as pontes estão fora do MVP. Ver questão em aberto no plano.
- **Florestas a crescer:** no mapa de teste, as árvores aumentam cerca de 17% em 3 anos. Aceitável por agora; será afinado quando houver lenhadores.
- **Tempo de GPU:** o Metal não devolve o tempo de GPU pela API de medição do Godot. Usamos FPS, tempo de CPU e triângulos.

| Data | Alteração |
|---|---|
| 2026-12-06 | Versão inicial: fundações implementadas. |
