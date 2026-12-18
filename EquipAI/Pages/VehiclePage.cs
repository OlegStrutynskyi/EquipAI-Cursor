using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace EquipAI.Pages;

public class VehiclePage : BasePage
{
    public VehiclePage(IPage page) : base(page) { }

    private ILocator Title => Page.Locator("h1");
    private ILocator Subtitle => Page.Locator(".page-header__subtitle, .page-header__lead");

    public async Task WaitForLoadedAsync()
    {
        await Title.First.WaitForAsync();
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var text = await Page.Locator("main").InnerTextAsync();
            if (!text.Contains("Loading", StringComparison.Ordinal))
            {
                await Subtitle.First.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("Vehicle page did not finish loading.");
    }

    public async Task<string> GetTitleAsync()
    {
        await Title.First.WaitForAsync();
        var raw = (await Title.First.InnerTextAsync()).Replace('\u00A0', ' ');
        var firstLine = raw.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)[0];
        return Normalize(firstLine);
    }

    public async Task<string> GetSubtitleAsync()
    {
        await Subtitle.First.WaitForAsync();
        return Normalize(await Subtitle.First.InnerTextAsync());
    }

    private static string Normalize(string? value) =>
        Regex.Replace((value ?? string.Empty).Replace('\u00A0', ' '), @"\s+", " ").Trim();
}
