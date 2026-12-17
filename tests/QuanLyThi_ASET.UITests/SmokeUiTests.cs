using FluentAssertions;
using Microsoft.Playwright;

namespace QuanLyThi_ASET.UITests;

public sealed class SmokeUiTests
{
    [Fact]
    public async Task HomePage_Should_Render_Institution_Header_When_Live_Url_Configured()
    {
        var baseUrl = Environment.GetEnvironmentVariable("ASET_E2E_BASE_URL");
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            // E2E browser run requires a running server URL in ASET_E2E_BASE_URL (verified in Slice 9 E2E suite).
            return;
        }

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var page = await browser.NewPageAsync();

        var response = await page.GotoAsync(baseUrl);
        response.Should().NotBeNull();
        response!.Ok.Should().BeTrue();

        var content = await page.ContentAsync();
        content.Should().Contain("Học viện Kỹ thuật và Công nghệ An ninh");
    }
}
