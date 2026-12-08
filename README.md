# Banished 2

City builder de sobrevivência inspirado no *Banished* (Shining Rock Software, 2014). Para uso pessoal, em macOS; em Windows, ver [docs/10-windows.md](docs/10-windows.md).

## Começar

Requisitos: macOS em Apple Silicon, [Homebrew](https://brew.sh), .NET SDK 10 e Godot 4.7 (.NET).

```bash
brew install dotnet
```

```bash
brew install --cask godot-mono --skip-cask-deps
```

Jogar:

```bash
tools/run.sh
```

Criar a aplicação (`build/Banished2.app`, depois abre-se com duplo clique):

```bash
tools/export.sh
```

Verificar tudo (compilação, testes, desempenho):

```bash
tools/test.sh
```

Controlos: WASD ou setas para mover, Q/E para rodar, scroll para zoom, Espaço para pausa, 1 a 4 para a velocidade.

## Documentação

Ver [docs/README.md](docs/README.md). Os documentos principais são a [arquitetura](docs/05-arquitetura.md) e o [plano](docs/06-plano.md).

## Estado

Fundações concluídas: mapa gerado de 512×512 com rio, montanhas e florestas, estações e clima, ecossistema vivo, gravação, navegação e renderização a 120 FPS. A seguir: Fase 1 do plano.
