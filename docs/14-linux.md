# 14 — Linux

> Estado: preparado a 13 de dezembro de 2026 (Fase 31, decisão D74 do doc 05). Exportado num Ubuntu 24.04 x86_64 e num Bluefin 45 (Fedora Silverblue), e jogado neste último (ver abaixo).

## Jogar

Requisitos: uma distribuição Linux de 64 bits (x86_64) com glibc 2.28 ou mais recente (por exemplo Ubuntu 20.04, Debian 10, Fedora 29 ou mais novas) e uma placa gráfica com Vulkan, com os controladores atualizados. Não é preciso instalar o .NET nem o Godot.

1. Criar o pacote, no Mac ou no próprio Linux:

```bash
tools/export-linux.sh
```

2. Copiar `build/Emberfold-linux-x86_64.tar.gz` para o Linux e extrair:

```bash
tar -xzf Emberfold-linux-x86_64.tar.gz
```

3. Abrir `Emberfold/Emberfold.x86_64`. O executável, o `.pck` e a pasta `data_Emberfold_linuxbsd_x86_64` têm de ficar juntos.

O pacote é um `.tar.gz` e não um `.zip` para o executável manter a permissão de execução. Se a perder, `chmod +x Emberfold/Emberfold.x86_64`.

## Gravações

| Sistema | Pasta |
|---|---|
| macOS | `~/Library/Application Support/Emberfold/saves` |
| Windows | `%APPDATA%\Emberfold\saves` |
| Linux | `~/.local/share/Emberfold/saves` (ou `$XDG_DATA_HOME/Emberfold/saves`) |

O formato é o mesmo nos três sistemas: basta copiar os ficheiros `.b2save`. As definições (`settings.cfg`, na pasta acima de `saves`) são de cada computador.

## Compilar no próprio Linux

Instalar o [.NET SDK 10](https://learn.microsoft.com/dotnet/core/install/linux) (pacote `dotnet-sdk-10.0` no Ubuntu e no Fedora), o [Godot 4.7.2 versão .NET](https://godotengine.org/download/archive/4.7.2-stable/), o Git e o zsh. Os scripts de `tools/` usam o zsh e funcionam em Linux; o Godot não tem um sítio fixo, por isso indica-se o caminho em `GODOT`:

```bash
export GODOT=~/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64
```

```bash
tools/test.sh
```

```bash
tools/run.sh
```

Para `tools/export-linux.sh`, os modelos de exportação de Linux (`linux_release.x86_64`) ficam em `~/.local/share/godot/export_templates/4.7.2.stable.mono/`.

Os orçamentos foram medidos num Apple M4; noutra máquina podem falhar sem haver erro no código.

## Diferenças em relação ao macOS

- **Letras:** Noto Sans no texto e Noto Serif nos títulos; DejaVu Sans e DejaVu Serif se faltarem; senão, as letras sem serifa e com serifa do sistema (fontconfig). Todas têm os símbolos `▶ ◀ ‖ ✓ ◆ ○ ↑ ↓ −`.
- **Som:** o Godot usa o PulseAudio (que o PipeWire também serve) e recorre ao ALSA. Sem alterações no código.
- **Renderizador:** Vulkan, como em Windows; o Godot recorre a OpenGL se falhar, e aí os shaders podem ficar diferentes.

## Confirmado numa máquina Linux

A 13 de dezembro de 2026, num Framework 13 com Bluefin 45 (Fedora Silverblue), AMD Radeon 780M e GNOME em Wayland:

- Vulkan 1.4 (RADV), Forward+. A janela corre por XWayland, como é o normal do Godot 4.7.
- Som pelo PulseAudio do PipeWire.
- Noto Sans no texto, serifada nos títulos, símbolos certos e nenhum texto cortado.
- Listas e caixas das opções com o rato, ecrã inteiro ligado e desligado.
- Gravar, sair, voltar a abrir e carregar.

## O que ainda falta confirmar

- Placas NVIDIA e Intel, X11 puro e escalas do ecrã acima de 100%.
- Abrir uma gravação vinda do Mac.
- `tools/ui-tour.sh` num ambiente de trabalho a sério: em duas corridas falharam verificações do rato diferentes de cada vez (provavelmente o rato verdadeiro ou o foco da janela a interferir); a partida jogada à mão não teve problemas.
