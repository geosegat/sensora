using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Windows.Threading;

namespace MonitorSensores;

/// <summary>
/// The anonymous "how many PCs have Sensora open" count. Only runs after the user says yes. Every 10 minutes
/// it sends four things: a random code made up each time the app opens (never saved), the app version, and
/// whether this is the PC's first signal of the day and of the month. Nothing about the PC or the user.
/// The other end is netlify/functions/sinal.mjs in this repository.
/// </summary>
public sealed class UsageCounter : IDisposable
{
    /// <summary>The site's address plus /api/sinal. While empty, nothing is asked and nothing is sent.</summary>
    private const string Endpoint = "https://sensoraspec.netlify.app/api/sinal";

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMinutes(10) };
    private readonly string _code = RandomNumberGenerator.GetHexString(32, lowercase: true);
    private readonly string _version;
    private readonly bool _available;
    private bool _sending;

    /// <param name="installed">False when running from the source code, which must not count.</param>
    public UsageCounter(string version, bool installed)
    {
        _version = version;
        _available = installed && Endpoint.Length > 0;
        _timer.Tick += async (_, _) => await SendAsync();
    }

    public bool IsAvailable => _available;
    public bool ShouldAsk => _available && Settings.Current.CountUsage is null;

    /// <summary>Starts or stops, following the user's choice.</summary>
    public void Apply()
    {
        _timer.Stop();
        if (!_available || Settings.Current.CountUsage != true) return;
        _timer.Start();
        _ = SendAsync();
    }

    private async Task SendAsync()
    {
        if (_sending) return;
        _sending = true;
        try
        {
            DateTime today = DateTime.Today;
            DateTime? last = Settings.Current.LastCounted;
            bool newDay = last?.Date != today;
            bool newMonth = last is not { } l || l.Year != today.Year || l.Month != today.Month;
            using HttpResponseMessage reply = await _http.PostAsJsonAsync(Endpoint,
                new { id = _code, v = _version, day = newDay, month = newMonth });
            if (reply.IsSuccessStatusCode && newDay)
            {
                Settings.Current.LastCounted = today;
                Settings.Save();
            }
        }
        catch (Exception)
        {
            // Offline or the site is down: the next signal tries again.
        }
        finally
        {
            _sending = false;
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _http.Dispose();
    }
}
