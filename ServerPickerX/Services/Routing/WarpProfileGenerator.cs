using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Org.BouncyCastle.Math.EC.Rfc7748;
using ServerPickerX.Services.Loggers;

namespace ServerPickerX.Services.Routing;

internal sealed class WarpProfileGenerator(HttpClient http, FileLoggerService? log = null)
{
    internal const string Name = "Cloudflare WARP";
    internal const string Registration = "https://api.cloudflareclient.com/v0a5641/reg";
    private const string Alternative = "Import a WireGuard .conf or try again later.";

    internal static HttpClient CreateClient() => new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(8),
        AutomaticDecompression = DecompressionMethods.All
    }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 65536 };

    private void Report(string level, string text) => (log ?? AppLog.Sink)?.Write(level, "WARP", text);

    // Only copy known error categories and numeric codes. Even error bodies can echo a token.
    private static string Summary(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "empty body";
        var code = Regex.Match(body, @"""code""\s*:\s*(-?\d{1,10})").Groups[1].Value;
        string reason = body.ToLowerInvariant() switch
        {
            var b when b.Contains("rate limit") || b.Contains("too many requests") => "rate limit",
            var b when b.Contains("access denied") || b.Contains("forbidden") => "access denied",
            var b when b.Contains("challenge") => "challenge",
            var b when b.Contains("invalid key") => "invalid key",
            var b when b.Contains("invalid registration request") => "invalid registration request",
            var b when b.Contains("invalid request") => "invalid request",
            var b when b.Contains("invalid token") => "invalid credentials",
            var b when b.Contains("<html") => "HTML response",
            _ => "unrecognized response"
        };
        return code.Length == 0 ? reason : $"code {code}, {reason}";
    }

    private async Task<JsonNode?> Send(HttpMethod method, JsonObject payload, CancellationToken token,
        string? id = null, string? credential = null)
    {
        string operation = id == null ? "Registration" : "Activation";
        Report("INFO", operation + " requested.");
        using var request = new HttpRequestMessage(method, id == null ? Registration : $"{Registration}/{id}");
        // Cloudflare validates this version pair and the OS field together.
        request.Headers.Add("CF-Client-Version", "a-6.38.9-5641");
        request.Headers.UserAgent.ParseAdd("1.1.1.1/6.38.9-5641 (Android 16.0.0)");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (credential != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
        request.Content = new StringContent(payload.ToJsonString().Replace("\\u002B", "+"), Encoding.UTF8, "application/json");
        request.Content.Headers.ContentType!.CharSet = "UTF-8";
        using var response = await http.SendAsync(request, token);
        string? ray = response.Headers.TryGetValues("CF-Ray", out var values) ? values.FirstOrDefault() : null;
        if (ray == null || !Regex.IsMatch(ray, @"\A[a-fA-F0-9]{1,32}(-[A-Za-z]{3})?\z")) ray = "absent";
        string status = $"{operation} HTTP {(int)response.StatusCode} · CF-Ray {ray}";
        Report(response.IsSuccessStatusCode ? "INFO" : "WARN", status);
        var body = await response.Content.ReadAsStringAsync(token);
        if (!response.IsSuccessStatusCode)
        {
            string summary = Summary(body);
            Report("WARN", $"Error body: {summary}");
            var reason = (int)response.StatusCode switch
            {
                429 => "rate limited", 403 => "access denied",
                400 => summary.Contains("invalid registration request") ? "invalid registration request" : "request rejected",
                401 => "authorization failed", >= 500 => "service unavailable", _ => "request failed"
            };
            throw new RouteError($"WARP {operation.ToLowerInvariant()} failed (HTTP {(int)response.StatusCode}, {reason}). {Alternative}");
        }
        if (method == HttpMethod.Patch && string.IsNullOrWhiteSpace(body)) return null;
        var root = JsonNode.Parse(body) ?? throw new JsonException();
        if (root["success"]?.GetValue<bool>() == false)
        {
            Report("WARN", $"Error body: {Summary(body)}");
            throw new RouteError($"Cloudflare rejected WARP {operation.ToLowerInvariant()}. {Alternative}");
        }
        return root["result"] ?? root;
    }

    internal static string Endpoint(JsonNode? endpoint)
    {
        if (endpoint is JsonObject fields)
        {
            foreach (var field in new[] { "host", "v4" })
            {
                string? value = fields[field]?.GetValue<string>();
                if (string.IsNullOrEmpty(value)) continue;
                var parts = value.Split(':');
                ushort port = 2408;
                if (parts.Length > 2 || (parts.Length == 2 && !ushort.TryParse(parts[1], out port))) continue;
                if (parts[0].Equals("engage.cloudflareclient.com", StringComparison.OrdinalIgnoreCase) ||
                    Pop.IsPublic(parts[0])) return $"{parts[0]}:{(port == 0 ? 2408 : port)}";
            }
        }
        return "engage.cloudflareclient.com:2408";
    }

    internal async Task<WireProfile> RegisterAsync(bool accepted, CancellationToken token = default)
    {
        if (!accepted) throw new RouteError("Review the WARP terms before registering.");
        byte[] secret = RandomNumberGenerator.GetBytes(32);
        secret[0] &= 248;
        secret[31] = (byte)((secret[31] & 127) | 64);
        try
        {
            var pub = new byte[32];
            X25519.GeneratePublicKey(secret, 0, pub, 0);
            var payload = new JsonObject
            {
                ["key"] = Convert.ToBase64String(pub), ["key_type"] = "curve25519", ["tunnel_type"] = "wireguard",
                ["install_id"] = "", ["fcm_token"] = "", ["serial_number"] = "",
                ["os_version"] = "16.0.0", ["locale"] = "en_US", ["model"] = "ServerPickerPlus",
                ["tos"] = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture)
            };
            var device = await Send(HttpMethod.Post, payload, token) ?? throw new JsonException();
            var config = device["config"];
            if (device["warp_enabled"]?.GetValue<bool>() == false)
            {
                var id = device["id"]?.GetValue<string>() ?? "";
                var auth = device["token"]?.GetValue<string>() ?? "";
                if (!Regex.IsMatch(id, @"\A[a-zA-Z0-9_-]{1,128}\z") || string.IsNullOrWhiteSpace(auth)) throw new JsonException();
                var enabled = await Send(HttpMethod.Patch, new JsonObject { ["warp_enabled"] = true }, token, id, auth);
                if (enabled?["warp_enabled"]?.GetValue<bool>() == false)
                    throw new RouteError($"Cloudflare left WARP disabled. {Alternative}");
                config = enabled?["config"] ?? config;
            }
            var peer = config?["peers"]?[0];
            var address = config?["interface"]?["addresses"]?["v4"]?.GetValue<string>();
            if (address is not ("172.16.0.2" or "172.16.0.2/32")) throw new JsonException();
            var key = Convert.FromBase64String(peer?["public_key"]?.GetValue<string>() ?? "");
            if (key.Length != 32 || key.AsSpan().IndexOfAnyExcept((byte)0) < 0) throw new JsonException();
            var profile = WireProfile.Parse(Name, $"""
                [Interface]
                Address = 172.16.0.2/32
                PrivateKey = {Convert.ToBase64String(secret)}
                MTU = 1280
                [Peer]
                PublicKey = {Convert.ToBase64String(key)}
                Endpoint = {Endpoint(peer?["endpoint"])}
                """);
            Report("INFO", "WireGuard profile received.");
            return profile;
        }
        catch (RouteError ex) { Report("WARN", ex.Message); throw; }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { Report("INFO", "Canceled."); throw; }
        catch (Exception ex)
        {
            string cause = ex switch
            {
                HttpRequestException e => $"network failure ({e.HttpRequestError})",
                OperationCanceledException => "request timed out",
                _ => "unexpected registration response"
            };
            Report("ERROR", $"{cause} · {ex.GetType().Name} (0x{ex.HResult:X8})");
            throw new RouteError($"WARP {cause}. {Alternative}");
        }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }
}
