using MsBox.Avalonia.Enums;
using ServerPickerX.Models;
using ServerPickerX.Services.Localizations;
using ServerPickerX.Services.Loggers;
using ServerPickerX.Services.MessageBoxes;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ServerPickerX.Services.SystemFirewalls
{
    public class WindowsFirewallService : ISystemFirewallService
    {
        private readonly ILoggerService _loggerService;
        private readonly ILocalizationService _localizationService;
        private readonly IMessageBoxService _messageBoxService;
        private readonly IWindowsFirewallPolicyAdapter _policyAdapter;
        private readonly IFirewallOwnershipService _ownershipService;
        private readonly SemaphoreSlim _operationLock = new(1, 1);

        public WindowsFirewallService(
            ILoggerService loggerService,
            ILocalizationService localizationService,
            IMessageBoxService messageBoxService,
            IWindowsFirewallPolicyAdapter policyAdapter,
            IFirewallOwnershipService ownershipService)
        {
            _loggerService = loggerService;
            _localizationService = localizationService;
            _messageBoxService = messageBoxService;
            _policyAdapter = policyAdapter;
            _ownershipService = ownershipService;
        }

        public async Task BlockServersAsync(ObservableCollection<ServerModel> serverModels)
        {
            FirewallOperationResult result = await BlockServersAsync("default", "Default", serverModels.ToList());
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorMessage)
                    ? "One or more servers failed to block."
                    : result.ErrorMessage);
            }
        }

        public async Task UnblockServersAsync(ObservableCollection<ServerModel> serverModels)
        {
            FirewallOperationResult result = await UnblockServersAsync("default", "Default", serverModels.ToList());
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorMessage)
                    ? "One or more servers failed to unblock."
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

                if (!_policyAdapter.IsFirewallAvailable())
                {
                    return new FirewallOperationResult
                    {
                        Succeeded = false,
                        AttemptedCount = servers.Count,
                        ErrorMessage = "Windows Firewall COM interface is unavailable."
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

                    string ruleName = _ownershipService.BuildRuleName(gameId, serverKey);
                    string groupName = _ownershipService.BuildRuleGroup();
                    string description = _ownershipService.BuildRuleDescription(gameId, gameMode, serverKey);

                    try
                    {
                        _policyAdapter.AddOrReplaceOutboundBlockRule(new WindowsFirewallRuleEntry
                        {
                            Name = ruleName,
                            Grouping = groupName,
                            Description = description,
                            RemoteAddresses = string.Join(",", validIps),
                            Enabled = true,
                            IsOutboundBlock = true
                        });

                        succeededCount++;
                    }
                    catch (Exception ex)
                    {
                        await _loggerService.LogErrorAsync($"Failed to add firewall rule for '{serverKey}'", ex.Message);
                        failedItems.Add(new FirewallItemError(serverKey, ex.Message));
                    }
                }

                bool allSucceeded = failedItems.Count == 0;
                return new FirewallOperationResult
                {
                    Succeeded = allSucceeded,
                    AttemptedCount = servers.Count,
                    SucceededCount = succeededCount,
                    FailedItems = failedItems,
                    ErrorMessage = allSucceeded
                        ? string.Empty
                        : $"{failedItems.Count} of {servers.Count} server rules failed to apply."
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await _loggerService.LogErrorAsync("Failed to block servers in Windows Firewall", ex.Message);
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

                if (!_policyAdapter.IsFirewallAvailable())
                {
                    return new FirewallOperationResult
                    {
                        Succeeded = false,
                        AttemptedCount = servers.Count,
                        ErrorMessage = "Windows Firewall COM interface is unavailable."
                    };
                }

                IReadOnlyList<WindowsFirewallRuleEntry> currentRules = _policyAdapter.GetAllRules();
                var ownedByName = currentRules
                    .Select(entry => _ownershipService.TryParseOwnedRule(
                        entry.Name,
                        entry.Grouping,
                        entry.Description,
                        SplitAddresses(entry.RemoteAddresses),
                        entry.Enabled,
                        entry.IsOutboundBlock,
                        out FirewallOwnershipRule? parsed) ? parsed : null)
                    .Where(rule => rule != null)
                    .ToDictionary(rule => rule!.RuleName, rule => rule!, StringComparer.OrdinalIgnoreCase);

                var failedItems = new List<FirewallItemError>();
                int succeededCount = 0;

                foreach (ServerModel server in servers)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string serverKey = GetServerKey(server);
                    string canonicalRuleName = _ownershipService.BuildRuleName(gameId, serverKey);

                    try
                    {
                        if (ownedByName.ContainsKey(canonicalRuleName))
                        {
                            _policyAdapter.RemoveRuleByName(canonicalRuleName);
                        }
                        else
                        {
                            // Fallback: match owned rule by explicit metadata when server key matches this game
                            foreach (FirewallOwnershipRule candidate in ownedByName.Values.Where(r =>
                                         r.GameId.Equals(gameId, StringComparison.OrdinalIgnoreCase) &&
                                         r.ServerKey.Equals(serverKey, StringComparison.OrdinalIgnoreCase)))
                            {
                                _policyAdapter.RemoveRuleByName(candidate.RuleName);
                            }
                        }

                        succeededCount++;
                    }
                    catch (Exception ex)
                    {
                        await _loggerService.LogErrorAsync($"Failed to remove firewall rule for '{serverKey}'", ex.Message);
                        failedItems.Add(new FirewallItemError(serverKey, ex.Message));
                    }
                }

                bool allSucceeded = failedItems.Count == 0;
                return new FirewallOperationResult
                {
                    Succeeded = allSucceeded,
                    AttemptedCount = servers.Count,
                    SucceededCount = succeededCount,
                    FailedItems = failedItems,
                    ErrorMessage = allSucceeded
                        ? string.Empty
                        : $"{failedItems.Count} of {servers.Count} server rules failed to remove."
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await _loggerService.LogErrorAsync("Failed to unblock servers in Windows Firewall", ex.Message);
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
                if (!_policyAdapter.IsFirewallAvailable())
                {
                    return [];
                }

                return InspectOwnedRulesInternal(includeLegacy);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await _loggerService.LogErrorAsync("Failed to inspect Windows Firewall owned rules", ex.Message);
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
                if (!_policyAdapter.IsFirewallAvailable())
                {
                    return new FirewallCleanupResult
                    {
                        Succeeded = false,
                        Errors = [new FirewallItemError("Firewall", "Windows Firewall COM interface is unavailable.")]
                    };
                }

                IReadOnlyList<FirewallOwnershipRule> detected = InspectOwnedRulesInternal(includeLegacy: true);
                var targets = new List<FirewallOwnershipRule>();
                var ambiguousLegacy = new List<FirewallOwnershipRule>();

                foreach (FirewallOwnershipRule rule in detected)
                {
                    if (rule.Origin == FirewallRuleOrigin.ServerPickerPlus)
                    {
                        targets.Add(rule);
                    }
                    else if (rule.Origin == FirewallRuleOrigin.LegacyServerPickerX)
                    {
                        if (includeLegacy && rule.PlatformIdentifier == "LegacyVerified")
                        {
                            targets.Add(rule);
                        }
                        else
                        {
                            ambiguousLegacy.Add(rule);
                        }
                    }
                }

                if (targets.Count == 0)
                {
                    return new FirewallCleanupResult
                    {
                        Succeeded = true,
                        AlreadyAbsentCount = 1,
                        AmbiguousLegacyRules = ambiguousLegacy
                    };
                }

                var removed = new List<string>();
                var errors = new List<FirewallItemError>();

                foreach (FirewallOwnershipRule target in targets)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (_policyAdapter.RemoveRuleByName(target.RuleName))
                        {
                            removed.Add(target.RuleName);
                        }
                    }
                    catch (Exception ex)
                    {
                        await _loggerService.LogErrorAsync($"Failed to remove owned rule '{target.RuleName}'", ex.Message);
                        errors.Add(new FirewallItemError(target.RuleName, ex.Message));
                    }
                }

                // Verify removal by inspecting remaining rules
                HashSet<string> stillPresent = InspectOwnedRulesInternal(includeLegacy)
                    .Select(r => r.RuleName)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (string name in removed.Where(stillPresent.Contains))
                {
                    errors.Add(new FirewallItemError(name, "Rule remained present after removal attempt."));
                }

                return new FirewallCleanupResult
                {
                    Succeeded = errors.Count == 0,
                    RemovedCount = removed.Count(name => !stillPresent.Contains(name)),
                    FailedCount = errors.Count,
                    RemovedRuleNames = removed.Where(name => !stillPresent.Contains(name)).ToList(),
                    AmbiguousLegacyRules = ambiguousLegacy,
                    Errors = errors
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await _loggerService.LogErrorAsync("Failed during application-scoped Windows Firewall cleanup", ex.Message);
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
                if (ruleNames.Count == 0)
                {
                    return new FirewallCleanupResult { Succeeded = true, AlreadyAbsentCount = 0 };
                }

                if (!_policyAdapter.IsFirewallAvailable())
                {
                    return new FirewallCleanupResult
                    {
                        Succeeded = false,
                        Errors = [new FirewallItemError("Firewall", "Windows Firewall COM interface is unavailable.")]
                    };
                }

                // Only permit removing rules verified as ServerPicker+ or legacy Server Picker X
                HashSet<string> allowedNames = InspectOwnedRulesInternal(includeLegacy: true)
                    .Select(r => r.RuleName)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var removed = new List<string>();
                int alreadyAbsent = 0;
                var errors = new List<FirewallItemError>();

                foreach (string ruleName in ruleNames.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!allowedNames.Contains(ruleName))
                    {
                        alreadyAbsent++;
                        continue;
                    }

                    try
                    {
                        if (_policyAdapter.RemoveRuleByName(ruleName))
                        {
                            removed.Add(ruleName);
                        }
                        else
                        {
                            alreadyAbsent++;
                        }
                    }
                    catch (Exception ex)
                    {
                        errors.Add(new FirewallItemError(ruleName, ex.Message));
                    }
                }

                return new FirewallCleanupResult
                {
                    Succeeded = errors.Count == 0,
                    RemovedCount = removed.Count,
                    AlreadyAbsentCount = alreadyAbsent,
                    FailedCount = errors.Count,
                    RemovedRuleNames = removed,
                    Errors = errors
                };
            }
            finally
            {
                _operationLock.Release();
            }
        }

        public Task<bool> IsFirewallAvailableAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_policyAdapter.IsFirewallAvailable());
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
                    ? "Failed to remove all application-owned firewall rules."
                    : detail);
            }

            await _loggerService.LogInfoAsync($"Application-scoped firewall cleanup removed {cleanup.RemovedCount} rule(s).");

            await _messageBoxService.ShowMessageBoxAsync(
                _localizationService.GetLocaleValue("MessageBoxInfoTitle"),
                _localizationService.GetLocaleValue("FirewallResetSuccessDialogue"),
                Icon.Success);
        }

        private List<FirewallOwnershipRule> InspectOwnedRulesInternal(bool includeLegacy)
        {
            var results = new List<FirewallOwnershipRule>();
            foreach (WindowsFirewallRuleEntry entry in _policyAdapter.GetAllRules())
            {
                IReadOnlyList<string> addresses = SplitAddresses(entry.RemoteAddresses);
                if (_ownershipService.TryParseOwnedRule(
                        entry.Name,
                        entry.Grouping,
                        entry.Description,
                        addresses,
                        entry.Enabled,
                        entry.IsOutboundBlock,
                        out FirewallOwnershipRule? ownedRule) && ownedRule != null)
                {
                    results.Add(ownedRule);
                    continue;
                }

                if (includeLegacy &&
                    _ownershipService.IsKnownLegacyRule(
                        entry.Name,
                        entry.Description,
                        addresses,
                        entry.IsOutboundBlock,
                        out FirewallOwnershipRule? legacyRule) && legacyRule != null)
                {
                    results.Add(legacyRule);
                }
            }

            return results;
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

        private static IReadOnlyList<string> SplitAddresses(string? remoteAddresses)
        {
            if (string.IsNullOrWhiteSpace(remoteAddresses))
            {
                return [];
            }

            return remoteAddresses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
    }
}
