using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Org.BouncyCastle.Math.EC.Rfc7748;

namespace ServerPickerX.Services.Routing;

// Consumer registration is not a versioned public contract. Never retry silently,
// send a private key, accept a redirect or adopt routes or scripts from a response.
internal sealed class WarpProfileGenerator(HttpClient http)
{
    internal const string Name = "Cloudflare WARP";
    private const string Registration = "https://api.cloudflareclient.com/v0a5641/reg";
    private const string Fallback = "Cloudflare WARP registration is unavailable. Import a WireGuard .conf or try again later.";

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
                ["locale"] = "en_US", ["model"] = "ServerPickerPlus",
                ["tos"] = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)
            };
            using var request = new HttpRequestMessage(HttpMethod.Post, Registration);
            request.Headers.UserAgent.ParseAdd("ServerPickerPlus/1.2.1");
            request.Content = new StringContent(payload.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
            using var response = await http.SendAsync(request, token);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new RouteError("Cloudflare is limiting registrations. Try again later or import a .conf.");
            if (!response.IsSuccessStatusCode) throw new RouteError(Fallback);
            var root = JsonNode.Parse(await response.Content.ReadAsStringAsync(token));
            var config = (root?["result"] ?? root)?["config"];
            string? publicKey = config?["peers"]?[0]?["public_key"]?.GetValue<string>();
            string? address = config?["interface"]?["addresses"]?["v4"]?.GetValue<string>();
            if (publicKey == null || address is not ("172.16.0.2" or "172.16.0.2/32")) throw new RouteError(Fallback);
            var key = Convert.FromBase64String(publicKey);
            if (key.Length != 32 || key.AsSpan().IndexOfAnyExcept((byte)0) < 0) throw new RouteError(Fallback);
            return WireProfile.Parse(Name, $"""
                [Interface]
                Address = 172.16.0.2/32
                PrivateKey = {Convert.ToBase64String(secret)}
                MTU = 1280
                [Peer]
                PublicKey = {Convert.ToBase64String(key)}
                Endpoint = engage.cloudflareclient.com:2408
                """);
        }
        catch (RouteError) { throw; }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception) { throw new RouteError(Fallback); }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }
}
