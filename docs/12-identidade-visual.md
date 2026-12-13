# Identidade visual: o que ainda lembra o original

Pedido do utilizador (13 de dezembro de 2026), depois da Fase 25: "Revê tudo". A Fase 25 trocou os ícones, mas deixou edifícios, árvores e terreno por serem "do género". O critério passa a ser outro: o jogo tem de parecer **moderno e próprio**, não só "não copiado".

Base de comparação: as capturas da loja do Banished e de guias (ver fontes no fim do doc 11), e as fotografias de arte do Emberfold antes desta passagem (`tools/art-shots.sh`, guardadas fora do repositório).

## O que se reconhece

O Banished tem uma luz de fim de tarde, cor pouco saturada e uma paleta de castanhos e cinzentos: telhados de colmo velho ou de tabuinhas, paredes de troncos e tábuas escuras, pedra irregular, relva escura e caminhos de terra. O Emberfold estava na mesma paleta. Visto de cima, uma rua de casas nossa lia-se como uma rua do original.

| Área | O que lembra o original | Direção nova | Onde se muda | Custo |
|---|---|---|---|---|
| Luz e cor | Sol baixo e quente, céu cinzento-azulado, cor dessaturada (0,96), curva de filme | Luz clara de manhã, sombras azuladas, cor viva mas não berrante, curva AgX | `GameSession.CreateEnvironment` e `CreateSun` | nenhum |
| Telhados | Colmo cinzento-castanho e tabuinhas de madeira castanhas: o traço mais reconhecível | Telha de barro cor de brasa nas casas, ardósia azul nos edifícios de pedra e públicos, colmo dourado e aparado só nos abrigos de trabalho; a cor diz o tipo de edifício | `TextureLibrary` e cor do telhado por edifício em `BuildingModels` | nenhum |
| Paredes | Troncos e tábuas escuros, reboco manchado, pedra irregular cinzenta | Madeira cor de mel, reboco caiado limpo, pedra clara e quente; menos sujidade e menos relevo | `TextureLibrary` | nenhum |
| Formas | Caixas de duas águas com beirado fino, janelas pequenas e escuras | Remates de telhado e beirados mais marcados, janelas com caixilho claro, chaminés e socos claros: mudado nas peças comuns, que servem os 25 edifícios | `Hall`, `Roof`, `Window`, `Chimney`, `Footing` | baixo |
| Terreno | Relva escura e realista, terra castanha, calçada cinzenta | Prado verde-claro com manchas largas e suaves, caminhos de areia clara, calçada clara | `terrain.gdshader` | nenhum |
| Árvores | Copas verde-escuro realistas | Copas mais claras e com tons variados por árvore; outono mais vivo | `features.gdshader` | nenhum |
| Campos, cercas, montes de bens | Terra lavrada escura, cercas de troncos | Solo mais quente, madeira clara | `terrain.gdshader`, `BuildingModels` | nenhum |
| Água | Já era turquesa e estilizada | Fica; só acompanha a nova luz | — | — |
| Pessoas e animais | Não: roupas de cor, modelos próprios (Fase 7 e 25) | Ficam | — | — |
| Interface | Não: modernizada em D41, ícones próprios na Fase 25 | Confirmar que os ícones e o violeta da recolha se leem no novo chão | capturas do passeio | — |
| Câmara | Igual de propósito (D11): é o que torna o jogo viável | Fica | — | — |

## Regras da nova paleta

- Cores que já têm sentido no jogo ficam reservadas: o dourado da seleção e do cursor, o violeta da recolha, o vermelho e o âmbar dos ícones de estado.
- A cor do telhado diz o que o edifício é, de longe:
  - **barro cor de brasa**: onde se vive (casas, pensão) e as casas de pedra;
  - **ardósia azul**: edifícios públicos e de pedra (capela, câmara, escola, hospital, mercado, taberna, ferreiro);
  - **colmo dourado**: abrigos de trabalho junto à natureza (recolector, caçador, florestador, ervanário, lenhador, pesca);
  - **telha verde-musgo**: armazéns e comércio (celeiro, posto de comércio, alfaiate).
- Nada de preto puro nem de castanho-escuro em superfícies grandes: as sombras dão a profundidade.
