# Avaliação de tecnologia para o Banished 2 (só macOS)

> Data da análise: 6 de dezembro de 2026
> Máquina de desenvolvimento verificada: Apple Silicon (arm64), macOS 27.0.1, Xcode 27.0. Godot, Rust/Cargo e .NET ainda não estão instalados.

## 1. O que o jogo exige da tecnologia

Um city-builder ao estilo Banished tem um perfil técnico muito específico. Exige pouco em gráficos de ponta e muito em simulação:

| Requisito | Porque importa | Peso |
|---|---|---|
| Simulação de centenas de agentes com necessidades, tarefas e caminhos | É o coração do jogo (aldeões, animais, mercadores) | Muito alto |
| Grelha de terreno grande com pathfinding (no Banished um mapa grande tem cerca de 250 000 nós, com mais de 30 000 entidades; ver doc 02) | Movimento, construção e logística | Muito alto |
| Milhares de objetos estáticos (árvores, pedras, campos): cerca de 8000 visíveis com zoom máximo no original | Exige *instancing* na renderização | Alto |
| Estações do ano, neve e crescimento de culturas | Mudanças visuais globais (shaders) | Médio |
| Interface densa (painéis, tabelas, gráficos, menus de construção) | Um city-builder vive na UI | Alto |
| Gravação e carregamento fiáveis, simulação determinística | Partidas longas, depuração e testes | Alto |
| Dados declarativos (edifícios e recursos definidos em ficheiros) | Equilíbrio do jogo e futuros mods | Alto |
| Exportar e assinar uma app macOS (.app, notarização) | Distribuição (Steam ou direta) | Médio |
| **Desenvolvimento assistido por IA** (este projeto é feito com o Claude Code) | O código e as cenas têm de ser texto legível, testável a partir da linha de comandos | Muito alto |

O último ponto pesa muito na escolha. Um motor cujo trabalho acontece sobretudo em ficheiros de texto e na linha de comandos, e menos num editor gráfico, permite que a IA faça muito mais do trabalho de forma fiável.

## 2. Candidatos avaliados

### A. Godot 4.7 (GDScript + C#) — **recomendado**

- **Estado atual:** o Godot 4.7 estável saiu a 18 de junho de 2026 e já teve as versões de manutenção 4.7.1 e 4.7.2. Desde o Godot 4.4 (março de 2025) existe um driver **Metal nativo** para Apple Silicon, que substituiu o MoltenVK (Vulkan traduzido para Metal) e é igual ou mais rápido. Inclui também upscaling MetalFX.
- **Licença:** MIT. Sem royalties nem taxas, e sem risco de mudanças de preço como as que a Unity teve em 2023.
- **Prós para este jogo:**
  - Cenas (`.tscn`) e recursos (`.tres`) são ficheiros de texto, ótimos para a IA editar e para comparar versões no git.
  - `MultiMeshInstance3D` resolve milhares de árvores e pedras com uma única chamada de desenho. Há ainda Terrain3D (plugin), shaders próprios para estações e neve, e um sistema de UI completo (Control, Container, Theme, Tree, ItemList, gráficos).
  - Pode correr sem interface (`--headless`), o que permite testes automáticos e simulações aceleradas na linha de comandos.
  - O **C# (.NET 8+)** dá desempenho próximo do nativo para o núcleo da simulação. O GDScript fica para a cola de UI e cenas. Se for preciso, a GDExtension em C++ ou Rust serve para pontos críticos.
  - Exportação para macOS com assinatura e notarização integradas no editor.
- **Contras:**
  - O GDScript é lento para simulação pesada, pelo que o núcleo deve ser escrito em C# desde o início.
  - O editor gráfico continua útil para algum trabalho visual (iluminação, materiais), que é feito por ti e não pela IA.
  - Comunidade mais pequena do que a da Unity em ferramentas de city-builder prontas.

### B. Unity 6

- **Licença:** a Unity Personal é gratuita até 200 000 USD de receitas e financiamento, com o splash screen opcional no Unity 6. A Pro custa cerca de 2 310 USD por ano e por lugar (aumento de 5% em janeiro de 2026).
- **Prós:** motor maduro e o maior ecossistema de assets, como terrain tools, ferramentas de UI e pathfinding (A* Pathfinding Project). O DOTS/ECS escala para dezenas de milhares de agentes. O C# é rápido. Metal nativo há muitos anos.
- **Contras para este projeto:**
  - Os ficheiros de cena e prefab são YAML grande com GUIDs, difícil para a IA editar sem partir referências. Na prática o trabalho fica preso ao editor.
  - É um motor proprietário, com histórico de mudanças de política comercial.
  - O editor é pesado e os tempos de compilação e reimportação são maiores.
  - O DOTS acrescenta muita complexidade que um Banished (centenas, não dezenas de milhares, de agentes) não precisa.

### C. Swift + RealityKit / Metal (100% nativo Apple)

- **Estado:** na WWDC 2025 a Apple fez *soft-deprecation* do SceneKit e aponta o **RealityKit** como motor 3D moderno (ECS, macOS, iOS, visionOS e tvOS). O SpriteKit (2D) não foi descontinuado. O Metal 4 está disponível para quem quiser um renderer próprio. O Xcode 27 já está instalado.
- **Prós:** máximo desempenho e integração com o macOS (SwiftUI para menus, Game Center, controlos, MetalFX). Código 100% texto e Swift, que a IA domina bem. Sem dependências de terceiros.
- **Contras:**
  - O RealityKit foi pensado para AR e cenas pequenas, não para um RTS isométrico com terreno enorme e milhares de objetos. Faltam terreno, LOD automático, ferramentas de nível e UI de jogo.
  - Com Metal puro é preciso construir um motor de raiz (terreno, sombras, instancing, picking, UI, áudio, ferramentas). Foi o que o Luke Hodorowicz fez em C++: cerca de 3 anos a uma pessoa, incluindo o motor, com 3,3 MB de código. O próprio aconselha "multiply your time estimate by 3".
  - Ecossistema de jogos em Swift pequeno, com poucas bibliotecas e exemplos.

### D. Bevy 0.20 (Rust)

- **Estado:** a versão 0.20 saiu a 8 de outubro de 2026 (shaders WESL, melhorias de rendering e UI). Ainda não chegou à 1.0, e as versões trazem alterações incompatíveis a cada 3 a 4 meses.
- **Prós:** ECS de alto desempenho, ideal para simulação. Tudo é código, perfeito para a IA. Metal via wgpu.
- **Contras:** sem editor visual maduro, UI de jogo ainda imatura (crítico num city-builder) e API instável, que obriga a migrações frequentes. O Rust tem compilação lenta e uma curva de aprendizagem grande. A Cargo e o Rust não estão instalados.

### E. C++ com motor próprio (como o original)

- Fiel ao espírito do Banished e com controlo total, mas é o caminho mais longo. Só faz sentido se o objetivo for aprender a fazer motores, não terminar o jogo.

### F. Unreal Engine 5

- Excessivo para este estilo visual. Editor muito pesado, projetos de muitos GB e Blueprints binários pouco amigos da IA. O suporte de desenvolvimento em macOS é de segunda linha. Descartado.

## 3. Matriz de decisão

Pontuação de 1 (mau) a 5 (excelente), ponderada pelos requisitos da secção 1.

| Critério (peso) | Godot 4.7 + C# | Unity 6 | Swift + RealityKit/Metal | Bevy 0.20 | C++ próprio |
|---|---|---|---|---|---|
| Desempenho de simulação (3) | 4 | 5 | 5 | 5 | 5 |
| Renderização de terreno e milhares de objetos (2) | 4 | 5 | 2 | 4 | 3 |
| UI densa de city-builder (3) | 4 | 4 | 4 (SwiftUI sobreposto) | 2 | 1 |
| Amigável para desenvolvimento por IA (3) | 5 | 2 | 4 | 5 | 4 |
| Velocidade até ter um protótipo jogável (3) | 5 | 4 | 2 | 3 | 1 |
| Integração e qualidade em macOS (2) | 4 | 4 | 5 | 4 | 4 |
| Custo, licença e risco comercial (1) | 5 | 3 | 5 | 5 | 5 |
| Estabilidade da plataforma (1) | 4 | 4 | 3 | 2 | 5 |
| **Total ponderado (máx. 90)** | **80** | **69** | **63** | **67** | **52** |

## 4. Recomendação

**Godot 4.7 com C# para o núcleo da simulação e GDScript/C# para apresentação e UI.**

> **Atualização (6 de dezembro de 2026):** a recomendação foi aceite e as fundações estão implementadas. A estrutura real do código e as decisões finais estão em [05-arquitetura.md](05-arquitetura.md); o esquema abaixo é a proposta original.

Arquitetura proposta, inspirada na separação que o próprio Banished usa entre simulação e renderização:

```
banished2/
├── sim/                 # Biblioteca C# pura (sem dependências do Godot)
│   ├── World/           # Grelha de terreno, ocupação de células, recursos naturais
│   ├── Agents/          # Aldeões, necessidades, máquina de estados de tarefas
│   ├── Jobs/            # Profissões, atribuição de trabalho, prioridades
│   ├── Economy/         # Inventários, armazéns, mercados, comércio
│   ├── Pathfinding/     # A* hierárquico sobre a grelha + custos de estrada
│   ├── Seasons/         # Calendário, temperatura, crescimento de culturas
│   └── Save/            # Serialização determinística
├── sim.tests/           # Testes xUnit: correr anos de jogo sem gráficos
├── data/                # Definições de edifícios, recursos e profissões (JSON/TOML)
└── game/                # Projeto Godot: câmara, terreno, MultiMesh, UI, input, áudio
```

Princípios (vários vêm diretamente das lições do autor do Banished, ver doc 02, secção 7):
0. **Manter as simplificações que tornaram o Banished viável:** tudo em grelha, câmara que olha sempre para baixo sem horizonte (sem LOD e com uma só shadow map), população na ordem das centenas. Foi ao abandonar estas simplificações que o jogo seguinte do autor ficou anos por terminar.
1. **Simulação de passo fixo e determinística** (por exemplo 10 a 20 ticks por segundo de jogo, com velocidades 1×/2×/5×/10×), independente da taxa de fotogramas. O Godot só lê o estado e interpola.
2. **Dados fora do código:** cada edifício, recurso e profissão é definido num ficheiro, tal como os `.rsc` do Banished. Facilita o equilíbrio do jogo e um futuro suporte de mods.
3. **Testes automáticos sem gráficos:** a IA pode validar a economia (por exemplo, "uma aldeia de 5 famílias sobrevive ao 1.º inverno") com `dotnet test`, sem abrir o jogo.
4. **Renderização por instâncias:** árvores, pedras, culturas e aldeões em `MultiMeshInstance3D` agrupados por *chunks* do mapa.
5. **Pathfinding em duas camadas, como no original:** um mapa de conectividade por flood fill responde em O(1) a "existe caminho?", um grafo grosseiro por blocos estima distâncias a pé para as decisões, e o A* fino corre numa thread própria.
6. **IA por pesos de utilidade** (necessidades com pesos) em vez de máquinas de estados hierárquicas, e **profissões, recursos e tipos de item sempre em dados**, nunca no código. O autor do Banished arrependeu-se explicitamente de ter feito o contrário.

### Ferramentas a instalar quando avançarmos

- Godot 4.7.x **versão .NET** (macOS universal)
- .NET SDK 8 ou superior
- (opcional) Blender para modelos low-poly e Terrain3D para o terreno

### Quando escolher outra opção

- **Unity 6:** se preferires trabalhar sobretudo num editor visual e quiseres comprar assets prontos (terreno, UI, pathfinding).
- **Swift + Metal:** se o objetivo principal for aprender a programação gráfica da Apple e o prazo não importar.

## Fontes

- [Godot 4.4 dev 1: backend Metal (Stuart Carnie, GH-88199)](https://godotengine.org/article/dev-snapshot-godot-4-4-dev-1/)
- [Godot 4.4 release](https://godotengine.org/releases/4.4)
- [CG Channel: Godot 4.4 usa Metal nativamente](https://www.cgchannel.com/2025/03/5-key-features-for-cg-artists-in-godot-4-4)
- [Godot 4.7 release](https://godotengine.org/releases/4.7/) · [Phoronix: Godot 4.7 lançado](https://phoronix.com/news/godot-4.7-released) · [Godot 4.7.1](https://godotengine.org/article/maintenance-release-godot-4-7-1/)
- [Unity: alterações de planos e preços](https://unity.com/products/pricing-updates)
- [WWDC25 sessão 288: Bringing your SceneKit projects to RealityKit](https://developer.apple.com/videos/play/wwdc2025/288/)
- [Apple: SceneKit soft-deprecated, sem data de remoção](https://developer.apple.com/forums/thread/795520) · [SpriteKit continua suportado](https://developer.apple.com/forums/thread/830810)
- [Bevy 0.20](https://bevy.org/news/bevy-0-20/) · [Bevy 0.19](https://bevy.org/news/bevy-0-19/)
