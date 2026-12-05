using ServerPickerX.Constants;
using ServerPickerX.Services.Localizations;
using ServerPickerX.Services.Loggers;
using ServerPickerX.Services.MessageBoxes;
using ServerPickerX.Settings;
using ServerPickerX.Views;
using System;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace ServerPickerX.Services.Versions
{
    public class VersionService : IVersionService
    {
        private readonly ILoggerService _logger;
        private readonly IMessageBoxService _messageBoxService;
        private readonly ILocalizationService _localizationService;
        private readonly HttpClient _httpClient;
        private readonly JsonSetting _jsonSettings;

        public VersionService(
            ILoggerService logger,
            IMessageBoxService messageBoxService,
            ILocalizationService localizationService,
            HttpClient httpClient,
            JsonSetting jsonSettings)
        {
            _logger = logger;
            _messageBoxService = messageBoxService;
            _localizationService = localizationService;
            _httpClient = httpClient;
            _jsonSettings = jsonSettings;
        }

        public async Task CheckVersionAsync()
        {
            VersionCheckResult result = await CheckForUpdatesAsync(isManual: false);
            if (result.Status == VersionCheckStatus.UpdateAvailable)
            {
                await _messageBoxService.ShowMessageBoxWithLinkAsync(
                    _localizationService.GetLocaleValue("MessageBoxInfoTitle"),
                    _localizationService.GetLocaleValue("NewVersionDialogue"),
                    result.ReleaseUrl);
            }
        }

        public async Task<VersionCheckResult> CheckForUpdatesAsync(bool isManual = false, CancellationToken cancellationToken = default)
        {
            string currentVersion = GetCurrentAssemblyVersion();

            if (!isManual && (MainWindow.IsDebugBuild || !_jsonSettings.version_check_on_startup))
            {
                return new VersionCheckResult
                {
                    Status = VersionCheckStatus.Skipped,
                    CurrentVersion = currentVersion,
                    Message = "Startup update check skipped."
                };
            }

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, AppMetadata.ReleasesApiUrl);
                request.Headers.UserAgent.ParseAdd(AppMetadata.UserAgent);
                request.Headers.Accept.ParseAdd("application/vnd.github+json");

                using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    await _logger.LogInfoAsync("Version check: no published releases found on GitHub.");
                    return new VersionCheckResult
                    {
                        Status = VersionCheckStatus.NoReleasesFound,
                        CurrentVersion = currentVersion,
                        ReleaseUrl = AppMetadata.ReleasesUrl,
                        Message = "No published releases are available yet."
                    };
                }

                if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                {
                    await _logger.LogWarningAsync($"Version check rate-limited ({(int)response.StatusCode}).");
                    return new VersionCheckResult
                    {
                        Status = VersionCheckStatus.RateLimited,
                        CurrentVersion = currentVersion,
                        ReleaseUrl = AppMetadata.ReleasesUrl,
                        Message = "GitHub API rate limit reached. Try again later."
                    };
                }

                if (!response.IsSuccessStatusCode)
                {
                    await _logger.LogWarningAsync($"Version check failed with HTTP {(int)response.StatusCode}.");
                    return new VersionCheckResult
                    {
                        Status = VersionCheckStatus.NetworkError,
                        CurrentVersion = currentVersion,
                        ReleaseUrl = AppMetadata.ReleasesUrl,
                        Message = $"Unable to check updates (HTTP {(int)response.StatusCode})."
                    };
                }

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                JsonNode? parsedNode = await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken);

                if (parsedNode is not JsonArray jsonArray || jsonArray.Count == 0)
                {
                    return new VersionCheckResult
                    {
                        Status = VersionCheckStatus.NoReleasesFound,
                        CurrentVersion = currentVersion,
                        ReleaseUrl = AppMetadata.ReleasesUrl,
                        Message = "No releases published yet."
                    };
                }

                string? rawTag = jsonArray[0]?["tag_name"]?.ToString();
                string releaseUrl = jsonArray[0]?["html_url"]?.ToString() ?? AppMetadata.ReleasesUrl;

                if (!TryParseSemanticVersion(rawTag, out Version? latestVersion) || latestVersion == null)
                {
                    await _logger.LogWarningAsync($"Version check encountered invalid release tag: '{rawTag ?? "null"}'.");
                    return new VersionCheckResult
                    {
                        Status = VersionCheckStatus.InvalidReleaseTag,
                        CurrentVersion = currentVersion,
                        LatestVersion = rawTag ?? string.Empty,
                        ReleaseUrl = releaseUrl,
                        Message = "Latest release tag could not be parsed."
                    };
                }

                Version currentParsed = TryParseSemanticVersion(currentVersion, out Version? parsedCurrent) && parsedCurrent != null
                    ? parsedCurrent
                    : new Version(2, 0, 0);

                if (latestVersion > currentParsed)
                {
                    return new VersionCheckResult
                    {
                        Status = VersionCheckStatus.UpdateAvailable,
                        CurrentVersion = currentVersion,
                        LatestVersion = latestVersion.ToString(3),
                        ReleaseUrl = releaseUrl,
                        Message = $"Version {latestVersion.ToString(3)} is available."
                    };
                }

                return new VersionCheckResult
                {
                    Status = VersionCheckStatus.UpToDate,
                    CurrentVersion = currentVersion,
                    LatestVersion = latestVersion.ToString(3),
                    ReleaseUrl = releaseUrl,
                    Message = $"ServerPicker+ {currentVersion} is up to date."
                };
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                await _logger.LogWarningAsync($"Version check skipped due to error: {ex.Message}");
                return new VersionCheckResult
                {
                    Status = VersionCheckStatus.NetworkError,
                    CurrentVersion = currentVersion,
                    ReleaseUrl = AppMetadata.ReleasesUrl,
                    Message = "Could not reach GitHub releases (offline or network unavailable)."
                };
            }
        }

        public static bool TryParseSemanticVersion(string? rawTag, out Version? version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(rawTag))
            {
                return false;
            }

            string normalized = rawTag.Trim().TrimStart('v', 'V');
            int metadataIdx = normalized.IndexOfAny(['-', '+']);
            if (metadataIdx > 0)
            {
                normalized = normalized[..metadataIdx];
            }

            if (!Version.TryParse(normalized, out Version? parsed))
            {
                return false;
            }

            int build = parsed.Build >= 0 ? parsed.Build : 0;
            version = new Version(parsed.Major, parsed.Minor, build);
            return true;
        }

        public static string GetCurrentAssemblyVersion()
        {
            Version? version = typeof(VersionService).Assembly.GetName().Version;
            return version != null ? version.ToString(3) : "2.0.0";
        }
    }
}
