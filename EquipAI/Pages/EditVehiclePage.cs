using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace EquipAI.Pages;

public class EditVehiclePage : VehiclePage
{
    public EditVehiclePage(IPage page) : base(page) { }

    private ILocator BackBtn => Page.Locator("a, button").Filter(new LocatorFilterOptions
    {
        HasTextRegex = new Regex(@"Back\s*$"),
    });
    private ILocator CancelBtn => Page.Locator("//button[normalize-space()='Cancel']");
    private ILocator SaveBtn => Page.Locator("//button[normalize-space()='Save']");
    private ILocator DeleteBtn => Page.Locator("//button[normalize-space()='Delete']");
    private ILocator DeleteDialog => Page.Locator("//div[(@role='alertdialog' or @role='dialog') and .//*[normalize-space()='Delete vehicle']]");
    private ILocator DeleteDialogTitle => DeleteDialog.Locator("xpath=.//h2");
    private ILocator DeleteDialogMessage => DeleteDialog.Locator("xpath=.//p[@id='confirm-dialog-message']");
    private ILocator DeleteDialogCancelBtn => DeleteDialog.Locator("xpath=.//button[normalize-space()='Cancel']");
    private ILocator DeleteDialogConfirmBtn => DeleteDialog.Locator("xpath=.//button[normalize-space()='Delete']");
    private ILocator AddRowBtn => Page.Locator("//button[normalize-space()='Add row']");
    private ILocator RemoveRowBtns => Page.Locator("//button[normalize-space()='Remove row']");
    private ILocator TypeDropdown => SearchableSelect("vehicle-type");
    private ILocator TagInput => Page.Locator("#vehicle-tag");
    private ILocator DescriptionInput => Page.Locator("#vehicle-description");
    private ILocator FuelTypeDropdown => SearchableSelect("vehicle-fuel-type");
    private ILocator EmissionTypeDropdown => SearchableSelect("vehicle-emission-type");
    private ILocator SearchableSelectList => Page.Locator("//div[@role='listbox' and contains(@class,'select__list')]");

    public Task<bool> IsBackBtnVisibleAsync() => BackBtn.First.IsVisibleAsync();
    public Task<bool> IsCancelBtnVisibleAsync() => CancelBtn.IsVisibleAsync();
    public Task<bool> IsSaveBtnVisibleAsync() => SaveBtn.IsVisibleAsync();
    public Task<bool> IsDeleteBtnVisibleAsync() => DeleteBtn.IsVisibleAsync();
    public Task<bool> IsDeleteDialogVisibleAsync() => DeleteDialog.IsVisibleAsync();
    public Task<bool> IsDeleteDialogCancelBtnVisibleAsync() => DeleteDialogCancelBtn.IsVisibleAsync();
    public Task<bool> IsDeleteDialogConfirmBtnVisibleAsync() => DeleteDialogConfirmBtn.IsVisibleAsync();

    public async Task ClickDeleteBtnAsync()
    {
        await DeleteBtn.ClickAsync();
        await DeleteDialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
    }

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

    public Task<bool> IsTagInputVisibleAsync() => TagInput.IsVisibleAsync();
    public Task<bool> IsDescriptionInputVisibleAsync() => DescriptionInput.IsVisibleAsync();

    public async Task<FleetPage> ClickBackBtnAsync()
    {
        await BackBtn.First.ClickAsync();
        return await WaitForFleetListAsync();
    }

    public async Task<FleetPage> ClickCancelBtnAsync()
    {
        await CancelBtn.ClickAsync();
        return await WaitForFleetListAsync();
    }

    public async Task ClickSaveBtnAsync()
    {
        await SaveBtn.ClickAsync();
        await Page.Locator(".form-hint--error").First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10_000,
        });
    }

    public async Task<VehiclePage> SaveChangesAsync()
    {
        var saved = Page.WaitForResponseAsync(
            response => !response.Request.Method.Equals("GET", StringComparison.OrdinalIgnoreCase)
                        && response.Url.Contains("/api/admin/fleet/vehicles", StringComparison.OrdinalIgnoreCase)
                        && response.Ok,
            new PageWaitForResponseOptions { Timeout = 20_000 });
        await SaveBtn.ClickAsync();
        await saved;
        await Page.WaitForURLAsync(
            url => Uri.TryCreate(url, UriKind.Absolute, out var uri)
                   && uri.AbsolutePath.StartsWith("/admin/vehicles/", StringComparison.OrdinalIgnoreCase)
                   && !uri.AbsolutePath.EndsWith("/edit", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 20_000 });
        var vehiclePage = new VehiclePage(Page);
        await vehiclePage.WaitForLoadedAsync();
        return vehiclePage;
    }

    public async Task<string> GetTagAsync() => (await TagInput.InputValueAsync()).Trim();
    public async Task<string> GetDescriptionAsync() => (await DescriptionInput.InputValueAsync()).Trim();
    public Task<string> GetSelectedTypeAsync() => GetSelectedOptionAsync(TypeDropdown);
    public Task<string> GetSelectedFuelTypeAsync() => GetSelectedOptionAsync(FuelTypeDropdown);
    public Task<string> GetSelectedEmissionTypeAsync() => GetSelectedOptionAsync(EmissionTypeDropdown);
    public Task<string> GetSelectedProjectAsync(int lineIndex = 0) => GetSelectedOptionAsync(ProjectDropdown(lineIndex));
    public async Task<string> GetStartDateAsync(int lineIndex = 0) => (await StartDateInput(lineIndex).InputValueAsync()).Trim();
    public async Task<string> GetEndDateAsync(int lineIndex = 0) => (await EndDateInput(lineIndex).InputValueAsync()).Trim();
    public async Task<string> GetMileageAsync(int lineIndex = 0) => (await MileageInput(lineIndex).InputValueAsync()).Trim();
    public async Task<string> GetAssignmentAsync(int lineIndex = 0) => (await AssignmentInput(lineIndex).InputValueAsync()).Trim();

    public async Task<string> GetTagErrorAsync() => await ReadErrorAsync("vehicle-tag");
    public async Task<string> GetDescriptionErrorAsync() => await ReadErrorAsync("vehicle-description");
    public async Task<string> GetStartDateErrorAsync() => await ReadErrorAsync("line-start-0");
    public async Task<string> GetEndDateErrorAsync() => await ReadErrorAsync("line-end-0");
    public async Task<string> GetMileageErrorAsync() => await ReadErrorAsync("line-miles-0");
    public async Task<string> GetAssignmentErrorAsync() => await ReadErrorAsync("line-assigned-0");

    public async Task FillTagAsync(string value) => await TagInput.FillAsync(value);
    public async Task FillDescriptionAsync(string value) => await DescriptionInput.FillAsync(value);
    public async Task ClearTagAsync() => await TagInput.FillAsync(string.Empty);
    public async Task ClearDescriptionAsync() => await DescriptionInput.FillAsync(string.Empty);
    public async Task ClearStartDateAsync() => await StartDateInput(0).FillAsync(string.Empty);
    public async Task ClearEndDateAsync() => await EndDateInput(0).FillAsync(string.Empty);
    public async Task ClearMileageAsync() => await MileageInput(0).FillAsync(string.Empty);
    public async Task ClearAssignmentAsync() => await AssignmentInput(0).FillAsync(string.Empty);

    public async Task FillMileageAsync(string value, int lineIndex = 0)
    {
        var input = MileageInput(lineIndex);
        await input.ClickAsync();
        await input.FillAsync(string.Empty);
        await input.PressSequentiallyAsync(value);
    }

    public async Task FillAssignmentAsync(string value, int lineIndex = 0) =>
        await AssignmentInput(lineIndex).FillAsync(value);

    public Task FillStartDateAsync(DateTime value, int lineIndex = 0) => FillMaskedDateAsync(StartDateInput(lineIndex), value);
    public Task FillEndDateAsync(DateTime value, int lineIndex = 0) => FillMaskedDateAsync(EndDateInput(lineIndex), value);
    public Task FillInvalidStartDateAsync(string value) => TypeDateTextAsync(StartDateInput(0), value);
    public Task FillInvalidEndDateAsync(string value) => TypeDateTextAsync(EndDateInput(0), value);

    public Task SelectTypeAsync(string option) => SelectOptionAsync(TypeDropdown, option);
    public Task SelectFuelTypeAsync(string option) => SelectOptionAsync(FuelTypeDropdown, option);
    public Task SelectEmissionTypeAsync(string option) => SelectOptionAsync(EmissionTypeDropdown, option);
    public Task<string> SelectProjectAsync(string projectName, int lineIndex = 0) =>
        SelectProjectAsync(ProjectDropdown(lineIndex), projectName);

    public async Task<int> GetLineCountAsync() => await Page.Locator("[id^='line-miles-']").CountAsync();

    public async Task ClickAddRowBtnAsync()
    {
        var before = await GetLineCountAsync();
        await AddRowBtn.ClickAsync();
        await Page.Locator($"#line-miles-{before}").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
        });
    }

    public async Task ClickRemoveRowBtnAsync(int lineNumber)
    {
        var line = Page.Locator($"#line-miles-{lineNumber - 1}");
        await RemoveRowBtns.Nth(lineNumber - 1).ClickAsync();
        await line.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
    }

    private ILocator ProjectDropdown(int lineIndex) =>
        Page.Locator($"#line-project-{lineIndex}").Locator("xpath=ancestor-or-self::app-searchable-select[1]");
    private ILocator StartDateInput(int lineIndex) => Page.Locator($"#line-start-{lineIndex}");
    private ILocator EndDateInput(int lineIndex) => Page.Locator($"#line-end-{lineIndex}");
    private ILocator MileageInput(int lineIndex) => Page.Locator($"#line-miles-{lineIndex}");
    private ILocator AssignmentInput(int lineIndex) => Page.Locator($"#line-assigned-{lineIndex}");

    private async Task<FleetPage> WaitForFleetListAsync()
    {
        await Page.WaitForURLAsync(
            url => Uri.TryCreate(url, UriKind.Absolute, out var uri)
                   && uri.AbsolutePath.TrimEnd('/').Equals("/admin/vehicles", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 20_000 });
        var fleetPage = new FleetPage(Page);
        await fleetPage.WaitForLoadedAsync();
        return fleetPage;
    }

    private async Task<string> ReadErrorAsync(string fieldId)
    {
        var error = Page.Locator($"//label[@for='{fieldId}']/following::span[contains(@class,'form-hint--error')][1]");
        await error.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        return Normalize(await error.InnerTextAsync());
    }

    private async Task FillMaskedDateAsync(ILocator input, DateTime value)
    {
        var digits = value.ToString("MMddyyyy", CultureInfo.InvariantCulture);
        var expected = value.ToString("MM/dd/yyyy", CultureInfo.InvariantCulture);
        await input.ClickAsync();
        await input.FillAsync(string.Empty);
        await input.PressSequentiallyAsync(digits, new LocatorPressSequentiallyOptions { Delay = 30 });
        var actual = (await input.InputValueAsync()).Trim();
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
            throw new InvalidOperationException($"Date is '{actual}', expected '{expected}'.");
    }

    private static async Task TypeDateTextAsync(ILocator input, string value)
    {
        await input.ClickAsync();
        await input.FillAsync(string.Empty);
        await input.PressSequentiallyAsync(value.Replace("/", string.Empty), new LocatorPressSequentiallyOptions { Delay = 30 });
    }

    private async Task SelectOptionAsync(ILocator dropdown, string option)
    {
        await OpenSearchableSelectAsync(dropdown);
        var options = VisibleDropdownList().Locator("[role='option']");
        var count = await options.CountAsync();
        for (var i = 0; i < count; i++)
        {
            var candidate = options.Nth(i);
            if (!Normalize(await candidate.InnerTextAsync()).Equals(option, StringComparison.Ordinal))
                continue;

            await candidate.ClickAsync();
            return;
        }

        throw new InvalidOperationException($"Option '{option}' was not found.");
    }

    private async Task<string> SelectProjectAsync(ILocator dropdown, string projectName)
    {
        await dropdown.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var current = await GetSelectedOptionAsync(dropdown);
        if (IsProjectOption(current, projectName))
            return current;

        await OpenSearchableSelectAsync(dropdown);
        var search = VisibleDropdownList().Locator("input");
        if (await search.CountAsync() == 0)
            search = dropdown.Locator("input");

        if (await search.CountAsync() > 0 && await search.First.IsVisibleAsync())
            await search.First.FillAsync(projectName);

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var options = VisibleDropdownList().Locator("[role='option']");
            var count = await options.CountAsync();
            for (var i = 0; i < count; i++)
            {
                var candidate = options.Nth(i);
                var text = Normalize(await candidate.InnerTextAsync());
                if (!IsProjectOption(text, projectName))
                    continue;

                await candidate.ClickAsync();
                try
                {
                    await SearchableSelectList.WaitForAsync(new LocatorWaitForOptions
                    {
                        State = WaitForSelectorState.Hidden,
                        Timeout = 5_000,
                    });
                }
                catch (TimeoutException)
                {
                }

                return await GetSelectedOptionAsync(dropdown);
            }

            if (count > 0)
                await options.Last.ScrollIntoViewIfNeededAsync();

            await Task.Delay(150);
        }

        throw new InvalidOperationException($"Project '{projectName}' was not found.");
    }

    private async Task OpenSearchableSelectAsync(ILocator dropdown)
    {
        if (await SearchableSelectList.IsVisibleAsync()
            || await Page.Locator("button.overlay[aria-label='Close dropdown']").IsVisibleAsync())
        {
            await Page.Keyboard.PressAsync("Escape");
            try
            {
                await SearchableSelectList.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = 2_000,
                });
            }
            catch (TimeoutException)
            {
            }
        }

        await dropdown.ClickAsync();
        await VisibleDropdownList().WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
    }

    private ILocator SearchableSelect(string controlId) =>
        Page.Locator($"[controlid='{controlId}']").Locator("xpath=ancestor-or-self::app-searchable-select[1]");

    private ILocator VisibleDropdownList() =>
        SearchableSelectList.Filter(new LocatorFilterOptions { Visible = true });

    private async Task<string> GetSelectedOptionAsync(ILocator dropdown)
    {
        await dropdown.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var selected = dropdown.Locator(".select__value:not(.select__value--placeholder)");
        if (await selected.CountAsync() > 0)
        {
            var text = Normalize(await selected.First.InnerTextAsync());
            if (text.Length > 0 && !text.StartsWith("Select", StringComparison.OrdinalIgnoreCase))
                return text;
        }

        return Normalize(await dropdown.Locator("button").First.InnerTextAsync());
    }

    private static bool IsProjectOption(string option, string projectName)
    {
        var text = Normalize(option);
        return text.Equals(projectName, StringComparison.Ordinal)
            || text.EndsWith("— " + projectName, StringComparison.Ordinal)
            || text.EndsWith("- " + projectName, StringComparison.Ordinal);
    }

    private static string Normalize(string? value) =>
        Regex.Replace((value ?? string.Empty).Replace('\u00A0', ' '), @"\s+", " ").Trim();
}
