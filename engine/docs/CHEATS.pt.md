# Cheats (F8)

Todos os cheats estão no menu **F8**, dentro do jogo, com o teclado do PC.

## Teclas

| Tecla | O que faz |
|---|---|
| **F8** | Abre o menu de cheats (F8 outra vez ou **Esc** fecha). Enquanto está aberto, o jogo não recebe o teclado. |
| **Cima / Baixo** | Escolhe uma linha. O menu desliza quando tem mais linhas do que cabem. |
| **Enter** | Faz a linha: liga ou desliga, ou corre-a. |
| **Esquerda / Direita** | Liga ou desliga uma linha; em VELOCIDADE A CORRER, NÍVEL DE PROCURADO e CRIAR CARRO muda o valor. |
| **0-9** (fila de cima), **.** e **-** | Escreve um número (um nível de procurado, um valor a procurar). Os números do teclado numérico marcam problemas. |

## O trainer (no topo do menu)

Estes cheats chamam as funções do próprio jogo. O que ligares fica guardado em `trainer.txt`, na pasta `mods` ao
lado do victory.exe, e volta ligado no jogo seguinte (apaga o ficheiro para começar com tudo desligado).

| Linha | Teclas | O que faz |
|---|---|---|
| INVINCIBLE (invencível) | Enter | Nenhum dano. Também te levanta quando cais e volta a encher a vida. Continua ligado depois de morrer ou de trocar de personagem. |
| INFINITE AMMO (munição infinita) | Enter | Os tiros não gastam munição: sem recarregar, a reserva nunca acaba. |
| INFINITE STAMINA (stamina infinita) | Enter | Correr, nadar e trepar nunca cansam. |
| NEVER WANTED (nunca procurado) | Enter | Limpa o nível de procurado e a polícia ignora os teus crimes. Se uma missão o mudar, volta em meio segundo. |
| RUN SPEED (velocidade a correr) | Esquerda / Direita | 1.0x, 1.25x, 1.5x ou 2.0x. |
| HEAL NOW (curar agora) | Enter | Vida cheia de imediato (e levanta-te se estiveres caído). |
| WANTED LEVEL (nível de procurado) | Esquerda / Direita, ou escreve 0-6 + Enter | Esquerda tira uma estrela, Direita põe uma; um número escrito define o nível, Enter sem nada escrito limpa-o. |
| ALLOW WEAPONS (permitir armas) | Enter | Liga o interruptor de armas do jogo onde um script o desligou. |
| HEALTH+ARMOUR+CAR (o do jogo) | Enter | O cheat de vida do próprio jogo: vida, colete, o teu carro reparado, fogo apagado. Conta como cheat usado no perfil, como no jogo. |
| NEXT WEATHER (clima seguinte) | Enter | O cheat de clima do jogo: o clima seguinte. |
| SPAWN CAR (criar carro, cheat do jogo) | Esquerda / Direita escolhe 1-8, Enter | Um dos 8 carros dos cheats do jogo aparece ao teu lado um instante depois. |
| REPAIR MY CAR (reparar o meu carro) | Enter | O teu carro (aquele em que estás, ou o último) reparado. |

**Limites vistos até agora:** na vizinhança do Jason o próprio jogo não deixa pegar em armas ("You can't equip a
weapon while in your neighborhood") e mantém o procurado em 0; o menu avisa. O trainer foi testado em casa, com um
save; fora de casa, com a Lucia e em missões mais à frente ainda falta ver. `VICTORY_TRAINER=0` desliga o trainer e
deixa o código do jogo como está.

## Novo na 0.3.54: armas, veículos, teleportes, o mundo, caos

O menu está agora por secções: PLAYER, WEAPONS, VEHICLES, TELEPORT, WORLD e CHAOS. Numa linha de lista (um
veículo, uma arma, um sítio), **Esquerda/Direita** anda de um em um, **Page Up/Down** de dez em dez e uma **letra**
salta para o nome seguinte que começa por ela. Estes não ficam guardados para o jogo seguinte.

| Secção | Linha | Teclas | O que faz |
|---|---|---|---|
| PLAYER | NOCLIP (voar) | Enter, depois fecha o F8 | Flutuas e atravessas paredes: **W A S D** movem, **Espaço** sobe, **Ctrl** desce, **Shift** mais rápido. Num veículo voa com o veículo. Ao desligar, ficas no chão por baixo. |
| WEAPONS | GIVE ALL WEAPONS | Enter | Todas as armas que ainda cabem nos teus espaços, uma de cada vez, com 9999 balas (7 em casa no nosso teste). |
| WEAPONS | GIVE WEAPON | Esquerda/Direita, letras, Enter | Uma arma da lista toda do jogo, pelo nome, já na mão. |
| VEHICLES | SPAWN VEHICLE | Esquerda/Direita, letras, Enter | Qualquer veículo do jogo, pelo nome: aparece ao teu lado num instante e ficas lá dentro. Sai do teu veículo primeiro. |
| VEHICLES | FLIP MY CAR UPRIGHT | Enter | Volta a ficar nas rodas. |
| VEHICLES | BOOST MY CAR | Enter | Para a frente a 160 km/h de uma vez. |
| VEHICLES | VEHICLE TAKES NO DAMAGE | Enter | O veículo onde estás não leva dano. |
| TELEPORT | TO THE MAP WAYPOINT | Enter | Para o ponto que marcaste no mapa (com o teu veículo); ficas no chão quando ele carregar. |
| TELEPORT | 10 M AHEAD | Enter | 10 metros para a frente, através de paredes. |
| TELEPORT | SAVE THIS PLACE / GO TO PLACE | Enter; Esquerda/Direita, Enter | Guarda onde estás em `teleports.txt` (pasta mods; `nome | x y z` por linha, podes mudar os nomes) e leva-te lá de volta. |
| WORLD | TIME OF DAY | Esquerda/Direita, ou escreve 0-23 + Enter | O relógio nessa hora. |
| WORLD | FREEZE TIME | Enter | O relógio para. |
| WORLD | WEATHER | Esquerda/Direita, Enter | Qualquer clima do jogo, mantido até escolheres CHANGES BY ITSELF. |
| WORLD | GAME SPEED | Esquerda/Direita | 1x, 0.5x, 0.3x, 0.15x (câmara lenta). |
| CHAOS | ARM EVERYONE AROUND (em teste) | Enter | Cada pessoa até 60 m leva uma das coleções de armas do jogo; as armas chegam uns segundos depois. |
| CHAOS | RIOT: EVERYONE FIGHTS (em teste) | Enter | Cada pessoa até 60 m luta com outra. Arma-as primeiro para haver tiroteio. |
| CHAOS | EVERYONE ATTACKS YOU (em teste) | Enter | Cada pessoa até 60 m luta contigo. |
| CHAOS | THROW THE CARS AROUND UP | Enter | Os veículos até 60 m voam pelo ar. |
| CHAOS | THROW THE PEOPLE AROUND UP | Enter | As pessoas até 40 m ficam 18 m no ar (e caem). |
| CHAOS | CLEAR THE AREA | Enter | Os peões e os carros deles até 80 m desaparecem (os de uma missão não). |

Ainda não (as funções de combate e de grupos do jogo ainda não estão mapeadas),
acabar uma missão, e dinheiro (o jogo guarda-o codificado; a tabela de cheats desta build não tem nenhum de dinheiro).

## Abaixo do trainer

- **CHEATS.TXT**: valores com nome do `cheats.txt` da pasta `mods` (Enter põe o número escrito, Esquerda/Direita
  congela-o). O `mods/cheats.txt` deste repositório tem a vida do Jason.
- **A procura na memória**: escreve o valor que o jogo mostra (dinheiro, vida), Enter, muda-o no jogo, procura
  outra vez, e guarda o lugar que sobrar; depois Enter define-o e Esquerda/Direita congela-o. **W** mostra que
  instruções escrevem um valor guardado. Vê o [MODS.md](MODS.md).
- **MODS**: linhas que os mods (DLLs na pasta `mods`) juntam.

O dinheiro ainda não é um cheat: o jogo guarda-o codificado, e os 7 sítios que o mostram são só cópias.

## De onde vêm os cheats

O mapa das funções do jogo é o do VIper, o trainer do Whiplash (github.com/Ancient-Souzou/Whiplash-Contribution,
LGPL); só foram copiados os endereços, e cada função é comparada com os bytes com que deve começar antes de ser
chamada. Os cheats do próprio jogo (vida, clima, carros, estrelas) foram encontrados na função dos códigos de
cheat do jogo: vê o [MODS.md](MODS.md).
