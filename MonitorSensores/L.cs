using System.Globalization;
using System.Windows.Markup;

namespace MonitorSensores;

/// <summary>
/// Language and units. The app is written in Portuguese; in English, T() swaps whole phrases from the table
/// below and, for text put together at run time ("12 GB livres de 16 GB"), the Portuguese pieces inside it.
/// The language is read once at start; changing it reopens the app.
/// </summary>
public static class L
{
    public static bool English { get; private set; }
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("pt-BR");

    public static void Init(string language)
    {
        English = language == "en";
        Culture = CultureInfo.GetCultureInfo(English ? "en-US" : "pt-BR");
        // Numbers put straight into text ("1.10 V") follow the app's language too, not the one of Windows.
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = Culture;
    }

    public static string T(string? text)
    {
        if (string.IsNullOrEmpty(text) || !English) return text ?? "";
        if (Phrases.TryGetValue(text, out string? en)) return en;
        string result = text;
        foreach (var (pt, enPiece) in Pieces)
            if (result.Contains(pt, StringComparison.Ordinal)) result = result.Replace(pt, enPiece, StringComparison.Ordinal);
        return result;
    }

    /// <summary>How dates are written: 23/12/2026, or Dec 23, 2026 so the day and month can't be mixed up.</summary>
    public static string DateFormat => English ? "MMM d, yyyy" : "dd/MM/yyyy";

    // ---------- temperature unit ----------

    public static bool Fahrenheit => Settings.Current.Unit == TempUnit.Fahrenheit;
    public static double FromCelsius(double c) => Fahrenheit ? c * 9 / 5 + 32 : c;
    public static string UnitSymbol => Fahrenheit ? "°F" : "°C";
    /// <summary>A Celsius reading in the chosen unit, e.g. "48 °C" or "118 °F".</summary>
    public static string Temp(double celsius) => $"{FromCelsius(celsius).ToString("0", Culture)} {UnitSymbol}";

    /// <summary>"1 h 12 min", "12 min" or "40 s".</summary>
    public static string Duration(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Round(seconds));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} min" : t.TotalMinutes >= 1 ? $"{t.Minutes} min" : $"{t.Seconds} s";
    }

    // ---------- English table ----------

    private static readonly Dictionary<string, string> Phrases = new(StringComparer.Ordinal)
    {
        // pages and sections
        ["Resumo"] = "Summary", ["Sistema"] = "Operating System", ["Sistema operacional"] = "Operating System",
        ["Processador"] = "CPU", ["Memória"] = "RAM", ["Memória RAM"] = "RAM", ["Placa-mãe"] = "Motherboard",
        ["Placa de vídeo"] = "Graphics", ["Armazenamento"] = "Storage", ["Unidades ópticas"] = "Optical Drives",
        ["Áudio"] = "Audio", ["Periféricos"] = "Peripherals", ["Rede"] = "Network", ["Opções"] = "Options",

        // common values
        ["Sim"] = "Yes", ["Não"] = "No", ["Ligada"] = "On", ["Desligada"] = "Off", ["Ligado"] = "On", ["Desligado"] = "Off",
        ["Boa"] = "Good", ["Ruim"] = "Bad", ["Atenção"] = "Warning", ["Nenhum"] = "None", ["Nenhum encontrado"] = "None found",
        ["Desconhecido"] = "Unknown", ["64 bits"] = "64-bit", ["32 bits"] = "32-bit", ["teclas"] = "keys", ["Padrão"] = "Default", ["Conectado"] = "Connected", ["Desconectado"] = "Disconnected",
        ["Funcionando"] = "Working", ["Pareado"] = "Paired", ["Livre"] = "Free", ["Ocupado"] = "In use", ["Em uso"] = "In use",
        ["Ligada na BIOS"] = "Enabled in BIOS", ["Desligada na BIOS"] = "Disabled in BIOS", ["Legado (BIOS)"] = "Legacy (BIOS)",
        ["Disco inserido"] = "Disc inserted", ["Nenhuma unidade óptica"] = "No optical drive",
        ["Nenhuma unidade óptica encontrada"] = "No optical drive found", ["Vazio, sem pente instalado"] = "Empty, no module installed",
        ["Com fio (USB)"] = "Wired (USB)", ["Sem fio (receptor USB 2.4 GHz)"] = "Wireless (2.4 GHz USB receiver)",
        ["PS/2 ou interna"] = "PS/2 or built-in", ["Interna (PCI)"] = "Internal (PCI)",
        ["Saúde boa"] = "Healthy", ["Saúde ruim"] = "Unhealthy", ["Saúde: atenção"] = "Health: warning",
        ["Também aparece no Windows como teclado, por causa dos botões extras"] = "Also shows in Windows as a keyboard, because of its extra buttons",

        // labels
        ["Arquitetura"] = "Architecture", ["Edição"] = "Edition", ["Versão"] = "Version", ["Instalado em"] = "Installed on",
        ["Ligado desde"] = "Up since", ["Nome do computador"] = "Computer name", ["Pasta do Windows"] = "Windows folder",
        ["Idioma"] = "Language", ["Segurança"] = "Security", ["Antivírus"] = "Antivirus", ["Integridade da memória"] = "Memory integrity",
        ["Modo de inicialização"] = "Boot mode", ["Virtualização"] = "Virtualization", ["Fabricante"] = "Manufacturer",
        ["Modelo"] = "Model", ["Núcleos"] = "Cores", ["Frequência base"] = "Base clock", ["Frequência agora (Windows)"] = "Current clock (Windows)",
        ["Soquete"] = "Socket", ["Família / modelo / stepping"] = "Family / model / stepping", ["Revisão"] = "Revision",
        ["ID do processador"] = "Processor ID", ["Instruções suportadas"] = "Instructions", ["Cache L1 (total)"] = "L1 cache (total)",
        ["Cache L2 (total)"] = "L2 cache (total)", ["Cache L3"] = "L3 cache", ["Memória física"] = "Physical memory", ["Memória virtual"] = "Virtual memory",
        ["Arquivo de paginação"] = "Page file", ["Slots na placa"] = "Slots on board", ["Slots ocupados"] = "Slots used",
        ["Slots livres"] = "Free slots", ["Máximo suportado"] = "Maximum supported", ["Canais"] = "Channels",
        ["Frequência DRAM"] = "DRAM frequency", ["Velocidade efetiva"] = "Effective speed", ["Capacidade"] = "Capacity",
        ["Tipo"] = "Type", ["Formato"] = "Form factor", ["Banco"] = "Bank", ["Modelo (part number)"] = "Part number",
        ["Voltagem"] = "Voltage", ["Fabricado em"] = "Manufactured", ["Data"] = "Date", ["Versão SMBIOS"] = "SMBIOS version",
        ["Dispositivos da placa"] = "Onboard devices", ["Slots PCI Express"] = "PCI Express slots", ["Memória de vídeo"] = "Video memory",
        ["Data do driver"] = "Driver date", ["Resolução atual"] = "Current resolution", ["Taxa de atualização"] = "Refresh rate",
        ["Profundidade de cor"] = "Color depth", ["Saídas e entradas"] = "Outputs and inputs", ["Conexão"] = "Connection",
        ["Rotação"] = "Spindle speed", ["Setor lógico / físico"] = "Logical / physical sector", ["Saúde (Windows)"] = "Health (Windows)",
        ["Vida útil restante"] = "Life left", ["Tempo ligado"] = "Power-on time", ["Vezes ligado"] = "Power cycles",
        ["Temperatura máxima registrada"] = "Highest recorded temperature", ["Erros não corrigidos"] = "Uncorrected errors",
        ["Partições"] = "Partitions", ["Letra"] = "Letter", ["Unidade óptica"] = "Optical drive", ["Dispositivo de áudio"] = "Audio device",
        ["Dispositivos de áudio"] = "Audio devices", ["Estado"] = "Status", ["Funções"] = "Functions", ["Observação"] = "Note",
        ["Identificação"] = "Identification", ["Fabricante (código)"] = "Manufacturer (ID)", ["Outros dispositivos USB"] = "Other USB devices",
        ["Câmera"] = "Camera", ["Impressoras"] = "Printers", ["Teclado"] = "Keyboard", ["Dispositivo USB"] = "USB device",
        ["Dispositivo de entrada (HID)"] = "Input device (HID)", ["Controle de luzes RGB"] = "RGB lighting controller",
        ["Controle de videogame"] = "Game controller", ["Adaptador de rede"] = "Network adapter", ["Adaptadores de rede"] = "Network adapters",
        ["Endereço MAC"] = "MAC address", ["Máscara"] = "Subnet mask", ["Velocidade"] = "Speed", ["ID do dispositivo"] = "Device ID",
        ["Tamanho"] = "Size", ["Tamanho total"] = "Total size", ["Frequência"] = "Frequency", ["Geral"] = "General",
        ["Memória do sistema"] = "System memory", ["Conjuntos"] = "Sets", ["Disco"] = "Disk",

        // sensors
        ["Clock médio dos núcleos"] = "Average core clock", ["Pacote da CPU"] = "CPU Package", ["Núcleo mais quente"] = "Hottest core",
        ["Média dos núcleos"] = "Core average", ["Uso total"] = "Total load", ["Núcleo mais usado"] = "Busiest core",
        ["Núcleo da GPU"] = "GPU Core", ["Ponto mais quente"] = "Hot spot", ["Memória da GPU"] = "GPU Memory",
        ["Controlador de memória"] = "Memory controller", ["Decodificação de vídeo"] = "Video engine", ["Consumo da placa"] = "Board power",
        ["Ventoinha da GPU"] = "GPU Fan", ["Consumo dos núcleos"] = "Cores power", ["Consumo da memória"] = "Memory power",
        ["Consumo da plataforma"] = "Platform power", ["Memória em uso"] = "Memory used", ["Temperatura"] = "Temperature",
        ["Espaço usado"] = "Used space", ["Atividade do disco"] = "Disk activity", ["Soquete da CPU"] = "CPU socket",

        // app texts
        ["Clique para ver o gráfico"] = "Click to see the graph", ["Teste de velocidade"] = "Speed test", ["Latência (ping)"] = "Latency (ping)",
        ["Testar velocidade"] = "Test speed", ["Testar de novo"] = "Test again", ["Testando…"] = "Testing…",
        ["Medindo a latência…"] = "Measuring latency…", ["Medindo o download…"] = "Measuring download…", ["Medindo o upload…"] = "Measuring upload…",
        ["Mede a velocidade da sua internet (servidores da Cloudflare). Leva uns 20 segundos."] = "Measures your internet speed (Cloudflare servers). Takes about 20 seconds.",
        ["sem conexão com o servidor de teste."] = "no connection to the test server.", ["nenhum dado transferido"] = "no data transferred",
        ["Instalar driver"] = "Install driver", ["Procurar atualizações"] = "Check for updates", ["Procurando…"] = "Checking…",
        ["Você já tem a versão mais recente."] = "You have the latest version.", ["Só funciona no Sensora instalado."] = "Only works in the installed Sensora.",
        ["Não deu pra procurar. Confira a internet."] = "Couldn't check. Check your internet.", ["Reiniciar para atualizar"] = "Restart to update",
        ["Não deu pra baixar"] = "Download failed", ["Atualização pronta"] = "Update ready", ["Reiniciar agora"] = "Restart now", ["Depois"] = "Later",
        ["Se preferir, ela é instalada sozinha quando você fechar o app."] = "Or it installs by itself when you close the app.",
        ["Abrir o Sensora"] = "Open Sensora", ["Sair"] = "Exit", ["O Sensora continua aberto"] = "Sensora is still running",
        ["A temperatura fica no ícone da bandeja. Para fechar de vez, clique nele com o botão direito e escolha Sair."] =
            "The temperature stays on the tray icon. To close it for good, right-click it and choose Exit.",
        ["Consumo de internet"] = "Data usage", ["Ver por app"] = "See by app", ["Esconder os apps"] = "Hide apps", ["Agora"] = "Now", ["Hoje"] = "Today", ["Últimos 7 dias"] = "Last 7 days", ["Últimos 30 dias"] = "Last 30 days",
        ["Mostrar menos"] = "Show less", ["Não identificado pelo Windows"] = "Not identified by Windows", ["Windows (sistema)"] = "Windows (system)",
        ["Medindo…"] = "Measuring…", ["Lendo o histórico do Windows…"] = "Reading the Windows history…",
        ["Nenhum app usando a internet agora."] = "No app is using the internet right now.",
        ["O Windows não registrou consumo neste período."] = "Windows recorded no usage in this period.",
        ["O Windows não liberou o histórico de consumo neste PC."] = "Windows didn't allow reading the usage history on this PC.",
        ["Para ver a velocidade de agora, abra o Sensora como administrador."] = "To see the current speed, open Sensora as administrator.",
        ["Tudo o que este PC baixou e enviou. Só você vê: o Sensora não salva nem envia."] = "Everything this PC downloaded and uploaded. Only you see it: Sensora doesn't save it or send it.",
        // options, widget, report, tray
        ["Geral"] = "General", ["Temperatura em"] = "Temperature in", ["Tema"] = "Theme", ["Atualizar as leituras"] = "Refresh readings",
        ["Termos e privacidade"] = "Terms and privacy",
        ["Contar este PC, sem me identificar"] = "Count this PC, without identifying me",
        ["Ajuda a saber quantos PCs estão com o Sensora aberto"] = "Helps tell how many PCs have Sensora open",
        ["Iniciar com o Windows"] = "Start with Windows", ["Abre escondido na bandeja ao ligar o PC"] = "Opens hidden in the tray when the PC starts",
        ["Igual ao Windows"] = "Same as Windows", ["Claro"] = "Light", ["Escuro"] = "Dark",
        ["A cada 1 segundo"] = "Every second", ["A cada 2 segundos"] = "Every 2 seconds", ["A cada 5 segundos"] = "Every 5 seconds",
        ["O Windows não deixou mudar isso: "] = "Windows didn't allow this change: ",
        ["Uma janelinha no canto da tela com as temperaturas. Arraste para mudar de lugar; clique com o botão direito para as opções."] =
            "A small window in a corner of the screen with the temperatures. Drag it to move it; right-click it for options.",
        ["Mostrar o widget na tela"] = "Show the widget on screen", ["Sempre por cima das janelas"] = "Always on top of other windows",
        ["O que mostrar"] = "What to show", ["FPS do jogo"] = "Game FPS", ["Temperatura do processador"] = "CPU temperature",
        ["Temperatura da placa de vídeo"] = "Graphics card temperature", ["Disco mais quente"] = "Hottest disk",
        ["Uso do processador"] = "CPU load", ["Uso da placa de vídeo"] = "GPU load", ["Fechar o widget"] = "Close the widget",
        ["Escolha o que mostrar em Opções."] = "Choose what to show in Options.", ["Widget na tela"] = "Widget on screen",
        ["Informações do PC"] = "PC information",
        ["Tudo o que o Sensora mostra, em texto, para guardar ou mandar num fórum, no Discord ou para a assistência técnica."] =
            "Everything Sensora shows, as text, to keep or to send to a forum, Discord or a repair shop.",
        ["Copiar"] = "Copy", ["Salvar em arquivo…"] = "Save to file…", ["Copiado. É só colar onde quiser."] = "Copied. Paste it anywhere.",
        ["Salvo em "] = "Saved to ", ["Texto"] = "Text", ["Sensores"] = "Sensors", ["Média"] = "Average",
        ["Lendo os sensores…"] = "Reading sensors…", ["Arquivo"] = "File", ["Ajuda"] = "Help", ["Temperatura"] = "Temperature",
        ["Copiar informações do PC"] = "Copy PC information", ["Salvar informações do PC…"] = "Save PC information…",
        ["Fechar a janela (continua na bandeja)"] = "Close the window (keeps running in the tray)", ["Sair do Sensora"] = "Exit Sensora",
        ["Novidades de cada versão"] = "What's new in each version", ["Código no GitHub"] = "Source code on GitHub", ["Sobre o Sensora"] = "About Sensora",
        ["Preparando a atualização…"] = "Preparing the update…", ["Montando a nova versão…"] = "Building the new version…", ["de"] = "of",
        ["Histórico"] = "History", ["Últimos 10 minutos"] = "Last 10 minutes", ["Últimos 30 minutos"] = "Last 30 minutes", ["Última hora"] = "Last hour",
        ["Últimas 3 horas"] = "Last 3 hours", ["Últimas 12 horas"] = "Last 12 hours", ["Temperaturas"] = "Temperatures", ["Uso"] = "Usage", ["agora"] = "now",
        ["Ainda sem temperaturas. Abra o Sensora como administrador pra ler os sensores."] = "No temperatures yet. Open Sensora as administrator to read the sensors.",
        ["Ainda sem leituras."] = "No readings yet.", ["Memória"] = "Memory",
        ["Guarda as últimas 12 horas enquanto o Sensora está aberto, também quando ele fica só na bandeja. Cada ponto é o maior valor de 5 segundos."] = "Keeps the last 12 hours while Sensora is open, also when it only sits in the tray. Each point is the highest value in 5 seconds.",
        ["Modo jogo (transparente, o mouse passa através)"] = "Game mode (see-through, clicks pass through)", ["Modo jogo do widget"] = "Widget game mode",
        ["Entendi"] = "Got it", ["Ver todas as versões"] = "See all versions",
        ["Visual no modo jogo"] = "Look in game mode", ["Linhas compactas"] = "Compact lines", ["Cartão"] = "Card",
        ["Fundo"] = "Background", ["Sólido"] = "Solid", ["Meio transparente"] = "Half transparent", ["Quase transparente"] = "Nearly transparent", ["Transparente"] = "Transparent",
        ["Alerta de temperatura"] = "Temperature alert", ["Desligado"] = "Off", ["Temperatura alta"] = "High temperature",
        ["Copiado"] = "Copied", ["Não deu pra copiar"] = "Couldn't copy", ["Salvo"] = "Saved", ["Não deu pra salvar"] = "Couldn't save",
        ["Instalando o PawnIO…"] = "Installing PawnIO…", ["O PawnIO não foi instalado. Tente de novo."] = "PawnIO wasn't installed. Try again.",
        ["Falta o driver PawnIO, então a temperatura do processador e da placa-mãe não aparece."] =
            "The PawnIO driver is missing, so the CPU and motherboard temperatures don't show.",

        // widget shortcut
        ["Atalho de teclado"] = "Keyboard shortcut", ["Escolher outro…"] = "Choose another…", ["Atalho do widget"] = "Widget shortcut", ["Usar"] = "Use", ["Cancelar"] = "Cancel",
        ["Aperte as teclas que você quer usar pra ligar e desligar o widget."] = "Press the keys you want to use to turn the widget on and off.",
        ["Junte Ctrl, Alt ou Shift com outra tecla, tipo Ctrl + Shift + F10. Vale em qualquer lugar do Windows, também dentro do jogo."] =
            "Hold Ctrl, Alt or Shift with another key, like Ctrl + Shift + F10. It works anywhere in Windows, also inside a game.",
        ["Outro programa já usa esse atalho. Escolha outro."] = "Another program already uses this shortcut. Choose another one.",
        ["em uso por outro programa"] = "used by another program",

        // game summary
        ["Partidas"] = "Games", ["Resumo da partida"] = "Game summary", ["Resumo das partidas"] = "Game summaries",
        ["Mede o jogo enquanto ele está aberto e mostra o resumo quando ele fecha"] = "Measures the game while it is open and shows a summary when it closes",
        ["FPS médio"] = "Average FPS", ["FPS nas piores quedas"] = "FPS in the worst drops", ["Máxima do processador"] = "CPU peak", ["Máxima da placa de vídeo"] = "Graphics card peak",
        ["Copiar imagem"] = "Copy picture", ["Salvar imagem…"] = "Save picture…", ["Apagar"] = "Delete", ["Imagem"] = "Picture",
        ["Copiada. É só colar no Discord ou onde quiser."] = "Copied. Paste it on Discord or anywhere.",
        ["Nenhuma partida ainda"] = "No games yet",
        ["Jogue por mais de 1 minuto com o Sensora aberto (pode ser na bandeja). Quando você fechar o jogo, o resumo aparece aqui: FPS médio, as piores quedas, a temperatura máxima e quanto tempo passou do limite."] =
            "Play for more than a minute with Sensora open (in the tray is fine). When you close the game, its summary shows up here: average FPS, the worst drops, the highest temperature and how long it was over the limit.",
        ["O resumo aparece quando você fechar o jogo. Só minimizar não fecha."] = "The summary shows up when you close the game. Minimizing doesn't close it.",
        ["Ver o resumo agora"] = "See the summary now",
        ["O resumo está desligado em Opções."] = "Summaries are turned off in Options.",
        ["Piores quedas: 1 em cada 100 quadros ficou abaixo desse FPS. Só conta o tempo com o jogo na frente. As últimas 30 partidas ficam guardadas só neste PC."] =
            "Worst drops: 1 in every 100 frames fell below this FPS. Only the time with the game in front counts. The last 30 games are kept on this PC only.",
        ["Apagar este resumo?"] = "Delete this summary?", ["Ele some deste PC e não dá pra recuperar."] = "It is removed from this PC and can't be recovered.",

        // battery
        ["Bateria"] = "Battery", ["Saúde"] = "Health", ["Quando era nova segurava"] = "Held when new", ["Hoje segura"] = "Holds today", ["Ciclos de carga"] = "Charge cycles",
        ["boa"] = "good", ["gasta, já dura menos que antes"] = "worn, lasts less than it did", ["fraca, vale pensar em trocar"] = "weak, worth replacing",
        ["Carga"] = "Charge", ["Situação"] = "Status", ["Fora da tomada"] = "Unplugged", ["Na tomada, carregando"] = "Plugged in, charging", ["Na tomada"] = "Plugged in", ["na tomada"] = "plugged in",
        ["Na tomada, mas o carregador não dá conta"] = "Plugged in, but the charger can't keep up", ["O PC está gastando"] = "The PC is using",
        ["só dá pra medir fora da tomada"] = "can only be measured unplugged", ["Entrando na bateria"] = "Going into the battery", ["Saindo da bateria"] = "Coming out of the battery",
        ["Ainda dura"] = "Will last",
    };

    /// <summary>Portuguese pieces of text built at run time, longest first.</summary>
    private static readonly (string Pt, string En)[] Pieces = new (string, string)[]
    {
        (" livres de ", " free of "), ("% usado", "% used"), (" no Windows)", " in Windows)"), (" horas (cerca de ", " hours (about "),
        (" anos", " years"), (" meses", " months"), (" dias", " days"), (" de leitura", " read"), (" de escrita", " write"),
        (" núcleos", " cores"), ("Versão ", "Version "), ("Padrão · ", "Default · "), ("teclas, ", "keys, "), (" pentes estão no canal ", " modules are in channel "), ("Single channel: os ", "Single channel: "),
        ("Dual channel (canais ", "Dual channel (channels "), (" · vazio", " · empty"), (" em uso)", " in use)"), ("semana ", "week "),
        ("Ligado há ", "Up for "), ("Concluído às ", "Done at "), (". Servidor: ", ". Server: "), ("Não foi possível concluir o teste: ", "Couldn't finish the test: "),
        ("Baixando… ", "Downloading… "), ("Baixar atualização ", "Download update "), ("A versão ", "Version "),
        (" já foi baixada. Reinicie o Sensora para terminar de atualizar.", " is downloaded. Restart Sensora to finish updating."),
        ("A atualização não foi baixada. Confira a internet e tente de novo.", "The update wasn't downloaded. Check your internet and try again."),
        ("Falha na última leitura dos sensores: ", "The last sensor reading failed: "), ("Não deu pra instalar o PawnIO: ", "Couldn't install PawnIO: "),
        ("Algo deu errado no Sensora:", "Something went wrong in Sensora:"), ("Processador: ", "CPU: "), ("Placa de vídeo: ", "Graphics: "),
        (" pentes", " modules"), (" pente", " module"), (" de 0", " · 0"), (" de 1", " · 1"), (" de 2", " · 2"), (" de 3", " · 3"),
        ("Nenhum", "None"), ("Saúde boa", "Healthy"), ("Saúde ruim", "Unhealthy"), ("Saúde: atenção", "Health: warning"), ("botões programáveis (macros)", "programmable buttons (macros)"), ("teclas de mídia e atalhos", "media keys and shortcuts"),
        ("movimento e cliques", "movement and clicks"), ("receptor sem fio", "wireless receiver"), ("receptor genérico", "generic receiver"),
        ("controle genérico", "generic controller"), ("(áudio USB)", "(USB audio)"), ("usado por ", "used by "), (" e outras", " and others"),
    };

    static L()
    {
        // Longest pieces first, so "de" alone never cuts into a longer phrase.
        Array.Sort(Pieces, (a, b) => b.Pt.Length.CompareTo(a.Pt.Length));
    }
}

/// <summary>XAML: Text="{local:T Resumo}" shows the text in the chosen language.</summary>
public sealed class TExtension(string text) : MarkupExtension
{
    public string Text { get; set; } = text;
    public override object ProvideValue(IServiceProvider serviceProvider) => L.T(Text);
}
