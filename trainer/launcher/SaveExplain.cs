// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// What a value of the save is, for the save editor's "Everything" window: the part of the save it is in, what it is
// where the editor's own tabs know it (the hashes they read, named in SaveMore, SaveMoney, SaveGrowth, SaveItems,
// SaveWeapons, SaveVehicles, SaveProgress and SaveWorldProgress), what kind of value it is, and a word of care where
// nobody knows yet. Nothing here is guessed from a name alone without saying so.

using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace XboxGameTrainer
{
    static class SaveExplain
    {
        /// "$0x7a47cb05" -> 0x7a47cb05; 0 when the key is not a hash.
        static uint Hash(string key)
        {
            uint h;
            if (key == null || !key.StartsWith("$0x") || key.Length != 11) return 0;
            return uint.TryParse(key.Substring(3), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out h) ? h : 0;
        }

        static bool IsSectionKey(TNode n) { return n.Parent != null && (n.Parent.Key == SaveMore.Code || n.Parent.Key == SaveMore.Script); }

        /// The section a value is in (the key under a block's Code or Script object), 0 above the sections.
        static uint SectionOf(TNode n)
        {
            TNode sec = null;
            for (var x = n; x != null && x.Parent != null; x = x.Parent)
                if (IsSectionKey(x)) sec = x;
            return sec != null ? Hash(sec.Key) : 0;
        }

        /// A part of the save: what it holds and the tab that changes it (null if none).
        static string Section(uint s, out string tab)
        {
            tab = null;
            switch (s)
            {
                case 0x46f14889: tab = "Lucia / Jason"; return App.L("Physique: Lucia's and Jason's strength, cardio and focus levels and points.", "Físico: os níveis e pontos de força, cardio e foco da Lucia e do Jason.");
                case 0x0635cbd9: tab = App.L("Money, Progress", "Dinheiro, Progresso"); return App.L("Stats: the game's counters (money owned, missions, challenges, distances and many more), one table of values per character.", "Estatísticas: os contadores do jogo (dinheiro, missões, desafios, distâncias e muitos mais), uma tabela de valores por personagem.");
                case 0x22a87829: tab = "Lucia / Jason, " + App.L("World", "Mundo"); return App.L("Player characters: each one's attributes (bar lengths, skills, special meter) and Lucia and Jason's relationship.", "Personagens: os atributos de cada um (comprimento das barras, skills, medidor especial) e a relação da Lucia e do Jason.");
                case 0x9653b39d: tab = App.L("Wardrobe, World", "Roupa, Mundo"); return App.L("Looks: the outfits each character wears and has saved, and the armour of the vest.", "Aspeto: as roupas que cada personagem veste e guardou, e a armadura do colete.");
                case 0xe528fe31: tab = App.L("World", "Mundo"); return App.L("The player's body: health.", "O corpo do jogador: a vida.");
                case 0x765fb4e3: tab = App.L("World", "Mundo"); return App.L("The game clock: the time of day and the date.", "O relógio do jogo: a hora do dia e a data.");
                case 0x5399d3f4: tab = App.L("World", "Mundo"); return App.L("Persistence: a copy of the clock and other values the game keeps from one session to the next.", "Persistência: uma cópia do relógio e outros valores que o jogo guarda de uma sessão para a outra.");
                case 0xec2a7ce9: return App.L("The start: where and when the player appears when the save loads.", "O início: onde e quando o jogador aparece quando o save carrega.");
                case 0x6ac593ca: tab = App.L("World", "Mundo"); return App.L("The map's fog: which regions of the map are revealed.", "O nevoeiro do mapa: que regiões do mapa estão reveladas.");
                case 0xd3f59a5e: tab = App.L("Money, Weapons, Wardrobe", "Dinheiro, Armas, Roupa"); return App.L("Inventories: what each character carries and owns (cash, guns and ammo, clothes, consumables), one entry per item.", "Inventários: o que cada personagem leva e tem (dinheiro, armas e munição, roupa, consumíveis), uma entrada por item.");
                case 0x7e56d644: tab = App.L("Cars", "Carros"); return App.L("Vehicles: your cars, where they are parked, their parts and who owns them.", "Veículos: os teus carros, onde estão estacionados, as peças e de quem são.");
                case 0x39f9d084: tab = App.L("Cars", "Carros"); return App.L("Vehicle tracking: records the game keeps of the vehicles you took.", "Registo de veículos: o que o jogo guarda dos veículos que levaste.");
                case 0x6296c122: tab = App.L("Cars", "Carros"); return App.L("The bank ledger: entries and balances of the accounts.", "O registo do banco: movimentos e saldos das contas.");
                case 0xdbf71c51: tab = App.L("Progress", "Progresso"); return App.L("The compendium: entries the game has unlocked for weapons, vehicles and more.", "O compêndio: entradas que o jogo desbloqueou para armas, veículos e mais.");
                case 0x3000010d: tab = App.L("Progress", "Progresso"); return App.L("Challenges: each challenge and how far it is.", "Desafios: cada desafio e até onde vai.");
                case 0x5299e475: tab = App.L("Progress", "Progresso"); return App.L("Completion: the figures behind the 100% completion.", "Conclusão: os números por trás dos 100%.");
                case 0xe4fcc5fa: tab = App.L("Progress", "Progresso"); return App.L("Collectibles: the ones found, by kind.", "Colecionáveis: os encontrados, por tipo.");
                case 0x940e954d: tab = App.L("Progress", "Progresso"); return App.L("Discoveries: what the player has found and studied (animals, weapons and more).", "Descobertas: o que o jogador encontrou e estudou (animais, armas e mais).");
                case 0xdee848ca: tab = App.L("Progress", "Progresso"); return App.L("Places the game remembers on the map and their state.", "Locais do mapa que o jogo lembra e o seu estado.");
                case 0x557e6aef: tab = App.L("Progress", "Progresso"); return App.L("Social: posts and contacts in the game's phone apps.", "Social: publicações e contactos nas apps do telemóvel do jogo.");
            }
            return null;
        }

        /// A value the editor's tabs know by its hash: a short name for the tree and what it is.
        static bool Field(uint k, out string name, out string text)
        {
            name = text = null;
            switch (k)
            {
                // the clock (SimpleVariables, Persistence)
                case 0xc8893d05: name = App.L("hour", "hora"); text = App.L("The hour of the game clock, 0 to 23. The World tab sets it.", "A hora do relógio do jogo, de 0 a 23. O separador Mundo muda-a."); return true;
                case 0xfb8c5018: name = App.L("minute", "minuto"); text = App.L("The minute of the game clock, 0 to 59.", "O minuto do relógio do jogo, de 0 a 59."); return true;
                case 0xae65d6cb: name = App.L("second", "segundo"); text = App.L("The second of the game clock, 0 to 59.", "O segundo do relógio do jogo, de 0 a 59."); return true;
                case 0x9ebbbabf: name = App.L("year", "ano"); text = App.L("The year of the game's date.", "O ano da data do jogo."); return true;
                case 0xbb64a995: name = App.L("month", "mês"); text = App.L("The month of the game's date, counted from 0 (0 is January).", "O mês da data do jogo, contado a partir de 0 (0 é janeiro)."); return true;
                case 0xdbcb068b: name = App.L("day", "dia"); text = App.L("The day of the month of the game's date.", "O dia do mês da data do jogo."); return true;
                case 0x98775f68: name = App.L("last time of day", "última hora do dia"); text = App.L("When the player last was in the game, in seconds since 1970 of the game's date.", "Quando o jogador esteve no jogo pela última vez, em segundos desde 1970 da data do jogo."); return true;
                // the relationship (PlayerCharacter)
                case 0xab1347a3: name = App.L("relationship", "relação"); text = App.L("Lucia and Jason's relationship now. The World tab sets it between the two limits beside it.", "A relação da Lucia e do Jason agora. O separador Mundo muda-a entre os dois limites ao lado."); return true;
                case 0xe32a3fbf: name = App.L("relationship, lowest", "relação, mínimo"); text = App.L("The lowest the relationship can be at this point of the story.", "O mínimo que a relação pode ter neste ponto da história."); return true;
                case 0x41319109: name = App.L("relationship, highest", "relação, máximo"); text = App.L("The highest the relationship can be at this point of the story.", "O máximo que a relação pode ter neste ponto da história."); return true;
                case 0x5a51aa09:
                case 0xa166f47a: name = App.L("relationship locked", "relação bloqueada"); text = App.L("true while the story keeps the relationship where it is.", "true enquanto a história mantém a relação onde está."); return true;
                // the body and the vest
                case 0x0834e1d0: name = App.L("health", "vida"); text = App.L("The player's health. The World tab sets it, up to 250.", "A vida do jogador. O separador Mundo muda-a, até 250."); return true;
                case 0x45b925e3: name = App.L("armour now", "armadura agora"); text = App.L("How much armour this part of the vest has now.", "Quanta armadura esta parte do colete tem agora."); return true;
                case 0x9f8e2fa0: name = App.L("armour, most", "armadura, máximo"); text = App.L("The most armour this part of the vest can have.", "O máximo de armadura que esta parte do colete pode ter."); return true;
                case 0x5e8a4ee1: name = App.L("vest parts", "partes do colete"); text = App.L("The parts of the vest, each with its armour.", "As partes do colete, cada uma com a sua armadura."); return true;
                // the map
                case 0x31bfd061: name = App.L("revealed regions", "regiões reveladas"); text = App.L("The list of map regions without fog. The World tab adds the missing ones.", "A lista das regiões do mapa sem nevoeiro. O separador Mundo junta as que faltam."); return true;
                case 0xbf2c8a79: name = App.L("region", "região"); text = App.L("Which region of the map (the game's code for it).", "Que região do mapa (o código do jogo para ela)."); return true;
                case 0x9e96c714: name = App.L("how revealed", "quanto revelada"); text = App.L("How much of this map region is revealed.", "Quanto desta região do mapa está revelado."); return true;
                case 0x3521b964: name = App.L("layout version", "versão do formato"); text = App.L("The version of this part's layout: the game reads it to know how the rest is written. Do not change it.", "A versão do formato desta parte: o jogo lê-a para saber como o resto está escrito. Não mudes."); return true;
                // physique
                case 0x149f1b42: name = "Lucia"; text = App.L("Lucia's physique record: her three levels and their points.", "O registo físico da Lucia: os três níveis e os pontos."); return true;
                case 0x6e3c5198: name = "Jason"; text = App.L("Jason's physique record: his three levels and their points.", "O registo físico do Jason: os três níveis e os pontos."); return true;
                case 0x2c4379f2: name = App.L("strength level", "nível de força"); text = App.L("The strength level, counted from 0 (0 to 4 are levels 1 to 5). The Lucia and Jason tabs set it.", "O nível de força, contado a partir de 0 (0 a 4 são os níveis 1 a 5). Os separadores Lucia e Jason mudam-no."); return true;
                case 0x381bd0ae: name = App.L("cardio level", "nível de cardio"); text = App.L("The cardio level, counted from 0 (0 to 3 are levels 1 to 4).", "O nível de cardio, contado a partir de 0 (0 a 3 são os níveis 1 a 4)."); return true;
                case 0xd3de8c6b: name = App.L("focus level", "nível de foco"); text = App.L("The focus level, counted from 0 (0 to 3 are levels 1 to 4).", "O nível de foco, contado a partir de 0 (0 a 3 são os níveis 1 a 4)."); return true;
                case 0x6d5fdcac: name = App.L("strength points", "pontos de força"); text = App.L("The points earned toward the next strength level.", "Os pontos ganhos para o próximo nível de força."); return true;
                case 0xbbacaf36: name = App.L("cardio points", "pontos de cardio"); text = App.L("The points earned toward the next cardio level.", "Os pontos ganhos para o próximo nível de cardio."); return true;
                case 0x168792d9: name = App.L("focus points", "pontos de foco"); text = App.L("The points earned toward the next focus level.", "Os pontos ganhos para o próximo nível de foco."); return true;
                case 0x98a91935: name = App.L("strength progress", "progresso da força"); text = App.L("Strength progress, in quarters of a level.", "O progresso da força, em quartos de nível."); return true;
                // attribute sets (PlayerCharacter)
                case 0xdad204f6: name = App.L("attribute sets", "conjuntos de atributos"); text = App.L("One set of attributes per character.", "Um conjunto de atributos por personagem."); return true;
                case 0xacec22be: name = App.L("whose", "de quem"); text = App.L("Which character this set belongs to (the game's code for the name).", "A que personagem pertence este conjunto (o código do jogo para o nome)."); return true;
                case 0x749dbb9e: name = App.L("attributes", "atributos"); text = App.L("The character's 37 attributes: the first four are the bar lengths (health, stamina, melee stamina, focus, 0 to 100, again at 30 to 33); skills and the special meter are further on. The Lucia and Jason tabs set them.", "Os 37 atributos da personagem: os quatro primeiros são o comprimento das barras (vida, fôlego, fôlego de luta, foco, 0 a 100, repetidos de 30 a 33); as skills e o medidor especial vêm depois. Os separadores Lucia e Jason mudam-nos."); return true;
                // inventories
                case 0x789bdd41: name = App.L("inventories", "inventários"); text = App.L("The inventories: one per character and per place items are kept.", "Os inventários: um por personagem e por sítio onde se guardam itens."); return true;
                case 0x3e226822: name = App.L("inventory id", "id do inventário"); text = App.L("Which inventory this is.", "Que inventário é este."); return true;
                case 0xabb1e011: name = App.L("items", "itens"); text = App.L("The items in this inventory.", "Os itens deste inventário."); return true;
                case 0xd558e4da: name = App.L("containers", "contentores"); text = App.L("What holds what: each item's container.", "O que guarda o quê: o contentor de cada item."); return true;
                case 0x62edb0ef: name = App.L("history", "histórico"); text = App.L("What the inventory has had: the game keeps it to know what was already given.", "O que o inventário já teve: o jogo guarda-o para saber o que já foi dado."); return true;
                case 0xb4bfeab1: name = App.L("item id", "id do item"); text = App.L("This item's own number, unique in the save. Do not give two items the same.", "O número próprio deste item, único no save. Não dês o mesmo a dois itens."); return true;
                case 0xc5730137: name = App.L("inside", "dentro de"); text = App.L("The item this one is inside (its id).", "O item dentro do qual este está (o id)."); return true;
                case 0xbe8e255c: name = App.L("item type", "tipo de item"); text = App.L("What the item is: the game's code for its name (a gun, a piece of clothing, cash...).", "O que o item é: o código do jogo para o nome (uma arma, uma peça de roupa, dinheiro...)."); return true;
                case 0x12ae4287: name = App.L("slot", "espaço"); text = App.L("Where the item sits in its container.", "Onde o item fica no contentor."); return true;
                case 0xe3fead7a: name = App.L("quantity", "quantidade"); text = App.L("How many: for cash, the dollars; for ammo, the rounds. The Money tab sets the cash, up to 50,000,000.", "Quantos: no dinheiro, os dólares; na munição, as balas. O separador Dinheiro muda o dinheiro, até 50.000.000."); return true;
                case 0x63b44f39: name = App.L("flags", "marcas"); text = App.L("The item's marks, as bits (new, favourite and others).", "As marcas do item, em bits (novo, favorito e outras)."); return true;
                case 0x9dac6294: name = App.L("worn", "vestido"); text = App.L("Whether the piece of clothing is being worn.", "Se a peça de roupa está vestida."); return true;
                case 0xfc8f2620: name = App.L("main inventory", "inventário principal"); text = App.L("The character's main inventory.", "O inventário principal da personagem."); return true;
                case 0xc84eb3e9: name = App.L("favourite", "favorito"); text = App.L("Whether the item is marked as a favourite.", "Se o item está marcado como favorito."); return true;
                case 0x4b22373a: name = App.L("damage", "dano"); text = App.L("The weapon's damage figures.", "Os números de dano da arma."); return true;
                case 0xc0251e62: name = App.L("attachments", "acessórios"); text = App.L("The parts fitted to the weapon (scopes, grips, magazines).", "As peças montadas na arma (miras, punhos, carregadores)."); return true;
                // stats tables
                case 0x97232209: name = App.L("money stats", "estatísticas do dinheiro"); text = App.L("The table of money stats: money owned now, in the pocket, the bank and the stash, and more.", "A tabela das estatísticas do dinheiro: o dinheiro que tens agora, no bolso, no banco e guardado, e mais."); return true;
                case 0x450ce2f0: name = App.L("values", "valores"); text = App.L("The values of the stats, in the same order as the ids beside them.", "Os valores das estatísticas, pela mesma ordem dos ids ao lado."); return true;
                case 0x92f37a48: name = App.L("stat ids", "ids das estatísticas"); text = App.L("Which stat each value is (the game's code for the stat's name).", "Que estatística é cada valor (o código do jogo para o nome)."); return true;
                case 0x46be9d78: name = App.L("whose stat", "de quem"); text = App.L("Which character each value belongs to.", "A que personagem pertence cada valor."); return true;
                case 0x4d20ff5b: name = App.L("qualifiers", "qualificadores"); text = App.L("What each value counts more exactly (a place, a kind).", "O que cada valor conta ao certo (um sítio, um tipo)."); return true;
                case 0x50983a95: name = App.L("stat names", "nomes das estatísticas"); text = App.L("The names of the stats this table holds.", "Os nomes das estatísticas desta tabela."); return true;
                case 0x592f1d24: name = App.L("stat qualifiers", "qualificadores"); text = App.L("The qualifiers of the stats this table holds.", "Os qualificadores das estatísticas desta tabela."); return true;
                case 0xe93457ea: name = App.L("stat owners", "donos"); text = App.L("Which character each stat of this table belongs to.", "A que personagem pertence cada estatística desta tabela."); return true;
                // unlocks and discoveries
                case 0xc17a88eb: name = App.L("unlock ids", "ids dos desbloqueios"); text = App.L("The things unlocked (the game's codes), in the same order as their states.", "As coisas desbloqueadas (os códigos do jogo), pela mesma ordem dos estados."); return true;
                case 0xd681b464: name = App.L("unlock states", "estados dos desbloqueios"); text = App.L("Each unlock's state, packed in bits. The Progress and Weapons tabs set them.", "O estado de cada desbloqueio, em bits. Os separadores Progresso e Armas mudam-nos."); return true;
                case 0x1b02caf4: name = App.L("discoveries", "descobertas"); text = App.L("What has been discovered, kind by kind.", "O que foi descoberto, tipo a tipo."); return true;
                case 0x53786a88: name = App.L("kind", "tipo"); text = App.L("The kind of discovery (animal, weapon...).", "O tipo de descoberta (animal, arma...)."); return true;
                case 0x872289a1: name = App.L("names", "nomes"); text = App.L("What was discovered (the game's codes for the names).", "O que foi descoberto (os códigos do jogo para os nomes)."); return true;
                case 0x4b621302: name = App.L("discovery flags", "marcas"); text = App.L("Each discovery's marks, as bits (seen, studied).", "As marcas de cada descoberta, em bits (visto, estudado)."); return true;
                // vehicles
                case 0x74b31be3: name = App.L("records", "registos"); text = App.L("The vehicles' records, one per vehicle.", "Os registos dos veículos, um por veículo."); return true;
                case 0x1b60404d: name = App.L("record id", "id do registo"); text = App.L("Which vehicle record this is.", "Que registo de veículo é este."); return true;
                case 0x68c27e33: name = App.L("record version", "versão do registo"); text = App.L("The version of the record's layout. Do not change it.", "A versão do formato do registo. Não mudes."); return true;
                case 0x5405a4f4: name = App.L("checksum", "verificação"); text = App.L("A checksum of the record's bytes: the game checks it. Change the bytes and this no longer matches; the Cars tab writes both.", "Uma soma de verificação dos bytes do registo: o jogo confirma-a. Se mudares os bytes deixa de bater; o separador Carros escreve os dois."); return true;
                case 0x08ccb621: name = App.L("record bytes", "bytes do registo"); text = App.L("The vehicle itself (model, colours, parts, damage) packed in bytes. Change it with the Cars tab.", "O próprio veículo (modelo, cores, peças, danos) em bytes. Muda-o com o separador Carros."); return true;
                case 0x6ebbccb1: name = App.L("vehicle", "veículo"); text = App.L("A vehicle.", "Um veículo."); return true;
                case 0xfb1eff6a: name = App.L("owner", "dono"); text = App.L("Who owns the vehicle.", "De quem é o veículo."); return true;
                case 0xc63eb2eb: name = App.L("parked at", "estacionado em"); text = App.L("Where the vehicle is parked.", "Onde o veículo está estacionado."); return true;
                case 0xb4ca9f4d: name = App.L("property", "propriedade"); text = App.L("The garage or property the vehicle belongs to.", "A garagem ou propriedade a que o veículo pertence."); return true;
                case 0x3ac987de: name = App.L("impounded", "apreendido"); text = App.L("Whether the vehicle is at the impound.", "Se o veículo está no depósito da polícia."); return true;
                case 0xd65b1f97: name = App.L("key", "chave"); text = App.L("The vehicle's key in the inventory.", "A chave do veículo no inventário."); return true;
                case 0x6a775761: name = App.L("radio", "rádio"); text = App.L("The radio station the vehicle had on.", "A estação de rádio que o veículo tinha ligada."); return true;
                case 0xa0481ea1: name = App.L("repair", "reparação"); text = App.L("The vehicle's repair state.", "O estado de reparação do veículo."); return true;
                case 0x851442d9: name = App.L("serial", "número de série"); text = App.L("The vehicle's own number.", "O número próprio do veículo."); return true;
                case 0xcba9e511: name = App.L("preset", "predefinição"); text = App.L("The look the vehicle was made with.", "O aspeto com que o veículo foi feito."); return true;
                case 0x1e1e8a08: name = App.L("checking account", "conta à ordem"); text = App.L("The checking account's entries in the ledger.", "Os movimentos da conta à ordem no registo."); return true;
                case 0x9d8e7980: name = App.L("entry", "movimento"); text = App.L("One entry of the ledger.", "Um movimento do registo."); return true;
                case 0x6d0bd92f: name = App.L("account owner", "dono da conta"); text = App.L("Whose account this is.", "De quem é esta conta."); return true;
                case 0x818f6f6d: name = App.L("balance", "saldo"); text = App.L("The account's balance, in dollars.", "O saldo da conta, em dólares."); return true;
                // outfits
                case 0x32fe6867: name = App.L("players' outfits", "roupas dos jogadores"); text = App.L("The outfits of each character.", "As roupas de cada personagem."); return true;
                case 0x05d6ce7c: name = App.L("outfits", "roupas"); text = App.L("The saved outfits. The Wardrobe tab fills the empty ones.", "As roupas guardadas. O separador Roupa preenche as vazias."); return true;
            }
            return false;
        }

        /// The same for keys that are words in the save ("x", "data").
        static bool WordField(string key, out string name, out string text)
        {
            name = text = null;
            switch (key)
            {
                case "$x": case "x": name = "x"; text = App.L("A position: east-west, in metres on the map.", "Uma posição: este-oeste, em metros no mapa."); return true;
                case "$y": case "y": name = "y"; text = App.L("A position: north-south, in metres on the map.", "Uma posição: norte-sul, em metros no mapa."); return true;
                case "$z": case "z": name = "z"; text = App.L("A position: the height, in metres.", "Uma posição: a altura, em metros."); return true;
                case "$data": name = "data"; text = App.L("The data of this block.", "Os dados deste bloco."); return true;
                case "$content": name = "content"; text = App.L("What this block holds.", "O que este bloco guarda."); return true;
                case "$key": name = "key"; text = App.L("The name of an entry of a table.", "O nome de uma entrada de uma tabela."); return true;
                case "$value": name = "value"; text = App.L("The value of an entry of a table.", "O valor de uma entrada de uma tabela."); return true;
                case "$type": name = "type"; text = App.L("The kind of this entry.", "O tipo desta entrada."); return true;
                case "CodeSaveBlocks": text = App.L("The blocks the game's code writes: characters, inventories, vehicles, the clock, stats...", "Os blocos que o código do jogo escreve: personagens, inventários, veículos, o relógio, estatísticas..."); return true;
                case "ScriptSaveBlocks": text = App.L("The blocks the game's mission scripts write: missions, activities and the story's own markers.", "Os blocos que os scripts das missões escrevem: missões, atividades e os marcadores da própria história."); return true;
                case SaveMore.Code: name = App.L("code block", "bloco de código"); text = App.L("A block written by the game's code; its one key says which part of the save it is.", "Um bloco escrito pelo código do jogo; a sua chave diz que parte do save é."); return true;
                case SaveMore.Script: name = App.L("script block", "bloco de script"); text = App.L("A block written by a mission script; its one key says which part of the save it is.", "Um bloco escrito por um script de missão; a sua chave diz que parte do save é."); return true;
            }
            return false;
        }

        static readonly Regex MissionId = new Regex("^[a-z]{2,4}_[a-z0-9]+(_[a-z0-9]+)?$");

        /// What a name from the editor's tables stands for, where its form says it plainly; null otherwise.
        public static string ByName(string name)
        {
            if (name == null) return null;
            if (name == "bank_checking") return App.L("the checking account", "a conta à ordem");
            if (name == "bank_savings") return App.L("the savings account", "a conta poupança");
            if (name.StartsWith("moneyownednow")) return App.L("a money counter (money owned now: in all, in the pocket, in the bank, in savings or in the stash)", "um contador do dinheiro (o que tens agora: no total, no bolso, no banco, na poupança ou guardado)");
            if (name.StartsWith("weaponspec_")) return App.L("a weapon: ", "uma arma: ") + name.Substring(11).Replace('_', ' ');
            if (name.StartsWith("consumable_pocket_")) return App.L("a consumable carried in the pocket: ", "um consumível levado no bolso: ") + name.Substring(18).Replace('_', ' ');
            if (name.StartsWith("convenience_")) return App.L("a convenience store on the map (it can be robbed)", "uma loja de conveniência no mapa (pode ser assaltada)");
            if (name.StartsWith("bank_") && name.Contains("_sg")) return App.L("a bank on the map (it can be robbed)", "um banco no mapa (pode ser assaltado)");
            if (name.StartsWith("pawn_")) return App.L("a pawn shop on the map", "uma loja de penhores no mapa");
            if (name.StartsWith("loan_")) return App.L("a payday loan shop on the map", "uma loja de empréstimos no mapa");
            if (name.StartsWith("deli_")) return App.L("a deli on the map", "uma charcutaria no mapa");
            if (name.StartsWith("kiosk_")) return App.L("a kiosk on the map", "um quiosque no mapa");
            if (name.StartsWith("ammunation")) return App.L("a gun shop on the map", "uma loja de armas no mapa");
            if (name.StartsWith("compound")) return App.L("a gang compound", "um complexo de um gangue");
            if (name.StartsWith("basketballhoop") || name == "hoops" || name == "hoopfound") return App.L("the basketball hoops", "os cestos de basquetebol");
            if (name.StartsWith("slotid_")) return App.L("a place items go in the inventory: ", "um sítio onde os itens vão no inventário: ") + name.Substring(7).Replace('_', ' ');
            if (name.StartsWith("num") || name.StartsWith("total") || name.StartsWith("unique") || name.EndsWith("completed") || name.EndsWith("unlocked"))
                return App.L("a progress counter: ", "um contador de progresso: ") + name;
            if (MissionId.IsMatch(name)) return App.L("probably a mission or a mission step (the game's short id)", "provavelmente uma missão ou um passo de missão (o id curto do jogo)");
            return null;
        }

        /// The short name the tree shows beside a hashed key, or null.
        public static string Short(TNode n)
        {
            if (n == null || n.Key == null) return null;
            string name, text;
            uint h = Hash(n.Key);
            if (h != 0 && Field(h, out name, out text)) return name;
            if (WordField(n.Key, out name, out text)) return name;
            if (h != 0 && IsSectionKey(n))
            {
                string tab; var s = Section(h, out tab);
                if (s != null) { int c = s.IndexOf(':'); return c > 0 ? s.Substring(0, c) : null; }
            }
            return null;
        }

        /// Everything known about a value, a few lines for the Everything window.
        public static string Explain(TDoc d, TNode n)
        {
            if (n == null) return "";
            var lines = new System.Collections.Generic.List<string>();
            string name, text;
            uint h = Hash(n.Key);
            uint sec = SectionOf(n);
            bool known = false;

            // What it is.
            if (h != 0 && Field(h, out name, out text)) { lines.Add(text); known = true; }
            else if (n.Key != null && WordField(n.Key, out name, out text)) { lines.Add(text); known = true; }
            else if (h != 0 && IsSectionKey(n))
            {
                string tab; var s = Section(h, out tab);
                if (s != null) { lines.Add(s + (tab != null ? App.L(" Tab: ", " Separador: ") + tab + "." : "")); known = true; }
            }
            if (!known && n.Key != null)
            {
                var label = SaveTree.Label(n.Key);
                if (label != n.Key)
                {
                    var word = label.Split(new[] { " · " }, StringSplitOptions.None)[0];
                    var by = ByName(word);
                    lines.Add(App.L("Named in the game: ", "Nome no jogo: ") + word + (by != null ? " (" + by + ")." : "."));
                    known = by != null;
                }
            }
            if (!known && n.Parent != null && n.Parent.Kind == TKind.Arr)
            {
                string pn, ptext;
                uint ph = Hash(n.Parent.Key);
                if ((ph != 0 && Field(ph, out pn, out ptext)) || (n.Parent.Key != null && WordField(n.Parent.Key, out pn, out ptext)))
                {
                    lines.Add(App.L("Entry ", "Entrada ") + n.Index + App.L(" of: ", " de: ") + ptext);
                    known = true;
                }
                else lines.Add(App.L("Entry ", "Entrada ") + n.Index + App.L(" of a list.", " de uma lista."));
            }
            if (lines.Count == 0) lines.Add(App.L("Nobody has worked out yet what this value does.", "Ainda ninguém descobriu o que este valor faz."));

            // The value's own name, when it is a hash the editor knows.
            var vn = n.Kids == null ? SaveTree.ValueName(d, n) : null;
            if (vn != null)
            {
                var by = ByName(vn);
                lines.Add(App.L("The value is the game's code for \"", "O valor é o código do jogo para \"") + vn + "\"" + (by != null ? ": " + by + "." : "."));
            }

            // What kind of value it is.
            switch (n.Kind)
            {
                case TKind.Bool: lines.Add(App.L("Kind: yes or no (true is on, false is off).", "Tipo: sim ou não (true é ligado, false é desligado).")); break;
                case TKind.Num:
                    var raw = d.Raw(n);
                    lines.Add(raw.Contains(".") || raw.Contains("e") || raw.Contains("E")
                        ? App.L("Kind: a number with a fraction.", "Tipo: um número com casas decimais.")
                        : App.L("Kind: a whole number (no fraction).", "Tipo: um número inteiro (sem casas decimais).")); break;
                case TKind.Str: lines.Add(App.L("Kind: text.", "Tipo: texto.")); break;
                case TKind.Arr: lines.Add(App.L("Kind: a list of ", "Tipo: uma lista de ") + n.Kids.Count + App.L(" entries.", " entradas.")); break;
                case TKind.Obj: lines.Add(App.L("Kind: a group of ", "Tipo: um grupo de ") + n.Kids.Count + App.L(" values.", " valores.")); break;
                default: lines.Add(App.L("Kind: empty (null).", "Tipo: vazio (null).")); break;
            }

            // The part of the save, and the tab that changes it safely.
            if (sec != 0 && !IsSectionKey(n))
            {
                string tab; var s = Section(sec, out tab);
                if (s != null) lines.Add(App.L("Part of the save: ", "Parte do save: ") + s + (tab != null ? App.L(" Tab: ", " Separador: ") + tab + "." : ""));
            }

            if (!known)
                lines.Add(App.L("Change it only to try things out: compare two saves (before and after doing something in the game) to see what it does. A backup is made before every write.",
                                "Muda-o só para experimentar: compara dois saves (antes e depois de fazer algo no jogo) para ver o que faz. Fica uma cópia antes de cada gravação."));
            return string.Join("\r\n", lines);
        }
    }
}
