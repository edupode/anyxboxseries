# Resumo: cheats, menu F8 e mod loader (29–30/11/2026)

## O que já estava feito antes (0.3.51 / 0.3.52)

- **Menu F8**: procura na memória do jogo (número inteiro ou decimal), filtros (igual, mudou, não mudou,
  subiu, desceu), guardar um lugar, definir o valor e congelá-lo.
- **Mod loader**: as DLLs da pasta `mods` ao lado do victory.exe são carregadas antes do jogo. Cada uma
  pode ler e escrever na memória e juntar linhas suas ao F8 (`docs/MODS.md`, exemplo em `mods/hello-mod`).
- Na mesma altura: o worker `vi-hardware` do Cloudflare passou a aceitar relatórios até 1000 KB e FPS
  por série de placa e geração de frames, e saiu a 0.3.52 nos dois repositórios, com anúncio no Discord.

## O que foi feito agora (ainda sem commit, na worktree `victory-phase1`)

1. **Vigia de escrita (tecla W no F8)**, em `crates/victory-gpu/src/cheatwatch.rs`. Usa os registos de
   depuração do processador (como os "data breakpoints" de um depurador) em até 4 lugares guardados.
   Cada instrução do jogo que escreve num deles fica no registo da sessão (`cheats watch:`), com o
   endereço na imagem do jogo, os registos e a pilha. Serve para descobrir se um valor é só uma cópia.
   - Para diagnóstico, também aceita endereços por ficheiro (`VICTORY_CHEATS_WATCH_FILE`), leituras
     além de escritas, e um filtro por valor.
   - Corrigido durante os testes: parar a vigia podia fechar o jogo (uma thread ainda armada batia no
     ponto de paragem). Já tem teste.
2. **Tabela de cheats com nome (`cheats.txt` na pasta mods)**, o "menu de cheats" dentro do mod loader.
   Cada linha tem nome, tipo e caminho de ponteiros a partir da imagem do jogo, por exemplo
   `Dinheiro | whole | [[image+4A1B2C0]+18]+40`. Os cheats aparecem primeiro no F8: o Enter define o
   valor (ou liga e desliga um interruptor) e Esquerda/Direita congela. Como o caminho parte da imagem
   do jogo, continua válido de um jogo para o outro. Testado no jogo com uma linha de teste, que
   mostrou o valor certo.
3. `docs/MODS.md` explica a tecla W e o formato do `cheats.txt`.

## O que se descobriu sobre o dinheiro

Testes com o teu save (sempre numa cópia isolada, o teu save não foi tocado) e com o baú da casa:

- O valor do baú (3 202 $) aparece em **7 lugares**, mas todos são **cópias**:
  - 1 é uma variável do script do baú (a máquina virtual de scripts do motor, em `image+0x3de5f54`);
  - 2 são o destino da ligação da interface (`image+0x142c539`, chave `0xe528bf05`);
  - 4 são os contadores animados do HUD (`image+0x110c0e6`).
- **Prova**: com os 7 congelados a 50 000, fechei o baú de vez e voltei a abri-lo, e o jogo continuou a
  dizer `WITHDRAW ($3,202)`.
- Não está em cêntimos (320 200) nem como número decimal.
- O script carrega o valor das suas variáveis e passa-o a funções nativas. Nenhuma função nativa o lê
  diretamente da pilha do script, e só aparecem cópias por `memcpy`.
- Conclusão: o dinheiro verdadeiro está guardado **ofuscado** (o motor RAGE tem um tipo para isso,
  `sysObfuscated`, um XOR com uma chave) ou noutro sítio que só se lê por uma função de descodificar.

## Segunda ronda (30/11, madrugada)

- **Teste da transação**: congelei as 7 cópias a 50 000 com o baú aberto e levantei. O jogo propôs e
  levantou 3 202 $. O script vai buscar o valor real ao motor na hora; as cópias não servem nem para isso.
- **Ponto de paragem de execução** na operação NATIVE da máquina virtual (`image+0x3de750e`,
  `call r15`), já na vigia. Regista cada função nativa diferente que o script chama, com os 8 primeiros
  argumentos. Pode filtrar pelos nativos que recebem um valor, ou (logo a seguir à chamada,
  `image+0x3de7511`) pelos que o devolvem.
  - Comandos no ficheiro de vigia: `exec <endereço> r15 [valor] [rsp+b0]`.
  - Corrigido mais um caso que fechava o jogo: um ponto de execução que o DR6 não marca passa a ser
    reconhecido pelo endereço.
- Resultados:
  - 40 nativos só aparecem ao levantar. Os que recebem 2930: `image+0x3e85700`, `0x3e8e030`,
    `0x3e8d6a0`, `0x3e8b730`, `0x3ccdff0`, `0x3cce040`. Analisei-os e nenhum é o dinheiro (perguntas
    sim/não, uma tabela de definições, um contador fixo em `image+0xABBEF44`).
  - **Nenhum nativo devolve 2930** ao entrar em CASH ou WITHDRAW. O saldo chega ao script por outra via:
    um nativo que o escreve num ponteiro, ou uma variável global do script guardada codificada.
- Hash que aparece em várias destas chamadas: `0x7b78a969` (provavelmente o inventário ou o baú).

## Terceira ronda (30/11, manhã)

- A vigia passou a seguir **ponteiros nos argumentos**: apanha um nativo que escreva o valor através de
  um ponteiro.
  - Com o HUD a mostrar 272 $ e 2 930 $, nenhum nativo devolveu nem escreveu esses valores. A interface
    guarda-os e só os recebe quando mudam.
- **Ecrã durante os testes**: desligar o monitor por mensagem põe este portátil em *modern standby*. O PC
  dormiu das ~03:30 às 09:50 e o jogo de teste perdeu a placa gráfica ao acordar. Agora os testes usam um
  ecrã preto por cima de tudo (`black-screen.ps1`), que mantém o PC acordado e fecha com qualquer tecla ou
  movimento do rato físico. As teclas vão diretas ao motor (`VICTORY_KEYS_FILE`, agora com `Space`) e as
  imagens vêm das capturas internas, por isso nada acende o ecrã.
  - O brilho não se consegue baixar pelo Windows neste ecrã (o WMI diz sempre 0).
  - Pelas teclas do motor a câmara roda de forma pouco previsível, por isso andar até ao baú às cegas é
    lento.

## Vida: encontrada e a funcionar (30/11)

- O nativo da vida (`image+0x3c09f50`) chama `image+0x5dab190`, que lê um decimal com
  `vmovss xmm0,[[comp+0x68]+0x40]` (`image+0x4e3fa84`). A estrutura da vida tem `+0x34` = 100,
  `+0x3c` = **máximo (200)** e `+0x40` = **vida atual**.
- Prova: com a vida a 0 o ecrã ficou vermelho; com 200 voltou ao normal.
- A procura de ponteiros (`ptrscan`, nova) deu 98 caminhos a partir da imagem do jogo. Destes, **7
  continuaram certos noutro jogo**. O escolhido funcionou num terceiro jogo:
  - `Vida | decimal | [[image+7c17ba0]+120]+130`
  - `Vida máxima | decimal | [[image+7c17ba0]+120]+12c`
- **Vida infinita testada**: com a linha congelada, escrevi 5 e um instante depois estava outra vez a 200,
  sem ecrã vermelho. Sem congelar ficou a 5 e o ecrã ficou vermelho.
- Está em `mods/cheats.txt` (copiar para a pasta `mods` ao lado do victory.exe). Ainda não foi testado
  fora de casa, com a Lucia, nem depois de outras missões.

## Munição: ainda não

- A roda mostra a pistola com 15 + 77, mas dentro de casa o Jason não tira a arma, por isso a munição não
  muda. 77 está em 137 mil lugares.
- Junto ao motor: tecla **G** para disparar e **Espaço** nas teclas por ficheiro. Falta um save fora de
  casa com a pistola na mão.

## Trainer portado do Whiplash (30/11, tarde)

- O Whiplash (github.com/Ancient-Souzou/Whiplash-Contribution) traz o trainer **VIper**, com o mapa de 108
  funções do jogo. Os 108 batem byte a byte com o nosso `the game's executable` (a mesma build 1.0.2.1).
  - Só copiámos endereços. O código é nosso e nada do Whiplash foi corrido nem compilado.
  - A cópia do código deles não tinha executáveis nem scripts que descarregassem coisas.
- Novo `crates/victory-gpu/src/trainer.rs`:
  - antes de usar cada uma das 25 funções do jogo, compara os bytes;
  - intercepta a função dos códigos de cheat do jogo (`image+0x1BAE8B0`), que corre nas threads do próprio
    jogo, e faz lá o trabalho.
- No topo do F8 ficaram: **INVENCÍVEL**, **MUNIÇÃO INFINITA**, **STAMINA INFINITA**, **NUNCA PROCURADO**,
  **VELOCIDADE A CORRER** (1x a 2x), **CURAR**, **NÍVEL DE PROCURADO** e **PERMITIR ARMAS**.
- **Melhorias em relação ao VIper:**
  - os interruptores ficam guardados em `trainer.txt` e voltam ligados no jogo seguinte;
  - a invencibilidade também levanta o jogador quando cai e volta a encher a vida;
  - tudo é aplicado de novo duas vezes por segundo e quando o personagem muda;
  - se uma função não bater certo, só se desliga o cheat que a usa;
  - o menu passou a deslizar quando tem mais linhas do que cabem.
- **Testado num jogo isolado (save do baú, em casa):**
  - o gancho correu e o trainer ficou **READY**;
  - com a vida a 5 o ecrã ficou vermelho, e com a invencibilidade ligada a vida voltou ao máximo do jogo (170)
    meio segundo depois;
  - a munição infinita liga e desliga o bit do carregador infinito (`01`/`00`);
  - a stamina e a velocidade foram aplicadas sem erros;
  - num segundo arranque os interruptores voltaram sozinhos.
- **Limites vistos:**
  - na vizinhança de casa o jogo não deixa tirar armas ("You can't equip a weapon while in your
    neighborhood") e mantém o procurado em 0, por isso não deu para disparar nem ver estrelas;
  - o byte da reserva de munição não mudou à vista;
  - o menu F8 não foi fotografado, porque o PC estava bloqueado.

## Os cheats do próprio jogo e a correção AMD (30/11, tarde)

- Desmontei a função dos códigos de cheat:
  - cada botão do comando vira uma letra, entregue a `image+0x3013500`;
  - um código certo corre uma entrada da tabela em `image+0x63B6D10`.
- Os 16 cheats do jogo:

  | Entrada | Efeito | Função |
  |---|---|---|
  | 2 | vida, colete, reparar o carro e apagar o fogo | `0x30119E0` |
  | 3 | +1 estrela | `0x2367300` |
  | 4 | −1 estrela | `0x2367CB0` |
  | 6 | clima seguinte | `0x23720A0` |
  | 7 a 15 | carros (8 modelos) | `0x3011D30` |
  | 0, 1 e 5 | só mostram uma mensagem ou não fazem nada | — |

  O carro do jogador está em `image+0xAB760C8`.
- Entraram no F8:
  - **VIDA+COLETE+CARRO**;
  - **CLIMA SEGUINTE**;
  - **CRIAR CARRO** (1 a 8);
  - **REPARAR O MEU CARRO**;
  - −1/+1 estrela com Esquerda/Direita no nível de procurado.
- Testado:
  - com a vida a 5, o cheat de vida do jogo pôs a vida em 170;
  - o clima e o carro correram sem erros, mas dentro de casa, de noite, não se vê o resultado;
  - as estrelas ficaram em 0 na vizinhança;
  - reparar sem carro avisa.
- **Correção AMD** (do Whiplash, `VICTORY_RAW_UNALIGNED`):
  - o que estava mal: as listas de objetos que não começam alinhadas a 16 bytes eram lidas como zeros, e
    os objetos desapareciam;
  - a correção torna-as vistas "raw" e move o descritor;
  - portada para `descriptor/host.rs`, com o teste dela;
  - o launcher liga-a sozinho nas Radeon;
  - numa NVIDIA não muda nada, porque o formato dos descritores é outro e o código volta ao caminho antigo
    (confirmado no registo);
  - o efeito numa Radeon não foi testado aqui.

## Ferramentas novas (vigia)

- `search <tipo> <de> <até>` (procura por intervalo), `ptrscan <endereço> [níveis] [desvio]`,
  `cheat <nome> on|off|<valor>` (`_` no lugar dos espaços), e um registo por nativo da primeira e da
  última resposta.

## Próximos passos possíveis

- Seguir a chamada nativa que o script faz logo antes de guardar o valor e desmontar a função que
  devolve o dinheiro. Aí aparece a descodificação e o sítio real.
- Entretanto, a vida, a munição e o nível de procurado costumam ser números simples. Esses dá para
  encontrar com o F8 e pôr no `cheats.txt` com um caminho de ponteiros.
