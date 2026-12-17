using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;

namespace MonitorSensores;

/// <summary>
/// Internet speed test against Cloudflare's public speed servers (the same ones speed.cloudflare.com uses):
/// latency, then download and upload over several parallel connections for a few seconds each.
/// </summary>
public sealed class SpeedTest : Observable
{
    private const string Server = "https://speed.cloudflare.com";
    private static readonly TimeSpan PhaseLength = TimeSpan.FromSeconds(8);
    private const int Streams = 4;

    private static readonly HttpClient Http = new(new SocketsHttpHandler { MaxConnectionsPerServer = 16, AutomaticDecompression = DecompressionMethods.None })
    {
        Timeout = TimeSpan.FromSeconds(60),
    };

    static SpeedTest() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("Sensora");

    private string _ping = "—", _download = "—", _upload = "—", _status = L.T("Mede a velocidade da sua internet (servidores da Cloudflare). Leva uns 20 segundos.");
    private bool _running;
    private double _progress;

    public string Ping { get => _ping; private set => Set(ref _ping, value); }
    public string Download { get => _download; private set => Set(ref _download, value); }
    public string Upload { get => _upload; private set => Set(ref _upload, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public double Progress { get => _progress; private set => Set(ref _progress, value); }

    public bool IsRunning
    {
        get => _running;
        private set { if (Set(ref _running, value)) Notify(nameof(ButtonText)); }
    }

    public string ButtonText => L.T(IsRunning ? "Testando…" : Download == "—" ? "Testar velocidade" : "Testar de novo");

    public async Task RunAsync()
    {
        if (IsRunning) return;
        IsRunning = true;
        Ping = Download = Upload = "—";
        Progress = 0;
        try
        {
            Status = L.T("Medindo a latência…");
            Ping = $"{await MeasurePingAsync():0} ms";
            Progress = 0.1;

            Status = L.T("Medindo o download…");
            double down = await MeasureAsync(DownloadStreamAsync, mbps => Download = Format(mbps), 0.1, 0.55);
            Download = Format(down);

            Status = L.T("Medindo o upload…");
            double up = await MeasureAsync(UploadStreamAsync, mbps => Upload = Format(mbps), 0.55, 1.0);
            Upload = Format(up);

            Progress = 1;
            Status = L.T($"Concluído às {DateTime.Now:HH:mm}. Servidor: Cloudflare.");
        }
        catch (Exception ex)
        {
            Status = L.T($"Não foi possível concluir o teste: {Short(ex)}");
        }
        finally
        {
            IsRunning = false;
            Notify(nameof(ButtonText));
        }
    }

    private static string Format(double mbps) => mbps >= 100 ? $"{mbps:0} Mbps" : $"{mbps:0.0} Mbps";

    private static string Short(Exception ex) => ex is HttpRequestException or TaskCanceledException
        ? L.T("sem conexão com o servidor de teste.")
        : ex.Message;

    private static async Task<double> MeasurePingAsync()
    {
        var times = new List<double>();
        for (int i = 0; i < 6; i++)
        {
            var sw = Stopwatch.StartNew();
            using var response = await Http.GetAsync($"{Server}/__down?bytes=0", HttpCompletionOption.ResponseHeadersRead);
            sw.Stop();
            if (i > 0) times.Add(sw.Elapsed.TotalMilliseconds);   // the first one also opens the connection
        }
        times.Sort();
        return times[times.Count / 2];
    }

    /// <summary>Runs parallel streams for a fixed time, reporting the live rate; returns the rate after the warm-up.</summary>
    private async Task<double> MeasureAsync(Func<Counter, CancellationToken, Task> stream, Action<double> live, double from, double to)
    {
        var counter = new Counter();
        using var stop = new CancellationTokenSource(PhaseLength);
        var clock = Stopwatch.StartNew();
        var workers = Enumerable.Range(0, Streams).Select(_ => Loop(stream, counter, stop.Token)).ToList();

        // Ignore the first second (TCP ramp-up) in the final figure.
        long warmBytes = 0;
        TimeSpan warmTime = TimeSpan.Zero;
        while (!stop.IsCancellationRequested)
        {
            await Task.Delay(250);
            TimeSpan t = clock.Elapsed;
            long bytes = Interlocked.Read(ref counter.Bytes);
            if (warmTime == TimeSpan.Zero && t >= TimeSpan.FromSeconds(1)) { warmBytes = bytes; warmTime = t; }
            if (t.TotalSeconds > 0) live(bytes * 8 / t.TotalSeconds / 1e6);
            Progress = from + (to - from) * Math.Min(1, t / PhaseLength);
        }
        await Task.WhenAll(workers);
        TimeSpan total = clock.Elapsed;
        long all = Interlocked.Read(ref counter.Bytes);
        if (all == 0) throw new HttpRequestException("nenhum dado transferido");
        double seconds = (total - warmTime).TotalSeconds;
        return seconds > 0 ? (all - warmBytes) * 8 / seconds / 1e6 : all * 8 / total.TotalSeconds / 1e6;
    }

    private static async Task Loop(Func<Counter, CancellationToken, Task> stream, Counter counter, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try { await stream(counter, token); }
            catch (OperationCanceledException) { return; }
            catch (Exception) when (Interlocked.Read(ref counter.Bytes) > 0) { await Task.Delay(100, CancellationToken.None); }
        }
    }

    private static async Task DownloadStreamAsync(Counter counter, CancellationToken token)
    {
        using var response = await Http.GetAsync($"{Server}/__down?bytes=50000000", HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        await using Stream body = await response.Content.ReadAsStreamAsync(token);
        var buffer = new byte[64 * 1024];
        int read;
        while ((read = await body.ReadAsync(buffer, token)) > 0)
            Interlocked.Add(ref counter.Bytes, read);
    }

    private static async Task UploadStreamAsync(Counter counter, CancellationToken token)
    {
        using var content = new CountingContent(8 * 1024 * 1024, counter);
        using var response = await Http.PostAsync($"{Server}/__up", content, token);
        response.EnsureSuccessStatusCode();
    }

    private sealed class Counter
    {
        public long Bytes;
    }

    /// <summary>A block of zeros that counts bytes as they leave, so upload speed shows live.</summary>
    private sealed class CountingContent(int length, Counter counter) : HttpContent
    {
        private static readonly byte[] Chunk = new byte[64 * 1024];

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken token)
        {
            int left = length;
            while (left > 0)
            {
                int n = Math.Min(left, Chunk.Length);
                await stream.WriteAsync(Chunk.AsMemory(0, n), token);
                Interlocked.Add(ref counter.Bytes, n);
                left -= n;
            }
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override bool TryComputeLength(out long size)
        {
            size = length;
            return true;
        }
    }
}
