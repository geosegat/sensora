// O inglês dos textos feitos em JavaScript: português → inglês, com os mesmos termos do app (MonitorSensores/L.cs).
// O que não está aqui aparece como está, e serve pra nomes e números iguais nos dois idiomas.
const sensoraWords = {
  // páginas do site
  "versoes.html": "versions.html", "privacidade.html": "privacy.html",

  // páginas e seções
  "Resumo": "Summary", "Sistema": "Operating System", "Sistema operacional": "Operating System", "Processador": "CPU",
  "Memória": "Memory", "Memória RAM": "RAM", "Placa-mãe": "Motherboard", "Placa de vídeo": "Graphics", "Armazenamento": "Storage",
  "Unidades ópticas": "Optical Drives", "Áudio": "Audio", "Periféricos": "Peripherals", "Rede": "Network", "Histórico": "History",
  "Geral": "General", "Frequência": "Frequency", "Memória do sistema": "System memory", "Segurança": "Security",
  "Instruções suportadas": "Instructions", "Conjuntos": "Sets", "Slots PCI Express": "PCI Express slots",
  "Dispositivos da placa": "Onboard devices", "Partições": "Partitions", "Saídas e entradas": "Outputs and inputs", "Impressoras": "Printers",
  "Mouse Gamer USB": "USB Gaming Mouse", "Teclado mecânico USB": "USB Mechanical Keyboard",
  "Slot 1 · ChannelA-DIMM1 · vazio": "Slot 1 · ChannelA-DIMM1 · empty", "Slot 3 · ChannelB-DIMM1 · vazio": "Slot 3 · ChannelB-DIMM1 · empty",

  // rótulos
  "Edição": "Edition", "Versão": "Version", "Arquitetura": "Architecture", "Idioma": "Language", "Ligado desde": "Up since",
  "Pasta do Windows": "Windows folder", "Memória física": "Physical memory", "Memória virtual": "Virtual memory",
  "Modo de inicialização": "Boot mode", "Integridade da memória": "Memory integrity", "Antivírus": "Antivirus", "Modelo": "Model",
  "Fabricante": "Manufacturer", "Núcleos": "Cores", "Virtualização": "Virtualization", "Frequência base": "Base clock",
  "Cache L1 (total)": "L1 cache (total)", "Cache L2 (total)": "L2 cache (total)", "Cache L3": "L3 cache",
  "Slots na placa": "Slots on board", "Slots ocupados": "Slots used", "Slots livres": "Free slots", "Máximo suportado": "Maximum supported",
  "Tipo": "Type", "Tamanho": "Size", "Tamanho total": "Total size", "Canais": "Channels", "Velocidade efetiva": "Effective speed",
  "Estado": "Status", "Velocidade": "Speed", "Voltagem": "Voltage", "Formato": "Form factor", "Revisão": "Revision", "Data": "Date",
  "Versão SMBIOS": "SMBIOS version", "Memória de vídeo": "Video memory", "Resolução atual": "Current resolution",
  "Taxa de atualização": "Refresh rate", "Profundidade de cor": "Color depth", "Fabricante (código)": "Manufacturer (ID)",
  "Fabricado em": "Manufactured", "Capacidade": "Capacity", "Conexão": "Connection", "Saúde (Windows)": "Health (Windows)",
  "Vida útil restante": "Life left", "Tempo ligado": "Power-on time", "Vezes ligado": "Power cycles",
  "Erros não corrigidos": "Uncorrected errors", "Rotação": "Spindle speed", "Letra": "Letter", "Disco inserido": "Disc inserted",
  "Funções": "Functions", "Máscara": "Subnet mask", "D: (Jogos)": "D: (Games)", "Fone de ouvido": "Headphones",
  "Alto-falantes (Realtek High Definition Audio)": "Speakers (Realtek High Definition Audio)",
  "Microfone (Realtek High Definition Audio)": "Microphone (Realtek High Definition Audio)",

  // valores
  "64 bits": "64-bit", "32 bits": "32-bit", "pt-BR": "en-US", "Ligado": "On", "Ligada": "On", "Versão 2.0": "Version 2.0",
  "Ligada na BIOS": "Enabled in BIOS", "Vazio, sem pente instalado": "Empty, no module installed", "Ocupado": "In use", "Em uso": "In use",
  "Livre": "Free", "Boa": "Good", "Nenhum": "None", "Sim": "Yes", "Funcionando": "Working", "Interna (PCI)": "Internal (PCI)",
  "Conectado": "Connected", "Com fio (USB)": "Wired (USB)", "Teclado": "Keyboard", "Pareado": "Paired",
  "Padrão · PORTPROMPT:": "Default · PORTPROMPT:", "HD": "HDD", "1 TB ST1000DM010-2EP102 (SATA · HD)": "1 TB ST1000DM010-2EP102 (SATA · HDD)",
  "movimento e cliques, botões programáveis (macros)": "movement and clicks, programmable buttons (macros)",
  "teclas, teclas de mídia e atalhos": "keys, media keys and shortcuts",
  "Dual channel (canais A e B)": "Dual channel (channels A and B)", "semana 14 de 2021": "week 14, 2021", "27/10/2021": "Oct 27, 2021",
  "9,4 GB livres de 15,9 GB": "9.4 GB free of 15.9 GB", "10,8 GB livres de 18,3 GB": "10.8 GB free of 18.3 GB",
  "1,5 MB": "1.5 MB", "1,20 V": "1.20 V", "23,8\"": "23.8\"", "240 GB (223,6 GB no Windows)": "240 GB (223.6 GB in Windows)",
  "1 TB (931,5 GB no Windows)": "1 TB (931.5 GB in Windows)", "11.240 horas (cerca de 1.3 anos)": "11,240 hours (about 1.3 years)",
  "18.305 horas (cerca de 2.1 anos)": "18,305 hours (about 2.1 years)", "1.926": "1,926",
  "87,2 GB livres de 223 GB · 61% usado · NTFS": "87.2 GB free of 223 GB · 61% used · NTFS",
  "312 GB livres de 931,5 GB · 67% usado · NTFS": "312 GB free of 931.5 GB · 67% used · NTFS",
  "240 GB · SSD · SATA · Saúde boa": "240 GB · SSD · SATA · Healthy",

  // resumo
  "Ligado há": "Up for", "6 núcleos · 12 threads": "6 cores · 12 threads", "2667 MHz · 2 pentes": "2667 MHz · 2 modules",
  "BIOS 2403 de 27/10/2021": "BIOS 2403 · Oct 27, 2021",

  // sensores
  "Núcleo mais quente": "Core Max", "Média dos núcleos": "Core Average", "Pacote da CPU": "CPU Package", "Uso total": "CPU Total",
  "Núcleo 1": "CPU Core #1", "Núcleo 2": "CPU Core #2", "Núcleo 3": "CPU Core #3", "Núcleo 4": "CPU Core #4", "Núcleo 5": "CPU Core #5",
  "Núcleo 6": "CPU Core #6", "Memória em uso": "Memory used", "Soquete da CPU": "CPU Core", "Ventoinha #1": "Fan #1", "Ventoinha #2": "Fan #2",
  "Núcleo da GPU": "GPU Core", "Ponto mais quente": "GPU Hot Spot", "Consumo da placa": "GPU Package", "Temperatura": "Temperature",
  "Uso do processador": "CPU load", "Disco mais quente": "Hottest disk",

  // teste de velocidade, gráfico e histórico
  "Teste de velocidade": "Speed test", "Testar de novo": "Test again", "Andamento do teste": "Test progress", "Latência (ping)": "Latency (ping)",
  "Exemplo: no app, o teste é de verdade.": "Example: in the app, the test is real.", "Medindo a latência…": "Measuring latency…",
  "Medindo o download…": "Measuring download…", "Medindo o upload…": "Measuring upload…", "abrir ou fechar o gráfico": "open or close the graph",
  "mín": "min", "média": "avg", "máx": "max", "últimos": "last", "agora": "now", "Temperaturas": "Temperatures", "Uso": "Usage",
  "O que mostrar": "What to show", "Período": "Period", "Últimos 10 minutos": "Last 10 minutes", "Últimos 30 minutos": "Last 30 minutes",
  "Última hora": "Last hour", "Últimas 3 horas": "Last 3 hours", "Últimas 12 horas": "Last 12 hours",
  "Guarda as últimas 12 horas enquanto o Sensora está aberto, também quando ele fica só na bandeja.": "Keeps the last 12 hours while Sensora is open, also when it only sits in the tray.",

  // menus e avisos
  "Arquivo": "File", "Opções": "Options", "Ajuda": "Help", "Copiar informações do PC": "Copy PC information",
  "Salvar informações do PC…": "Save PC information…", "Fechar a janela (continua na bandeja)": "Close the window (keeps running in the tray)",
  "Tema": "Theme", "Claro": "Light", "Escuro": "Dark", "Mostrar o widget na tela": "Show the widget on screen", "Ver o modo jogo": "See the game mode",
  "Procurar atualizações": "Check for updates", "Novidades de cada versão": "What's new in each version", "Código no GitHub": "Source code on GitHub",
  "Termos e privacidade": "Terms and privacy", "Fechar o widget": "Close the widget", "Minimizar": "Minimize", "Maximizar": "Maximize", "Fechar": "Close",
  "No seu PC, isto copia a lista completa de peças. É só colar onde quiser.": "On your PC, this copies the full list of parts. Paste it anywhere.",
  "No seu PC, isto salva a lista completa de peças num arquivo de texto.": "On your PC, this saves the full list of parts to a text file.",
  "No app, isto procura uma versão nova. A mais recente é a": "In the app, this looks for a new version. The latest one is",
  "Widget do Sensora. Arraste, ou use as setas, pra mover.": "Sensora widget. Drag it, or use the arrow keys, to move it.",
  "Pronto: o widget está no canto da tela. Pode arrastar por qualquer ponto dele.": "Done: the widget is in the corner of the screen. Drag it from anywhere on it.",
  "O Sensora continua aberto. A temperatura fica no ícone perto do relógio.": "Sensora is still running. The temperature stays on the icon near the clock.",
  "Abrir de novo": "Open again", "Página do Sensora": "Sensora page",
};
