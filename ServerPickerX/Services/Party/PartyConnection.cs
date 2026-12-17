using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace ServerPickerX.Services.Party;

internal interface IPartyConnection
{
    Task RunAsync(string? code, Func<JsonElement, Task> receive, Action<string> status);
    Task<bool> SendAsync(JsonObject msg);
    Task LeaveAsync();
}

internal sealed class PartyConnection(string name, string version) : IPartyConnection
{
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private ClientWebSocket? _socket;
    private string? _token;
    private string? _code;

    public async Task RunAsync(string? code, Func<JsonElement, Task> receive, Action<string> status)
    {
        _code = code;
        int failures = 0;
        while (!_stop.IsCancellationRequested)
        {
            using var socket = new ClientWebSocket();
            socket.Options.CollectHttpResponseDetails = true;
            if (_token != null) socket.Options.SetRequestHeader("Authorization", "Bearer " + _token);
            try
            {
                using var connect = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                connect.CancelAfter(TimeSpan.FromSeconds(6));
                await socket.ConnectAsync(PartyProtocol.Endpoint(PartyProtocol.DefaultUrl, _code), connect.Token);
                _socket = socket;
                await SendAsync(new JsonObject { ["type"] = "join", ["displayName"] = name, ["appVersion"] = version });
                using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                var heartbeat = HeartbeatAsync(lifetime.Token);
                try
                {
                    byte[] buffer = new byte[32768];
                    while (!_stop.IsCancellationRequested)
                    {
                        int used = 0;
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                        timeout.CancelAfter(TimeSpan.FromSeconds(45));
                        ValueWebSocketReceiveResult result;
                        do
                        {
                            if (used == buffer.Length) throw new InvalidDataException("Party message too large.");
                            result = await socket.ReceiveAsync(buffer.AsMemory(used), timeout.Token);
                            if (result.MessageType == WebSocketMessageType.Close)
                            {
                                string reason = socket.CloseStatusDescription switch
                                {
                                    "Kicked by host" => "Kicked by host",
                                    "Left party" => "Left party",
                                    _ => socket.CloseStatus?.ToString() ?? "unspecified"
                                };
                                AppLog.Info("Party", $"Socket closed {(int?)socket.CloseStatus} ({reason}).");
                                if ((int?)socket.CloseStatus == 4003)
                                    throw new IOException("The host removed you from the party.");
                                return;
                            }
                            if (result.MessageType != WebSocketMessageType.Text) throw new InvalidDataException();
                            used += result.Count;
                        } while (!result.EndOfMessage);

                        using var doc = JsonDocument.Parse(buffer.AsMemory(0, used));
                        var msg = doc.RootElement;
                        if (msg.GetProperty("type").GetString() == "joined")
                        {
                            var joined = PartyProtocol.Normalize(msg.GetProperty("code").GetString());
                            if (joined == null || (_code != null && _code != joined)) throw new InvalidDataException();
                            _code = joined;
                            _token = Guid.Parse(msg.GetProperty("hostToken").GetString()!).ToString();
                            failures = 0;
                        }
                        await receive(msg);
                    }
                }
                finally
                {
                    lifetime.Cancel();
                    await heartbeat;
                }
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or HttpRequestException)
            {
                if (_stop.IsCancellationRequested) return;
                if (socket.HttpStatusCode == HttpStatusCode.Conflict)
                    throw new IOException(code == null ? "Code in use. Try creating again." : "Party full (12/12).");
                if (socket.HttpStatusCode == HttpStatusCode.NotFound) throw new IOException("Party ended or code not found.");
                if (_token == null || ++failures > 3) throw new IOException("Lost connection to the party.", ex);
                AppLog.Warn("Party", $"Reconnecting, attempt {failures} ({ex.GetType().Name}).");
                status("Reconnecting to the party…");
                await Task.Delay(1000 * failures, _stop.Token);
            }
            finally { _socket = null; }
        }
    }

    private async Task HeartbeatAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(20));
        try
        {
            while (await timer.WaitForNextTickAsync(ct)) await SendAsync(new JsonObject { ["type"] = "ping" });
        }
        catch (OperationCanceledException) { }
    }

    public async Task<bool> SendAsync(JsonObject msg)
    {
        if (msg["type"]?.GetValue<string>() is "kick" or "kick_all" or "transfer_host" or "state_update")
            AppLog.Info("Party", $"Sending {msg["type"]}.");
        var socket = _socket;
        if (socket == null) return false;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await _sendGate.WaitAsync(deadline.Token);
            try
            {
                if (socket.State != WebSocketState.Open) return false;
                await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(msg, PartyJson.Default.JsonObject).AsMemory(),
                    WebSocketMessageType.Text, true, deadline.Token);
                return true;
            }
            finally { _sendGate.Release(); }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or InvalidOperationException)
        {
            socket.Abort();
            return false;
        }
    }

    public async Task LeaveAsync()
    {
        await SendAsync(new JsonObject { ["type"] = "leave" });
        _stop.Cancel();
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(JsonObject))]
internal partial class PartyJson : System.Text.Json.Serialization.JsonSerializerContext;
