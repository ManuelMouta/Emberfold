# 11 — Findings: edifícios e aldeões parados, e o que o jogo diz sobre isso

Data: 13 de dezembro de 2026. Pedido do utilizador: ver o que acontece quando um edifício ou os aldeões não estão a fazer nada, ou não há ninguém alocado, validar no original e dar algum tipo de indicação na nossa versão. As secções 1 a 4 descrevem o jogo **antes** das correções; o que foi feito está na secção 7.

## Resumo

1. **Quem não tem trabalho faz o mesmo que no original** na parte principal: especialistas sem nada para fazer passam a fazer trabalho de trabalhador livre, e voltam quando houver serviço.
2. **A grande falha é a indicação.** O original põe um ícone por cima do edifício (ou da pessoa) que está parado. Nós só temos ícones de fome e de frio; tudo o resto obriga a clicar, e muitos motivos não aparecem nem assim.
3. **P1: quem fica com carga na mão sem sítio onde a guardar pára até haver espaço.** Só acontece com a carroça dos colonos cheia (ou perdida) e sem outro armazém com lugar. Não há aviso.
4. **P4: o florestador não aparece na janela de profissões.**

## Fontes

O jogo original não corre em macOS, por isso nada foi experimentado nele. O wiki principal (banished.fandom.com) recusa o acesso automático (HTTP 402). Cada facto leva a marca da origem:

- **[D]** devlog e notas de versão do autor (shiningrocksoftware.com);
- **[W]** wiki da comunidade (banished-wiki.com); "excerto" quando só se viu o resumo de um motor de pesquisa;
- **[J]** relato de jogadores (fóruns Steam), sem confirmação oficial;
- **[NC]** não confirmado.

## 1. Original: o que faz quem não tem trabalho

- Um especialista sem tarefa (agricultor no inverno, construtor sem obra) faz o mesmo que um trabalhador livre e volta à profissão quando houver serviço [W: [Professions](http://banished-wiki.com/wiki/Professions), [Laborers](http://banished-wiki.com/wiki/Laborers)].
- Os trabalhadores livres limpam o terreno, levam matérias-primas para os armazéns e dos armazéns para as obras [W]. Sem espaço nas pilhas ou com o limite atingido, ficam parados [J: [discussão](https://steamcommunity.com/app/242920/discussions/0/485624149162692087)].
- No tempo livre, as pessoas vão a locais de convívio (poço, cemitério) [D: [2013-07-18](https://shiningrocksoftware.com/2013-07-18-tweaks-changes-and-balance/), [2013-09-18](https://shiningrocksoftware.com/2013-09-18-cemeteries/)].
- Desde a 1.0.3, quem não tem local de trabalho faz tarefas em todo o mapa; quem tem fica perto do local de trabalho, a não ser que uma tarefa espere há meses [D: [1.0.3](https://shiningrocksoftware.com/2014-06-20-banished-1-0-3/)].
- O jogo redistribui os empregos para aproximar o local de trabalho de casa [D: [2013-11-07](https://shiningrocksoftware.com/2013-11-07-why-am-i-doing-more-than-just-fixing-bugs/)].

## 2. Original: o que o ecrã mostra

Há ícones de estado por cima dos edifícios e das pessoas; desde a 1.0.3 pode mudar-se o tamanho deles [D: [1.0.3](https://shiningrocksoftware.com/2014-06-20-banished-1-0-3/)]. Um blog de um jogador refere também uma opção de opacidade que os esconde [J: [banishedtips](http://banishedtips.blogspot.com/2014/03/HowToTurnOffLargeYellowStatusIconsInBanished.html)].

**Sobre edifícios.** A lista vem sobretudo de [esta discussão](https://steamcommunity.com/app/242920/discussions/0/1743395251241461259/) e do excerto da página [Buildings and Construction](https://banished.fandom.com/wiki/Buildings_and_Construction), que dá os nomes `Noworkers`, `Noresource`, `Disabled`, `Limit`, `Pause` e `Build`.

| Ícone | Significado | Fonte |
|---|---|---|
| Ponto de interrogação | Sem trabalhadores atribuídos | [J], vários; [W, excerto] |
| Círculo cortado | Faltam matérias-primas | [J]; [W, excerto] |
| Sinal de stop | Trabalho desligado pelo jogador | [J] |
| Pausa (duas barras) | Obra em pausa | O ícone existe [D: [1.0.2](https://shiningrocksoftware.com/2014-04-30-want-to-help-test/)]; há relatos que o confundem com o de stop [J] |
| Seta para cima com barra | Limite de produção atingido (ou celeiros cheios, um relato) | [J] |
| Ferramentas ou demolição | Obra de demolição ou melhoria | [J], [W, excerto] |
| Floco de neve | Casa sem lenha | [J] |
| Garfo e faca | Casa sem comida | doc 01, secção 8.4 |

Há também ícones que assinalam produção: o dos subprodutos do gado (ovos, lã, leite) aparece sobre o edifício e deixa de aparecer quando o limite é atingido [D: [2015-10-30](https://shiningrocksoftware.com/2015-10-30-betabuild/)].

**Sobre pessoas** (mesma discussão, [J]): floco de neve (com frio), garfo e faca (com fome), martelo (trabalha sem ferramenta), caveira (doente) e ponto de interrogação amarelo (tem profissão mas não há local de trabalho para ela). Não se encontrou nenhum ícone para um trabalhador livre sem tarefa [NC].

**Fora do mapa:** a janela de profissões mostra o número de trabalhadores livres, e a câmara municipal a distribuição por profissão [W: [Town Hall](http://banished-wiki.com/wiki/Town_Hall)].

## 3. Comparação, causa a causa

| Causa | Banished | Nós, hoje | Falta |
|---|---|---|---|
| Edifício sem trabalhadores (não há livres) | "?" no edifício | Só no painel: "Trabalhadores: 0 (quer 4 de 4)" | Ícone e aviso |
| Jogador pôs 0 trabalhadores | Ícone de desligado | Só no painel | Ícone |
| Obra em pausa | Ícone de pausa | Só no painel | Ícone |
| Obra sem construtores | [NC] | Só no painel | Aviso |
| Limite de produção | Ícone de limite | Só no painel ("Parado: já há o suficiente") | Ícone |
| Faltam matérias-primas | Ícone de círculo cortado | **Nada**, nem no painel | Ícone e motivo no painel |
| Armazéns sem espaço | Trabalhadores parados; ícone [J] | **Nada** (ver P1) | Correção e aviso |
| Jazigo esgotado (mina, pedreira) | [NC] | Só no painel | Ícone |
| Sem alvo (inverno nos campos, neve, sem veados, peixes ou árvores) | Fazem de trabalhadores livres | Igual, sem explicação | Motivo no painel; sem ícone, porque é normal |
| Sem ferramenta | Martelo | Barra no painel da pessoa | Ícone |
| Doente | Caveira | Texto da atividade | Ícone |
| Fome ou frio | Garfo e faca, floco | Temos ícones em pessoas e casas | — |
| Profissão sem local de trabalho | "?" amarelo | Não acontece: a profissão segue o edifício, e o construtor sem obra faz de livre | — |
| Infeliz que pára | Fica parado mais vezes (doc 01) | "Parado, sem vontade" | — |
| Adulto livre sem tarefa | Vai a locais de convívio | Fica parado onde está, "Sem trabalho" | Texto mais claro |

No nosso código, o recurso ao trabalho livre está em `VillagerSystem.cs` (`Decide`): local de trabalho, depois obra (se for construtor), depois entregas, bens abandonados e recolha. Os ícones estão em `NeedIconView.cs`, que só conhece fome e frio.

## 4. Problemas do nosso lado

### P1 · média · carga sem destino imobiliza a pessoa

Quem tem algo na mão e não encontra armazém com espaço nem obra que o queira fica parado até haver lugar. Só come e se aquece: não trabalha, não combate incêndios e, doente, não vai tratar-se (`VillagerSystem.cs`, bloco `CarryAmount > 0` de `Decide`). A recolha (`PlanGather`) não verifica se há onde guardar antes de cortar.

A carroça dos colonos é o armazém de último recurso (doc 05) e leva muito (100 000 de peso, cerca de 9 000 troncos), por isso o caso precisa de a carroça estar cheia, ou de um tornado a ter levado, **e** de as pilhas ou os celeiros não terem lugar.

Medido em cenários temporários, com um mapa plano, um trabalhador e 6 árvores marcadas:

| Situação | Árvores por cortar | Pessoa |
|---|---|---|
| Carroça com espaço | 0 ao dia 20 | Sem carga |
| Carroça cheia, sem outro armazém | 5 ao dia 20 (só a primeira foi cortada) | Parada com 2 troncos |
| Sem carroça e uma única pilha quase cheia | 5 ao dia 5 | Parada com 2 troncos |

Num quarto cenário, sem armazém nenhum, um lenhador com 5 troncos na mão ficou 4 dias parado apesar de ter troncos no próprio edifício. O painel diz "Sem trabalho" e não aparece nenhum aviso. Numa aldeia a sério seria um problema de jogos longos, e pode espalhar-se a toda a gente livre. Não foi medido quantas vezes acontece.

### P2 · média · edifício vazio sem sinal

- Um local de trabalho novo quer logo o máximo de pessoas (o mercado começa com 4 de 25), mas só as recebe no início do dia seguinte (`AssignWorkers`).
- Se não houver trabalhadores livres, fica a zero sem aviso nem ícone. São preenchidos por ordem interna (em geral, os mais antigos primeiro).
- Quando um trabalhador morre, a vaga é preenchida no dia seguinte, se houver alguém livre.

No original há relatos de que as vagas não se preenchem sozinhas [J]; não está confirmado.

### P3 · baixa · "Sem trabalho" quer dizer várias coisas

É o texto de qualquer pessoa sem nada em curso: adulto livre, criança, idoso, especialista bloqueado e quem está preso com carga (P1). Lê-se como "desempregado".

### P4 · média · falta o florestador na janela de profissões

`ProfessionPanel.Shown` não inclui `Profession.Forester`. A cabana tem 4 vagas, mas o jogador só as muda no painel do edifício. Não há decisão registada no doc 05 que o justifique.

## 5. Proposta (Fase 24 do plano, aprovada por inteiro)

| # | O quê | Muda o comportamento? |
|---|---|---|
| 24.1 | P1: não recolher sem ter onde guardar, soltar quem já está preso, e avisar "armazéns cheios" | Sim: pode mexer no equilíbrio e nos testes do bot |
| 24.2 | Ícones em edifícios (sem trabalhadores, desligado, pausa, limite, faltam materiais, jazigo esgotado) e em pessoas (sem ferramenta, doente) | Não |
| 24.3 | Linha "Parado porque…" no painel do edifício | Não |
| 24.4 | Aviso "N edifícios sem trabalhadores", florestador na janela de profissões (P4) e texto próprio para quem está livre (P3) | Não |
| 24.5 | Opção para mudar o tamanho ou esconder os ícones | Não |

As tarefas 24.2 a 24.5 leem o estado que já existe: não mudam a gravação nem o determinismo.

**Ordem recomendada:** primeiro as indicações (24.2 e 24.4, depois 24.3), que respondem ao pedido e não mudam o comportamento; a 24.1 a seguir.

Ficam fora da proposta duas diferenças de comportamento, para decidir noutra altura: as pessoas livres irem passear para o poço ou o mercado, e a atribuição de empregos pela distância a casa (hoje escolhemos a mais competente).

## 6. Por confirmar

- O desenho exato dos ícones do original e a diferença entre "pausa" e "stop".
- Se no original as vagas de um edifício novo se preenchem sozinhas.
- O que o original faz a quem já tem carga quando os armazéns enchem.

Quem tiver o jogo em Windows pode fechar estes três pontos em poucos minutos.

## 7. O que foi feito (13 de dezembro de 2026)

As cinco tarefas, a pedido do utilizador (decisões no doc 05, D66):

- **P1:** já não se recolhe o que nada aceite, e quem fica sem onde pôr a carga larga-a (no seu local de trabalho; senão perde-se).
- **P2 e tabela da secção 3:** ícones sobre obras e locais de trabalho parados e sobre pessoas doentes ou sem ferramenta; o painel do edifício diz porquê; avisos para edifícios sem ninguém e armazéns cheios.
- **P3:** quem está livre aparece como "Livre, à espera de tarefa"; os outros, "Sem nada para fazer agora".
- **P4:** o florestador está na janela de profissões.
- **Opções:** ícones grandes, normais, pequenos ou escondidos.

Ficaram por fazer as duas diferenças de comportamento fora da proposta (passear no tempo livre; empregos pela distância a casa).
