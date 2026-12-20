// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini
// ====================================

using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ScuroGuardiano.ChrootFileProvider.Tests;

internal sealed class KestrelTestHost : IAsyncDisposable
{
    private readonly WebApplication _app;
    private bool _stopped;

    private KestrelTestHost(WebApplication app, Uri baseAddress)
    {
        _app = app;
        BaseAddress = baseAddress;
        Client = new HttpClient { BaseAddress = baseAddress };
    }

    public Uri BaseAddress { get; }
    public HttpClient Client { get; }

    public static async Task<KestrelTestHost> StartAsync(
        Action<WebApplication> configureApp,
        CancellationToken ct = default)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.Listen(IPAddress.Loopback, 0);
        });

        var app = builder.Build();
        configureApp(app);

        await app.StartAsync(ct);

        var server = app.Services.GetRequiredService<IServer>();
        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses;
        var address = addresses?.FirstOrDefault()
            ?? throw new InvalidOperationException("Kestrel failed to bind to an ephemeral loopback port.");

        return new KestrelTestHost(app, new Uri(address));
    }

    /// <summary>
    /// Sends a raw HTTP/1.1 GET request over TCP without any HttpClient/Uri path normalization,
    /// allowing raw "..", "%2e%2e", "%00", backslashes, and malformed paths to hit Kestrel directly.
    /// </summary>
    public async Task<(int StatusCode, string Body)> SendRawHttpGetAsync(
        string rawRequestTarget,
        CancellationToken ct = default)
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(BaseAddress.Host, BaseAddress.Port, ct);
        await using var stream = tcp.GetStream();

        var request = $"GET {rawRequestTarget} HTTP/1.1\r\nHost: {BaseAddress.Host}:{BaseAddress.Port}\r\nConnection: close\r\n\r\n";
        var requestBytes = Encoding.ASCII.GetBytes(request);
        await stream.WriteAsync(requestBytes, ct);
        await stream.FlushAsync(ct);

        using var ms = new MemoryStream();
        var buffer = new byte[4096];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            ms.Write(buffer, 0, read);
        }

        var rawResponse = Encoding.UTF8.GetString(ms.ToArray());
        var headerEnd = rawResponse.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        if (headerEnd < 0)
        {
            throw new InvalidOperationException($"Malformed HTTP response for '{rawRequestTarget}': {rawResponse}");
        }

        var statusLineEnd = rawResponse.IndexOf("\r\n", StringComparison.Ordinal);
        var statusLine = rawResponse[..statusLineEnd];
        var parts = statusLine.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !int.TryParse(parts[1], out var statusCode))
        {
            throw new InvalidOperationException($"Cannot parse HTTP status line '{statusLine}'");
        }

        var body = rawResponse[(headerEnd + 4)..];
        return (statusCode, body);
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        await _app.StopAsync(ct);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        if (!_stopped)
        {
            _stopped = true;
            await _app.StopAsync();
        }
        await _app.DisposeAsync();
    }
}
