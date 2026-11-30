using EquipAI.Utils;
using Microsoft.Playwright;

namespace EquipAI.Pages;

public class FleetPage : BasePage
{
    public FleetPage(IPage page) : base(page) { }

    private ILocator PageTitle => Page.Locator("//h1[@id='fleet-title']");
    private ILocator Message => Page.Locator("//p[@class='page-header__lead']");
    private ILocator ImportBtn => Page.Locator("//a[contains(@href,'/fleet/import')]");
    private ILocator YearLabel => Page.Locator("label[for='fleet-year']");
    private ILocator YearField => Page.Locator("#fleet-year");
    private ILocator YearFieldValue => Page.Locator("#fleet-year .select__value");
    private ILocator YearOptions => Page.Locator("//div[@role='listbox']//*[@role='option']");
    private ILocator SearchInput => Page.Locator("#fleet-search");
    private ILocator Grid => Page.Locator("section.fleet-page table.table");
    private ILocator NextPageBtn => Page.Locator("section.fleet-page button").Filter(new LocatorFilterOptions { HasTextString = "Next" });
    private ILocator PreviousPageBtn => Page.Locator("section.fleet-page button").Filter(new LocatorFilterOptions { HasTextString = "Previous" });

    public async Task OpenAsync()
    {
        await Page.GotoAsync(Config.BaseUrl + "fleet");
        await WaitForLoadedAsync();
    }

    public async Task WaitForLoadedAsync()
    {
        await PageTitle.WaitForAsync();
        await YearField.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
    }

    public async Task<string> GetTitleAsync()
    {
        await PageTitle.WaitForAsync();
        return (await PageTitle.TextContentAsync())?.Trim() ?? string.Empty;
    }

    public async Task<string> GetMessageAsync()
    {
        await Message.WaitForAsync();
        return (await Message.TextContentAsync())?.Trim() ?? string.Empty;
    }

    public Task<bool> IsImportBtnVisibleAsync() => ImportBtn.IsVisibleAsync();
    public Task<bool> IsYearLabelVisibleAsync() => YearLabel.IsVisibleAsync();
    public Task<bool> IsYearFieldVisibleAsync() => YearField.IsVisibleAsync();
    public Task<bool> IsGridVisibleAsync() => Grid.IsVisibleAsync();

    public async Task<string> GetYearFieldValueAsync()
    {
        await YearFieldValue.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        return (await YearFieldValue.InnerTextAsync()).Trim();
    }

    public async Task SelectYearAsync(string year)
    {
        if ((await GetYearFieldValueAsync()).Equals(year, StringComparison.Ordinal))
            return;

        var responseTask = Page.WaitForResponseAsync(
            response => IsFleetYearResponse(response, year),
            new PageWaitForResponseOptions { Timeout = 20_000 });
        await YearField.ClickAsync();
        await YearOptions.Filter(new LocatorFilterOptions { HasTextString = year }).First.ClickAsync();
        await responseTask;
        await YearFieldValue.Filter(new LocatorFilterOptions { HasTextString = year })
            .WaitForAsync(new LocatorWaitForOptions { Timeout = 10_000 });
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
    }

    public async Task<ImportPage> ClickImportBtnAsync()
    {
        await ImportBtn.ClickAsync();
        await Page.WaitForURLAsync(
            url => url.Contains("/fleet/import", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 30_000 });
        var importPage = new ImportPage(Page);
        await importPage.WaitForLoadedAsync();
        return importPage;
    }

    public async Task<bool> IsSearchInputVisibleAsync()
    {
        try
        {
            await SearchInput.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10_000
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

    public async Task<IReadOnlyList<string>> GetGridColumnHeadersAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var headers = await Grid.Locator("thead th").AllInnerTextsAsync();
        return headers
            .Select(NormalizeGridText)
            .Where(header => !string.IsNullOrWhiteSpace(header))
            .ToList();
    }

    public async Task SearchAsync(string text)
    {
        var before = NormalizeGridText(await Grid.Locator("tbody").InnerTextAsync());
        await SearchInput.FillAsync(text);

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (await Grid.Locator(".table__skeleton-bar").CountAsync() > 0)
            {
                await Task.Delay(50);
                continue;
            }

            var current = NormalizeGridText(await Grid.Locator("tbody").InnerTextAsync());
            if (!string.Equals(current, before, StringComparison.Ordinal))
                return;

            await Task.Delay(50);
        }
    }

    public async Task<string> GetGridEmptyMessageAsync()
    {
        var message = Grid.Locator("tbody td");
        await message.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10_000
        });
        return NormalizeGridText(await message.First.InnerTextAsync());
    }

    public async Task ClickGridColumnAsync(string columnName)
    {
        var header = Grid.Locator("thead th").Filter(new LocatorFilterOptions { HasTextString = columnName }).First;
        await header.ScrollIntoViewIfNeededAsync();
        var ariaBefore = await header.GetAttributeAsync("aria-sort");
        var fingerprintBefore = await GetPageFingerprintAsync();
        await header.Locator("button.table__sort").ClickAsync();

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var ariaAfter = await header.GetAttributeAsync("aria-sort");
            if (string.Equals(ariaAfter, ariaBefore, StringComparison.Ordinal))
            {
                await Task.Delay(100);
                continue;
            }

            var fingerprintAfter = await GetPageFingerprintAsync();
            if (fingerprintAfter.Length > 0
                && !string.Equals(fingerprintAfter, fingerprintBefore, StringComparison.Ordinal))
                return;

            await Task.Delay(100);
        }
    }

    public async Task<IReadOnlyList<FleetGridRow>> GetCurrentPageGridRowsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        return await GetGridRowsOnCurrentPageAsync();
    }

    public async Task<IReadOnlyList<FleetGridRow>> GetGridRowsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        while (await CanGoToAdjacentPageAsync(PreviousPageBtn))
        {
            await PreviousPageBtn.EvaluateAsync("el => el.click()");
            await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
            await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        }

        var result = new List<FleetGridRow>();
        while (true)
        {
            result.AddRange(await GetGridRowsOnCurrentPageAsync());
            if (!await CanGoToAdjacentPageAsync(NextPageBtn))
                break;

            await NextPageBtn.EvaluateAsync("el => el.click()");
            await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
            await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        }

        return result;
    }

    private async Task<IReadOnlyList<FleetGridRow>> GetGridRowsOnCurrentPageAsync()
    {
        var rawRows = await Grid.EvaluateAsync<string[][]>(
            """
            table => [...table.querySelectorAll('tbody tr')]
              .map(tr => [...tr.querySelectorAll('td')]
                .map(td => (td.innerText || '').replace(/\u00a0/g, ' ').replace(/\s+/g, ' ').trim()))
              .filter(cells => cells.length > 1 && cells.some(cell => cell.length > 0))
            """);

        return rawRows
            .Select(cells => new FleetGridRow(
                cells.ElementAtOrDefault(0) ?? string.Empty,
                cells.ElementAtOrDefault(1) ?? string.Empty,
                cells.ElementAtOrDefault(2) ?? string.Empty,
                cells.ElementAtOrDefault(3) ?? string.Empty,
                cells.ElementAtOrDefault(4) ?? string.Empty,
                cells.ElementAtOrDefault(5) ?? string.Empty,
                cells.ElementAtOrDefault(6) ?? string.Empty,
                cells.ElementAtOrDefault(7) ?? string.Empty))
            .ToList();
    }

    private async Task<string> GetPageFingerprintAsync()
    {
        var rows = await GetGridRowsOnCurrentPageAsync();
        return string.Join("||", rows.Take(3).Select(row => $"{row.Thc}|{row.IdNumber}|{row.Miles}|{row.Tco2e}"));
    }

    private async Task<bool> CanGoToAdjacentPageAsync(ILocator button)
    {
        if (await button.CountAsync() == 0 || !await button.IsVisibleAsync())
            return false;

        return await button.EvaluateAsync<bool>(
            """
            el => !(
              el.disabled
              || el.hasAttribute('disabled')
              || el.getAttribute('aria-disabled') === 'true'
              || el.classList.contains('disabled')
            )
            """);
    }

    private static bool IsFleetYearResponse(IResponse response, string year)
    {
        if (!response.Ok || !Uri.TryCreate(response.Url, UriKind.Absolute, out var uri))
            return false;

        if (!uri.AbsolutePath.Equals("/api/fleet/vehicles", StringComparison.OrdinalIgnoreCase))
            return false;

        return QueryValue(uri, "Year").Equals(year, StringComparison.Ordinal);
    }

    private static string QueryValue(Uri uri, string key)
    {
        foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0)
                continue;

            var name = Uri.UnescapeDataString(part[..separator]);
            if (!name.Equals(key, StringComparison.OrdinalIgnoreCase))
                continue;

            return Uri.UnescapeDataString(part[(separator + 1)..].Replace("+", " "));
        }

        return string.Empty;
    }

    private static string NormalizeGridText(string value) =>
        System.Text.RegularExpressions.Regex.Replace(value.Replace('\u00A0', ' '), @"\s+", " ").Trim();
}

public sealed class FleetGridRow(
    string Project,
    string Thc,
    string IdNumber,
    string Description,
    string Miles,
    string Assignment,
    string ImportDate,
    string Tco2e)
{
    public string Project { get; } = Project;
    public string Thc { get; } = Thc;
    public string IdNumber { get; } = IdNumber;
    public string Description { get; } = Description;
    public string Miles { get; } = Miles;
    public string Assignment { get; } = Assignment;
    public string ImportDate { get; } = ImportDate;
    public string Tco2e { get; } = Tco2e;
}
