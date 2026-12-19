# Emberfold

City builder de sobrevivência inspirado no Banished, para macOS (Apple Silicon), Windows x86_64 (`docs/10-windows.md`) e Linux x86_64 (`docs/14-linux.md`). Desenvolvido em macOS. Código aberto (MIT).
Godot 4.7.2 (.NET) + C# (`net10.0`). O utilizador fala português de Portugal (conversa); o repositório (código, comentários, docs) é em inglês.

## Ler primeiro

- `docs/05-arquitetura.md`: decisões, regras e orçamentos de desempenho. **Obrigatório antes de mexer no código.**
- `docs/06-plano.md`: plano por fases e tarefas. Trabalhar pela ordem do plano e citar o identificador da tarefa.
- `docs/04-ambito-mvp.md`: o que entra e não entra no MVP.
- `docs/01-mecanicas-banished.md`: referência do jogo original, com números.

## Comandos

- `tools/test.sh`: compila (avisos são erros), corre os testes e verifica os orçamentos. Correr antes de dar algo por feito.
- `tools/run.sh [--seed=N --climate=mild|fair|harsh --style=valleys|mountains]`: joga.
- `tools/export.sh`: cria `build/Emberfold.app`.
- `tools/export-windows.sh`: cria `build/windows/Emberfold/` e o `.zip` para Windows.
- `tools/export-linux.sh`: cria `build/linux/Emberfold/` e o `.tar.gz` para Linux (no Mac ou em Linux; em Linux, `GODOT` aponta para o Godot).
- `tools/bench-render.sh [LARGURAxALTURA] [--render-scale=2]`: mede a renderização e fotografa as estações e sobreposições em `out/`.
- `tools/art-shots.sh [LARGURAxALTURA]`: fotografa a aldeia de teste para rever a arte (`out/bench-arte-*.png`).
- `tools/anim-shots.sh [NOME]`: fotografa e filma os movimentos das pessoas, num palco e no jogo (`out/anim/NOME/`), para rever a animação.
- `tools/build-models.sh`: refaz os modelos das pessoas e dos animais (veado, vaca, ovelha, galinha) com o Blender (`tools/art/figures.py` → `src/Game/models/*.mdl`); só depois de mudar o script.
- `tools/ui-tour.sh`: percorre menus, opções, ajuda, painéis e estatísticas, grava e carrega; tem de terminar com `TOUR ok`.
- `tools/editor.sh`: abre o editor do Godot com o ambiente certo.

## Regras que não se quebram

1. `src/Sim` nunca referencia o Godot. Todas as regras do jogo vivem lá; `src/Game` só mostra e envia comandos.
2. A simulação é determinística: sem `System.Random`, sem relógio real, sem iterar `Dictionary`/`HashSet` onde a ordem conte. Aleatoriedade só por `Rng.ForStream`.
3. A interface altera o jogo apenas por `Simulation.Commands`.
4. Estado novo entra em `ComputeStateHash` e em `SaveGame` (incrementar `SaveGame.Version`), com teste de determinismo. Antes de mudar o formato, gravar a referência da versão atual (`CompatibilityTests`).
5. Valores de equilíbrio e conteúdo vão para `src/Game/data/*.jsonc`, não para o código.
6. Caminhos críticos (por tick ou por fotograma): sem LINQ e sem alocações. No Godot, usar `StringName` em cache (nunca `string`) para parâmetros de shader e ações.
7. Comandos novos: número fixo em `CommandType`, com `WriteBody`/`ReadBody` e teste de repetição.
10. Entidades: arrays por campo com `SlotAllocator`; percorrer por ordem de posição; validar sempre o estado quando uma ação corre (o mundo muda entre a decisão e a execução). Orçamentos de trabalho por tick contam operações, nunca tempo.
8. Código, comentários e documentação em inglês (os docs antigos ainda em português vão sendo traduzidos; o doc 05 já está). O jogo existe em pt-PT e EN: textos da interface em `src/Game/locale/*.jsonc` (lidos por `UI/Texts*.cs`), nomes dos dados nas duas línguas nos ficheiros de dados. Nada de texto escrito no código fora desses sítios.
9. Nos registos de `Data/Definitions.cs`: campos `required` usam `init`, os opcionais usam `set` (o gerador de JSON perde os valores por omissão de campos `init`).

## Notas práticas

- O Godot corre sempre a build Debug do C#. `Directory.Build.props` ativa as otimizações em Debug para todos os projetos (incluindo a simulação que o jogo carrega).
- `tools/bench-render.sh` e `tools/ui-tour.sh` usam `--saves=out/saves`: nunca tocam nas gravações reais do jogador.
- Depois de mudar C# do jogo: `dotnet build src/Game/Emberfold.csproj` (os scripts em `tools/` já o fazem).
- Para ver o resultado sem interação: `tools/bench-render.sh` e `tools/ui-tour.sh`, e ler `out/*.png`.
- Referência da API do Godot (sem internet): `/Applications/Godot_mono.app/Contents/Resources/GodotSharp/Api/Release/GodotSharp.xml`.
- Git: commits pequenos, um por tarefa do plano. Não fazer push sem pedido.
