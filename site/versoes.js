// Todas as versões, a mais nova primeiro. É o único lugar pra editar: a página inicial e a de versões leem daqui,
// o app mostra a entrada depois de atualizar (WhatsNew.cs), e o installer/release.ps1 só publica a versão que estiver no topo.
// O texto em inglês de cada versão fica em "en", no fim da entrada: vale pro site em inglês e pro app em inglês.
const sensoraVersions = [
  {
    v: "1.10.0", date: "30/12/2026",
    title: "Quanto de internet cada app gasta",
    why: "Pra saber quanto o PC baixou e enviou, e qual programa está puxando a internet.",
    changes: [
      "Em <b>Rede</b>, a parte nova <b>Consumo de internet</b> mostra o total de download e upload de hoje, dos últimos 7 ou dos últimos 30 dias.",
      "Clique em <b>Ver por app</b> pra saber quanto foi de cada programa.",
      "Escolha <b>Agora</b> pra ver a velocidade de cada app neste momento. Precisa do Sensora aberto como administrador.",
      "Já abre com dados, porque usa o histórico que o próprio Windows guarda. Só você vê: o Sensora não salva nem envia.",
    ],
    en: {
      title: "How much internet each app uses",
      why: "To know how much the PC downloaded and uploaded, and which program is using the internet.",
      changes: [
        "In <b>Network</b>, the new <b>Data usage</b> part shows the total download and upload for today, the last 7 days or the last 30 days.",
        "Click <b>See by app</b> to know how much each program used.",
        "Choose <b>Now</b> to see the speed of each app at this moment. Sensora has to be open as administrator.",
        "It has data from the start, because it uses the history Windows itself keeps. Only you see it: Sensora doesn't save it or send it.",
      ],
    },
  },
  {
    v: "1.9.3", date: "29/12/2026",
    title: "Inicia junto com o Windows",
    why: "Pra temperatura já estar na bandeja quando o PC liga, sem precisar lembrar de abrir o Sensora.",
    changes: [
      "<b>Iniciar com o Windows</b> agora vem ligado, também pra quem já usava o Sensora. Ele abre escondido na bandeja.",
      "Se não quiser, desligue em <b>Opções</b>. Ele não liga de novo sozinho.",
    ],
    en: {
      title: "Starts with Windows",
      why: "So the temperature is already in the tray when the PC starts, without having to remember to open Sensora.",
      changes: [
        "<b>Start with Windows</b> now comes turned on, also for people who already had Sensora. It opens hidden in the tray.",
        "If you don't want it, turn it off in <b>Options</b>. It won't turn itself back on.",
      ],
    },
  },
  {
    v: "1.9.2", date: "29/12/2026",
    title: "Sem a aba Programas",
    why: "Pra deixar o Sensora mais simples, só com o hardware, as temperaturas e os jogos.",
    changes: [
      "A aba <b>Programas</b> saiu.",
      "Pra ver o que está pesando no PC, abra o <b>Gerenciador de Tarefas</b> do Windows com Ctrl+Shift+Esc.",
    ],
    en: {
      title: "No more Programs tab",
      why: "To keep Sensora simpler, with just the hardware, the temperatures and the games.",
      changes: [
        "The <b>Programs</b> tab is gone.",
        "To see what is slowing the PC down, open the Windows <b>Task Manager</b> with Ctrl+Shift+Esc.",
      ],
    },
  },
  {
    v: "1.9.1", date: "29/12/2026",
    title: "Resumo da partida em jogos de tela cheia",
    why: "Em alguns jogos de tela cheia, sair só minimiza o jogo. Ele continua aberto, e o resumo não aparecia nem explicava por quê.",
    changes: [
      "Em <b>Partidas</b> aparece o jogo que está aberto e quanto tempo já foi medido, com o botão <b>Ver o resumo agora</b>.",
      "Jogo que fecha a janela mas continua rodando escondido agora conta como fechado.",
      "O resumo aparece a partir de 1 minuto de jogo. Antes eram 2.",
      "A notificação espera o jogo sair da tela cheia, pro Windows não esconder ela.",
      "Se o driver <b>PawnIO</b> for desinstalado, o Sensora percebe e instala de novo. Antes a temperatura do processador sumia sem aviso.",
    ],
    en: {
      title: "Game summary in full screen games",
      why: "In some full screen games, leaving only minimizes the game. It stays open, and the summary neither showed up nor said why.",
      changes: [
        "<b>Games</b> now shows the game that is open and how long it has been measured, with a <b>See the summary now</b> button.",
        "A game that closes its window but keeps running in the background now counts as closed.",
        "The summary shows up from 1 minute of playing. It used to be 2.",
        "The notification waits for the game to leave full screen, so Windows doesn't hide it.",
        "If the <b>PawnIO</b> driver gets uninstalled, Sensora notices and installs it again. Before, the CPU temperature went missing with no warning.",
      ],
    },
  },
  {
    v: "1.9.0", date: "23/12/2026",
    title: "Resumo da partida, programas e bateria",
    why: "Dava pra ver a temperatura na hora, mas não o que rolou durante o jogo nem qual programa estava pesando.",
    changes: [
      "<b>Resumo da partida</b>: quando você fecha o jogo, aparece o FPS médio, as piores quedas, a temperatura máxima e quanto tempo passou do limite. Dá pra copiar a imagem e colar no Discord. Fica em <b>Partidas</b>, só no seu PC, e dá pra desligar em <b>Opções</b>.",
      "<b>Programas</b>: quem mais usa o processador, a placa de vídeo e a memória agora, do lado da temperatura.",
      "<b>Ctrl + Shift + F10</b> liga e desliga o widget sem sair do jogo. Dá pra trocar o atalho no menu <b>Widget</b>.",
      "<b>Bateria</b>, nos notebooks: quanto ela ainda segura comparado com quando era nova e quanto o PC está gastando.",
    ],
    en: {
      title: "Game summary, programs and battery",
      why: "You could see the temperature right now, but not what happened during the game or which program was using the most.",
      changes: [
        "<b>Game summary</b>: when you close a game, you see its average FPS, the worst drops, the highest temperature and how long it was over the limit. Copy the picture and paste it on Discord. It stays in <b>Games</b>, only on your PC, and can be turned off in <b>Options</b>.",
        "<b>Programs</b>: what is using the CPU, the graphics card and the memory the most right now, next to the temperature.",
        "<b>Ctrl + Shift + F10</b> turns the widget on and off without leaving the game. You can change the shortcut in the <b>Widget</b> menu.",
        "<b>Battery</b>, on laptops: how much it still holds compared with when it was new, and how much power the PC is using.",
      ],
    },
  },
  {
    v: "1.8.0", date: "23/12/2026",
    title: "Sensora em inglês de ponta a ponta",
    why: "Quem usava o app em inglês ainda via as novidades, alguns valores e o site em português.",
    changes: [
      "As <b>novidades de cada versão</b> aparecem no idioma do app, e os links do menu Ajuda abrem o site no mesmo idioma.",
      "Em inglês, números e datas seguem o formato de lá (1.10 V, Dec 23, 2026), e as últimas palavras em português foram traduzidas.",
      "Quem instala pela primeira vez já abre no idioma do Windows: português ou, em qualquer outro, inglês. Dá pra trocar em <b>Opções</b>, Idioma.",
    ],
    en: {
      title: "Sensora in English, end to end",
      why: "People using the app in English still saw the news, a few values and the site in Portuguese.",
      changes: [
        "<b>What's new</b> now shows in the app's language, and the links in the Help menu open the site in the same language.",
        "In English, numbers and dates follow the local format (1.10 V, Dec 23, 2026), and the last words left in Portuguese are translated.",
        "A first install opens in the language of Windows: Portuguese or, for any other, English. You can change it in <b>Options</b>, Language.",
      ],
    },
  },
  {
    v: "1.7.3", date: "23/12/2026",
    title: "Novidades abrem no site",
    why: "O menu Ajuda levava pra lista de versões do GitHub, que não explica o que mudou.",
    changes: [
      "No menu <b>Ajuda</b>, <b>Novidades de cada versão</b> agora abre a página de versões do site.",
    ],
    en: {
      title: "What's new opens on the site",
      why: "The Help menu led to the version list on GitHub, which doesn't explain what changed.",
      changes: [
        "In the <b>Help</b> menu, <b>What's new in each version</b> now opens the versions page of the site.",
      ],
    },
  },
  {
    v: "1.7.2", date: "23/12/2026",
    title: "Tela de novidades continua aberta",
    why: "Quem clicava em “Ver todas as versões” ia pro site e, na volta, a janela tinha sumido.",
    changes: [
      "Clicar em <b>Ver todas as versões</b> abre o site e <b>não fecha mais</b> a tela de novidades. Pra fechar, clique em <b>Entendi</b>.",
    ],
    en: {
      title: "The what's new screen stays open",
      why: "Clicking “See all versions” opened the site and, on the way back, the window was gone.",
      changes: [
        "Clicking <b>See all versions</b> opens the site and <b>no longer closes</b> the what's new screen. To close it, click <b>Got it</b>.",
      ],
    },
  },
  {
    v: "1.7.1", date: "22/12/2026",
    title: "Widget legível em qualquer fundo",
    why: "Com o fundo transparente, o texto branco sumia em cima de uma janela ou cena clara.",
    changes: [
      "As letras e os números do widget ganharam um <b>contorno escuro</b>, no cartão e nas linhas do modo jogo.",
      "Ele aparece com o fundo <b>Quase transparente</b> ou <b>Transparente</b>. Nos fundos mais sólidos, nada muda.",
    ],
    en: {
      title: "A widget you can read on any background",
      why: "With a transparent background, the white text vanished over a bright window or scene.",
      changes: [
        "The widget's letters and numbers got a <b>dark outline</b>, on the card and on the game mode lines.",
        "It appears with the <b>Nearly transparent</b> or <b>Transparent</b> background. Nothing changes on the more solid ones.",
      ],
    },
  },
  {
    v: "1.7.0", date: "22/12/2026",
    title: "Modo jogo em linhas e tela de novidades",
    why: "Pra ocupar menos espaço em cima do jogo e pra você saber o que mudou depois de atualizar.",
    changes: [
      "O <b>modo jogo</b> do widget agora mostra linhas compactas: FPS, temperatura e uso de cada peça, sem o cartão em volta.",
      "Prefere como era? No menu <b>Widget</b>, em “Visual no modo jogo”, escolha <b>Cartão</b>.",
      "Depois de atualizar, o Sensora mostra <b>o que mudou</b>, uma vez só, quando você abre a janela.",
    ],
    en: {
      title: "Game mode in lines and a what's new screen",
      why: "To take up less space over the game, and so you know what changed after an update.",
      changes: [
        "The widget's <b>game mode</b> now shows compact lines: FPS, temperature and load of each part, without the card around them.",
        "Prefer the old look? In the <b>Widget</b> menu, under “Look in game mode”, choose <b>Card</b>.",
        "After an update, Sensora shows <b>what changed</b>, just once, when you open the window.",
      ],
    },
  },
  {
    v: "1.6.1", date: "22/12/2026",
    title: "Widget mais fácil de arrastar",
    why: "Com o fundo transparente, só dava pra mover o widget acertando as letras ou as barrinhas.",
    changes: [
      "Com o modo jogo desligado, dá pra arrastar o widget clicando em <b>qualquer ponto do cartão</b>, mesmo com o fundo transparente.",
      "Ao passar o mouse, o cartão <b>aparece com uma borda</b> e o cursor vira o de mover.",
      "No <b>modo jogo</b> nada muda: o mouse continua passando direto pro jogo.",
    ],
    en: {
      title: "A widget that's easier to drag",
      why: "With a transparent background, you could only move the widget by hitting the letters or the little bars.",
      changes: [
        "With game mode off, you can drag the widget from <b>anywhere on the card</b>, even with a transparent background.",
        "When you hover over it, the card <b>shows a border</b> and the cursor turns into the move one.",
        "Nothing changes in <b>game mode</b>: the mouse still goes straight through to the game.",
      ],
    },
  },
  {
    v: "1.6.0", date: "22/12/2026",
    title: "FPS no widget",
    why: "Pra ver o FPS junto com as temperaturas, sem abrir outro programa.",
    changes: [
      "O widget agora mostra o <b>FPS do jogo</b> que está na frente. Pra ligar: menu <b>Widget</b>, em “O que mostrar”.",
      "A cor acompanha o valor: <b>verde</b> a partir de 60, <b>laranja</b> a partir de 30 e <b>vermelho</b> abaixo disso.",
      "O número vem do próprio Windows: <b>nada é injetado no jogo</b>. A medição só roda enquanto o widget mostra o FPS, e precisa do Sensora aberto como administrador.",
      "Corrigido: desde a 1.4.6, <b>trocar entre o tema claro e o escuro</b> mostrava uma mensagem de erro.",
    ],
    en: {
      title: "FPS in the widget",
      why: "To see the FPS next to the temperatures, without opening another program.",
      changes: [
        "The widget now shows the <b>FPS of the game</b> in front. To turn it on: <b>Widget</b> menu, under “What to show”.",
        "The color follows the value: <b>green</b> from 60, <b>orange</b> from 30 and <b>red</b> below that.",
        "The number comes from Windows itself: <b>nothing is injected into the game</b>. It is only measured while the widget shows the FPS, and Sensora must be running as administrator.",
        "Fixed: since 1.4.6, <b>switching between the light and dark themes</b> showed an error message.",
      ],
    },
  },
  {
    v: "1.5.1", date: "22/12/2026",
    title: "Tempo ligado certo e sem aviso ao abrir",
    why: "O tempo ligado contava dias em que o PC estava desligado, e a pergunta sobre a contagem de uso poluía a tela.",
    changes: [
      "O <b>“Ligado há”</b> agora conta desde a última vez que você ligou o PC. Antes, com a Inicialização Rápida do Windows, desligar não zerava o tempo.",
      "O app <b>não mostra mais a pergunta</b> da contagem anônima. Ela agora <b>vem ligada</b>; quem já tinha recusado continua fora.",
      "Pra desligar: <b>Opções</b>, “Contar este PC, sem me identificar”.",
      "O que é enviado está explicado em <a href='privacidade.html'>Privacidade</a>, que também abre pelo menu <b>Ajuda</b>.",
    ],
    en: {
      title: "Correct uptime and no question at startup",
      why: "The uptime counted days when the PC was off, and the question about the usage count got in the way.",
      changes: [
        "<b>“Up for”</b> now counts from the last time you turned the PC on. Before, with Windows Fast Startup, shutting down didn't reset it.",
        "The app <b>no longer asks</b> about the anonymous count. It is now <b>on by default</b>; anyone who had said no stays out.",
        "To turn it off: <b>Options</b>, “Count this PC, without identifying me”.",
        "What is sent is explained in <a href='privacy.html'>Privacy</a>, which also opens from the <b>Help</b> menu.",
      ],
    },
  },
  {
    v: "1.5.0", date: "22/12/2026",
    title: "Contagem anônima de uso",
    why: "Pra saber quantos PCs estão usando o Sensora, sem identificar ninguém.",
    changes: [
      "O app <b>pergunta uma vez</b> se pode contar o PC. Se você não aceitar, nada é enviado.",
      "Com o seu sim, ele envia só a versão, um código sorteado que muda cada vez que o app abre e se é o primeiro uso do dia e do mês. Nome, peças e temperaturas <b>não são enviados</b>.",
      "Dá pra ligar ou desligar quando quiser em <b>Opções</b>, em “Contar este PC, sem me identificar”.",
    ],
    en: {
      title: "Anonymous usage count",
      why: "To know how many PCs are using Sensora, without identifying anyone.",
      changes: [
        "The app <b>asks once</b> if it may count the PC. If you don't accept, nothing is sent.",
        "If you say yes, it sends only the version, a random code that changes every time the app opens and whether it is the first use of the day and month. Name, parts and temperatures <b>are not sent</b>.",
        "You can turn it on or off at any time in <b>Options</b>, under “Count this PC, without identifying me”.",
      ],
    },
  },
  {
    v: "1.4.6", date: "21/12/2026",
    title: "Tema claro mais suave",
    why: "No tema claro a janela era quase toda branca e cansava a vista.",
    changes: [
      "O fundo da janela ficou cinza suave e o painel de informações um pouco mais claro, pra continuar se destacando.",
      "A temperatura normal agora aparece em <b>dourado escuro</b>, legível no fundo claro. Os números do teste de velocidade também.",
      "O tema escuro não mudou.",
    ],
    en: {
      title: "A softer light theme",
      why: "In the light theme the window was almost all white and tired the eyes.",
      changes: [
        "The window background is now a soft gray and the information panel a little lighter, so it still stands out.",
        "Normal temperatures now show in <b>dark gold</b>, readable on the light background. So do the speed test numbers.",
        "The dark theme hasn't changed.",
      ],
    },
  },
  {
    v: "1.4.5", date: "18/12/2026",
    title: "Driver de temperatura instalado sozinho",
    why: "Em PCs sem o driver PawnIO, a temperatura do processador e da placa-mãe só aparecia depois de clicar em \"Instalar driver\".",
    changes: [
      "Ao abrir, o Sensora instala o <b>PawnIO</b> sozinho se ele faltar, sem janela e sem aviso extra do Windows.",
      "As temperaturas já aparecem na primeira abertura, sem precisar reabrir o app.",
      "Se a instalação falhar, o aviso com o botão <b>Instalar driver</b> continua aparecendo.",
    ],
    en: {
      title: "The temperature driver installs by itself",
      why: "On PCs without the PawnIO driver, the CPU and motherboard temperatures only appeared after clicking \"Install driver\".",
      changes: [
        "When it opens, Sensora installs <b>PawnIO</b> by itself if it is missing, with no window and no extra Windows prompt.",
        "The temperatures show the first time you open it, with no need to reopen the app.",
        "If the install fails, the warning with the <b>Install driver</b> button still appears.",
      ],
    },
  },
  {
    v: "1.4.4", date: "17/12/2026",
    title: "Submenus abrem sem deslizar",
    why: "Submenus como Temperatura e Tema ainda desciam com uma animação curta, que parecia travada.",
    changes: [
      "Os submenus do menu de cima (Temperatura, Tema, Idioma, Fundo…) agora aparecem direto no lugar, sem descer.",
    ],
    en: {
      title: "Submenus open without sliding",
      why: "Submenus such as Temperature and Theme still slid down with a short animation that felt stuck.",
      changes: [
        "The submenus of the top menu (Temperature, Theme, Language, Background…) now appear in place, without sliding.",
      ],
    },
  },
  {
    v: "1.4.3", date: "17/12/2026",
    title: "Resumo leva pra página da peça",
    why: "Pra chegar nos detalhes de uma peça era preciso procurá-la no menu lateral.",
    changes: [
      "No <b>Resumo</b>, clicar no nome de uma seção (Placa-mãe, Processador, Armazenamento…) ou em uma das linhas dela abre a página dessa peça.",
      "Os títulos ficam sublinhados ao passar o mouse, como um link.",
    ],
    en: {
      title: "The Summary leads to each part's page",
      why: "To reach a part's details you had to look for it in the side menu.",
      changes: [
        "In the <b>Summary</b>, clicking a section's name (Motherboard, CPU, Storage…) or one of its lines opens that part's page.",
        "Titles are underlined when you hover over them, like a link.",
      ],
    },
  },
  {
    v: "1.4.2", date: "17/12/2026",
    title: "Menu Widget continua aberto",
    why: "Pra escolher várias coisas do widget era preciso abrir o menu de novo a cada clique.",
    changes: [
      "No menu <b>Widget</b>, marcar ou desmarcar um item não fecha mais o menu: dá pra escolher tudo de uma vez.",
    ],
    en: {
      title: "The Widget menu stays open",
      why: "To choose several things for the widget you had to open the menu again after each click.",
      changes: [
        "In the <b>Widget</b> menu, checking or unchecking an item no longer closes it: you can choose everything in one go.",
      ],
    },
  },
  {
    v: "1.4.1", date: "17/12/2026",
    title: "Mais leve na memória",
    why: "O Sensora usava cerca de 115 MB de memória própria. Não atrapalhava, mas dava pra ser mais leve.",
    changes: [
      "As telas são desenhadas pelo processador, não pela placa de vídeo: o driver de vídeo não é mais carregado dentro do Sensora e a placa fica toda pro jogo.",
      "Menos memória reservada pelo .NET.",
      "Quando a janela vai pra bandeja, o Sensora devolve ao Windows a memória que não está usando.",
      "No teste: memória própria de ~114 MB para ~83 MB, e na bandeja ocupa cerca de 30 MB da RAM.",
    ],
    en: {
      title: "Lighter on memory",
      why: "Sensora used about 115 MB of its own memory. It wasn't a problem, but it could be lighter.",
      changes: [
        "The screens are drawn by the CPU, not the graphics card: the video driver is no longer loaded inside Sensora, and the card is all yours for the game.",
        "Less memory reserved by .NET.",
        "When the window goes to the tray, Sensora gives back to Windows the memory it isn't using.",
        "In our test: own memory from ~114 MB to ~83 MB, and about 30 MB of RAM in the tray.",
      ],
    },
  },
  {
    v: "1.4.0", date: "17/12/2026",
    title: "Histórico, alerta de temperatura e modo jogo",
    why: "Pra ver como o PC esquentou durante uma partida inteira, ser avisado quando passar do ponto e deixar o widget por cima do jogo sem atrapalhar.",
    changes: [
      "Nova página <b>Histórico</b>: gráfico das temperaturas ou do uso nos últimos 10 minutos a 12 horas, com mínimo, média e máximo de cada peça.",
      "<b>Alerta de temperatura</b> (Opções → Alerta de temperatura): uma notificação quando o processador ou a placa de vídeo passa do limite escolhido (80, 85, 90 ou 95 °C). Vem ligado em 90 °C e avisa no máximo uma vez a cada 10 minutos.",
      "<b>Modo jogo</b> no widget: fundo transparente, texto branco com contorno e o mouse passa direto pro jogo, como o overlay do Discord. Liga e desliga pelo menu Widget ou pelo ícone da bandeja.",
      "Widget → <b>Fundo</b>: sólido, meio transparente, quase transparente ou transparente.",
    ],
    en: {
      title: "History, temperature alert and game mode",
      why: "To see how hot the PC got during a whole match, be warned when it goes too far and keep the widget over the game without getting in the way.",
      changes: [
        "New <b>History</b> page: a graph of the temperatures or the usage over the last 10 minutes to 12 hours, with the minimum, average and maximum of each part.",
        "<b>Temperature alert</b> (Options → Temperature alert): a notification when the CPU or the graphics card goes over the limit you chose (80, 85, 90 or 95 °C). It is on at 90 °C by default and warns at most once every 10 minutes.",
        "<b>Game mode</b> in the widget: transparent background, white outlined text, and the mouse goes straight through to the game, like Discord's overlay. Turn it on and off from the Widget menu or the tray icon.",
        "Widget → <b>Background</b>: solid, half transparent, nearly transparent or transparent.",
      ],
    },
  },
  {
    v: "1.3.4", date: "17/12/2026",
    title: "S da bandeja em faixas",
    why: "O S ficava todo laranja quando a temperatura passava de 50 °C.",
    changes: [
      "O S da bandeja enche como o logo: <b>verde</b> na parte de baixo, <b>laranja</b> no meio e <b>vermelho</b> em cima. O laranja só aparece a partir de 50 °C e o vermelho a partir de 80 °C.",
      "Os submenus (Temperatura, Tema, Idioma…) também abrem na hora, sem animação.",
    ],
    en: {
      title: "The tray S in bands",
      why: "The S turned all orange when the temperature went over 50 °C.",
      changes: [
        "The tray S fills up like the logo: <b>green</b> at the bottom, <b>orange</b> in the middle and <b>red</b> at the top. Orange only appears from 50 °C and red from 80 °C.",
        "The submenus (Temperature, Theme, Language…) also open right away, without animation.",
      ],
    },
  },
  {
    v: "1.3.3", date: "17/12/2026",
    title: "Menu do topo mais rápido",
    why: "Os menus Arquivo, Opções, Widget e Ajuda demoravam um pouco pra abrir.",
    changes: [
      "Os menus abrem na hora, sem a animação de fade.",
      "O app não consulta mais o Agendador de Tarefas do Windows a cada abertura do menu Opções. Agora consulta uma vez, em segundo plano, quando o app abre.",
    ],
    en: {
      title: "A faster top menu",
      why: "The File, Options, Widget and Help menus took a moment to open.",
      changes: [
        "The menus open right away, without the fade animation.",
        "The app no longer asks the Windows Task Scheduler every time the Options menu opens. It now asks once, in the background, when the app starts.",
      ],
    },
  },
  {
    v: "1.3.2", date: "17/12/2026",
    title: "Barra de atualização de verdade",
    why: "A barra parava em 70% e depois pulava direto pro fim, porque a biblioteca de atualização só informa o andamento do download.",
    changes: [
      "O download agora vai de <b>0 a 100%</b> e mostra quantos MB já foram baixados.",
      "Depois aparece <b>“Preparando a atualização…”</b> com a barra em movimento, enquanto a nova versão é montada.",
    ],
    en: {
      title: "A real update progress bar",
      why: "The bar stopped at 70% and then jumped to the end, because the update library only reports the progress of the download.",
      changes: [
        "The download now goes from <b>0 to 100%</b> and shows how many MB have been downloaded.",
        "Then <b>“Preparing the update…”</b> appears with a moving bar while the new version is put together.",
      ],
    },
  },
  {
    v: "1.3.1", date: "17/12/2026",
    title: "Menu no topo, como no Speccy",
    why: "A página de Opções no menu lateral misturava configurações com as peças do PC.",
    changes: [
      "As opções saíram do menu lateral e foram para uma <b>barra de menu no topo</b>: Arquivo, Opções, Widget e Ajuda.",
      "<b>Arquivo</b>: copiar ou salvar as informações do PC (Ctrl+Shift+C e Ctrl+S), fechar a janela ou sair.",
      "<b>Opções</b>: temperatura, tema, idioma, intervalo das leituras e iniciar com o Windows.",
      "<b>Widget</b>: mostrar, deixar por cima das janelas e escolher o que aparece.",
      "<b>Ajuda</b>: procurar atualizações, novidades de cada versão, código no GitHub e sobre o Sensora.",
    ],
    en: {
      title: "A menu at the top, like Speccy",
      why: "The Options page in the side menu mixed settings with the PC's parts.",
      changes: [
        "The options left the side menu for a <b>menu bar at the top</b>: File, Options, Widget and Help.",
        "<b>File</b>: copy or save the PC information (Ctrl+Shift+C and Ctrl+S), close the window or exit.",
        "<b>Options</b>: temperature, theme, language, how often readings refresh and start with Windows.",
        "<b>Widget</b>: show it, keep it on top of other windows and choose what appears.",
        "<b>Help</b>: check for updates, what's new in each version, source code on GitHub and about Sensora.",
      ],
    },
  },
  {
    v: "1.3.0", date: "17/12/2026",
    title: "Opções, widget e visual do Speccy",
    why: "Pra deixar o Sensora do seu jeito, ver as temperaturas sem abrir a janela e ler tudo mais rápido, como no Speccy.",
    changes: [
      "Nova página <b>Opções</b>: temperatura em Celsius ou Fahrenheit, português ou inglês, tema claro ou escuro, intervalo de leitura e <b>iniciar com o Windows</b> (abre escondido na bandeja, sem pedir permissão toda vez).",
      "<b>Widget</b>: uma janelinha no canto da tela com as temperaturas e o uso do processador, da placa de vídeo e da memória. Você escolhe o que aparece, arrasta pra onde quiser e pode deixar por cima das outras janelas.",
      "<b>Copiar ou salvar</b> todas as informações do PC em texto, pra mandar num fórum, no Discord ou pra assistência técnica.",
      "O ícone da bandeja agora é o <b>S do Sensora enchendo</b> com a temperatura média do processador e da placa de vídeo: verde abaixo de 50 °C, laranja a partir de 50 e vermelho a partir de 80.",
      "Visual mais compacto, como o Speccy: texto e ícones menores e menu em azul claro. No Resumo, os discos ficam juntos em Armazenamento e o monitor aparece com a placa de vídeo.",
      "Abrir o Sensora de novo, com ele já aberto na bandeja, só mostra a janela que já existe.",
    ],
    en: {
      title: "Options, widget and the Speccy look",
      why: "To set Sensora up your way, see the temperatures without opening the window and read everything faster, like in Speccy.",
      changes: [
        "New <b>Options</b> page: temperature in Celsius or Fahrenheit, Portuguese or English, light or dark theme, refresh interval and <b>start with Windows</b> (opens hidden in the tray, without asking for permission every time).",
        "<b>Widget</b>: a small window in a corner of the screen with the temperatures and the CPU, graphics card and memory usage. You choose what appears, drag it anywhere and can keep it on top of other windows.",
        "<b>Copy or save</b> all the PC information as text, to send to a forum, Discord or a repair shop.",
        "The tray icon is now the <b>Sensora S filling up</b> with the average temperature of the CPU and graphics card: green below 50 °C, orange from 50 and red from 80.",
        "A more compact look, like Speccy: smaller text and icons and a light blue menu. In the Summary, the disks are grouped under Storage and the monitor appears with the graphics card.",
        "Opening Sensora again while it is already in the tray just shows the window that is already there.",
      ],
    },
  },
  {
    v: "1.2.2", date: "17/12/2026",
    title: "Ícone de placa-mãe moderna",
    why: "O ícone da 1.2.1 mostrava uma placa-mãe antiga.",
    changes: [
      "Placa-mãe com um <b>ícone novo, desenhado para o Sensora</b>: placa escura, soquete com dissipador, quatro slots de memória, slot de placa de vídeo e M.2.",
    ],
    en: {
      title: "A modern motherboard icon",
      why: "The icon in 1.2.1 showed an old motherboard.",
      changes: [
        "Motherboard with a <b>new icon, drawn for Sensora</b>: dark board, socket with heatsink, four memory slots, graphics card slot and M.2.",
      ],
    },
  },
  {
    v: "1.2.1", date: "17/12/2026",
    title: "Ícones da placa-mãe e do processador",
    why: "A placa-mãe estava com o desenho de um chip, que é o processador.",
    changes: [
      "Placa-mãe com <b>ícone de placa-mãe</b> de verdade.",
      "O ícone do chip passou para o <b>Processador</b>.",
    ],
    en: {
      title: "Motherboard and CPU icons",
      why: "The motherboard had a picture of a chip, which is the CPU.",
      changes: [
        "Motherboard with a real <b>motherboard icon</b>.",
        "The chip icon moved to the <b>CPU</b>.",
      ],
    },
  },
  {
    v: "1.2.0", date: "17/12/2026",
    title: "Procurar atualizações na hora",
    why: "Antes o Sensora só procurava versão nova ao abrir e a cada 4 horas, então era preciso fechar e abrir o app.",
    changes: [
      "<b>Procurar atualizações</b> embaixo do número da versão, no menu lateral. Ele avisa se você já está na mais recente ou mostra o botão de baixar.",
      "A mesma opção no menu do ícone da bandeja (botão direito).",
    ],
    en: {
      title: "Check for updates right away",
      why: "Sensora only looked for a new version when it opened and every 4 hours, so you had to close and reopen the app.",
      changes: [
        "<b>Check for updates</b> under the version number, in the side menu. It tells you if you already have the latest one or shows the download button.",
        "The same option in the tray icon's menu (right-click).",
      ],
    },
  },
  {
    v: "1.1.0", date: "17/12/2026",
    title: "Temperatura na bandeja e saúde dos discos",
    why: "Pra acompanhar a temperatura sem deixar a janela aberta, e saber se um SSD ou HD está chegando ao fim da vida.",
    changes: [
      "<b>Ícone na bandeja do Windows</b> com a temperatura do processador, na cor do app. Passe o mouse para ver também a da placa de vídeo.",
      "Fechar a janela agora deixa o Sensora na bandeja. Para fechar de vez, clique com o botão direito no ícone e escolha <b>Sair</b>.",
      "<b>Saúde dos discos</b> em Armazenamento: vida útil restante do SSD, tempo ligado, vezes ligado, temperatura máxima registrada e erros não corrigidos.",
      "O Resumo mostra se cada disco está com a saúde boa.",
    ],
    en: {
      title: "Temperature in the tray and disk health",
      why: "To follow the temperature without keeping the window open, and to know if an SSD or hard drive is near the end of its life.",
      changes: [
        "<b>Icon in the Windows tray</b> with the CPU temperature, in the app's color. Hover over it to see the graphics card's too.",
        "Closing the window now leaves Sensora in the tray. To close it for good, right-click the icon and choose <b>Exit</b>.",
        "<b>Disk health</b> in Storage: SSD life left, power-on time, power cycles, highest recorded temperature and uncorrected errors.",
        "The Summary shows if each disk is healthy.",
      ],
    },
  },
  {
    v: "1.0.5", date: "17/12/2026",
    title: "Gráfico de temperatura",
    why: "Pra ver se uma peça está esquentando aos poucos ou se a temperatura já estabilizou, não só o valor de agora.",
    changes: [
      "<b>Clique no medidor</b> ao lado de qualquer temperatura e abre um gráfico logo embaixo, como no Speccy: uma barra alta com o valor atual e a linha dos últimos minutos numa grade verde.",
      "O gráfico mostra a <b>mínima, a média e a máxima</b> do período e guarda até 10 minutos de histórico desde que o app abriu.",
      "A cor acompanha a temperatura: verde normal, âmbar quente, vermelho acima do limite.",
    ],
    en: {
      title: "Temperature graph",
      why: "To see if a part is slowly heating up or if its temperature has settled, not just the current value.",
      changes: [
        "<b>Click the meter</b> next to any temperature and a graph opens right below it, like in Speccy: a tall bar with the current value and the line of the last minutes on a green grid.",
        "The graph shows the <b>minimum, average and maximum</b> of the period and keeps up to 10 minutes of history since the app opened.",
        "The color follows the temperature: green for normal, amber for warm, red above the limit.",
      ],
    },
  },
  {
    v: "1.0.4", date: "16/12/2026",
    title: "Periféricos de verdade e teste de velocidade",
    why: "O Windows lista cada função de um aparelho como se fosse um teclado separado, então apareciam quatro teclados num PC com um só.",
    changes: [
      "<b>Periféricos agrupados por aparelho:</b> teclado, mouse e receptores sem fio aparecem uma vez só, com o nome que o próprio aparelho informa, o fabricante, o tipo de conexão e as funções (por exemplo, mouse com botões de macro).",
      "Controles de luz RGB e outros dispositivos USB aparecem separados, em “Outros dispositivos USB”.",
      "<b>Teste de velocidade</b> na página Rede: download, upload e latência com um clique, usando os servidores da Cloudflare.",
    ],
    en: {
      title: "Real peripherals and a speed test",
      why: "Windows lists each function of a device as if it were a separate keyboard, so a PC with one keyboard showed four.",
      changes: [
        "<b>Peripherals grouped by device:</b> keyboard, mouse and wireless receivers appear only once, with the name the device itself reports, the manufacturer, the connection type and the functions (for example, a mouse with macro buttons).",
        "RGB lighting controllers and other USB devices appear separately, under “Other USB devices”.",
        "<b>Speed test</b> on the Network page: download, upload and latency with one click, using Cloudflare's servers.",
      ],
    },
  },
  {
    v: "1.0.3", date: "16/12/2026",
    title: "Mais seções e abertura corrigida",
    why: "Pra cobrir o resto do PC, como os monitores clássicos, e porque o S da abertura ficava na tela junto com o app.",
    changes: [
      "Novas páginas: <b>Unidades ópticas, Áudio, Periféricos e Rede</b>, também listadas no fim do Resumo.",
      "A tela de abertura agora some antes de a janela principal aparecer.",
      "Menu lateral mais compacto, pra caber tudo sem rolar.",
    ],
    en: {
      title: "More sections and a fixed opening screen",
      why: "To cover the rest of the PC, like the classic monitoring programs do, and because the opening S stayed on screen together with the app.",
      changes: [
        "New pages: <b>Optical Drives, Audio, Peripherals and Network</b>, also listed at the end of the Summary.",
        "The opening screen now goes away before the main window appears.",
        "A more compact side menu, so everything fits without scrolling.",
      ],
    },
  },
  {
    v: "1.0.2", date: "16/12/2026",
    title: "Nova tela de abertura",
    why: "A leitura dos sensores leva alguns segundos ao abrir, e antes isso era uma tela parada.",
    changes: [
      "Enquanto os sensores carregam, aparece o <b>S do Sensora se enchendo</b> de baixo pra cima, como um termômetro, na mesma linha visual do instalador.",
    ],
    en: {
      title: "New opening screen",
      why: "Reading the sensors takes a few seconds at startup, and before that was a still screen.",
      changes: [
        "While the sensors load, the <b>Sensora S fills up</b> from bottom to top, like a thermometer, in the same style as the installer.",
      ],
    },
  },
  {
    v: "1.0.1", date: "16/12/2026",
    title: "Visual mais próximo do Speccy",
    why: "Pra ler as temperaturas de relance e navegar melhor nas páginas com muita informação.",
    changes: [
      "Número da temperatura em <b>dourado</b> e medidor quadradinho em verde.",
      "<b>Grupos que abrem e fecham</b> nas páginas de cada peça; os mais longos já começam fechados.",
      "A memória mostra <b>todos os slots</b>, inclusive os vazios.",
    ],
    en: {
      title: "A look closer to Speccy",
      why: "To read the temperatures at a glance and get around more easily on pages with a lot of information.",
      changes: [
        "Temperature number in <b>gold</b> and a small square meter in green.",
        "<b>Groups that open and close</b> on each part's page; the longest ones start closed.",
        "Memory shows <b>all the slots</b>, including the empty ones.",
      ],
    },
  },
  {
    v: "1.0.0", date: "16/12/2026",
    title: "Primeira versão",
    why: "Pra ver hardware e temperaturas no Windows 11 sem desligar a Integridade da Memória, o que muitos programas antigos exigem.",
    changes: [
      "Resumo do PC e uma página para cada peça: Sistema, Processador, Memória, Placa-mãe, Placa de vídeo e Armazenamento.",
      "Temperaturas ao vivo com medidor, usando o driver PawnIO, que já vem no instalador.",
      "Atualizações pelo botão “Baixar atualização”, só quando você quiser.",
    ],
    en: {
      title: "First version",
      why: "To see hardware and temperatures on Windows 11 without turning off Memory Integrity, which many older programs require.",
      changes: [
        "A summary of the PC and a page for each part: Operating System, CPU, Memory, Motherboard, Graphics and Storage.",
        "Live temperatures with a meter, using the PawnIO driver, which comes with the installer.",
        "Updates from the “Download update” button, only when you want.",
      ],
    },
  },
];
