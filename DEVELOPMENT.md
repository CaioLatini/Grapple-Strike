# Grapple Strike

Micro-FPS multiplayer P2P em Unity 6 (6000.5.6f1) + C#, com física de movimento estilo CS:GO, bunny hop automático, arpão com cargas que te puxa e preserva o momentum, inclinação (lean) e modo contra bots.

## Rodar agora

- **Build pronto:** `Builds/GrappleStrike/GrappleStrike.exe`. Abre em janela cheia sem moldura, na resolução do monitor (sem opção para mudar; `NetBootstrap.cs`). Para testes, `-screen-fullscreen 0 -screen-width 1600 -screen-height 900` abre em janela.
- **No editor:** Unity Hub → *Add project from disk* → esta pasta → abra `Assets/Scenes/Menu.unity` → Play.

## Novidades desta versão

- **Times:** **Corvos** (laranja) x **Gatos** (vermelho). Cada time joga com **uniforme de vôlei**, inspirado no estilo dos uniformes de anime de vôlei, sem escudos nem nomes de times reais. Camisa com número nas costas e no peito, shorts, joelheira e meião; Corvos de preto com laranja, Gatos de vermelho com branco. O número sai do nome do jogador (1 a 24). Código em `Player/Uniforms.cs` e nos padrões 20–24 de `Shaders/Toon.shader`.
- **Jogada da partida:** a kill feita com a **maior velocidade de movimento** é reprisada para todos, com o painel dourado (quem matou, velocidade em u/s e arma). Isso acontece **só na troca de lados** (com a melhor kill daquele lado) e **no fim da partida** (com a melhor de todas); nunca no fim de um round comum. O host escolhe a kill, e cada máquina reprisa a gravação que ela mesma fez (`GameState.ServerHighlight`, `KillReplay.PlayHighlight`).
- **Bots:** **Pacífico**, **Comum** (novo, mais fácil) e **Difícil** (o antigo Comum). O Super Hard saiu.
- **Multiplayer:** o host define quantos bots cada time terá, como no modo contra máquina.
- **Armas:**
  - **M60:** silenciada, com **mira aberta** (perdeu o red dot); a rajada tem **recoil zero** (os 3 tiros saem exatamente onde você mirou); cadência no automático +75%; pente trocado por um tambor redondo logo abaixo do corpo, com as faces redondas viradas para a frente e para trás (de lado aparece só a espessura).
  - **P9 Vespa:** silenciada, com silenciador fino e longo no cano e **red dot** (no lugar da mira aberta). No arsenal: dano 20% (28), cadência 65% (585 rpm), precisão 85%.
  - **Escopeta:** cadência +15%.
  - **Katana:** um golpe a cada **1,25 s**; ponta refeita, curva e fluida.
- **Log de abates:** ícones no lugar do texto: **tiro na cabeça** (cabeça na mira), **varado** (bala atravessando a parede, quando o tiro que matou passou antes por uma parede ou por outro jogador; no espeto, o primeiro sai sem o ícone e quem estava atrás sai com ele) e **queda** (seta para o chão, no lugar do nome da arma, também para quem cai do mapa). Os ícones são desenhados no código (`UI/FeedIcons.cs`); o varado vem marcado em cada acerto (`HitInfo.wall`). Teste: `-gs-bots 0 -gs-enemies 6 -gs-skill 0 -gs-feed` mata com a Lança um bot de cabeça pela parede e dois enfileirados com uma bala só (espeto), e fotografa o log.
- **Arsenal:** subtítulo mostra só o tipo; detalhes em linhas (Dano por tiro, Cadência em tiros por segundo, Pente, Mira); fileira de skins rolável.
- **Skins:** as **artísticas** agora são desenhos de verdade, aplicados como figura na lateral da arma (ou ao longo da lâmina, na katana). Saíram as linhas Moderno, Tigre, Caleidoscópio, Vitral e Urbano; a Hipnose ficou em preto, branco e cinza. Linhas novas: **Fogarel** (cano em chamas, resto escuro), **Arbóreo** (floresta espiritual com flores e vinhas luminosas), **Glitec** (pop cibernético com neon) e **Degradê** (vermelho, verde e azul). Artísticas novas: katana **Víbora Neon** e **Chama Dourada**, **Explosão Mental** e **Carmesim** (P9), **Medusa** e **Caveiras e Rosas** (P67), **Crocodilo** (Escopeta), **Grafite**, **Luau** e **Colmeia** (AR-7), **Dragão de Fogo** (M60 e Lança), **Chiclete** (Lança). Cada arma tem de 5 a 9 skins além da Padrão; veja a lista em "Identidade visual, skins e inspecionar". Todas são desenhos originais.
- **Modos:** a **Conquista** tem um ponto só, o do meio do mapa (limite padrão 150). No **Mata-mata em equipe** cada time renasce sempre na sua base, com **10 s de proteção**: andar ou causar dano encerra a proteção antes.
- **Contorno dos times:** todo jogador tem um contorno fino e bem fraco, **vermelho** nos inimigos e **verde** nos aliados (no Mata-mata, todos vermelhos). Some atrás das paredes junto com o corpo.
- **Red dot:** ao mirar, o inimigo à vista fica **inteiro pintado** na cor escolhida na página RED DOT. Se ele se esconder atrás de uma parede ou caixa, a pintura continua por **1 s** (aparecendo através da cobertura) e some. Só vale para um inimigo que você estava vendo enquanto mirava.
- **Som:** **música clássica no menu e no lobby**, com volume próprio (**Música**, nas configurações) (um minueto original em ré menor, cravo, cordas e violoncelo, gerado pelo próprio jogo em `Audio/LobbyMusic.cs`). O tiro silenciado ficou mais alto e se ouve mais longe.
- **JOGAR:** quatro botões, HOSPEDAR, ENTRAR, CONTRA MÁQUINA e ARSENAL. No .exe, HOSPEDAR e ENTRAR perguntam se a sala é **online (navegador)** ou **Steam (somente PC)**; no navegador vão direto para a sala online.
- **Mapas:** o Posto Miragem foi refeito para o competitivo e a **Mesa do Gigante** é o mapa novo. O sobrevoo do lobby foi refeito no Vilarejo, na Fundição e no Cânion, voando por dentro dos muros. As capas do Cânion e do Vilarejo agora mostram a pirâmide e a torre do relógio. A escada dentro da torre do relógio não fica mais fechada visualmente.
- **Interface:** cortes de layout corrigidos; menu, pausa e lobby rolam quando a tela é pequena.

### Versão de navegador (página pública, ex.: GitHub Pages)
- **Gerar:** menu **GrappleStrike → Build Web Player (navegador)**, ou em linha de comando: Unity com `-buildTarget WebGL -executeMethod GrappleStrike.EditorTools.ProjectBootstrap.BatchWebPlayer`. Sai em `Builds/WebGL` (cerca de 16 MB). Precisa do módulo **Web Build Support** do Unity 6000.5.6f1 (Unity Hub → Installs → Add modules).
- **Salas online (navegador e PC juntos):** no navegador, **HOSPEDAR** cria uma sala no **Unity Relay** e o código aparece no lobby. Os amigos abrem a mesma página e digitam o código em **ENTRAR**. No .exe, HOSPEDAR e ENTRAR perguntam **SALA ONLINE (navegador)** ou **SALA STEAM (somente PC)**; com a sala online, PC e navegador jogam juntos. Quem hospeda cria a sala por WebSocket seguro (WSS), o único protocolo que o navegador aceita (`NetBootstrap.HostRelay`). Quem entra usa o protocolo da própria plataforma (WSS no navegador, UDP no .exe), e o Relay faz a ponte. Testado nos dois sentidos: navegador hospeda e .exe entra; .exe hospeda e navegador entra. A Steam continua só no .exe.
  - **Requisito, uma vez:** vincular o projeto ao Unity Cloud e ligar o Relay. No editor: **Edit → Project Settings → Services**, entrar com a conta Unity e vincular a um projeto. No painel [cloud.unity.com](https://cloud.unity.com) não há botão de ativar: Relay e Lobby ficam disponíveis assim que o projeto está vinculado, e as telas de "Setup guide" do painel só repetem o passo a passo. Depois de vincular, gere os builds de novo (o ID do projeto entra no build). Sem isso, HOSPEDAR mostra "Falha ao criar a sala online". **Já está feito neste projeto** (projeto "Grapple Strike" no Unity Cloud).
  - **Quem hospeda pelo navegador** precisa manter a aba **aberta e visível**: em segundo plano o navegador congela a página e a partida trava para todos (o lobby avisa). O host também roda os bots; com muitos bots, prefira hospedar pelo .exe.
- **Publicar no GitHub Pages:** suba o conteúdo de `Builds/WebPublish` (o build sem a pasta de debug) para um repositório público e ative **Settings → Pages** (branch `main`, pasta raiz). O endereço fica `https://<usuário>.github.io/<repositório>/`. Os arquivos `.unityweb` são descompactados pelo próprio jogo, então o GitHub Pages serve como está.
  - **Publicado em:** <https://caiolatini.github.io/Grapple-Strike/>. O repositório `CaioLatini/Grapple-Strike` é o **portfólio**: código-fonte (`Assets`, `Packages`, `ProjectSettings`, `ArtSource`, `Tools`), um README em inglês para quem programa e este arquivo como `DEVELOPMENT.md`. O site fica em **`docs/`** (GitHub Pages servindo `main` + `/docs`): a página de apresentação em `docs/index.html` e `docs/site/` (com carrossel de fotos de cada mapa em `docs/site/img/maps/<mapa>/0-4.jpg`), e o jogo em **`/jogar/`** (`docs/jogar/index.html`, página própria em tela inteira). A versão para Windows é baixada do **Release** mais recente do repositório (arquivo `GrappleStrike-Win64.zip`).
  - **Atualizar:** gere o build de navegador e rode `Tools\publish-repo.ps1` (opcional `-Message "texto"`; `-NoBuild` sobe só o código). Ele copia o código e o build para o clone local (`%USERPROFILE%\GitHub\grapple-strike`) e faz o commit; depois é clicar em **Push origin** no GitHub Desktop. O site e o README do repositório não são tocados. Para a versão de Windows, edite o Release no GitHub e troque o zip (mesmo nome). O Pages republica em 1–2 minutos; quem já abriu o jogo pode precisar de Ctrl+F5.
- **Testar no seu PC antes de publicar:** `Tools/Jogar-no-navegador.cmd` sobe um servidor local na porta **8080** (`Tools/serve-web.ps1`, `-LocalOnly` para só este PC) e abre `http://localhost:8080`.
- **O que funciona no navegador:** salas online, contra máquina, treino, explorar (espectador), arsenal, skins e configurações (salvas no navegador).
- **Diferenças no navegador:** agachar é só **C**, porque Ctrl+W fecha a aba. **Esc** solta o mouse (regra do navegador); clique na tela para voltar a mirar. Não há botão SAIR DO JOGO. O desempenho é menor que o do .exe.
- **Contra máquina sem rede:** em todas as versões, o modo contra máquina usa um transporte local (`Net/LocalTransport.cs`) e não abre nenhuma porta.
- **Rede local por WebSocket (opcional, linha de comando):** `-gs-host <mapa> -gs-web` / `-gs-join <ip> -gs-web` usam `HostWeb`/`JoinWeb` (porta 7777) sem Relay. Fora do menu.

### Menu
- **ARSENAL:** botão no Início. Abre o inventário de armas: lista à esquerda (corpo a corpo, secundárias, primárias), a arma em 3D no meio (arraste para girar, roda para aproximar) e, embaixo, as skins da arma (Padrão + 5 a 9) numa fileira rolável. À direita, o tipo da arma e os detalhes. Veja "Identidade visual, skins e inspecionar".
- **Início:** seu nome e **JOGAR** com quatro botões (HOSPEDAR, ENTRAR, CONTRA MÁQUINA e ARSENAL). Ao lado, os controles e as configurações: sensibilidade, FOV, volume, **Música** (volume da música do menu e do lobby), **Mira** (botões **Alternar** / **Segurar**), **Exibir FPS** (**Ligado** / **Desligado**, mostra o contador no canto superior esquerdo), **Gráficos** e o botão **RETÍCULA**.
  - **HOSPEDAR:** no .exe, pergunta **SALA ONLINE (navegador)** (Unity Relay, código de 6 letras e números) ou **SALA STEAM (somente PC)**; no navegador, cria a sala online direto. A sala Steam cria um lobby Steam e vai direto para o lobby, onde o host escolhe modo, mapa e times e convida os amigos. A sala ganha um **código de 6 números**, mostrado no topo do lobby (com **COPIAR**).
  - **ENTRAR:** no .exe, pergunta primeiro se a sala é online ou Steam e então vira o campo do código; no navegador já é o campo da sala online. Na sala Steam, é um campo de texto com cara de botão. Clique, digite o código da sala (só números) e, ao completar os **6 dígitos**, ele entra sozinho (o canto mostra `n/6`). O código é procurado na lista de lobbies públicos da Steam. Aceitar o convite de um amigo pela Steam também entra.
  - **CONTRA MÁQUINA:** abre um lobby igual ao do HOSPEDAR, só com você e os bots, sem rede (o host roda em loopback e recusa conexões). Cada time tem um contador **− N +** de bots; com zero bots o botão vira **INICIAR TREINO** (mapa livre). **EXPLORAR**, ao lado do botão de iniciar, abre o modo espectador no mapa marcado; ao sair, você volta para o lobby offline com os mesmos ajustes.
  - **IDIOMA:** **PORTUGUÊS** ou **ENGLISH**, embaixo à esquerda. Muda na hora e fica salvo. Os textos ficam em português no código (`Loc.T("...")`) e a tradução em `Assets/Scripts/Core/Loc.En.cs`; texto sem tradução aparece em português.
  - Código em `Assets/Scripts/UI/GameUI.Menu.cs`.
- O **bunny hop é sempre automático** (segurar espaço); não há mais opção para desligar.

### Lobby
- **Times sempre 10x10**, em todos os modos. Cada time mostra **x/10** e a lista rola quando enche. Sempre dá para iniciar com os times incompletos: as vagas vazias ficam vazias.
- **BOTS:** cada time tem um contador **− N +** de bots, online e contra máquina (só o host mexe; os outros veem o número). Com algum bot, aparece a dificuldade (Pacífico, Comum, Difícil) acima de INICIAR PARTIDA. No Mata-mata os times do lobby são só vagas: até 20 jogadores, todos contra todos.
- **Esquerda:** os dois times e, embaixo, o modo de jogo com os ajustes dele. **Direita:** a grade de mapas (miniatura e nome) e **INICIAR PARTIDA**. Os mapas aparecem conforme o modo: na Conquista, só Vilarejo Muralha, Lapso Temporal e Mesa do Gigante. Se o host troca para a Conquista com outro mapa marcado, o mapa muda sozinho.
- **Fundo:** o mapa marcado aparece atrás do lobby, com a câmera sobrevoando como um drone. Cada máquina carrega o mapa sozinha, fora da rede (`Assets/Scripts/Game/LobbyPreview.cs`), e ele some quando a partida começa.
- **Miniaturas dos mapas:** são geradas no editor junto com as cenas (`Assets/Editor/MapThumbs.cs` → `Assets/Resources/MapThumbs`). Depois de mudar um mapa, rode o build com as cenas (**Rebuild Everything** ou `BatchMapsAndPlayer`) para a foto acompanhar.

### Assumir um bot (E)
- Morto, aperte **E** para assumir um bot vivo do seu time, como no CS: o que você está assistindo, se for um bot aliado, senão o mais perto. A tela de morte mostra **[E] ASSUMIR** com o nome, a vida e a arma dele.
- Você volta no lugar do bot, com a mira, a velocidade, a vida, as armas e a munição dele. Vale em todos os modos com times; nos modos com renascimento, substitui a espera.
- O bot sai sem morrer (não conta morte nem aparece no feed) e fica fora até você morrer. No placar ele aparece como "(com Fulano)". Quando você morre no corpo dele, ele volta sozinho: nos modos com renascimento, depois dos mesmos 4 s; na Eliminação, no próximo round.
- Código: `GameState.ServerTakeOver` e `PlayerAvatar.ServerTakeOverBody`.

### Testar multiplayer na mesma máquina
O menu só usa a Steam, que exige duas contas em dois PCs. Na mesma máquina, use a linha de comando (IP direto):
```
GrappleStrike.exe -gs-host 0          # janela 1: hospeda e inicia no mapa 0 quando o outro entrar
GrappleStrike.exe -gs-join 127.0.0.1  # janela 2: entra no host
```

## Logo e abertura

- **Abertura:** depois do logo da Unity, toca a animação do logo (~4 s), uma vez a cada vez que o jogo abre: a mira gira e trava, o gancho crava nela, o nome aparece e o logo desliza até o lugar dele no menu. Qualquer tecla ou clique pula. Ela não toca quando o jogo é aberto por um convite da Steam.
  - Os tempos e a animação ficam em `Assets/Scripts/Intro/IntroSequence.cs`.
  - O som é original e gerado em código (`Assets/Scripts/Audio/IntroMusic.cs`), no tempo da animação.
- **Logo:** é original, com letras desenhadas para o jogo, sem fonte de terceiros. Para mudar cores ou desenho, edite `Tools/make-logo.ps1` e rode `powershell -ExecutionPolicy Bypass -File Tools\make-logo.ps1`.
- **Para usar outro logo:** troque os PNGs, mantendo os nomes, em `Assets/Resources/Branding` (anel, gancho e nome) e `Assets/Branding/icon.png` (ícone do `.exe`, quadrado de 1024 px). O anel e o gancho são quadrados do mesmo tamanho, um desenhado sobre o outro. A importação é ajustada sozinha; depois, gere o build de novo.
- **Logo da Unity e ícone:** `Assets/Editor/Branding.cs` aplica o ícone, o logo da Unity e a cor de fundo a cada build feito pelo menu **GrappleStrike**.

## Bots

| Nível | Comportamento |
|---|---|
| **Pacífico** | Nunca atiram. Correm pelo mapa, fazem bhop com air strafe e usam o arpão: alvo móvel para treinar mira. |
| **Comum** | Para quem está começando: reação de ~0,75–1,15 s, giram devagar, erram bastante, quase não controlam o recoil, enxergam menos (70 m, campo de visão menor) e usam pouco o arpão. |
| **Difícil** | O antigo Comum: reação de ~0,6 s, erram andando, controlam pouco o recoil e atiram em rajadas. |

- Os bots usam exatamente o mesmo código de movimento, arpão e armas dos jogadores. Recebem um `InputFrame` do `BotBrain`, e o host é quem roda os bots.
- A navegação usa uma NavMesh gerada em runtime a partir dos colliders do mapa (`BotNav.cs`, ~30 ms ao carregar).
- Em mapas com queda mortal (Distrito Neon), eles só fazem bhop com chão à frente e só soltam o arpão sobre chão firme.
- **No Lapso Temporal**, cada bot fica no nível onde nasceu até o fim da partida: quem nasce no n1 anda de cabeça para baixo na ilha G do n1, quem nasce no n-1 fica no n-1. Lá eles andam e atiram, mas não usam arpão nem bhop (para não saírem flutuando). Na troca de lados, trocam de nível junto com o time. Por isso, na **Conquista do Lapso** os bots não chegam ao ponto do n0: lá a Conquista é para jogar entre pessoas.
- Nos modos contínuos, na Conquista, os bots vão para o ponto quando o time não o tem (ou o defendem) quando não estão vendo inimigos; no Mata-mata, cada bot ataca todo mundo.
- Num lobby online, o host marca **BOTS** ao lado do x/10 de cada time para completar aquele time até 10 com bots. Um jogador morto pode assumir um bot aliado com **E** (veja "Assumir um bot").
- O balanceamento fica em `Assets/Scripts/Bots/BotProfile.cs`, com a explicação de cada parâmetro no próprio arquivo: reação, velocidade de giro, erro de mira, compensação de recoil, chance de headshot, rajadas, counter-strafe, campo de visão e frequência do arpão.

## Conexão P2P

O host é um dos jogadores (sem servidor dedicado). No .exe, o menu oferece **Steam** e **Sala online** (Relay); no navegador, só a Sala online. IP direto continua no código (`NetBootstrap.cs`) e é usado pelos autotestes na linha de comando.

| Modo | Como funciona | Precisa de |
|---|---|---|
| **Steam** | Lobby só para amigos: **CONVIDAR AMIGOS** abre o overlay, ou o amigo clica em "Entrar no jogo" na lista de amigos, ou digita o ID do lobby. O tráfego vai por SteamNetworkingSockets (NAT traversal e relays da Valve). | Steam aberta nos dois PCs |
| **Online (código)** | Unity Relay via Multiplayer Services: o host recebe um código de sala, os outros digitam o código. Atravessa NAT, sem abrir portas. | Projeto vinculado ao Unity Cloud (abaixo) |
| **IP direto / LAN** | O host escuta na porta UDP 7777 e os outros entram pelo IP. | Mesma rede, port forwarding UDP, ou VPN tipo Radmin VPN / ZeroTier |

### Steam
- Em desenvolvimento o jogo usa o **AppID 480 (Spacewar)**, o app de testes da Valve: enquanto joga, seu perfil aparece "jogando Spacewar". O `steam_appid.txt` é criado na raiz do projeto (editor) e ao lado do `.exe` (build).
- Testar exige **duas contas Steam em dois PCs** (a Steam não abre duas instâncias na mesma máquina).
- Com AppID próprio (Steamworks, US$100): troque `SteamLobby.DevAppId` e apague o `steam_appid.txt` do build final.
- Código: `Assets/Scripts/Net/SteamLobby.cs` (lobby, convites) e `SteamTransport.cs` (transporte do Netcode). Biblioteca: [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET) (MIT) em `Assets/com.rlabrecque.steamworks.net`.

### Ativar o Relay (uma vez, gratuito)
1. No editor: **Edit → Project Settings → Services** → faça login e **vincule a um projeto do Unity Cloud** (crie um em <https://cloud.unity.com>).
2. Não precisa ativar nada no dashboard: o Relay e o Lobby funcionam assim que o projeto está vinculado (o plano gratuito cobre testes com folga).
3. Gere os builds de novo (**GrappleStrike → Build Windows Player** e **Build Web Player (navegador)**).

Teste automático: `-gs-host <mapa> -gs-relay` cria a sala e escreve o código no log; `-gs-join <código> -gs-relay` entra nela.

## Controles

| Tecla | Ação |
|---|---|
| WASD | mover |
| Espaço (segurar) | pular / bunny hop automático |
| Ctrl ou C | agachar (no ar: duck-jump) |
| Shift | andar em silêncio |
| Q / E (segurar) | no chão: inclinar para a esquerda / direita (lean) · no ar: girar o corpo de lado (velocidade constante, para ao soltar) |
| Mouse para cima / baixo | mexe só a cabeça (no chão e no ar) |
| F (vivo) | inspecionar a arma: a mão vira a arma para mostrar os dois lados e o detalhe da skin (~3,4 s). Atirar, mirar, recarregar ou trocar de arma cancela na hora |
| F (depois de morrer) | ver como morreu: replay dos últimos segundos na visão de quem te matou |
| G (vivo, no fim do round / tempo de preparação) | o mesmo replay "ver como morreu", quando você já renasceu ou o round acabou (o F agora é do inspecionar) |
| E (depois de morrer) | assumir um bot vivo do seu time |
| V | modo de tiro: M60 automática / rajada de 3, P9 semi / automática |
| X (segurar) | arpão: prende no centro da mira e puxa (3 cargas, 6 s de recarga cada); acertar um inimigo tira 20 e o deixa 20% mais lento enquanto estiver preso |
| Mouse 1 / Mouse 2 | atirar / mirar (red dot ou mira aberta) ou luneta; com a Katana, corte horizontal / vertical |
| R | recarregar |
| 1 / 2 / 3, roda | trocar arma |
| B | arsenal: cartões com a foto e o nome de cada arma, primárias na ordem P67, Escopeta, AR-7, M60 e Lança, e as pistolas (P9 e Magnum) numa linha embaixo |
| Tab | placar |
| Esc | pausa (sensibilidade, FOV, volume, mira, gráficos, retícula) |

## Gameplay

- **Modos de jogo** (o host escolhe no lobby; o treino contra bots tem os mesmos modos):

  | Modo | Como funciona | Vence | Ajustes |
  |---|---|---|---|
  | **Eliminação** | rounds sem renascer (o modo clássico, abaixo) | quem ganhar mais rounds | rounds e tempo de round |
  | **Mata-mata** | cada um por si, todos contra todos (até 20 na sala) | primeiro a chegar ao limite de abates | 5 a 100 abates (padrão 25) e 3 a 30 min |
  | **Mata-mata em equipe** | dois times, cada abate vale 1 ponto para o time | primeiro time a chegar ao limite | 10 a 250 pontos (padrão 50) e 3 a 30 min |
  | **Conquista** | um ponto só, no meio do mapa; enquanto for do time, rende 1 ponto por segundo | primeiro time a chegar ao limite | 50 a 1000 pontos (padrão 150) e 3 a 30 min |

  - **Renascer:** nos três modos contínuos você renasce **4 s** depois de morrer (se estiver vendo o replay da morte com **F**, espera o replay até 13 s). O ponto é escolhido longe dos inimigos vivos (32 m ou mais quando possível); em times, entre os pontos seguros, o mais perto de um colega, para voltar logo à luta nos mapas grandes. A partida começa com cada time na sua base. No **Mata-mata em equipe** o renascer é sempre na base do próprio time, com **10 s de proteção** (uma bolha em volta do jogador e o aviso PROTEGIDO): ele não leva dano de inimigos, e a proteção acaba antes se ele andar ou causar dano. Quedas ainda matam.
  - **Conquista:** só no **Vilarejo Muralha** (o ponto fica na torre do relógio) e no **Lapso Temporal** (na ilha grande do n0). Vale só a zona mais perto do centro das zonas do mapa (`ConquestZone.MainIndex`); as outras ficam escondidas. Capturar uma zona leva 7 s com uma pessoa (mais rápido com mais gente, até 2x); com inimigos dentro ela fica disputada. Uma zona do outro time primeiro é neutralizada, depois capturada. O placar mostra as zonas com a barra de captura, e as letras aparecem no mundo com a distância.
  - **Fim:** ao bater o limite, ou quando o tempo acaba (vence quem estiver na frente; empate se igual), o placar mostra o vencedor e a sala volta ao lobby. Código em `Assets/Scripts/Game/GameState.cs` e `ConquestZone.cs`.
- **Partida (Eliminação):** rounds de eliminação sem economia, com loadout livre no freeze time e sem fogo amigo. O host define:

  | Ajuste | Faixa | Padrão |
  |---|---|---|
  | Rounds para vencer | 1 a 16 | 5 |
  | Tempo de round | 0:30 a 5:00 | 1:45 |

  O máximo de rounds é `2 × rounds para vencer − 1`, e os lados trocam na metade. O treino offline tem os mesmos ajustes de rounds e tempo.
- **Câmera de morte:** ao morrer, a câmera sobe do ponto onde você caiu, vira para o assassino, acompanha seus movimentos e dá zoom. O painel mostra nome, arma, headshot, distância e a vida que ele ainda tem; depois de 4 s vira modo espectador (`CameraRig.KillCamTime`).
- **Ver como morreu (F):** depois de morrer aparece o botão **[F] VER COMO MORREU**. Ele repete os 10 s antes da morte (e 1 s depois) pelos olhos de quem te matou, com os tiros, os traçantes e os ganchos; se ninguém te matou (queda, batida, deriva), o replay é na sua visão. Dá para assistir enquanto estiver morto e também no fim do round e no tempo de preparação; quando sobra menos tempo até o próximo round, o replay começa mais tarde para sempre mostrar a morte. **F** de novo sai. Cada máquina grava o que viu (~30 vezes por segundo) e o replay usa cópias fantasmas dos jogadores, então a partida e as hitboxes não são afetadas (`Assets/Scripts/Player/KillReplay.cs`).
- **Corpos:** o corpo vira um objeto físico que herda a velocidade de quem morreu, cai, tomba e fica deitado no chão (inclusive quem morre no ar ou no arpão).
- **Movimento (`SourceMovement.cs`):** valores dos cvars do CS:GO convertidos de unidades Hammer (1u = 2,54 cm): `accelerate 5.5`, `airaccelerate 12`, `friction 5.2`, `stopspeed 80`, `gravity 800`, pulo `301.993`, limite de 30u no ar. Simula a 128 tick, com air strafe, surf em rampas íngremes e velocidade limitada pela arma (katana 250, AR-7 215, Lança-500 150 e 100 com zoom). Levar tiro reduz a velocidade (tagging).
- **Arpão (`GrappleHooks.cs`):** um gancho na tecla **X**, disparado no centro da mira. O personagem tem um lançador em cada quadril, então saem **dois cabos** juntos que cravam lado a lado; na jogabilidade continua sendo um gancho só. Na sua tela os cabos saem logo abaixo da câmera; os outros jogadores veem saindo dos quadris.
  - **Cargas:** 3 cargas; cada carga gasta recarrega em 6 s, em paralelo. Se o gancho não acertar nada, a carga volta.
  - **Puxão:** ao prender, ele te puxa para o ponto. A velocidade-alvo é a que você tinha ao prender **+250 u/s** (mínimo 450, teto 1800), e o puxão só soma velocidade, nunca freia.
  - **Corda:** redireciona a velocidade para a tangente em vez de absorvê-la, então o momentum é preservado ao soltar.
  - **Arpoar jogadores:** o gancho pode cravar num inimigo. Tira **20** de dano (aparece no feed como "arpão") e, enquanto o gancho estiver preso nele, ele fica **20% mais lento** e vê o aviso **ARPOADO** na tela. O gancho acompanha o alvo e solta se ele morrer. Não pega em aliados.
- **Inclinar (Q/E):** no chão, o olho desloca até 42 cm para o lado, limitado por paredes, e a câmera inclina 14°. Tiros saem da posição inclinada. O corpo e a cabeça (hitbox) inclinam junto para os outros jogadores.
- **Dano de queda (todos os mapas, menos o Lapso Temporal):** medido pela **velocidade com que você bate no chão** (só a parte da velocidade contra o chão), não pela altura. Em queda livre isso dá: até **10 m** não machuca; acima disso tira 5 e cresce até **100 numa queda de 35 m** (15 m tira ~30, 25 m tira ~68). Por isso descer balançando na corda do arpão (o balanço troca velocidade vertical por horizontal) e pousar numa rampa amortecem a queda, e correr rente ao chão em alta velocidade não machuca. Cair de cabeça não dobra mais o dano. Se o arpão estiver te puxando em direção ao chão quando você pousa, conta como **batida**. Ajuste em `PhysicsRules.cs` (`FallSafeHeight`, `FallLethalHeight`).
- **Dano de batida (todos os mapas, menos o Lapso Temporal):** só batidas brutas, que zeram ou cortam pelo menos metade da velocidade. Tira 10 a 900 u/s contra a parede e 100 a 3200 u/s. Raspar a parede de lado não machuca.
- **Rampas:** o corpo fica sempre em pé contra a gravidade, nunca inclinado pela rampa, então a câmera não inclina ao subir ou descer rampas.
- **Agachar:** o boneco dobra os joelhos (os quadris descem, os pés ficam no chão e o tronco inclina um pouco). Ele não é mais achatado.
- **Corpo no ar (todos os mapas):** no ar, Q/E giram o corpo de lado a 180°/s enquanto estiverem apertados e param ao soltar (sem aceleração nem inércia). Não existe giro para frente ou para trás: o mouse para cima e para baixo mexe só a cabeça, no chão e no ar. O corpo não se endireita sozinho no ar.
- **Pouso:**
  - **Até 60° de inclinação:** o corpo volta a ficar reto aos poucos no chão (cerca de 0,5 s), sem a câmera pular.
  - **Mais de 60°** (muito de lado ou de cabeça): o boneco cai e rola com física solta, levando a velocidade que tinha, até parar. Depois levanta: caído de costas, ele senta, ajoelha e fica de pé (~2 s); de frente ou de lado, ajoelha e fica de pé (~1,2 s). A arma sai da mão durante a queda e volta quando ele fica de pé. A câmera continua na cabeça do boneco o tempo todo. Bots não caem assim.
- **Alcance do som:** os sons que vêm do mundo (tiros, passos, arpão, recargas, impactos, cápsulas e morte dos outros jogadores e bots) só são ouvidos de perto. Cada som toca no volume normal até uma distância curta e vai sumindo até o silêncio total; os seus próprios sons e os da interface não mudam. Os passos dos bots também têm alcance (antes eram ouvidos no mapa inteiro), e o pulo e o pouso dos outros jogadores e bots agora fazem som.

  | Som | Volume normal até | Some em |
  |---|---|---|
  | Tiros | 4 m | 45 m |
  | Arpão (disparo e cravada) / morte | 2 m | 25 m |
  | Impacto de bala | 1,5 m | 20 m |
  | Corda do arpão puxando | 2 m | 18 m |
  | Passos e pulo | 1,5 m | 15 m |
  | Pouso forte | 2 m | 20 m |
  | Katana | 1,5 m | 12 m |
  | Recarga e troca de arma | 1,5 m | 10 m |
  | Cápsulas | 0,8 m | 8 m |

  Os números ficam em `Assets/Scripts/Audio/SoundRange.cs`, com a explicação de cada um.
- **Ajustes de física:** todos os números (dano, giro, gravidade do Lapso, atrito, limites) ficam em `Assets/Scripts/Player/PhysicsRules.cs`, com a explicação de cada um.
- **Mira e recoil:** a câmera mostra 45% do recoil, como no CS. A mira da tela fica parada no centro e não acompanha o recoil; durante o spray as balas sobem acima dela.
- **Retícula:** em **Retícula** (menu principal ou pausa) há três modelos: **Círculo** (quatro arcos), **Ponto** e **Cruz**.
  - **Ajustes:** cor, opacidade, tamanho, espessura, espaço e contorno, conforme o modelo. Círculo e Cruz também podem ter ponto no centro e abrir quando a precisão cai. Cada modelo guarda os próprios ajustes.
  - **Prévia:** uma ampliada e três em tamanho real, sobre fundo claro, médio e escuro. Os tamanhos são em pixels de uma tela 1080p e acompanham a resolução.
  - **Dinâmica:** só abre acima de 0,6° de dispersão (`RestSpread`). Com a arma parada, a retícula fica igual à prévia, menos na sniper sem luneta. Dinâmica ou fixa, ela fica no centro da tela.
  - **Código:** modelos base, limites e descrição de cada parâmetro ficam em `Assets/Scripts/UI/CrosshairSettings.cs`; o desenho fica em `CrosshairRenderer.cs`.
- **Red dot personalizado:** em **Red dot** (ou na aba **RED DOT** do configurador, no menu principal ou na pausa), separado da retícula da tela. Formato (**Ponto**, **Anel** com ponto, **Cruz** ou **Chevron**), cor (8 cores prontas ou RGB), tamanho do ponto, intensidade e brilho em volta. Vale para as três armas com red dot e muda na hora, mesmo com a arma na mão. Código em `Assets/Scripts/UI/RedDotSettings.cs`.
- **Destaque dos inimigos (a vantagem do red dot):** mirando (botão direito) com uma arma de red dot, os inimigos que você **está vendo** ficam inteiros pintados na cor escolhida, com um contorno levemente brilhante. A visão é checada por raios da câmera até a cabeça, o peito e as pernas (`AvatarVisuals.InSight`). Quando um inimigo marcado se esconde, a pintura fica mais **1 s** por cima da cobertura (`RedDotSettings.MarkLinger`) e some; quem você nunca viu não aparece através de parede. Atirando da cintura não há destaque, só o contorno fraco dos times (`Assets/Resources/Shaders/TeamOutline.shader`). Liga e desliga, cor (8 cores), espessura e brilho na aba **RED DOT** do configurador, seção **CONTORNO DOS INIMIGOS**. Shader em `Assets/Resources/Shaders/EnemyOutline.shader`, regra em `RedDotSettings.OutlineFor`.
- **Quick-switch:** trocar de arma zera o tempo entre tiros. Atirar com a sniper, trocar e voltar deixa atirar de novo em ~0,06 s (`WeaponController.SwitchFireDelay`).
- **Balanceamento do arpão:** todos os números ficam em `Assets/Resources/GrappleTuning.asset` (menu **GrappleStrike → Grapple Tuning**), com dica em cada campo. São lidos a cada frame (dá para ajustar com o jogo rodando no editor) e o Rebuild não sobrescreve esse asset.
- **Miras (ADS, botão direito):** mirar dá zoom, reduz o spread, a velocidade e a sensibilidade, e esconde a mira da tela assim que a arma começa a subir. O **red dot** é a janelinha com moldura, vidro e o ponto, com **zoom de 1,5x**; o vidro é bem transparente para não atrapalhar a mira. As armas com red dot não têm mais a alça e a massa modeladas (são retiradas do modelo na importação, em `WeaponPartsBuilder.cs`), então só o ponto aparece. Na mira aberta o zoom é leve (1,1x a 1,25x). O red dot ou a massa acompanham o recoil e ficam sempre onde a próxima bala vai. Ajustes por arma em `WeaponProfile.cs` (`adsFovMul`, `adsInaccMul`, `adsSpeedMul`, `adsTime`). Nas configurações dá para trocar segurar por clicar.

| Mira | Armas |
|---|---|
| Red dot | P67 Vespeiro, P9 Vespa, Magnum Trovão |
| Mira aberta (alça e massa com trítio) | AR-7 Falcão, M60 Bigorna, Escopeta Brava |
| Luneta | Lança-500 |

- **Armas (`Assets/Scripts/Weapons/WeaponProfile.cs`):** a ficha de cada arma, com a explicação de cada parâmetro (unidade e efeito no jogo) e o catálogo das armas no mesmo arquivo. Mecânica: spread estilo CS (base, movimento, ar e acúmulo de spray), spray pattern determinístico e aprendível (a câmera mostra 45% do recoil, como no CS:GO), headshot 4x (AR-7 e M60 têm valores próprios, abaixo), queda de dano por distância e wallbang com penetração por espessura.

- **Animações das armas:** disparo, recarga e ação manual, com as peças separadas de verdade.
  - **Disparo:** coice com mola, gatilho, cão, ferrolho ou tampa da janela de ejeção, tambor do Magnum e cápsulas que quicam no chão.
  - **Escopeta e sniper:** a bomba e o ferrolho usam o intervalo entre tiros (`60 / rpm`) e terminam antes do próximo tiro. Se você mudar o `rpm`, a animação acompanha. O quick-switch continua cancelando a espera.
  - **Recarga:** usa o `reloadTime` da arma. A mão esquerda leva o carregador, e com a arma vazia há um passo extra (soltar o ferrolho, puxar a alavanca ou ciclar o ferrolho da sniper). A escopeta recebe um cartucho por vez e termina com uma bombada; no Magnum, o tambor abre e as cápsulas caem.
  - **Outros jogadores e bots** mostram as mesmas animações e sons em terceira pessoa.
  - **Ajustes:** `Assets/Scripts/Weapons/WeaponAnimProfile.cs` explica cada parâmetro. Ele só muda visual e som; dano, cadência e tempos de recarga ficam no `WeaponProfile.cs`.

| Slot | Armas |
|---|---|
| Corpo a corpo (tecla 3) | **Katana**, sempre equipada (não aparece no loadout) |
| Pistola | P9 Vespa, Magnum Trovão |
| Submetralhadora | **P67 Vespeiro** (nova) |
| Metralhadora leve | M60 Bigorna |
| Rifle | AR-7 Falcão |
| Shotgun | Escopeta Brava (pump, recarga cartucho a cartucho) |
| Precisão | Lança-500 (2 níveis de zoom, ferrolho) |

**Balanceamento atual:**

Regras gerais: **munição infinita** em todas as armas (o pente e a recarga continuam; a reserva aparece como `∞`) e **nenhuma arma perde precisão andando, correndo ou pulando** (`moveInacc` e `airInacc` zerados). O que abre a mira é só o spray.

| Arma | Dano | Headshot | Cadência | Pente | Observação |
|---|---|---|---|---|---|
| **P67 Vespeiro** | 15 | 60 | 900 rpm (a maior) | 50 | 240 u/s |
| **AR-7 Falcão** | 35 | 110 | 600 rpm | 30 | **recuo −50%** |
| **M60 Bigorna** | **35** | **90** | 600 rpm; **750 rpm na rajada** | 50 | rajada de 3 com 0,3 s entre rajadas, **quase sem dispersão**; o modelo ganhou **coronha** |
| **Lança-500** | 115 | | 41 rpm | 5 | 100% de precisão sempre; **a mira não balança mais depois do tiro** |
| **Escopeta Brava** | 9 × 22 | | 70 rpm | 7 | **espalha menos** (abertura 2,2°, era 3,2°) |
| **P9 Vespa** | 28 | | 585 rpm | 20 | **semi ou automática (V)** |
| **Magnum Trovão** | **60 no peito** (dois matam) | 240 | 267 rpm | 7 | **volta do recuo em 0,50 s** entre disparos; perde pouco com a distância (dois no peito matam até ~60 m) |
| **Katana** | **100 em qualquer golpe** (frente ou costas) | | 2 golpes/s | | **alcance 3,96 m** (2,2 m + 80%); o dano vem da lâmina inteira |

**M60 em rajada (V):** cada clique dispara 3 balas a 750 rpm (100% da cadência antiga) e depois pausa 0,3 s, o bastante para o recuo voltar ao começo. Com a rajada ligada a dispersão cai para **5%** da normal (as balas vão para onde a mira aponta; o recuo continua); segurando, sai uma rajada só. O HUD mostra `RAJADA 3 [V]` ou `AUTO [V]` ao lado do nome. Os bots continuam no automático. Ajuste em `burst`, `burstRpm`, `burstPause` e `burstInaccMul` na ficha da M60 (`WeaponProfile.cs`).

**P9 (V):** alterna entre semiautomática (um tiro por clique) e automática (segurando); o HUD mostra `SEMI [V]` ou `AUTO [V]`. Campo `autoToggle` na ficha.

**Magnum:** o recuo e a abertura de cada disparo voltam ao zero em linha reta em exatamente 0,5 s (campo `recoverTime`).

**Katana:** botão esquerdo = corte horizontal (da direita para a esquerda), botão direito = corte vertical (de cima para baixo). Os dois dão 100. O dano vem da **lâmina**, não da mira: durante o corte (de 0,05 s a 0,16 s depois do clique) a lâmina varre o arco inteiro do golpe, até 3,96 m, e acerta todo inimigo que atravessar (uma vez por golpe). Parede no caminho segura a lâmina. Parada na mão ela não machuca ninguém. Código em `WeaponController.TickSwing`.

A **R4 Tempest**, a **Faca Tática** e o **Machete** saíram do jogo.

## Mapas

| Mapa | Tema | Destaques |
|---|---|---|
| **Porto Ferrugem** | docas ao pôr do sol, **230 × 108 m** | galpão de spawn fechado para cada time (portas atrás de paredes de proteção); três corredores: o cais com o cargueiro (convés a 7 m, passarelas) e dois guindastes de 36 m, o pátio de contêineres e a fileira de galpões com a guarita no meio |
| **Distrito Neon** (grande) | telhados à noite | ~250 × 130 m. Cada base é um telhado a 80 m fechado por um outdoor em U, então ninguém vê nem acerta o spawn inimigo no começo do round. Três rotas: cadeia de telhados ao norte, ao sul e pelo meio, ligadas por passarelas com corrimão; no centro, a praça elevada em volta da torre de 112 m, com uma ponte de vidro e uma de vigas. O piso de morte fica **lá embaixo, a 10 m do chão da rua** (os telhados ficam a 72–84 m), então dá para cair entre os prédios e se salvar com o arpão, estilo Homem-Aranha; torres finas espalhadas servem de ponto de ancoragem |
| **Cânion Sagrado** | templo num cânion, **260 × 140 m** | santuário de spawn na rocha (a boca é protegida por um bloco e duas alas); pirâmide em degraus com túnel na base e santuário no topo; plataforma de colunas ao norte; desfiladeiro de rochas ao sul; capela no meio; arco de pedra a 27 m cruzando o cânion, com rampa pela parede sul |
| **Lapso Temporal** | ilhas no espaço | três níveis de ilhas flutuantes diante de um buraco negro, gravidade própria em cada ilha, sorteadas a cada partida; **Conquista** na ilha grande do n0 |
| **Posto Miragem** (pequeno, competitivo) | posto de estrada no alto de uma mesa no deserto | refeito em **três rotas**. **Meio:** cobertura das bombas com ilhas de bombas como cobertura baixa e o caixa no centro, que corta a visão longa do eixo. **Norte:** garagens abertas e uma carreta atravessada com as duas pontas abertas, um túnel de curta distância. **Sul:** leito seco de 2 m de fundo; embaixo da estrada vira um bueiro que só se cruza agachado. Lojas de dois andares a 30 m uma da outra, com janelas desencontradas (nada de duelo janela contra janela). Spawns atrás das lojas, fora da vista do meio |
| **Mesa do Gigante** (grande, novo) | a escrivaninha de um gigante | vocês têm o tamanho de um polegar (escala ~1:100) num tampo de **280 × 160 m**; cair da mesa é morte. Cada time nasce embaixo de um livro aberto virado como barraca, com um estojo atrás e uma borracha em pé na frente. **Centro:** torre de 4 livros (15 m) com uma fenda entre os atlas embaixo (um dado no meio quebra a visão) e **lápis como rampas** entre os andares. **Norte:** notebook com o teclado como platô e a tela de 23 m acesa; pilha de livros com **escada de moedas**. **Sul:** luminária cujo braço passa por cima da torre a 33 m (rota de arpão e mirante exposto); caneca de café com uma **régua de rampa** até o café, celular e calculadora. Porta-lápis com lápis em pé para o arpão. **Conquista** (A e C nos blocos de post-it, B no topo da torre) |
| **Vilarejo Muralha** (grande) | vilarejo murado | no alto de um morro de pedra (o chão acaba 8 m fora da muralha, depois penhasco); muralha circular de 40 m com telhado de ardósia íngreme no alto (não dá para ficar em pé nele) e 8 torres em volta de 176 m de cidade; casas de 2 a 4 andares (fechadas) separadas por vielas de 3 m, avenida e ruas cruzadas, praças nas bases e a **torre do relógio** no centro: 5 andares com rampas, relógios nas 4 faces e campanário a 30 m; **Conquista** (A, B na torre, C) |
| **Observatório Boreal** | topo de montanha nevada | platô cercado de penhascos (cair é morte); observatório com cúpula e plataforma do telescópio no centro; em cada lado, estação de teleférico (base), laboratório com telhado acessível, antena parabólica, mastro e um **lago congelado** quase sem atrito |
| **Fundição Rubra** (grande) | galpão de fundição | 180 × 100 m. Cada time nasce numa doca de carga fechada (teto a 10 m), com quatro portas e uma parede-anteparo na frente de cada uma: do lado de fora ninguém enxerga o spawn. Três salões levam ao canal de metal derretido do meio: **fornalhas** ao norte (com passarela a 7 m), **fundição** no meio (forno, esteira, lingotes, cadinho e passarelas laterais) e **sucata** ao sul (contêineres e pilhas). Cada salão cruza o canal pela sua ponte; o canal tem **corrimão nas duas margens e nas pontes**, então só cai quem quer (num balanço com o arpão). Quatro pontes rolantes a 18 m servem de ancoragem; as claraboias do teto são de vidro (ninguém sai por elas) |

Os outros mapas são espelhados (justos para 1x1 e 2x2) e escritos em código em `Assets/Scripts/Maps/`. O chão tem o tamanho original, menos no Porto Ferrugem e no Cânion Sagrado, que foram redesenhados maiores. **Não existe parede invisível em nenhum mapa:** a borda de todos é uma queda (o Porto e o Neon caem no mar e na rua, o Observatório, o Posto e o Vilarejo ficam em cima de penhascos, o Cânion termina atrás dos paredões); quem sai do mapa cai e morre. Onde antes havia grade invisível (passarelas, pontes, arco do Cânion, convés do navio, margens do canal) agora há corrimão ou mureta de verdade, que dá para ver e pular. Cair **5 m abaixo do nível do mapa** mata (no Porto, 10 m; no Neon, só ao chegar a 10 m do chão da rua, mais de 60 m abaixo dos telhados, o que deixa tempo para se salvar com o arpão). No **Observatório Boreal** a borda do platô é aberta (cair do penhasco mata a 20 m abaixo); na **Fundição Rubra**, cair no canal mata a 5 m abaixo do chão.

**Mar do Porto Ferrugem:** o cais fica 3 m acima de um mar que vai até o horizonte. Embaixo dele há vigas e colunas de concreto que descem até sumir na água turva (400 m), e a fileira de fora fica rente à borda, à vista. Uma mureta de concreto de 0,6 m acompanha a borda do cais (é preciso pular por cima dela) e o convés do navio e as passarelas têm corrimão, então só cai no mar quem sai de propósito. Na água, debaixo d'água a visão fica verde-azulada e turva (uns 20 m), e **10 m abaixo do cais** (7 m de água) você morre. Nível do mar, profundidade das colunas e cor da água ficam em `MapPorto.cs` (`Sea`, `ColumnBottom`, `underwater`); o efeito debaixo d'água fica em `MapRuntime.cs`.

### Lapso Temporal
Ilhas flutuantes em três níveis diante de um buraco negro, feitas a partir do esboço `human/lapso_temporal`. Está em todos os modos: **Treinar**, **Contra bots**, multiplayer e espectador.

| Nível | Altura das ilhas P | Ilhas | Tema |
|---|---|---|---|
| **n1** | +100 a +200 m (G fixa em +150), de cabeça para baixo | triangulares: 1 G + 30 a 50 P | selva / egípcio: pirâmide em degraus, obeliscos, colunas, palmeiras, cipós |
| **n0** | -75 a +75 m (G fixa em 0), duas faces jogáveis | retangulares: 1 G + 32 P (16 do esboço + 16 sorteadas) | espacial: placas de metal, domo, radar, antenas, painéis solares, propulsores |
| **n-1** | -200 a -100 m (G fixa em -150), normal | triangulares: 1 G + 30 a 50 P | hyperpop / hi-tech: piso preto com grade neon, arcos, torres cromadas, cristais |

- **Nascimento:** um time nasce na ilha G do n1 (de cabeça para baixo) e o outro na ilha G do n-1. Os lados trocam na metade da partida.
- **Sorteio das ilhas:** no começo da partida e na troca de lados, o host sorteia uma semente, e todos montam as mesmas ilhas.
  - **n1 e n-1:** a ilha G cai em qualquer ponto de uma área irregular (n-1 no noroeste, n1 no sudeste); as P ficam em qualquer lugar do mapa, numa altura sorteada dentro da faixa do nível.
  - **n0:** as 16 ilhas P do esboço ficam sempre no mesmo lugar visto de cima (só a altura muda); as outras 16 caem em qualquer lugar do nível.
  - **Folga:** as ilhas nunca se tocam. Ficam a pelo menos 1 m de distância lado a lado e 5 m quando uma está em cima da outra.
- **Gravidade:** só as faces retas jogáveis puxam: a face das ilhas do n1 e do n-1 e as duas faces das ilhas do n0. O puxão é reto para dentro da face e vale na coluna em cima dela (o contorno da face mais 1 m). As laterais das ilhas e o cone de rocha embaixo das ilhas do n1 e do n-1 não têm gravidade: quem sai pela borda flutua. Dá para andar de cabeça para baixo no n1 e nas duas faces do n0. Onde as áreas de duas ilhas se cruzam, vale a face mais perto.

  | Ilha | Força total | Metade da força | Sem gravidade |
  |---|---|---|---|
  | G | até 4 m | 4 a 8 m | além de 8 m |
  | P | até 2,75 m (já com metade da força normal) | 2,75 a 3,66 m (um quarto) | além de 3,66 m |

  Fora de todas as áreas não há gravidade: o jogador segue em linha reta. Corpos e pedaços também obedecem a essa gravidade.
- **Atrito:** a face plana das ilhas tem atrito normal; o cone de rocha das triangulares é quase sem atrito.
- **Sem dano de queda nem de batida:** no espaço, cair e bater em ilhas não machuca; só as armas matam (e a deriva para fora da caixa).
- **Limite:** a área do mapa é uma caixa de 500 × 500 m na horizontal e de -200 m a +200 m na vertical. Dentro dela não há limite nenhum, mesmo longe das ilhas. A 70 m fora da caixa aparece o aviso **VOCÊ ESTÁ À DERIVA NO ESPAÇO**. A 80 m fora começa uma contagem regressiva de 4 s na tela; voltar para menos de 80 m cancela, e se zerar o jogador morre.

- **Medidas:** mapa de 500 × 500 m; ilha G com 66 m de largura e 12 m de espessura, ilha P com 19 m e 3,5 m. As ilhas são asteroides facetados: o perfil (triangular ou retangular) segue o esboço, o contorno e o relevo variam por ilha.
- **Horizonte:** um buraco negro com disco de acreção (`Assets/Shaders/BlackHoleSky.shader`). A luz de cada pixel é curvada pela gravidade, então o disco aparece por cima e por baixo da sombra e as estrelas em volta se distorcem. Cores, tamanho e inclinação ficam no material `Assets/Resources/Lapso/lapso_sky.mat`.
- **Código:** medidas, faixas, áreas e regras do sorteio em `Assets/Scripts/Maps/Lapso/LapsoLayout.cs` (com a explicação de cada valor), formato das ilhas em `IslandMesh.cs`, temas e enfeites em `LapsoThemes.cs`, montagem, gravidade e nascimentos em `LapsoTemporalMap.cs`. No editor aparece sempre a mesma semente; no modo espectador, a tecla **N** sorteia outras ilhas.
- **Regenerar:** menu **GrappleStrike → Rebuild Lapso Temporal** refaz só esta cena, sem tocar nas outras.

## Modo espectador (ghost)
No menu, em **OFFLINE**, marque qualquer mapa (inclusive o Lapso Temporal) e clique em **EXPLORAR**; ao sair, você volta para o lobby offline. É uma câmera livre, fora da rede: atravessa paredes e ilhas, não tem gravidade e não tem limite de velocidade.

| Tecla | Ação |
|---|---|
| Mouse | olhar |
| W A S D / Espaço / Ctrl | voar / subir / descer |
| Shift (segurar) | acelerar: a velocidade dobra a cada 0,6 s enquanto segurar, sem limite |
| Roda do mouse | velocidade base (x1,25 por passo) |
| Alt (segurar) | movimento fino |
| Q / E | girar a câmera (para ver o n1 "de pé") · R endireita |
| 1 2 3 / 4 | ilha G do n1, n0, n-1 / mapa inteiro (Lapso Temporal) |
| Backspace | voltar ao ponto inicial |
| G / T / Z | inércia de espaço / congelar o tempo / zoom |
| F | esconder o painel |
| Esc | pausa (controles, sensibilidade, sair para o menu) |

Os ajustes (velocidade inicial, ritmo do Shift, giro) ficam no topo de `Assets/Scripts/Game/Spectator.cs`.

## Identidade visual, skins e inspecionar

O visual saiu do "bloco liso": cada material tem a sua textura desenhada no shader, os mapas ganharam detalhes e o céu foi refeito. A luz é a padrão (física) da Unity. O estilo HQ / cel-shading (luz em faixas, contorno de tinta e hachura) foi testado e retirado.

- **Texturas (`Assets/Shaders/ToonCore.cginc` + `Triplanar.shader`):** tijolo, tábuas, azulejo, chapas com rebites, reboco, telha ondulada, pedra, grade e camadas de rocha, com variação por peça, um granulado leve e cantos gastos nas caixas. A luz é o modelo Standard da Unity (sombras suaves e reflexo do céu nos metais).
- **Cor (`Assets/Resources/Shaders/ToonPost.shader` + `Render/ToonPost.cs`):** correção de cor leve (um pouco mais de saturação e contraste, vinheta suave, bloom só no que é bem claro) e um "ombro" que segura os brancos para areia e céu não estourarem. Os valores ficam em `Render/ToonEnv.cs`.
- **Céu (`Assets/Shaders/ToonSky.shader`):** degradê suave, sol com brilho em volta, nuvens macias iluminadas do lado do sol, andando devagar; estrelas nos mapas de noite. Cada mapa escolhe a quantidade de nuvens em `MapEnv.clouds` e as cores saem do próprio ambiente do mapa (`ProjectBootstrap.SetupToonSky`).
- **Água:** reflete a cor do céu no horizonte (fresnel) e tem riscos de luz que se mexem.
- **Mais detalhe nos mapas (`Maps/MapBuilder.cs`):** contêineres com cantoneiras, trilhos em cima e embaixo, fenda da porta e 4 travas; caixas de madeira com reforço nas 12 arestas. Os detalhes são só visuais (sem colisão e sem sombra), então a jogabilidade não muda.
- **Animações da arma em primeira pessoa (`Weapons/Viewmodel.cs`):** a arma afunda ao pousar (mais forte quanto maior a queda) e inclina de leve ao andar de lado.
- **Inspecionar (F):** só com a arma pronta. Ele passa por quadros-chave: a arma vem para o centro, vira para mostrar a lateral, gira para o outro lado e volta. A katana tem um movimento próprio, mostrando a lâmina. Só você vê (os outros jogadores não). Não abre durante o replay da morte.
- **Skins:** todas grátis, escolhidas no ARSENAL. Famílias: **camufladas** (Selva, Deserto, Ártico, Noturno, Pântano), **psicodélicas** (Ácido, Miragem, Hipnose em preto e branco), **estampas** (Quadrinho, Grande Onda, Sakura), **linhas** (Fogarel, Arbóreo, Glitec, Degradê) e **artísticas** (desenhos).

  | Arma | Skins (além da Padrão) |
  |---|---|
  | Katana | Selva, Ártico, Ácido, Hipnose, Sakura, Grande Onda, Degradê, **Víbora Neon**, **Chama Dourada** |
  | P9 Vespa | Ártico, Miragem, Hipnose, Quadrinho, Glitec, **Explosão Mental**, **Carmesim** |
  | Magnum Trovão | Deserto, Ácido, Degradê, Fogarel, Glitec |
  | AR-7 Falcão | Noturno, Pântano, Ácido, Hipnose, Arbóreo, **Grafite**, **Luau**, **Colmeia** |
  | M60 Bigorna | Deserto, Miragem, Quadrinho, Grande Onda, Glitec, **Dragão de Fogo**, **Carmesim** |
  | Escopeta Brava | Selva, Ácido, Hipnose, Sakura, Fogarel, **Crocodilo** |
  | Lança-500 | Ártico, Noturno, Miragem, Grande Onda, Fogarel, Degradê, **Chiclete**, **Colmeia**, **Dragão de Fogo** |
  | P67 Vespeiro | Selva, Ácido, Hipnose, Sakura, Arbóreo, **Medusa**, **Caveiras e Rosas** |

  - Camufladas, psicodélicas e estampas são padrões desenhados no shader. Linhas e artísticas são **figuras**: desenhos em `ArtSource/Skins` (SVG ou HTML com canvas) que `Tools/render-skins.ps1` transforma em PNG em `Assets/Resources/Skins`, usando o Edge em modo headless. O shader projeta a figura na lateral da arma, ajustada ao tamanho dela (padrão 16 de `Toon.shader`); na katana a figura segue a lâmina pelas coordenadas UV (padrão 17). As partes mais claras da figura brilham um pouco no escuro (neon, fogo). A mira e as luzes da arma não mudam.
  - Para mudar um desenho: edite o arquivo em `ArtSource/Skins`, rode `powershell -ExecutionPolicy Bypass -File Tools\render-skins.ps1 <nome>` e gere o build de novo.
  - A troca da lista de skins desta versão pode mudar a skin que estava salva em algumas armas.
  - A escolha fica salva no PC (`gs_skin_<id>`) e vai para os outros jogadores pela rede: eles veem a sua skin na arma do seu boneco. Cada bot usa sempre a mesma skin, sorteada pelo nome.
  - Código: `Weapons/WeaponSkins.cs` (lista das skins e como cada uma pinta a arma), `UI/GameUI.Arsenal.cs` (tela), `UI/ArsenalViewer.cs` (palco 3D) e `UI/WeaponThumbs.cs` (miniaturas por skin).

## Desempenho e revisão do beta

### Travamentos no mata-mata (corrigido)
Medido em partidas com 10 jogadores (1080p, Ultra, Arc B580 + Ryzen 7 5700X), com o monitor de desempenho novo:
- **Corpos acumulando:** nos modos sem rounds (mata-mata, equipe, conquista) os corpos só eram limpos no começo de um round, que nunca vem. Cada morte deixava um corpo com física, animação e sombra. Em 100 s havia 115 corpos e o FPS caía de ~140 para **51** (numa partida de 10 min seriam centenas). Agora ficam **no máximo 12** corpos; nos modos sem rounds cada um afunda no chão e some depois de **12 s**; e a animação do corpo para assim que ele cai. FPS estável a partida toda (110–270).
- **Vazamento de memória na HUD:** o placar do topo criava estilos de texto novos a cada frame e eles ficavam guardados para sempre (~0,3 MB/s, uns 170 MB numa partida de 10 min, deixando a coleta de lixo cada vez mais lenta e o carregamento da partida seguinte também). Os estilos agora são criados uma vez; a memória fica parada em ~4 MB.
- **Animação dos personagens na placa de vídeo** (GPU skinning), em vez do processador.
- Lixo de memória por frame caiu de ~20 KB para ~7 KB.

### Log de desempenho
O jogo escreve no log, durante a partida, uma linha `[Perf]` a cada 5 s (FPS, tempo de frame médio/p99/pior, CPU, GPU, memória, número de corpos) e uma linha `[Perf] HITCH` para cada frame acima de 50 ms. O log fica em:
```
%USERPROFILE%\AppData\LocalLow\GrappleStrike\Grapple Strike\Player.log
```
(o da sessão anterior é `Player-prev.log`). Se travar de novo, mande esse arquivo.
Para diagnóstico mais fundo: `ProjectBootstrap.BuildDevPlayer` gera um build de desenvolvimento em `Builds/GrappleStrikeDev` e `-gs-perfdeep` lista, em cada travada, os sistemas que gastaram o tempo (`-gs-hitch 30` muda o limite, `-gs-perfgc` mede a memória viva após coleta).

### Revisão anterior

- **Gráficos:** nova opção em Configurações (menu e pausa): **Baixo**, **Médio**, **Alto** e **Ultra**. O padrão agora é **Alto** (sombras até 40 m), mais leve que o Ultra de antes em PCs fracos; escolha Ultra para o visual máximo. VSync continua desligado e o limite é 300 FPS.
- **Menos lixo de memória por frame:** traçantes, clarões de cano e a luz do clarão agora são reaproveitados (antes cada tiro criava e destruía objetos); o replay de morte recicla os quadros gravados; o placar, a lista dos times, as cargas do arpão, os nomes dos botões e as checagens de visão e de navegação dos bots não alocam mais nada a cada frame; as configurações (sensibilidade, FOV, idioma, volume) ficam em cache em vez de serem lidas do disco a cada frame; os testes de lâmina e de arpão usam consultas de física sem alocação.
- **Correções:**
  - dois jogadores que renasciam no mesmo instante podiam cair no mesmo ponto (agora os pontos recém-usados ficam reservados por 1,5 s);
  - cair do mapa no tempo de preparação ou no fim do round matava e contava morte: agora a pessoa volta para o spawn;
  - se o time adversário inteiro saía enquanto o mapa carregava, a partida seguia até o tempo acabar: agora conta como desistência;
  - se o carregamento do mapa fosse recusado, a sala ficava presa em "Partida em andamento";
  - caído (knockdown), um clique guardado, uma rajada da M60 ou um golpe de katana em andamento ainda disparavam/cortavam;
  - o golpe de katana em alvos muito rápidos às vezes era recusado pelo host (atraso das posições): agora há uma margem pela velocidade;
  - no mata-mata, o som de vitória era decidido pelo nome (dois "Jogador" ouviam vitória): agora é pelo jogador certo;
  - Steam: a primeira mensagem de quem entrava podia se perder (entrada travava 15 s) e reentrar rápido depois de um crash podia derrubar a nova conexão;
  - textos que apareciam só em português no modo inglês (aviso de sair da área do mapa, replay, espectador) e mensagens de status trocadas ao hospedar/entrar;
  - o host agora só aceita pedidos de rede (dano, queda, troca de time, assumir bot) vindos do dono daquele jogador, e limita o tamanho dos pacotes de dano.
- **Limpeza:** removidos membros de código sem uso e a ferramenta de prévia dos modelos CC0; 44 modelos de armas não usados saíram do projeto. Nada foi apagado: tudo foi movido para a pasta `_Arquivo/` (fora de `Assets`, a Unity ignora).

## Estrutura

```
Assets/Scripts/
  Core/      Util (layers, configurações, cache de materiais), GSResources, PerfMonitor (log de desempenho)
  Audio/     Sfx (todos os sons sintetizados proceduralmente), AudioPool, SoundRange (alcance dos sons)
  Player/    SourceMovement, PhysicsRules (dano, giro, gravidade), Gravity/GravityBody, GrappleHooks, PlayerAvatar, AvatarVisuals, CorpseLife (limite e sumiço dos corpos), CameraRig, RopeRenderer, Hitbox
  Weapons/   WeaponProfile, WeaponController, WeaponAnimProfile, WeaponAnimator, Viewmodel, WeaponModelFactory, Effects, Casing
  Game/      GameState (fluxo da partida), PlayerSession, SpawnPoint, MapRuntime, MapInfo, Spectator (modo ghost)
  Net/       NetBootstrap (NetworkManager, Relay, IP direto), AutoTest
  Intro/     IntroSequence (animação do logo)
  UI/        GameUI (menu, lobby, HUD, placar, arsenal, pausa), GameUI.Crosshair (configurador), CrosshairSettings, CrosshairRenderer
  Maps/      MapBuilder + MapKit (paredes com portas e janelas, pisos, telhados) + MapPorto / MapNeon / MapCanion / MapPosto / MapVilarejo / MapObservatorio / MapFundicao; Lapso/ (LapsoLayout, IslandMesh, LapsoThemes, LapsoTemporalMap, SurfaceFriction)
Assets/Editor/ProjectBootstrap.cs   gera layers, materiais, prefabs, cenas e build
Assets/Editor/Branding.cs           ícone, importação do logo e tela da Unity
Tools/make-logo.ps1                 desenha o logo e o ícone
Assets/Shaders/Triplanar.shader     materiais do mapa (triplanar, padrões, água)
Assets/Shaders/Toon.shader          personagens e armas (com os padrões das skins)
Assets/Shaders/ToonCore.cginc       padrões das superfícies e luz Standard (usado pelos dois acima)
Assets/Shaders/ToonSky.shader       céu (degradê, sol, nuvens, estrelas)
```

### Regenerar conteúdo
**GrappleStrike → Rebuild Everything** recria materiais, prefabs e **as 5 cenas** (menu e 4 mapas). Edições manuais nas cenas são perdidas, então mude os mapas no código. **GrappleStrike → Build Windows Player** gera o `.exe`.

### Modelos CC0 (Quaternius)
- Armas do *Ultimate Gun Pack* e soldados animados do *Ultimate Animated Character Pack*, licença CC0, em `Assets/ThirdParty/Quaternius`.
- `Assets/Editor/CC0Importer.cs` (roda no Rebuild) transforma cada FBX num prefab em `Assets/Resources/Weapons/W_<id>.prefab`: escala real, cano em +Z, origem na empunhadura, e cano, mãos e posição da mira medidos por raycast na própria malha. Para trocar de modelo, edite a tabela `Specs` (nome do FBX, comprimento, frações de empunhadura e mira).
- Cada arma do pacote é uma malha única. `Assets/Editor/WeaponPartsBuilder.cs` separa as peças móveis pelos blocos desconectados da malha (`MeshIslands.cs`) e cria as que o modelo não tem (carregador da P9, cartuchos, tampa da janela de ejeção). As malhas ficam em `Assets/Generated/WeaponMeshes`. Se você trocar um FBX, o Rebuild para com um erro dizendo qual peça não bate e lista no Console os blocos do modelo novo (número, triângulos e posição), para você atualizar a lista dessa arma.
- Personagens: `Assets/Resources/Characters/Team0/Team1.prefab`, com Animator (parado, andando, correndo, morte). As mãos seguram a arma com IK de dois ossos e o torso acompanha a mira; as hitboxes seguem os ossos. Sem esses prefabs o jogo volta para os modelos procedurais.

### Autoteste (linha de comando)
```
GrappleStrike.exe -gs-practice 0 -gs-shots C:\tmp\shots -gs-time 45   # cargas, puxão, lean, spray, quick-switch, red dots (1,5x, sem alça e massa, e um personalizado)
GrappleStrike.exe -gs-bots 1 -gs-skill 2 -gs-enemies 3 -gs-time 70    # contra bots (0 Pacífico, 1 Comum, 2 Difícil); mapas 0-8 (8 = Mesa do Gigante); registra as linhas "highlight" da jogada da partida
GrappleStrike.exe -gs-bots 0 -gs-skill 2 -gs-rounds 3 -gs-roundtime 60 # + câmera de morte, corpo deitado e partida personalizada (com -gs-replay, também força o replay "ver como morreu" nas 2 primeiras mortes)
GrappleStrike.exe -gs-practice 0 -gs-anim 1 -gs-shots C:\tmp\anim      # animações: folhas de quadros e tempos (-gs-weapon 7 = só a escopeta)
GrappleStrike.exe -gs-practice 0 -gs-anim 1 -gs-animset C:\tmp\anim.txt -gs-shots C:\tmp\anim   # testa valores sem rebuild; uma linha por valor, ex.: 7 reloadRot -16 -28 -60
GrappleStrike.exe -gs-host 2 -gs-anim 1   # + -gs-join 127.0.0.1 -gs-anim 1: confere se o cliente vê a bomba e as recargas do host
GrappleStrike.exe -gs-intro frames -gs-shots C:\tmp\intro   # abertura: um quadro a cada 0,2 s (real = tempo e som; skip / click = pular)
GrappleStrike.exe -gs-spectate Map_Lapso -gs-shots C:\tmp\lapso   # espectador: vistas, atravessar ilha, Shift sem limite, desempenho
GrappleStrike.exe -gs-practice 0 -gs-sound   # alcance do som: mede o volume de tiro, passo e arpão em várias distâncias
GrappleStrike.exe -gs-physics 0 -gs-shots C:\tmp\ph   # queda pela velocidade (4, 8, 15 e 25 m), arpão rente ao chão, de cabeça, batidas, giro no ar, mouse só na cabeça, pouso a 45° (volta aos poucos), queda a 75° e de cabeça com levantamento, mar e colunas do cais (de cima, da água e debaixo d'água), queda no mar até 10 m, rampa sem inclinar, arpão contra o chão = batida, dois ganchos, replay da própria queda
GrappleStrike.exe -gs-physics 3   # Lapso: regras do sorteio em 40 sementes, gravidade só nas faces (nada no cone e nas laterais), atrito, face de baixo do n0, sem dano de queda, sem limite entre as ilhas, contagem da deriva fora da caixa
GrappleStrike.exe -gs-bots 3 -gs-enemies 3 -gs-allies 2 -gs-visit   # bots no Lapso (-gs-visit leva você até a ilha deles)
GrappleStrike.exe -gs-bots 5 -gs-mode 3 -gs-enemies 2 -gs-allies 1 -gs-limit 150 -gs-minutes 3   # modos contínuos (1 mata-mata, 2 equipe, 3 conquista; mapa = índice): placar, zonas, renascimentos e distância do inimigo mais perto
GrappleStrike.exe -gs-menu -gs-shots C:\tmp\menu   # fotos de cada página do menu (início, entrar, sozinho em cada tipo e modo)
GrappleStrike.exe -gs-lobby 5 -gs-shots C:\tmp\lobby   # lobby com BOTS nos dois times (grade por modo, mapa no fundo), depois 10x10 no mapa 5: placar, arsenal, rajada da M60 e assumir bot
GrappleStrike.exe -gs-spectate Map_Vilarejo -gs-only -gs-shots C:\tmp\vil   # tour de fotos de um mapa: 4 cantos, de cima e na altura dos olhos em cada ponto de nascimento
GrappleStrike.exe -gs-crosshair 1 -gs-shots C:\tmp\xh   # configurador (retícula e red dot), salvar/carregar e as 3 retículas em jogo (não altera as suas)
GrappleStrike.exe -gs-skins -gs-shots C:\tmp\skins   # grade com as fotos de todas as armas x todas as skins; não muda as suas skins salvas
GrappleStrike.exe -gs-uniforms -gs-shots C:\tmp\uni   # uniformes dos Corvos e dos Gatos, de frente e de costas, com números
GrappleStrike.exe -gs-menu -gs-music -gs-shots C:\tmp\mus   # menu com a música ligada: salva lobby_music.wav e mostra quanto tempo levou para gerar
GrappleStrike.exe -gs-arsenal -gs-shots C:\tmp\ars   # tela ARSENAL em português e inglês, trocando arma e skin
GrappleStrike.exe -gs-practice 0 -gs-inspect -gs-shots C:\tmp\insp   # inspecionar (F) em 4 armas e com skins, e cancelar ao mirar
GrappleStrike.exe -gs-host 8 -gs-web   # + -gs-join 127.0.0.1 -gs-web: a mesma conexão por WebSocket que o navegador usa
GrappleStrike.exe -gs-host 2      # hospeda e inicia quando o 2º jogador entra
GrappleStrike.exe -gs-join 127.0.0.1
GrappleStrike.exe -gs-steamhost 1  # inicializa a Steam, cria o lobby e sobe o host
```
O bot faz bhop, usa o arpão e atira, e registra linhas `AUTOTEST` no log.

## Observação: OneDrive
O projeto está dentro do OneDrive. A pasta `Library/` (gigante e regenerável) sincronizando pode travar o Unity. Recomendo **mover o projeto para fora do OneDrive** (ex.: `C:\Dev\GrappleStrike`) ou excluir `Library/`, `Temp/`, `Logs/` e `Builds/` da sincronização.
