using System.Globalization;
using System.Text.RegularExpressions;
using EquipAI.Utils;
using Microsoft.Playwright;

namespace EquipAI.Pages;

public class AddVehiclePage : BasePage
{
    public AddVehiclePage(IPage page) : base(page) { }

    private ILocator Title => Page.Locator("h1");
    private ILocator BackBtn => Page.Locator("a, button").Filter(new LocatorFilterOptions
    {
        HasTextRegex = new Regex(@"Back\s*$"),
    });
    private ILocator CancelBtn => Page.Locator("//button[normalize-space()='Cancel']");
    private ILocator CreateVehicleBtn => Page.Locator("//button[normalize-space()='Create vehicle']");
    private ILocator AddRowBtn => Page.Locator("//button[normalize-space()='Add row']");
    private ILocator RemoveRowBtns => Page.Locator("//button[normalize-space()='Remove row']");
    private ILocator TypeDropdown => SearchableSelect("vehicle-type");
    private ILocator TagInput => Page.Locator("#vehicle-tag");
    private ILocator DescriptionInput => Page.Locator("#vehicle-description");
    private ILocator FuelTypeDropdown => SearchableSelect("vehicle-fuel-type");
    private ILocator EmissionTypeDropdown => SearchableSelect("vehicle-emission-type");
    private ILocator ProjectDropdown => Page.Locator("#line-project-0").Locator("xpath=ancestor-or-self::app-searchable-select[1]");
    private ILocator StartDateInput => Page.Locator("#line-start-0");
    private ILocator EndDateInput => Page.Locator("#line-end-0");
    private ILocator MileageInput => Page.Locator("#line-miles-0");
    private ILocator AssignmentInput => Page.Locator("#line-assigned-0");
    private ILocator SearchableSelectList => Page.Locator("//div[@role='listbox' and contains(@class,'select__list')]");
    private ILocator TypeError => FieldError("vehicle-type");
    private ILocator TagError => FieldError("vehicle-tag");
    private ILocator DescriptionError => FieldError("vehicle-description");
    private ILocator FuelTypeError => FieldError("vehicle-fuel-type");
    private ILocator EmissionTypeError => FieldError("vehicle-emission-type");
    private ILocator StartDateError => FieldError("line-start-0");
    private ILocator EndDateError => FieldError("line-end-0");
    private ILocator MileageError => FieldError("line-miles-0");
    private ILocator AssignmentError => FieldError("line-assigned-0");
    private ILocator AlertMessage => Page.Locator("//div[@class='alert__body']");

    public async Task OpenAsync()
    {
        await Page.GotoAsync(Config.BaseUrl + "admin/vehicles/new");
        await WaitForLoadedAsync();
    }

    public async Task WaitForLoadedAsync()
    {
        await Title.First.WaitForAsync();
        await TagInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
    }

    public async Task<string> GetTitleAsync()
    {
        await Title.First.WaitForAsync();
        return Normalize(await Title.First.InnerTextAsync());
    }

    public Task<bool> IsBackBtnVisibleAsync() => BackBtn.First.IsVisibleAsync();
    public Task<bool> IsCancelBtnVisibleAsync() => CancelBtn.IsVisibleAsync();
    public Task<bool> IsCreateVehicleBtnVisibleAsync() => CreateVehicleBtn.IsVisibleAsync();
    public Task<bool> IsTagInputVisibleAsync() => TagInput.IsVisibleAsync();
    public Task<bool> IsDescriptionInputVisibleAsync() => DescriptionInput.IsVisibleAsync();
    public Task<bool> IsMileageInputVisibleAsync() => MileageInput.IsVisibleAsync();
    public Task<bool> IsAssignmentInputVisibleAsync() => AssignmentInput.IsVisibleAsync();
    public Task<bool> IsHeaderSectionVisibleAsync() => Page.GetByText("Header", new() { Exact = true }).First.IsVisibleAsync();
    public Task<bool> IsLineItemsSectionVisibleAsync() => Page.GetByText("Line Items", new() { Exact = true }).First.IsVisibleAsync();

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

    public async Task ClickCreateVehicleBtnAsync()
    {
        await CreateVehicleBtn.ClickAsync();
        await Page.Locator(".form-hint--error").First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10_000,
        });
    }

    public async Task<FleetPage> SaveVehicleAsync()
    {
        var created = Page.WaitForResponseAsync(
            response => response.Request.Method.Equals("POST", StringComparison.OrdinalIgnoreCase)
                        && response.Url.Contains("/api/admin/fleet/vehicles", StringComparison.OrdinalIgnoreCase)
                        && response.Ok,
            new PageWaitForResponseOptions { Timeout = 20_000 });
        await CreateVehicleBtn.ClickAsync();
        await created;
        await Page.WaitForURLAsync(
            url => Uri.TryCreate(url, UriKind.Absolute, out var uri)
                   && uri.AbsolutePath.StartsWith("/admin/vehicles/", StringComparison.OrdinalIgnoreCase)
                   && !uri.AbsolutePath.Contains("/new", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 20_000 });
        var fleetPage = new FleetPage(Page);
        await fleetPage.OpenAsync();
        return fleetPage;
    }

    public async Task<string> GetTypeErrorAsync() => await ReadErrorAsync(TypeError);
    public async Task<string> GetTagErrorAsync() => await ReadErrorAsync(TagError);
    public async Task<string> GetDescriptionErrorAsync() => await ReadErrorAsync(DescriptionError);
    public async Task<string> GetFuelTypeErrorAsync() => await ReadErrorAsync(FuelTypeError);
    public async Task<string> GetEmissionTypeErrorAsync() => await ReadErrorAsync(EmissionTypeError);
    public async Task<string> GetStartDateErrorAsync() => await ReadErrorAsync(StartDateError);
    public async Task<string> GetEndDateErrorAsync() => await ReadErrorAsync(EndDateError);
    public async Task<string> GetMileageErrorAsync() => await ReadErrorAsync(MileageError);
    public async Task<string> GetAssignmentErrorAsync() => await ReadErrorAsync(AssignmentError);

    public async Task<string> CreateVehicleAndGetAlertAsync()
    {
        await CreateVehicleBtn.ClickAsync();
        await AlertMessage.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10_000,
        });
        return Normalize(await AlertMessage.InnerTextAsync());
    }

    public async Task FillTagAsync(string value) => await TagInput.FillAsync(value);
    public async Task FillDescriptionAsync(string value) => await DescriptionInput.FillAsync(value);
    public async Task FillAssignmentAsync(string value) => await AssignmentInput.FillAsync(value);

    public async Task FillMileageAsync(string value)
    {
        await MileageInput.ClickAsync();
        await MileageInput.PressSequentiallyAsync(value);
    }

    public Task FillStartDateAsync(DateTime value) => FillMaskedDateAsync(StartDateInput, value);
    public Task FillEndDateAsync(DateTime value) => FillMaskedDateAsync(EndDateInput, value);

    public async Task FillInvalidStartDateAsync(string value) => await TypeDateTextAsync(StartDateInput, value);
    public async Task FillInvalidEndDateAsync(string value) => await TypeDateTextAsync(EndDateInput, value);

    public Task<string> GetSelectedProjectAsync() => GetSelectedOptionAsync(ProjectDropdown);

    public async Task<IReadOnlyList<string>> GetTypeOptionsAsync() => await ReadDropdownOptionsAsync(TypeDropdown);

    public async Task<IReadOnlyList<string>> GetFuelTypeOptionsAsync() => await ReadDropdownOptionsAsync(FuelTypeDropdown);

    public async Task<IReadOnlyList<string>> GetEmissionTypeOptionsAsync() => await ReadDropdownOptionsAsync(EmissionTypeDropdown);

    public async Task<IReadOnlyList<string>> GetProjectOptionsAsync() => await ReadDropdownOptionsAsync(ProjectDropdown);

    public Task SelectTypeAsync(string option) => SelectOptionAsync(TypeDropdown, option);
    public Task SelectFuelTypeAsync(string option) => SelectOptionAsync(FuelTypeDropdown, option);
    public Task SelectEmissionTypeAsync(string option) => SelectOptionAsync(EmissionTypeDropdown, option);

    public async Task<string> SelectProjectAsync(string projectName)
    {
        await ProjectDropdown.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        var current = await GetSelectedProjectAsync();
        if (IsProjectOption(current, projectName))
            return current;

        await OpenSearchableSelectAsync(ProjectDropdown);

        var search = VisibleDropdownList().Locator("input");
        if (await search.CountAsync() == 0)
            search = ProjectDropdown.Locator("input");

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

                return await GetSelectedProjectAsync();
            }

            if (count > 0)
                await options.Last.ScrollIntoViewIfNeededAsync();

            await Task.Delay(150);
        }

        throw new InvalidOperationException($"Project '{projectName}' was not found.");
    }

    public async Task<int> GetLineCountAsync() => await Page.Locator("[id^='line-miles-']").CountAsync();

    public async Task<bool> IsRemoveRowDisabledAsync(int lineNumber)
    {
        var button = RemoveRowBtns.Nth(lineNumber - 1);
        await button.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        return await button.IsDisabledAsync();
    }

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

    private ILocator FieldError(string fieldId) =>
        Page.Locator($"//label[@for='{fieldId}']/following::span[contains(@class,'form-hint--error')][1]");

    private static async Task<string> ReadErrorAsync(ILocator error)
    {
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

    private async Task<IReadOnlyList<string>> ReadDropdownOptionsAsync(ILocator dropdown)
    {
        await OpenSearchableSelectAsync(dropdown);
        var options = await ReadVisibleDropdownOptionsAsync();
        await Page.Keyboard.PressAsync("Escape");
        return options;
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

    private async Task<IReadOnlyList<string>> ReadVisibleDropdownOptionsAsync()
    {
        var list = VisibleDropdownList();
        var seen = new List<string>();
        var stablePasses = 0;
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline && stablePasses < 3)
        {
            var added = false;
            foreach (var raw in await list.Locator("[role='option']").AllInnerTextsAsync())
            {
                var option = Normalize(raw);
                if (option.Length == 0 || option.StartsWith("Select", StringComparison.OrdinalIgnoreCase) || seen.Contains(option))
                    continue;

                seen.Add(option);
                added = true;
            }

            var options = list.Locator("[role='option']");
            if (await options.CountAsync() > 0)
                await options.Last.ScrollIntoViewIfNeededAsync();

            if (added)
                stablePasses = 0;
            else
                stablePasses++;

            await Task.Delay(150);
        }

        return seen;
    }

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
