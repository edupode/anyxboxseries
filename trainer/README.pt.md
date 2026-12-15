<div align="center">

# 🎮 Julia's Trainer Mod Loader

*Antes chamado Xbox Game Trainer (formerly Xbox Game Trainer). Agora também carrega mods: um catálogo de mods que se instalam em qualquer build.*

**Cheats para qualquer build VIctory. No jogo, carrega F8.**

**Um editor de saves que explica cada valor · English, Português, Français, Español, Deutsch, Italiano**

*Feito por [edupode](https://github.com/edupode) · [English](README.md) · [Site](https://edupode.github.io/Xbox-game-trainer/)*

[![Descarregar](https://img.shields.io/github/v/release/edupode/Xbox-game-trainer?include_prereleases&label=descarregar&style=for-the-badge&color=107c10)](https://github.com/edupode/Xbox-game-trainer/releases)
[![Discord](https://img.shields.io/badge/discord-gtaport-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/gtaport)
[![Licença: GPL-3.0 + créditos](https://img.shields.io/badge/licen%C3%A7a-GPL--3.0%20%2B%20cr%C3%A9ditos-5cd65c?style=for-the-badge)](LICENSE)

</div>

---

## [Prévia 1.11.0 e controlos](docs/preview-1.11.0.md)

Só para o modo história. Os mods novos e as alterações para evitar crashes ainda precisam de testes no jogo. No F8, usa Home e End para mudar de secção. No editor, abre Progresso para pesquisar missões ou escolher desafios e cheats individuais.

## Instalar com um clique

1. Descarrega o **`XboxGameTrainer.exe`** das [versões](https://github.com/edupode/Xbox-game-trainer/releases) e abre-o.
2. Pronto. Ele encontra a tua build, instala os cheats e procura atualizações. Deixa-o aberto (ou na bandeja) e abre o jogo como sempre.
3. No jogo, carrega **F8**.

Funciona com todas as builds VIctory, sem mudar nenhum ficheiro da build:

| A tua build | O que o trainer faz |
|---|---|
| **Julia's Launcher** 0.3.57 ou mais recente | Põe o `victory_cheats.dll` na pasta `mods` ao lado do `victory.exe`; o motor desenha a página F8. |
| **NV, NV-Next, Foxhound** | Põe a DLL em `%LOCALAPPDATA%\victory\mods`, que estas builds carregam sozinhas. |
| **Qualquer outra** (Hydra, DexNom, low-end, XEN...) | Enquanto o trainer está aberto, mete a DLL no jogo quando ele abre. A DLL encontra o jogo e desenha a página F8 numa janela sua por cima. |
| A do felicienradio, ou o Julia's Launcher antes da 0.3.57 | Já têm cheats F8 lá dentro: ficam como estão. |

> O botão **Desinstalar** da mesma janela tira a DLL de todas as pastas onde a pôs.

> 🧪 **Em teste.** Esta versão foi compilada e ainda não foi experimentada em todas as builds. Se algo correr mal, diz-nos no [Discord](https://discord.gg/gtaport) ou abre uma [issue](https://github.com/edupode/Xbox-game-trainer/issues).

## O que tem

| Secção | Cheats |
|---|---|
| **Dinheiro** | **Até $50.000.000 no bolso** (escreve a quantia, ou +$1.000.000), fica nos saves · com menos tira dinheiro |
| **Jogador** | Invencível · munição infinita · stamina infinita · nunca procurado · correr até 2x · curar já · nível de procurado 0-6 · noclip (WASD na horizontal, Espaço/Ctrl na vertical, Shift rápido, Alt preciso) · nunca cair · **nunca cair da mota** · **não reagir a pancadas** · **fantasma** · invisível · respirar debaixo de água · super salto · curar depressa · bêbado · sem gravidade · ninguém liga a ti · secar · cancelar as denúncias à polícia |
| **Armas** | Todas as armas · qualquer arma pelo nome (93) |
| **Veículos** | Qualquer veículo pelo nome (327) · os 8 carros dos cheats do jogo · reparar · endireitar · impulso · sem danos · pneus à prova de bala · carro repara-se sozinho · carro mais rápido · carro inquebrável (sem mossas) · carro sempre limpo · este carro passa a ser teu · destrancar os carros à volta |
| **Teleporte** | Para o ponto marcado no mapa · 10 m em frente · gravar sítios e voltar a eles · caixa do correio e cofre de casa e um esconderijo de produto para cada jogador |
| **Mundo** | Hora do dia · parar o tempo · qualquer tempo (meteorologia) · **vento 0-40 m/s** · câmara lenta · **densidade de pessoas e trânsito** (menos = mais FPS) · apagar os fogos à volta |
| **Caos** | Armar toda a gente · motim · todos contra ti · atirar carros ou pessoas ao ar · limpar a zona · guarda-costas · rebentar os carros à volta · explosão à frente · rebentar as cabeças à volta · **mãos no ar, toda a gente** · **toda a gente encolhida de medo** · as pessoas fogem de ti · peões neutros fogem |
| **18+ (só adultos)** | ⚠️ **Nudez. Só para jogadores adultos (18+).** Tirar a tua roupa · toda a gente à volta nua. Só personagens que o jogo diz serem adultos ficam sem roupa, nunca crianças; os outros ficam vestidos |
| **Memória** | Procurar um valor na memória do jogo, guardá-lo, mudá-lo, congelá-lo · valores com nome do `cheats.txt` |

Teclas: **Cima/Baixo** escolhe, **Enter** faz, **Esquerda/Direita** muda um valor, **letras** saltam nas listas, **Page Up/Down** de dez em dez, **Esc** ou **F8** fecha.

### Sobre o dinheiro

- O dinheiro vai logo para o bolso e podes gastá-lo; o HUD mostra o novo valor na próxima apanha ou no próximo load.
- O jogo corta o bolso a **$20.000** quando carrega um save. O trainer tira esse limite quando o jogo arranca, por isso **tem o trainer ligado quando carregares um save com mais**: sem ele, o bolso volta a $20.000.
- **$50.000.000 por caixa no máximo** (bolso, esconderijo, conta). O jogo soma o dinheiro em números de 32 bits: com limites mais altos (a 1.2.0 e a 1.3.0 usavam 999.999.999) o banco mostrava um limite da conta negativo. Um save com mais fica com $50.000.000 quando carrega com a 1.3.1.

## Mods (1.8.0)

O botão **Mods** abre o catálogo: mods feitos para o loader, descarregados e verificados (lista assinada, SHA-256 de
cada ficheiro) e instalados em qualquer build com um clique; **Remover** tira-os outra vez. Os mods correm ao lado dos
cheats do F8, no mesmo hook. Cada mod mostra como se usa (as teclas) na janela Mods.

| Mod | O que faz |
|---|---|
| **Zumbis** | As pessoas arrastam-se e vêm atrás de ti quando te ouvem: andar é silencioso, correr e disparar não. O tráfego é reduzido e as luzes ao longe apagam-se. O clima pode ser configurado se o build o suportar. |
| **Todas as portas abrem** | As portas trancadas abrem. `force = on` abre também as que uma missão mantém fechadas. |
| **Banho rápido** | Os banhos demoram uma fração do tempo. |
| **Superpoderes** | **G** voar, **X** (premido) laser dos olhos, **Z** onda de choque que atira pessoas e carros; invencível. |
| **Arma da gravidade** | **T** agarra a pessoa ou o carro para onde olhas, **Y** atira-o. |
| **Gravidade baixa** | **L**: o mundo todo cai devagar, como na Lua. |
| **Partir vidros dos carros** | **B** parte todos os vidros dos carros a 25 m. |
| **Trocar de corpo** | **F6** transforma-te na pessoa mais perto de ti, **F7** volta ao teu personagem. |

### Projetos externos

Há outros projetos públicos para modo história, cada um com o seu próprio loader e menu. Consulta a documentação e a licença de cada projeto. Eles não podem ser instalados pelo botão **Mods** deste trainer.

- [Kerosene](https://github.com/ACDevkit/Kerosene), menu independente com mods para builds compatíveis.
- [VIper](https://github.com/viper-community/viper), loader e catálogo próprios.
- [ScriptHook VI](https://github.com/modpapi/scripthook-vi), treinador para modo história offline com uma API separada.
- [Persistent Bodyguard](https://github.com/affifuddin-hazam/persistent-bodyguard), guarda-costas persistentes para ViceHook; exige esse loader e a build 1.0.2.1. O autor regista um crash ao carregar um save pelo menu de pausa.
- [Flying Cars](https://github.com/iMex6K/FlyingCarsGTAVI), carros voadores para VISE, com instalação própria.
- [QuicksilverVI](https://github.com/ApolloVulpez/QuicksilverVI), poderes de supervelocidade para VISE. É fechado e a licença limita o uso a fins pessoais.

As versões e a compatibilidade podem mudar. Confirma os requisitos nos repositórios antes de instalar.

> 🧪 **Em testes.** Os mods foram feitos e verificados contra o código do jogo, ainda não jogados. Diz-nos no
> [Discord](https://discord.gg/gtaport) o que funciona.

Faz o teu: o guia e a API pública estão em [`docs/MODDING.md`](docs/MODDING.md#português); começa por [`mods/example`](mods/example).

## Editor de saves

O botão **Editor de saves** do launcher abre os teus saves (encontra sozinho as pastas de saves do jogo, ou escolhes
uma):

- **Dinheiro**: o dinheiro de cada personagem no bolso e guardado em casa, com a quantia que quiseres até $50.000.000.
- **Lucia / Jason** (1.4.0): níveis, as barras de vida, estamina, combate e foco, habilidades e especiais.
- **Armas**: munição cheia e os tipos que faltam, todas as armas verificadas, acabamentos, peças extra.
- **Roupa**: todas as peças que o jogo já escreveu num save; conjuntos guardados (experimental).
- **Carros**: todas as garagens, turbo, transmissão e nitro nos carros estacionados.
- **Progresso** e **Mundo**: desafios, prémios, acrobacias, meditação, atividades, os 62 cheats, colecionáveis,
  lugares do mapa, assaltos, aros, ginásios e o compêndio.
- Estas abas baseiam-se no [Save Garage](https://github.com/NotHGM/save-garage) do NotHGM (GPL-3.0). Um save editado carregou no
  jogo no nosso teste; avisa-nos se algum não carregar.
- **Tudo (todos os valores)** (1.5.0): os cerca de 160.000 valores de um save numa árvore, com pesquisa; os nomes
  do jogo (em hash) aparecem onde o editor os conhece (513 nomes, p. ex. `bank_checking`). Muda um valor, copia ou
  apaga uma entrada de uma lista, desfaz, e **Comparar com outro save** mostra o que mudou entre dois saves (duplo
  clique numa linha para ir lá). As mudanças são escritas com as das abas em **Gravar as mudanças**.
- **Novo save a partir deste** (1.5.0): cria um slot novo (SARC0001 a SARC0014, um livre) a partir do save aberto,
  com o título que quiseres e, se deixares a caixa ligada, todas as abas no máximo. O original fica como estava.
  🧪 Feito e verificado contra o formato de saves do jogo; ainda não carregado no menu do jogo: avisa-nos se não
  aparecer lá.
- **O que é cada valor** (1.6.0): escolhe qualquer valor em Tudo e o editor diz o que é (o relógio, as barras e
  habilidades de uma personagem, o dinheiro, um objeto do inventário, o registo de um carro...), que tipo de valor
  guarda, a que parte do save e a que aba pertence e, para um valor que ainda ninguém decifrou, como o descobrir com
  segurança (comparar dois saves). Cerca de 100 chaves do save e 20 das suas partes explicadas, mais todos os nomes
  que o editor conhece; as chaves sem nome ganham uma etiqueta curta na árvore.
- **Save novo** (1.7.0): o nome do save novo é limpo e cortado ao que o jogo guarda, e o save é lido de volta do
  disco antes de aparecer na lista.
- **Seis línguas** (1.6.0): English, Português, Français, Español, Deutsch e Italiano, escolhidas no menu do canto
  superior direito do trainer e do editor de saves (ou `--lang fr`); todos os textos das duas janelas traduzidos.
- **Exportar JSON / Importar JSON**: o save inteiro num ficheiro de texto, para mudar o resto à mão e voltar a pô-lo.
- Antes de cada mudança fica uma cópia do save em `%LOCALAPPDATA%\XboxGameTrainer\save-backups` (**Cópias** abre-a).
- Fecha o jogo primeiro. Com mais de $20.000 por personagem, carrega o save com o trainer ligado (ver acima).
- As chaves dos saves não vêm com o trainer: da primeira vez, **Descarregar o ficheiro das chaves** vai buscar o
  ficheiro onde um terceiro as publica e verifica-o, ou **Carregar um ficheiro de chaves** usa uma cópia que tenhas.

## Logs do jogo

Quando um jogo de outra build fecha, o trainer envia ao edupode uma log dele: as peças do PC, que build, quanto tempo
correu e como acabou, e o fim das logs do jogo e do trainer, sem o teu nome de utilizador. É assim que descobrimos o
que falha em PCs e builds que não temos. Nunca os teus ficheiros, saves ou IP. Pergunta da primeira vez, e a caixa na
janela desliga-as.

## Compilar tu mesmo

Precisas do [Rust](https://rustup.rs) (com as ferramentas de C++ do Visual Studio) no Windows. Depois:

```
git clone https://github.com/edupode/Xbox-game-trainer
cd Xbox-game-trainer
build.cmd
```

O `build.cmd` compila a DLL (`crates/victory-cheats`) com o cargo e o `XboxGameTrainer.exe` (`launcher/`) com o
compilador de C# que vem com o Windows, com a DLL lá dentro. O GitHub Actions faz o mesmo em cada push
([build.yml](.github/workflows/build.yml)).

| Pasta | O quê |
|---|---|
| [`crates/victory-cheats`](crates/victory-cheats) | A DLL: trainer, pesquisa de memória, página F8, a janela por cima e o arranque sozinho para builds sem a API de mods 2 |
| [`crates/victory-mod-api`](crates/victory-mod-api) | A API de mods versão 2 do VIctory (`victory_mod_init`), partilhada com o motor do Julia's Launcher |
| [`launcher`](launcher) | O launcher de um clique (C#, .NET Framework 4) |

## ❤️ Créditos: mantém-nos, por favor

Isto é trabalho do **edupode**. Podes usar, mudar e partilhar segundo a [licença](LICENSE),
**desde que dês os créditos ao edupode e ponhas o link deste repositório** onde o usares (README, notas da versão,
página do mod, descrição do vídeo):

```
Julia's Trainer Mod Loader (formerly Xbox Game Trainer) by edupode — https://github.com/edupode/Xbox-game-trainer
```

Os créditos fazem parte do programa: a página F8, a janela por cima, o launcher e a log mostram-nos. Versões que os
tirem violam a licença (secção 7(b)).

Também assenta no trabalho de outras pessoas, creditadas em [CREDITS.md](CREDITS.md): o mapa das funções do jogo do
VIper (contribuição Whiplash, LGPL), a tabela de nativas do rage.tools, a NativeDB do ScriptHook VI (CC BY 4.0) e o motor VIctory.

## Aviso legal

Este repositório e as versões não têm ficheiros de nenhum jogo, nem nada extraído de um jogo: só o nosso código. Precisas
da tua **própria cópia legal** do jogo; este projeto não fornece nenhuma nem ajuda a obtê-la. Só para um jogador.
"Xbox" é uma marca da Microsoft; os outros nomes pertencem aos seus donos. Sem ligação nem aprovação da Microsoft ou de
qualquer editora de jogos. Titulares de direitos: vejam o [LEGAL.md](LEGAL.md) para nos contactar.

## Comunidade

Dúvidas, bugs, ideias: **[discord.gg/gtaport](https://discord.gg/gtaport)**.

## Bom saber

- Só para um jogador, na tua própria cópia do jogo.
- Alguns cheats ainda estão em teste (marcados "being tested" no menu).
- Os antivírus às vezes desconfiam de trainers, porque mudam a memória de um jogo e lhe metem uma DLL. O código está todo aqui.
