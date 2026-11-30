using System.Globalization;
using EquipAI.Pages;
using EquipAI.Utils;
using FluentAssertions;

namespace EquipAI.Tests;

public class FleetTests : BaseTest
{
    [Test]
    public async Task T01_Fleet_DefaultView()
    {
        const string expectedTitle = "Fleet Upload";
        const string expectedMessage = "Company vehicles from the yearly FLEET file: miles driven and their emissions.";
        var expectedYear = DateTime.Today.Year.ToString(CultureInfo.InvariantCulture);

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();

        (await fleetPage.GetTitleAsync()).Should().Be(expectedTitle);
        (await fleetPage.GetMessageAsync()).Should().Be(expectedMessage);
        (await fleetPage.IsImportBtnVisibleAsync()).Should().BeTrue();
        (await fleetPage.IsYearLabelVisibleAsync()).Should().BeTrue();
        (await fleetPage.IsYearFieldVisibleAsync()).Should().BeTrue();
        (await fleetPage.GetYearFieldValueAsync()).Should().Be(expectedYear);
        (await fleetPage.IsGridVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T02_Fleet_ClickImportBtn()
    {
        const string expectedTitle = "Import Fleet File";

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        var importPage = await fleetPage.ClickImportBtnAsync();

        (await importPage.GetTitleAsync()).Should().Be(expectedTitle);
    }

    [Test]
    public async Task T03_Fleet_Grid_Columns()
    {
        var expectedColumns = new[]
        {
            "PROJECT",
            "THC",
            "ID #",
            "DESCRIPTION",
            "MILES DRIVEN",
            "ASSIGNMENT",
            "IMPORT DATE",
            "TCO2E",
        };

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();

        (await fleetPage.GetGridColumnHeadersAsync()).Should().Equal(expectedColumns);
    }

    [Test]
    public async Task T04_Fleet_Grid_Records()
    {
        const int year = 2020;

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        await fleetPage.SelectYearAsync(year.ToString(CultureInfo.InvariantCulture));

        var expected = (await SqlHelper.GetFleetGridRowsAsync(year))
            .Select(ToGridRow)
            .OrderBy(GridKey, StringComparer.Ordinal)
            .ToList();
        var actual = (await fleetPage.GetGridRowsAsync())
            .Select(ToActualRow)
            .OrderBy(GridKey, StringComparer.Ordinal)
            .ToList();

        if (actual.Count != expected.Count)
        {
            var extra = actual.Select(GridKey).Except(expected.Select(GridKey)).Take(15).ToList();
            var missing = expected.Select(GridKey).Except(actual.Select(GridKey)).Take(15).ToList();
            throw new AssertionException(
                $"Grid has {actual.Count} rows, database has {expected.Count}. Missing: {string.Join(" || ", missing)}. Extra: {string.Join(" || ", extra)}.");
        }

        actual.Should().Equal(expected);
    }

    [Test]
    public async Task T05_Fleet_Grid_Sorting()
    {
        var columns = new[]
        {
            "PROJECT",
            "THC",
            "ID #",
            "DESCRIPTION",
            "MILES DRIVEN",
            "ASSIGNMENT",
            "IMPORT DATE",
            "TCO2E",
        };
        const int year = 2020;

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        await fleetPage.SelectYearAsync(year.ToString(CultureInfo.InvariantCulture));

        var vehicles = await SqlHelper.GetFleetGridRowsAsync(year);
        var defaultPage = (await fleetPage.GetCurrentPageGridRowsAsync())
            .Select(ToActualRow)
            .ToList();

        foreach (var column in columns)
        {
            await fleetPage.ClickGridColumnAsync(column);
            await AssertCurrentPageSortedAsync(
                fleetPage,
                ExpectedSortedVehicles(vehicles, column, ascending: true),
                $"{column} ASC");

            await fleetPage.ClickGridColumnAsync(column);
            await AssertCurrentPageSortedAsync(
                fleetPage,
                ExpectedSortedVehicles(vehicles, column, ascending: false),
                $"{column} DESC");

            await fleetPage.ClickGridColumnAsync(column);
            var reset = (await fleetPage.GetCurrentPageGridRowsAsync())
                .Select(ToActualRow)
                .ToList();
            reset.Should().Equal(defaultPage, $"{column} reset to the default order");
        }
    }

    [Test]
    public async Task T06_Fleet_Grid_Search()
    {
        const int year = 2020;

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();

        (await fleetPage.IsSearchInputVisibleAsync()).Should().BeTrue();
        (await fleetPage.GetSearchPlaceholderAsync()).Should().Be("Search project, THC, ID #, vehicle or assignment...");

        await fleetPage.SelectYearAsync(year.ToString(CultureInfo.InvariantCulture));

        await AssertFleetSearchAsync(fleetPage, year, RandomFleetSearch());
        await AssertFleetSearchAsync(fleetPage, year, "haskell");
        await AssertFleetSearchAsync(fleetPage, year, "\"crew\"");
    }

    private static async Task AssertFleetSearchAsync(FleetPage fleetPage, int year, string term)
    {
        await fleetPage.SearchAsync(term);

        var expected = (await SqlHelper.GetFleetGridRowsAsync(year))
            .Select(ToGridRow)
            .Where(row => FleetRowContains(row, term))
            .ToList();

        if (expected.Count == 0)
        {
            (await fleetPage.GetGridEmptyMessageAsync()).Should().Be("No vehicles match your search.");
            return;
        }

        var actual = (await fleetPage.GetGridRowsAsync())
            .Select(ToActualRow)
            .ToList();
        actual.Should().BeEquivalentTo(expected);
        actual.Should().OnlyContain(row => FleetRowContains(row, term));
    }

    private static bool FleetRowContains(FleetGridValues row, string term) =>
        string.Join(' ', row.Project, row.Thc, row.IdNumber, row.Description, row.Miles, row.Assignment, row.ImportDate, row.Tco2e)
            .Contains(term, StringComparison.OrdinalIgnoreCase);

    private static string RandomFleetSearch()
    {
        var chars = GenerateRandomAlphanumericString(10).ToCharArray();
        chars[0] = (char)('a' + Random.Shared.Next(26));
        chars[1] = (char)('0' + Random.Shared.Next(10));
        return new string(chars);
    }

    private static async Task AssertCurrentPageSortedAsync(
        FleetPage fleetPage,
        IReadOnlyList<FleetGridValues> expected,
        string because)
    {
        var actual = (await fleetPage.GetCurrentPageGridRowsAsync())
            .Select(ToActualRow)
            .ToList();
        actual.Should().Equal(expected.Take(actual.Count), because);
    }

    private static List<FleetGridValues> ExpectedSortedVehicles(
        IReadOnlyList<FleetGridDbRow> vehicles,
        string column,
        bool ascending)
    {
        IOrderedEnumerable<FleetGridDbRow> ordered = column switch
        {
            "PROJECT" => OrderByText(vehicles, row => FormatProject(row.ProjectCode, row.ProjectName), ascending),
            "THC" => OrderByText(vehicles, row => row.UnitNumber, ascending),
            "ID #" => OrderByText(vehicles, row => row.Vin, ascending),
            "DESCRIPTION" => OrderByText(vehicles, row => row.Description, ascending),
            "MILES DRIVEN" => OrderByDecimal(vehicles, row => row.Miles, ascending),
            "ASSIGNMENT" => OrderByText(vehicles, row => row.AssignedTo, ascending),
            "IMPORT DATE" => OrderByDate(vehicles, row => row.ImportDate, ascending),
            "TCO2E" => OrderByDecimal(vehicles, row => row.Co2eTonnes, ascending),
            _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown fleet grid column."),
        };

        return ordered.Select(ToGridRow).ToList();
    }

    private static IOrderedEnumerable<FleetGridDbRow> OrderByText(
        IReadOnlyList<FleetGridDbRow> vehicles,
        Func<FleetGridDbRow, string> key,
        bool ascending) =>
        ascending
            ? vehicles.OrderBy(key, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.UnitNumber, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id)
            : vehicles.OrderByDescending(key, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.UnitNumber, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id);

    private static IOrderedEnumerable<FleetGridDbRow> OrderByDate(
        IReadOnlyList<FleetGridDbRow> vehicles,
        Func<FleetGridDbRow, DateTime?> key,
        bool ascending) =>
        ascending
            ? vehicles.OrderBy(row => key(row) ?? DateTime.MinValue).ThenBy(row => row.UnitNumber, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id)
            : vehicles.OrderByDescending(row => key(row) ?? DateTime.MinValue).ThenBy(row => row.UnitNumber, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id);

    private static IOrderedEnumerable<FleetGridDbRow> OrderByDecimal(
        IReadOnlyList<FleetGridDbRow> vehicles,
        Func<FleetGridDbRow, decimal?> key,
        bool ascending) =>
        ascending
            ? vehicles.OrderBy(row => key(row) ?? decimal.MinValue).ThenBy(row => row.UnitNumber, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id)
            : vehicles.OrderByDescending(row => key(row) ?? decimal.MinValue).ThenBy(row => row.UnitNumber, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id);

    private static string GridKey(FleetGridValues row) =>
        $"{row.Project}|{row.Thc}|{row.IdNumber}|{row.Description}|{row.Miles}|{row.Assignment}|{row.ImportDate}|{row.Tco2e}";

    private static FleetGridValues ToGridRow(FleetGridDbRow row) =>
        new(
            FormatProject(row.ProjectCode, row.ProjectName),
            row.UnitNumber,
            FormatEmpty(row.Vin),
            FormatEmpty(row.Description),
            FormatAmount(row.Miles),
            FormatEmpty(row.AssignedTo),
            FormatDate(row.ImportDate),
            FormatAmount(row.Co2eTonnes));

    private static FleetGridValues ToActualRow(FleetGridRow row) =>
        new(
            row.Project,
            row.Thc,
            row.IdNumber,
            row.Description,
            row.Miles,
            row.Assignment,
            row.ImportDate,
            row.Tco2e);

    private static string FormatProject(string code, string name)
    {
        code = code.Trim();
        name = name.Trim();
        if (code.Length > 0)
            return name.Length > 0 ? $"{code} \u2014 {name}" : code;

        return name.Length > 0 ? name : "\u2014";
    }

    private static string FormatDate(DateTime? value) =>
        value?.ToString("MMM d, yyyy", CultureInfo.InvariantCulture) ?? "\u2014";

    private static string FormatAmount(decimal? value)
    {
        if (value is null)
            return "\u2014";

        var rounded = decimal.Round(value.Value, 2, MidpointRounding.AwayFromZero);
        return rounded.ToString("#,##0.00", CultureInfo.GetCultureInfo("en-US"));
    }

    private static string FormatEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? "\u2014" : value;

    private readonly record struct FleetGridValues(
        string Project,
        string Thc,
        string IdNumber,
        string Description,
        string Miles,
        string Assignment,
        string ImportDate,
        string Tco2e);
}
