namespace GrappleStrike
{
    public static class MapInfo
    {
        public const string MenuScene = "Menu";

        public struct Map
        {
            public string scene, name, desc;
            /// <summary>Has conquest zones: the Conquest mode can be played here.</summary>
            public bool conquest;
        }

        public static readonly Map[] Maps =
        {
            new Map { scene = "Map_Porto", name = "Porto Ferrugem", desc = "Docas ao pôr do sol, 230 m de ponta a ponta: o cais com o cargueiro e dois guindastes, o pátio de contêineres e a fileira de galpões. Cada time começa num galpão fechado." },
            new Map { scene = "Map_Neon", name = "Distrito Neon", desc = "Telhados de arranha-céus à noite: três rotas de prédios, ponte de vidro, ponte de vigas e a praça da torre central. Os vãos têm 70 m: dá para se balançar no arpão antes de cair." },
            new Map { scene = "Map_Canion", name = "Cânion Sagrado", desc = "Ruínas num cânion de 260 m: pirâmide com túnel e santuário no topo, plataforma de colunas ao norte, desfiladeiro de rochas ao sul e um arco de pedra a 27 m. Cada time começa num santuário na rocha." },
            new Map { scene = "Map_Lapso", name = "Lapso Temporal", desc = "Ilhas flutuantes em três níveis diante de um buraco negro, com gravidade própria em cada ilha. Sorteadas a cada partida e na troca de lados.", conquest = true },
            new Map { scene = "Map_Posto", name = "Posto Miragem", desc = "Mapa competitivo: posto de estrada no alto de uma mesa no deserto, em três rotas. No meio, a cobertura das bombas com o caixa no centro; ao norte, uma carreta aberta como túnel entre as oficinas; ao sul, um leito seco com bueiro (só agachado). Lojas de dois andares frente a frente." },
            new Map { scene = "Map_Vilarejo", name = "Vilarejo Muralha", desc = "Mapa grande: vilarejo cercado por uma muralha imensa, com vielas entre casas de 2 a 4 andares e uma torre do relógio no centro que dá para explorar.", conquest = true },
            new Map { scene = "Map_Observatorio", name = "Observatório Boreal", desc = "Platô nevado no topo da montanha, cercado de penhascos. Observatório com cúpula no centro, antena parabólica e um lago congelado que escorrega." },
            new Map { scene = "Map_Fundicao", name = "Fundição Rubra", desc = "Fundição dividida por um canal de metal derretido. Cada time sai da sua doca fechada para três alas: fornalhas, área de fundição com passarelas e depósito de sucata. Pontes rolantes a 18 m para o arpão." },
            new Map { scene = "Map_Mesa", name = "Mesa do Gigante", desc = "Vocês têm o tamanho de um polegar na escrivaninha de um gigante, 280 m de tampo. Torre de livros no centro com lápis como rampas, notebook com tela de 23 m, luminária cujo braço passa a 33 m, caneca de café com régua. Cair da mesa é morte.", conquest = true },
        };

        /// <summary>Maps still being built: only open in spectator mode, never in matches.</summary>
        public static readonly Map[] Prototypes =
        {
        };

        /// <summary>Everything the spectator mode can open: the match maps, then the prototypes.</summary>
        public static Map[] Explorable
        {
            get
            {
                var all = new Map[Maps.Length + Prototypes.Length];
                Maps.CopyTo(all, 0);
                Prototypes.CopyTo(all, Maps.Length);
                return all;
            }
        }

        public static bool IsMap(string scene)
        {
            foreach (var m in Maps) if (m.scene == scene) return true;
            return false;
        }
    }
}
