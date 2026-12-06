# 07 — Notas da versão

## Fase 9 — Roupa, pedra e minério, dezembro de 2026

- **Pedreira e mina:** a pedreira dá pedra e a mina, encostada à montanha, ferro ou carvão. As duas esgotam-se e, ao remover, deixam um buraco onde já não se constrói. Há acidentes raros.
- **Carvão e aço:** as casas queimam carvão quando falta lenha; o ferreiro faz ferramentas de aço, que duram o dobro.
- **Casacos:** o alfaiate faz casacos de couro, de lã ou quentes, que protegem do frio fora de casa e se gastam no inverno. O couro vem do gado e agora também da caça.
- **Casa de pedra:** gasta pouco mais de metade da lenha.
- **Pensão:** abriga até 5 famílias sem casa; mudam-se quando houver uma casa vazia, e ali não nascem crianças.
- **Estrada de pedra:** um terço mais rápida que a erva; pode-se pôr por cima da estrada de terra. **Túnel:** abre caminho através de uma montanha.
- **Correção:** aldeões com frio e fome ao mesmo tempo podiam ficar parados até morrer.
- As gravações das versões anteriores continuam a abrir.

## Fase 8 — Variedade alimentar, dezembro de 2026

- **Pesca:** cais de pesca na margem; a apanha depende da água no círculo e do peixe que lá resta, que se esgota com cais a mais e recupera com o tempo.
- **Oito culturas:** trigo, milho, feijão, couve, batata, abóbora-menina, abóbora e pimento, cada uma com o seu tempo de crescimento e resistência à geada. Escolhe-se a cultura de cada campo no painel.
- **Pomares:** maçã, cereja, pera, ameixa, pêssego, castanha, noz-pecã e noz. As árvores dão fruto ao fim de 4 anos, envelhecem e são replantadas.
- **Gado:** pastos de vacas, ovelhas ou galinhas; carne, ovos, lã e couro. O estrume aduba os campos à volta.
- **Dieta:** quatro grupos (cereais, vegetais, fruta, proteína); comer de todos mantém a saúde no máximo. Os recolectores trazem também raízes e cogumelos.
- **Sementes e animais:** cada dificuldade traz os seus; os recolectores encontram sementes e rebentos e os caçadores animais perdidos.
- **Correção:** os aldeões já não morrem de fome a caminho de buscar lenha, nem com comida nas mãos.
- As gravações das versões anteriores continuam a abrir.


## MVP (Fase 7), dezembro de 2026

Primeira versão jogável do início ao fim: começar com algumas famílias, atravessar os invernos e fazer crescer a aldeia, ou perdê-la à fome e ao frio.

### O que se pode fazer

- **Começar um jogo** com nome da aldeia, semente do mapa, terreno (vales ou montanhas), clima (suave, normal, rigoroso) e dificuldade (Fácil: 6 famílias com casas e celeiro; Médio: 5 famílias e um celeiro; Difícil: 4 famílias e só a carroça).
- **Recolher** árvores, pedra, ferro e bagas; **construir** casas, pilhas, celeiros, cabanas de recolector e de caçador, campos, cortador de lenha, silvicultor, ferreiro, estradas e pontes de madeira.
- **Gerir pessoas:** profissões com número de lugares, trabalhadores por edifício, competências que sobem com a prática, famílias, nascimentos, crianças e idosos.
- **Sobreviver às estações:** comida, lenha, frio, neve, geada nas culturas, fertilidade e pousio, floresta e veados que se esgotam e recuperam.
- **Gravar e carregar**, com gravação automática e rápida (F5/F9). As gravações da versão anterior (v7) continuam a abrir.

### Novidades desta fase

- **Estatísticas (K):** gráficos mensais de população, comida, lenha e ferramentas, guardados com o jogo.
- **Painéis dos edifícios:** o que produzem, quem lá trabalha (competência e o que está a fazer), o que têm guardado, quem mora em cada casa.
- **Raio de trabalho** desenhado no terreno ao colocar e ao selecionar cabanas, silvicultores e afins.
- **Ajuda (F1):** todas as teclas e uma lista de primeiros passos que se marca sozinha; abre no início de cada jogo.
- **Opções:** qualidade gráfica (Baixa, Média, Alta), ecrã inteiro, sincronização vertical, volumes e troca de teclas.
- **Som:** vento, aves e grilos conforme a estação, golpes de machado, picareta, martelo, bigorna e foice perto da câmara, sons da interface. Tudo gerado pelo jogo, sem ficheiros de som.
- **Animações de trabalho** a acompanhar os golpes do som.
- **Arte:** edifícios, árvores, campos, terreno e neve com texturas geradas; pessoas e veados modelados no Blender.
- **Ritmo:** um ano dura 30 minutos a 1× (3 minutos a 10×).

### Equilíbrio

- O "bot" de referência chega ao ano 5 sem mortes nas três dificuldades: cerca de 40 habitantes em Difícil (32 a 48), 40 a 60 em Médio, 48 a 72 em Fácil.
- Uma aldeia abandonada morre de frio no primeiro inverno (Difícil e Médio); sem produção de comida, até a partida fácil morre à fome.

### Desempenho (Apple M4, 2560×1440, 300 aldeões)

- 61 a 84 FPS em todas as vistas, incluindo o zoom máximo a 10×.

### Limitações conhecidas

- Os aldeões trabalham sem ferramentas visíveis nas mãos.
- Ainda não há `.app` exportada (tarefa 7.12, adiada): joga-se com `tools/run.sh`.
- Fora do MVP (ver o plano, fases 8 a 14): mais culturas, pomares, pesca, gado, roupa, casas de pedra, pedreiras e minas, saúde e felicidade, comércio, escola, nómadas e desastres.
