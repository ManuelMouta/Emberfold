# 02 — Tecnologia original do Banished

> Data da pesquisa: 6 de dezembro de 2026

## Como foi feita a investigação

- **Fonte principal:** o devlog da Shining Rock Software. Li-o na íntegra através da API REST do WordPress do site (`/wp-json/wp/v2/posts`). São 142 posts, de 16/05/2011 a 17/04/2022, e o último é "Code Rot". Cito os URLs canónicos de cada post.
- **Fontes secundárias lidas:**
  - a página de Mods/Mod Kit em shiningrocksoftware.com, com o README do kit e o changelog;
  - as páginas About e In Development do site;
  - a Wikipedia;
  - as páginas da Steam e da GOG;
  - artigos na Game Developer/Gamasutra, Gameranx, GameWatcher e GamingOnLinux;
  - a página de compatibilidade da CodeWeavers, apenas através de um resumo de pesquisa.
- **Fontes que não consegui ler** e que por isso não cito como lidas:
  - os artigos da PC Gamer (AMA e entrevista): o fetch devolveu só a navegação do site;
  - a Prima Games/IncGamers: erro 403;
  - não encontrei nenhuma entrevista da Rock Paper Shotgun com o Luke, só notícias citadas na Wikipedia.
- **Legenda:** **[C]** significa confirmado por fonte (com URL). **[I]** significa inferência minha.
- **Nota importante:** o blog vai de 2011 a 2022 e várias afirmações iniciais foram revistas mais tarde. Indico sempre o estado final em que o jogo foi lançado. Mantenho também separado o que é o motor do Banished e o que é o motor do jogo seguinte, desenvolvido depois de 2017.

---

## 1. Motor: próprio ou licenciado, linguagem, equipa, tempo de desenvolvimento, ferramentas

**Motor próprio, escrito de raiz em C++ [C]**
- Q&A de março de 2013: "None, it's my own engine written from scratch using C++." https://shiningrocksoftware.com/2013-03-22-qa/
- Em 2011 escreveu que "The code is all C++, and there is no third party software, other than device SDKs" e que desenhou o motor de forma multiplataforma, embora suportasse só uma plataforma. https://shiningrocksoftware.com/2011-06-01-the-story-so-far/
- Evita bibliotecas de terceiros por princípio (estilos de código misturados, licenças): https://shiningrocksoftware.com/2015-01-03-porting-utf-8/

**Exceções conhecidas de código de terceiros [C]**
- FBX SDK (`libfbxsdk.dll`) para importar modelos: https://shiningrocksoftware.com/game/mods/
- APIs da plataforma: DirectX 9/11, XAudio2.
- Steamworks: Steam Workshop: https://shiningrocksoftware.com/2014-09-26-steam-workshop-beta/
- No port de 2016, um descodificador Ogg Vorbis de domínio público: https://shiningrocksoftware.com/2016-03-30-three-month-update/

**Origem do código [C]**
- O motor começou em janeiro de 2011 para um jogo de zombies ("zAftermath"), abandonado ao fim de cerca de 7 meses.
- O protótipo de Banished foi escrito num mês, em agosto de 2011, sobre esse motor.
- Fontes: https://shiningrocksoftware.com/2012-01-17-where-did-the-last-six-months-go/ e https://shiningrocksoftware.com/2013-07-31-two-years-ago/

**Equipa [C]**
- Uma só pessoa: programação, arte 3D, texturas, animação, som gravado por ele próprio, UI e suporte.
- Exemplos: https://shiningrocksoftware.com/2012-08-27-creating-artwork/, https://shiningrocksoftware.com/2013-09-25-audio/ e https://shiningrocksoftware.com/2014-03-25-post-release-is-a-busy-time/
- Recusou ajuda externa: "I want to finish it myself". https://shiningrocksoftware.com/2013-04-07-qa-ii/
- O desenvolvimento foi em parte financiado pelo Handplane, uma ferramenta de normal maps que criou com um artista: https://shiningrocksoftware.com/2014-03-25-post-release-is-a-busy-time/

**Tempo de desenvolvimento [C]**
- De agosto de 2011 a 18/02/2014, cerca de 2,5 anos só para Banished, ou cerca de 3 anos contando com o motor.
- A data de lançamento e o preço de 19,99 USD estão em https://shiningrocksoftware.com/2014-02-05-questions-and-answers/
- O valor de "mais de 5500 horas" vem de uma AMA e só o encontrei em fontes secundárias: a Wikipedia, que cita a PC Gamer, e excertos de pesquisa. https://en.wikipedia.org/wiki/Banished_(video_game)
- Métricas aos dois anos, em julho de 2013:
  - 3,3 MB de C++ em 915 ficheiros;
  - 1,35 MB de dados de recursos escritos à mão, em 1397 ficheiros;
  - 4002 recursos externos;
  - 694 submissões ao controlo de versões.
  - Conselho dele: "multiply your time estimate by 3". https://shiningrocksoftware.com/2013-07-31-two-years-ago/

**Ferramentas de desenvolvimento [C]**
- Visual Studio 2010. Experimentou o VS2012 e o Windows SDK 8.0 e voltou atrás por causa do PIX e do debug layer do D3D11. https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/
- O mod kit exige o redistribuível do VS2012, pelo que as builds posteriores usam esse runtime [I sobre a mudança de compilador]. https://shiningrocksoftware.com/game/mods/
- PIX para depuração de GPU e profilers de GPU: mesmo post de 2013-05-29.
- 3ds Max para modelação; o FBX é o formato de troca. https://shiningrocksoftware.com/2017-02-06-mega-update/
- Não havia editor de níveis, de objetos nem visualizador de modelos. Todos os dados eram texto, imagens, WAV e modelos, e o "editor" era o próprio IDE.
  - https://shiningrocksoftware.com/2012-11-19-developer-tools-and-iron-mines/
  - https://shiningrocksoftware.com/2013-04-01-tech-stuff/
- Hot-reload de recursos com o jogo a correr: deteta alterações aos ficheiros e recarrega texturas e modelos. https://shiningrocksoftware.com/2012-11-19-developer-tools-and-iron-mines/
- Scripts de build automatizados: obtêm o código do repositório, compilam, constroem os recursos, empacotam e copiam. https://shiningrocksoftware.com/2013-08-05-the-menu/
- Dumps de crash e call stacks enviados pelos testers, mais autosave para recuperar de asserts.
  - https://shiningrocksoftware.com/2013-11-15-adventures-in-debugging/
  - https://shiningrocksoftware.com/2012-06-11-assert-leads-to-autosave/
- Usa controlo de versões, mas o nome do sistema nunca é referido [C/I]. https://shiningrocksoftware.com/2021-05-06-source-control-is-amazing/
- No Linux usou o SlickEdit; no macOS, o Xcode.
  - https://shiningrocksoftware.com/2016-04-09-thoughts-on-linux/
  - https://shiningrocksoftware.com/2015-11-10-osx-progress/

**Infraestrutura de baixo nível própria [C]**
- Alocador de memória próprio, porque o malloc do MSVC2010 era lento. Deu um ganho de desempenho geral e o parsing de dados ficou muito mais rápido. https://shiningrocksoftware.com/2012-11-08-things-you-cant-see/
- Biblioteca de matemática em SSE (intrínsecos SIMD). Em 2015 ganhou uma versão em C++ portável. https://shiningrocksoftware.com/2015-01-16-porting-simd/
- Classe String própria, convertida de UCS-2 para UTF-8 em 2015. https://shiningrocksoftware.com/2015-01-03-porting-utf-8/

---

## 2. Renderização

**APIs [C]**
- **DirectX 9** (Shader Model 2.0) e **DirectX 11**. O caminho DX11 corre em hardware de nível DX10 através de feature levels; o DX9 servia para placas SM2/3 e para o Windows XP.
  - https://shiningrocksoftware.com/2013-09-27-clarification/
  - https://shiningrocksoftware.com/2013-06-04-addendum-to-optimization/
- No início eram executáveis separados (dx9/dx11 × x32/x64). Em setembro de 2013 passaram a **DLLs de vídeo** (`VideoDX9`/`VideoDX11`) atrás de uma interface comum.
  - O motor carrega a DLL que conseguir e usa DX11 por omissão.
  - Dá para trocar de API em pleno jogo, em cerca de 2 segundos, reutilizando o código de recuperação de "device lost".
  - https://shiningrocksoftware.com/2013-09-27-too-many-executables/
- **OpenGL 3.2** foi implementado em 2015 com output idêntico ao do DX9/11: "not as fast as DX11, but faster than DX9". https://shiningrocksoftware.com/2015-05-01-opengl-data-conversion/
  - Ficou no código da versão 1.0.5 mas **não foi incluído na versão para PC**: "OpenGL is now supported (but isn't currently being released with the PC version)". https://shiningrocksoftware.com/2016-05-19-1-0-5/
  - A versão Windows lançada expõe apenas DX9 e DX11 [C].
- Tamanho do código específico de cada API: cerca de 44K (DX9), 65K (DX11) e cerca de 80K (GL). https://shiningrocksoftware.com/2014-07-13-forward-compatiblity/ e https://shiningrocksoftware.com/2015-03-14-porting-opengl-and-shaders/
- Os requisitos mínimos da Steam e da GOG continuam a ser DX9.0c / SM 2.0 e Windows XP SP3 a 8 (a GOG indica Vista a 10). https://store.steampowered.com/app/242920/Banished/ e https://www.gog.com/en/game/banished
  - O abandono do SM2 aconteceu só no motor do jogo seguinte (2017), não em Banished. https://shiningrocksoftware.com/2017-02-06-mega-update/

**Instancing: a técnica central [C]**
- Com o mapa inteiro à vista, havia cerca de 8000 objetos visíveis, ou seja, 16 000 draw calls entre a passagem de sombras e a passagem principal. Em DX9 isso era inviável.
- Em SM2 fez **pseudo-instancing por constantes**, como no skinning: a malha é replicada N vezes em memória com um ID por vértice, até **52 instâncias por draw call**. O pior caso ficou em cerca de 400 draw calls em vez de 16 000.
- O mesmo método foi aplicado a modelos animados, e animações comuns passaram a ser partilhadas entre objetos. https://shiningrocksoftware.com/2012-02-06-optimzation-instancing-and-supporting-older-gpus/
- Testou instancing por stream em SM3: poupava cerca de 100 MB de RAM mas era 10–20% mais lento, porque carregava 72 bytes por vértice em vez de 8 numa passagem de sombras limitada por vértices. Não o lançou.
- Em SM4/DX11 usou `SV_InstanceID` com 128 transformações num cbuffer, sem replicação de dados.
- Benchmarks (i7 920 + GTX 280, 2409 objetos / 817k triângulos): 130 FPS em SM2, 100 em SM3 e 118 em SM4. Numa GeForce 610M de portátil, o DX11 poupou cerca de 10–12 ms por frame. O CPU ficava abaixo de 4 ms em todos os casos.
- Para o DX9, a quantidade de cópias por asset foi ajustada: 52 para árvores e rochas, 2–5 para edifícios. https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/
- **[I]** O limite de 51 ossos por modelo FBX no mod kit (https://shiningrocksoftware.com/game/mods/) parece vir do mesmo orçamento de constantes do SM2.

**Sombras [C]**
- Um único shadow map: 2048 nos testes, com escala configurável e PCF de 5 taps. https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/
- No post de 2019 sobre o jogo seguinte, confirma que Banished usava uma câmara que olha sempre para baixo e "a single shadow map". https://shiningrocksoftware.com/2019-10-01-small-ideas-big-changes/
- Na passagem de sombras o jogo era limitado por vértices, e as personagens também (skinning). https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/

**LOD [C]**
- Banished **não tinha LOD de modelos**. A câmara limitada (sem ver o horizonte, com o ângulo cada vez mais restrito com a altura) limitava o número de objetos e dispensava LOD, céu elaborado e desenho para lá das montanhas. https://shiningrocksoftware.com/2019-10-01-small-ideas-big-changes/

**Terreno [C]**
- Mapas gerados proceduralmente de forma determinística a partir de uma seed, tamanho e tipo de terreno. O tutorial gera o mapa em vez de o guardar. https://shiningrocksoftware.com/2013-11-17-the-trials-of-using-c/
- Lagos escavados e erosão: https://shiningrocksoftware.com/2013-06-28-reflections/
- A cor do terreno é guardada numa textura comprimida.
- O código de renderização do terreno vinha do protótipo e ocupava 28 MB; reescrito, passou a 4,25 MB, com +10 FPS. https://shiningrocksoftware.com/2013-06-03-prototype-code/
- Cada edifício tem uma "decal" de chão: uma imagem projetada no terreno, com um canal alfa que oculta a neve, para mostrar caminhos ou zonas sem acumulação de neve. https://shiningrocksoftware.com/2012-08-27-creating-artwork/

**Árvores e vegetação [C]**
- Modelos low-poly: o tronco e os ramos principais são geometria sólida, os ramos finos são billboards expandidos na GPU.
- Shaders e formatos de modelo próprios tratam da expansão dos billboards e da **remoção das folhas no inverno**.
- Usou texturas de oclusão ambiente feitas à mão por modelo, e não um gerador de árvores. https://shiningrocksoftware.com/2013-05-14-orchards-and-tree-generation/
- Os modelos levam oclusão ambiente pré-calculada (bake). https://shiningrocksoftware.com/2012-08-27-creating-artwork/
- Os shaders têm um slot de textura de neve (`texture2d snow`) no exemplo de SRSL. https://shiningrocksoftware.com/2015-03-30-shading-languages/

**Estações e tempo atmosférico [C]**
- Chuva, neve, nevoeiro e iluminação a variar ao longo do ano: https://shiningrocksoftware.com/2013-06-06-seasonal-effects/
- Sistemas de partículas, usados primeiro para fumo: https://shiningrocksoftware.com/2012-04-09-more-stuff/

**Água [C]**
- Teve de caber em cerca de 50 instruções de pixel shader para manter o SM2. Inclui:
  - escurecimento do terreno conforme a profundidade (um "fake" de scattering);
  - normal map animado a partir de várias texturas, com outras específicas para os rios;
  - refração obtida copiando o frame e distorcendo-o;
  - reflexão real, renderizada numa passagem extra, sem sombras;
  - céu em cubemap, com o céu nublado codificado na metade inferior e misturado conforme a estação e o tempo;
  - um cubemap de "sol + bloom" para simular HDR, porque o renderizador trabalha a 8 bits.
- A qualidade da reflexão é configurável. https://shiningrocksoftware.com/2013-06-28-reflections/

**Outros pormenores de renderização [C]**
- Mipmaps coloridos como ferramenta de diagnóstico para reduzir texturas; poupou 25 MB. https://shiningrocksoftware.com/2013-03-12-optimization-fun-with-mipmaps/
- Texturas compiladas para DXT: https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Robustez:
  - recuperação de `DXGI_ERROR_DEVICE_REMOVED` mantendo em RAM uma cópia de todas as texturas e malhas: https://shiningrocksoftware.com/2013-08-13-hardware-bugs/
  - muitos crashes em drivers DX11 depois do lançamento; o jogo acabou com um launcher e opção de DX9: https://shiningrocksoftware.com/2014-04-11-hardware-compatibility/
  - contornos para crashes iniciais: renomear as DLLs do DX11 ou alterar o registo (`VideoInterface` 0/1): https://shiningrocksoftware.com/2014-02-19-the-morning-after/

**Linguagem de shaders própria (SRSL) [C]**
- Desenvolvida em 2015 para não ter de manter 50–60 shaders em HLSL2/3, HLSL4/5 e GLSL.
- É um compilador completo (parser, verificação semântica, tabela de símbolos) que gera GLSL 3.2 e HLSL 2/3/4/5.
- Trata vertex e pixel shader como um único "program" ligado por streams e não tem variáveis globais. Mais tarde ganhou `inline`/`inout` porque o compilador GLSL do macOS copiava arrays de uniforms passados por valor.
  - https://shiningrocksoftware.com/2015-03-14-porting-opengl-and-shaders/
  - https://shiningrocksoftware.com/2015-03-30-shading-languages/
  - https://shiningrocksoftware.com/2016-06-23-passing-values/
- Entrou no jogo na versão 1.0.5, com materiais em SRSL em vez de HLSL. https://shiningrocksoftware.com/2016-05-19-1-0-5/

**Desempenho e hardware [C]**
- Corre num Pentium 4 com GeForce 6600GT a 20–40 FPS, com definições baixas e 1024×768.
- As placas Intel integradas da época não davam: "definitely requires a dedicated Nvidia or AMD/ATI". https://shiningrocksoftware.com/2013-10-02-old-hardware/
- Memória: 250–350 MB em DX9 em 2013; o DX11 chegou a 74–94 MB em cenas de teste.
  - https://shiningrocksoftware.com/2013-04-07-qa-ii/
  - https://shiningrocksoftware.com/2013-06-03-prototype-code/
- A versão 1.0.5 subiu o limite de memória para 1 GB por causa dos mods; a 1.0.7 trouxe um alocador sem limite fixo.
  - https://shiningrocksoftware.com/2016-05-19-1-0-5/
  - https://shiningrocksoftware.com/2017-02-13-1-0-7-beta/

---

## 3. Arquitetura da simulação

**Entidades por componentes, orientadas a dados [C]**
- Não existe, por exemplo, uma classe "Storage Barn" no código. Há um ficheiro de dados que junta componentes: modelo visual, pathfinding, UI, armazenamento, máquina de estados, efeitos. https://shiningrocksoftware.com/2012-01-20-component-based-game-architecture/
- As entidades são da classe `Game::ComponentEntity`. Um mapa grande pode ter **mais de 30 000** entidades destas; o terreno é praticamente a única coisa que não é uma.
- Remoções e adições são adiadas para o fim da atualização. https://shiningrocksoftware.com/2013-11-15-adventures-in-debugging/
- Cada componente pode ter uma máquina de estados parcial, sobreposta hierarquicamente: construção, recolha, distribuição de trabalho, fogo, doença, destruição. Em retrospetiva, o próprio autor diz que isto foi "a huge source of bugs". https://shiningrocksoftware.com/2018-11-09-game-code-design/
- Problema reconhecido por ele: profissões e sobretudo tipos de matéria-prima estavam codificados em C++. As profissões passaram depois para dados; os tipos de item ficaram em código. https://shiningrocksoftware.com/2018-11-09-game-code-design/

**Como os cidadãos decidem o que fazer: a evolução [C]**
1. **Ações e comportamentos (abril de 2013).** Ações atómicas (`MoveTo`, `PlayAnimation`, `RetrieveFromStorage`, `DepositInventory`…) numa **fila FIFO por agente**. Uma sequência de ações forma um "Behavior". Quando a fila fica vazia, o agente volta a decidir. https://shiningrocksoftware.com/2013-04-19-tech-stuff-2-ai/
2. **Máquinas de estados por fase de vida** (criança, estudante, adulto) com estados "working" e "attain needs". As necessidades eram atendidas por ordem fixa de gravidade (frio, doença, fome, saúde, roupa, ferramentas…). A escolha de trabalho ordenava as tarefas por urgência e distância. Mesmo post.
3. **Estado com que o jogo saiu (julho de 2013).** O autor retirou a máquina de estados de decisão e deu **pesos às necessidades e desejos** conforme saúde, felicidade, fome, etc. Quando há várias opções próximas, o cidadão escolhe ao acaso. Segundo ele, ficou "much less code, easier to maintain". https://shiningrocksoftware.com/2013-07-18-tweaks-changes-and-balance/
4. **Retrospetiva (2018).** A decisão era "a mess", código escrito à mão e frágil. As listas de ações vinham de vários sítios (lista global de trabalho geral, máquinas de estados dos edifícios). Para o jogo seguinte planeou utility AI com behavior trees e mais dados. https://shiningrocksoftware.com/2018-11-09-game-code-design/

**Atribuição de trabalho e heurísticas de distância [C]**
- Problema da "March of Death": em mapas grandes, os trabalhadores sem profissão atravessavam o mapa para uma tarefa e morriam de fome no regresso.
  - Solução: limite de distância que **cresce com a idade da tarefa**, mais um ajuste quando ninguém pega na tarefa.
  - Cidadãos com fome ou frio podem comer em casa à distância, e no inverno andam menos.
  - "Computing a perfect solution of who should do what takes too much CPU time".
  - https://shiningrocksoftware.com/2014-04-25-patch-coming-soon/
  - https://shiningrocksoftware.com/2014-04-30-want-to-help-test/
- A colocação casa–trabalho foi otimizada com uma ferramenta de visualização: https://shiningrocksoftware.com/2013-11-07-why-am-i-doing-more-than-just-fixing-bugs/

**Pathfinding [C]**
- **A\*** sobre uma grelha fina, com custos dinâmicos: estradas baratas, terreno aberto, campos, árvores e rochas caros, água e edifícios intransponíveis. Os veados usam pesos diferentes.
- Estruturas pré-alocadas e uma fila de prioridade numa AVL tree com alocador de tempo constante, o que deu cerca de 20× de ganho.
- **Mapa de acessibilidade por flood fill:** cada região ligada recebe um ID, e a pergunta "consegue ir de A a B?" é uma consulta O(1). O flood fill é refeito quando se coloca um edifício ou uma ponte.
- No total, cerca de 350 linhas de C++. https://shiningrocksoftware.com/2013-04-29-tech-stuff-3-pathfinding/
- **Grafo hierárquico grosseiro:** o mapa é dividido em blocos, separados em regiões ligadas, e um grafo de conectividade é atualizado localmente. A\* sobre esse grafo é 60–100× mais rápido e serve para estimar a **distância a pé**, em vez da distância em linha reta, nas decisões (que casa, que mercado, que trabalho).
  - Há uma cache de curta duração para essas distâncias.
  - Nota: "A large map has about 250,000 nodes". https://shiningrocksoftware.com/2013-11-21-more-bugs-pathfinding-problems/
- **[I]** 250 000 nós sugere uma grelha da ordem de 500×500 no mapa grande, mas o autor nunca indica dimensões.
- Tudo assenta numa grelha: estradas retas, edifícios alinhados. "Everything is on a grid", e mudar isso "would require massive effort". https://shiningrocksoftware.com/2013-04-07-qa-ii/

**Threading [C]**
- Em abril de 2013: "it only uses a single CPU core". https://shiningrocksoftware.com/2013-04-07-qa-ii/
- Depois disso entraram:
  - uma thread de carregamento (o bug de load lento vinha da thread de render a não ceder tempo): https://shiningrocksoftware.com/2013-02-14-slow-load-time/
  - **pathfinding fino numa thread própria** (setembro de 2013): https://shiningrocksoftware.com/2013-09-16-feature-creep/
  - streaming de áudio e I/O de ficheiros em background (changelog da 1.0.2): https://shiningrocksoftware.com/2014-04-30-want-to-help-test/
- Síntese do próprio autor (2018): só o pathfinding fino estava noutra thread. "updating entities, drawing, coarse pathfinding, searching for locations, etc was done sequentially." Escolheu limitar o multithreading para manter tudo simples. https://shiningrocksoftware.com/2018-11-09-game-code-design/
- No caminho do renderizador DX11, o CPU ficava abaixo de 4 ms por frame nas cenas de teste: https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/

**Determinismo [C/I]**
- **Confirmado** apenas para a geração de terreno com seed. Até teve um bug: a ordem de avaliação dos argumentos em C++ mudava o resultado na build Release de 32 bits. https://shiningrocksoftware.com/2013-11-17-the-trials-of-using-c/
- **[I]** Nada indica uma simulação determinística em lockstep. O jogo é single-player e o código "wasn't built with multiplayer in mind". https://shiningrocksoftware.com/2014-02-05-questions-and-answers/

**Gravação e carregamento [C]**
- A serialização é a mesma dos recursos (ver secção 4), com cabeçalho, rodapé e versão por bloco.
- Saves comprimidos com LZ, cerca de 50%: https://shiningrocksoftware.com/2012-11-08-things-you-cant-see/
- Referências entre objetos: cada objeto recebe um ID ao ser escrito, e no carregamento um dicionário traduz IDs antigos para novos endereços. O autor diz que "that was it for my last game". https://shiningrocksoftware.com/2021-01-13-save-and-load/
- Autosave desde 2012: https://shiningrocksoftware.com/2012-06-11-assert-leads-to-autosave/
- O cenário de fundo do menu principal é a última vista do jogador, guardada num ficheiro. https://shiningrocksoftware.com/2013-08-05-the-menu/
- Depois do lançamento:
  - CRC e verificação de truncagem dos saves;
  - escrita num ficheiro temporário seguida de move;
  - os saves passaram a registar os mods ativos.
  - https://shiningrocksoftware.com/2014-04-16-checking-for-corruption/
  - https://shiningrocksoftware.com/2014-04-30-want-to-help-test/
  - https://shiningrocksoftware.com/2014-07-08-development-continues/
- Tempo de carregamento: menos de 2 s depois de corrigir a thread; cerca de 2 s para carregar um save num mapa pequeno na build de produção. https://shiningrocksoftware.com/2013-08-05-the-menu/

**Escala [C]**
- Um achievement exige mais de 200 habitantes com boa saúde durante 10 anos: https://shiningrocksoftware.com/2013-10-10-tutorials-achievements/
- Cerca de 8000 objetos visíveis com zoom máximo: https://shiningrocksoftware.com/2012-02-06-optimzation-instancing-and-supporting-older-gpus/
- Mais de 30 000 entidades num mapa grande: https://shiningrocksoftware.com/2013-11-15-adventures-in-debugging/
- **[I]** Não encontrei um limite de população declarado; a escala prática ronda as centenas de cidadãos.

---

## 4. Pipeline de dados, compilador de recursos e mod kit

**Formato de texto `.rsc` [C]**
- Os recursos são definidos em texto que imita a classe C++. Exemplo: `ImageDescription imageNewGame { SpriteSheet _spriteSheet = "SpriteSheet.rsc"; ... }`.
- Há **herança de dados**: `imageQuitGame : "imageNewGame"` reescreve só alguns campos.
- Os campos em falta são construídos por omissão, e os enums aceitam nomes.
- Uma única função `Serialize(IO::Stream&)` por classe, com as macros `_Field` e `_InternalField`, serve para texto, binário, memória e formato comprimido, e também para reflexão. https://shiningrocksoftware.com/2013-04-01-tech-stuff/
- A herança de dados e a UI a usar a mesma serialização foram introduzidas em 2012. Antes a UI usava XML. https://shiningrocksoftware.com/2012-11-08-things-you-cant-see/
- O mesmo serializador foi reaproveitado para um editor de propriedades automático (pós-Banished): https://shiningrocksoftware.com/2017-02-20-on-creating-tools/

**Compilação e cache [C]**
- Quando o texto muda, o jogo (na build de desenvolvimento) faz o parse e grava uma cache binária.
- Os assets binários são convertidos para formatos prontos para o hardware:
  - shaders compilados;
  - PNG/JPG para DXT;
  - WAV para xWMA (o formato do XAudio2);
  - FBX para formato de vértices pronto para a GPU.
- Compilar tudo leva cerca de 3 minutos; o load leva segundos.
  - https://shiningrocksoftware.com/2013-04-01-tech-stuff/
  - https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Todos os recursos vão para **um único pack** comprimido (cerca de 40% do tamanho), para evitar milhares de aberturas de ficheiros. https://shiningrocksoftware.com/2013-02-14-slow-load-time/
- Os dados em bruto ocupavam cerca de 700 MB; os dados entregues, pouco mais de 100 MB. https://shiningrocksoftware.com/2014-07-13-forward-compatiblity/
- Na 1.0.5 a compilação de dados passou para uma DLL própria (`CompileWin.dll`, substituível por plataforma) e o compilador de shaders para outra. https://shiningrocksoftware.com/2016-05-19-1-0-5/

**Mod kit [C]**
- Apareceu como beta na 1.0.4 (agosto de 2014). O Steam Workshop entrou em beta em setembro de 2014, e a 1.0.4 final saiu em novembro de 2014.
  - https://shiningrocksoftware.com/2014-08-26-mod-kit-beta/
  - https://shiningrocksoftware.com/2014-09-26-steam-workshop-beta/
  - https://shiningrocksoftware.com/2014-11-04-release-1-0-4/
- O kit é a própria ferramenta interna do autor: "pretty much the perfect mod tool". https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Conteúdo (README na página Mods, kit 1.0.7 build 170910): https://shiningrocksoftware.com/game/mods/
  - `Tools-x64/x32.exe`:
    - `/build <recurso>` compila um recurso e as suas dependências;
    - `/mod <pacote>` empacota apenas o que difere dos dados originais;
    - `/texpad` prepara texturas.
  - `Application-x64/x32-profile.exe`: a build de desenvolvimento do jogo, com hot-reload e compilação no carregamento.
  - DLLs: Runtime, VideoDX9, VideoDX11, CompileWin, VideoCompiler e libfbxsdk.
  - `xWMAEncode.exe` (do DirectX SDK de junho de 2010).
  - Os scripts `BuildResources.bat`/`BuildExamples.bat` e a pasta `/resource` com quase todos os dados originais.
  - Exemplos: tradução, apiário e apicultor, alface, figos, galinha branca, recursos personalizados, mais de 3 requisitos de construção.
- Extensões: `.rsc` (fonte em texto), `.crs` (compilado), `.pkg` (pacote do jogo), `.pkm` (pacote de mod) e `.fbx`, `.png`, `.jpg`.
  - Um recurso `PackageFile` descreve o mod (nome, autor, ícone 48×48, `_preview`, include/exclude).
  - Uma `ExternalList` regista os recursos novos.
- Funcionamento:
  - os mods **sobrepõem ou acrescentam** recursos por nome;
  - quando dois mods mexem no mesmo recurso, o jogador é avisado de um conflito e só um ganha;
  - o autor tornou dinâmicas listas que eram estáticas (profissões, toolbar);
  - os mods podem ser carregados e descarregados em pleno jogo.
  - https://shiningrocksoftware.com/2014-07-08-development-continues/
- Limites: "You won't be able to change behaviors or add new ones". Não dá para alterar IA, comportamentos nem a lógica da UI, porque isso está em C++ e não há plug-ins de código. https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Compatibilidade futura:
  - os mods binários dependiam de dados exclusivos do Windows (bytecode HLSL, xWMA), o que motivou a SRSL e a preocupação com o áudio: https://shiningrocksoftware.com/2014-07-13-forward-compatiblity/
  - a 1.0.5 obrigou a refazer materiais personalizados em SRSL: https://shiningrocksoftware.com/2015-10-30-betabuild/
  - a 1.0.7 acrescentou 10 flags e limites de recursos configuráveis por mods: https://shiningrocksoftware.com/2017-02-13-1-0-7-beta/

**Tutoriais e achievements também em dados [C]**
- Por exemplo, `TutorialChangeGameSpeed normalspeed { int _speed = 1; ... }`. https://shiningrocksoftware.com/2013-10-10-tutorials-achievements/

---

## 5. Áudio, framework de UI e camada de plataforma

**Áudio no jogo lançado para Windows [C]**
- XAudio2 (2.7) com áudio comprimido em xWMA, cerca de 30:1, descomprimido durante a reprodução.
- A música é lida em streaming e escolhida conforme a estação e a saúde e felicidade da população.
  - https://shiningrocksoftware.com/2013-04-04-audio-changes/
  - https://shiningrocksoftware.com/2013-05-29-adventures-in-optimization/
- Sistema simples: amostras mono ou estéreo com pan e volume, atenuadas pela posição da câmara. Os sons das ações são disparados por eventos nas animações.
- Emissores ambiente:
  - de vários emissores de rio, toca só o mais forte;
  - um emissor "ambiental" analisa a área (floresta, campo, água) e a estação;
  - há vento em altitude quando a câmara se afasta.
- Muitos sons foram gravados pelo autor na cave e na natureza. https://shiningrocksoftware.com/2013-09-25-audio/
- Para os ports (2016) escreveu um mixer próprio com Ogg Vorbis descodificado numa thread. O código de áudio específico de cada plataforma ficou em cerca de 100 linhas, a entregar blocos PCM de 5 ms. Considerou o FMOD em 2014 mas não o adotou. https://shiningrocksoftware.com/2016-03-30-three-month-update/ e https://shiningrocksoftware.com/2014-07-13-forward-compatiblity/
  - **[I / não confirmado]** Não encontrei prova de que a versão Windows tenha passado para Ogg. O mod kit 1.0.7 ainda traz o `xWMAEncode.exe` e avisa que o áudio "will likely need changes" para outras plataformas. https://shiningrocksoftware.com/game/mods/

**Framework de UI [C]**
- UI própria, com sprites, sprite sheets e widgets: separadores, sliders, clip regions, scroll suave, layout, combo e list boxes, campos de edição, spinners.
- Inteiramente definida nos mesmos dados `.rsc` com herança: "I can now skin the entire UI with a change to a single file". https://shiningrocksoftware.com/2012-11-08-things-you-cant-see/
- Pixel-perfect, sem escalamento: https://shiningrocksoftware.com/2021-11-05-ui-redo-part-4-scaling/
- Cerca de **20% do código de jogo de Banished era UI**, orientada a eventos e com "find control by name" em C++.
  - https://shiningrocksoftware.com/2018-11-09-game-code-design/
  - https://shiningrocksoftware.com/2021-10-05-ui-redo-part-1/
- Há um launcher em UI nativa do sistema operativo (Win32), porque a UI do jogo precisa da GPU. Só aparece no primeiro arranque, depois de um crash, com Ctrl ou com `/launcher`.
  - https://shiningrocksoftware.com/2014-04-11-hardware-compatibility/
  - https://shiningrocksoftware.com/2014-04-16-checking-for-corruption/

**Camada de plataforma [C]**
- Código separado em comum e específico de plataforma: vídeo, janela e modo de ecrã, input, áudio, ficheiros, memória, timers e threads. https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Input em Windows com DirectInput (o changelog 141001 acrescenta uma opção para o desativar) e mapeamento de teclas configurável.
  - https://shiningrocksoftware.com/game/mods/
  - https://shiningrocksoftware.com/2012-04-09-more-stuff/
- O comando da Steam funcionou sem remapeamento: https://shiningrocksoftware.com/2014-01-28-controllers-ports-mods-and-languages/
- Configuração no registo do Windows (`HKCU\Software\Shining Rock Software LLC\Banished`): https://shiningrocksoftware.com/2014-02-19-the-morning-after/
- Texto em UCS-2/`wchar_t` até à 1.0.5, depois UTF-8. Os tipos passaram para `int32`/`uint8` com typedefs por plataforma. https://shiningrocksoftware.com/2015-01-03-porting-utf-8/

---

## 6. Plataformas e ports

**Só Windows [C]**
- XP SP3 a Windows 8 no lançamento. Hoje a Steam lista apenas Windows, e a GOG "Works on: Windows".
  - https://store.steampowered.com/app/242920/Banished/
  - https://www.gog.com/en/game/banished
  - https://shiningrocksoftware.com/2014-02-05-questions-and-answers/
- Distribuído pela Steam, pela GOG e pela Humble, numa versão sem DRM.

**32 e 64 bits: não houve port [C]**
- O jogo foi sempre compilado em 32 e 64 bits durante o desenvolvimento, por boas práticas e portabilidade. https://shiningrocksoftware.com/2013-09-27-too-many-executables/
- O autor pensou em lançar só o x32 (memória máxima de cerca de 320 MB) e mudou de ideias no mesmo dia: "you've all convinced me to include the 64 bit exe and dlls". https://shiningrocksoftware.com/2013-09-27-clarification/
- No lançamento havia dois instaladores (32 e 64 bits) e DLLs `VideoDX11-x32/-x64`.
  - https://shiningrocksoftware.com/2014-02-12-crunch-time-compatibility-testing/
  - https://shiningrocksoftware.com/2014-02-19-the-morning-after/

**Tentativas de port para Mac e Linux [C]**
- Planeadas desde 2013 e preparadas em 2014–2015: UTF-8, matemática sem SIMD, OpenGL 3.2, SRSL.
- **macOS (novembro de 2015).** Xcode, Objective-C/Cocoa e OpenGL sem SDL.
  - Começou a 1 FPS: no driver da Apple, `glBufferSubData` e `glMapBufferRange` em uniform buffers causavam stalls. A solução foi voltar a uniforms soltos (`glUniform*`), com shaders diferentes para macOS.
  - O clang apanhou erros de templates que o MSVC deixava passar.
  - https://shiningrocksoftware.com/2015-11-10-osx-progress/
  - https://shiningrocksoftware.com/2015-12-07-quick-update/
  - https://shiningrocksoftware.com/2015-12-13-graphics-drivers/
  - https://shiningrocksoftware.com/2016-06-23-passing-values/
- **Linux (2016).** Ubuntu 14.04, X11 e GLX diretamente, ALSA (com uma thread de polling), sem SDL. Dependências: X11, ALSA e OpenGL 3.2. https://shiningrocksoftware.com/2016-04-09-thoughts-on-linux/
- Em março de 2016 ambos estavam "fully playable", com acabamentos por fazer. https://shiningrocksoftware.com/2016-03-30-three-month-update/
- Em 2017 juntou o código OpenGL do Windows ao do Mac e Linux, e moveu toda a toolchain para multiplataforma: fontes, imagens, compressão DXT, áudio. https://shiningrocksoftware.com/2017-02-06-mega-update/ e https://www.gamingonlinux.com/2017/02/the-linux-port-of-banished-is-still-alive-the-developer-plans-their-next-game-to-launch-cross-platform-on-day-1/
- **Cancelamento (13/09/2017):** "The OSX and Linux versions development has stopped, and won't be released." https://shiningrocksoftware.com/2017-09-13-1-0-7-released/

**A tua convicção confirma-se: Banished nunca saiu oficialmente para macOS (nem para Linux) [C].**
- Só corre em Mac por emulação não oficial. A CodeWeavers dá-lhe "Runs Well" no CrossOver para Mac e "Will Not Install" no CrossOver Linux. Os utilizadores desativam o D3D11 (renomeando `VideoDX11-*.dll` ou no winecfg).
  - Isto vem apenas de resultados de pesquisa; não abri a página. https://codeweavers.com/compatibility/crossover/banished
- **Metal e Vulkan nunca passaram de hipóteses:**
  - "Maybe one day I'll use Metal": https://shiningrocksoftware.com/2016-03-30-three-month-update/
  - "Metal and Vulcan may be implemented one day": https://shiningrocksoftware.com/2017-02-06-mega-update/
  - Em 2022 o motor novo tinha DirectX e OpenGL "for multi-platform purposes". Encontrou "code rot" no caminho OpenGL, que não usava há muito tempo. https://shiningrocksoftware.com/2022-04-17-code-rot/

**Versões de Banished [C]**
- 1.0.2 e 1.0.3 em 2014.
- 1.0.4 em novembro de 2014: mods e Workshop.
- 1.0.5 em maio de 2016: UTF-8, SRSL, limite de 1 GB.
- 1.0.6 em maio de 2016: correções.
- 1.0.7 em setembro de 2017: flags e limites personalizados, alocador sem limite; "likely be the last update".
- Fontes:
  - https://shiningrocksoftware.com/2014-06-20-banished-1-0-3/
  - https://shiningrocksoftware.com/2016-05-22-quick-fixes/
  - https://shiningrocksoftware.com/2017-09-13-1-0-7-released/

**O que Luke Hodorowicz fez depois de Banished (motor do jogo seguinte, não de Banished) [C]**
- **2017 (refatorização do motor):**
  - terreno CDLOD até ao horizonte (128 km × 128 km);
  - toolchain multiplataforma;
  - fim do SM2;
  - o "jogo" passou a ser uma DLL carregável;
  - sistema de hierarquia e transformações separado da renderização, colisão e áudio;
  - formatos de vértice por shader.
  - https://shiningrocksoftware.com/2017-02-06-mega-update/
- **Ferramentas (2017):** editor de propriedades por reflexão, usando o serializador. https://shiningrocksoftware.com/2017-02-20-on-creating-tools/
- **Setembro de 2018:** anunciou um novo projeto e disse que **65% do código de Banished estava a ser reutilizado**. https://shiningrocksoftware.com/2018-09-19-new-stuff/
- **Navegação:** navmesh dinâmica e cache de caminhos (https://shiningrocksoftware.com/2018-10-04-this-is-what-game-programming-is-like/). Depois Fully Dynamic Constrained Delaunay Triangulation para colocação livre sem grelha, com bugs crónicos de vírgula flutuante; mapas com 20 000 objetos e 175 000 triângulos (https://shiningrocksoftware.com/2019-08-12-recurring-nightmares/).
- **Renderização (2019):** câmara livre com horizonte, cascaded shadow maps, LOD de modelos e cerca de 40 000 objetos visíveis em vez de 4000.
  - https://shiningrocksoftware.com/2019-01-30-art-test/
  - https://shiningrocksoftware.com/2019-10-01-small-ideas-big-changes/
- **2020:**
  - abandonou uma linguagem de scripting e behavior trees ("I just deleted all the code");
  - terreno com árvores binárias de triângulos e geomorphing;
  - multi-cena para um mundo aberto de ilhas.
  - https://shiningrocksoftware.com/2020-12-16-lets-sum-up/
- **2021:**
  - saves por região em thread de background, com 1 bit por objeto procedural não modificado (3,7 MB passaram a cerca de 1 KB): https://shiningrocksoftware.com/2021-01-13-save-and-load/
  - IA de desejos e utilidade com objetos que "anunciam" ações: https://shiningrocksoftware.com/2021-02-16-designing-the-ai/
  - motion capture inercial com retargeting próprio: https://shiningrocksoftware.com/2021-03-15-development-toys/
  - mini-script de ações orientado a dados: https://shiningrocksoftware.com/2021-05-06-source-control-is-amazing/
  - UI com data binding e reflexão, layout novo, fontes SDF/MSDF e SVG, suporte a comando:
    - https://shiningrocksoftware.com/2021-10-05-ui-redo-part-1/
    - https://shiningrocksoftware.com/2021-11-05-ui-redo-part-4-scaling/
    - https://shiningrocksoftware.com/2021-11-17-ui-redo-part-5-controllers/
- **Estado atual:**
  - O último post é de 17/04/2022 ("Code Rot").
  - A página In Development descreve um city builder sobre nómadas que viajam entre ilhas, "deeper simulation and more focus on individuals", sem plataformas nem data: https://shiningrocksoftware.com/in-development/ e https://shiningrocksoftware.com/about/
  - A Wikipedia refere silêncio desde então: https://en.wikipedia.org/wiki/Banished_(video_game)
  - Não encontrei qualquer anúncio entre 2023 e 2026.

---

## 7. Lições do blog para quem quer fazer hoje um jogo parecido

1. **O âmbito cresce; finalizar é o mais difícil.**
   - "If you decide to make a game on your own and write all your own tech, multiply your time estimate by 3": https://shiningrocksoftware.com/2013-07-31-two-years-ago/
   - A parte mais difícil foi acabar o jogo; durante meses parecia pronto sem estar: https://shiningrocksoftware.com/2014-01-02-2043/
   - O feature creep é contínuo: https://shiningrocksoftware.com/2013-09-16-feature-creep/
   - O pós-lançamento (suporte, compatibilidade) consome a maior parte do tempo de programação: https://shiningrocksoftware.com/2014-03-25-post-release-is-a-busy-time/
2. **Muitos agentes e muitos objetos pedem batching desde o início.** O problema principal foi o volume de objetos dinâmicos (milhares de árvores, rochas, animais, pessoas), não a complexidade de cada um. Instancing e animações partilhadas resolveram o lado do CPU. https://shiningrocksoftware.com/2012-02-06-optimzation-instancing-and-supporting-older-gpus/
3. **No pathfinding, otimizar a pergunta certa.**
   - A maior parte das consultas é "existe caminho?", que se resolve com flood fill de conectividade; o A\* completo só faz falta quando o agente começa a andar.
   - Para decisões, usar distância a pé estimada num grafo grosseiro e não distância euclidiana.
   - É o sistema que "constantly" precisou de correções.
   - https://shiningrocksoftware.com/2013-04-29-tech-stuff-3-pathfinding/
   - https://shiningrocksoftware.com/2013-11-21-more-bugs-pathfinding-problems/
4. **A atribuição de trabalho precisa de heurísticas, não de otimização global.** Exemplo: limites de distância que crescem com a idade da tarefa. https://shiningrocksoftware.com/2014-04-25-patch-coming-soon/
5. **Pôr no ecrã o que os agentes fazem.** A câmara que segue um cidadão revelou um pescador que só pescava 2 meses por ano. https://shiningrocksoftware.com/2013-09-16-feature-creep/
6. **Conceitos de jogo devem ser dados desde o primeiro dia.** Tipos de item codificados em C++ ficaram impossíveis de mudar. Regra prática do autor: se estás a criar nomes de variáveis com substantivos ("Pot", "Clay"), devia ser dado. https://shiningrocksoftware.com/2018-11-09-game-code-design/
7. **Hierarquias profundas de máquinas de estados por componente geram bugs**, e a decisão da IA espalhada por vários sítios fica frágil. Pesos de utilidade simplificaram o código em 2013. https://shiningrocksoftware.com/2013-07-18-tweaks-changes-and-balance/ e https://shiningrocksoftware.com/2018-11-09-game-code-design/
8. **Iteração rápida acima de editores.** Dados em texto com herança, compilação em cache e hot-reload substituíram um editor de níveis. O autor recomenda explicitamente o reload automático. https://shiningrocksoftware.com/2013-05-14-orchards-and-tree-generation/
9. **A UI custa mais do que parece.** Cerca de 20% do código de jogo; para o próximo jogo, data binding e escalamento por resolução. https://shiningrocksoftware.com/2021-10-05-ui-redo-part-1/
10. **Mods e ports exigem formatos independentes da plataforma desde o início.** Bytecode HLSL e xWMA nos pacotes binários obrigaram a SRSL e versionamento, e "OpenGL is cross platform? Sorta".
    - https://shiningrocksoftware.com/2014-07-13-forward-compatiblity/
    - https://shiningrocksoftware.com/2015-12-13-graphics-drivers/
    - Só se garante código portável compilando com vários compiladores desde o início: https://shiningrocksoftware.com/2015-11-10-osx-progress/
    - Caminhos de renderização que não se usam apodrecem: https://shiningrocksoftware.com/2022-04-17-code-rot/
11. **Decisões de design simples têm custos técnicos enormes.**
    - A grelha e a câmara virada para baixo fizeram Banished viável para uma pessoa: sem LOD, uma só shadow map, pathfinding em grelha.
    - Tirar a grelha e abrir o horizonte multiplicou o trabalho do motor seguinte (10× mais objetos, LOD, cascatas, navmesh frágil).
    - https://shiningrocksoftware.com/2019-10-01-small-ideas-big-changes/
    - https://shiningrocksoftware.com/2019-08-12-recurring-nightmares/
12. **Não escrever um motor genérico sem jogo.** Refatorações "em abstrato" e uma linguagem de script própria custaram anos ao sucessor.
    - "Writing a game engine really needs a game to go with it": https://shiningrocksoftware.com/2018-09-19-new-stuff/
    - https://shiningrocksoftware.com/2020-12-16-lets-sum-up/
    - **[I]** O sucessor continua por lançar quase uma década depois de Banished. É o aviso mais forte para quem está a construir tecnologia própria sozinho.
13. **Threading: começar simples, mas deixar as costuras preparadas.** Banished foi praticamente monothread e chegou. Para escalar, o autor planeou paralelizar sistemas de baixo nível (animação, pathfinding, consultas espaciais) e não updates de entidades interdependentes, com o render um frame atrás. https://shiningrocksoftware.com/2018-11-09-game-code-design/

---

## Lacunas e incertezas

- Não foi possível ler as fontes da PC Gamer e da Prima/IncGamers. O valor de "5500 horas" vem só da Wikipedia e de excertos de pesquisa.
- Não encontrei:
  - dimensões exatas da grelha dos mapas;
  - um limite de população;
  - o passo de tempo da simulação (fixo ou variável);
  - o nome do sistema de controlo de versões.
- Não está confirmado se a versão Windows passou para Ogg Vorbis em 2016–2017.
- Não abri a página de compatibilidade da CodeWeavers; a classificação vem de um resumo de pesquisa.
- O arquivo do blog (os 142 posts em texto, o índice e o JSON original da API) existe apenas em cópia local (`docs/fontes/`), fora do Git por direitos de autor; não é distribuído.
