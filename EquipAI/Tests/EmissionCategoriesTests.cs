using EquipAI.Pages;
using EquipAI.Utils;
using FluentAssertions;

namespace EquipAI.Tests;

public class EmissionCategoriesTests : BaseTest
{
    [Test]
    public async Task T01_EmissionCategories_DefaultView()
    {
        const string expectedPageTitle = "Emission Categories";
        const string expectedMessage = "Edit display names and GHG scopes for the stable emission category catalog. Categories cannot be added or removed here: reports, dashboards and imports are built on this fixed list, so it changes with a release, not in the app.";

        var emissionCategoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await emissionCategoriesPage.OpenAsync();

        (await emissionCategoriesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await emissionCategoriesPage.GetMessageAsync()).Should().Be(expectedMessage);
        (await emissionCategoriesPage.IsGridVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T02_EmissionCategories_Grid_Columns()
    {
        var expectedColumns = new[]
        {
            "DISPLAY NAME",
            "GHG SCOPE",
            "ACTIONS",
        };

        var emissionCategoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await emissionCategoriesPage.OpenAsync();

        (await emissionCategoriesPage.GetGridColumnHeadersAsync()).Should().Equal(expectedColumns);
    }

    [Test]
    public async Task T03_EmissionCategories_Grid_Records()
    {
        var emissionCategoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await emissionCategoriesPage.OpenAsync();

        var expectedRows = (await SqlHelper.GetEmissionCategoryGridRowsAsync())
            .Select(category => (category.DisplayName, GhgScope: $"Scope {category.GhgScope}"))
            .ToList();

        var actualRows = await emissionCategoriesPage.GetGridRowsAsync();
        actualRows.Should().HaveCount(expectedRows.Count);
        actualRows.Should().Equal(expectedRows);
        (await emissionCategoriesPage.DoesEachRowHaveEditButtonAsync()).Should().BeTrue();

        foreach (var (displayName, ghgScope) in expectedRows)
            (await emissionCategoriesPage.IsEditButtonVisibleForRowAsync(displayName, ghgScope)).Should().BeTrue();
    }

    [Test]
    public async Task T04_EmissionCategories_Grid_Sorting()
    {
        var columns = new[] { "DISPLAY NAME", "GHG SCOPE" };

        var emissionCategoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await emissionCategoriesPage.OpenAsync();

        var categories = (await SqlHelper.GetEmissionCategoryGridRowsAsync())
            .Select(category => (category.DisplayName, GhgScope: $"Scope {category.GhgScope}"))
            .ToList();

        foreach (var column in columns)
        {
            await emissionCategoriesPage.ClickGridColumnAsync(column);
            (await emissionCategoriesPage.GetGridRowsAsync()).Should().Equal(
                ExpectedSortedCategories(categories, column, ascending: true),
                $"{column} ASC");

            await emissionCategoriesPage.ClickGridColumnAsync(column);
            (await emissionCategoriesPage.GetGridRowsAsync()).Should().Equal(
                ExpectedSortedCategories(categories, column, ascending: false),
                $"{column} DESC");

            await emissionCategoriesPage.ClickGridColumnAsync(column);
            (await emissionCategoriesPage.GetGridRowsAsync()).Should().Equal(
                ExpectedSortedCategories(categories, "DISPLAY NAME", ascending: true),
                $"{column} reset to DISPLAY NAME ASC");
        }
    }

    [Test]
    public async Task T05_EmissionCategories_Grid_Search()
    {
        var emissionCategoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await emissionCategoriesPage.OpenAsync();

        (await emissionCategoriesPage.IsSearchInputVisibleAsync()).Should().BeTrue();
        (await emissionCategoriesPage.GetSearchPlaceholderAsync()).Should().Be("Search categories or data...");

        await AssertEmissionCategorySearchAsync(emissionCategoriesPage, RandomCategorySearch());
        await AssertEmissionCategorySearchAsync(emissionCategoriesPage, "Fuel");
        await AssertEmissionCategorySearchAsync(emissionCategoriesPage, "pe 1");
    }

    [Test]
    public async Task T06_EmissionCategories_ClickEditBtn()
    {
        const string expectedPageTitle = "Edit Emission Category";

        var emissionCategoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await emissionCategoriesPage.OpenAsync();
        var editEmissionCategoryPage = await emissionCategoriesPage.ClickEditBtnInFirstRowAsync();

        (await editEmissionCategoryPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
    }

    [Test]
    public async Task T07_EmissionCategories_Edit_DefaultView()
    {
        const string expectedPageTitle = "Edit Emission Category";

        const string expectedSubtitle = "BUSINESS_TRAVEL";
        const string expectedRollupKeyText = "Rollup key: BusinessTravel (catalog-owned, read-only)";

        var emissionCategoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await emissionCategoriesPage.OpenAsync();
        var (displayNameFromGrid, ghgScopeFromGrid) = await emissionCategoriesPage.GetFirstRowDisplayNameAndScopeAsync();
        var editEmissionCategoryPage = await emissionCategoriesPage.ClickEditBtnInFirstRowAsync();

        (await editEmissionCategoryPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await editEmissionCategoryPage.GetSubtitleAsync()).Should().Be(expectedSubtitle);
        (await editEmissionCategoryPage.GetDisplayNameAsync()).Should().Be(displayNameFromGrid);
        (await editEmissionCategoryPage.GetGhgScopeAsync()).Should().Be(ghgScopeFromGrid);
        (await editEmissionCategoryPage.GetRollupKeyTextAsync()).Should().Be(expectedRollupKeyText);
        (await editEmissionCategoryPage.IsSaveCategoryBtnVisibleAsync()).Should().BeTrue();
        (await editEmissionCategoryPage.IsCancelBtnVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T08_EmissionCategories_Edit_EmptyDisplayName()
    {
        const string expectedDisplayNameError = "Display name is required.";

        var emissionCategoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await emissionCategoriesPage.OpenAsync();
        var editEmissionCategoryPage = await emissionCategoriesPage.ClickEditBtnInFirstRowAsync();
        await editEmissionCategoryPage.ClearDisplayNameAsync();
        await editEmissionCategoryPage.ClickSaveCategoryBtnAsync();

        (await editEmissionCategoryPage.GetDisplayNameErrorAsync()).Should().Be(expectedDisplayNameError);
    }

    [Test]
    public async Task T09_EmissionCategories_Edit_DisplayNameTooLong()
    {
        const string expectedDisplayNameError = "Display name must be at most 256 characters.";
        var tooLongDisplayName = GenerateRandomString(257);

        var emissionCategoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await emissionCategoriesPage.OpenAsync();
        var editEmissionCategoryPage = await emissionCategoriesPage.ClickEditBtnInFirstRowAsync();
        await editEmissionCategoryPage.ClearDisplayNameAsync();
        await editEmissionCategoryPage.FillDisplayNameAsync(tooLongDisplayName);
        await editEmissionCategoryPage.ClickSaveCategoryBtnAsync();

        (await editEmissionCategoryPage.GetDisplayNameErrorAsync()).Should().Be(expectedDisplayNameError);
    }

    [Test]
    public async Task T10_EmissionCategories_Edit_Success()
    {
        var updatedDisplayName = $"Name{DateTime.Now:yyyyMMddHHmmss}";
        object? emissionCategoryId = null;
        const string expectedDialogTitle = "Change GHG Scope?";

        var emissionCategoriesPage = new EmissionCategoriesPage(Fixture.Page);
        await emissionCategoriesPage.OpenAsync();
        var (originalDisplayName, originalGhgScope) = await emissionCategoriesPage.GetFirstRowDisplayNameAndScopeAsync();
        var originalScopeDigit = int.Parse(originalGhgScope.Split(' ', StringSplitOptions.RemoveEmptyEntries).Last());

        try
        {
            emissionCategoryId = await SqlHelper.GetEmissionCategoryIdByDisplayNameAsync(originalDisplayName);

            var editEmissionCategoryPage = await emissionCategoriesPage.ClickEditBtnInFirstRowAsync();
            await editEmissionCategoryPage.ClearDisplayNameAsync();
            await editEmissionCategoryPage.FillDisplayNameAsync(updatedDisplayName);
            var updatedGhgScope = await editEmissionCategoryPage.SelectAnyOtherGhgScopeAsync(originalGhgScope);
            var selectedGhgScope = updatedGhgScope;
            await editEmissionCategoryPage.ClickSaveCategoryBtnAsync();

            var expectedDialogMessage =
                $"Every report will move all emissions in \"{updatedDisplayName}\", including past years, from {originalGhgScope} to {selectedGhgScope}. Totals already shared outside EquipAI will no longer match.";

            await editEmissionCategoryPage.WaitForChangeGhgScopeDialogAsync();
            (await editEmissionCategoryPage.IsChangeGhgScopeDialogVisibleAsync()).Should().BeTrue();
            (await editEmissionCategoryPage.GetChangeGhgScopeDialogTitleAsync()).Should().Be(expectedDialogTitle);
            (await editEmissionCategoryPage.GetChangeGhgScopeDialogMessageAsync()).Should().Be(expectedDialogMessage);
            (await editEmissionCategoryPage.IsChangeGhgScopeDialogCancelBtnVisibleAsync()).Should().BeTrue();
            (await editEmissionCategoryPage.IsMoveToScopeBtnVisibleAsync(selectedGhgScope)).Should().BeTrue();

            await editEmissionCategoryPage.ClickChangeGhgScopeDialogCancelBtnAsync();
            (await editEmissionCategoryPage.IsChangeGhgScopeDialogVisibleAsync()).Should().BeFalse();
            (await editEmissionCategoryPage.GetGhgScopeAsync()).Should().Be(selectedGhgScope);

            updatedGhgScope = await editEmissionCategoryPage.SelectAnyOtherGhgScopeAsync(selectedGhgScope);
            await editEmissionCategoryPage.ClickSaveCategoryBtnAsync();

            expectedDialogMessage =
                $"Every report will move all emissions in \"{updatedDisplayName}\", including past years, from {originalGhgScope} to {updatedGhgScope}. Totals already shared outside EquipAI will no longer match.";

            await editEmissionCategoryPage.WaitForChangeGhgScopeDialogAsync();
            (await editEmissionCategoryPage.IsChangeGhgScopeDialogVisibleAsync()).Should().BeTrue();
            (await editEmissionCategoryPage.GetChangeGhgScopeDialogTitleAsync()).Should().Be(expectedDialogTitle);
            (await editEmissionCategoryPage.GetChangeGhgScopeDialogMessageAsync()).Should().Be(expectedDialogMessage);
            (await editEmissionCategoryPage.IsChangeGhgScopeDialogCancelBtnVisibleAsync()).Should().BeTrue();
            (await editEmissionCategoryPage.IsMoveToScopeBtnVisibleAsync(updatedGhgScope)).Should().BeTrue();

            emissionCategoriesPage = await editEmissionCategoryPage.ClickMoveToScopeBtnAsync(updatedGhgScope);

            (await emissionCategoriesPage.IsEditButtonVisibleForRowAsync(updatedDisplayName, updatedGhgScope)).Should().BeTrue();

            editEmissionCategoryPage = await emissionCategoriesPage.ClickEditBtnAsync(updatedDisplayName, updatedGhgScope);
            (await editEmissionCategoryPage.GetSubtitleAsync()).Should().Be("BUSINESS_TRAVEL");
            (await editEmissionCategoryPage.GetDisplayNameAsync()).Should().Be(updatedDisplayName);
            (await editEmissionCategoryPage.GetGhgScopeAsync()).Should().Be(updatedGhgScope);
        }
        finally
        {
            if (emissionCategoryId is not null)
            {
                await SqlHelper.RestoreEmissionCategoryAsync(
                    emissionCategoryId,
                    originalDisplayName,
                    originalScopeDigit);
            }
        }
    }

    private static async Task AssertEmissionCategorySearchAsync(EmissionCategoriesPage page, string term)
    {
        await page.SearchAsync(term);

        var expected = (await SqlHelper.GetEmissionCategoryGridRowsAsync())
            .Select(category => (category.DisplayName, GhgScope: $"Scope {category.GhgScope}"))
            .Where(row => CategoryMatchesSearch(row, term))
            .ToList();

        if (expected.Count == 0)
        {
            (await page.GetGridEmptyMessageAsync()).Should().Be("No emission categories match your search.");
            return;
        }

        var actual = await page.GetGridRowsAsync();
        actual.Should().BeEquivalentTo(expected);
        actual.Should().OnlyContain(row => CategoryMatchesSearch(row, term));
    }

    private static string RandomCategorySearch()
    {
        var chars = GenerateRandomAlphanumericString(10).ToCharArray();
        chars[0] = (char)('a' + Random.Shared.Next(26));
        chars[1] = (char)('0' + Random.Shared.Next(10));
        return new string(chars);
    }

    private static bool CategoryMatchesSearch((string DisplayName, string GhgScope) row, string term) =>
        string.Join(' ', row.DisplayName, row.GhgScope)
            .Contains(term, StringComparison.OrdinalIgnoreCase);

    private static List<(string DisplayName, string GhgScope)> ExpectedSortedCategories(
        IReadOnlyList<(string DisplayName, string GhgScope)> categories,
        string column,
        bool ascending)
    {
        Func<(string DisplayName, string GhgScope), string> key = column switch
        {
            "DISPLAY NAME" => row => row.DisplayName,
            "GHG SCOPE" => row => row.GhgScope,
            _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown emission categories grid column."),
        };

        var ordered = ascending
            ? categories
                .OrderBy(key, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.DisplayName, StringComparer.OrdinalIgnoreCase)
            : categories
                .OrderByDescending(key, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.DisplayName, StringComparer.OrdinalIgnoreCase);

        return ordered.ToList();
    }
}
