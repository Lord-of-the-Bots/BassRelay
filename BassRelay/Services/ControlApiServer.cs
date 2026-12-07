using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace BassRelay.Services;

/// <summary>
/// Localhost-only HTTP control surface for pause/gain without restarting the app.
/// Bound to 127.0.0.1 so it is not reachable from other machines.
/// </summary>
public sealed class ControlApiServer : IDisposable
{
    public const int DefaultPort = 18989;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private readonly HttpListener _listener = new();
    private readonly Dispatcher _dispatcher;
    private readonly Func<ControlApiStatus> _getStatus;
    private readonly Func<bool, ControlApiStatus> _setPaused;
    private readonly Func<double, ControlApiStatus> _setGain;
    private readonly Func<double, ControlApiStatus> _adjustGain;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private bool _disposed;

    public int Port { get; }

    public ControlApiServer(
        int port,
        Dispatcher dispatcher,
        Func<ControlApiStatus> getStatus,
        Func<bool, ControlApiStatus> setPaused,
        Func<double, ControlApiStatus> setGain,
        Func<double, ControlApiStatus> adjustGain)
    {
        Port = port is >= 1 and <= 65535 ? port : DefaultPort;
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _getStatus = getStatus ?? throw new ArgumentNullException(nameof(getStatus));
        _setPaused = setPaused ?? throw new ArgumentNullException(nameof(setPaused));
        _setGain = setGain ?? throw new ArgumentNullException(nameof(setGain));
        _adjustGain = adjustGain ?? throw new ArgumentNullException(nameof(adjustGain));
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
    }

    public void Start()
    {
        if (_loop is not null) return;
        try
        {
            _listener.Start();
        }
        catch (Exception ex)
        {
            AppLog.Write($"Control API listen failed on 127.0.0.1:{Port}", ex);
            throw;
        }

        _cts = new CancellationTokenSource();
        _loop = Task.Run(() => ListenLoopAsync(_cts.Token));
        AppLog.Write($"Control API listening on http://127.0.0.1:{Port}/");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _cts?.Cancel(); } catch { /* ignore */ }
        try { _listener.Stop(); } catch { /* ignore */ }
        try { _listener.Close(); } catch { /* ignore */ }
        try { _loop?.Wait(TimeSpan.FromSeconds(2)); } catch { /* ignore */ }
        _cts?.Dispose();
    }

    private async Task ListenLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            HttpListenerContext? context = null;
            try
            {
                context = await _listener.GetContextAsync().WaitAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (HttpListenerException) when (token.IsCancellationRequested || _disposed)
            {
                break;
            }
            catch (Exception ex)
            {
                AppLog.Write("Control API accept failed", ex);
                continue;
            }

            _ = Task.Run(() => HandleRequestAsync(context), CancellationToken.None);
        }
    }

    private async Task HandleRequestAsync(HttpListenerContext context)
    {
        try
        {
            var request = context.Request;
            var response = context.Response;
            response.Headers["Cache-Control"] = "no-store";
            response.ContentType = "application/json; charset=utf-8";

            if (!IsLoopback(request.RemoteEndPoint?.Address))
            {
                await WriteJsonAsync(response, 403, new { error = "forbidden" }).ConfigureAwait(false);
                return;
            }

            string path = request.Url?.AbsolutePath?.TrimEnd('/') ?? "";
            if (string.IsNullOrEmpty(path)) path = "/";
            string method = request.HttpMethod?.ToUpperInvariant() ?? "GET";

            if (method == "GET" && (path is "/" or "/v1" or "/v1/status"))
            {
                var status = await InvokeAsync(() => _getStatus()).ConfigureAwait(false);
                await WriteJsonAsync(response, 200, status).ConfigureAwait(false);
                return;
            }

            if (method == "POST" && path == "/v1/pause")
            {
                var status = await InvokeAsync(() => _setPaused(true)).ConfigureAwait(false);
                await WriteJsonAsync(response, 200, status).ConfigureAwait(false);
                return;
            }

            if (method == "POST" && path == "/v1/resume")
            {
                var status = await InvokeAsync(() => _setPaused(false)).ConfigureAwait(false);
                await WriteJsonAsync(response, 200, status).ConfigureAwait(false);
                return;
            }

            if (method == "POST" && path == "/v1/toggle")
            {
                var status = await InvokeAsync(() =>
                {
                    var current = _getStatus();
                    return _setPaused(!current.Paused);
                }).ConfigureAwait(false);
                await WriteJsonAsync(response, 200, status).ConfigureAwait(false);
                return;
            }

            if (method == "POST" && path == "/v1/gain")
            {
                using var body = await ReadJsonAsync(request).ConfigureAwait(false);
                if (body is null || !TryGetDouble(body, "gain", out double gain))
                {
                    await WriteJsonAsync(response, 400, new { error = "expected { \"gain\": number }" }).ConfigureAwait(false);
                    return;
                }
                var status = await InvokeAsync(() => _setGain(gain)).ConfigureAwait(false);
                await WriteJsonAsync(response, 200, status).ConfigureAwait(false);
                return;
            }

            if (method == "POST" && path == "/v1/gain/adjust")
            {
                using var body = await ReadJsonAsync(request).ConfigureAwait(false);
                if (body is null || !TryGetDouble(body, "delta", out double delta))
                {
                    await WriteJsonAsync(response, 400, new { error = "expected { \"delta\": number }" }).ConfigureAwait(false);
                    return;
                }
                var status = await InvokeAsync(() => _adjustGain(delta)).ConfigureAwait(false);
                await WriteJsonAsync(response, 200, status).ConfigureAwait(false);
                return;
            }

            await WriteJsonAsync(response, 404, new
            {
                error = "not_found",
                endpoints = new[]
                {
                    "GET /v1/status",
                    "POST /v1/pause",
                    "POST /v1/resume",
                    "POST /v1/toggle",
                    "POST /v1/gain {\"gain\":0.0-maxGain}",
                    "POST /v1/gain/adjust {\"delta\":+/-0.1}",
                },
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Write("Control API request failed", ex);
            try
            {
                await WriteJsonAsync(context.Response, 500, new { error = ex.Message }).ConfigureAwait(false);
            }
            catch
            {
                try { context.Response.Abort(); } catch { /* ignore */ }
            }
        }
    }

    private Task<T> InvokeAsync<T>(Func<T> action)
    {
        if (_dispatcher.CheckAccess())
            return Task.FromResult(action());
        return _dispatcher.InvokeAsync(action).Task;
    }

    private static bool IsLoopback(IPAddress? address)
    {
        if (address is null) return false;
        if (IPAddress.IsLoopback(address)) return true;
        // IPv4-mapped IPv6 loopback
        return address.IsIPv4MappedToIPv6 && IPAddress.IsLoopback(address.MapToIPv4());
    }

    private static async Task<JsonDocument?> ReadJsonAsync(HttpListenerRequest request)
    {
        if (!request.HasEntityBody) return null;
        using var reader = new StreamReader(request.InputStream, request.ContentEncoding);
        string text = await reader.ReadToEndAsync().ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(text)) return null;
        return JsonDocument.Parse(text);
    }

    private static bool TryGetDouble(JsonDocument document, string name, out double value)
    {
        value = 0;
        if (!document.RootElement.TryGetProperty(name, out var property)) return false;
        if (property.ValueKind == JsonValueKind.Number && property.TryGetDouble(out value))
            return true;
        if (property.ValueKind == JsonValueKind.String &&
            double.TryParse(property.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            return true;
        return false;
    }

    private static async Task WriteJsonAsync(HttpListenerResponse response, int statusCode, object payload)
    {
        response.StatusCode = statusCode;
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        response.ContentLength64 = bytes.Length;
        await response.OutputStream.WriteAsync(bytes).ConfigureAwait(false);
        response.OutputStream.Close();
    }
}

public sealed class ControlApiStatus
{
    public bool Ok { get; init; } = true;
    public bool Running { get; init; } = true;
    public bool Paused { get; init; }
    public double Gain { get; init; }
    public int Percent { get; init; }
    public double MaxGain { get; init; } = 1;
    public int MaxPercent { get; init; } = 100;
    public int Port { get; init; }
    public string Version { get; init; } = "1.6.0";
    public IReadOnlyList<ControlApiShakerStatus>? Shakers { get; init; }
}

public sealed class ControlApiShakerStatus
{
    public Guid Id { get; init; }
    public string? DeviceName { get; init; }
    public double Gain { get; init; }
    public bool Enabled { get; init; }
}
