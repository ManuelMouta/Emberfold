# Banished (Shining Rock Software, 2014): referência de sistemas de jogo e simulação

> Objetivo: servir de base de especificação para uma equipa que vá reimplementar um jogo inspirado em *Banished*.
> Idioma: português de Portugal.
> Data da pesquisa: dezembro de 2026.

## 0. Notas sobre fontes e fiabilidade

**Acesso às fontes.** O wiki principal (banished.fandom.com) e o banished-archive.fandom.com devolveram HTTP 402 em todos os pedidos, e o archive.org estava bloqueado. Por isso, a base factual veio sobretudo de:

- **banished-wiki.com**, um wiki comunitário independente baseado em MediaWiki. O conteúdo foi lido através da API (`/w/api.php`). As infoboxes deste wiki dão os custos em "labor/log/stone/iron".
- **Shining Rock Software** (shiningrocksoftware.com): o devlog do autor, Luke Hodorowicz ("Dukus"), e as notas de versão.
- O **guia da GamePressure** (atualizado pela última vez em 2016).
- O **fórum de changelog da GOG**.
- **Fóruns** (Steam, worldofbanished.com) e guias da Steam.

**Níveis de confiança usados neste documento:**

- **[C] Confirmado.** O valor vem da infobox do wiki ou do changelog ou devlog oficial. Pode ser cruzado com uma segunda fonte.
- **[Com] Comunitário ou anedótico.** Observações de jogadores em fóruns e guias, sem confirmação oficial.
- **[Conf] Conflito.** As fontes divergem e os valores são todos apresentados.
- **[NC] Não confirmado.** Não foi encontrada fonte. Não se inventaram números.

**Premissas do pedido que precisam de correção:**

1. **Data do mod kit.** O suporte oficial a mods e o mod kit não são de 2016. Foram anunciados em julho de 2014 e lançados em novembro de 2014, com a versão 1.0.4.
2. **Edifícios novos em patches.** Nenhum dos changelogs consultados (1.0.1 a 1.0.7) adiciona edifícios novos ao jogo base. As atualizações foram correções, equilíbrio (sobretudo combate a incêndios e comportamento de alimentação na 1.0.2) e infraestrutura para mods. A 1.0.5 adicionou o limite de recurso "textile" e limites configuráveis.
3. **"Storage Yard".** No banished-wiki é um redirecionamento para *Stock Pile* (pilha de armazenamento). Não é um edifício distinto do jogo base.
4. **Terraformação.** Nenhuma fonte menciona terraformação. As únicas alterações permanentes ao terreno documentadas são os buracos ou poços deixados por minas e pedreiras removidas, que ficam inutilizáveis para o resto do jogo.

---

## 1. Configuração do jogo (New Game)

### 1.1 Parâmetros do ecrã de novo jogo [C, GamePressure e banished-wiki]

| Parâmetro | Opções | Notas |
|---|---|---|
| Nome da vila | Texto livre ou aleatório | — |
| Map Seed | Número. Por omissão é aleatório, mas pode ser definido | A seed determina o tamanho e a posição de montanhas, lagos, florestas e rios (banished-wiki, "Map Seeds"). Permite repetir e partilhar mapas. |
| Terrain Type | **Valleys** (vales) ou **Mountains** (montanhas) | Montanhas significa menos área plana utilizável. Há uma conquista ("Mountain Men") ligada a mapa pequeno, montanhoso e com clima duro. |
| Terrain Size | **Small / Medium / Large** | As dimensões em tiles não foram encontradas [NC]. A FAQ do wiki diz que, em cerca de oito horas de jogo, se preenche cerca de 1/8 de um mapa. |
| Climate | **Mild / Fair / Harsh** | Afeta a dureza dos invernos e a temperatura (logo, o risco para colheitas e hipotermia). Os valores numéricos de temperatura por clima não estão confirmados [NC]. |
| Disasters | On / Off | O toggle desliga apenas os "desastres" propriamente ditos: tornados, incêndios, pragas em campos e pomares e doenças do gado. **Não** desliga fome, hipotermia, epidemias em cidadãos, invernos duros, verões secos nem acidentes de trabalho (banished-wiki, "Disasters"). Desde a 1.0.2, os desastres estão desativados nos tutoriais. |
| Starting Conditions | **Easy / Medium / Hard** | Ver 1.2. |

O desenvolvedor, no devlog de 18/07/2013, descreveu os parâmetros de arranque como "map size, climate type, and terrain type", destinados a regular a dificuldade.

### 1.2 Condições iniciais por dificuldade

| Dificuldade | Famílias | Recursos | Edifícios pré-construídos | Sementes e animais |
|---|---|---|---|---|
| **Easy** | 6 famílias | Grande quantidade de roupa, comida, lenha, materiais de construção e ferramentas | Casas e armazenamento | Sementes (o wiki diz que dependem da map seed; a GamePressure diz "todas") e **gado** (um rebanho) |
| **Medium** | 5 famílias | Comida, lenha, ferramentas, materiais e casacos em quantidade média | Apenas um **Storage Barn** | "Algumas" sementes (a GamePressure diz 2 tipos de cultura e 2 de fruta; o wiki diz que dependem da seed). **Sem gado**: só se obtém por comércio. |
| **Hard** | 4 famílias (8 adultos e 5 crianças, segundo o tutorial do wiki) | Pouca roupa, comida, lenha e ferramentas. Valores do tutorial do wiki: **100 lenha, 1200 comida, 20 ferramentas, 20 casacos, 0 troncos, 0 pedra, 0 ferro** | Nenhum | **Sem sementes**. Sementes e gado só depois de construir um Trading Post e negociar. |

Fontes: banished-wiki (Achievements/Tutorials, Getting Started Guide, Seeds, Pasture) e GamePressure ("Starting the game", "Crops", "Orchards").

---

## 2. Cidadãos

### 2.1 Ciclo de vida

**Tempo e envelhecimento [C, wiki "Seasons"/"Citizens"].** Os cidadãos envelhecem **5 vezes por ano de calendário**, ou seja, cerca de um "ano de idade" a cada 2,4 meses.
- Derivação [confiança média]: um modder escreve, num ficheiro de mod, "`_adultAge = 2.0` → vanilla default (age 10)". Com 5 anos de idade por ano de jogo, a idade adulta (10) é atingida ao fim de 2 anos de calendário. Isto é coerente.
- Há um mod popular, "One year is one year", que existe precisamente para mudar este ritmo.
- Para a reimplementação: idade apresentada = 5 × anos de jogo decorridos desde o nascimento.

**Fases de vida:**

| Fase | Idade (anos de idade, não de calendário) | Notas |
|---|---|---|
| Criança | 0–9 | Não trabalha. Consome comida e ocupa espaço na casa. |
| Estudante | A partir dos 10, se houver escola com professor e vaga | Sai da escola por volta dos **17**, ou mais tarde se a casa ficar longe da escola [C, wiki]. Jogadores relatam graduações entre os 15 e os 18, ou até aos 20+ quando a escola é distante [Com]. A GamePressure diz "aos 20" [Conf]. |
| Adulto / trabalhador | **10** sem escola. Após a graduação com escola | Sem escola com vaga, a criança torna-se trabalhador não educado aos 10. Quem vira trabalhador **nunca mais** pode ser educado. Se a escola perde o professor ou se para o trabalho na escola, os alunos são expulsos e tornam-se trabalhadores não educados [C, wiki "School House"]. |
| Idoso | [NC] | Não há marco de "idoso" confirmado no jogo base. Um jogador afirma "adulto aos 16, velho aos 45" [Com, sem confirmação]. |
| Morte por velhice | [NC] | Jogadores relatam que a 1.ª geração começa a morrer por volta do ano 15 de jogo [Com]. Com o fator 5×, isso corresponde a cerca de 75 anos de envelhecimento desde o início do jogo; a idade à morte seria a idade inicial do colono mais cerca de 75. Isto não confirma o fator 5×, apenas não o contradiz. Há cidadãos acima dos 80 [Com]. Um mod refere um "max age" por omissão de 50 ou 65 nas suas próprias opções. Não é vanilla. |

**Causas de morte [C, wiki "Death"]:** doença, hipotermia, fome, complicações de parto (só mulheres), velhice, "weak heart" e acidentes de trabalho. Os acidentes incluem desabamentos (mina), quedas, afogamento (pesca) e queimaduras na forja (ferreiro, raro). Desastres (tornado, incêndio) também matam.

### 2.2 Famílias, casais e nascimentos

**Regra central [C e Com, coerentes entre fontes].** Um **novo casal só se forma quando há uma casa vazia** para onde possa mudar-se. Um adulto solteiro que vive com os pais muda-se para a casa vazia, de preferência com um parceiro do sexo oposto.
- Se se constroem casas a mais, um adulto pode mudar-se sozinho, o casal não se forma e não há filhos [Com].
- Se há casas a menos, os jovens adultos ficam em casa dos pais e não têm filhos. A população estagna [Com].

**Nascimentos.** Uma família com espaço na casa (capacidade de 8 pessoas por casa) pode ter filhos.
- Gravidez [Com]: a gravidez aparece na estação seguinte à formação e o parto ocorre cerca de 2 estações depois.
- Fertilidade [Com]: as mulheres deixam de ter filhos por volta dos 40 anos de idade, com relatos de nascimentos aos 40 ou 41. A fertilidade masculina dura mais tempo.
- Fatores [Com]: a fertilidade depende do bem-estar geral, de uma carga de trabalho moderada e do número de mulheres adultas.
- Morte no parto: só mulheres [C].
- Um changelog de um mod de 2017 refere "pregnancy and birth delay values", o que indica que existem parâmetros de atraso de gravidez e nascimento no motor.

**Ajustes ao par [Com].** Um estudante emparelha com um adulto, mas dois estudantes não emparelham entre si. Com escola, os jovens ficam disponíveis para casar perto dos 18.

**Painel "Families" na Câmara [Com].** Mostra o número de famílias potenciais se todos os adultos solteiros emparelhassem. Se ficar abaixo do número de casas, há famílias a dividir-se para ocupar casas.

**Dinâmica demográfica típica.** Construir muitas casas de uma vez cria uma geração da mesma idade. Essa geração morre ao mesmo tempo, as chamadas "death waves" [Com]. A heurística dos jogadores é construir casas a um ritmo constante e manter uma razão adultos/estudantes/crianças de cerca de 4:1:1 a 6:1:1.

### 2.3 Atributos e estado do cidadão

O painel do cidadão mostra nome, sexo, idade, profissão, roupa, educação, saúde e felicidade [C, wiki]. As raparigas usam sempre saia e os rapazes calças (cosmético). O sexo não afeta a profissão.

| Atributo | Representação na UI | Notas |
|---|---|---|
| Saúde | Corações (até 5) | Depende da dieta, das ervas, da doença, do frio e da fome. Ver secção 8. |
| Felicidade | Estrelas | Pouca felicidade faz o cidadão ficar mais tempo parado (idle), o que reduz a produção. |
| Fome | Ícone de garfo e faca sobre o cidadão ou a casa sem comida | Ver fome na secção 8. |
| Calor | Ícone de floco de neve sobre o cidadão em risco e sobre a casa sem combustível | Hipotermia abaixo de **45 °F (cerca de 7 °C)** se o cidadão não chegar a uma casa com lenha ou carvão [C, wiki "Hypothermia"]. |
| Roupa | Excellent / Fair / Ragged | Gasta-se com o tempo. |
| Educação | Educado ou não | Afeta a produtividade. |
| Ferramenta | Tem ou não tem; ferro ou aço | Sem ferramenta, a produtividade cai muito. |

### 2.4 Comportamento e IA (necessidades)

**Arquitetura [C, devlog 18/07/2013].** A máquina de estados foi substituída por **desejos e necessidades com pesos** calculados a partir da saúde, felicidade, fome, etc. Quando várias ações são possíveis, o cidadão escolhe aleatoriamente com base nesses pesos, em vez de seguir uma prioridade estrita.

**Comportamentos documentados** (a maioria a partir das notas da 1.0.2):

- **Comer.** Um cidadão com fome longe de casa come do stock da própria casa sem interromper a tarefa. Se a casa não tem comida, vai ao mercado ou celeiro mais próximo. Um cidadão em fome numa caminhada longa para no mercado ou celeiro mais próximo.
- **Aquecer.** Vai primeiro à própria casa. Se esta não tiver combustível, ou se o cidadão não tiver casa, vai à casa mais próxima [C, "Hypothermia"]. Em invernos muito frios os cidadãos limitam a distância que percorrem (1.0.2). A roupa prolonga o tempo que aguentam no exterior, mas não evita a morte.
- **Abastecer a casa.** Os cidadãos trazem comida e lenha para a casa a partir do mercado (se estiverem no raio deste) ou do armazém ou celeiro mais próximo.
- **Ociosidade.** Cidadãos tristes, com frio ou doentes ficam idle mais vezes. O devlog menciona "time spent idling at common locations", como o poço.
- **Doença.** O doente deixa de trabalhar, vai ao hospital se houver (só quando está muito doente) ou para casa, e contagia quem estiver por perto [Com].
- **Distância de trabalho.** Desde a 1.0.2, os cidadãos não recebem tarefas não especializadas distantes, a não ser que a tarefa seja antiga ou nenhum cidadão local a tenha pegado. A 1.0.3 restaurou o comportamento em que cidadãos sem local de trabalho fazem qualquer tarefa no mapa. Quem tem local de trabalho fica por perto, exceto quando há uma tarefa parada há vários meses.
- **"Food dance" [Com].** Quando falta comida, os trabalhadores transportam pequenas quantidades (cerca de 8 peixes) em vez de cargas completas.

### 2.5 Profissões e atribuição de trabalho

**Modelo.** É um modelo de **economia de comando**, sem dinheiro. O jogador define **quantos** cidadãos têm cada profissão no painel "Professions" (Tools & Reports, ou tecla F2 e depois 4). Cada linha mostra "atuais / máximo" (o máximo é a soma das vagas dos edifícios). O jogador também pode limitar os trabalhadores de cada edifício individualmente.

**Trabalhador (Laborer).** É a profissão por omissão. Limpa terreno (árvores, pedras, ferro), transporta materiais para obras e entre armazéns, e ajuda em incêndios. Desde a 1.0.2, os não-trabalhadores também combatem incêndios.

**Especialistas ociosos.** Agricultores no inverno, construtores sem obra e outros especialistas sem tarefa comportam-se como trabalhadores até haver trabalho [C, wiki].

**Lista de profissões do jogo base** (wiki e GamePressure): Laborer, Builder, Farmer (campos e pomares), Herder/Herdsman (pastos), Fisherman, Hunter, Gatherer, Forester, Woodcutter, Stonecutter (pedreira), Miner, Herbalist, Blacksmith, Tailor, Brewer (taberna), Vendor (mercado), Trader (posto de comércio), Teacher, Physician (hospital), Cleric (capela).

**Construtor (Builder).** Os trabalhadores entregam primeiro todos os troncos, pedra e ferro no local. Só depois o construtor executa o "labor" (trabalho de construção). As obras podem ser pausadas, o que liberta os trabalhadores [C, wiki "Builder"].

**Educação [C, wiki e GamePressure; FAQ].** Melhora a produção entre 33% e 50%, consoante a profissão. Exemplos:

| Profissão | Não educado | Educado |
|---|---|---|
| Lenhador (troncos para lenha) | 1 tronco → 3 lenha | 1 tronco → 4 lenha |
| Corte de árvore | 2 troncos por árvore adulta | 3 troncos por árvore adulta |
| Ferreiro | 1 ferramenta por ciclo | 2 ferramentas por ciclo |
| Alfaiate | 1 casaco por ciclo | 2 casacos por ciclo |
| Mineiro | 1 ferro ou 3 carvão por ciclo | 2 ferro ou 4 carvão por ciclo |
| Ervanário | Cura 0,5 coração | Cura 1 coração |

Professores e médicos também trabalham mais depressa quando educados (FAQ).

**Eficiência global.** Depende de:
- ferramentas (um mineiro com ferramenta produz quase 5× mais do que sem ela [C, wiki "Mine"]);
- distância entre casa, trabalho e armazém;
- felicidade (idle);
- saúde;
- roupa (tempo no exterior).

Estimativas comunitárias [Com]: meio coração de saúde custa menos de 5% de produtividade e meia estrela de felicidade custa menos de 10%. A distância a celeiros e casas pesa mais do que isto.

---

## 3. Recursos

### 3.1 Lista completa de recursos do jogo base

**Alimentos (4 grupos nutricionais, ver secção 8):**

| Grupo | Recursos | Origem |
|---|---|---|
| Cereais (grain) | Trigo (wheat), milho (corn) | Campos (só agricultura) |
| Vegetais | Feijão (beans), couve (cabbage), pimento (peppers), batata (potato), abóbora (pumpkin), abóbora-menina (squash) | Campos |
| Vegetais (recolha) | Raízes (roots), cebolas selvagens (onions), cogumelos (mushrooms) | Recolectores |
| Fruta | Maçã (apple), cereja (cherry), pera (pear), ameixa (plum), pêssego (peach) | Pomares |
| Fruta (recolha) | Bagas (berries) | Recolectores |
| Proteína (frutos secos) | Castanha (chestnut), noz-pecã (pecan), noz (walnut) | Pomares |
| Proteína (carne e peixe) | Veado (venison), peixe (fish), carne de vaca (beef), carneiro (mutton), galinha (chicken) | Caça, pesca, pastos |
| Proteína (ovos) | Ovos (eggs) | Pasto de galinhas |

Não há **leite** no jogo base: as vacas dão carne e couro, não leite.

**Nota [Conf] sobre a lista de culturas.** A tabela da página "Seeds" do banished-wiki lista só 6 culturas e 7 árvores (faltam feijão, pimento e pêssego). A página "Farming" do mesmo wiki, o guia da Steam e as conquistas "Farmer" e "Food Variety" (que exigem **8 culturas e 8 tipos de árvore de fruto**) confirmam **8 + 8**. A lista correta é:
- Campo: feijão, couve, milho, pimento, batata, abóbora, abóbora-menina, trigo.
- Pomar: maçã, cereja, castanha, pêssego, pera, noz-pecã, ameixa, noz.

**Materiais:**
- Troncos (logs).
- Lenha (firewood).
- Pedra (stone).
- Ferro (iron).
- Carvão (coal): combustível alternativo à lenha e ingrediente do aço.

**Produtos derivados e outros:**
- **Ferramentas:** de ferro ou de aço.
- **Têxteis:** couro (leather), lã (wool).
- **Roupa:**
  - Hide Coat (couro): calor "Fair".
  - Wool Coat (lã): calor "Fair".
  - Warm Coat (couro e lã): calor "Excellent".
- **Álcool:** cerveja ou ale, feita na taberna.
- **Ervas (herbs):** do ervanário.
- **Gado vivo:** vacas, ovelhas, galinhas. Não é recurso armazenável; é comprado ao mercador.
- **Sementes:** desbloqueiam culturas e árvores e **não se gastam** (basta uma por tipo).

### 3.2 Peso, transporte e armazenamento [C, wiki "Weight"]

**Peso por unidade:**

| Recurso | Peso |
|---|---|
| A maioria dos alimentos, ervas e ale | 1 |
| Lenha | 4 |
| Cogumelos | 4 |
| Ferramentas, couro, roupa, lã | 10 |
| Troncos | 11 |
| Pedra | 15 |
| Carvão | 15 |
| Ferro | 25 |

**Capacidade de carga:**

| Quem transporta | Capacidade |
|---|---|
| Cidadão (inclui crianças, segundo a página Tips) | 100 |
| Comerciante ou vendedor (carrinho de mão) | 500 |

**Capacidade das estruturas:**

| Estrutura | Capacidade total | Densidade por tile |
|---|---|---|
| Stock Pile | 250 por quadrado (2×2 = 1000) | 250 |
| Storage Barn | 6000 | 200 (5×6) |
| Market | 10 000 | cerca de 69,4 |
| Trading Post | 20 000 (60 000 a partir da 1.0.2; postos antigos têm de ser reconstruídos) | 166,7 (500 na 1.0.2) |
| "Storage Cart" | 2500 | 625 |

O "Storage Cart" aparece na tabela do wiki mas não em nenhum menu de construção documentado. Provavelmente é pré-lançamento ou não existe no jogo base [NC].

Um Stock Pile 2×2 só leva 40 unidades de ferro (1000 / 25).

**Tipos de armazenamento:**
- **Stock Pile:** matérias-primas (troncos, lenha, pedra, ferro, carvão).
- **Storage Barn:** bens acabados (comida, peles, ferramentas, roupa, ervas, ale, têxteis).
- **Market:** ambos.
- **Trading Post:** guarda bens para trocar. Os cidadãos comuns **não** se abastecem lá.

### 3.3 Limites de recursos (Resource Limits)

No menu Tools & Reports (tecla 5), o jogador define limites por categoria. Quando o stock atinge o limite, o edifício produtor para de produzir esse recurso e os trabalhadores ficam ociosos ou fazem trabalho geral.

- Categorias de base: lenha, troncos, pedra, ferro, carvão, ferramentas, roupa, comida, ale, ervas, etc.
- A 1.0.5 adicionou o limite **textile** e limites configuráveis para campos, pesca, florestais, caçadores, pomares, pastos e subprodutos do gado.
- A 1.0.7 adicionou 10 flags e limites de recurso utilizáveis por mods ("Custom0..9").

### 3.4 Deterioração e durabilidade

- **Comida:** reportadamente **não apodrece** [C, wiki "Food": "food spoilage is reportedly not an issue"].
- **Ferramentas:** desgastam-se com o uso e têm de ser substituídas. As de aço duram **2×** as de ferro, mas não aumentam a velocidade de trabalho. A durabilidade numérica não foi encontrada [NC].
- **Roupa:** todos os cidadãos começam com roupa "Fair". A roupa desgasta-se até "Ragged" e tem de ser substituída. Os Warm Coats dão "Excellent". A durabilidade numérica não foi encontrada [NC].
- **Lenha:** consumida nas casas durante os meses frios.
- **Árvores:** acabam por cair de velhas e já não dão troncos.
- **Lápides:** decaem. Ver Cemitério.

### 3.5 Valores de comércio

O jogo não tem dinheiro: os bens têm valor fixo e trocam-se diretamente.

| Recurso | Valor base | Encomenda personalizada (+25%, truncado) |
|---|---|---|
| Culturas, fruta, cogumelos, peixe, raízes, cebolas | 1 | 1 |
| Ovos | 2 | 2 |
| Carnes (veado, vaca, carneiro, galinha) | 3 | 3 |
| Troncos | 2 | 2 |
| Lenha | 4 | 5 |
| Ervas | 4 | 5 |
| Ferro | 5 | 6 |
| Lã | 5 | 6 |
| Carvão | 6 | 7 |
| Pedra | 7 | 8 |
| Ale | 8 | 10 |
| Ferramentas de ferro | 8 | 10 |
| Couro | 10 | 12 |
| Ferramentas de aço | 10 | 12 |
| Hide Coat | 15 [Conf: a página Clothing do wiki diz 10] | 18 |
| Wool Coat | 15 | 18 |
| Warm Coat | 20 | 25 (derivado da regra +25%) |
| Galinhas (gado vivo) | 400 | 500 |
| Ovelhas | 600 | 750 |
| Vacas | 800 | 1000 |
| Sementes (cada) | 2500 | 3125 |

Fontes: banished-wiki ("Currency", "Livestock", "Seeds") e a tabela da GamePressure ("Trade").

O wiki diz que encomendar comida não encarece, mas a tabela aplica o aumento a ervas e ale. Na prática, os itens de valor 1–3 ficam iguais por causa do truncamento.

---

## 4. Edifícios

### 4.1 Convenções

- **Custo de construção:** "labor" é o trabalho de construção, em unidades de trabalho. Troncos, pedra e ferro são entregues pelos trabalhadores antes de a construção começar.
- **Raio:** o wiki dá os valores como "squares (diameter)" do círculo amarelo de influência. É provável que corresponda ao diâmetro do círculo mostrado [NC quanto à convenção exata].
- **Demolição:** um comentário comunitário sugere que a demolição devolve cerca de 50% dos recursos [Com/NC]. Substituir uma casa de madeira por uma de pedra desperdiça 8 troncos e 4 pedra [Com].
- **Teclas:** F3 a F9 abrem as categorias (ver secção 11). Na construção, R e T rodam o edifício e F alterna os estilos de casa.
- **Dimensões:** só estão confirmadas para alguns edifícios (barn 5×6, campos, pomares, pastos, cemitérios e pilhas). As restantes não foram encontradas [NC].

### 4.2 Habitação (Homes and Housing, F3)

| Edifício | Trabalho | Troncos | Pedra | Ferro | Capacidade | Notas |
|---|---|---|---|---|---|---|
| **Wooden House** (casa de madeira) | 10 | 16 | 8 | 0 | 1 família, até 8 pessoas | 6 estilos. Lenha por inverno: cerca de 25 (wiki "Housing") ou cerca de 30 (wiki "Tips") [Conf]. |
| **Stone House** (casa de pedra) | 10 | 24 | 40 | 10 | 1 família, até 8 pessoas | 6 estilos. Usa cerca de **1/3 menos** lenha (wiki "Housing") ou cerca de 15 por inverno, metade da de madeira (wiki "Tips") [Conf]. Amortiza-se em cerca de 5 anos [Com]. A GamePressure dá 16/8/10, um provável erro de cópia da casa de madeira, por isso foi descartado. |
| **Boarding House** (pensão) | 150 | 100 | 45 (a GamePressure dá 40) [Conf] | 0 | 5 famílias | O edifício gasta tanta lenha como uma casa de madeira. Por família, gasta 20% do de uma casa de madeira e 30% do de uma de pedra. Guarda mais combustível. Serve para alojar nómadas e famílias à espera de casa própria. |

Cada família precisa de uma casa, e um casal novo precisa de uma casa **vazia**. O tutorial recomenda planear 4 a 5 casas antes do primeiro inverno num início Hard.

### 4.3 Estradas, pontes e túneis (Roads and Bridges, F4)

| Elemento | Custo | Efeito | Notas |
|---|---|---|---|
| Terreno normal | — | Cerca de 1 quadrado por segundo a 1× | Variação aleatória de 0% a −10%. Ao andar sem trabalhar (idle, comer, aquecer) a velocidade é cerca de 15% menor. |
| **Dirt Road** (estrada de terra) | Gratuita (só trabalho) | Cerca de **+17%** de velocidade | A página "Tips" sugeria 25%, uma estimativa antiga. |
| **Stone Road** (estrada de pedra) | 1 pedra por unidade de comprimento | Cerca de **+37%** de velocidade | A pedra não se recupera ao remover. Desde a 1.0.2, uma estrada de terra coberta com pedra pendente reverte para terra e tem de ser removida com trabalho. |
| **Wooden Bridge** (ponte de madeira) | 4 troncos + 1 pedra por unidade de comprimento, 3 de trabalho por unidade | Atravessa rios | Não há limite de comprimento documentado. Não pode entrar numa montanha. A conquista "Golden Gate" exige uma ponte de 50 ou mais unidades. |
| **Stone Bridge** | [NC] | — | Não foi confirmado se existe uma ponte de pedra distinta no jogo base. O wiki só documenta "Wooden Bridge/Bridges". |
| **Tunnel** (túnel) | 4 pedra por unidade, 3 de trabalho por unidade | Velocidade de estrada de terra | Atravessa montanhas. Não há limite de comprimento documentado. |

Estradas diagonais usam o dobro dos quadrados mas encurtam a rota cerca de 41% [Com].

### 4.4 Armazenamento, mercados e comércio (F5)

| Edifício | Trabalho | Troncos | Pedra | Ferro | Trabalhadores | Tamanho | Capacidade | Raio |
|---|---|---|---|---|---|---|---|---|
| **Stock Pile** (pilha) | [NC, gratuito segundo a GamePressure] | 0 | 0 | 0 | 0 | 2×2 a 10×10 | 250 por quadrado | — |
| **Storage Barn** (celeiro) | 60 | 48 | 16 | 0 | 0 | 5×6 | 6000 | — |
| **Market** (mercado) | 100 | 58 | 62 | 40 | Até **25 vendedores** | [NC] | 10 000 | **90** (diâmetro) |
| **Trading Post** (posto de comércio) | [NC] | 82 | 80 | 40 | Trabalhadores ("traders") necessários, número exato [NC] | [NC] | 20 000, depois 60 000 (1.0.2) | — |

- **Storage Barn:** os produtores entregam a produção no armazém mais próximo. Quanto mais perto, mais depressa voltam ao trabalho.
- **Market:**
  - Os vendedores trazem bens dos armazéns para o mercado com carrinhos de 500.
  - Os cidadãos dentro do raio preferem abastecer-se no mercado.
  - O mercado nivela a variedade de comida, o que tem efeito na saúde.
  - O poço decorativo do mercado **não** apaga fogos.
  - Conta como edifício de "felicidade" (compras).
- **Trading Post:**
  - Tem de ficar junto de um **rio grande** ligado ao rio principal. Rios pequenos e lagos isolados não recebem barcos.
  - Os trabalhadores levam bens dos armazéns para o posto, segundo os alvos de stock definidos pelo jogador.
  - Mais postos significa mais visitas.

### 4.5 Serviços municipais (Town Services, F6)

| Edifício | Trabalho | Troncos | Pedra | Ferro | Trabalhadores | Capacidade | Efeito |
|---|---|---|---|---|---|---|---|
| **Well** (poço) | 80 | 4 | 40 | 0 | 0 | — | Fonte de água para combater incêndios. Os cidadãos param junto dele (idle). A conquista "Firefighter" exige 20 poços. |
| **School House** (escola) | 80 | 50 | 16 | 16 | 1 professor | 20 alunos | Educação. A GamePressure dá 82/80/40, um provável erro de cópia do Trading Post [Conf]. |
| **Hospital** | 150 | 52 | 78 | 32 (a GamePressure dá 40) [Conf] | 1 médico | 30 doentes | Cura doenças. Usa ervas, quando existem, para curar melhor. Põe os doentes em quarentena enquanto tiver médico [Com]. |
| **Town Hall** (câmara) | 160 | 63 (a GamePressure dá 62) | 124 | 48 | 0 | — | Estatísticas, ledger e gráficos. Necessária para receber nómadas. |
| **Chapel** (capela) | 150 | 50 | 130 | 30 | 1 clérigo | Felicidade para até 200 cidadãos | Com capelas suficientes, todos vão à igreja. Aumenta a felicidade "rapidamente". |
| **Cemetery** (cemitério) | 1 por unidade de área | 0 | 1 por unidade de área | 0 | 0 | Depende da área | Terreno plano, de 7 a 20 unidades por lado. Ver secção 8. |

**Herbalist (ervanário)** está na categoria de produção de recursos. Ver 4.7.

### 4.6 Produção de alimentos (Food Production, F7)

| Edifício | Trabalho | Troncos | Pedra | Ferro | Trabalhadores | Tamanho | Raio |
|---|---|---|---|---|---|---|---|
| **Crop Field** (campo agrícola) | 0 | 0 | 0 | 0 | Automático pela área (ver tabela), ajustável | 4 a 15 por lado | — |
| **Orchard** (pomar) | [NC, provavelmente gratuito] | — | — | — | Automático pela área | Até 15×15 | — |
| **Pasture** (pasto) | [NC] | — | — | — | Pastores (herders), automático pela área | Até 20×20 | — |
| **Fishing Dock** (cais de pesca) | 45 | 30 | 16 | 0 | Até 4 (basta 1) | [NC] | Área de água no círculo; raio numérico [NC] |
| **Hunting Cabin** (cabana de caça) | 45 | 54 | 12 | 0 | 4 (infobox) ou 3 (texto) [Conf] | [NC] | **67,5** (diâmetro) |
| **Gatherer's Hut** (cabana de recolector) | 45 | 30 | 12 | 0 | 4 | [NC] | **60** (diâmetro) |

**Trabalhadores atribuídos pela área do campo** [C, wiki "Crop Field"]:

| Área | Formato | Agricultores | Quadrados por agricultor |
|---|---|---|---|
| 16 | 4×4 ou 2×8 | 1 | 16 |
| 56 | 4×14 ou 7×8 | 1 | 56 |
| 60 | 4×15, 5×12 ou 6×10 | 2 | 30 |
| 112 | 8×14 | 2 | 56 |
| 117 | 9×13 | 3 | 39 |
| 168 | 12×14 | 3 | 56 |
| 169 | 13×13 | 4 | 42,25 |
| 225 | 15×15 | 4 | 56,25 |

- Regra implícita: cerca de 1 agricultor por cada 56 quadrados.
- Em condições ótimas (junto a celeiro e casa), um agricultor serve 80–90 quadrados e produz cerca de 600 de comida por ano [C, wiki].
- Os jogadores sugerem 2 agricultores por 15×15 em climas amenos e 3 em climas duros [Com]. Outro guia recomenda campos 11×11 [Com].

**Trabalhadores atribuídos pela área do pomar** [C, wiki "Orchard"]:

| Área | Formato | Agricultores |
|---|---|---|
| 16 | 4×4 | 1 |
| 72 | 6×12 ou 8×9 | 1 |
| 75 | 5×15 | 2 |
| 144 | 12×12 | 2 |
| 150 | 10×15 | 3 |
| 225 | 15×15 | 3 |

- As árvores ficam espaçadas 2 tiles na direção norte-sul e 1 tile na direção oeste-este.
- Exemplo: um pomar 15×13 tem 45 árvores, enquanto nove pomares 5×4 numa área de 15×12 têm 54.
- Recomenda-se 15×4 em vez de 4×15 por causa da orientação [Com e wiki].

**Pastos: espaço por animal e capacidade** [C, wiki "Pasture" e GamePressure]. Cada animal precisa de 20 tiles (vaca), 16 (ovelha) ou 6 (galinha).

| Área | Formato | Pastores | Vacas | Ovelhas | Galinhas |
|---|---|---|---|---|---|
| 49 | 7×7 | 1 | 2 | 3 | 8 |
| 180 | 9×20 / 10×18 / 12×15 | 1 | 9 | 11 | 30 |
| 192 | 12×16 | 1 | 9 | 12 | 32 |
| 198 | 11×18 | 1 | 9 | 12 | 33 |
| 200 | 10×20 | 2 | 10 | 12 | 33 |
| 400 | 20×20 | 2 | 20 | 25 | 66 |

Só se pode ter um tipo de animal por pasto.

### 4.7 Produção de recursos e ofícios (Resource Production, F8)

| Edifício | Trabalho | Troncos | Pedra | Ferro | Trabalhadores | Raio | Função |
|---|---|---|---|---|---|---|---|
| **Wood Cutter** (lenhador) | 45 | 24 | 8 | 0 | **1** | — | 1 tronco → 3 lenha (não educado) ou 4 (educado). |
| **Forester Lodge** (guarda-florestal) | 45 | 32 | 12 | 0 | 4 | **61** (diâmetro) | Planta e corta árvores. Modos: plantar, cortar ou ambos. Desde a 1.0.2 não corta pomares. Árvores recém-plantadas só podem ser cortadas após "alguns anos". |
| **Herbalist** (ervanário) | 45 | 30 | 12 | 0 | 2 | **62** (diâmetro) | Recolhe ervas na floresta. A produção depende da **densidade de árvores maduras**, não da idade. |
| **Blacksmith** (ferreiro) | 90 | 55 | 32 | 32 | 1 | — | Ver receitas abaixo. |
| **Tailor** (alfaiate) | 80 | 32 | 48 | 16 (a GamePressure dá 18) [Conf] | 1 | — | Ver receitas abaixo. |
| **Tavern** (taberna) | 90 | 52 | 12 | 20 | 1 cervejeiro | — | Ver receitas abaixo. Também é um edifício de felicidade (entretenimento). |
| **Mine** (mina) | 100 | 48 | 68 | 0 | Até **30** mineiros, sem rendimentos decrescentes | — | Ferro ou carvão. Junto a montanhas. |
| **Quarry** (pedreira) | 100 | 80 | 40 | 0 | Até **30** canteiros (infobox). O texto diz "15 por omissão" [Conf] | — | Pedra. |

**Notas do Herbalist:**
- As ervas só aparecem sob árvores totalmente crescidas e em floresta natural mais antiga. As árvores plantadas pelo guarda-florestal não têm ervas (página "Forest") [Conf com "Tips", que diz que funcionam sob qualquer árvore madura].

**Receitas do Blacksmith:**
- Ferramenta de ferro: 1 ferro + 1 tronco.
- Ferramenta de aço: 1 ferro + 1 tronco + 1 carvão.
- Produz 1 ferramenta por ciclo (não educado) ou 2 (educado).
- A produção de aço para se houver pouca lenha, porque os cidadãos queimam carvão para aquecimento.
- Há um risco raro de morte por queimadura.

**Receitas do Tailor:**
- Hide Coat: 2 couro.
- Wool Coat: 2 lã.
- Warm Coat: 2 couro + 2 lã.
- Produz 1 casaco por ciclo (não educado) ou 2 (educado).

**Receitas da Tavern:** cada lote produz **10 ale** a partir de:
- 100 trigo, ou
- 60 bagas, ou
- 30 de uma fruta de pomar (maçã, cereja, ameixa, pera ou pêssego).

Ter mais variedade de bebidas aumenta mais a felicidade [Com, GamePressure].

**Notas da Mine:**
- Educado: 2 ferro ou 4 carvão por ciclo. Não educado: 1 ferro ou 3 carvão.
- Com ferramentas, o mineiro produz cerca de 5× mais depressa.
- A infobox indica "max production 3500 iron / 7000 coal". O mais provável é que seja a capacidade total do jazigo antes de se esgotar [NC quanto à interpretação].
- Ao remover a mina fica um buraco, e o terreno fica inutilizável para sempre.

**Notas da Quarry:**
- A pedra esgota-se.
- Ao remover a pedreira fica um buraco, e o terreno fica inutilizável para sempre.

**Recolha manual** (botões do menu de remoção e recolha, F9) [C, wiki]:
- Árvore adulta: 2 troncos (não educado) ou 3 (educado). Árvores parcialmente crescidas dão menos.
- Pedra solta: 2 de pedra por tile de rocha.
- Depósito de ferro à superfície: 2 de ferro.

Estes recursos de superfície esgotam-se. Depois disso, só minas e pedreiras os produzem.

### 4.8 Remoção e destruição (F9)

Ferramentas para:
- cortar árvores;
- recolher pedra e ferro;
- limpar (clear);
- demolir edifícios;
- cancelar ou recuperar ("reclaim").

Desde a 1.0.2, o "cancel removal" e o "reclaim" já não restauram edifícios danificados.

---

## 5. Economia e logística

### 5.1 Movimento de bens

**Princípio.** Não há transporte automático. **Tudo é carregado por cidadãos a pé**: 100 de peso por viagem, e 500 para vendedores e comerciantes com carrinho de mão.

**Cadeia típica:**
1. O produtor (por exemplo, o caçador) leva a produção ao armazém adequado mais próximo (barn ou pilha).
2. Os trabalhadores redistribuem materiais para obras e oficinas.
3. Os vendedores levam bens dos armazéns para o mercado.
4. Os cidadãos levam comida e lenha do mercado (se a casa estiver no raio) ou do armazém mais próximo para casa.

**Consequências de desenho:**
- A localização dos armazéns domina a produtividade. O wiki diz que um produtor perto de um celeiro "returns to work faster".
- A boa prática é espalhar celeiros e pilhas junto a casas e oficinas.
- A eficiência do ferreiro depende explicitamente da distância à pilha e ao celeiro mais próximos.

**Pathfinding [C, artigo técnico do banished-wiki "Pathfinding"].**
- O jogo usa **A\*** para o movimento.
- Usa também um **mapa de acessibilidade por flood-fill** para saber rapidamente se dois pontos estão ligados. Este mapa é recalculado quando se alteram edifícios ou pontes.
- Custos de caminho, do mais barato para o mais caro: estradas, terreno aberto, áreas de campo e pilha, árvores e rochas.
- Água e edifícios são intransitáveis.
- O autor refere cerca de 350 linhas de C++ para este sistema.
- Há uma ferramenta "Paths" (F2, depois 7) para visualizar rotas.

### 5.2 Mercado

O mercado é um depósito centralizado com raio de 90 (diâmetro) e até 25 vendedores.
- Mais vendedores significa mais fluxo de bens do armazém para o mercado.
- Dentro do raio, os cidadãos preferem abastecer-se no mercado: comida, lenha, roupa, ferramentas, ervas e ale.
- Efeito de saúde [Com, worldofbanished]: um celeiro que só tem alguns tipos de comida deixa os cidadãos que dependem dele com menos saúde. O mercado agrega todos os tipos e nivela a saúde. Cidadãos fora de qualquer raio de mercado podem descer para 1–2 corações mesmo numa vila "de 5 corações".

### 5.3 Posto de comércio e mercadores

**Chegada.**
- Os mercadores chegam de **barco**, pelo rio grande.
- Frequência: "todos os anos ou dois" (GamePressure). Outra estimativa é cerca de 1 visita por ano por posto [Com].
- Cada posto tem o seu próprio temporizador, por isso mais postos significa mais visitas [Com].
- O barco fica cerca de **uma estação (3 meses)** [Com].
- Um ícone azul no canto inferior direito avisa da chegada.

**Tipos de mercador** (5, segundo um guia da Steam e o fórum da GOG) [Com]:

| Mercador | Vende | Compra |
|---|---|---|
| Food (comida) | Comida | "Tudo". Compra bens de pilha (matérias-primas) a preço reduzido. |
| Goods / Resource (bens) | Ale, casacos, combustível, ferro, troncos, pedra, têxteis, ferramentas (e carvão) | Os mesmos |
| General (geral) | Tudo exceto sementes e gado | "Tudo" |
| Seed (sementes) | Sementes | Casacos, combustível, ferro, troncos, pedra, têxteis, ferramentas. **Não aceita comida.** |
| Livestock (gado) | Vacas, ovelhas, galinhas | Igual ao de sementes. **Não aceita comida.** |

Só os mercadores General e Food aceitam comida como pagamento.

**Interface do posto** (4 separadores, segundo a GamePressure):
1. **Armazém do posto.** O jogador define quanto de cada recurso os trabalhadores devem levar para o posto. Os alvos podem ir até 9999.
2. **Troca.** Bens do mercador à esquerda e do jogador à direita. Tem de haver equilíbrio de valor, e há um aviso se o jogador estiver a pagar a mais. O botão **Dismiss** manda o mercador embora.
3. **Compra automática.** Compra a granel de forma automática, à chegada ou à partida do mercador.
4. **Encomendas.** Pede ao mercador um item que ele traz na **próxima visita** desse mercador. A encomenda custa +25% (truncado). Desde a 1.0.4, a UI expande automaticamente para encomendas.

**Riscos e outros efeitos.**
- Os mercadores podem trazer **doenças**, com menos probabilidade do que os nómadas [Com].
- Estruturas na água (o próprio posto, pontes) reduzem a pesca na área [Com].
- O Trading Post conta como edifício de felicidade (compras).

**Conquistas ligadas ao comércio:** Trader (50 000 bens trocados), Master Trader (100 000), Isolationist (300 habitantes sem posto de comércio) e Exports (500 ale, 300 ferramentas de aço e 200 Warm Coats no posto).

### 5.4 Produção e consumo de referência

Todos estes valores são comunitários e não verificados: vêm da página "Tips" do banished-wiki, que avisa que são estimativas.

| Fonte | Produção por ano |
|---|---|
| **Consumo de um cidadão** (incluindo crianças) | Cerca de 100 de comida |
| Cais de pesca bem colocado | 500–600 por pescador. Cerca de 2400 com 4 trabalhadores. |
| Recolector ótimo | Cerca de 750 por pessoa. Cerca de 3000 por cabana de 4. A mesma página também diz "até 3000 por estação" [Conf]. |
| Caçador | Cerca de 1200 por cabana (3 trabalhadores). Limitado a **1 abate a cada 2 meses por cabana** [C, wiki]. |
| Combinação caça + recolha + ervanário | Cerca de 4200 |
| Campo 15×15 | Cerca de 1200 (4 trabalhadores). Em ótimas condições, cerca de 600 por agricultor [C, wiki "Crop Field"]. |
| Pasto | Cerca de 1000 (2 trabalhadores). Valores de tabela com 4 trabalhadores: galinhas 3634, ovelhas 4580, vacas 3880. |
| Primeira colheita agrícola | 2–4 anos depois de plantar (wiki "Food"). Inclui o tempo até obter sementes e preparar o campo. |

---

## 6. Agricultura

### 6.1 Campos (Crop Fields)

**Sementes.**
- Desbloqueiam o tipo de cultura e **não são consumidas**.
- Nas dificuldades Easy e Medium vêm algumas no início (dependem da seed). Na Hard não há nenhuma.
- As restantes compram-se ao mercador de sementes ou ao mercador geral por 2500 cada.

**Ciclo anual:**
1. A plantação começa no **início da primavera**. Não se pode plantar antes da primavera.
2. As culturas crescem durante a primavera e o verão.
3. A colheita faz-se no **fim do verão e no outono**. O trabalho agrícola "começa no início da primavera e acaba no fim do outono" (GamePressure).
4. No inverno não há agricultura, e os agricultores passam a trabalhadores.

**Colheita antecipada.** Há um botão para colher antes do tempo se os agricultores não conseguirem terminar antes do inverno, mas o rendimento é menor. Numa praga, deve-se colher imediatamente para salvar parte da comida.

**Geada e temperatura** [C, wiki "Weather"]:
- O tempo é parcialmente aleatório. Pode estar acima de cerca de 65–69 °F até ao fim do outono, e pode haver vagas de frio abaixo de zero até meio da primavera.
- Uma muda plantada com temperatura demasiado baixa **congela e reduz o rendimento**.
- Uma geada precoce no fim do outono **mata as culturas não colhidas**.

**Diferenças entre culturas** [C e Com]:
- **Feijão:** cresce mais depressa, atinge cerca de 100% no verão e é colhido no início do outono. É o de maior rendimento [Com].
- **Abóbora-menina (squash):** muito resistente ao frio. Sobrevive até cerca de −2 °C ou à geada do fim do outono, mas não é imune.
- **Couve:** beneficia de calor precoce que dure até meio do outono [Com].
- **Abóbora (pumpkin):** cresce mais devagar [Com].
- O tempo de crescimento numérico de cada cultura não foi encontrado [NC].

**Estratégia recomendada.** Cultivar vários tipos protege contra vagas de frio e contra pragas.

**Solo e rotação.**
- A degradação do solo **não está implementada** (confirmado pelo desenvolvedor, segundo o wiki).
- Também não há rotação de culturas como mecânica.
- **No entanto**, replantar a mesma cultura no mesmo local **aumenta muito a probabilidade de praga** [C, wiki "Infestation"].

### 6.2 Pomares (Orchards)

- 8 árvores: maçã, cereja, castanha, pera, noz-pecã, pêssego, ameixa e noz.
- Cerca de **4 anos** até produzirem fruta.
- Árvores mais velhas produzem mais, mas acabam por morrer e têm de ser replantadas (os agricultores fazem-no).
- Estão sujeitos a pragas.
- **Atenção:** o círculo de um lenhador ou guarda-florestal que cubra um pomar pode cortar as árvores. A 1.0.2 corrigiu isto para os guarda-florestais.
- Os 3 frutos secos (castanha, noz-pecã, noz) contam como proteína. Os restantes contam como fruta.

### 6.3 Gado (Pastures)

**Animais e produtos:**

| Animal | Produtos | Preço (aleatório / encomenda) |
|---|---|---|
| Vaca | Carne de vaca + couro | 800 / 1000 |
| Ovelha | Carneiro + lã | 600 / 750 |
| Galinha | Ovos + carne de galinha | 400 / 500 |

**Obtenção.** Nas dificuldades Medium e Hard o gado só se obtém no Trading Post. Na Easy começa-se com um rebanho.

**Reprodução e gestão:**
- O rebanho cresce até à capacidade do pasto.
- Os pastores abatem o excedente e recolhem os produtos (ovos e lã de forma contínua).
- O ritmo de reprodução numérico não foi encontrado [NC].

**Dividir um rebanho (Split):**
- Exige pelo menos 10 animais, ou mais de 10 segundo outra fonte [Conf].
- Exige outro pasto com espaço.
- A 1.0.3 corrigiu um erro em que dividir ou esvaziar rebanhos sobrelotava pastos pequenos.

**Esvaziar ou abater.** Pôr o contador de animais a 0 faz o pastor abater o rebanho [Com].

**Doença do gado.** É um "desastre" (desligável). Recomenda-se mover os animais para outro pasto e isolá-los [GamePressure].

**Conquista "Livestock":** 60 vacas, 75 ovelhas e 180 galinhas.

### 6.4 Florestas, recolha, caça e pesca

**Árvores:**
- Uma árvore leva **2 anos** a crescer até ao tamanho máximo (wiki "Tree"). Outra página do wiki diz "alguns anos" antes de poder ser cortada.
- Spawnam naturalmente junto de árvores maduras e acabam por cair de velhas.
- Recomenda-se repor o guarda-florestal no modo "plant" a cada 5–10 anos [Com].

**Recolector:**
- Recolhe bagas, cogumelos, raízes e cebolas.
- A produção depende da **densidade de árvores maduras** no raio, não da idade. As mudas não contam.

**Caça:**
- Os veados vivem na floresta e evitam zonas povoadas, por isso a cabana deve ficar longe da vila [Com].
- Cada abate dá veado e couro.
- O limite é 1 abate a cada 2 meses por cabana, por isso 2 caçadores por cabana chegam [Com].
- **[Conf]** A página "Food" diz que os veados são finitos e que a caça excessiva os extingue. A página "Deer" diz que a sobre-caça não ocorre.
- Os veados que entram em campos e pomares são cosméticos.

**Pesca:**
- Funciona todo o ano.
- O rendimento aumenta com o número de tiles de água no círculo e com o tipo de água: riacho (pior), rio, lago (melhor).
- Outras docas, postos de comércio e pontes na área reduzem a produção.
- Sobrepor áreas pode esgotar o peixe ("extinção").

---

## 7. Estações e meteorologia

### 7.1 Calendário

O ano tem **12 meses-estação**:

| Estação | Meses |
|---|---|
| Primavera | Early Spring, Spring, Late Spring |
| Verão | Early Summer, Summer, Late Summer |
| Outono | Early Autumn, Autumn, Late Autumn |
| Inverno | Early Winter, Winter, Late Winter |

O ano novo começa depois do Late Winter.

**Duração.** O wiki diz que a 10× um ano dura cerca de 10 minutos sem pausas [C, wiki, mas com confiança média: o valor a 1× não foi confirmado].

**Velocidades disponíveis:** pausa, 1×, 2×, 5× e 10×.

### 7.2 Características das estações [C, wiki "Seasons"]

- **Primavera:** plantação. Ainda pode nevar até "Spring" e pode haver geada até meio da primavera. A hipotermia deixa de ocorrer.
- **Verão:** as reservas de comida estão no **mínimo**, sobretudo no fim do verão. É a época de maior risco de fome. Pode haver "dry summers" (não-desastre).
- **Outono:** colheitas, a estação "mais fácil". Uma geada precoce no Late Autumn mata as culturas não colhidas e prolonga o inverno.
- **Inverno:**
  - Não há agricultura e a comida desce.
  - Há risco de congelamento, que exige lenha, reservas e casas.
  - A roupa ajuda no exterior, mas sem casa aquecida os cidadãos acabam por congelar.
  - Pode haver "harsh winters" (não-desastre).
  - Os trabalhadores limitam as deslocações longas (1.0.2).

### 7.3 Temperatura, calor e combustível

**Temperatura.** O jogo mostra a temperatura (em °F por omissão). O limiar de hipotermia é **45 °F** [C].

**Clima.** O clima escolhido (Mild, Fair, Harsh) desloca as temperaturas e a duração do frio [NC quanto aos valores].

**Lenha por casa e por inverno [Conf]:**
- Casa de madeira: cerca de 25–30.
- Casa de pedra: cerca de 15–20 (entre metade e 1/3 menos).
- Pensão: o mesmo que uma casa de madeira para o edifício inteiro.

**Carvão.** Também é combustível doméstico. Os cidadãos queimam carvão quando falta lenha, o que pode bloquear a produção de aço.

**Calor da roupa:**
- Hide Coat e Wool Coat: "Fair".
- Warm Coat: "Excellent".
- Roupa "Ragged": menos proteção.
- Os valores numéricos (tempo extra no frio) não foram encontrados [NC].

**Tempo atmosférico.** Inclui chuva, neve e tornados.

---

## 8. Saúde, felicidade, doença e morte

### 8.1 Saúde (corações)

**Dieta.** Há 4 grupos alimentares: proteína, cereais, vegetais e fruta. Para ter **5 corações**, o cidadão precisa de comer regularmente dos 4 grupos [Com forte; um guia da Steam e o fórum worldofbanished concordam].
- Ter vários alimentos do **mesmo** grupo provavelmente não soma ("conta como 1") [Com].
- A falta intermitente de um grupo baixa a saúde.

**Ervas.**
- Compensam a falta de grupos alimentares.
- Um cidadão com pouca saúde vai ao ervanário (que tem de estar **com pessoal**) se conseguir obter uma erva de um armazém. Recupera 0,5 coração (ervanário não educado) ou 1 coração (educado).
- O consumo de ervas desce à medida que a dieta melhora.

**Hospital e médico.** Reduzem a propagação das doenças e a probabilidade de morte, e curam doenças. Usam ervas para curar melhor.

**Outros fatores que baixam a saúde:** frio, fome e doença.

**Efeito da saúde.**
- Saúde alta aumenta a **resistência a surtos**: cidadãos pouco saudáveis aumentam a probabilidade de doença.
- Saúde baixa causa mais idle e mais morte por doença.

**Conquista "Healthy":** 10 anos de saúde total com 100 ou mais habitantes.

### 8.2 Felicidade (estrelas)

**Fatores** (lista do desenvolvedor no devlog de 18/07/2013, anterior ao lançamento, mais o wiki).

O que está confirmado pelo wiki ("Citizens"): mercados, poços, tabernas, postos de comércio, cemitérios e capelas aumentam a felicidade; minas e pedreiras perto de casa diminuem-na; nascimentos e casamentos aumentam-na; mortes, doença, fome e frio diminuem-na.

Duas partes da tabela abaixo são **[inferido]**:
- A associação de edifícios a categorias (por exemplo, poço = segurança, taberna = entretenimento). O devlog enumera as categorias, mas não atribui edifícios a cada uma.
- O sentido do efeito de vários fatores do devlog (mudanças de emprego, tempo de trabalho, construção perto de casa, distância ao trabalho). O devlog lista-os sem dizer se aumentam ou diminuem a felicidade.

| Aumenta | Diminui |
|---|---|
| Casar | Morte de familiar. Dura "alguns anos" e depende da causa. É mitigada por um cemitério com espaço. |
| Ter filhos (nascimentos) | Doença, fome, frio |
| Roupa melhor | Mudanças frequentes de emprego |
| Variedade de comida (efeito ligeiro [Com]) | Muito tempo de trabalho e casa longe do trabalho |
| Edifícios de "entretenimento" (taberna, ale), "espiritualidade" (capela, cemitério), "compras" (mercado, posto de comércio), "segurança" (poço), "saúde" | Edifícios "eye sore" perto de casa: **minas e pedreiras** |
| Disponibilidade de bens | Construção nova perto de casa |
| Tipo e localização da casa | Desastres |
| Visitar ou viver perto dos edifícios de serviço | — |

**Detalhes:**
- Alguns fatores contam por **proximidade** e outros por **visita** (devlog).
- **Ale:** consumir aumenta a felicidade.
- **Capela:** dá felicidade até 200 cidadãos cada.
- **Cemitério:** viver perto de um cemitério aumenta a felicidade (wiki "Citizens"). Se não houver espaço de sepultura quando alguém morre, a família fica mais triste durante algum tempo e recupera ao fim de alguns anos.
- **Efeito na produção.** Pouca felicidade significa mais ociosidade e menor produção. Os valores exatos não foram encontrados [NC].
- **Conquista "Smiles all Around":** 10 anos de felicidade total com 100 ou mais habitantes.

**Nota de design.** O desenvolvedor reequilibrou o sistema em 2013 porque "a felicidade era muito baixa até a vila estar muito madura". O objetivo passou a ser que vilas pequenas começassem relativamente felizes.

### 8.3 Doenças e epidemias

**Origem:**
- Espontânea: uma doença pode sempre surgir.
- A probabilidade aumenta com **cidadãos pouco saudáveis**, com o **Trading Post** (mercadores) e sobretudo com **nómadas** ("significantly raises the risk", wiki).

**Propagação.** Por **proximidade** entre cidadãos e em função da saúde de cada um.
- Os doentes que andam pela vila (para casa ou para o hospital) contagiam pelo caminho.
- Recomendações dos jogadores: hospitais na periferia e vários hospitais para encurtar distâncias.

**Tratamento:**
- O hospital (30 vagas, 1 médico) põe os doentes em quarentena e cura-os, de forma mais eficaz com ervas.
- Os ervanários **não** curam epidemias; só melhoram a saúde, o que reduz a probabilidade de surto [Com].
- Um cidadão normalmente não volta a apanhar a mesma doença no mesmo surto, mas pode apanhá-la num surto posterior [Com].

**Doenças identificadas** [Com: lista de um jogador, citando um vídeo do YouTube de 2015. Os parâmetros parecem vir de ficheiros de dados do jogo, mas não estão confirmados oficialmente. O wiki só nomeia influenza e peste]:

| # | Doença | Probabilidade de morte | Tempo entre transmissões | Raio de infeção | "Chance of acquiring" (peso) |
|---|---|---|---|---|---|
| 1 | Peste (Plague) | 1 em 3 | 0,85 | 12 | 1 |
| 2 | Cólera | 1 em 4 | 0,9 | 12 | 5 |
| 3 | Varíola (Smallpox) | 1 em 5 | 0,85 | 8 | 50 |
| 4 | Tuberculose | 1 em 8 | 0,8 | 8 | 20 |
| 5 | Sarampo (Measles) | 1 em 10 | 0,75 | 8 | 30 |
| 6 | Tifo (Typhus) | 1 em 12 | 0,75 | 8 | 40 |
| 7 | Escarlatina | 1 em 15 | 0,7 | 8 | 50 |
| 8 | Febre-amarela | 1 em 20 | 0,65 | 8 | 60 |
| 9 | Disenteria | 1 em 25 | 0,55 | 8 | 80 |
| 10 | Papeira (Mumps) | 1 em 35 | 0,5 | 8 | 90 |
| 11 | Gripe (Influenza) | 1 em 50 | 0,6 | 8 | 100 |
| 12 | Difteria | 1 em 80 | 0,55 | 8 | 80 |

A tuberculose é reportada como de propagação muito rápida [Com].

### 8.4 Fome (starvation)

- Com comida insuficiente, os cidadãos primeiro "desejam" comida, com o ícone de garfo e faca sobre o cidadão ou a casa. Se a situação não melhorar, morrem.
- A fome reduz a felicidade e a saúde.
- Na 1.0.2 foi corrigido um ciclo infinito de cidadãos com fome ou frio presos na mesma tarefa.

### 8.5 Congelamento (hipotermia)

Abaixo de 45 °F, sem chegar a uma casa com combustível, o cidadão arrisca morrer. A roupa só prolonga o tempo. Ver 2.3 e 7.3.

### 8.6 Cemitério e lápides

- **Custo:** 1 trabalho e 1 pedra por unidade de área. Tem de ser em terreno plano, de 7 a 20 unidades por lado.
- **Efeito:** se houver espaço no momento da morte, reduz a perda de felicidade da família. Viver perto também ajuda.
- **Decaimento das lápides:**
  - Na versão 1.0 decaíam em 13–17 anos.
  - Na **1.0.2** passaram a decair em **4–6 anos**, e as lápides existentes ficaram com metade do tempo.
  - O wiki diz "aproximadamente uma geração".
- **Demolição:** destruir o cemitério remove os muros, mas não as lápides.
- **Conquista "Tombstone":** 400 sepulturas.

---

## 9. Desastres

O toggle "Disasters" afeta apenas os itens marcados como desastre.

| Evento | Desastre? | Mecânica |
|---|---|---|
| **Incêndio** | Sim | Começa em casas, celeiros, mercados, alfaiates e ferreiros. Há relatos de fogo até em casas vazias. Ver regras abaixo. |
| **Tornado** | Sim | Destrói vegetação, edifícios e cidadãos no seu percurso, deixando um "rasto de destruição". Frequência numérica [NC]. |
| **Praga nas culturas** (infestation/blight) | Sim | Destrói **toda** a colheita do campo ou pomar. Propaga-se a campos vizinhos com a **mesma** cultura. A probabilidade sobe ao repetir a mesma cultura no mesmo sítio. Mitigação: alternar culturas e separar campos iguais. Reação: colher imediatamente. |
| **Doença do gado** | Sim | Isolar o rebanho noutro pasto. |
| Epidemias em cidadãos | Não | Ver 8.3. |
| Fome, hipotermia | Não | — |
| Invernos duros, verões secos | Não | — |
| Acidentes de trabalho | Não | Desabamentos em minas, afogamento, queimaduras na forja, quedas, etc. |

**Regras do incêndio:**

- **Salto entre edifícios.** O fogo salta entre edifícios até cerca de 4–5 tiles, por isso espaçamentos maiores reduzem o risco.
- **Propagação.** É mais provável quando o edifício está rodeado de fogo por vários lados. A madeira arde mais facilmente do que a pedra, o que está bem suportado para casas.
- **Edifícios que provavelmente não ardem:** pilhas, campos, pomares e pastos.
- **Combate ao fogo:** os cidadãos levam água de poços e de rios ou lagos próximos. Desde a 1.0.2:
  - os bombeiros correm a alta velocidade;
  - quem trabalha perto para o que está a fazer para ajudar;
  - também combatem não-trabalhadores;
  - podem combater o mesmo fogo até **50 cidadãos**;
  - só a doença, o frio ou a fome os tiram do combate;
  - a água é procurada **apenas perto do fogo**, por isso fogos no interior precisam de poços;
  - levar água suficiente reduz a probabilidade de propagação;
  - o edifício em chamas recebe prioridade alta.
- **Prioridade manual.** A ferramenta "Increase Priority" pode marcar o edifício a arder ou o poço.
- **Conquista "Firefighter":** 20 poços.

---

## 10. Nómadas, crescimento populacional, Câmara Municipal e conquistas

### 10.1 Nómadas

- **Requisito:** é preciso uma **Town Hall**. O Trading Post também é mencionado no devlog de 2012 como meio de decidir sobre imigrantes, mas no jogo lançado isto é feito na Câmara.
- **Chegada:** grupos aparecem periodicamente e esperam diante da Câmara. O jogador aceita ou recusa no separador "Nomads".
- **Tamanho do grupo:** cerca de **10–30% da população atual** [C, wiki]. A GamePressure diz "no máximo 30%". Depois de uma recusa, o grupo seguinte tende a ser menor.
- **Perfil dos nómadas:**
  - chegam felizes;
  - **sem educação** e **sem ferramentas**;
  - com roupa "Fair" ou "Ragged";
  - com risco elevado de trazer **doenças**.
- **Recomendações:** ter um hospital antes de aceitar, e ter comida e casas suficientes. Uma pensão serve de alojamento temporário.
- **Conquista "Immigrants":** 200 nómadas numa só vila.

### 10.2 Crescimento populacional

- O crescimento vem de **nascimentos** (exigem casas vazias e boas condições, ver 2.2) e de **nómadas**.
- Riscos típicos:
  - envelhecimento sincronizado ("death waves");
  - crescer demasiado rápido para a comida e a lenha disponíveis;
  - crescer demasiado devagar e a vila morrer de velhice.
- A dificuldade principal do jogo é **demográfica e logística**, não monetária. A crítica elogiou a ausência de dinheiro.

### 10.3 Câmara Municipal (Town Hall): estatísticas

- Custo: 160 trabalho, 63 troncos, 124 pedra, 48 ferro. Não precisa de trabalhadores.
- Desbloqueia registos e ledger com séries temporais de **1, 2, 5, 10, 25, 50 e 100 anos**:
  - população (adultos, estudantes, crianças);
  - reservas de recursos e de comida;
  - produção;
  - estado atual (empregos, saúde, felicidade, educação, produção de comida).
- Também tem o painel de nómadas e o painel de comércio (animais e culturas comprados).
- Mostra famílias e casas.
- A 1.0.5 acrescentou têxteis à UI e aos gráficos da Câmara.

### 10.4 Conquistas (resumo)

A lista do wiki está datada de 2013. As conquistas são guias de progressão e não têm efeito no jogo.

- **População:**
  - Settlement, Village, Town: 300, 600 e 900 habitantes.
  - Immigrants: 200 nómadas.
  - Established: 300 habitantes após 100 anos.
  - Tenure: 500 habitantes após 200 anos.
  - Uneducated: 300 habitantes sem escolas.
  - Isolationist: 300 habitantes sem posto de comércio.
  - One with Nature: 400 habitantes sem campos, pomares nem pastos.
- **Bem-estar:** Healthy e Smiles all Around: 10 anos de saúde ou felicidade total com 100 ou mais habitantes.
- **Comércio:** Trader (50 000), Master Trader (100 000), Exports.
- **Comida:**
  - Farmer: 3 tipos de gado, 8 sementes de campo e 8 de pomar.
  - Foodie: 2000 de comida de cada fonte num ano.
  - Food Variety: 8 culturas e 8 árvores num ano.
  - Livestock: 60 vacas, 75 ovelhas, 180 galinhas.
- **Construção:**
  - Builder: um de cada edifício.
  - Master Builder: 3 igrejas, 5 pensões, 4 mercados, 5 hospitais, 2 postos de comércio, 6 tabernas e uma câmara.
  - Built from Stone: 100 casas de pedra.
  - Golden Gate: ponte de 50 ou mais.
  - Highwaymen: 2000 tiles de estrada de pedra.
  - Firefighter: 20 poços.
- **Recursos:**
  - Smelter: 10 000 de ferro em 100 anos.
  - Stonework: 10 000 de pedra em 100 anos.
  - Lumberjack: 50 000 troncos em 100 anos.
  - Ready for Anything: stock simultâneo de 2000 lenha, 2000 troncos, 500 pedra, 500 ferro, 200 ferramentas, 200 casacos e 30 000 comida.
- **Força de trabalho:**
  - Jack of all Trades: todas as profissões ocupadas durante 5 anos, com 200 ou mais habitantes.
  - Mason and Miner: 2 pedreiras ou minas com 30 trabalhadores durante 3 anos.
  - Blacksmith: 200 ou mais adultos com ferramentas de aço durante 4 anos.
  - Educated: 200 adultos educados durante 4 anos.
  - Stylish: 200 ou mais com Warm Coats durante 4 anos.
  - Mountain Men: 50 pessoas durante 20 anos num mapa pequeno, montanhoso e com clima duro.
  - Tombstone: 400 sepulturas.

---

## 11. Controlos, interface e terreno

### 11.1 Controlos (por omissão) [C, wiki "Controls"]

**Câmara:**
- W, A, S, D: mover.
- Q, E: rodar.
- PgUp, PgDn: inclinar (pitch).

**Construção:**
- R, T: rodar a planta do edifício.
- F: alternar o desenho das casas.

**Tempo:**
- 1: abrandar.
- 2: pausa.
- 3: retomar.
- 4: acelerar.
- Velocidades: 1×, 2×, 5×, 10×.

**Menus da barra de ferramentas** (canto inferior direito):

| Tecla | Menu |
|---|---|
| F1 | Simulation Speed |
| F2 | Tools & Reports |
| F3 | Homes & Housing |
| F4 | Roads & Bridges |
| F5 | Storage, Markets & Trade |
| F6 | Town Services |
| F7 | Food Production |
| F8 | Resource Production |
| F9 | Removal & Destruction |
| Esc | Options |

**Tools & Reports** (teclas 1–0 dentro do menu F2):
1. Estatísticas da vila.
2. Registo de eventos (event log).
3. Mapa geral (overhead map).
4. Atribuição de profissões.
5. Limites de recursos.
6. Prioridade.
7. Caminhos (paths).
8. Posições de câmara guardadas.
9. Painel da Câmara Municipal.
10. Ajuda.

**Rato.** Desde a 1.0.2 há ações do rato configuráveis, com até 8 botões.

### 11.2 Visão geral da interface

**Barra de estado.** Mostra o resumo de recursos: população, comida, lenha, troncos, pedra, ferro, ferramentas, roupa, etc. Desde a 1.0.5 inclui também têxteis.

**Painéis de edifício.** Mostram os trabalhadores (atuais e máximo), a produção, o stock e botões para:
- pausar ou retomar;
- definir prioridade;
- escolher a produção (no ferreiro, alfaiate, guarda-florestal e taberna);
- dividir ou esvaziar o rebanho (pastos);
- colheita antecipada (campos).

**Outros elementos:**
- **Painel do cidadão:** ver 2.3.
- **Notificações:** chegada de mercadores e de nómadas, mortes, doença, desastres e alertas de fome e frio.
- **Escala dos ícones:** desde a 1.0.3, a escala dos ícones de estado é configurável.
- **Ícones de estado:** aparecem por cima de edifícios (sem trabalhadores, sem matérias-primas, desligado, em pausa, limite atingido, sem lenha) e de pessoas (frio, fome, sem ferramenta, doente, profissão sem local) [Com, salvo a existência do ícone de pausa, C]. Lista e fontes no doc 11.
- **Janelas:** são arrastáveis.
- **Objetivos:** desligáveis (FAQ).
- **Modos:** não há campanha nem multijogador. Há tutoriais: Getting Started, Survival, Food Production e Trade.

### 11.3 Terreno e terraformação

- O terreno é gerado proceduralmente a partir da seed: montanhas, vales, rios (grandes e pequenos), lagos e florestas.
- **Não há terraformação documentada.**
- **Rios:** só podem ser atravessados com pontes.
- **Montanhas:** atravessam-se com túneis. As pontes não podem entrar numa montanha.
- **Zonas de colocação:** minas junto a encostas e montanhas; pedreiras em zonas com pedra; postos de comércio só em rio grande; cais de pesca junto a água; cemitérios só em terreno plano.
- **Alterações permanentes:** remover uma mina ou pedreira deixa um buraco que inutiliza o terreno para sempre.
- **Limpeza do terreno:** árvores, pedras e ferro no local de construção são removidos pelos trabalhadores e ficam como recursos.
- **Funcionalidades planeadas e não implementadas:** cercas, muros e árvores plantadas manualmente pelo jogador (página "List of planned features").
- **Sistema de água e sede:** foi ponderado no devlog de 2013 (rega, rendimento dos poços, valas de irrigação) e **não foi implementado**.

---

## 12. Histórico de versões, mod kit e mods

### 12.1 Versões

| Versão | Data | Alterações principais |
|---|---|---|
| **1.0** | 18 fev 2014 | Lançamento (Windows). Data de lançamento anunciada a 9 jan 2014; o jogo já era divulgado no devlog desde 2012. Desenvolvido a solo desde agosto de 2011, com mais de 5500 horas de trabalho. |
| **1.0.1** | início de 2014 | Correção de falha ao gravar. Correção de crash do leitor de música. Correção de crash em placas sem depth textures. Switches de linha de comando /dx9, /dx11 e /windowed. |
| **1.0.2** | beta a 30 abr 2014; lançamento final aprox. maio de 2014 [NC] | **Grande revisão de equilíbrio**: combate a incêndios (ver secção 9) e comportamento de alimentação e aquecimento (ver 2.4). Lápides decaem em 4–6 anos em vez de 13–17. **Trading Post passa a 60 000** de capacidade. Correção da compra automática que sobrelotava postos. Guarda-florestais deixam de cortar pomares. Construtores deixam de dar a volta longa em pontes e túneis. Correções de estradas (remoção, terra e pedra). Desastres desligados nos tutoriais. Launcher gráfico, seleção de taxa de atualização e de adaptador gráfico. Verificação de CRC das gravações. Ficheiros temporários na gravação. |
| **1.0.3** | 20 jun 2014 | Correção de crash com edifícios sobrepostos. Correção da divisão e esvaziamento de rebanhos. Escala dos ícones de estado. Correção da desatribuição aleatória de trabalhadores em cidades grandes e da pausa ao reatribuir profissões. Correção de túneis sobrepostos. Correção de ciclo infinito da ferramenta de caminhos. Cidadãos sem local de trabalho voltam a fazer qualquer tarefa no mapa. |
| **1.0.4** | 4 nov 2014 | **Primeira versão oficial com suporte a mods** e Steam Workshop público. Mais memória para gravações. UI de comércio expande automaticamente para encomendas. Correções de mods (referências e descarga) e de tutoriais. Mod kit build 141103. |
| **1.0.5** | 19–20 mai 2016 (betas desde out/dez de 2015) | Texto em UTF-8. 1 GB de memória para mods. Shaders HLSL substituídos pela linguagem própria SRSL. Biblioteca de matemática sem SIMD e suporte OpenGL interno (não incluído no lançamento para PC). **Limite de recurso "textile"** e limites configuráveis para campos, pesca, florestais, caçadores, pomares, pastos e subprodutos. Têxteis na barra de estado, nos limites e na Câmara. GPU dedicada por omissão em portáteis. Várias correções. |
| **1.0.6** | 23 mai 2016 | Correção de crash na Câmara com mods de tradução da 1.0.4. Correção de pomares e pastos que largavam itens fora dos limites. Um utilizador relata que a mesma seed gera um mapa diferente face à 1.0.4 [Com]. |
| **1.0.7** | betas em fev, mar e jun de 2017; final a 14 set 2017 (GOG) | 10 flags e limites de recurso para mods (Custom0..9), visíveis na barra de estado, nos limites e na Câmara. Novo alocador de memória sem teto rígido. Documentação de limites e mod de exemplo. Na GOG: cloud saves e overlay Galaxy. Correções para modders. |

**Conclusão.** Nos changelogs consultados, nenhuma versão acrescenta edifícios ao jogo base. As listas consultadas não são todas completas: as notas da 1.0.2 foram lidas até cerca de 100 000 de 131 000 caracteres, o post da 1.0.4 só lista alterações desde a beta e a fonte da 1.0.1 é um esboço do wiki. O conteúdo novo veio de mods. O desenvolvedor anunciou um novo projeto em setembro de 2018, e o último post do devlog ("Code Rot") é de abril de 2022.

### 12.2 Mod kit e mods (breve)

**Mod kit.**
- Foi anunciado em julho de 2014 e lançado com a 1.0.4 em novembro de 2014.
- Permite adicionar edifícios, profissões, culturas, animais e recursos, e alterar o equilíbrio do jogo.
- Inclui um ExternalList que referencia todos os recursos alterados e um readme.html com a documentação.
- Foi atualizado com as versões 1.0.5 e 1.0.7.

**Mods populares** (autores e detalhes não verificados nesta pesquisa):
- **Colonial Charter (CC)**, com a variante "CC: New Frontier": dezenas de profissões, culturas, terrenos e condições iniciais. É um dos mods mais completos.
- **Mega Mod**: compilação de muitos mods comunitários num só pacote.
- **"One year is one year"**: altera o ritmo de envelhecimento.
- Mods de mapas maiores e novos terrenos: pântano, caldeira, planície, grande lago, planície inundada, "Waterworld".

---

## 13. Lacunas para a reimplementação

Os parâmetros abaixo não foram confirmados por fontes acessíveis. A equipa terá de os definir, idealmente com testes no jogo ou com os ficheiros do mod kit:

- Dimensões dos mapas Small, Medium e Large.
- Curvas de temperatura por clima.
- Duração exata de um mês a 1×.
- Taxas de fertilidade e de reprodução do gado.
- Tempo de crescimento de cada cultura e a sua tolerância ao frio.
- Durabilidade das ferramentas e da roupa.
- Ganho de calor da roupa.
- Fórmulas de felicidade e de saúde.
- Frequência de tornados, incêndios e pragas.
- Idade máxima ou curva de morte por velhice.
- Raio de serviço da escola, hospital e capela.
- Número de trabalhadores do Trading Post.
- Dimensões dos edifícios além do Storage Barn (5×6).

---

## Fontes

### Páginas efetivamente consultadas

**banished-wiki.com:**
- https://banished-wiki.com/wiki/Storage_Barn
- https://banished-wiki.com/w/api.php (consultas `action=query&prop=revisions` e `list=allpages`). Páginas lidas: Wooden House, Stone House, Boarding House, Housing, Stock Pile/Storage Yard, Market, Trading post (página em falta), Well, School House/Education, Hospital, Town Hall, Chapel, Cemetery/Tombstone, Crop Field, Orchard, Pasture, Fishing Dock, Hunting Cabin, Gatherer's Hut, Forester Lodge/Foresting, Wood Cutter, Herbalist, Mine, Quarry, Blacksmith (Building), Tailor (Building), Tavern, Bridges, Road, Tunnel, Citizens (Citizen/Happiness/Health), Disease/Sickness, Seasons, Weather, Fire, Tornado, Disasters, Nomad, Food, Version history, Livestock, Crop/Pest/Infestation, Seeds, Tools, Clothing, Alcohol/Ale, Herbs, Weight, Starvation, Hypothermia, Achievements, Controls, Tutorials/Getting Started Guide, Tutorials/First Year on Hard Difficulty, Tutorials/Tips, Professions, Currency/Trade, Pathfinding, Builder, Vendor, Laborer, Death, Fishing, Hunting/Deer, Farming/Agriculture, Iron, Coal, Stone, Firewood, Log, Leather, Wool, Resources, Gatherer, FAQ, Map Seeds, Physician, Tree, Forest, River, List of planned features.

**Shining Rock Software:**
- https://shiningrocksoftware.com/
- https://shiningrocksoftware.com/2012-11-15-trade/
- https://shiningrocksoftware.com/2013-07-18-tweaks-changes-and-balance/
- https://shiningrocksoftware.com/2014-04-30-want-to-help-test/ (notas da 1.0.2)
- https://shiningrocksoftware.com/2014-06-20-banished-1-0-3/
- https://shiningrocksoftware.com/2014-11-04-release-1-0-4/
- https://shiningrocksoftware.com/2017-02-13-1-0-7-beta/

**Outras referências:**
- https://gog.com/forum/banished/changelog (1.0.5, 1.0.6, 1.0.7)
- https://en.wikipedia.org/wiki/Banished_(video_game)

**GamePressure:**
- https://www.gamepressure.com/banished/buildings/z56087
- https://www.gamepressure.com/banished/storing-and-trading/zf608a
- https://www.gamepressure.com/banished/public-services/z0608b
- https://www.gamepressure.com/banished/production-of-resources/z2608d
- https://www.gamepressure.com/banished/houses-and-housing/z66088
- https://www.gamepressure.com/banished/trade/z46086
- https://www.gamepressure.com/banished/breeding-animals/z26093
- https://www.gamepressure.com/banished/crops/z46095
- https://www.gamepressure.com/banished/orchards/z36094
- https://www.gamepressure.com/banished/starting-the-game-basic-gameplay/zf6081
- https://www.gamepressure.com/banished/basic-gameplay/ze6080
- https://www.gamepressure.com/banished/interface/z06082
- https://www.gamepressure.com/banished/assigning-professions/z16083
- https://www.gamepressure.com/banished/setting-resource-limits/z26084
- https://www.gamepressure.com/banished/nomads/z36085

**Guias e fóruns comunitários:**
- https://steamah.com/banished-trader-guide/
- https://worldofbanished.com/index.php?topic=1026.0
- https://steamcommunity.com/sharedfiles/filedetails/?id=2733784352 (guia "The Essentialest of Food Guides for Banished"; a página indica que o guia foi removido da comunidade e é visível apenas para o autor)
- https://steamcommunity.com/app/242920/discussions/0/1519260397781215217/ (envelhecimento e casas)
- https://steamcommunity.com/app/242920/discussions/0/1699417068295393607/ (cólera, hospitais)
- https://steamcommunity.com/app/242920/discussions/0/483366528912772189/ (lista de doenças)

### Fontes vistas apenas em excertos de resultados de pesquisa (não abertas; dados marcados [Com])

- https://gog.com/forum/banished/trading_post_wont_make_purchases (tipos de mercador, temporizador por posto)
- https://steamcommunity.com/app/242920/discussions/0/451851477874716379 (mercadores que aceitam comida)
- https://steamcommunity.com/app/242920/discussions/0/540741130931054322/ e outras discussões sobre escolas (idade de graduação)
- Discussões da Steam e da GOG sobre nascimentos e casas vazias, e a página do TV Tropes sobre Banished (o excerto confirma a regra da casa vazia; a página devolveu 403)
- Excertos sobre o mod "One year is one year" / `_adultAge` (banishedinfo.com, catalogue.smods.ru)
- https://shiningrocksoftware.com/2015-12-14-beta-1-0-5-version-2/ e https://shiningrocksoftware.com/2016-05-22-quick-fixes/ (betas 1.0.5 e 1.0.6)
- https://shiningrocksoftware.com/2017-03-21-1-0-7-beta-version-2/ e https://shiningrocksoftware.com/2017-06-12-1-0-7-beta-version-3/
- https://www.gogdb.org/product/1207660783 (build 1.0.7 de 14/09/2017)

### Inacessíveis

- banished.fandom.com e banished-archive.fandom.com (HTTP 402)
- archive.org (bloqueado)
- silisoftware.com (HTTP 401)
- tvtropes.org (HTTP 403)
- Redlib/Reddit (HTTP 403)