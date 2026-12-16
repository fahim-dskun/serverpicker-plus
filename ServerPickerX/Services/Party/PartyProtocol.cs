using System;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ServerPickerX.Services.Party;

internal static partial class PartyProtocol
{
    public const string DefaultUrl = "wss://serverpicker-party.fahimzzmn93.workers.dev";
    public const string LinkPrefix = "serverpickerplus://join/";

    [GeneratedRegex(@"\A[A-HJKMNP-Z2-9]{3}-?[A-HJKMNP-Z2-9]{3}\z")]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"\A[a-z][a-z0-9_-]{0,47}\z")]
    private static partial Regex IdPattern();

    public static string? Normalize(string? input)
    {
        if (input == null || input.Length > 64 || input.Any(c => c > 127)) return null;
        string code = input.StartsWith(LinkPrefix, StringComparison.OrdinalIgnoreCase)
            ? input[LinkPrefix.Length..] : input;
        code = code.ToUpperInvariant();
        return CodePattern().IsMatch(code) ? code.Replace("-", "") : null;
    }

    public static Uri Endpoint(string server, string? code)
    {
        string url = string.IsNullOrWhiteSpace(server) ? DefaultUrl : server.Trim().TrimEnd('/');
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            !(uri.Scheme == "wss" || (uri.Scheme == "ws" && uri.IsLoopback)) ||
            uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "" ||
            (code != null && code != Normalize(code)))
            throw new ArgumentException("Use a secure wss:// party URL or ws://localhost for testing.");
        return new Uri(url + "/" + (code ?? "create"));
    }

    public static bool ValidName(string? name) => !string.IsNullOrWhiteSpace(name) &&
        name.Trim().Length <= 32 && !name.Any(char.IsControl);

    public static bool ValidId(string? id) => id != null && IdPattern().IsMatch(id);

    public static PartyState? ParseState(JsonElement message)
    {
        if (message.ValueKind != JsonValueKind.Object || message.EnumerateObject().Count() != 4 ||
            !message.TryGetProperty("type", out var type) || type.ToString() != "state_update" ||
            !message.TryGetProperty("revision", out var rev) || rev.ValueKind != JsonValueKind.Number ||
            !rev.TryGetInt64(out var revision) || revision <= 0 ||
            !message.TryGetProperty("gameId", out var game) || game.ValueKind != JsonValueKind.String ||
            !ValidId(game.GetString()) || !message.TryGetProperty("blockedClusterIds", out var ids) ||
            ids.ValueKind != JsonValueKind.Array || ids.GetArrayLength() > 256) return null;
        var keys = ids.EnumerateArray().Select(id => id.ValueKind == JsonValueKind.String ? id.GetString()! : "").ToArray();
        if (!keys.All(ValidId) || keys.Distinct().Count() != keys.Length) return null;
        return new PartyState(revision, game.GetString()!, keys);
    }
}

internal sealed record PartyState(long Revision, string GameId, string[] BlockedClusterIds);

internal sealed class PartySession
{
    public string Id { get; set; } = "";
    public bool IsHost { get; private set; }
    public bool Paused { get; set; }
    public PartyState? Latest { get; private set; }

    public bool SetHost(string hostId)
    {
        bool wasHost = IsHost;
        IsHost = Id == hostId;
        if (IsHost) Paused = false;
        return wasHost != IsHost;
    }

    public bool Receive(PartyState state)
    {
        if (Latest != null && state.Revision <= Latest.Revision) return false;
        Latest = state;
        return !Paused && !IsHost;
    }
}
