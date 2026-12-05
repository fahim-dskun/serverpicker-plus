using MsBox.Avalonia.Enums;
using ServerPickerX.Models;
using ServerPickerX.Services.Localizations;
using ServerPickerX.Services.Loggers;
using ServerPickerX.Services.MessageBoxes;
using ServerPickerX.Services.Processes;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ServerPickerX.Services.SystemFirewalls
{
    public partial class LinuxFirewallService : ISystemFirewallService
    {
        private readonly ILoggerService _loggerService;
        private readonly ILocalizationService _localizationService;
        private readonly IMessageBoxService _messageBoxService;
        private readonly IProcessService _processService;
        private readonly IFirewallOwnershipService _ownershipService;
        private readonly SemaphoreSlim _operationLock = new(1, 1);

        [GeneratedRegex(@"--comment\s+""?(?<comment>[^""\s]+)""?", RegexOptions.Compiled)]
        private static partial Regex CommentRegex();

        [GeneratedRegex(@"-s\s+(?<src>[0-9\.,/]+)", RegexOptions.Compiled)]
        private static partial Regex SourceIpRegex();

        public LinuxFirewallService(
            ILoggerService loggerService,
            ILocalizationService localizationService,
            IMessageBoxService messageBoxService,
            IProcessService processService,
            IFirewallOwnershipService ownershipService)
        {
            _loggerService = loggerService;
            _localizationService = localizationService;
            _messageBoxService = messageBoxService;
            _processService = processService;
            _ownershipService = ownershipService;
        }

        public async Task BlockServersAsync(ObservableCollection<ServerModel> serverModels)
        {
            FirewallOperationResult result = await BlockServersAsync("default", "Default", serverModels.ToList());
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorMessage)
                    ? "One or more servers failed to block on Linux."
                    : result.ErrorMessage);
            }
        }

        public async Task UnblockServersAsync(ObservableCollection<ServerModel> serverModels)
        {
            FirewallOperationResult result = await UnblockServersAsync("default", "Default", serverModels.ToList());
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorMessage)
                    ? "One or more servers failed to unblock on Linux."
                    : result.ErrorMessage);
            }
        }

        public async Task<FirewallOperationResult> BlockServersAsync(
            string gameId,
            string gameMode,
            IReadOnlyList<ServerModel> servers,
            CancellationToken cancellationToken = default)
        {
            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                if (servers.Count == 0)
                {
                    return new FirewallOperationResult { Succeeded = true, AttemptedCount = 0, SucceededCount = 0 };
                }

                if (!await EnsureOwnedChainAsync(cancellationToken))
                {
                    return new FirewallOperationResult
                    {
                        Succeeded = false,
                        AttemptedCount = servers.Count,
                        ErrorMessage = "Failed to initialize ServerPicker+ iptables chain. Ensure iptables and sudo permissions are available."
                    };
                }

                var failedItems = new List<FirewallItemError>();
                int succeededCount = 0;

                foreach (ServerModel server in servers)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string serverKey = GetServerKey(server);
                    IReadOnlyList<string> validIps = _ownershipService.ValidateAndNormalizeIpv4Addresses(
                        server.RelayModels.Select(r => r.IPv4));

                    if (validIps.Count == 0)
                    {
                        failedItems.Add(new FirewallItemError(serverKey, "No valid IPv4 relay addresses were provided."));
                        continue;
                    }

                    string comment = _ownershipService.BuildLinuxComment(gameId, serverKey);
                    await RemoveRulesMatchingCommentAsync(comment, cancellationToken);

                    string ipCsv = string.Join(",", validIps);
                    (int exitCode, _, string stdErr) = await RunIptablesAsync(
                        ["-A", FirewallOwnershipService.LinuxChainName, "-s", ipCsv, "-m", "comment", "--comment", comment, "-j", "DROP"],
                        cancellationToken);

                    if (exitCode == 0)
                    {
                        succeededCount++;
                    }
                    else
                    {
                        await _loggerService.LogWarningAsync($"iptables block failed for '{serverKey}': {stdErr}");
                        failedItems.Add(new FirewallItemError(serverKey, string.IsNullOrWhiteSpace(stdErr) ? $"iptables exited with {exitCode}" : stdErr));
                    }
                }

                return new FirewallOperationResult
                {
                    Succeeded = failedItems.Count == 0,
                    AttemptedCount = servers.Count,
                    SucceededCount = succeededCount,
                    FailedItems = failedItems,
                    ErrorMessage = failedItems.Count == 0 ? string.Empty : $"{failedItems.Count} of {servers.Count} Linux firewall rules failed."
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await _loggerService.LogErrorAsync("Failed to block servers via iptables", ex.Message);
                return new FirewallOperationResult
                {
                    Succeeded = false,
                    AttemptedCount = servers.Count,
                    ErrorMessage = ex.Message
                };
            }
            finally
            {
                _operationLock.Release();
            }
        }

        public async Task<FirewallOperationResult> UnblockServersAsync(
            string gameId,
            string gameMode,
            IReadOnlyList<ServerModel> servers,
            CancellationToken cancellationToken = default)
        {
            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                if (servers.Count == 0)
                {
                    return new FirewallOperationResult { Succeeded = true, AttemptedCount = 0, SucceededCount = 0 };
                }

                var failedItems = new List<FirewallItemError>();
                int succeededCount = 0;

                foreach (ServerModel server in servers)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string serverKey = GetServerKey(server);
                    string comment = _ownershipService.BuildLinuxComment(gameId, serverKey);

                    bool removed = await RemoveRulesMatchingCommentAsync(comment, cancellationToken);
                    if (removed)
                    {
                        succeededCount++;
                    }
                    else
                    {
                        // Also try removing legacy direct INPUT rule matching exact validated IPs if present
                        IReadOnlyList<string> validIps = _ownershipService.ValidateAndNormalizeIpv4Addresses(
                            server.RelayModels.Select(r => r.IPv4));
                        if (validIps.Count > 0)
                        {
                            string ipCsv = string.Join(",", validIps);
                            await RunIptablesAsync(["-D", "INPUT", "-s", ipCsv, "-j", "DROP"], cancellationToken);
                        }

                        succeededCount++;
                    }
                }

                return new FirewallOperationResult
                {
                    Succeeded = failedItems.Count == 0,
                    AttemptedCount = servers.Count,
                    SucceededCount = succeededCount,
                    FailedItems = failedItems
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await _loggerService.LogErrorAsync("Failed to unblock servers via iptables", ex.Message);
                return new FirewallOperationResult
                {
                    Succeeded = false,
                    AttemptedCount = servers.Count,
                    ErrorMessage = ex.Message
                };
            }
            finally
            {
                _operationLock.Release();
            }
        }

        public async Task<IReadOnlyList<FirewallOwnershipRule>> GetOwnedRulesAsync(
            bool includeLegacy = true,
            CancellationToken cancellationToken = default)
        {
            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                return await InspectOwnedChainRulesAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await _loggerService.LogErrorAsync("Failed to inspect Linux iptables rules", ex.Message);
                return [];
            }
            finally
            {
                _operationLock.Release();
            }
        }

        public async Task<FirewallCleanupResult> RemoveAllOwnedRulesAsync(
            bool includeLegacy = false,
            CancellationToken cancellationToken = default)
        {
            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                IReadOnlyList<FirewallOwnershipRule> existing = await InspectOwnedChainRulesAsync(cancellationToken);
                if (existing.Count == 0)
                {
                    // Ensure jump/chain are cleanly removed if present
                    await DetachAndDeleteChainAsync(cancellationToken);
                    return new FirewallCleanupResult { Succeeded = true, AlreadyAbsentCount = 1 };
                }

                (int flushExit, _, string flushErr) = await RunIptablesAsync(["-F", FirewallOwnershipService.LinuxChainName], cancellationToken);
                if (flushExit != 0)
                {
                    return new FirewallCleanupResult
                    {
                        Succeeded = false,
                        FailedCount = existing.Count,
                        Errors = [new FirewallItemError(FirewallOwnershipService.LinuxChainName, flushErr)]
                    };
                }

                await DetachAndDeleteChainAsync(cancellationToken);

                IReadOnlyList<FirewallOwnershipRule> remaining = await InspectOwnedChainRulesAsync(cancellationToken);
                return new FirewallCleanupResult
                {
                    Succeeded = remaining.Count == 0,
                    RemovedCount = existing.Count - remaining.Count,
                    FailedCount = remaining.Count,
                    RemovedRuleNames = existing.Select(r => r.RuleName).ToList(),
                    Errors = remaining.Select(r => new FirewallItemError(r.RuleName, "Rule remained after chain flush.")).ToList()
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await _loggerService.LogErrorAsync("Failed during application-scoped Linux firewall cleanup", ex.Message);
                return new FirewallCleanupResult
                {
                    Succeeded = false,
                    Errors = [new FirewallItemError("Cleanup", ex.Message)]
                };
            }
            finally
            {
                _operationLock.Release();
            }
        }

        public async Task<FirewallCleanupResult> RemoveRulesByNamesAsync(
            IReadOnlyList<string> ruleNames,
            CancellationToken cancellationToken = default)
        {
            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                int removedCount = 0;
                int alreadyAbsent = 0;
                var removedNames = new List<string>();
                var errors = new List<FirewallItemError>();

                foreach (string name in ruleNames.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!name.StartsWith(FirewallOwnershipService.LinuxCommentPrefix, StringComparison.Ordinal))
                    {
                        alreadyAbsent++;
                        continue;
                    }

                    bool removed = await RemoveRulesMatchingCommentAsync(name, cancellationToken);
                    if (removed)
                    {
                        removedCount++;
                        removedNames.Add(name);
                    }
                    else
                    {
                        alreadyAbsent++;
                    }
                }

                return new FirewallCleanupResult
                {
                    Succeeded = errors.Count == 0,
                    RemovedCount = removedCount,
                    AlreadyAbsentCount = alreadyAbsent,
                    RemovedRuleNames = removedNames,
                    Errors = errors
                };
            }
            finally
            {
                _operationLock.Release();
            }
        }

        public async Task<bool> IsFirewallAvailableAsync(CancellationToken cancellationToken = default)
        {
            (int exitCode, _, _) = await RunIptablesAsync(["--version"], cancellationToken);
            return exitCode == 0;
        }

        public async Task ResetFirewallAsync()
        {
            bool confirmed = await _messageBoxService.ShowMessageBoxConfirmationAsync(
                _localizationService.GetLocaleValue("MessageBoxInfoTitle"),
                _localizationService.GetLocaleValue("FirewallResetConfirmDialogue"),
                Icon.Warning);

            if (!confirmed)
            {
                return;
            }

            FirewallCleanupResult cleanup = await RemoveAllOwnedRulesAsync(includeLegacy: false);
            if (!cleanup.Succeeded)
            {
                string detail = string.Join("; ", cleanup.Errors.Select(e => e.Message));
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(detail)
                    ? "Failed to remove all ServerPicker+ iptables rules."
                    : detail);
            }

            await _loggerService.LogInfoAsync($"Application-scoped iptables cleanup removed {cleanup.RemovedCount} rule(s).");

            await _messageBoxService.ShowMessageBoxAsync(
                _localizationService.GetLocaleValue("MessageBoxInfoTitle"),
                _localizationService.GetLocaleValue("FirewallResetSuccessDialogue"),
                Icon.Success);
        }

        private async Task<bool> EnsureOwnedChainAsync(CancellationToken cancellationToken)
        {
            // Check if chain exists
            (int listExit, _, _) = await RunIptablesAsync(["-L", FirewallOwnershipService.LinuxChainName, "-n"], cancellationToken);
            if (listExit != 0)
            {
                (int newExit, _, string err) = await RunIptablesAsync(["-N", FirewallOwnershipService.LinuxChainName], cancellationToken);
                if (newExit != 0)
                {
                    await _loggerService.LogWarningAsync($"Unable to create iptables chain {FirewallOwnershipService.LinuxChainName}: {err}");
                    return false;
                }
            }

            // Ensure INPUT jumps to SERVERPICKER_PLUS
            (int checkJumpExit, _, _) = await RunIptablesAsync(["-C", "INPUT", "-j", FirewallOwnershipService.LinuxChainName], cancellationToken);
            if (checkJumpExit != 0)
            {
                (int addJumpExit, _, string err) = await RunIptablesAsync(["-I", "INPUT", "1", "-j", FirewallOwnershipService.LinuxChainName], cancellationToken);
                if (addJumpExit != 0)
                {
                    await _loggerService.LogWarningAsync($"Unable to hook iptables chain {FirewallOwnershipService.LinuxChainName} into INPUT: {err}");
                    return false;
                }
            }

            return true;
        }

        private async Task DetachAndDeleteChainAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                (int checkExit, _, _) = await RunIptablesAsync(["-C", "INPUT", "-j", FirewallOwnershipService.LinuxChainName], cancellationToken);
                if (checkExit != 0)
                {
                    break;
                }

                (int delExit, _, _) = await RunIptablesAsync(["-D", "INPUT", "-j", FirewallOwnershipService.LinuxChainName], cancellationToken);
                if (delExit != 0)
                {
                    break;
                }
            }

            await RunIptablesAsync(["-X", FirewallOwnershipService.LinuxChainName], cancellationToken);
        }

        private async Task<List<FirewallOwnershipRule>> InspectOwnedChainRulesAsync(CancellationToken cancellationToken)
        {
            (int exitCode, string stdOut, _) = await RunIptablesAsync(["-S", FirewallOwnershipService.LinuxChainName], cancellationToken);
            if (exitCode != 0 || string.IsNullOrWhiteSpace(stdOut))
            {
                return [];
            }

            var rules = new List<FirewallOwnershipRule>();
            foreach (string line in stdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!line.StartsWith($"-A {FirewallOwnershipService.LinuxChainName}", StringComparison.Ordinal))
                {
                    continue;
                }

                Match commentMatch = CommentRegex().Match(line);
                if (!commentMatch.Success)
                {
                    continue;
                }

                string comment = commentMatch.Groups["comment"].Value;
                if (!comment.StartsWith(FirewallOwnershipService.LinuxCommentPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                string[] parts = comment[FirewallOwnershipService.LinuxCommentPrefix.Length..].Split(':');
                string gameId = parts.Length > 0 ? parts[0] : string.Empty;
                string serverKey = parts.Length > 1 ? parts[1] : string.Empty;

                Match ipMatch = SourceIpRegex().Match(line);
                IReadOnlyList<string> ips = ipMatch.Success
                    ? _ownershipService.ValidateAndNormalizeIpv4Addresses(ipMatch.Groups["src"].Value.Split(','))
                    : [];

                rules.Add(new FirewallOwnershipRule
                {
                    RuleName = comment,
                    RuleGroup = FirewallOwnershipService.RuleGroupName,
                    Description = line,
                    Origin = FirewallRuleOrigin.ServerPickerPlus,
                    GameId = gameId,
                    ServerKey = serverKey,
                    RemoteAddresses = ips,
                    IsEnabled = true,
                    PlatformIdentifier = "iptables"
                });
            }

            return rules;
        }

        private async Task<bool> RemoveRulesMatchingCommentAsync(string comment, CancellationToken cancellationToken)
        {
            (int exitCode, string stdOut, _) = await RunIptablesAsync(["-S", FirewallOwnershipService.LinuxChainName], cancellationToken);
            if (exitCode != 0 || string.IsNullOrWhiteSpace(stdOut))
            {
                return false;
            }

            bool removedAny = false;
            foreach (string line in stdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!line.Contains(comment, StringComparison.Ordinal))
                {
                    continue;
                }

                Match ipMatch = SourceIpRegex().Match(line);
                if (!ipMatch.Success)
                {
                    continue;
                }

                (int delExit, _, _) = await RunIptablesAsync(
                    ["-D", FirewallOwnershipService.LinuxChainName, "-s", ipMatch.Groups["src"].Value, "-m", "comment", "--comment", comment, "-j", "DROP"],
                    cancellationToken);
                if (delExit == 0)
                {
                    removedAny = true;
                }
            }

            return removedAny;
        }

        private async Task<(int ExitCode, string StdOut, string StdErr)> RunIptablesAsync(
            IReadOnlyList<string> args,
            CancellationToken cancellationToken)
        {
            using Process process = _processService.CreateProcess("sudo");
            process.StartInfo.ArgumentList.Add("iptables");
            foreach (string arg in args)
            {
                process.StartInfo.ArgumentList.Add(arg);
            }

            process.Start();
            Task<string> stdOutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            Task<string> stdErrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            string stdOut = (await stdOutTask).Trim();
            string stdErr = (await stdErrTask).Trim();
            return (process.ExitCode, stdOut, stdErr);
        }

        private static string GetServerKey(ServerModel server)
        {
            if (server.Name.Equals("cluster", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(server.Description))
            {
                return server.Description;
            }

            return !string.IsNullOrWhiteSpace(server.Name) ? server.Name : server.Description;
        }
    }
}
