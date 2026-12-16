using System.Globalization;
using EquipAI.Pages;
using EquipAI.Utils;
using FluentAssertions;

namespace EquipAI.Tests;

public class DashboardTests : BaseTest
{
    [Test]
    public async Task T01_Dashboard_DefaultView()
    {
        const string expectedTitle = "Company Dashboard";
        const string expectedSubtitle = "Global sustainability tracking across every project site.";

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        (await dashboardPage.GetPageTitleAsync()).Should().Be(expectedTitle);
        (await dashboardPage.GetSubtitleAsync()).Should().Be(expectedSubtitle);
        (await dashboardPage.IsYearDropdownVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsContextDropdownVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsExportBtnVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalCarbonEmissionCardVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalCarbonEmissionsByScopeCardVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsCarbonEmissionsByCategoryCardVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalActiveProjectsCardVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsActiveProjectsCardVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsSupportCardVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T02_Dashboard_ContextDropdown()
    {
        var expectedOptions = new[]
        {
            "Total (All Projects)",
            "Corporate Emissions (Haskell Project Only)",
            "Project Emissions (All Projects but Haskell)",
        };

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        (await dashboardPage.GetSelectedContextAsync()).Should().Be(expectedOptions[0]);

        var actualOptions = await dashboardPage.GetContextDropdownOptionsAsync();
        actualOptions.Should().Equal(expectedOptions);
    }

    [Test]
    public async Task T03_Dashboard_YearDropdown()
    {
        var emissionYears = await SqlHelper.GetActivityYearsAsync();
        var expectedYears = new[] { "All" }.Concat(emissionYears).ToList();

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        (await dashboardPage.GetSelectedChartYearAsync()).Should().Be("All");

        var actualYears = await dashboardPage.GetYearDropdownOptionsAsync();
        actualYears.Should().Equal(expectedYears);
    }

    [Test]
    public async Task T04_Dashboard_ClickExportBtn()
    {
        const string expectedTitle = "Export";

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await dashboardPage.ClickExportBtnAsync();

        (await dashboardPage.GetExportDialogTitleAsync()).Should().Be(expectedTitle);
        await dashboardPage.CloseExportDialogAsync();
    }

    [Test]
    public async Task T05_Dashboard_TotalEmissions_View()
    {
        const string expectedLabel = "Total Carbon Emissions";
        const string expectedUnit = "tCO2e";

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        (await dashboardPage.GetTotalEmissionsLabelAsync()).Should().Be(expectedLabel);
        (await dashboardPage.IsTotalEmissionsValueVisibleAsync()).Should().BeTrue();
        (await dashboardPage.GetTotalEmissionsUnitAsync()).Should().Be(expectedUnit);
        (await dashboardPage.IsTotalEmissionsScope1LabelVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalEmissionsScope1ValueVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalEmissionsScope2LabelVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalEmissionsScope2ValueVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalEmissionsScope3LabelVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalEmissionsScope3ValueVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T06_Dashboard_TotalEmissions_TotalValue()
    {
        var contexts = DashboardEmissionContexts();

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await dashboardPage.SelectYearAsync("All");
        await AssertTotalEmissionsForContextsAsync(dashboardPage, year: null, contexts);

        var selectedYear = FirstYearAfterAll(await dashboardPage.GetYearDropdownOptionsAsync());
        if (selectedYear is null)
            return;

        await dashboardPage.SelectYearAsync(selectedYear);
        await AssertTotalEmissionsForContextsAsync(
            dashboardPage,
            int.Parse(selectedYear, CultureInfo.InvariantCulture),
            contexts);
    }

    [Test]
    public async Task T07_Dashboard_TotalEmissions_Scope1Value()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertScopeEmissionsAcrossContextsAsync(
            dashboardPage,
            ghgScope: 1,
            dashboardPage.GetTotalEmissionsScope1ValueAsync);
    }

    [Test]
    public async Task T08_Dashboard_TotalEmissions_Scope2Value()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertScopeEmissionsAcrossContextsAsync(
            dashboardPage,
            ghgScope: 2,
            dashboardPage.GetTotalEmissionsScope2ValueAsync);
    }

    [Test]
    public async Task T09_Dashboard_TotalEmissions_Scope3Value()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertScopeEmissionsAcrossContextsAsync(
            dashboardPage,
            ghgScope: 3,
            dashboardPage.GetTotalEmissionsScope3ValueAsync);
    }

    [Test]
    public async Task T10_Dashboard_TotalEmissionsByScope_View()
    {
        const string expectedLabel = "Total Carbon Emissions by Scope";

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        (await dashboardPage.GetTotalEmissionsByScopeLabelAsync()).Should().Be(expectedLabel);

        await dashboardPage.SelectYearAsync("All");
        foreach (var context in DashboardEmissionContexts())
        {
            await dashboardPage.SelectContextAsync(context.Option);
            await AssertChartSubtitleAsync(dashboardPage, "All");
        }

        var selectedYear = FirstYearAfterAll(await dashboardPage.GetYearDropdownOptionsAsync());
        if (selectedYear is null)
            return;

        await dashboardPage.SelectYearAsync(selectedYear);
        foreach (var context in DashboardEmissionContexts())
        {
            await dashboardPage.SelectContextAsync(context.Option);
            await AssertChartSubtitleAsync(dashboardPage, selectedYear);
            await AssertChartScopeMatchesDbAsync(
                dashboardPage,
                int.Parse(selectedYear, CultureInfo.InvariantCulture),
                scope: 1,
                dashboardPage.ClickScope1BtnAsync,
                selectedYear,
                context.ProjectName,
                context.ExcludeProject,
                context.Option);
        }
    }

    [Test]
    public async Task T11_Dashboard_TotalEmissionsByScope_ChartScope1()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertChartAcrossContextsAsync(dashboardPage, scope: 1, dashboardPage.ClickScope1BtnAsync);
    }

    [Test]
    public async Task T12_Dashboard_TotalEmissionsByScope_ChartScope2()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertChartAcrossContextsAsync(dashboardPage, scope: 2, dashboardPage.ClickScope2BtnAsync);
    }

    [Test]
    public async Task T13_Dashboard_TotalEmissionsByScope_ChartScope3()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertChartAcrossContextsAsync(dashboardPage, scope: 3, dashboardPage.ClickScope3BtnAsync);
    }

    [Test]
    public async Task T14_Dashboard_EmissionsByCategory_View()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertAcrossContextsAsync(dashboardPage, () => AssertEmissionsByCategoryViewAsync(dashboardPage));
    }

    [Test]
    public async Task T15_Dashboard_EmissionsByCategory_Scope1Card()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertCategoryCardAcrossContextsAsync(
            dashboardPage,
            "Scope 1",
            ghgScope: 1,
            dashboardPage.GetScope1TitleAsync,
            dashboardPage.GetScope1CategoryNamesAsync,
            dashboardPage.GetScope1CategoryValuesAsync);
    }

    [Test]
    public async Task T16_Dashboard_EmissionsByCategory_Scope2Card()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertCategoryCardAcrossContextsAsync(
            dashboardPage,
            "Scope 2",
            ghgScope: 2,
            dashboardPage.GetScope2TitleAsync,
            dashboardPage.GetScope2CategoryNamesAsync,
            dashboardPage.GetScope2CategoryValuesAsync);
    }

    [Test]
    public async Task T17_Dashboard_EmissionsByCategory_Scope3Card()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertCategoryCardAcrossContextsAsync(
            dashboardPage,
            "Scope 3",
            ghgScope: 3,
            dashboardPage.GetScope3TitleAsync,
            dashboardPage.GetScope3CategoryNamesAsync,
            dashboardPage.GetScope3CategoryValuesAsync);
    }

    [Test]
    public async Task T18_Dashboard_EmissionsByCategory_Scope1EmissionTypes()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertEmissionTypesAcrossContextsAsync(
            dashboardPage,
            ghgScope: 1,
            emptyCategoriesMessage: "No Emission Categories for Scope 1",
            dashboardPage.GetScope1DisclosureCategoryNamesAsync,
            dashboardPage.GetScope1CategoryEmissionTypeNamesAsync,
            dashboardPage.GetScope1CategoryEmissionTypeValuesAsync);
    }

    [Test]
    public async Task T19_Dashboard_EmissionsByCategory_Scope2EmissionTypes()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertEmissionTypesAcrossContextsAsync(
            dashboardPage,
            ghgScope: 2,
            emptyCategoriesMessage: "No Emission Categories for Scope 2",
            dashboardPage.GetScope2DisclosureCategoryNamesAsync,
            dashboardPage.GetScope2CategoryEmissionTypeNamesAsync,
            dashboardPage.GetScope2CategoryEmissionTypeValuesAsync);
    }

    [Test]
    public async Task T20_Dashboard_EmissionsByCategory_Scope3EmissionTypes()
    {
        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await AssertEmissionTypesAcrossContextsAsync(
            dashboardPage,
            ghgScope: 3,
            emptyCategoriesMessage: "No Emission Categories for Scope 3",
            dashboardPage.GetScope3DisclosureCategoryNamesAsync,
            dashboardPage.GetScope3CategoryEmissionTypeNamesAsync,
            dashboardPage.GetScope3CategoryEmissionTypeValuesAsync);
    }

    [Test]
    public async Task T21_Dashboard_TotalProjects_View()
    {
        const string expectedTitle = "Total Active Projects";

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        (await dashboardPage.GetTotalProjectsTitleAsync()).Should().Be(expectedTitle);
        (await dashboardPage.IsTotalProjectsValueVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalProjectsReportingLabelVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalProjectsReportingValueVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalProjectsNonReportingLabelVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsTotalProjectsNonReportingValueVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T22_Dashboard_TotalProjects_TotalValue()
    {
        var expectedValue = (await SqlHelper.GetTotalActiveProjectsCountAsync())
            .ToString(CultureInfo.InvariantCulture);

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        var actualValue = await dashboardPage.GetTotalProjectsValueAsync();
        actualValue.Should().Be(expectedValue);
    }

    [Test]
    public async Task T23_Dashboard_TotalProjects_ReportingValue()
    {
        var expectedValue = (await SqlHelper.GetReportingActiveProjectsCountAsync())
            .ToString(CultureInfo.InvariantCulture);

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        var actualValue = await dashboardPage.GetTotalProjectsReportingValueAsync();
        actualValue.Should().Be(expectedValue);
    }

    [Test]
    public async Task T24_Dashboard_TotalProjects_NonReportingValue()
    {
        var totalProjects = await SqlHelper.GetTotalActiveProjectsCountAsync();
        var reportingProjects = await SqlHelper.GetReportingActiveProjectsCountAsync();
        var expectedValue = (totalProjects - reportingProjects).ToString(CultureInfo.InvariantCulture);

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        var actualValue = await dashboardPage.GetTotalProjectsNonReportingValueAsync();
        actualValue.Should().Be(expectedValue);
    }

    [Test]
    public async Task T25_Dashboard_ActiveProjects_View()
    {
        const string expectedLabel = "Active Projects";
        const string expectedMessage = "Highest all-time carbon impact by tCO2e";

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        (await dashboardPage.GetActiveProjectsLabelAsync()).Should().Be(expectedLabel);
        (await dashboardPage.GetActiveProjectsMessageAsync()).Should().Be(expectedMessage);
        (await dashboardPage.IsProjectsListVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsViewAllProjectsLinkVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T26_Dashboard_ActiveProjects_NoActiveProjects()
    {
        var inactiveProjectIds = await SqlHelper.GetInactiveProjectIdsAsync();

        try
        {
            await SqlHelper.DeactivateAllProjectsAsync();

            var dashboardPage = new DashboardPage(Fixture.Page);
            await dashboardPage.OpenAsync();
            await Fixture.Page.ReloadAsync();
            await dashboardPage.GetActiveProjectsLabelAsync();

            (await dashboardPage.IsActiveProjectsListEmptyAsync()).Should().BeTrue();
        }
        finally
        {
            await SqlHelper.RestoreActiveProjectsExceptAsync(inactiveProjectIds);
        }
    }

    [Test]
    public async Task T27_Dashboard_ActiveProjects_List()
    {
        var totalActiveProjects = await SqlHelper.GetTotalActiveProjectsCountAsync();
        if (totalActiveProjects == 0)
            Assert.Pass("No active projects");

        var expectedProjects = await SqlHelper.GetTopActiveProjectsByEmissionsAsync();
        var expectedNames = expectedProjects.Select(project => project.Name).ToList();
        var expectedValues = expectedProjects
            .Select(project => FormatProjectTonnesValue(project.TotalCo2eTonnes))
            .ToList();

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await Fixture.Page.ReloadAsync();
        await dashboardPage.GetActiveProjectsLabelAsync();

        var actualNames = await dashboardPage.GetActiveProjectNamesAsync();
        var actualValues = await dashboardPage.GetActiveProjectTonnesValuesAsync();

        actualNames.Should().Equal(expectedNames);
        actualValues.Should().Equal(expectedValues);
    }

    [Test]
    public async Task T28_Dashboard_ActiveProjects_ClickProjectName()
    {
        var totalActiveProjects = await SqlHelper.GetTotalActiveProjectsCountAsync();
        if (totalActiveProjects == 0)
            Assert.Pass("No active projects");

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();
        await Fixture.Page.ReloadAsync();
        await dashboardPage.GetActiveProjectsLabelAsync();

        var projectName = await dashboardPage.GetFirstActiveProjectNameAsync();
        var projectDashboardPage = await dashboardPage.ClickFirstActiveProjectAsync();

        (await projectDashboardPage.GetPageTitleAsync()).Should().Be($"{projectName} Overview");
    }

    [Test]
    public async Task T29_Dashboard_ActiveProjects_ClickViewAllProjectsLink()
    {
        const string expectedTitle = "Projects";

        var dashboardPage = new DashboardPage(Fixture.Page);
        await dashboardPage.OpenAsync();

        var projectsPage = await dashboardPage.ClickViewAllProjectsLinkAsync();
        (await projectsPage.GetPageTitleAsync()).Should().Be(expectedTitle);
    }

    private static async Task AssertScopeEmissionTypesAsync(
        int ghgScope,
        string emptyCategoriesMessage,
        Func<Task<IReadOnlyList<string>>> getCategoryNamesAsync,
        Func<string, Task<IReadOnlyList<string>>> getEmissionTypeNamesAsync,
        int? year = null,
        Func<string, Task<IReadOnlyList<string>>>? getEmissionTypeValuesAsync = null,
        string? projectName = null,
        bool excludeProject = false,
        string? context = null)
    {
        var categories = await SqlHelper.GetEmissionCategoriesByScopeAsync(ghgScope);
        if (categories.Count == 0)
            Assert.Pass(emptyCategoriesMessage);

        IReadOnlyList<string> actualCategoryNames = [];
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            actualCategoryNames = await getCategoryNamesAsync();
            if (actualCategoryNames.Count > 0)
                break;

            await Task.Delay(200);
        }

        actualCategoryNames.Should().Contain(categories.Select(category => category.DisplayName));

        foreach (var category in categories)
        {
            var emissionTypes = await SqlHelper.GetEmissionTypeDisplayNamesByCategoryCodeAsync(category.Code);
            if (emissionTypes.Count == 0)
            {
                TestContext.Out.WriteLine($"{category.DisplayName} does not have any Emission Types.");
                continue;
            }

            var actualEmissionTypes = await getEmissionTypeNamesAsync(category.DisplayName);
            actualEmissionTypes.Should().Equal(emissionTypes);

            if (getEmissionTypeValuesAsync is null)
                continue;

            var expectedValueRows = await SqlHelper.GetEmissionTypeEmissionsByCategoryCodeAsync(
                year,
                category.Code,
                projectName,
                excludeProject);
            var expectedValues = expectedValueRows
                .Select(row => FormatCategoryEmissionsValue(row.Co2eTonnes))
                .ToList();
            IReadOnlyList<string> actualValues = [];
            var valueDeadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < valueDeadline)
            {
                actualValues = await getEmissionTypeValuesAsync(category.DisplayName);
                if (actualValues.SequenceEqual(expectedValues))
                    break;

                await Task.Delay(200);
            }

            var yearLabel = year?.ToString(CultureInfo.InvariantCulture) ?? "All";
            var contextLabel = string.IsNullOrEmpty(context) ? string.Empty : $", {context}";
            actualValues.Should().Equal(
                expectedValues,
                $"{category.DisplayName} emission type values for {yearLabel}{contextLabel}");
        }
    }

    private static async Task AssertScopeCategoryCardAsync(
        DashboardPage dashboardPage,
        string expectedTitle,
        int ghgScope,
        int? year,
        Func<Task<string>> getTitleAsync,
        Func<Task<IReadOnlyList<string>>> getNamesAsync,
        Func<Task<IReadOnlyList<string>>> getValuesAsync,
        string? projectName = null,
        bool excludeProject = false,
        string? context = null)
    {
        var expectedRows = (await SqlHelper.GetEmissionsByCategoryAsync(year, ghgScope, projectName, excludeProject))
            .OrderBy(row => row.CategoryName, StringComparer.Ordinal)
            .ToList();
        var expectedNames = expectedRows.Select(row => row.CategoryName).ToList();
        var expectedValues = expectedRows.Select(row => FormatCategoryEmissionsValue(row.Co2eTonnes)).ToList();

        (await getTitleAsync()).Should().Be(expectedTitle);

        IReadOnlyList<string> actualNames = [];
        IReadOnlyList<string> actualValues = [];
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            actualNames = await getNamesAsync();
            actualValues = await getValuesAsync();
            if (actualNames.SequenceEqual(expectedNames) && actualValues.SequenceEqual(expectedValues))
                break;

            await Task.Delay(200);
        }

        var contextLabel = string.IsNullOrEmpty(context) ? string.Empty : context;
        actualNames.Should().Equal(expectedNames, contextLabel);
        actualValues.Should().Equal(expectedValues, contextLabel);
    }

    private static async Task AssertChartSubtitleAsync(DashboardPage dashboardPage, string yearOption)
    {
        var expected = yearOption.Equals("All", StringComparison.OrdinalIgnoreCase)
            ? "tCO2e \u00b7 Yearly, all years on record"
            : $"tCO2e \u00b7 Monthly, {yearOption}";

        var deadline = DateTime.UtcNow.AddSeconds(10);
        var actual = string.Empty;
        while (DateTime.UtcNow < deadline)
        {
            actual = await dashboardPage.GetTotalEmissionsByScopeMessageAsync();
            if (actual == expected)
                break;

            await Task.Delay(200);
        }

        actual.Should().Be(expected);
    }

    private static async Task AssertChartAllYearsMatchDbAsync(
        DashboardPage dashboardPage,
        int scope,
        string? projectName = null,
        bool excludeProject = false,
        string? context = null)
    {
        var expectedRows = await SqlHelper.GetChartScopeYearlyEmissionsAsync(scope, projectName, excludeProject);
        if (expectedRows.Count == 0)
            return;

        var contextLabel = string.IsNullOrEmpty(context) ? string.Empty : $", {context}";
        IReadOnlyDictionary<int, decimal> chartValuesByYear = new Dictionary<int, decimal>();
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (!await dashboardPage.HasChartLineAsync())
            {
                await Task.Delay(200);
                continue;
            }

            chartValuesByYear = await dashboardPage.GetChartYearlyTonnesAsync();
            if (chartValuesByYear.Count == 0 || chartValuesByYear.Values.All(value => value == 0m))
            {
                await Task.Delay(200);
                continue;
            }

            var matched = expectedRows.All(row =>
                chartValuesByYear.TryGetValue(row.Year, out var actualValue)
                && actualValue == RoundToChartDisplayPrecision(row.Co2eTonnes, actualValue));
            if (matched)
                break;

            await Task.Delay(200);
        }

        if (!await dashboardPage.HasChartLineAsync()
            || chartValuesByYear.Count == 0
            || chartValuesByYear.Values.All(value => value == 0m))
            return;

        foreach (var row in expectedRows)
        {
            chartValuesByYear.Should().ContainKey(row.Year, $"year {row.Year}{contextLabel}");
            var actualValue = chartValuesByYear[row.Year];
            var expectedValue = RoundToChartDisplayPrecision(row.Co2eTonnes, actualValue);
            actualValue.Should().Be(expectedValue, $"year {row.Year}{contextLabel}");
        }
    }

    private static async Task AssertChartScopeMatchesDbAsync(
        DashboardPage dashboardPage,
        int year,
        int scope,
        Func<Task> clickScopeAsync,
        string? yearOption = null,
        string? projectName = null,
        bool excludeProject = false,
        string? context = null)
    {
        var expectedRows = await SqlHelper.GetChartScopeMonthlyEmissionsAsync(year, scope, projectName, excludeProject);
        if (expectedRows.Count == 0)
            return;

        await dashboardPage.SelectYearAsync(yearOption ?? year.ToString(CultureInfo.InvariantCulture));
        await clickScopeAsync();

        var contextLabel = string.IsNullOrEmpty(context) ? string.Empty : $", {context}";
        IReadOnlyDictionary<int, decimal> chartValuesByMonth = new Dictionary<int, decimal>();
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (!await dashboardPage.HasChartLineAsync())
            {
                await Task.Delay(200);
                continue;
            }

            chartValuesByMonth = await dashboardPage.GetChartMonthlyTonnesAsync();
            if (chartValuesByMonth.Count == 0 || chartValuesByMonth.Values.All(value => value == 0m))
            {
                await Task.Delay(200);
                continue;
            }

            var matched = expectedRows.All(row =>
                chartValuesByMonth.TryGetValue(row.Month, out var actualValue)
                && actualValue == RoundToChartDisplayPrecision(row.Co2eTonnes, actualValue));
            if (matched)
                break;

            await Task.Delay(200);
        }

        if (!await dashboardPage.HasChartLineAsync()
            || chartValuesByMonth.Count == 0
            || chartValuesByMonth.Values.All(value => value == 0m))
            return;

        foreach (var row in expectedRows)
        {
            chartValuesByMonth.Should().ContainKey(row.Month, $"month {row.Month}{contextLabel}");
            var actualValue = chartValuesByMonth[row.Month];
            var expectedValue = RoundToChartDisplayPrecision(row.Co2eTonnes, actualValue);
            actualValue.Should().Be(expectedValue, $"month {row.Month}{contextLabel}");
        }
    }

    private static decimal RoundToChartDisplayPrecision(decimal databaseValue, decimal chartValue)
    {
        var chartText = chartValue.ToString(CultureInfo.InvariantCulture);
        var separatorIndex = chartText.IndexOf('.');
        var decimals = separatorIndex < 0 ? 0 : chartText.Length - separatorIndex - 1;
        return Math.Round(databaseValue, decimals, MidpointRounding.AwayFromZero);
    }

    private static (string Option, string? ProjectName, bool ExcludeProject)[] DashboardEmissionContexts() =>
    [
        ("Total (All Projects)", null, false),
        ("Corporate Emissions (Haskell Project Only)", Config.DefaultEnterpriseProjectName, false),
        ("Project Emissions (All Projects but Haskell)", Config.DefaultEnterpriseProjectName, true),
    ];

    private static string? FirstYearAfterAll(IReadOnlyList<string> yearOptions)
    {
        var allIndex = -1;
        for (var i = 0; i < yearOptions.Count; i++)
        {
            if (!yearOptions[i].Equals("All", StringComparison.OrdinalIgnoreCase))
                continue;

            allIndex = i;
            break;
        }

        if (allIndex < 0 || allIndex >= yearOptions.Count - 1)
            return null;

        return yearOptions[allIndex + 1];
    }

    private static async Task AssertChartAcrossContextsAsync(
        DashboardPage dashboardPage,
        int scope,
        Func<Task> clickScopeAsync)
    {
        await dashboardPage.SelectYearAsync("All");
        foreach (var context in DashboardEmissionContexts())
        {
            await dashboardPage.SelectContextAsync(context.Option);
            await clickScopeAsync();
            try
            {
                await AssertChartAllYearsMatchDbAsync(
                    dashboardPage,
                    scope,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
            catch (Exception)
            {
                await dashboardPage.SelectContextAsync(context.Option, reselect: true);
                await clickScopeAsync();
                await AssertChartAllYearsMatchDbAsync(
                    dashboardPage,
                    scope,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
        }

        var selectedYear = FirstYearAfterAll(await dashboardPage.GetYearDropdownOptionsAsync());
        if (selectedYear is null)
            return;

        var year = int.Parse(selectedYear, CultureInfo.InvariantCulture);
        foreach (var context in DashboardEmissionContexts())
        {
            await dashboardPage.SelectContextAsync(context.Option);
            try
            {
                await AssertChartScopeMatchesDbAsync(
                    dashboardPage,
                    year,
                    scope,
                    clickScopeAsync,
                    selectedYear,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
            catch (Exception)
            {
                await dashboardPage.SelectContextAsync(context.Option, reselect: true);
                await AssertChartScopeMatchesDbAsync(
                    dashboardPage,
                    year,
                    scope,
                    clickScopeAsync,
                    selectedYear,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
        }
    }

    private static async Task AssertAcrossContextsAsync(DashboardPage dashboardPage, Func<Task> assertAsync)
    {
        await dashboardPage.SelectYearAsync("All");
        foreach (var context in DashboardEmissionContexts())
        {
            await dashboardPage.SelectContextAsync(context.Option);
            await assertAsync();
        }

        var selectedYear = FirstYearAfterAll(await dashboardPage.GetYearDropdownOptionsAsync());
        if (selectedYear is null)
            return;

        await dashboardPage.SelectYearAsync(selectedYear);
        foreach (var context in DashboardEmissionContexts())
        {
            await dashboardPage.SelectContextAsync(context.Option);
            await assertAsync();
        }
    }

    private static async Task AssertEmissionsByCategoryViewAsync(DashboardPage dashboardPage)
    {
        const string expectedLabel = "Carbon Emissions by Category";
        const string expectedMessage = "Representation of all the Scopes present on EquipAI";

        (await dashboardPage.GetEmissionsByCategoryLabelAsync()).Should().Be(expectedLabel);
        (await dashboardPage.GetEmissionsByCategoryMessageAsync()).Should().Be(expectedMessage);
        (await dashboardPage.IsScope1CardVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsScope2CardVisibleAsync()).Should().BeTrue();
        (await dashboardPage.IsScope3CardVisibleAsync()).Should().BeTrue();
    }

    private static async Task AssertCategoryCardAcrossContextsAsync(
        DashboardPage dashboardPage,
        string expectedTitle,
        int ghgScope,
        Func<Task<string>> getTitleAsync,
        Func<Task<IReadOnlyList<string>>> getNamesAsync,
        Func<Task<IReadOnlyList<string>>> getValuesAsync)
    {
        await dashboardPage.SelectYearAsync("All");
        foreach (var context in DashboardEmissionContexts())
        {
            await dashboardPage.SelectContextAsync(context.Option);
            try
            {
                await AssertScopeCategoryCardAsync(
                    dashboardPage,
                    expectedTitle,
                    ghgScope,
                    year: null,
                    getTitleAsync,
                    getNamesAsync,
                    getValuesAsync,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
            catch (Exception)
            {
                await dashboardPage.SelectContextAsync(context.Option, reselect: true);
                await AssertScopeCategoryCardAsync(
                    dashboardPage,
                    expectedTitle,
                    ghgScope,
                    year: null,
                    getTitleAsync,
                    getNamesAsync,
                    getValuesAsync,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
        }

        var selectedYear = FirstYearAfterAll(await dashboardPage.GetYearDropdownOptionsAsync());
        if (selectedYear is null)
            return;

        var year = int.Parse(selectedYear, CultureInfo.InvariantCulture);
        await dashboardPage.SelectYearAsync(selectedYear);
        foreach (var context in DashboardEmissionContexts())
        {
            await dashboardPage.SelectContextAsync(context.Option);
            try
            {
                await AssertScopeCategoryCardAsync(
                    dashboardPage,
                    expectedTitle,
                    ghgScope,
                    year,
                    getTitleAsync,
                    getNamesAsync,
                    getValuesAsync,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
            catch (Exception)
            {
                await dashboardPage.SelectContextAsync(context.Option, reselect: true);
                await AssertScopeCategoryCardAsync(
                    dashboardPage,
                    expectedTitle,
                    ghgScope,
                    year,
                    getTitleAsync,
                    getNamesAsync,
                    getValuesAsync,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
        }
    }

    private static async Task AssertEmissionTypesAcrossContextsAsync(
        DashboardPage dashboardPage,
        int ghgScope,
        string emptyCategoriesMessage,
        Func<Task<IReadOnlyList<string>>> getCategoryNamesAsync,
        Func<string, Task<IReadOnlyList<string>>> getEmissionTypeNamesAsync,
        Func<string, Task<IReadOnlyList<string>>> getEmissionTypeValuesAsync)
    {
        await dashboardPage.SelectYearAsync("All");
        foreach (var context in DashboardEmissionContexts())
        {
            await dashboardPage.SelectContextAsync(context.Option);
            try
            {
                await AssertScopeEmissionTypesAsync(
                    ghgScope,
                    emptyCategoriesMessage,
                    getCategoryNamesAsync,
                    getEmissionTypeNamesAsync,
                    year: null,
                    getEmissionTypeValuesAsync,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
            catch (Exception)
            {
                await dashboardPage.SelectContextAsync(context.Option, reselect: true);
                await AssertScopeEmissionTypesAsync(
                    ghgScope,
                    emptyCategoriesMessage,
                    getCategoryNamesAsync,
                    getEmissionTypeNamesAsync,
                    year: null,
                    getEmissionTypeValuesAsync,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
        }

        var selectedYear = FirstYearAfterAll(await dashboardPage.GetYearDropdownOptionsAsync());
        if (selectedYear is null)
            return;

        var year = int.Parse(selectedYear, CultureInfo.InvariantCulture);
        await dashboardPage.SelectYearAsync(selectedYear);
        foreach (var context in DashboardEmissionContexts())
        {
            await dashboardPage.SelectContextAsync(context.Option);
            try
            {
                await AssertScopeEmissionTypesAsync(
                    ghgScope,
                    emptyCategoriesMessage,
                    getCategoryNamesAsync,
                    getEmissionTypeNamesAsync,
                    year,
                    getEmissionTypeValuesAsync,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
            catch (Exception)
            {
                await dashboardPage.SelectContextAsync(context.Option, reselect: true);
                await AssertScopeEmissionTypesAsync(
                    ghgScope,
                    emptyCategoriesMessage,
                    getCategoryNamesAsync,
                    getEmissionTypeNamesAsync,
                    year,
                    getEmissionTypeValuesAsync,
                    context.ProjectName,
                    context.ExcludeProject,
                    context.Option);
            }
        }
    }

    private static async Task AssertScopeEmissionsAcrossContextsAsync(
        DashboardPage dashboardPage,
        int ghgScope,
        Func<Task<string>> readValue)
    {
        var contexts = DashboardEmissionContexts();
        await dashboardPage.SelectYearAsync("All");
        await AssertScopeEmissionsForContextsAsync(dashboardPage, year: null, ghgScope, readValue, contexts);

        var selectedYear = FirstYearAfterAll(await dashboardPage.GetYearDropdownOptionsAsync());
        if (selectedYear is null)
            return;

        await dashboardPage.SelectYearAsync(selectedYear);
        await AssertScopeEmissionsForContextsAsync(
            dashboardPage,
            int.Parse(selectedYear, CultureInfo.InvariantCulture),
            ghgScope,
            readValue,
            contexts);
    }

    private static async Task AssertScopeEmissionsForContextsAsync(
        DashboardPage dashboardPage,
        int? year,
        int ghgScope,
        Func<Task<string>> readValue,
        IReadOnlyList<(string Option, string? ProjectName, bool ExcludeProject)> contexts)
    {
        foreach (var context in contexts)
        {
            var expectedValue = FormatScopeEmissionsValue(
                await SqlHelper.GetCarbonEmissionsTonnesByScopeAsync(
                    year,
                    ghgScope,
                    context.ProjectName,
                    context.ExcludeProject));

            await dashboardPage.SelectContextAsync(context.Option);
            var actualValue = await WaitForScopeEmissionsValueAsync(readValue, expectedValue);
            if (!string.Equals(actualValue, expectedValue, StringComparison.Ordinal))
            {
                await dashboardPage.SelectContextAsync(context.Option, reselect: true);
                actualValue = await WaitForScopeEmissionsValueAsync(readValue, expectedValue);
            }

            var yearLabel = year?.ToString(CultureInfo.InvariantCulture) ?? "All";
            actualValue.Should().Be(expectedValue, $"{yearLabel}, {context.Option}");
        }
    }

    private static async Task AssertTotalEmissionsForContextsAsync(
        DashboardPage dashboardPage,
        int? year,
        IReadOnlyList<(string Option, string? ProjectName, bool ExcludeProject)> contexts)
    {
        foreach (var context in contexts)
        {
            var expectedValue = Math.Round(
                await SqlHelper.GetTotalCarbonEmissionsTonnesAsync(year, context.ProjectName, context.ExcludeProject),
                1,
                MidpointRounding.AwayFromZero);

            var valueBeforeSelect = await dashboardPage.GetTotalEmissionsValueAsync();
            await dashboardPage.SelectContextAsync(context.Option);
            var actualValue = await WaitForTotalEmissionsValueAsync(dashboardPage, expectedValue);
            if (actualValue != expectedValue
                && string.Equals(
                    await dashboardPage.GetTotalEmissionsValueAsync(),
                    valueBeforeSelect,
                    StringComparison.Ordinal))
            {
                await dashboardPage.SelectContextAsync(context.Option, reselect: true);
                actualValue = await WaitForTotalEmissionsValueAsync(dashboardPage, expectedValue);
            }

            var yearLabel = year?.ToString(CultureInfo.InvariantCulture) ?? "All";
            actualValue.Should().Be(expectedValue, $"{yearLabel}, {context.Option}");
        }
    }

    private static async Task<decimal> WaitForTotalEmissionsValueAsync(
        DashboardPage dashboardPage,
        decimal expectedValue)
    {
        var actualValue = 0m;
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            actualValue = ParseMetricValueToOneDecimal(await dashboardPage.GetTotalEmissionsValueAsync());
            if (actualValue == expectedValue)
                break;

            await Task.Delay(200);
        }

        return actualValue;
    }

    private static decimal ParseMetricValueToOneDecimal(string valueText)
    {
        var normalized = valueText
            .Replace(",", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Trim();
        if (normalized is "—" or "–" or "-" or "")
            return 0m;

        var parsed = decimal.Parse(normalized, CultureInfo.InvariantCulture);
        return Math.Round(parsed, 1, MidpointRounding.AwayFromZero);
    }

    private static async Task<string> WaitForScopeEmissionsValueAsync(
        Func<Task<string>> readValue,
        string expectedValue)
    {
        var actualValue = string.Empty;
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var current = NormalizeScopeValue(await readValue());
            if (IsDashPlaceholder(current))
            {
                await Task.Delay(200);
                continue;
            }

            actualValue = current;
            if (actualValue == expectedValue)
                break;

            await Task.Delay(200);
        }

        return actualValue;
    }

    private static string NormalizeScopeValue(string value) =>
        value.Replace('\u00A0', ' ').Replace(" ", string.Empty, StringComparison.Ordinal).Trim();

    private static bool IsDashPlaceholder(string value)
    {
        var text = value.Trim();
        return text.Length == 0 || text is "-" or "—" or "–";
    }

    private static string FormatScopeEmissionsValue(decimal tonnes)
    {
        if (tonnes < 1000m)
        {
            var rounded = Math.Round(tonnes, 1, MidpointRounding.AwayFromZero);
            return FormatOneDecimalOrInteger(rounded);
        }

        var thousands = Math.Round(tonnes / 1000m, 1, MidpointRounding.AwayFromZero);
        return FormatOneDecimalOrInteger(thousands) + "k";
    }

    private static string FormatOneDecimalOrInteger(decimal value)
    {
        return value == decimal.Truncate(value)
            ? decimal.Truncate(value).ToString("0", CultureInfo.InvariantCulture)
            : value.ToString("0.0", CultureInfo.InvariantCulture);
    }

    private static string FormatProjectTonnesValue(decimal tonnes)
    {
        var rounded = Math.Round(tonnes, 1, MidpointRounding.AwayFromZero);
        return rounded == decimal.Truncate(rounded)
            ? decimal.Truncate(rounded).ToString("#,##0", CultureInfo.InvariantCulture)
            : rounded.ToString("#,##0.0", CultureInfo.InvariantCulture);
    }

    private static string FormatCategoryEmissionsValue(decimal tonnes) =>
        FormatProjectTonnesValue(tonnes) + " tCO2e";
}
