using System.Globalization;
using Microsoft.Playwright;

namespace EquipAI.Pages;

public class ProjectsPage : BasePage
{
    public ProjectsPage(IPage page) : base(page) { }

    private ILocator PageTitle => Page.Locator("//h1[contains(@id,'title')]")
        .Filter(new LocatorFilterOptions { HasTextString = "Projects" });
    private ILocator SynchronizeFromProcoreBtn => Page.Locator("//button[normalize-space()='Synchronize from Procore']");
    private ILocator SynchDate => Page.Locator("//span[@class='text-muted']");
    private ILocator SearchInput => Page.Locator("//input[@id='admin-projects-search']");
    private ILocator Grid => Page.Locator("table.table");
    private ILocator NextPageBtn => Page.Locator(
        "//nav[contains(@class,'pagination')]//button[@aria-label='Next page' or normalize-space()='Next']");
    private ILocator PreviousPageBtn => Page.Locator(
        "//nav[contains(@class,'pagination')]//button[@aria-label='Previous page' or normalize-space()='Previous']");

    public async Task OpenAsync()
    {
        var sideMenuPage = new SideMenuPage(Page);
        await sideMenuPage.OpenAsync();
        await sideMenuPage.ClickProjectsAsync();
        await WaitForLoadedAsync();
    }

    public async Task WaitForLoadedAsync()
    {
        await PageTitle.WaitForAsync();
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await WaitForGridDataAsync();
    }

    public Task<bool> IsSynchronizeFromProcoreBtnVisibleAsync() => SynchronizeFromProcoreBtn.IsVisibleAsync();
    public Task<bool> IsSynchronizeFromProcoreBtnEnabledAsync() => SynchronizeFromProcoreBtn.IsEnabledAsync();
    public Task<bool> IsSynchDateVisibleAsync() => SynchDate.IsVisibleAsync();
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
        var response = Page.WaitForResponseAsync(
            response => IsProjectsSearchResponse(response, text),
            new PageWaitForResponseOptions { Timeout = 15_000 });
        await SearchInput.FillAsync(text);
        await response;
        await WaitForGridDataAsync();
    }

    public async Task<string> GetGridEmptyMessageAsync()
    {
        var message = Grid.Locator("tbody").GetByText("No projects match your search.", new LocatorGetByTextOptions
        {
            Exact = true
        });
        await message.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10_000
        });
        return CollapseWhitespace(await message.First.InnerTextAsync());
    }

    private static bool IsProjectsSearchResponse(IResponse response, string text)
    {
        if (!response.Ok || !response.Url.Contains("/api/admin/projects", StringComparison.OrdinalIgnoreCase))
            return false;

        var query = new Uri(response.Url).Query.TrimStart('?');
        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0)
                continue;

            var key = Uri.UnescapeDataString(part[..separator]);
            var value = Uri.UnescapeDataString(part[(separator + 1)..]);
            if (key.Equals("Search", StringComparison.OrdinalIgnoreCase)
                && value.Equals(text, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    public async Task<IReadOnlyList<string>> GetGridColumnHeadersAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var headers = await Grid.Locator("thead th").AllInnerTextsAsync();
        return headers
            .Select(header => header.Replace('\u00A0', ' ').Trim())
            .Where(header => !string.IsNullOrWhiteSpace(header))
            .ToList();
    }

    public async Task ClickSynchronizeFromProcoreBtnAsync() =>
        await SynchronizeFromProcoreBtn.ClickAsync();

    public async Task ClickGridColumnAsync(string columnName)
    {
        var header = Grid.Locator("thead th").Filter(new LocatorFilterOptions { HasTextString = columnName });
        var ariaBefore = await header.GetAttributeAsync("aria-sort");
        await header.Locator("button.table__sort").ClickAsync();

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var ariaAfter = await header.GetAttributeAsync("aria-sort");
            if (!string.Equals(ariaAfter, ariaBefore, StringComparison.Ordinal))
            {
                await WaitForGridSettledAsync();
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Column '{columnName}' sort did not change from '{ariaBefore ?? "none"}'.");
    }

    public async Task<string> GetSynchDateTextAsync()
    {
        await SynchDate.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var text = (await SynchDate.InnerTextAsync())?.Replace('\u00A0', ' ').Replace("…", "...") ?? string.Empty;
        return System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
    }

    public async Task WaitForSynchDateTextAsync(string expectedText)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            if (string.Equals(await GetSynchDateTextAsync(), expectedText, StringComparison.Ordinal))
                return;

            await Task.Delay(100);
        }

        throw new TimeoutException($"Synch date did not become '{expectedText}'. Actual: '{await GetSynchDateTextAsync()}'.");
    }

    public async Task<string> WaitForSettledSynchDateAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        string? stable = null;
        var stableSince = DateTime.UtcNow;
        while (DateTime.UtcNow < deadline)
        {
            var text = await GetSynchDateTextAsync();
            if (IsSettledSynchText(text) && string.Equals(text, stable, StringComparison.Ordinal))
            {
                if (DateTime.UtcNow - stableSince >= TimeSpan.FromMilliseconds(400))
                    return text;
            }
            else if (IsSettledSynchText(text))
            {
                stable = text;
                stableSince = DateTime.UtcNow;
            }
            else
            {
                stable = null;
            }

            await Task.Delay(100);
        }

        return await GetSynchDateTextAsync();
    }

    public async Task<string> WaitForSynchDateChangedFromAsync(string previousText, string? textBeforeClick = null)
    {
        var deadline = DateTime.UtcNow.AddMinutes(3);
        DateTime? unchangedSince = null;
        while (DateTime.UtcNow < deadline)
        {
            var text = await GetSynchDateTextAsync();
            var finishedSynchronizing = !string.Equals(text, previousText, StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(text);
            var sameAsBeforeClick = textBeforeClick is not null
                && string.Equals(text, textBeforeClick, StringComparison.Ordinal);

            if (finishedSynchronizing && !sameAsBeforeClick)
                return FormatSynchDateForUser(text);

            if (finishedSynchronizing && sameAsBeforeClick && IsRecentSynchDate(text))
            {
                unchangedSince ??= DateTime.UtcNow;
                if (DateTime.UtcNow - unchangedSince >= TimeSpan.FromSeconds(5))
                    return FormatSynchDateForUser(text);
            }
            else
            {
                unchangedSince = null;
            }

            await Task.Delay(300);
        }

        throw new TimeoutException($"Synch date stayed '{previousText}'.");
    }

    private static bool IsSettledSynchText(string text) =>
        !string.IsNullOrWhiteSpace(text)
        && !text.Equals("Synchronizing from Procore...", StringComparison.Ordinal)
        && !text.Equals("Has not been run yet", StringComparison.Ordinal);

    private static bool IsRecentSynchDate(string text)
    {
        if (!TryParseSynchDate(text, out var date))
            return false;

        var delta = DateTime.Now - date;
        return delta <= TimeSpan.FromMinutes(2) && delta >= TimeSpan.FromMinutes(-1);
    }

    public static string FormatSynchDate(DateTime value) =>
        value.ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture);

    private static string FormatSynchDateForUser(string text)
    {
        if (!TryParseSynchDate(text, out var date))
            return text;

        return FormatSynchDate(date);
    }

    private static bool TryParseSynchDate(string text, out DateTime value)
    {
        var cultures = new[]
        {
            CultureInfo.CurrentCulture,
            CultureInfo.GetCultureInfo("en-US"),
            CultureInfo.GetCultureInfo("en-GB"),
            CultureInfo.InvariantCulture,
        };
        var formats = new[]
        {
            "d MMM yyyy, HH:mm",
            "d MMM yyyy, H:mm",
            "MMM d, yyyy · h:mm tt",
            "MMM d, yyyy, h:mm tt",
            "MMM d, yyyy h:mm tt",
            "M/d/yyyy, h:mm tt",
            "M/d/yyyy h:mm tt",
            "dd.MM.yyyy, HH:mm",
            "dd.MM.yyyy HH:mm",
        };

        foreach (var culture in cultures)
        {
            if (DateTime.TryParseExact(text, formats, culture, DateTimeStyles.AllowWhiteSpaces, out value))
                return true;

            if (DateTime.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out value))
                return true;
        }

        value = default;
        return false;
    }

    public async Task<IReadOnlyList<(string Code, string Name)>> GetAllCodesAndNamesAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await WaitForGridDataAsync();
        await GoToFirstGridPageAsync();

        var results = new List<(string Code, string Name)>();
        var seenCodes = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            foreach (var row in await GetCodesAndNamesOnCurrentPageAsync())
            {
                if (seenCodes.Add(row.Code))
                    results.Add(row);
            }

            if (!await TryGoToNextGridPageAsync())
                break;
        }

        return results;
    }

    public async Task<string> GetFirstRowNameAsync()
    {
        var records = await GetCurrentPageGridRecordsAsync();
        if (records.Count == 0)
            throw new InvalidOperationException("Projects grid has no rows.");

        return records[0].Name;
    }

    public async Task<ProjectDashboardPage> ClickProjectNameAsync(string projectName)
    {
        await GoToFirstGridPageAsync();

        while (true)
        {
            var nameLink = Grid.Locator("tbody tr td:nth-child(3) a")
                .GetByText(projectName, new LocatorGetByTextOptions { Exact = true });
            if (await nameLink.CountAsync() > 0)
            {
                await nameLink.First.ClickAsync();
                break;
            }

            if (!await TryGoToNextGridPageAsync())
                throw new InvalidOperationException($"Project '{projectName}' was not found in the grid.");
        }

        var projectDashboardPage = new ProjectDashboardPage(Page);
        await projectDashboardPage.WaitForLoadedAsync();
        return projectDashboardPage;
    }

    public async Task<IReadOnlyList<(string Name, bool HasOfficesButton)>> GetOfficesButtonRowsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await WaitForGridDataAsync();
        await GoToFirstGridPageAsync();

        var results = new List<(string Name, bool HasOfficesButton)>();
        while (true)
        {
            results.AddRange(await GetOfficesButtonRowsOnCurrentPageAsync());
            if (!await TryGoToNextGridPageAsync())
                break;
        }

        return results;
    }

    public async Task<OfficesPage> ClickOfficesBtnAsync(string projectCode, string projectName)
    {
        await GoToFirstGridPageAsync();

        while (true)
        {
            var row = Grid.Locator("tbody tr")
                .Filter(new LocatorFilterOptions
                {
                    Has = Page.Locator("td:nth-child(2)").GetByText(projectCode, new LocatorGetByTextOptions { Exact = true })
                })
                .Filter(new LocatorFilterOptions
                {
                    Has = Page.Locator("td:nth-child(3)").GetByText(projectName, new LocatorGetByTextOptions { Exact = true })
                });
            var button = row.Locator("a").GetByText("Offices", new LocatorGetByTextOptions { Exact = true });
            if (await button.CountAsync() > 0)
            {
                await button.First.ClickAsync();
                break;
            }

            if (!await TryGoToNextGridPageAsync())
                throw new InvalidOperationException($"Offices button for '{projectCode} — {projectName}' was not found.");
        }

        await Page.WaitForURLAsync(url => url.Contains("/admin/offices", StringComparison.OrdinalIgnoreCase));
        var officesPage = new OfficesPage(Page);
        await officesPage.WaitForLoadedAsync();
        return officesPage;
    }

    private async Task<IReadOnlyList<(string Name, bool HasOfficesButton)>> GetOfficesButtonRowsOnCurrentPageAsync()
    {
        var rows = await Grid.EvaluateAsync<string[][]>(
            """
            table => [...table.querySelectorAll('tbody tr')]
              .filter(tr => !tr.querySelector(':scope > td .table__skeleton-bar'))
              .map(tr => {
                const nameCell = tr.querySelectorAll(':scope > td')[2];
                const rendered = (nameCell?.innerText || '').replace(/\u00a0/g, ' ').trim();
                const full = (nameCell?.textContent || '').replace(/\u00a0/g, ' ').trim();
                const name = (full.length > rendered.length ? full : rendered).replace(/\s+/g, ' ').trim();
                const link = [...tr.querySelectorAll('a')].find(a => (a.innerText || '').replace(/\s+/g, ' ').trim() === 'Offices');
                const visible = !!link && link.getClientRects().length > 0;
                return [name, visible ? '1' : '0'];
              })
              .filter(row => row[0])
            """);

        return rows
            .Select(row => (Name: row[0], HasOfficesButton: row[1] == "1"))
            .ToList();
    }

    public async Task<IReadOnlyList<ProjectGridRecord>> GetCurrentPageGridRecordsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await WaitForGridDataAsync();
        return await GetGridRecordsOnCurrentPageAsync();
    }

    public async Task<IReadOnlyList<ProjectGridRecord>> GetAllGridRecordsAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await WaitForGridDataAsync();
        await GoToFirstGridPageAsync();

        var results = new List<ProjectGridRecord>();
        var seenCodes = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            foreach (var row in await GetGridRecordsOnCurrentPageAsync())
            {
                if (seenCodes.Add(row.Code))
                    results.Add(row);
            }

            if (!await TryGoToNextGridPageAsync())
                break;
        }

        return results;
    }

    private async Task<IReadOnlyList<ProjectGridRecord>> GetGridRecordsOnCurrentPageAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var rows = await Grid.EvaluateAsync<string[][]>(
            """
            table => [...table.querySelectorAll('tbody tr')]
              .filter(tr => !tr.querySelector(':scope > td .table__skeleton-bar'))
              .map(tr => [...tr.querySelectorAll(':scope > td')].map(td => {
                const rendered = (td.innerText || '').replace(/\u00a0/g, ' ').trim();
                const full = (td.textContent || '').replace(/\u00a0/g, ' ').trim();
                return full.length > rendered.length ? full : rendered;
              }))
              .filter(cells => cells.length > 2 && cells[1])
            """);

        return rows
            .Select(cells => new ProjectGridRecord(
                Code: Cell(cells, 1),
                Name: Cell(cells, 2),
                Address: CollapseWhitespace(Cell(cells, 3)),
                StartDate: Cell(cells, 4),
                Status: Cell(cells, 5)))
            .Where(row => !string.IsNullOrEmpty(row.Code))
            .ToList();
    }

    private static string Cell(string[] cells, int index) =>
        index < cells.Length ? cells[index] : string.Empty;

    private static string CollapseWhitespace(string value) =>
        System.Text.RegularExpressions.Regex.Replace(value, @"\s+", " ").Trim();

    private async Task<IReadOnlyList<(string Code, string Name)>> GetCodesAndNamesOnCurrentPageAsync()
    {
        await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var rows = await Grid.EvaluateAsync<string[][]>(
            """
            table => [...table.querySelectorAll('tbody tr')]
              .filter(tr => !tr.querySelector(':scope > td .table__skeleton-bar'))
              .map(tr => [...tr.querySelectorAll(':scope > td')].map(td => {
                const rendered = (td.innerText || '').replace(/\u00a0/g, ' ').trim();
                const title = (td.getAttribute('title') || td.querySelector('[title]')?.getAttribute('title') || '').replace(/\u00a0/g, ' ').trim();
                const full = (td.textContent || '').replace(/\u00a0/g, ' ').trim();
                return [title, full, rendered].sort((a, b) => b.length - a.length)[0];
              }))
              .filter(cells => cells.length > 2 && cells[1])
            """);

        return rows
            .Select(cells => (Code: cells[1], Name: cells.Length > 2 ? cells[2] : string.Empty))
            .Where(row => !string.IsNullOrEmpty(row.Code))
            .ToList();
    }

    private async Task WaitForGridSettledAsync()
    {
        await WaitForGridDataAsync();
        string? previous = null;
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var snapshot = string.Join(
                "|",
                (await GetCodesAndNamesOnCurrentPageAsync()).Select(row => row.Code));
            if (previous is not null && snapshot.Length > 0 && snapshot == previous)
                return;

            previous = snapshot;
            await Task.Delay(200);
        }
    }

    private async Task WaitForGridDataAsync()
    {
        try
        {
            var loading = Page.Locator(".table-wrapper--loading").First;
            if (await loading.CountAsync() > 0)
            {
                await loading.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Detached,
                    Timeout = 30_000,
                });
            }
        }
        catch (TimeoutException)
        {
        }

        try
        {
            var skeleton = Grid.Locator(".table__skeleton-bar").First;
            if (await skeleton.CountAsync() > 0)
            {
                await skeleton.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Detached,
                    Timeout = 30_000,
                });
            }
        }
        catch (TimeoutException)
        {
        }

        try
        {
            await Page.WaitForFunctionAsync(
                """
                () => [...document.querySelectorAll('table.table tbody tr')]
                  .some(tr => {
                    if (tr.closest('.table-wrapper--loading')) return false;
                    if (tr.querySelector('.table__skeleton-bar')) return false;
                    const text = (tr.innerText || '').replace(/\s+/g, ' ').trim();
                    if (text.includes('No projects match your search.')) return true;
                    const cells = tr.querySelectorAll('td');
                    return cells.length > 1 && (cells[1].innerText || '').trim().length > 0;
                  })
                """,
                null,
                new PageWaitForFunctionOptions { Timeout = 30_000 });
        }
        catch (TimeoutException)
        {
            // Grid may legitimately be empty.
        }
    }

    private async Task GoToFirstGridPageAsync()
    {
        while (await CanGoToAdjacentPageAsync(PreviousPageBtn))
        {
            try
            {
                await PreviousPageBtn.ClickAsync(new LocatorClickOptions { Timeout = 5_000, Force = true });
            }
            catch (TimeoutException)
            {
                break;
            }

            await Grid.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
            await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await WaitForGridDataAsync();
        }
    }

    private async Task<bool> TryGoToNextGridPageAsync()
    {
        if (!await CanGoToAdjacentPageAsync(NextPageBtn))
            return false;

        var showingBefore = await TryGetShowingRangeAsync();
        var firstCodeBefore = (await GetCodesAndNamesOnCurrentPageAsync()).FirstOrDefault().Code ?? string.Empty;
        try
        {
            await NextPageBtn.ClickAsync(new LocatorClickOptions { Timeout = 5_000, Force = true });
        }
        catch (TimeoutException)
        {
            return false;
        }

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var showingAfter = await TryGetShowingRangeAsync();
            var showingAdvanced = showingBefore is not null
                && showingAfter is not null
                && showingAfter.Value.Start != showingBefore.Value.Start;

            if (!string.IsNullOrEmpty(firstCodeBefore))
            {
                var firstCodeAfter = (await GetCodesAndNamesOnCurrentPageAsync()).FirstOrDefault().Code ?? string.Empty;
                if (!string.Equals(firstCodeAfter, firstCodeBefore, StringComparison.Ordinal))
                {
                    await WaitForGridDataAsync();
                    return true;
                }
            }
            else if (showingAdvanced)
            {
                await WaitForGridDataAsync();
                return true;
            }

            await Task.Delay(150);
        }

        return false;
    }

    private async Task<bool> CanGoToAdjacentPageAsync(ILocator button)
    {
        if (await button.CountAsync() == 0 || !await button.IsVisibleAsync())
            return false;

        var isNext = (await button.InnerTextAsync()).Contains("Next", StringComparison.OrdinalIgnoreCase);
        var showing = await TryGetShowingRangeAsync();
        if (showing is not null)
        {
            return isNext
                ? showing.Value.End < showing.Value.Total
                : showing.Value.Start > 1;
        }

        return await IsPagerButtonEnabledAsync(button);
    }

    private async Task<(int Start, int End, int Total)?> TryGetShowingRangeAsync()
    {
        var showing = Page.Locator(".pagination__info").First;
        if (await showing.CountAsync() == 0)
            return null;

        var text = (await showing.InnerTextAsync()).Replace('\u00A0', ' ').Replace('–', '-').Replace('—', '-');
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
}

public sealed record ProjectGridRecord(string Code, string Name, string Address, string StartDate, string Status);
