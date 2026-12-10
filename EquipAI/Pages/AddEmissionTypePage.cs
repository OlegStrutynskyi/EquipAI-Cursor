using Microsoft.Playwright;

namespace EquipAI.Pages;

public class AddEmissionTypePage : EmissionTypeFormPage
{
    public AddEmissionTypePage(IPage page) : base(page) { }

    private ILocator CreateEmissionTypeBtn => Page.Locator("//button[normalize-space()='Create emission type']");

    public Task<bool> IsCreateEmissionTypeBtnVisibleAsync() => CreateEmissionTypeBtn.IsVisibleAsync();

    public async Task ClickCreateEmissionTypeBtnAsync()
    {
        await CreateEmissionTypeBtn.ClickAsync();
    }

    public async Task<EmissionTypesPage> CreateEmissionTypeAsync()
    {
        await CreateEmissionTypeBtn.ClickAsync();
        await Page.WaitForURLAsync(
            url => url.Contains("/admin/emission-types", StringComparison.OrdinalIgnoreCase)
                   && !url.Contains("/new", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 60_000 });

        if (Page.Url.Contains("/edit", StringComparison.OrdinalIgnoreCase))
        {
            var editEmissionTypePage = new EditEmissionTypePage(Page);
            await editEmissionTypePage.WaitForLoadedAsync();
            return await editEmissionTypePage.ClickCancelBtnAsync();
        }

        var emissionTypesPage = new EmissionTypesPage(Page);
        await emissionTypesPage.WaitForLoadedAsync();
        return emissionTypesPage;
    }
}
