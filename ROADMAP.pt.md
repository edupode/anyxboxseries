# Roadmap

*Refeito a 6 de dezembro de 2026, depois do Julia's Launcher 0.3.62 e do Xbox Game Trainer 1.6.0. [English](ROADMAP.md)*

Tudo o que fazemos, num só plano: o **motor edupode** e o **Julia's Launcher**, os **cheats do F8**, o
**editor de saves**, e como tudo isto é **visto e medido** pelos trackers. Cada ponto diz onde entra e como se
verifica. Nada sai como feito sem ter sido visto a funcionar no jogo (com imagens) ou, no editor de saves, escrito,
relido e carregado.

## Onde estamos

| | Agora |
|---|---|
| Motor | 0.3.62: 23-24 FPS desenhados a andar na rua numa RTX 5070 Ti Laptop, sem geração de frames. A mediana dos jogadores anda nos 12 (com motores antigos e placas mais pequenas) |
| Cheats | F8 em qualquer build VIctory: dinheiro, jogador, 93 armas, 327 veículos, teleportes, mundo, caos, procura na memória |
| Editor de saves | 9 abas, Tudo (~160.000 valores, cada um explicado), comparar, save novo, 6 línguas |
| PortWatch | O AnyXboxSeries continua avaliado como a camada antiga (watchlist, 22 nov). O motor edupode não está no quadro |

## O que descobrimos e mudou o plano

- **O PortWatch só lê os READMEs.** De 3 em 3 horas o robô atualiza estrelas, pushes e commits e tira a impressão
  de cada README. As releases não são vistas. Um README mudado fica na fila para uma revisão do Claude, mas essa
  revisão está desligada (sem chave), por isso as notas são postas à mão pelo dono. O que o robô faz: aponta no
  registo público as linhas de um README que declaram um marco ("GTA VI is playable…", "story mode", "driving").
  Quem acha que um projeto está mal avaliado pode abrir uma issue com provas.
- **O PortWatch Lab** é onde as builds são medidas, com uma regra fixa: saída 4K desenhada a 1440p (DLSS ou FSR em
  Qualidade), nenhuma geração de frames, um registo dos tempos de frame de 60 segundos ou mais do PresentMon,
  CapFrameX ou OCAT (`MsBetweenPresents`), capturas 4K como prova, e a memória de vídeo e a RAM usadas. A nota é
  40 % FPS (média ÷ 30), 40 % imagem (luz, sombras, texturas, personagens, vegetação, água, céu, reflexos) e 20 %
  memória (nota máxima com 8 GB de VRAM e 16 GB de RAM).
- **Os FPS mais altos anunciados** noutros sítios são em AMD: RAZDA4A XEN Wave 11 (52 FPS numa RX 9070 XT) e
  Victory Fast (36,5 FPS na mesma placa), em notícias, nem sempre dizendo se há geração de frames. O quadro
  verificado do PortWatch sem geração de frames chega aos 20-25 FPS (CGBJ, Belobug, VIctory-NVIDIA).
  As páginas da própria XEN (lidas a 6 dez, antes de o repositório ser retirado) dão **12,9 FPS sem geração de
  frames** a andar numa RX 9060 XT e cerca de 31 num Ryzen 7800X3D; os 52 contam com geração de frames. A XEN
  só publica executáveis, sem código, por isso nada dela se pode trazer; as ideias estão no B1.
- **Não há menu de desenvolvimento escondido nesta build.** O executável é uma build `master` (final): nos seus
  214.796 textos não há menu de debug, banco de widgets nem linha de comandos de desenvolvimento, só `CHEAT%d` (os
  códigos de cheat do próprio jogo) e tabelas de afinação (procurado, crime, fuga, tarefas). Por isso fazemos as
  nossas ferramentas de desenvolvimento com as nativas de script do jogo, que o trainer já chama com segurança.

## A. Visto e medido

| # | O quê | Onde | Verificação |
|---|---|---|---|
| A1 | **Pôr o motor edupode no PortWatch**: uma issue com provas (FPS verificados, imagens, a escada de marcos, a página do hardware dos jogadores), rascunho em [docs/portwatch-issue.md](docs/portwatch-issue.md) | PortWatch | Aparece no quadro |
| A2 | **Teste do PortWatch Lab** no Julia's Launcher: um clique põe a regra do Lab (saída 4K, desenho a 1440p, DLSS ou FSR Qualidade, toda a geração de frames desligada); o motor escreve um CSV de tempos de frame ao estilo do PresentMon e tira capturas 4K; o launcher diz para onde as mandar | Launcher 0.3.63 + motor | O CSV abre no leitor do próprio Lab |
| A3 | **Números de memória** nesse teste e no F3: o pico de VRAM e de RAM a 1440p → 4K, como o Lab os conta | Motor | Os mesmos do Gestor de Tarefas |
| A4 | **Tabela por placa só com o motor atual** em Hardware e ID (as médias dos jogadores), para os motores antigos deixarem de a puxar para baixo; identificada como tal | Servidor das estatísticas (o dono faz o deploy) | Os dois números lado a lado |
| A5 | Cada README mantém uma linha de marco verdadeira e simples que o PortWatch lê; o AnyXboxSeries pede nova avaliação depois do A1 | READMEs | O registo do robô aponta-a |

## B. FPS: 30 desenhados sem geração de frames

| # | O quê | Verificação |
|---|---|---|
| B1 | **Ler as builds mais rápidas**. Feito para a XEN (6 dez): só executáveis; as ideias que ainda não temos são tabelas de descritores endereçadas pelo conteúdo com modelos de SRV reutilizados, mapeamento de páginas físicas em lote que salta os que já estão feitos, um descodificador de áudio mais rápido, saltar a intro e um aviso de "a compilar shaders" (buffers de upload e de leitura já os guardamos). O VIctory-NVIDIA é o Darner, lido a 4 dez: os seus interruptores medidos são a lista a trazer. Victory Fast: código não encontrado | A/B a andar na rua, 8 minutos, frames desenhados pelo jogo |
| B2 | **A lista do Mandy para NVIDIA**: paired lanes nos ~34 programas wave64 que corremos aproximados, PORT_DESCRIPTORS, COPY_SCOPED, ALIAS_DIRECT | O mesmo A/B, mais imagens (sombras, cabelo, resolves temporais) |
| B3 | Portas 2, 5 e 7 do renderer (temos a 1 e a 6) | O mesmo A/B |
| B4 | O crash a meio do jogo em `victory-image.dll+0x23cf683` (2-20 minutos, NVIDIA e AMD) | Relatórios dos jogadores depois da release |
| B5 | FPS contados só enquanto se joga (0.3.62, feito); a seguir: o registo por frame do A2 também alimenta as médias dos jogadores | Log do launcher |

## C. Cheats do F8: o nosso próprio menu de desenvolvimento

| # | O quê | Verificação |
|---|---|---|
| C1 | **Secção DEV**: coordenadas e direção no ecrã, teleporte para coordenadas escritas, copiar onde estás, câmara livre, esconder o HUD (modo foto), filtros de ecrã (os modificadores de time-cycle do jogo), abrir interiores fechados, o que está na mira (modelo, dono, vida) | Cada um visto numa imagem |
| C2 | **Consola de nativas**: chamar qualquer nativa de script pelo nome (os nomes da NativeDB que já usamos) com argumentos escritos, e ver o resultado; uma lista de favoritas | O resultado comparado com o jogo |
| C3 | **Os 62 cheats do próprio jogo** no F8, pelo nome. Mapeados a 6 dez ([GAME-CHEATS.md](https://github.com/edupode/Xbox-game-trainer/blob/main/docs/GAME-CHEATS.md)): a tabela desta build tem 16 entradas (14 efeitos) e nenhum dos 62 ids do jogo final está no seu código, por isso a lista chama o jogo onde dá e o nosso código no resto: 4 na tabela do jogo, 6 já no F8, 27 quase, 25 por fazer. A linha GAME CHEATS do F8 com os 62 está no ramo main do trainer (6 dez), sai com a 1.7.0 | O efeito de cada um visto |
| C4 | **Trocar entre a Lucia e o Jason** em qualquer lado; vestir um conjunto guardado; pintar e afinar o carro onde estás; criar pessoas e animais pelo nome | Imagens |
| C5 | **Teclas de atalho** para qualquer linha do F8, conjuntos de cheats, e uma lista no ecrã do que está ligado | Guardado entre jogos |
| C6 | **Interruptores de afinação**: as tabelas de procurado, crime e fuga do jogo, e mais pessoas e carros em PCs fortes, como dados sobrepostos | O jogo lê-os (log) e comporta-se assim |

## D. Editor de saves

| # | O quê | Verificação |
|---|---|---|
| D1 | **Missões da história**: descobrir as marcas de cada missão com Comparar em saves de antes e depois dela, e depois uma aba Missões para marcar uma como feita ou jogá-la de novo | O jogo carrega o save no ponto certo |
| D2 | **Onde começas**: no ramo main do trainer (6 dez), sai com a 1.7.0 como experimental. A aba Mundo põe o ponto de início num sítio (casa, o esconderijo, os teus sítios do F8) ou em x y z escritos; o save guarda-o duas vezes (a parte do início e a posição do jogador) e as duas são escritas, mais nada; o harness verifica | O jogo carrega lá, na rua e dentro de casa |
| D3 | **Carros**: decifrar os bytes do registo de cada veículo (modelo, cores, peças) para pôr qualquer carro numa garagem | O carro está lá no jogo |
| D4 | **Roupa pelo nome**: cada peça e conjunto pelo nome do jogo, tatuagens e cabelo se o save os tiver | Os nomes batem com o jogo |
| D5 | **Nomes partilhados por todos**: feito no ramo main do trainer (6 dez), sai com a 1.7.0. O [names/save-names.txt](https://github.com/edupode/Xbox-game-trainer/blob/main/names/save-names.txt) é lido ao abrir Tudo; "Sugerir um nome..." faz uma linha com o que sabes (verificada contra o hash quando é o nome do jogo), mostra-a logo e abre uma issue | Um nome novo aparece noutro PC |
| D6 | **Instantâneos**: cada versão de um save guardada, uma linha do tempo, restaurar qualquer uma, comparar quaisquer duas | Restaurar dá os mesmos bytes |
| D7 | Cada save escrito já é relido; o harness agora também verifica que mudar um valor não mexe em mais nenhum byte, e que uma edição de dinheiro só muda os valores planeados (feito a 6 dez) | O harness: tudo passou em dois saves |

## E. Em todo o lado

| # | O quê |
|---|---|
| E1 | O Julia's Launcher nas seis línguas do trainer (tem inglês, português e francês) |
| E2 | O site e os READMEs do trainer nas seis línguas |
| E3 | As páginas do hardware e dos FPS dos jogadores ligadas de cada README, atualizadas pelo sync |

## Ordem

1. **Agora**: rascunho do A1, D7, D5, mapa do C3, leitura do B1 (sem precisar do jogo). Feito a 6 dez, menos publicar o A1.
2. **Trainer 1.7.0**: C1 secção DEV, C3 os 62 cheats, D2 ponto de início, D5 nomes partilhados.
3. **Launcher 0.3.63**: A2 teste do PortWatch Lab, A3 números de memória, E1 línguas.
4. **Motor**: portas do B1 e B2, uma de cada vez, medidas; B4 o crash a meio do jogo.
5. **Trainer 1.8.0**: C2 consola de nativas, C4, D1 missões da história, D3 carros.
6. Depois D4, D6, C5, C6.
