// Todas as versões, a mais nova primeiro. É o único lugar pra editar: a página inicial e a de versões leem daqui,
// o app mostra a entrada depois de atualizar (WhatsNew.cs), e o installer/release.ps1 só publica a versão que estiver no topo.
const sensoraVersions = [
  {
    v: "1.7.3", date: "23/12/2026",
    title: "Novidades abrem no site",
    why: "O menu Ajuda levava pra lista de versões do GitHub, que não explica o que mudou.",
    changes: [
      "No menu <b>Ajuda</b>, <b>Novidades de cada versão</b> agora abre a página de versões do site.",
    ],
  },
  {
    v: "1.7.2", date: "23/12/2026",
    title: "Tela de novidades continua aberta",
    why: "Quem clicava em “Ver todas as versões” ia pro site e, na volta, a janela tinha sumido.",
    changes: [
      "Clicar em <b>Ver todas as versões</b> abre o site e <b>não fecha mais</b> a tela de novidades. Pra fechar, clique em <b>Entendi</b>.",
    ],
  },
  {
    v: "1.7.1", date: "22/12/2026",
    title: "Widget legível em qualquer fundo",
    why: "Com o fundo transparente, o texto branco sumia em cima de uma janela ou cena clara.",
    changes: [
      "As letras e os números do widget ganharam um <b>contorno escuro</b>, no cartão e nas linhas do modo jogo.",
      "Ele aparece com o fundo <b>Quase transparente</b> ou <b>Transparente</b>. Nos fundos mais sólidos, nada muda.",
    ],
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
  },
  {
    v: "1.4.4", date: "17/12/2026",
    title: "Submenus abrem sem deslizar",
    why: "Submenus como Temperatura e Tema ainda desciam com uma animação curta, que parecia travada.",
    changes: [
      "Os submenus do menu de cima (Temperatura, Tema, Idioma, Fundo…) agora aparecem direto no lugar, sem descer.",
    ],
  },
  {
    v: "1.4.3", date: "17/12/2026",
    title: "Resumo leva pra página da peça",
    why: "Pra chegar nos detalhes de uma peça era preciso procurá-la no menu lateral.",
    changes: [
      "No <b>Resumo</b>, clicar no nome de uma seção (Placa-mãe, Processador, Armazenamento…) ou em uma das linhas dela abre a página dessa peça.",
      "Os títulos ficam sublinhados ao passar o mouse, como um link.",
    ],
  },
  {
    v: "1.4.2", date: "17/12/2026",
    title: "Menu Widget continua aberto",
    why: "Pra escolher várias coisas do widget era preciso abrir o menu de novo a cada clique.",
    changes: [
      "No menu <b>Widget</b>, marcar ou desmarcar um item não fecha mais o menu: dá pra escolher tudo de uma vez.",
    ],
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
  },
  {
    v: "1.3.4", date: "17/12/2026",
    title: "S da bandeja em faixas",
    why: "O S ficava todo laranja quando a temperatura passava de 50 °C.",
    changes: [
      "O S da bandeja enche como o logo: <b>verde</b> na parte de baixo, <b>laranja</b> no meio e <b>vermelho</b> em cima. O laranja só aparece a partir de 50 °C e o vermelho a partir de 80 °C.",
      "Os submenus (Temperatura, Tema, Idioma…) também abrem na hora, sem animação.",
    ],
  },
  {
    v: "1.3.3", date: "17/12/2026",
    title: "Menu do topo mais rápido",
    why: "Os menus Arquivo, Opções, Widget e Ajuda demoravam um pouco pra abrir.",
    changes: [
      "Os menus abrem na hora, sem a animação de fade.",
      "O app não consulta mais o Agendador de Tarefas do Windows a cada abertura do menu Opções. Agora consulta uma vez, em segundo plano, quando o app abre.",
    ],
  },
  {
    v: "1.3.2", date: "17/12/2026",
    title: "Barra de atualização de verdade",
    why: "A barra parava em 70% e depois pulava direto pro fim, porque a biblioteca de atualização só informa o andamento do download.",
    changes: [
      "O download agora vai de <b>0 a 100%</b> e mostra quantos MB já foram baixados.",
      "Depois aparece <b>“Preparando a atualização…”</b> com a barra em movimento, enquanto a nova versão é montada.",
    ],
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
  },
  {
    v: "1.2.2", date: "17/12/2026",
    title: "Ícone de placa-mãe moderna",
    why: "O ícone da 1.2.1 mostrava uma placa-mãe antiga.",
    changes: [
      "Placa-mãe com um <b>ícone novo, desenhado para o Sensora</b>: placa escura, soquete com dissipador, quatro slots de memória, slot de placa de vídeo e M.2.",
    ],
  },
  {
    v: "1.2.1", date: "17/12/2026",
    title: "Ícones da placa-mãe e do processador",
    why: "A placa-mãe estava com o desenho de um chip, que é o processador.",
    changes: [
      "Placa-mãe com <b>ícone de placa-mãe</b> de verdade.",
      "O ícone do chip passou para o <b>Processador</b>.",
    ],
  },
  {
    v: "1.2.0", date: "17/12/2026",
    title: "Procurar atualizações na hora",
    why: "Antes o Sensora só procurava versão nova ao abrir e a cada 4 horas, então era preciso fechar e abrir o app.",
    changes: [
      "<b>Procurar atualizações</b> embaixo do número da versão, no menu lateral. Ele avisa se você já está na mais recente ou mostra o botão de baixar.",
      "A mesma opção no menu do ícone da bandeja (botão direito).",
    ],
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
  },
  {
    v: "1.0.2", date: "16/12/2026",
    title: "Nova tela de abertura",
    why: "A leitura dos sensores leva alguns segundos ao abrir, e antes isso era uma tela parada.",
    changes: [
      "Enquanto os sensores carregam, aparece o <b>S do Sensora se enchendo</b> de baixo pra cima, como um termômetro, na mesma linha visual do instalador.",
    ],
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
  },
];
