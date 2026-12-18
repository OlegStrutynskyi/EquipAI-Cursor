using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace EquipAI.Pages;

public class ViewVehiclePage : VehiclePage
{
    public ViewVehiclePage(IPage page) : base(page) { }

    private ILocator BackBtn => Page.Locator("a, button").Filter(new LocatorFilterOptions
    {
        HasTextRegex = new Regex(@"Back\s*$"),
    });
    private ILocator EditBtn => Page.Locator(".page-header__actions button").Filter(new LocatorFilterOptions
    {
        HasTextString = "Edit",
    });
    private ILocator DeleteBtn => Page.Locator(".page-header__actions button").Filter(new LocatorFilterOptions
    {
        HasTextString = "Delete",
    });
    private ILocator HeaderSection => Page.Locator("#admin-vehicle-view-header-heading");
    private ILocator LineItemsSection => Page.Locator("#admin-vehicle-view-lines-heading");
    private ILocator LineItemsTable => Page.Locator("section[aria-labelledby='admin-vehicle-view-lines-heading'] table");
    private ILocator DeleteDialog => Page.Locator("//div[(@role='alertdialog' or @role='dialog') and .//*[normalize-space()='Delete vehicle']]");
    private ILocator DeleteDialogTitle => DeleteDialog.Locator("xpath=.//h2");
    private ILocator DeleteDialogMessage => DeleteDialog.Locator("xpath=.//p[@id='confirm-dialog-message']");
    private ILocator DeleteDialogCancelBtn => DeleteDialog.Locator("xpath=.//button[normalize-space()='Cancel']");
    private ILocator DeleteDialogConfirmBtn => DeleteDialog.Locator("xpath=.//button[normalize-space()='Delete']");

    public new async Task WaitForLoadedAsync()
    {
        await base.WaitForLoadedAsync();
        await LineItemsTable.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (await LineItemsTable.Locator("tbody tr").CountAsync() > 0)
                return;

            await Task.Delay(100);
        }

        throw new TimeoutException("Vehicle line items did not finish loading.");
    }

    public Task<bool> IsBackBtnVisibleAsync() => BackBtn.First.IsVisibleAsync();
    public Task<bool> IsEditBtnVisibleAsync() => EditBtn.IsVisibleAsync();
    public Task<bool> IsDeleteBtnVisibleAsync() => DeleteBtn.IsVisibleAsync();
    public Task<bool> IsHeaderSectionVisibleAsync() => HeaderSection.IsVisibleAsync();
    public Task<bool> IsLineItemsSectionVisibleAsync() => LineItemsSection.IsVisibleAsync();

    public async Task<string> GetFieldAsync(string label)
    {
        var value = Page.Locator($"//dt[normalize-space()='{label}']/following-sibling::dd");
        await value.WaitForAsync();
        return Normalize(await value.InnerTextAsync());
    }

    public async Task<IReadOnlyList<string>> GetLineItemHeadersAsync()
    {
        await LineItemsTable.WaitForAsync();
        var headers = await LineItemsTable.Locator("thead th").AllInnerTextsAsync();
        return headers.Select(Normalize).Where(header => header.Length > 0).ToList();
    }

    public async Task<IReadOnlyList<IReadOnlyList<string>>> GetLineItemRowsAsync()
    {
        await LineItemsTable.WaitForAsync();
        var rows = LineItemsTable.Locator("tbody tr");
        var count = await rows.CountAsync();
        var result = new List<IReadOnlyList<string>>();
        for (var i = 0; i < count; i++)
        {
            var row = rows.Nth(i);
            if (await row.Locator("td.empty-state").CountAsync() > 0)
                continue;

            var cells = await row.Locator("td").AllInnerTextsAsync();
            result.Add(cells.Select(Normalize).ToList());
        }

        return result;
    }

    public async Task<FleetPage> ClickBackBtnAsync()
    {
        await BackBtn.First.ClickAsync();
        await Page.WaitForURLAsync(
            url => Uri.TryCreate(url, UriKind.Absolute, out var uri)
                   && uri.AbsolutePath.TrimEnd('/').Equals("/admin/vehicles", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 20_000 });
        var fleetPage = new FleetPage(Page);
        await fleetPage.WaitForLoadedAsync();
        return fleetPage;
    }

    public async Task<EditVehiclePage> ClickEditBtnAsync()
    {
        await EditBtn.ClickAsync();
        await Page.WaitForURLAsync(
            url => Uri.TryCreate(url, UriKind.Absolute, out var uri)
                   && uri.AbsolutePath.EndsWith("/edit", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 20_000 });
        var editVehiclePage = new EditVehiclePage(Page);
        await editVehiclePage.WaitForLoadedAsync();
        return editVehiclePage;
    }

    public async Task ClickDeleteBtnAsync()
    {
        await DeleteBtn.ClickAsync();
        await DeleteDialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
    }

    public Task<bool> IsDeleteDialogVisibleAsync() => DeleteDialog.IsVisibleAsync();
    public Task<bool> IsDeleteDialogCancelBtnVisibleAsync() => DeleteDialogCancelBtn.IsVisibleAsync();
    public Task<bool> IsDeleteDialogConfirmBtnVisibleAsync() => DeleteDialogConfirmBtn.IsVisibleAsync();

    public async Task<string> GetDeleteDialogTitleAsync()
    {
        await DeleteDialogTitle.WaitForAsync();
        return Normalize(await DeleteDialogTitle.InnerTextAsync());
    }

    public async Task<string> GetDeleteDialogMessageAsync()
    {
        await DeleteDialogMessage.WaitForAsync();
        return Normalize(await DeleteDialogMessage.InnerTextAsync());
    }

    public async Task ClickDeleteDialogCancelBtnAsync()
    {
        await DeleteDialogCancelBtn.ClickAsync();
        await DeleteDialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });
    }

    public async Task ClickDeleteDialogConfirmBtnAsync()
    {
        var deleted = Page.WaitForResponseAsync(
            response => response.Request.Method.Equals("DELETE", StringComparison.OrdinalIgnoreCase)
                        && response.Url.Contains("/api/admin/fleet/vehicles", StringComparison.OrdinalIgnoreCase),
            new PageWaitForResponseOptions { Timeout = 20_000 });
        await DeleteDialogConfirmBtn.ClickAsync();
        var response = await deleted;
        if (!response.Ok)
            throw new InvalidOperationException($"Delete vehicle failed with status {(int)response.Status}.");

        await DeleteDialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });
    }

    private static string Normalize(string? value) =>
        Regex.Replace((value ?? string.Empty).Replace('\u00A0', ' '), @"\s+", " ").Trim();
}
