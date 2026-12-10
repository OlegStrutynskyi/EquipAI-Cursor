using Microsoft.Playwright;

namespace EquipAI.Pages;

public class EmissionTypesPage : BasePage
{
    public EmissionTypesPage(IPage page) : base(page) { }

    private ILocator Message => Page.Locator("//p[@class='page-header__lead']");
    private ILocator AddEmissionTypeBtn => Page.Locator("//button[normalize-space()='Add emission type']");
    private ILocator Grid => Page.Locator("//table[@class='table']");
    private ILocator CodeCells => Page.Locator("//table[@class='table']//tr/td[1]");
    private ILocator DisplayNameCells => Page.Locator("//table[@class='table']//tr/td[2]");
    private ILocator DefaultUnitCells => Page.Locator("//table[@class='table']//tr/td[3]");
    private ILocator DeactivateDialog => Page.Locator(
        "//div[(@role='alertdialog' or @role='dialog' or contains(@class,'modal')) and .//button[contains(normalize-space(),'Deactivate')]]");
    private ILocator DeactivateDialogTitle => DeactivateDialog.Locator("xpath=.//h2");
    private ILocator DeactivateDialogMessage => DeactivateDialog.Locator("xpath=.//p[@id='confirm-dialog-message']");
    private ILocator DeactivateDialogCancelBtn => DeactivateDialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true });
    private ILocator DeactivateDialogConfirmBtn => DeactivateDialog.GetByRole(AriaRole.Button, new() { Name = "Deactivate", Exact = true });
    private ILocator DeactivateBlockedAlert => Page.Locator("app-alert, .alert, [role='alert']")
        .Filter(new LocatorFilterOptions { HasText = "cannot be deactivated" });
    private ILocator DeactivateBlockedDismissBtn => DeactivateBlockedAlert.GetByRole(AriaRole.Button, new() { Name = "Dismiss", Exact = true });
    private ILocator NextPageBtn => Page.Locator("//button[normalize-space()='Next']").First;
    private ILocator SearchInput => Page.Locator("#admin-emission-types-search");

    public async Task OpenAsync()
    {
        var sideMenuPage = new SideMenuPage(Page);
        await sideMenuPage.OpenAsync();
        await sideMenuPage.ClickEmissionTypesAsync();
        await WaitForLoadedAsync();
    }

    public async Task WaitForLoadedAsync()
    {
        await Message.WaitForAsync();
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await Page.Locator("//table[@class='table']//tbody/tr/td[1][normalize-space()!='']")
            .First
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
    }

    public async Task<string> GetMessageAsync()
    {
        await Message.WaitForAsync();
        return (await Message.TextContentAsync())?.Trim() ?? string.Empty;
    }

    public Task<bool> IsAddEmissionTypeBtnVisibleAsync() => AddEmissionTypeBtn.IsVisibleAsync();
    public Task<bool> IsAddEmissionTypeBtnEnabledAsync() => AddEmissionTypeBtn.IsEnabledAsync();
    public Task<bool> IsGridVisibleAsync() => Grid.IsVisibleAsync();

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

    public async Task SearchAsync(string text)
    {
        var before = NormalizeGridText(await Grid.Locator("tbody").InnerTextAsync());
        var response = Page.WaitForResponseAsync(
            response => IsEmissionTypesSearchResponse(response, text),
            new PageWaitForResponseOptions { Timeout = 15_000 });
        await SearchInput.FillAsync(text);
        await response;

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (await IsGridLoadingAsync())
            {
                await Task.Delay(50);
                continue;
            }

            var current = NormalizeGridText(await Grid.Locator("tbody").InnerTextAsync());
            if (current == before)
            {
                await Task.Delay(50);
                continue;
            }

            if (await IsEmptySearchMessageVisibleAsync())
                return;

            var rows = await GetGridRecordsOnCurrentPageAsync();
            if (rows.Count > 0 && rows.All(row => RowContains(row, text)))
                return;

            await Task.Delay(50);
        }

        throw new TimeoutException($"Emission types search for '{text}' did not finish.");
    }

    public async Task<string> GetGridEmptyMessageAsync()
    {
        var message = Grid.Locator("tbody").GetByText(
            "No emission types match your search.",
            new LocatorGetByTextOptions { Exact = true });
        await message.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10_000
        });
        return NormalizeGridText(await message.First.InnerTextAsync());
    }

    private static bool IsEmissionTypesSearchResponse(IResponse response, string text)
    {
        if (!response.Ok || !response.Url.Contains("/api/admin/reference-data/emission-types", StringComparison.OrdinalIgnoreCase))
            return false;

        var query = new Uri(response.Url).Query.TrimStart('?');
        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0)
                continue;

            var key = Uri.UnescapeDataString(part[..separator]);
            var value = Uri.UnescapeDataString(part[(separator + 1)..].Replace("+", " "));
            if (key.Equals("Search", StringComparison.OrdinalIgnoreCase)
                && value.Equals(text, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private async Task<bool> IsEmptySearchMessageVisibleAsync()
    {
        var message = Grid.Locator("tbody").GetByText(
            "No emission types match your search.",
            new LocatorGetByTextOptions { Exact = true });
        return await message.CountAsync() > 0 && await message.First.IsVisibleAsync();
    }

    private static bool RowContains((string Code, string DisplayName, string DefaultUnit) row, string term) =>
        string.Join(' ', row.Code, row.DisplayName, row.DefaultUnit)
            .Contains(term, StringComparison.OrdinalIgnoreCase);

    private static string NormalizeGridText(string value) =>
        System.Text.RegularExpressions.Regex.Replace(value.Replace('\u00A0', ' '), @"\s+", " ").Trim();

    public async Task ClickGridColumnAsync(string columnName)
    {
        var header = Grid.Locator("thead th").Filter(new LocatorFilterOptions { HasTextString = columnName });
        var ariaBefore = await header.GetAttributeAsync("aria-sort");
        var fingerprintBefore = await GetCurrentPageFingerprintAsync();
        var showingBefore = await TryGetShowingRangeAsync();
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

            var refreshDeadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < refreshDeadline)
            {
                var showingAfter = await TryGetShowingRangeAsync();
                var onFirstPage = showingAfter is null || showingAfter.Value.Start == 1;
                var fingerprintAfter = await GetCurrentPageFingerprintAsync();
                if (onFirstPage
                    && fingerprintAfter.Length > 0
                    && !string.Equals(fingerprintAfter, fingerprintBefore, StringComparison.Ordinal))
                {
                    await WaitForGridSettledAsync();
                    return;
                }

                await Task.Delay(100);
            }

            if (showingBefore is null || showingBefore.Value.Start == 1)
            {
                await WaitForGridSettledAsync();
                return;
            }

            break;
        }

        throw new TimeoutException($"Column '{columnName}' sort did not change from '{ariaBefore ?? "none"}'.");
    }

    public async Task<IReadOnlyList<(string Code, string DisplayName, string DefaultUnit)>> GetCurrentPageGridRecordsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        return await GetGridRecordsOnCurrentPageAsync();
    }

    public async Task<IReadOnlyList<(string Code, string DisplayName, string DefaultUnit)>> GetAllGridRecordsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await GoToFirstGridPageAsync();

        var results = new List<(string Code, string DisplayName, string DefaultUnit)>();
        var seenCodes = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var pageRows = await GetGridRecordsOnCurrentPageAsync();
            foreach (var row in pageRows)
            {
                if (seenCodes.Add(row.Code))
                    results.Add(row);
            }

            var firstCode = pageRows.FirstOrDefault().Code ?? string.Empty;
            if (!await TryGoToNextGridPageAsync(firstCode))
                break;
        }

        return results;
    }

    public async Task<IReadOnlyList<string>> GetGridColumnHeadersAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var headers = await Grid.Locator("thead th").AllInnerTextsAsync();
        return headers
            .Select(header => header.Trim())
            .Where(header => !string.IsNullOrWhiteSpace(header)
                             && !header.Equals("Actions", StringComparison.Ordinal))
            .ToList();
    }

    public async Task<IReadOnlyList<string>> GetSortableColumnHeadersAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var headers = await Grid.Locator("thead th:has(button.table__sort)").AllInnerTextsAsync();
        return headers
            .Select(header => header.Trim())
            .Where(header => !string.IsNullOrWhiteSpace(header))
            .ToList();
    }

    public async Task<IReadOnlyList<string[]>> GetCurrentPageCellRowsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        return await ReadCurrentPageCellsAsync();
    }

    public async Task<IReadOnlyList<string[]>> GetAllGridCellRowsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await GoToFirstGridPageAsync();

        var results = new List<string[]>();
        var seenCodes = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var pageRows = await ReadCurrentPageCellsAsync();
            foreach (var row in pageRows)
            {
                var code = row.Length > 0 ? row[0] : string.Empty;
                if (seenCodes.Add(code))
                    results.Add(row);
            }

            var firstCode = pageRows.FirstOrDefault()?.ElementAtOrDefault(0) ?? string.Empty;
            if (!await TryGoToNextGridPageAsync(firstCode))
                break;
        }

        await GoToFirstGridPageAsync();
        return results;
    }

    public async Task<bool> IsCodeInGridAsync(string code)
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await SearchInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });

        var previousSearch = await SearchInput.InputValueAsync();
        try
        {
            if (!previousSearch.Equals(code, StringComparison.Ordinal))
            {
                var response = Page.WaitForResponseAsync(
                    response => IsEmissionTypesSearchResponse(response, code),
                    new PageWaitForResponseOptions { Timeout = 15_000 });
                await SearchInput.FillAsync(code);
                await response;
            }

            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                if (await IsGridLoadingAsync())
                {
                    await Task.Delay(100);
                    continue;
                }

                await GoToFirstGridPageAsync();
                if (await FindCodeAcrossPagesAsync(code))
                    return true;

                await Task.Delay(200);
            }

            return false;
        }
        finally
        {
            await RestoreSearchAsync(previousSearch);
        }
    }

    public async Task<bool> IsDisplayNameInGridAsync(string displayName)
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });

        try
        {
            await Grid.Locator("tbody tr td:nth-child(2)")
                .Filter(new LocatorFilterOptions { HasTextString = displayName })
                .First
                .WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 15_000,
                });
            return true;
        }
        catch (TimeoutException)
        {
            await GoToFirstGridPageAsync();
            return await FindDisplayNameAcrossPagesAsync(displayName);
        }
    }

    private async Task<bool> FindCodeAcrossPagesAsync(string code)
    {
        while (true)
        {
            if (await IsCodeOnCurrentPageAsync(code))
                return true;

            var codes = await CodeCells.AllInnerTextsAsync();
            if (!await TryGoToNextGridPageAsync(codes.FirstOrDefault()?.Trim() ?? string.Empty))
                return false;
        }
    }

    private async Task<bool> FindDisplayNameAcrossPagesAsync(string displayName)
    {
        while (true)
        {
            if (await IsDisplayNameOnCurrentPageAsync(displayName))
                return true;

            if (!await TryGoToNextGridPageAsync(
                    (await CodeCells.AllInnerTextsAsync()).FirstOrDefault()?.Trim() ?? string.Empty))
                return false;
        }
    }

    private async Task<ILocator?> FindRowByCodeAcrossPagesAsync(string code)
    {
        await GoToFirstGridPageAsync();
        while (true)
        {
            var index = await FindRowIndexByCodeOnCurrentPageAsync(code);
            if (index is not null)
                return Grid.Locator("tbody tr").Nth(index.Value);

            var codes = await CodeCells.AllInnerTextsAsync();
            if (!await TryGoToNextGridPageAsync(codes.FirstOrDefault()?.Trim() ?? string.Empty))
                return null;
        }
    }

    private async Task<int?> FindRowIndexByCodeOnCurrentPageAsync(string code)
    {
        var cells = CodeCells;
        var count = await cells.CountAsync();
        for (var i = 0; i < count; i++)
        {
            if (await CellMatchesAsync(cells.Nth(i), code))
                return i;
        }

        return null;
    }

    private async Task<bool> IsCodeOnCurrentPageAsync(string code)
    {
        var cells = CodeCells;
        var count = await cells.CountAsync();
        for (var i = 0; i < count; i++)
        {
            if (await CellMatchesAsync(cells.Nth(i), code))
                return true;
        }

        return false;
    }

    private async Task<bool> IsDisplayNameOnCurrentPageAsync(string displayName)
    {
        var cells = DisplayNameCells;
        var count = await cells.CountAsync();
        for (var i = 0; i < count; i++)
        {
            if (await CellMatchesAsync(cells.Nth(i), displayName))
                return true;
        }

        return false;
    }

    private static async Task<bool> CellMatchesAsync(ILocator cell, string expected)
    {
        var text = (await cell.InnerTextAsync()).Trim();
        if (text.Equals(expected, StringComparison.Ordinal))
            return true;

        var title = (await cell.GetAttributeAsync("title"))?.Trim();
        if (!string.IsNullOrEmpty(title) && title.Equals(expected, StringComparison.Ordinal))
            return true;

        return false;
    }

    private async Task<string> GetCurrentPageFingerprintAsync() =>
        string.Join("|", (await GetGridRecordsOnCurrentPageAsync()).Select(row => row.Code));

    private async Task<(int Start, int End, int Total)?> TryGetShowingRangeAsync()
    {
        var showing = Page.Locator("nav.pagination .pagination__info, .pagination__info").First;
        if (await showing.CountAsync() == 0)
            return null;

        string text;
        try
        {
            text = await showing.InnerTextAsync();
        }
        catch (PlaywrightException)
        {
            return null;
        }

        text = text.Replace('\u00A0', ' ').Replace('–', '-').Replace('—', '-').Replace('−', '-');
        var match = System.Text.RegularExpressions.Regex.Match(
            text,
            @"Showing\s+(\d+)\s*-\s*(\d+)\s+of\s+(\d+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!match.Success)
            return null;

        return (
            int.Parse(match.Groups[1].Value),
            int.Parse(match.Groups[2].Value),
            int.Parse(match.Groups[3].Value));
    }

    private async Task WaitForGridSettledAsync()
    {
        string? previous = null;
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var snapshot = string.Join("|", (await GetGridRecordsOnCurrentPageAsync()).Select(row => row.Code));
            if (previous is not null && snapshot.Length > 0 && snapshot == previous)
                return;

            previous = snapshot;
            await Task.Delay(200);
        }
    }

    private async Task<IReadOnlyList<string[]>> ReadCurrentPageCellsAsync()
    {
        return await Grid.EvaluateAsync<string[][]>(
            """
            table => [...table.querySelectorAll('tbody tr')]
              .filter(tr => !tr.querySelector(':scope > td .table__skeleton-bar'))
              .map(tr => [...tr.querySelectorAll(':scope > td')].map(td => {
                const rendered = (td.innerText || '').replace(/\u00a0/g, ' ').replace(/\s+/g, ' ').trim();
                const title = (td.getAttribute('title') || td.querySelector('[title]')?.getAttribute('title') || '').replace(/\u00a0/g, ' ').replace(/\s+/g, ' ').trim();
                const full = (td.textContent || '').replace(/\u00a0/g, ' ').replace(/\s+/g, ' ').trim();
                return [title, full, rendered].sort((a, b) => b.length - a.length)[0];
              }))
              .filter(cells => cells.length > 0 && cells[0])
            """);
    }

    private async Task<IReadOnlyList<(string Code, string DisplayName, string DefaultUnit)>> GetGridRecordsOnCurrentPageAsync()
    {
        var rows = await ReadCurrentPageCellsAsync();

        return rows
            .Where(cells => cells.Length >= 3)
            .Select(cells => (
                Code: cells[0],
                DisplayName: cells.Length > 1 ? cells[1] : string.Empty,
                DefaultUnit: cells.Length > 2 ? cells[2] : string.Empty))
            .ToList();
    }

    private async Task GoToFirstGridPageAsync()
    {
        var previousBtn = Page.Locator("//button[normalize-space()='Previous']").First;
        for (var i = 0; i < 50; i++)
        {
            if (await previousBtn.CountAsync() == 0
                || !await previousBtn.IsVisibleAsync()
                || !await IsPagerButtonEnabledAsync(previousBtn))
                return;

            var codes = await CodeCells.AllInnerTextsAsync();
            var firstBefore = codes.FirstOrDefault()?.Trim() ?? string.Empty;
            await previousBtn.ClickAsync();
            if (!string.IsNullOrEmpty(firstBefore))
            {
                await CodeCells
                    .Filter(new LocatorFilterOptions { HasTextString = firstBefore })
                    .First
                    .WaitForAsync(new LocatorWaitForOptions
                    {
                        State = WaitForSelectorState.Detached,
                        Timeout = 10_000,
                    });
            }
            else
            {
                await Page.WaitForTimeoutAsync(300);
            }
        }
    }

    private async Task<bool> TryGoToNextGridPageAsync(string firstCodeBefore)
    {
        if (await NextPageBtn.CountAsync() == 0
            || !await NextPageBtn.IsVisibleAsync()
            || !await IsPagerButtonEnabledAsync(NextPageBtn))
            return false;

        await NextPageBtn.ClickAsync();
        if (!string.IsNullOrEmpty(firstCodeBefore))
        {
            try
            {
                await CodeCells
                    .Filter(new LocatorFilterOptions { HasTextString = firstCodeBefore })
                    .First
                    .WaitForAsync(new LocatorWaitForOptions
                    {
                        State = WaitForSelectorState.Detached,
                        Timeout = 10_000,
                    });
            }
            catch (TimeoutException)
            {
                await Page.Locator("//table[@class='table']//tbody/tr/td[1][normalize-space()!='']")
                    .First
                    .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
            }
        }
        else
        {
            await Page.WaitForTimeoutAsync(500);
        }

        return true;
    }

    private static async Task<bool> IsPagerButtonEnabledAsync(ILocator button)
    {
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

    public async Task<bool> IsDefaultUnitInGridAsync(string defaultUnit)
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var defaultUnits = await DefaultUnitCells.AllInnerTextsAsync();
        return defaultUnits.Any(unit => unit.Trim().Equals(defaultUnit, StringComparison.Ordinal));
    }

    public async Task<string> GetDefaultUnitByCodeAsync(string code)
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            await GoToFirstGridPageAsync();
            while (true)
            {
                var codeCells = CodeCells;
                var defaultUnits = DefaultUnitCells;
                var count = await codeCells.CountAsync();
                for (var i = 0; i < count; i++)
                {
                    if (!await CellMatchesAsync(codeCells.Nth(i), code))
                        continue;

                    return (await defaultUnits.Nth(i).InnerTextAsync()).Trim();
                }

                var codes = await CodeCells.AllInnerTextsAsync();
                if (!await TryGoToNextGridPageAsync(codes.FirstOrDefault()?.Trim() ?? string.Empty))
                    break;
            }

            if (DateTime.UtcNow >= deadline)
                break;

            await Task.Delay(250);
        }

        throw new InvalidOperationException($"Code '{code}' was not found in the emission types grid.");
    }

    public async Task<(string Code, string DisplayName)> GetCodeAndDisplayNameAsync(string code)
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await SearchEmissionTypesAsync(code);
        var row = await FindRowByCodeAcrossPagesAsync(code)
            ?? throw new InvalidOperationException($"Code '{code}' was not found in the emission types grid.");
        var codeText = (await row.Locator("td").Nth(0).InnerTextAsync()).Trim();
        var displayName = (await row.Locator("td").Nth(1).InnerTextAsync()).Trim();
        return (codeText, displayName);
    }

    public async Task<AddEmissionTypePage> ClickAddEmissionTypeBtnAsync()
    {
        await AddEmissionTypeBtn.ClickAsync();
        await Page.Locator("//h1[contains(@id,'title')]")
            .Filter(new LocatorFilterOptions { HasTextString = "Add emission type" })
            .WaitForAsync();
        var addEmissionTypePage = new AddEmissionTypePage(Page);
        await Page.Locator("//input[@id='emission-type-code']").WaitForAsync(
            new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        return addEmissionTypePage;
    }

    public async Task<EditEmissionTypePage> ClickEditBtnAsync(string code)
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await SearchEmissionTypesAsync(code);
        var row = await FindRowByCodeAcrossPagesAsync(code)
            ?? throw new InvalidOperationException($"Code '{code}' was not found in the emission types grid.");
        await row.GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();
        var editEmissionTypePage = new EditEmissionTypePage(Page);
        await editEmissionTypePage.WaitForLoadedAsync();
        return editEmissionTypePage;
    }

    public async Task ClickDeactivateBtnAsync(string code)
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await SearchEmissionTypesAsync(code);
        var row = await FindRowByCodeAcrossPagesAsync(code)
            ?? throw new InvalidOperationException($"Code '{code}' was not found in the emission types grid.");
        await row.GetByRole(AriaRole.Button, new() { Name = "Deactivate" }).ClickAsync();
        await DeactivateDialog.Or(DeactivateBlockedAlert).WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
        });
    }

    public async Task<string> GetDeactivateBlockedMessageAsync()
    {
        await DeactivateBlockedAlert.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var content = DeactivateBlockedAlert.Locator(".alert__content, .alert__body");
        var text = await content.CountAsync() > 0
            ? await content.First.InnerTextAsync()
            : await DeactivateBlockedAlert.InnerTextAsync();
        return NormalizeGridText(text);
    }

    public Task<bool> IsDeactivateBlockedDismissBtnVisibleAsync() => DeactivateBlockedDismissBtn.IsVisibleAsync();

    public async Task ClickDeactivateBlockedDismissBtnAsync()
    {
        await DeactivateBlockedDismissBtn.ClickAsync();
        await DeactivateBlockedAlert.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });
    }

    private async Task RestoreSearchAsync(string previousSearch)
    {
        var current = await SearchInput.InputValueAsync();
        if (current.Equals(previousSearch, StringComparison.Ordinal))
            return;

        if (string.IsNullOrEmpty(previousSearch))
        {
            var response = Page.WaitForResponseAsync(
                response => response.Ok
                    && response.Url.Contains("/api/admin/reference-data/emission-types", StringComparison.OrdinalIgnoreCase)
                    && !IsEmissionTypesSearchResponse(response, current),
                new PageWaitForResponseOptions { Timeout = 15_000 });
            await SearchInput.FillAsync(string.Empty);
            try
            {
                await response;
            }
            catch (TimeoutException)
            {
            }

            return;
        }

        var restore = Page.WaitForResponseAsync(
            response => IsEmissionTypesSearchResponse(response, previousSearch),
            new PageWaitForResponseOptions { Timeout = 15_000 });
        await SearchInput.FillAsync(previousSearch);
        await restore;
    }

    private async Task SearchEmissionTypesAsync(string code)
    {
        await SearchInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await SearchInput.FillAsync(code);

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (!await IsGridLoadingAsync() && await IsCodeOnCurrentPageAsync(code))
                return;

            await Task.Delay(200);
        }
    }

    private async Task<bool> IsGridLoadingAsync() =>
        await Page.Locator(".table-wrapper--loading").CountAsync() > 0;

    public async Task<string> GetDeactivateDialogTitleAsync()
    {
        await DeactivateDialogTitle.WaitForAsync();
        return (await DeactivateDialogTitle.TextContentAsync())?.Trim() ?? string.Empty;
    }

    public async Task<string> GetDeactivateDialogMessageAsync()
    {
        await DeactivateDialogMessage.WaitForAsync();
        return (await DeactivateDialogMessage.TextContentAsync())?.Trim() ?? string.Empty;
    }

    public Task<bool> IsDeactivateDialogVisibleAsync() => DeactivateDialog.IsVisibleAsync();
    public Task<bool> IsDeactivateDialogCancelBtnVisibleAsync() => DeactivateDialogCancelBtn.IsVisibleAsync();
    public Task<bool> IsDeactivateDialogConfirmBtnVisibleAsync() => DeactivateDialogConfirmBtn.IsVisibleAsync();

    public async Task ClickDeactivateDialogCancelBtnAsync()
    {
        await DeactivateDialogCancelBtn.ClickAsync();
        await DeactivateDialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });
    }

    public async Task ClickDeactivateDialogConfirmBtnAsync(string code)
    {
        await DeactivateDialogConfirmBtn.ClickAsync();
        await DeactivateDialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });
        var row = Page.Locator($"//table[@class='table']//tr[td[1][normalize-space()='{code}']]");
        await row.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
    }
}
