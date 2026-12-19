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
  - **barro cor de brasa** (com tijolo e barro claro como variantes): onde se vive e se convive (casas de madeira e de pedra, pensão, taberna);
  - **ardósia**: edifícios públicos e ofícios (capela, câmara, escola, hospital, ferreiro, poço, portão do cemitério);
  - **colmo dourado**: abrigos de trabalho junto à natureza (recolector, caçador, florestador, ervanário, lenhador, pesca);
  - **telha verde-musgo**: armazéns e comércio (celeiro, posto de comércio, alfaiate).
- Portas e portadas numa cor de destaque que responde ao telhado: azul-petróleo sob o barro, vermelho-sangue-de-boi sob a ardósia e o verde, salva sob o colmo.
- Nada de preto puro nem de castanho-escuro em superfícies grandes: as sombras dão a profundidade. Os vidros mostram o céu.

## Fase 29: aspeto medieval (D71)

Pedido do utilizador (14 de dezembro de 2026): edifícios e pessoas com mais ar de Idade Média. O ar medieval vem das formas e da construção; a luz, a cor viva e o prado deste documento ficam. Mudam estas regras:

- Os telhados continuam a dizer o que o edifício é, mas o colmo dourado passa também para as casas de madeira e para o celeiro, e o verde-musgo sai: casas de barro (enxaimel e pedra), trabalho e celeiro de colmo, públicos e ofícios de ardósia, comércio de barro. (Substituído na tarefa 29.4, abaixo.)
- Sem tinta de destaque nas portas e portadas: são de carvalho, com ferragens. Sem caixilhos nem beirados brancos: a madeira é carvalho escuro.
- As janelas não têm vidro: são pequenas e escuras por dentro, num castanho quente (nunca preto puro). Só a capela tem vidro, em vitral.
- Volta a haver pedra irregular, mas quente e com argamassa de cal clara: nada da pedra cinzenta escura do original.

### Telhados (tarefa 29.4, D72)

O utilizador achou que os telhados ainda não eram medievais: a telha de canudo cor de brasa e a ardósia azul lembravam casas de hoje. Os telhados deixam de dizer o tipo de edifício pela cor e passam a dizê-lo pelo material, que se distingue de longe pela forma e pela textura:

- **colmo velho** (palha cor de mel a ficar cinzenta, grossa, com beirados arredondados, meia-água nas empenas e cumeeira recortada em bicos): casas de madeira, celeiro, recolector, ervanário, lenhador e pesca;
- **telha de barro feita à mão** (pequena, lisa, cada uma no seu tom, algumas mais queimadas, com telhas de cumeeira de meia-cana), em três vermelhos gastos: casas de enxaimel e de pedra, pensão, taberna, posto de comércio e alfaiate;
- **lajes de pedra** (arenito cinzento-acastanhado, de bordos irregulares, com líquenes amarelos e cinzentos): edifícios públicos e ofícios (capela, câmara, escola, hospital, ferreiro, portão do cemitério);
- **tabuinhas de carvalho** (estreitas, do castanho ao cinzento-prata): cabanas da floresta (caçador e florestador), as torres da capela, da câmara e da escola, e o poço.

Todos os telhados têm manchas largas de musgo e sujidade, que mudam de sítio para sítio, para nenhum parecer acabado de fazer e para a textura não se ver a repetir nos telhados grandes.

## Resultado (Fase 26)

Feito como está na tabela, em cinco tarefas (D68). Fotografias antes e depois com `tools/art-shots.sh`; as imagens do README foram refeitas com o aspeto novo.

O que fica por fazer, se o utilizador quiser ir mais longe:

- As coníferas ainda são escuras e às riscas de perto (a textura das agulhas repete-se em bandas).
- As formas dos edifícios mudaram só nas peças comuns; nenhum edifício foi redesenhado de raiz.
- As pessoas e os animais ficaram como estavam.
