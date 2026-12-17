using System.Text;
using Moq;
using ServerPickerX.Services.Versions;
using Velopack.Logging;
using Velopack.Sources;
using Xunit;

namespace ServerPickerX.Tests.Services.Versions;

public class UpdateFeedTests
{
    private static async Task<string> Latest(bool beta, IFileDownloader? downloader = null)
    {
        var feed = await WindowsUpdater.Source(beta, downloader)
            .GetReleaseFeed(Mock.Of<IVelopackLogger>(), "ServerPickerPlus", "win");
        return feed.Assets.Max(a => a.Version)!.ToString();
    }

    [Fact]
    public async Task GitHubPromotionRequiresNoTagOrAssetChanges()
    {
        bool testing = true;
        string Get(string url)
        {
            if (url.Contains("api.github.com"))
                return $$"""
                [
                  {"tag_name":"v1.2","prerelease":{{(testing ? "true" : "false")}},"published_at":"2026-12-16T00:00:00Z",
                   "assets":[{"name":"releases.win.json","browser_download_url":"https://example.org/1.2.0","url":"https://example.org/1.2.0"}]},
                  {"tag_name":"v1.1.0","prerelease":false,"published_at":"2026-12-14T00:00:00Z",
                   "assets":[{"name":"releases.win.json","browser_download_url":"https://example.org/1.1.0","url":"https://example.org/1.1.0"}]}
                ]
                """;
            var version = url.Split('/').Last();
            return $$"""
                {"Assets":[{"PackageId":"ServerPickerPlus","Version":"{{version}}","Type":"Full","FileName":"ServerPickerPlus-{{version}}-full.nupkg","SHA1":"0000000000000000000000000000000000000000","Size":1}]}
                """;
        }
        var files = new Mock<IFileDownloader>();
        files.Setup(x => x.DownloadString(It.IsAny<string>(), It.IsAny<IDictionary<string,string>>(), It.IsAny<double>()))
            .Returns((string url, IDictionary<string,string> _, double _) => Task.FromResult(Get(url)));
        files.Setup(x => x.DownloadBytes(It.IsAny<string>(), It.IsAny<IDictionary<string,string>>(), It.IsAny<double>()))
            .Returns((string url, IDictionary<string,string> _, double _) => Task.FromResult(Encoding.UTF8.GetBytes(Get(url))));
        Assert.Equal("1.1.0", await Latest(false, files.Object));
        Assert.Equal("1.2.0", await Latest(true, files.Object));
        testing = false;
        Assert.Equal("1.2.0", await Latest(false, files.Object));
    }

#if LIVE_UPDATER
    [Fact]
    public async Task VerifyPublishedChannels()
    {
        Assert.Equal("1.1.0", await Latest(false));
        Assert.Equal("1.2.2", await Latest(true));
    }
#endif
}
