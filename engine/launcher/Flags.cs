// Julia's Launcher: the engine's switches a Custom profile may set (Advanced Tweaks). Three kinds:
//  - base switches: what every preset sets for the game to run at good FPS. On; a player may turn one off, after a red
//    warning that waits 5 seconds (Custom.cs);
//  - number switches: a slider with a number box beside it, within the range the engine takes;
//  - choice switches: a drop-down of the values the engine knows.
// Each says what it does, the value we recommend and how far it has been tried. Only these keys, and only values in
// their range, are ever set from the page or from a pasted profile code: a code still sets nothing else and runs
// nothing. The texts come from the engine's own F1 menu (crates/victory-gpu/src/host/menu.rs), its sources and the
// launcher's notes on each preset setting, and from the route test of 1 Dec 2026.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VIctoryLauncher
{
    class Flag
    {
        public string Key;
        // Choice switches: their values (the first, "": as the preset sets it; "-": not set at all) and labels.
        public string[] Values = new string[0];
        public string[] Labels = new string[0];
        // Number switches: the range and step, the decimals shown, the unit.
        public bool Numeric;
        public double Min, Max, Step;
        public int Decimals;
        public string Unit = "";
        // What the engine uses when nothing is set (shown, greyed, while the player has no value of their own).
        public string Default;
        // Base switches: on unless turned off ("-").
        public bool Base;
        // The value we recommend (null: none); 0 recommended, 1 worth trying, 2 experimental.
        public string Recommended;
        public int Level;
        public string[] Title;   // EN, PT, FR
        public string[] What;    // EN, PT, FR

        public bool Allows(string v)
        {
            if (v == Flags.AsPreset) return true;
            if (Base) return v == Flags.Unset;
            if (!Numeric) return Values.Contains(v);
            double d;
            return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d >= Min - 1e-9 && d <= Max + 1e-9;
        }

        public string Format(double d)
        {
            d = Math.Max(Min, Math.Min(Max, Math.Round(d / Step) * Step));
            return d.ToString("F" + Decimals, CultureInfo.InvariantCulture);
        }

        public string Label(string v)
        {
            if (v == Flags.AsPreset) return "preset";
            if (Base) return v == Flags.Unset ? "OFF" : "on";
            if (Numeric) return v + (Unit.Length > 0 ? " " + Unit : "");
            int i = Array.IndexOf(Values, v);
            return i >= 0 ? Labels[i] : v;
        }
    }

    static class Flags
    {
        public const string AsPreset = "";
        public const string Unset = "-";

        static Flag F(string key, string[] values, string[] labels, string recommended, int level, string[] title, string[] what)
        {
            return new Flag { Key = key, Values = values, Labels = labels, Recommended = recommended, Level = level, Title = title, What = what };
        }

        static Flag N(string key, double min, double max, double step, int decimals, string unit, string recommended, int level, string[] title, string[] what)
        {
            return new Flag { Key = key, Numeric = true, Min = min, Max = max, Step = step, Decimals = decimals, Unit = unit, Recommended = recommended, Level = level, Title = title, What = what };
        }

        static Flag B(string key, string[] title, string[] what)
        {
            return new Flag { Key = key, Base = true, Level = 0, Title = title, What = what };
        }

        static readonly string[] OnOff = { AsPreset, "1", Unset };
        static readonly string[] OnOffLabels = { "preset", "on", "off" };

        // What every preset sets for good FPS (Environment2): turning one off is allowed, after the warning.
        public static readonly Flag[] Base = {
            B("VICTORY_RELAY", new[] { "Relay (buffer copies in the background)", "Relay (copias de buffers em segundo plano)", "Relais (copies de tampons en arrière-plan)" },
                new[] { "The game's buffers reach the card while the next frame is prepared. Off: every submission waits for the card, far fewer FPS.", "Os buffers do jogo chegam a placa enquanto o proximo frame e preparado. Desligado: cada envio espera pela placa, muito menos FPS.", "Les tampons du jeu arrivent à la carte pendant que l'image suivante se prépare. Désactivé : chaque envoi attend la carte, beaucoup moins de FPS." }),
            B("VICTORY_RELAY_COPY", new[] { "Copy-back on its own queue", "Copia de volta numa fila propria", "Recopie sur sa propre file" },
                new[] { "What shaders wrote comes back on the card's copy queue, beside the drawing.", "O que os shaders escreveram volta pela fila de copias da placa, ao lado do desenho.", "Ce que les shaders ont écrit revient par la file de copie de la carte, à côté du dessin." }),
            B("VICTORY_CARD_STEPS", new[] { "Card steps", "Passos na placa", "Étapes sur la carte" },
                new[] { "Fills and small copies done by the card instead of waiting for it. Off may fix stretched bodies, much slower.", "Preenchimentos e copias pequenas feitos pela placa em vez de esperar por ela. Desligado pode corrigir corpos esticados, muito mais lento.", "Remplissages et petites copies faits par la carte au lieu de l'attendre. Désactivé peut corriger des corps étirés, beaucoup plus lent." }),
            B("VICTORY_THIN", new[] { "Thin submissions", "Envios leves", "Envois légers" },
                new[] { "Lighter preparation of each submission (the upload guard stays on).", "Preparacao mais leve de cada envio (a protecao de uploads continua ligada).", "Préparation plus légère de chaque envoi (la protection des envois reste active)." }),
            B("VICTORY_UPLOAD_AHEAD", new[] { "Uploads ahead", "Uploads adiantados", "Envois en avance" },
                new[] { "Textures and buffers are uploaded before the frame that needs them asks.", "Texturas e buffers sao enviados antes de o frame que precisa deles os pedir.", "Textures et tampons sont envoyés avant que l'image qui en a besoin les demande." }),
            B("VICTORY_JOIN_COPIES", new[] { "Join copies", "Juntar copias", "Joindre les copies" },
                new[] { "Copies one after the other become one: fewer, bigger copies.", "Copias seguidas tornam-se uma so: menos copias, maiores.", "Les copies qui se suivent n'en font qu'une : moins de copies, plus grandes." }),
            B("VICTORY_WIDE_BACK", new[] { "Copy-back on several threads", "Copia de volta em varias threads", "Recopie sur plusieurs threads" },
                new[] { "What shaders wrote is put back into the game's memory by several threads at once.", "O que os shaders escreveram volta para a memoria do jogo por varias threads ao mesmo tempo.", "Ce que les shaders ont écrit revient dans la mémoire du jeu par plusieurs threads à la fois." }),
            B("VICTORY_PIPELINE_BOOK", new[] { "Shader book", "Registo de shaders", "Registre des shaders" },
                new[] { "The shaders each game uses are written down, so they are prepared before the next game: fewer stutters the first minutes.", "Os shaders que cada jogo usa ficam registados e sao preparados antes do proximo jogo: menos engasgos nos primeiros minutos.", "Les shaders de chaque partie sont notés et préparés avant la suivante : moins de saccades les premières minutes." }),
            B("VICTORY_LEAVE_OUT", new[] { "Heat haze and decal defrag left out", "Neblina de calor e desfragmentacao de decals de fora", "Brume de chaleur et défragmentation des décalques retirées" },
                new[] { "Two slow passes left out: more FPS and no smears behind characters. Off runs them (slower, smears).", "Duas passagens lentas de fora: mais FPS e sem manchas atras das personagens. Desligado corre-as (mais lento, manchas).", "Deux passes lentes retirées : plus de FPS et pas de traînées derrière les personnages. Désactivé les exécute (plus lent, traînées)." }),
            B("VICTORY_TEXTURE_NO_WAIT", new[] { "Textures without waiting", "Texturas sem esperar", "Textures sans attendre" },
                new[] { "Textures are read without waiting for the game to finish them. Off fixes rainbow faces, costs frames.", "As texturas sao lidas sem esperar que o jogo as acabe. Desligado corrige caras arco-iris, custa frames.", "Les textures sont lues sans attendre que le jeu les finisse. Désactivé corrige les visages arc-en-ciel, coûte des images." }),
            B("VICTORY_WC_NO_BACK", new[] { "Skip big copy-backs", "Saltar grandes copias de volta", "Sauter les grosses recopies" },
                new[] { "Big buffers the card writes are not copied back. Off if something looks wrong; slower.", "Buffers grandes que a placa escreve nao voltam a ser copiados. Desliga se algo parecer errado; mais lento.", "Les gros tampons que la carte écrit ne sont pas recopiés. À désactiver si quelque chose semble faux ; plus lent." }),
            B("VICTORY_CARD_AWAKE", new[] { "Card kept awake", "Placa mantida acordada", "Carte maintenue éveillée" },
                new[] { "The card is kept at its working clocks between frames instead of resting.", "A placa fica nas frequencias de trabalho entre frames em vez de descansar.", "La carte reste à ses fréquences de travail entre les images au lieu de se reposer." }),
            B("VICTORY_MAP_THREADS", new[] { "Memory mapping on threads", "Mapeamento de memoria em threads", "Mappage mémoire sur des threads" },
                new[] { "The game's memory views are made on threads of their own, not on the game's.", "As vistas de memoria do jogo sao feitas em threads proprias, nao nas do jogo.", "Les vues mémoire du jeu sont faites sur leurs propres threads, pas sur ceux du jeu." }),
            B("VICTORY_CARD_REHASH_RUNS", new[] { "Card compares joined", "Comparacoes na placa juntas", "Comparaisons sur la carte jointes" },
                new[] { "The card's checks of what changed are made in fewer, longer passes.", "As verificacoes da placa ao que mudou sao feitas em menos passagens, mais longas.", "Les vérifications de la carte sur ce qui a changé se font en moins de passes, plus longues." }),
            B("VICTORY_VRAM_RESERVE", new[] { "Video memory reserved", "Memoria de video reservada", "Mémoire vidéo réservée" },
                new[] { "Video memory is reserved for the game at the start (75% on cards of 8 GB or less). Off: Windows may hand it to others, more stutters.", "A memoria de video e reservada para o jogo no arranque (75% em placas de 8 GB ou menos). Desligado: o Windows pode da-la a outros, mais engasgos.", "La mémoire vidéo est réservée au jeu au lancement (75 % sur les cartes de 8 Go ou moins). Désactivé : Windows peut la donner à d'autres, plus de saccades." }),
            B("VICTORY_SUBMIT_SPLIT", new[] { "Sending on its own thread", "Envio numa thread propria", "Envoi sur son propre thread" },
                new[] { "The copies into the card's memory and the sending of each submission go to a thread of their own, so the busiest thread prepares the next one sooner (-2.3 ms a frame outdoors in our test). Off if the game stops or stutters more.", "As copias para a memoria da placa e o envio de cada submissao passam para uma thread propria, e a thread mais ocupada prepara a seguinte mais cedo (-2,3 ms por frame na rua no nosso teste). Desliga se o jogo parar ou engasgar mais.", "Les copies vers la mémoire de la carte et l'envoi de chaque soumission passent sur un thread à part : le thread le plus chargé prépare la suivante plus tôt (-2,3 ms par image dehors dans notre test). Désactive si le jeu s'arrête ou saccade davantage." }),
            B("VICTORY_PORT_GUARD", new[] { "Memory watch without the shared lock", "Vigia da memoria sem o cadeado partilhado", "Surveillance mémoire sans le verrou partagé" },
                new[] { "The memory the game writes is made read-only without holding the lock every thread waits for (-2.8 ms a frame outdoors in our test). Off if textures or models look stale.", "A memoria que o jogo escreve fica so de leitura sem segurar o cadeado por que todas as threads esperam (-2,8 ms por frame na rua no nosso teste). Desliga se texturas ou modelos parecerem velhos.", "La mémoire que le jeu écrit passe en lecture seule sans tenir le verrou que tous les threads attendent (-2,8 ms par image dehors dans notre test). Désactive si des textures ou des modèles semblent figés." }),
        };

        public static readonly Flag[] All = {
            N("VICTORY_GUARD_HOT", 0, 100, 5, 0, "ms", "15", 0,
                new[] { "Smoother play (hot blocks)", "Jogo mais suave (blocos quentes)", "Jeu plus fluide (blocs chauds)" },
                new[] { "Memory the game writes over and over stays open this long instead of being closed and reopened each time: fewer stutters. 15 ms cost no FPS on our route test; 50 ms cost about 4 FPS. Version 2 of each mode uses 15.",
                        "A memoria que o jogo escreve sem parar fica aberta este tempo em vez de ser fechada e reaberta de cada vez: menos engasgos. 15 ms nao custou FPS no nosso teste; 50 ms custou cerca de 4 FPS. A Versao 2 de cada modo usa 15.",
                        "La mémoire que le jeu écrit sans arrêt reste ouverte ce temps-là au lieu d'être fermée et rouverte : moins de saccades. 15 ms n'a coûté aucun FPS dans notre test ; 50 ms environ 4 FPS. La version 2 de chaque mode utilise 15." }),
            F("VICTORY_FAULT_UNLOCKED", OnOff, OnOffLabels, null, 1,
                new[] { "Writes without the shared lock", "Escritas sem o cadeado partilhado", "Écritures sans le verrou partagé" },
                new[] { "The game's threads open protected memory without waiting for one lock all of them share. On our route: the same FPS and fewer waits. Always off on Linux (Wine).",
                        "As threads do jogo abrem memoria protegida sem esperar por um cadeado que todas partilham. No nosso percurso: os mesmos FPS e menos esperas. Sempre desligado no Linux (Wine).",
                        "Les threads du jeu ouvrent la mémoire protégée sans attendre un verrou que toutes partagent. Sur notre parcours : les mêmes FPS et moins d'attentes. Toujours désactivé sous Linux (Wine)." }),
            N("VICTORY_GUARD_REST", 0, 10000, 500, 0, "µs", null, 1,
                new[] { "Rest after a write", "Descanso depois de uma escrita", "Repos après une écriture" },
                new[] { "How long memory the game has just written stays open before it is watched again (3000 µs by default). Longer: fewer interruptions, more checking.",
                        "Quanto tempo a memoria que o jogo acabou de escrever fica aberta antes de voltar a ser vigiada (3000 µs por omissao). Mais tempo: menos interrupcoes, mais verificacoes.",
                        "Combien de temps la mémoire que le jeu vient d'écrire reste ouverte avant d'être surveillée de nouveau (3000 µs par défaut). Plus long : moins d'interruptions, plus de vérifications." }),
            N("VICTORY_AMBIENT", 0, 3, 0.1, 1, "", "1.6", 0,
                new[] { "Light indoors (light estimate)", "Luz dentro de casa (estimativa)", "Lumière à l'intérieur (estimation)" },
                new[] { "Extra light in place of the ray-traced bounce light. Higher is brighter; 0 leaves dark rooms dark. The launcher uses 1.6.",
                        "Luz extra no lugar da luz refletida por ray tracing. Mais alto e mais claro; 0 deixa as salas escuras. O launcher usa 1.6.",
                        "Lumière en plus à la place de la lumière renvoyée en ray tracing. Plus haut, plus clair ; 0 laisse les pièces sombres. Le launcher utilise 1.6." }),
            N("VICTORY_AMBIENT_AIR", 0, 3, 0.1, 1, "", "1.5", 0,
                new[] { "Fog cap", "Limite do nevoeiro", "Limite du brouillard" },
                new[] { "How thick the fog and the light in the air may get. Lower is clearer.", "Quao espesso o nevoeiro e a luz no ar podem ficar. Mais baixo e mais limpo.", "Jusqu'où le brouillard et la lumière dans l'air peuvent s'épaissir. Plus bas, plus clair." }),
            F("VICTORY_AMBIENT_SPECULAR", OnOff, OnOffLabels, null, 1,
                new[] { "Reflection estimate", "Estimativa de reflexos", "Estimation des reflets" },
                new[] { "A stand-in for ray-traced reflections on shiny surfaces.", "Um substituto dos reflexos por ray tracing nas superficies brilhantes.", "Un substitut des reflets en ray tracing sur les surfaces brillantes." }),
            F("VICTORY_WATER_LIGHT", new[] { AsPreset, "0" }, new[] { "preset (on)", "off" }, null, 1,
                new[] { "Water light", "Luz da agua", "Lumière de l'eau" },
                new[] { "The light on open water. Turn it off only if the water shows dark squares.", "A luz na agua aberta. Desliga so se a agua mostrar quadrados escuros.", "La lumière sur l'eau. À désactiver seulement si l'eau montre des carrés sombres." }),
            F("VICTORY_CARD_STEPS_LEARN", OnOff, OnOffLabels, null, 1,
                new[] { "Fix stretched faces (slower)", "Corrigir caras esticadas (mais lento)", "Corriger les visages étirés (plus lent)" },
                new[] { "No more spaghetti faces and arms in cutscenes, but a quarter to half fewer FPS on many PCs.", "Acabam as caras e bracos em esparguete nas cenas, mas um quarto a metade menos FPS em muitos PCs.", "Fini les visages et bras en spaghetti dans les cinématiques, mais un quart à la moitié de FPS en moins sur beaucoup de PC." }),
            F("VICTORY_SOFT_VIEWS", new[] { AsPreset, "copies", Unset }, new[] { "preset", "on", "off" }, null, 1,
                new[] { "Soft views (no cutscene freezes)", "Vistas suaves (sem congelar nas cenas)", "Vues douces (sans gel des cinématiques)" },
                new[] { "Memory views kept as copies, against short freezes in cutscenes.", "Vistas de memoria guardadas como copias, contra pequenos congelamentos nas cenas.", "Vues mémoire gardées en copies, contre les petits gels des cinématiques." }),
            N("VICTORY_PIPELINE_WAIT_MS", 0, 3000, 50, 0, "ms", null, 1,
                new[] { "Waiting for new shaders", "Esperar por shaders novos", "Attente des nouveaux shaders" },
                new[] { "How long a frame may wait for shaders still being made (500 ms by default). Less: fewer freezes the first time, things appear late.", "Quanto um frame pode esperar por shaders ainda a ser feitos (500 ms por omissao). Menos: menos congelamentos da primeira vez, coisas aparecem tarde.", "Combien une image peut attendre les shaders encore en préparation (500 ms par défaut). Moins : moins de gels la première fois, des choses apparaissent tard." }),
            N("VICTORY_WIDE_THREADS", 1, 32, 1, 0, "", null, 1,
                new[] { "Threads for copies", "Threads para copias", "Threads pour les copies" },
                new[] { "How many processor threads copy the game's memory for the card. More helps on big CPUs; the game wants threads too.", "Quantas threads do processador copiam a memoria do jogo para a placa. Mais ajuda em CPUs grandes; o jogo tambem precisa de threads.", "Combien de threads du processeur copient la mémoire du jeu pour la carte. Plus aide sur les gros CPU ; le jeu en veut aussi." }),
            F("VICTORY_CARD_ALL", OnOff, OnOffLabels, null, 2,
                new[] { "Every buffer on two sides", "Todos os buffers com dois lados", "Tous les tampons sur deux côtés" },
                new[] { "Every buffer copy gets a side on the card, however small (the NVIDIA build's default). Not measured here yet.", "Cada copia de buffer tem um lado na placa, por pequena que seja (o padrao da build NVIDIA). Ainda nao medido aqui.", "Chaque copie de tampon a un côté sur la carte, si petite soit-elle (le défaut de la build NVIDIA). Pas encore mesuré ici." }),
            F("VICTORY_PORT_CONSTANTS", OnOff, OnOffLabels, null, 2,
                new[] { "Constants heap in place", "Constantes no lugar", "Constantes sur place" },
                new[] { "The card reads the game's constants where the game writes them. Experimental: drew a black window on Linux.", "A placa le as constantes do jogo onde o jogo as escreve. Experimental: desenhou uma janela preta no Linux.", "La carte lit les constantes du jeu là où le jeu les écrit. Expérimental : fenêtre noire sous Linux." }),
            F("VICTORY_ASK_FIRST", OnOff, OnOffLabels, "1", 1,
                new[] { "Ask Windows about memory earlier", "Perguntar ao Windows pela memoria mais cedo", "Demander la mémoire à Windows plus tôt" },
                new[] { "Each frame's question to Windows about what the game wrote starts on a thread of its own, beside the frame's other preparation (from the NVIDIA build). With the next two: about 9% more FPS driving on our route test.",
                        "A pergunta de cada frame ao Windows sobre o que o jogo escreveu comeca numa thread propria, ao lado da outra preparacao (da build NVIDIA). Com as duas seguintes: cerca de 9% mais FPS a conduzir no nosso teste.",
                        "La question de chaque image à Windows sur ce que le jeu a écrit commence sur son propre thread, à côté du reste de la préparation (de la build NVIDIA). Avec les deux suivantes : environ 9 % de FPS en plus en conduisant dans notre test." }),
            F("VICTORY_BATCH_TRUST", OnOff, OnOffLabels, "1", 1,
                new[] { "Fewer indirect batches", "Menos lotes indiretos", "Moins de lots indirects" },
                new[] { "Passes that write nothing the card reads its draw lists from no longer cut those lists in two (from jaxe, the AMD build). Measured with the others in this group.",
                        "Passagens que nao escrevem nada de onde a placa le as listas de desenho deixam de as cortar em duas (do jaxe, a build AMD). Medido com as outras deste grupo.",
                        "Les passes qui n'écrivent rien là où la carte lit ses listes de dessin ne les coupent plus en deux (de jaxe, la build AMD). Mesuré avec les autres de ce groupe." }),
            N("VICTORY_SCRATCH_CHUNK_KB", 256, 4096, 256, 0, "KB", "1024", 1,
                new[] { "Command scratch blocks", "Blocos de rascunho dos comandos", "Blocs de brouillon des commandes" },
                new[] { "The size of the blocks the engine's command lists keep their small data in (4096 KB by default). jaxe uses 1024: less shared memory with many frames in flight.",
                        "O tamanho dos blocos onde as listas de comandos guardam os dados pequenos (4096 KB por omissao). O jaxe usa 1024: menos memoria partilhada com muitos frames em voo.",
                        "La taille des blocs où les listes de commandes gardent leurs petites données (4096 Ko par défaut). jaxe utilise 1024 : moins de mémoire partagée avec beaucoup d'images en vol." }),
        };

        public static Flag Find(string key) { return Base.Concat(All).FirstOrDefault(f => f.Key == key); }

        // The engine's own values when nothing is set (watch.rs, pipeline/make.rs, shadow.rs).
        static Flags()
        {
            var defaults = new Dictionary<string, string> { { "VICTORY_GUARD_REST", "3000" }, { "VICTORY_PIPELINE_WAIT_MS", "500" }, { "VICTORY_WIDE_THREADS", "6" }, { "VICTORY_GUARD_HOT", "0" } };
            foreach (var f in All) { string d; if (defaults.TryGetValue(f.Key, out d)) f.Default = d; }
        }

        // A profile's switches over the preset's settings: "" leaves the preset's, "-" removes it.
        public static void Apply(Dictionary<string, string> e, IDictionary<string, string> chosen)
        {
            foreach (var kv in chosen)
            {
                var f = Find(kv.Key);
                if (f == null || !f.Allows(kv.Value) || kv.Value == AsPreset || Wine.Forces(f.Key)) continue;
                if (kv.Value == Unset) e.Remove(kv.Key); else e[kv.Key] = kv.Value;
            }
        }
    }
}
