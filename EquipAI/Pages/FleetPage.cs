using System.Text.Json;
using System.Text.RegularExpressions;
using EquipAI.Utils;
using Microsoft.Playwright;

namespace EquipAI.Pages;

public class FleetPage : BasePage
{
    public FleetPage(IPage page) : base(page) { }

    private ILocator PageTitle => Page.Locator("h1");
    private ILocator Message => Page.Locator("//p[@class='page-header__lead']");
    private ILocator AddVehicleBtn => Page.Locator("//button[normalize-space()='Add vehicle'] | //a[normalize-space()='Add vehicle']");
    private ILocator SearchInput => Page.Locator("#admin-vehicles-search");
    private ILocator Grid => Page.Locator("table.table").Locator("visible=true").First;
    private ILocator NextPageBtn => Page.Locator("nav.pagination button").Filter(new LocatorFilterOptions { HasTextString = "Next" });
    private ILocator PreviousPageBtn => Page.Locator("nav.pagination button").Filter(new LocatorFilterOptions { HasTextString = "Previous" });
    private ILocator DeleteDialog => Page.Locator("//div[(@role='alertdialog' or @role='dialog') and .//*[normalize-space()='Delete vehicle']]");
    private ILocator DeleteDialogTitle => DeleteDialog.Locator("xpath=.//h2");
    private ILocator DeleteDialogMessage => DeleteDialog.Locator("xpath=.//p[@id='confirm-dialog-message']");
    private ILocator DeleteDialogCancelBtn => DeleteDialog.Locator("xpath=.//button[normalize-space()='Cancel']");
    private ILocator DeleteDialogConfirmBtn => DeleteDialog.Locator("xpath=.//button[normalize-space()='Delete']");

    public async Task OpenAsync()
    {
        await Page.GotoAsync(Config.BaseUrl + "admin/vehicles");
        await WaitForLoadedAsync();
    }

    public async Task WaitForLoadedAsync()
    {
        await PageTitle.First.WaitForAsync();
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await WaitForGridContentAsync();
    }

    private async Task WaitForGridContentAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (await Grid.Locator("tbody tr").CountAsync() > 0)
                return;

            if (await IsGridMessageVisibleAsync("No vehicles yet. Add one to start.")
                || await IsEmptySearchMessageVisibleAsync())
                return;

            await Task.Delay(100);
        }

        throw new TimeoutException("Fleet grid did not finish loading.");
    }

    private async Task<bool> IsGridMessageVisibleAsync(string messageText)
    {
        var message = Grid.Locator("tbody").GetByText(
            messageText,
            new LocatorGetByTextOptions { Exact = true });
        return await message.CountAsync() > 0 && await message.First.IsVisibleAsync();
    }

    public async Task<string> GetTitleAsync()
    {
        await PageTitle.First.WaitForAsync();
        return NormalizeGridText(await PageTitle.First.InnerTextAsync());
    }

    public async Task<string> GetMessageAsync()
    {
        await Message.WaitForAsync();
        return NormalizeGridText(await Message.InnerTextAsync());
    }

    public Task<bool> IsAddVehicleBtnVisibleAsync() => AddVehicleBtn.IsVisibleAsync();
    public Task<bool> IsGridVisibleAsync() => Grid.IsVisibleAsync();

    public async Task<bool> IsSearchInputVisibleAsync()
    {
        try
        {
            await SearchInput.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10_000,
            });
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    public async Task<string> GetSearchPlaceholderAsync() =>
        (await SearchInput.GetAttributeAsync("placeholder"))?.Trim() ?? string.Empty;

    public async Task<bool> IsTagInGridAsync(string tag)
    {
        await SearchAsync(tag);
        return (await GetCurrentPageGridRowsAsync())
            .Any(row => row.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<ViewVehiclePage> ClickViewBtnAsync(string tag)
    {
        await SearchAsync(tag);
        var row = Grid.Locator("tbody tr").Filter(new LocatorFilterOptions { HasTextString = tag }).First;
        await row.Locator("button").Filter(new LocatorFilterOptions { HasTextString = "View" }).ClickAsync();
        await Page.WaitForURLAsync(
            url => Uri.TryCreate(url, UriKind.Absolute, out var uri)
                   && uri.AbsolutePath.StartsWith("/admin/vehicles/", StringComparison.OrdinalIgnoreCase)
                   && !uri.AbsolutePath.EndsWith("/edit", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 20_000 });
        var viewVehiclePage = new ViewVehiclePage(Page);
        await viewVehiclePage.WaitForLoadedAsync();
        return viewVehiclePage;
    }

    public async Task<EditVehiclePage> ClickEditBtnAsync(string tag)
    {
        await SearchAsync(tag);
        var row = Grid.Locator("tbody tr").Filter(new LocatorFilterOptions { HasTextString = tag }).First;
        await row.Locator("button").Filter(new LocatorFilterOptions { HasTextString = "Edit" }).ClickAsync();
        await Page.WaitForURLAsync(
            url => Uri.TryCreate(url, UriKind.Absolute, out var uri)
                   && uri.AbsolutePath.EndsWith("/edit", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 20_000 });
        var editVehiclePage = new EditVehiclePage(Page);
        await editVehiclePage.WaitForLoadedAsync();
        return editVehiclePage;
    }

    public async Task ClickDeleteBtnAsync(string tag)
    {
        await SearchAsync(tag);
        var row = Grid.Locator("tbody tr").Filter(new LocatorFilterOptions { HasTextString = tag }).First;
        await row.Locator("button").Filter(new LocatorFilterOptions { HasTextString = "Delete" }).ClickAsync();
        await DeleteDialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
    }

    public async Task<string> GetDeleteDialogTitleAsync()
    {
        await DeleteDialogTitle.WaitForAsync();
        return NormalizeGridText(await DeleteDialogTitle.InnerTextAsync());
    }

    public async Task<string> GetDeleteDialogMessageAsync()
    {
        await DeleteDialogMessage.WaitForAsync();
        return NormalizeGridText(await DeleteDialogMessage.InnerTextAsync());
    }

    public Task<bool> IsDeleteDialogVisibleAsync() => DeleteDialog.IsVisibleAsync();
    public Task<bool> IsDeleteDialogCancelBtnVisibleAsync() => DeleteDialogCancelBtn.IsVisibleAsync();
    public Task<bool> IsDeleteDialogConfirmBtnVisibleAsync() => DeleteDialogConfirmBtn.IsVisibleAsync();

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

    public async Task ClickAddVehicleAsync()
    {
        await AddVehicleBtn.ClickAsync();
        await Page.WaitForURLAsync("**/admin/vehicles/new**");
        await PageTitle.First.WaitForAsync();
    }

    public async Task SearchAsync(string text)
    {
        if ((await SearchInput.InputValueAsync()).Equals(text, StringComparison.Ordinal))
            await SearchInput.FillAsync(string.Empty);

        var responseTask = Page.WaitForResponseAsync(
            response => IsFleetListResponse(response, ("Search", text)),
            new PageWaitForResponseOptions { Timeout = 15_000 });
        await SearchInput.FillAsync(text);
        var response = await responseTask;
        var expectedTags = await ReadVehicleTagsAsync(response);
        await WaitForGridTagsAsync(expectedTags, emptyWhenNoTags: true);
    }

    public Task<string> GetGridEmptyMessageAsync() =>
        GetGridEmptyMessageAsync("No vehicles match your search.");

    public async Task<string> GetGridEmptyMessageAsync(string expectedMessage)
    {
        var message = Grid.Locator("tbody").GetByText(
            expectedMessage,
            new LocatorGetByTextOptions { Exact = true });
        await message.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10_000,
        });
        return NormalizeGridText(await message.First.InnerTextAsync());
    }

    public async Task<IReadOnlyList<string>> GetGridColumnHeadersAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var headers = await Grid.Locator("thead th").AllInnerTextsAsync();
        return headers
            .Select(NormalizeGridText)
            .Where(header => header.Length > 0)
            .ToList();
    }

    public async Task ClickGridColumnAsync(string columnName)
    {
        var headers = Grid.Locator("thead th");
        var count = await headers.CountAsync();
        ILocator? header = null;
        for (var i = 0; i < count; i++)
        {
            var candidate = headers.Nth(i);
            if (NormalizeGridText(await candidate.InnerTextAsync())
                .Equals(columnName, StringComparison.OrdinalIgnoreCase))
            {
                header = candidate;
                break;
            }
        }

        if (header is null)
            throw new InvalidOperationException($"Fleet column '{columnName}' was not found.");

        await header.ScrollIntoViewIfNeededAsync();
        var responseTask = Page.WaitForResponseAsync(
            response => IsFleetListResponse(response),
            new PageWaitForResponseOptions { Timeout = 15_000 });
        await header.Locator("button.table__sort").ClickAsync();
        var response = await responseTask;
        await WaitForGridTagsAsync(await ReadVehicleTagsAsync(response), emptyWhenNoTags: false);
    }

    public async Task<IReadOnlyList<FleetGridRow>> GetCurrentPageGridRowsAsync() =>
        await ReadGridRowsAsync();

    public async Task<IReadOnlyList<FleetGridRow>> GetGridRowsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        while (await CanGoToAdjacentPageAsync(PreviousPageBtn))
        {
            await PreviousPageBtn.EvaluateAsync("el => el.click()");
            await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        }

        var result = new List<FleetGridRow>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            foreach (var row in await ReadGridRowsAsync())
            {
                if (seen.Add(row.Tag))
                    result.Add(row);
            }

            if (!await CanGoToAdjacentPageAsync(NextPageBtn))
                break;

            var before = string.Join("|", (await ReadGridRowsAsync()).Select(row => row.Tag));
            await NextPageBtn.EvaluateAsync("el => el.click()");
            var deadline = DateTime.UtcNow.AddSeconds(15);
            var changed = false;
            while (DateTime.UtcNow < deadline)
            {
                var after = string.Join("|", (await ReadGridRowsAsync()).Select(row => row.Tag));
                if (!string.Equals(after, before, StringComparison.Ordinal) && after.Length > 0)
                {
                    changed = true;
                    break;
                }

                await Task.Delay(150);
            }

            if (!changed)
                break;
        }

        return result;
    }

    public async Task<IReadOnlyList<FleetGridActions>> GetGridActionsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        while (await CanGoToAdjacentPageAsync(PreviousPageBtn))
        {
            await PreviousPageBtn.EvaluateAsync("el => el.click()");
            await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        }

        var result = new List<FleetGridActions>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            foreach (var row in await ReadGridActionsAsync())
            {
                if (seen.Add(row.Tag))
                    result.Add(row);
            }

            if (!await CanGoToAdjacentPageAsync(NextPageBtn))
                break;

            var before = string.Join("|", (await ReadGridRowsAsync()).Select(row => row.Tag));
            await NextPageBtn.EvaluateAsync("el => el.click()");
            var deadline = DateTime.UtcNow.AddSeconds(15);
            var changed = false;
            while (DateTime.UtcNow < deadline)
            {
                var after = string.Join("|", (await ReadGridRowsAsync()).Select(row => row.Tag));
                if (!string.Equals(after, before, StringComparison.Ordinal) && after.Length > 0)
                {
                    changed = true;
                    break;
                }

                await Task.Delay(150);
            }

            if (!changed)
                break;
        }

        return result;
    }

    private async Task WaitForGridTagsAsync(IReadOnlyList<string> expectedTags, bool emptyWhenNoTags)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (await Grid.Locator(".table__skeleton-bar").CountAsync() > 0)
            {
                await Task.Delay(50);
                continue;
            }

            if (expectedTags.Count == 0)
            {
                if (!emptyWhenNoTags || await IsEmptySearchMessageVisibleAsync())
                    return;
            }
            else
            {
                var actualTags = (await ReadGridRowsAsync()).Select(row => row.Tag).ToList();
                if (actualTags.SequenceEqual(expectedTags))
                    return;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException("Fleet grid did not finish updating.");
    }

    private async Task<bool> IsEmptySearchMessageVisibleAsync()
    {
        var message = Grid.Locator("tbody").GetByText(
            "No vehicles match your search.",
            new LocatorGetByTextOptions { Exact = true });
        return await message.CountAsync() > 0 && await message.First.IsVisibleAsync();
    }

    private async Task<IReadOnlyList<FleetGridRow>> ReadGridRowsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var rawRows = await Grid.EvaluateAsync<string[][]>(
            """
            table => [...table.querySelectorAll('tbody tr')]
              .map(tr => [...tr.querySelectorAll('td')]
                .map(td => (td.innerText || '').replace(/\u00a0/g, ' ').replace(/\s+/g, ' ').trim()))
              .filter(cells => cells.length > 1 && cells.some(cell => cell.length > 0))
            """);

        var headers = (await Grid.Locator("thead th").AllInnerTextsAsync())
            .Select(header => NormalizeGridText(header).ToUpperInvariant())
            .ToList();

        var result = new List<FleetGridRow>();
        foreach (var cells in rawRows)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < cells.Length && i < headers.Count; i++)
                values[headers[i]] = cells[i];

            var tag = Cell(values, "TAG");
            if (string.IsNullOrWhiteSpace(tag))
                continue;

            result.Add(new FleetGridRow(
                Cell(values, "TYPE"),
                tag,
                Cell(values, "DESCRIPTION"),
                Cell(values, "FUEL TYPE"),
                Cell(values, "EMISSION TYPE"),
                Cell(values, "LATEST PROJECT"),
                Cell(values, "LATEST MILES"),
                Cell(values, "LATEST ASSIGNMENT")));
        }

        return result;
    }

    private async Task<IReadOnlyList<FleetGridActions>> ReadGridActionsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var rows = await Grid.EvaluateAsync<string[][]>(
            """
            table => [...table.querySelectorAll('tbody tr')]
              .map(tr => {
                const cells = [...tr.querySelectorAll('td')];
                if (cells.length < 2)
                  return null;
                const tag = (cells[1]?.innerText || '').replace(/\u00a0/g, ' ').replace(/\s+/g, ' ').trim();
                if (!tag)
                  return null;
                const actions = [...cells[cells.length - 1].querySelectorAll('a, button')]
                  .map(el => (el.getAttribute('aria-label') || el.getAttribute('title') || el.innerText || '')
                    .replace(/\u00a0/g, ' ').replace(/\s+/g, ' ').trim())
                  .filter(text => text.length > 0);
                return [tag, ...actions];
              })
              .filter(row => row !== null)
            """);

        return rows
            .Select(row => new FleetGridActions(row[0], row.Skip(1).ToList()))
            .ToList();
    }

    private async Task<bool> CanGoToAdjacentPageAsync(ILocator button)
    {
        if (await button.CountAsync() == 0 || !await button.IsVisibleAsync())
            return false;

        return await button.EvaluateAsync<bool>(
            "el => !el.disabled && el.getAttribute('aria-disabled') !== 'true'");
    }

    private static async Task<IReadOnlyList<string>> ReadVehicleTagsAsync(IResponse response)
    {
        using var document = JsonDocument.Parse(await response.TextAsync());
        if (!document.RootElement.TryGetProperty("vehicles", out var vehicles)
            || vehicles.ValueKind != JsonValueKind.Array)
            return [];

        var tags = new List<string>();
        foreach (var vehicle in vehicles.EnumerateArray())
        {
            if (!vehicle.TryGetProperty("tag", out var tag) || tag.ValueKind != JsonValueKind.String)
                continue;

            var value = tag.GetString();
            if (!string.IsNullOrWhiteSpace(value))
                tags.Add(value);
        }

        return tags;
    }

    private static bool IsFleetListResponse(IResponse response, params (string Key, string Value)[] requiredQuery)
    {
        if (!response.Ok || !Uri.TryCreate(response.Url, UriKind.Absolute, out var uri))
            return false;

        if (!uri.AbsolutePath.Equals("/api/admin/fleet/vehicles", StringComparison.OrdinalIgnoreCase))
            return false;

        if (requiredQuery.Length == 0)
            return true;

        var query = ParseQuery(uri.Query);
        return requiredQuery.All(expected =>
            query.TryGetValue(expected.Key, out var actual)
            && actual.Equals(expected.Value, StringComparison.Ordinal));
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0)
                continue;

            var key = Uri.UnescapeDataString(part[..separator]);
            var value = Uri.UnescapeDataString(part[(separator + 1)..].Replace("+", " "));
            result[key] = value;
        }

        return result;
    }

    private static string Cell(IReadOnlyDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var value) ? value : string.Empty;

    private static string NormalizeGridText(string? text) =>
        Regex.Replace((text ?? string.Empty).Replace('\u00A0', ' '), @"\s+", " ").Trim();
}

public sealed record FleetGridActions(string Tag, IReadOnlyList<string> Actions);

public sealed record FleetGridRow(
    string Type,
    string Tag,
    string Description,
    string FuelType,
    string EmissionType,
    string LatestProject,
    string LatestMiles,
    string LatestAssignment);
