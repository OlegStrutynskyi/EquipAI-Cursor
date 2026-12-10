using Microsoft.Playwright;

namespace EquipAI.Pages;

public class EditEmissionTypePage : EmissionTypeFormPage
{
    public EditEmissionTypePage(IPage page) : base(page) { }

    private ILocator Subtitle => Page.Locator("//span[@class='page-header__subtitle']");
    private ILocator SaveEmissionTypeBtn => Page.Locator("//button[normalize-space()='Save emission type']");

    public async Task WaitForLoadedAsync()
    {
        await Page.Locator("//h1[contains(@id,'title')]")
            .Filter(new LocatorFilterOptions { HasTextString = "Edit emission type" })
            .WaitForAsync();
    }

    public async Task<string> GetSubtitleAsync()
    {
        await Subtitle.WaitForAsync();
        return (await Subtitle.TextContentAsync())?.Trim() ?? string.Empty;
    }

    public async Task ClickSaveEmissionTypeBtnAsync()
    {
        await SaveEmissionTypeBtn.ClickAsync();
    }

    public async Task<string> SaveAndGetAlertMessageAsync()
    {
        var response = Page.WaitForResponseAsync(
            candidate => candidate.Url.Contains("/api/admin/reference-data/emission-types", StringComparison.OrdinalIgnoreCase)
                         && candidate.Request.Method is "PUT" or "POST",
            new PageWaitForResponseOptions { Timeout = 30_000 });
        await SaveEmissionTypeBtn.ClickAsync();
        await response;
        return await GetAlertMessageAsync();
    }

    public async Task<EmissionTypesPage> SaveEmissionTypeAsync()
    {
        await SaveEmissionTypeBtn.ClickAsync();
        var emissionTypesPage = await ReturnToEmissionTypesAsync();
        await Page.ReloadAsync();
        await emissionTypesPage.WaitForLoadedAsync();
        return emissionTypesPage;
    }

    public Task<bool> IsSaveEmissionTypeBtnVisibleAsync() => SaveEmissionTypeBtn.IsVisibleAsync();
    public Task<bool> IsSaveEmissionTypeBtnEnabledAsync() => SaveEmissionTypeBtn.IsEnabledAsync();
}
