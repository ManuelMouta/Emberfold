# 10 — Windows

> Estado: preparado no Mac a 8 de dezembro de 2026 (Fase 23, decisão D65 do doc 05). **Ainda não foi corrido numa máquina Windows.**

## Jogar

Requisitos: Windows 10 ou 11 de 64 bits (x86_64) e uma placa gráfica com Vulkan ou Direct3D 12, com os controladores atualizados. Não é preciso instalar o .NET nem o Godot.

1. No Mac, criar o pacote:

```bash
tools/export-windows.sh
```

2. Copiar `build/Emberfold-windows-x86_64.zip` para o Windows e extrair **tudo**.
3. Abrir `Emberfold\Emberfold.exe`. O `.exe`, o `.pck` e a pasta `data_Emberfold_windows_x86_64` têm de ficar juntos.

O `.exe` não é assinado: o SmartScreen avisa na primeira vez ("Mais informações" → "Executar mesmo assim").

## Gravações

| Sistema | Pasta |
|---|---|
| macOS | `~/Library/Application Support/Emberfold/saves` |
| Windows | `%APPDATA%\Emberfold\saves` |

O formato é o mesmo: basta copiar os ficheiros `.b2save` de uma pasta para a outra. Os dois computadores têm de ter a mesma versão do jogo, ou o destino uma mais recente. As definições (`settings.cfg`, na pasta acima de `saves`) são de cada computador.

Um ficheiro gravado no Mac antes da Fase 23 pode ter no nome um carácter que o Windows não aceita (`< > : " | ? *`): muda-se o nome ao copiar, e o jogo abre-o na mesma.

## Compilar no próprio Windows (opcional)

Só é preciso para mexer no código. Instalar o [.NET SDK 10](https://dotnet.microsoft.com/download), o [Godot 4.7.2 versão .NET](https://godotengine.org/download/windows/) e o Git. Os scripts de `tools/` são para o macOS; em Windows usam-se os comandos abaixo (PowerShell, na pasta do projeto). Ajustar o caminho do Godot.

Compilar, testar e verificar os orçamentos (o que o `tools/test.sh` faz):

```powershell
dotnet build Emberfold.sln -c Release
```

```powershell
dotnet test src/Sim.Tests -c Release --no-build
```

```powershell
dotnet run -c Release --no-build --project src/Sim.Bench -- --check
```

Os orçamentos foram medidos num Apple M4; noutra máquina podem falhar sem haver erro no código.

Jogar a partir do código (o que o `tools/run.sh` faz). A segunda linha só é precisa na primeira vez e depois de mudar ficheiros do jogo:

```powershell
dotnet build src/Game/Emberfold.csproj
```

```powershell
& "C:\Godot\Godot_v4.7.2-stable_mono_win64_console.exe" --headless --path src/Game --import
```

```powershell
& "C:\Godot\Godot_v4.7.2-stable_mono_win64_console.exe" --path src/Game
```

## Confirmar que a simulação é igual nos dois computadores

Correr nos dois, no mesmo commit, e comparar. Só a primeira linha (sistema e processador) pode ser diferente.

```bash
dotnet run -c Release --project src/Sim.Bench -- --fingerprint
```

No Mac, a 8 de dezembro de 2026, as corridas em ARM64 e em x64 (com Rosetta) deram os mesmos 28 valores: mapas novos, seis anos de jogo em três climas e a gravação de referência v37 carregada e continuada. A CI corre esta impressão digital em Linux, Windows e macOS em cada pull request: as linhas têm de ser iguais nos três sistemas.

## Relatar um teste no Windows

Jogar a versão exportada não precisa de instalar nada. Para o relatório, criar um issue novo com o modelo "Windows test report" (issue #1) e preencher a lista à medida que se confirma cada ponto.

Quem tiver o repositório clonado pode correr, no PowerShell a partir da raiz do projeto:

```powershell
powershell -ExecutionPolicy Bypass -File tools\check-windows.ps1
```

O script demora alguns minutos (compila em Release, corre os testes e a impressão digital) e deixa tudo em `windows-check.txt`: versão do Windows, placa gráfica e controlador, tamanho e escala do ecrã, commit do jogo e as saídas. Cola-se o conteúdo desse ficheiro no relatório. Sem o .NET SDK o script limita-se à recolha de dados do computador e diz o que ficou por correr.

O passeio da interface também corre no Windows (é o que `tools/ui-tour.sh` faz no Mac) e imprime três linhas pensadas para este relatório: `TOUR|platform` (sistema, controlador de renderização e adaptador gráfico, controlador de som, tamanho da janela e do ecrã e escala), `TOUR|fonts` (os glifos dos símbolos e das letras acentuadas que faltarem nas fontes, se faltarem) e `TOUR|fullscreen` (ecrã inteiro ligado e desligado). No Windows:

```powershell
& "C:\Godot\Godot_v4.7.2-stable_mono_win64_console.exe" --path src/Game -- --ui-tour --out=out --saves=out/saves --settings=out/tour-settings.cfg
```

## O que ainda falta confirmar numa máquina Windows

- O jogo arranca e desenha como no Mac (Vulkan; o Godot recorre a Direct3D 12 ou a OpenGL se falhar, e em OpenGL os shaders podem ficar diferentes). Por confirmar à vista, com o controlador e o adaptador que `TOUR|platform` imprime.
- Som. Por confirmar de ouvido; o passeio confirma que o som chega ao misturador (`TOUR|sound`).
- Letras: Segoe UI no texto e Georgia nos títulos. Os glifos são confirmados por `TOUR|fonts`; ver à vista (nas capturas do passeio) se nada fica cortado e se aparecem os símbolos `▶ ◀ ‖ ✓ ◆ ○ ↑ ↓ −`.
- Rato e teclado. Num trackpad, o Windows pode tratar o deslizar com dois dedos como scroll (zoom) em vez de mover o mapa; o botão direito arrasta o mapa em qualquer caso. Os eventos sintéticos são confirmados pelo passeio; os gestos reais só no hardware.
- Ecrã inteiro e escalas do ecrã (125%, 150%). `TOUR|fullscreen` liga e desliga o ecrã inteiro; as escalas confirmam-se à vista.
- Gravar, sair, voltar a carregar e abrir uma gravação vinda do Mac. O passeio grava e carrega a sua própria gravação; a cópia do Mac fica por confirmar.
- Os testes, os orçamentos e a impressão digital num processador x64 verdadeiro. Testes e impressão digital correm na CI também em Windows; os orçamentos continuam só no Mac de desenvolvimento; a impressão digital numa máquina Windows real continua por comparar.
