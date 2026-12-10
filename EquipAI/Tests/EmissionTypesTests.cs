using System.Globalization;
using EquipAI.Pages;
using EquipAI.Utils;
using FluentAssertions;

namespace EquipAI.Tests;

public class EmissionTypesTests : BaseTest
{
    [Test]
    public async Task T01_EmissionType_DefaultView()
    {
        const string expectedPageTitle = "Emission Types";
        const string expectedMessage = "Manage fuel and emission type reference data used by imports and factors. Reports use only each year's own factor, so a type without one counts as zero emissions for that year.";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        (await emissionTypesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await emissionTypesPage.GetMessageAsync()).Should().Be(expectedMessage);
        (await emissionTypesPage.IsAddEmissionTypeBtnVisibleAsync()).Should().BeTrue();
        (await emissionTypesPage.IsAddEmissionTypeBtnEnabledAsync()).Should().BeTrue();
        (await emissionTypesPage.IsGridVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T02_EmissionType_ClickAddEmissionTypeBtn()
    {
        const string expectedPageTitle = "Add Emission Type";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();

        (await addEmissionTypePage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
    }

    [Test]
    public async Task T03_EmissionType_Grid_Columns()
    {
        var expectedColumns = new[]
        {
            "CODE",
            "DISPLAY NAME",
            "DEFAULT UNIT",
            "CATEGORY",
            "SCOPE",
            "LATEST FACTOR",
            "ACTIONS",
        };

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        (await emissionTypesPage.GetGridColumnHeadersAsync()).Should().Equal(expectedColumns);
    }

    [Test]
    public async Task T04_EmissionType_Grid_Records()
    {
        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        var expectedRows = (await SqlHelper.GetEmissionTypeGridRowsAsync())
            .Select(row => (row.Code, row.DisplayName, row.DefaultUnit))
            .ToList();
        var actualRows = await emissionTypesPage.GetAllGridRecordsAsync();

        actualRows.Should().HaveCount(expectedRows.Count);
        actualRows.Should().Equal(expectedRows);
    }

    [Test]
    public async Task T05_EmissionType_Grid_Sorting()
    {
        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        var columns = await emissionTypesPage.GetSortableColumnHeadersAsync();
        columns.Should().NotBeEmpty();
        var headers = await emissionTypesPage.GetGridColumnHeadersAsync();
        var actionsIndex = headers.ToList().FindIndex(header => header.Equals("ACTIONS", StringComparison.OrdinalIgnoreCase));
        var dataColumnCount = actionsIndex >= 0 ? actionsIndex : headers.Count;
        var emissionTypes = (await emissionTypesPage.GetAllGridCellRowsAsync())
            .Select(row => DataCells(row, dataColumnCount))
            .ToList();
        var codeIndex = headers.ToList().FindIndex(header => header.Equals("CODE", StringComparison.OrdinalIgnoreCase));

        foreach (var column in columns)
        {
            var columnIndex = headers.ToList().FindIndex(header => header.Equals(column, StringComparison.OrdinalIgnoreCase));
            await emissionTypesPage.ClickGridColumnAsync(column);
            await AssertCurrentPageSortedAsync(
                emissionTypesPage,
                ExpectedSortedEmissionTypes(emissionTypes, column, columnIndex, codeIndex, ascending: true),
                dataColumnCount,
                $"{column} ASC");

            await emissionTypesPage.ClickGridColumnAsync(column);
            await AssertCurrentPageSortedAsync(
                emissionTypesPage,
                ExpectedSortedEmissionTypes(emissionTypes, column, columnIndex, codeIndex, ascending: false),
                dataColumnCount,
                $"{column} DESC");

            await emissionTypesPage.ClickGridColumnAsync(column);
            await AssertCurrentPageSortedAsync(
                emissionTypesPage,
                ExpectedSortedEmissionTypes(emissionTypes, "CODE", codeIndex, codeIndex, ascending: true),
                dataColumnCount,
                $"{column} reset to CODE ASC");
        }
    }

    [Test]
    public async Task T06_EmissionType_Grid_Search()
    {
        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        (await emissionTypesPage.IsSearchInputVisibleAsync()).Should().BeTrue();
        (await emissionTypesPage.GetSearchPlaceholderAsync()).Should().Be("Search emission types or data...");

        await AssertEmissionTypeSearchAsync(emissionTypesPage, RandomEmissionTypeSearch());
        await AssertEmissionTypeSearchAsync(emissionTypesPage, "DIE");
        await AssertEmissionTypeSearchAsync(emissionTypesPage, "delete");
        await AssertEmissionTypeSearchAsync(emissionTypesPage, "GALLON");
        await AssertEmissionTypeSearchAsync(emissionTypesPage, "kwh");
    }

    [Test]
    public async Task T07_EmissionType_Add_DefaultView()
    {
        const string expectedPageTitle = "Add Emission Type";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();

        (await addEmissionTypePage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await addEmissionTypePage.IsCodeInputVisibleAsync()).Should().BeTrue();
        (await addEmissionTypePage.IsDisplayNameInputVisibleAsync()).Should().BeTrue();
        (await addEmissionTypePage.IsDefaultUnitDropdownVisibleAsync()).Should().BeTrue();
        (await addEmissionTypePage.IsDefaultEmissionCategoryDropdownVisibleAsync()).Should().BeTrue();
        (await addEmissionTypePage.IsCreateEmissionTypeBtnVisibleAsync()).Should().BeTrue();
        (await addEmissionTypePage.IsCancelBtnVisibleAsync()).Should().BeTrue();
    }
    
    [Test]
    public async Task T08_EmissionType_Add_UnitDropdown()
    {
        var expectedOptions = new[]
        {
            "KWH — Kilowatt-hour",
            "MI — US Miles",
            "SQFT — Square foot",
            "T — Tonne",
            "US_GAL — US Gallon",
            "USD — USD",
        };

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();

        var defaultUnitOptions = await addEmissionTypePage.GetDefaultUnitOptionsAsync();
        defaultUnitOptions.Should().BeEquivalentTo(expectedOptions);
    }

    [Test]
    public async Task T09_EmissionType_Add_CategoryDropdown()
    {
        var categoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await categoriesPage.OpenAsync();
        var expectedOptions = await categoriesPage.GetAllDisplayNamesWithGhgScopesAsync();

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();

        var categoryOptions = await addEmissionTypePage.GetDefaultEmissionCategoryOptionsAsync();
        categoryOptions.Should().Contain(expectedOptions);
    }

    [Test]
    public async Task T10_EmissionType_Add_EmptyFields()
    {
        const string expectedCodeError = "Code is required.";
        const string expectedDisplayNameError = "Display name is required.";
        const string expectedDefaultUnitError = "Default unit is required.";
        const string expectedDefaultCategoryError = "Default category is required.";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.ClickCreateEmissionTypeBtnAsync();

        (await addEmissionTypePage.GetCodeErrorAsync()).Should().Be(expectedCodeError);
        (await addEmissionTypePage.GetDisplayNameErrorAsync()).Should().Be(expectedDisplayNameError);
        (await addEmissionTypePage.GetDefaultUnitErrorAsync()).Should().Be(expectedDefaultUnitError);
        (await addEmissionTypePage.GetDefaultCategoryErrorAsync()).Should().Be(expectedDefaultCategoryError);
    }

    [Test]
    public async Task T11_EmissionType_Add_ExistingCode()
    {
        const string code = Config.SetupCode1;
        const string expectedAlertMessage = "Code should be unique.";
        var displayName = $"Type{DateTime.Now:yyyyMMddHHmmss}";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.FillCodeAsync(code);
        await addEmissionTypePage.FillDisplayNameAsync(displayName);
        await addEmissionTypePage.SelectDefaultUnitByCodeAsync(Config.SetupDefaultUnitCode1);
        await addEmissionTypePage.SelectRandomDefaultEmissionCategoryAsync();
        await addEmissionTypePage.ClickCreateEmissionTypeBtnAsync();

        (await addEmissionTypePage.GetAlertMessageAsync()).Should().Be(expectedAlertMessage);
    }

    [Test]
    public async Task T12_EmissionType_Add_CodeTooLong()
    {
        const string expectedCodeError = "Code must be at most 64 characters.";
        var randomCode = GenerateRandomString(65);

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.FillCodeAsync(randomCode);
        await addEmissionTypePage.ClickCreateEmissionTypeBtnAsync();

        (await addEmissionTypePage.GetCodeErrorAsync()).Should().Be(expectedCodeError);
    }

    [Test]
    public async Task T13_EmissionType_Add_DisplayNameTooLong()
    {
        const string expectedDisplayNameError = "Display name must be at most 256 characters.";
        var randomDisplayName = GenerateRandomString(257);

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.FillDisplayNameAsync(randomDisplayName);
        await addEmissionTypePage.ClickCreateEmissionTypeBtnAsync();

        (await addEmissionTypePage.GetDisplayNameErrorAsync()).Should().Be(expectedDisplayNameError);
    }

    [Test]
    public async Task T14_EmissionType_Add_ClickCancel()
    {
        const string expectedPageTitle = "Emission Types";
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var code = $"Code{stamp}";
        var displayName = $"Type{stamp}";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.FillCodeAsync(code);
        await addEmissionTypePage.FillDisplayNameAsync(displayName);
        await addEmissionTypePage.SelectDefaultUnitByCodeAsync(Config.SetupDefaultUnitCode1);
        await addEmissionTypePage.SelectRandomDefaultEmissionCategoryAsync();
        emissionTypesPage = await addEmissionTypePage.ClickCancelBtnAsync();

        (await emissionTypesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await emissionTypesPage.IsCodeInGridAsync(code)).Should().BeFalse();
    }

    [Test]
    public async Task T15_EmissionType_Add_Success()
    {
        const string expectedPageTitle = "Emission Types";
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var codePrefix = $"Code{stamp}";
        var displayNamePrefix = $"Type{stamp}";
        var code = codePrefix + GenerateRandomAlphanumericString(64 - codePrefix.Length);
        var displayName = displayNamePrefix + GenerateRandomAlphanumericString(256 - displayNamePrefix.Length);

        try
        {
            var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
            await emissionTypesPage.OpenAsync();
            var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
            await addEmissionTypePage.FillCodeAsync(code);
            await addEmissionTypePage.FillDisplayNameAsync(displayName);
            await addEmissionTypePage.SelectDefaultUnitByCodeAsync(Config.SetupDefaultUnitCode1);
            await addEmissionTypePage.SelectRandomDefaultEmissionCategoryAsync();
            emissionTypesPage = await addEmissionTypePage.CreateEmissionTypeAsync();

            (await emissionTypesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
            (await emissionTypesPage.IsCodeInGridAsync(code)).Should().BeTrue();
            (await emissionTypesPage.IsDisplayNameInGridAsync(displayName)).Should().BeTrue();
        }
        finally
        {
            await SqlHelper.DeleteEmissionTypeByCodeAsync(code);
        }
    }

    [Test]
    public async Task T16_EmissionType_ClickEditBtn()
    {
        const string expectedPageTitle = "Edit Emission Type";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var editEmissionTypePage = await emissionTypesPage.ClickEditBtnAsync(Config.SetupCode1);

        (await editEmissionTypePage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
    }

    [Test]
    public async Task T17_EmissionType_Edit_DefaultView()
    {
        const string expectedPageTitle = "Edit Emission Type";
        var expectedDefaultUnit = $"{Config.SetupDefaultUnitCode1} — {Config.SetupDefaultUnitName1}";
        var expectedDefaultEmissionCategory = Config.SetupDefaultEmissionCategory1;

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var (code, displayName) = await emissionTypesPage.GetCodeAndDisplayNameAsync(Config.SetupCode1);
        var editEmissionTypePage = await emissionTypesPage.ClickEditBtnAsync(Config.SetupCode1);

        (await editEmissionTypePage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await editEmissionTypePage.GetSubtitleAsync()).Should().Be(code);
        (await editEmissionTypePage.GetCodeAsync()).Should().Be(code);
        (await editEmissionTypePage.GetDisplayNameAsync()).Should().Be(displayName);
        (await editEmissionTypePage.GetDefaultUnitAsync()).Should().Be(expectedDefaultUnit);
        (await editEmissionTypePage.GetDefaultEmissionCategoryAsync()).Should().Be(expectedDefaultEmissionCategory);
        (await editEmissionTypePage.IsSaveEmissionTypeBtnVisibleAsync()).Should().BeTrue();
        (await editEmissionTypePage.IsSaveEmissionTypeBtnEnabledAsync()).Should().BeTrue();
        (await editEmissionTypePage.IsCancelBtnVisibleAsync()).Should().BeTrue();
        (await editEmissionTypePage.IsCancelBtnEnabledAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T18_EmissionType_Edit_EmptyFields()
    {
        const string expectedCodeError = "Code is required.";
        const string expectedDisplayNameError = "Display name is required.";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var editEmissionTypePage = await emissionTypesPage.ClickEditBtnAsync(Config.SetupCode1);
        await editEmissionTypePage.ClearCodeAsync();
        await editEmissionTypePage.ClearDisplayNameAsync();
        await editEmissionTypePage.ClickSaveEmissionTypeBtnAsync();

        (await editEmissionTypePage.GetCodeErrorAsync()).Should().Be(expectedCodeError);
        (await editEmissionTypePage.GetDisplayNameErrorAsync()).Should().Be(expectedDisplayNameError);
    }

    [Test]
    public async Task T19_EmissionType_Edit_ExistingCode()
    {
        const string expectedAlertMessage = "Code should be unique.";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var editEmissionTypePage = await emissionTypesPage.ClickEditBtnAsync(Config.SetupCode1);
        await editEmissionTypePage.FillCodeAsync(Config.SetupCode2);
        (await editEmissionTypePage.SaveAndGetAlertMessageAsync()).Should().Be(expectedAlertMessage);
    }

    [Test]
    public async Task T20_EmissionType_Edit_CodeTooLong()
    {
        const string expectedCodeError = "Code must be at most 64 characters.";
        var randomCode = GenerateRandomString(65);

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var editEmissionTypePage = await emissionTypesPage.ClickEditBtnAsync(Config.SetupCode1);
        await editEmissionTypePage.FillCodeAsync(randomCode);
        await editEmissionTypePage.ClickSaveEmissionTypeBtnAsync();

        (await editEmissionTypePage.GetCodeErrorAsync()).Should().Be(expectedCodeError);
    }

    [Test]
    public async Task T21_EmissionType_Edit_DisplayNameTooLong()
    {
        const string expectedDisplayNameError = "Display name must be at most 256 characters.";
        var randomDisplayName = GenerateRandomString(257);

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var editEmissionTypePage = await emissionTypesPage.ClickEditBtnAsync(Config.SetupCode1);
        await editEmissionTypePage.FillDisplayNameAsync(randomDisplayName);
        await editEmissionTypePage.ClickSaveEmissionTypeBtnAsync();

        (await editEmissionTypePage.GetDisplayNameErrorAsync()).Should().Be(expectedDisplayNameError);
    }

    [Test]
    public async Task T22_EmissionType_Edit_ClickCancel()
    {
        const string expectedPageTitle = "Emission Types";
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var updatedCode = $"Code{stamp}";
        var updatedDisplayName = $"Type{stamp}";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        var (code, displayName) = await emissionTypesPage.GetCodeAndDisplayNameAsync(Config.SetupCode1);
        var editEmissionTypePage = await emissionTypesPage.ClickEditBtnAsync(code);
        await editEmissionTypePage.FillCodeAsync(updatedCode);
        await editEmissionTypePage.FillDisplayNameAsync(updatedDisplayName);
        emissionTypesPage = await editEmissionTypePage.ClickCancelBtnAsync();

        (await emissionTypesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        var (codeAfterCancel, displayNameAfterCancel) = await emissionTypesPage.GetCodeAndDisplayNameAsync(code);
        codeAfterCancel.Should().Be(code);
        displayNameAfterCancel.Should().Be(displayName);
    }

    [Test]
    public async Task T23_EmissionType_Edit_Success()
    {
        const string expectedPageTitle = "Emission Types";
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var codePrefix = $"Code{stamp}";
        var displayNamePrefix = $"Type{stamp}";
        var code = codePrefix + GenerateRandomAlphanumericString(64 - codePrefix.Length);
        var displayName = displayNamePrefix + GenerateRandomAlphanumericString(256 - displayNamePrefix.Length);
        var expectedDefaultUnit = $"{Config.SetupDefaultUnitCode2} — {Config.SetupDefaultUnitName2}";
        object? emissionTypeId = null;

        try
        {
            await SqlHelper.RestoreEmissionTypeByCodeAsync(Config.SetupCode1);
            emissionTypeId = await SqlHelper.GetEmissionTypeIdByCodeAsync(Config.SetupCode1);

            var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
            await emissionTypesPage.OpenAsync();
            var editEmissionTypePage = await emissionTypesPage.ClickEditBtnAsync(Config.SetupCode1);
            await editEmissionTypePage.FillCodeAsync(code);
            await editEmissionTypePage.FillDisplayNameAsync(displayName);
            await editEmissionTypePage.SelectDefaultUnitByCodeAsync(Config.SetupDefaultUnitCode2);
            await editEmissionTypePage.SelectDefaultEmissionCategoryAsync(Config.SetupDefaultEmissionCategory2);
            emissionTypesPage = await editEmissionTypePage.SaveEmissionTypeAsync();

            (await emissionTypesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
            (await emissionTypesPage.IsCodeInGridAsync(code)).Should().BeTrue();
            (await emissionTypesPage.IsDisplayNameInGridAsync(displayName)).Should().BeTrue();
            (await emissionTypesPage.GetDefaultUnitByCodeAsync(code)).Should().Be(expectedDefaultUnit);
        }
        finally
        {
            if (emissionTypeId is not null)
                await SqlHelper.RestoreEmissionTypeAsync(
                    emissionTypeId,
                    Config.SetupCode1,
                    Config.SetupEmissionTypeName1,
                    Config.SetupDefaultUnitCode1,
                    Config.SetupDefaultEmissionCategory1);
        }
    }

    [Test]
    public async Task T24_EmissionType_Deactivate_Click()
    {
        var expectedMessage =
            $"{Config.SetupCode1} is still in use, so it cannot be deactivated. Aliases: {Config.SetupAliasEmissionType} (Data Ingestion) , {Config.SetupAliasFactor1} (Catalog Factor Mapping) Move these to another emission type, or remove them, before deactivating.";

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        await emissionTypesPage.ClickDeactivateBtnAsync(Config.SetupCode1);

        (await emissionTypesPage.IsDeactivateDialogVisibleAsync()).Should().BeFalse();
        (await emissionTypesPage.GetDeactivateBlockedMessageAsync()).Should().Be(expectedMessage);
        (await emissionTypesPage.IsDeactivateBlockedDismissBtnVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T25_EmissionType_Deactivate_Cancel()
    {
        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();
        await emissionTypesPage.ClickDeactivateBtnAsync(Config.SetupCode1);
        await emissionTypesPage.ClickDeactivateBlockedDismissBtnAsync();

        (await emissionTypesPage.IsDeactivateDialogVisibleAsync()).Should().BeFalse();
        (await emissionTypesPage.IsCodeInGridAsync(Config.SetupCode1)).Should().BeTrue();
    }

    [Test]
    public async Task T26_EmissionType_Deactivate_Success()
    {
        try
        {
            await SqlHelper.RestoreEmissionTypeByCodeAsync(Config.SetupCode3);

            var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
            await emissionTypesPage.OpenAsync();
            await emissionTypesPage.ClickDeactivateBtnAsync(Config.SetupCode3);
            await emissionTypesPage.ClickDeactivateDialogConfirmBtnAsync(Config.SetupCode3);

            (await emissionTypesPage.IsDeactivateDialogVisibleAsync()).Should().BeFalse();
            (await emissionTypesPage.IsCodeInGridAsync(Config.SetupCode3)).Should().BeFalse();
        }
        finally
        {
            await SqlHelper.RestoreEmissionTypeByCodeAsync(Config.SetupCode3);
        }
    }

    private static async Task AssertEmissionTypeSearchAsync(EmissionTypesPage page, string term)
    {
        await page.SearchAsync(term);

        var expected = (await SqlHelper.GetEmissionTypeGridRowsAsync())
            .Select(row => (row.Code, row.DisplayName, row.DefaultUnit))
            .Where(row => EmissionTypeMatchesSearch(row, term))
            .ToList();

        if (expected.Count == 0)
        {
            (await page.GetGridEmptyMessageAsync()).Should().Be("No emission types match your search.");
            return;
        }

        var actual = await page.GetAllGridRecordsAsync();
        actual.Should().BeEquivalentTo(expected);
        actual.Should().OnlyContain(row => EmissionTypeMatchesSearch(row, term));
    }

    private static string RandomEmissionTypeSearch()
    {
        var chars = GenerateRandomAlphanumericString(10).ToCharArray();
        chars[0] = (char)('a' + Random.Shared.Next(26));
        chars[1] = (char)('0' + Random.Shared.Next(10));
        return new string(chars);
    }

    private static bool EmissionTypeMatchesSearch(
        (string Code, string DisplayName, string DefaultUnit) row,
        string term) =>
        string.Join(' ', row.Code, row.DisplayName, row.DefaultUnit)
            .Contains(term, StringComparison.OrdinalIgnoreCase);

    private static async Task AssertCurrentPageSortedAsync(
        EmissionTypesPage emissionTypesPage,
        IReadOnlyList<string[]> expected,
        int dataColumnCount,
        string because)
    {
        var actual = (await emissionTypesPage.GetCurrentPageCellRowsAsync())
            .Select(row => DataCells(row, dataColumnCount))
            .ToList();
        actual.Select(RowText).Should().Equal(expected.Take(actual.Count).Select(RowText), because);
    }

    private static List<string[]> ExpectedSortedEmissionTypes(
        IReadOnlyList<string[]> emissionTypes,
        string column,
        int columnIndex,
        int codeIndex,
        bool ascending)
    {
        if (column.Equals("LATEST FACTOR", StringComparison.OrdinalIgnoreCase))
            return OrderByLatestFactor(emissionTypes, columnIndex, codeIndex, ascending).ToList();

        var values = emissionTypes
            .Select(row => Cell(row, columnIndex))
            .Where(value => !IsBlankSortValue(value))
            .ToList();
        var numeric = values.Count > 0 && values.All(value => TryParseSortNumber(value, out _));

        var ordered = numeric
            ? OrderByNumber(emissionTypes, columnIndex, codeIndex, ascending)
            : OrderByText(emissionTypes, columnIndex, codeIndex, ascending);

        return ordered.ToList();
    }

    private static IOrderedEnumerable<string[]> OrderByLatestFactor(
        IReadOnlyList<string[]> emissionTypes,
        int columnIndex,
        int codeIndex,
        bool ascending)
    {
        return ascending
            ? emissionTypes
                .OrderBy(row => LatestFactorRank(Cell(row, columnIndex)))
                .ThenBy(row => Cell(row, codeIndex), StringComparer.InvariantCultureIgnoreCase)
            : emissionTypes
                .OrderByDescending(row => LatestFactorRank(Cell(row, columnIndex)))
                .ThenBy(row => Cell(row, codeIndex), StringComparer.InvariantCultureIgnoreCase);
    }

    private static decimal LatestFactorRank(string value)
    {
        if (IsBlankSortValue(value) || value.Equals("No factors", StringComparison.OrdinalIgnoreCase))
            return decimal.MinValue;

        var year = System.Text.RegularExpressions.Regex.Match(value, @"\d{4}");
        return year.Success
            ? int.Parse(year.Value, CultureInfo.InvariantCulture)
            : decimal.MinValue;
    }

    private static IOrderedEnumerable<string[]> OrderByText(
        IReadOnlyList<string[]> emissionTypes,
        int columnIndex,
        int codeIndex,
        bool ascending)
    {
        return ascending
            ? emissionTypes
                .OrderBy(row => Cell(row, columnIndex), StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(row => Cell(row, codeIndex), StringComparer.InvariantCultureIgnoreCase)
            : emissionTypes
                .OrderByDescending(row => Cell(row, columnIndex), StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(row => Cell(row, codeIndex), StringComparer.InvariantCultureIgnoreCase);
    }

    private static IOrderedEnumerable<string[]> OrderByNumber(
        IReadOnlyList<string[]> emissionTypes,
        int columnIndex,
        int codeIndex,
        bool ascending)
    {
        return ascending
            ? emissionTypes
                .OrderBy(row => SortNumber(Cell(row, columnIndex)))
                .ThenBy(row => Cell(row, codeIndex), StringComparer.InvariantCultureIgnoreCase)
            : emissionTypes
                .OrderByDescending(row => SortNumber(Cell(row, columnIndex)))
                .ThenBy(row => Cell(row, codeIndex), StringComparer.InvariantCultureIgnoreCase);
    }

    private static string[] DataCells(string[] row, int dataColumnCount) =>
        row.Take(dataColumnCount).ToArray();

    private static string RowText(string[] row) => string.Join(" | ", row);

    private static string Cell(string[] row, int index) =>
        index >= 0 && index < row.Length ? row[index] : string.Empty;

    private static bool IsBlankSortValue(string value) =>
        string.IsNullOrWhiteSpace(value) || value is "—" or "-";

    private static decimal SortNumber(string value) =>
        TryParseSortNumber(value, out var number) ? number : decimal.MinValue;

    private static bool TryParseSortNumber(string value, out decimal number)
    {
        if (IsBlankSortValue(value))
        {
            number = default;
            return false;
        }

        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out number)
            || decimal.TryParse(value, NumberStyles.Number, CultureInfo.CurrentCulture, out number);
    }
}
