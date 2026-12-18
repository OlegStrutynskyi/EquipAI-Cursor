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
        const string expectedTitle = "Fleet";
        const string expectedMessage =
            "Company vehicles and their line items: the miles each one drove, under which project, and who drove it.";

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();

        (await fleetPage.GetTitleAsync()).Should().Be(expectedTitle);
        (await fleetPage.GetMessageAsync()).Should().Be(expectedMessage);
        (await fleetPage.IsAddVehicleBtnVisibleAsync()).Should().BeTrue();
        (await fleetPage.IsGridVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T02_Fleet_ClickAddVehicleBtn()
    {
        const string expectedTitle = "Add Vehicle";

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        await fleetPage.ClickAddVehicleAsync();

        (await fleetPage.GetTitleAsync()).Should().Be(expectedTitle);
    }

    [Test]
    public async Task T03_Fleet_Grid_Columns()
    {
        var expectedColumns = new[]
        {
            "TYPE",
            "TAG",
            "DESCRIPTION",
            "FUEL TYPE",
            "EMISSION TYPE",
            "LATEST PROJECT",
            "LATEST MILES",
            "LATEST ASSIGNMENT",
            "ACTIONS",
        };

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();

        (await fleetPage.GetGridColumnHeadersAsync()).Should().Equal(expectedColumns);
    }

    [Test]
    public async Task T04_Fleet_Grid_Records()
    {
        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();

        var actual = (await fleetPage.GetGridRowsAsync())
            .Select(ToActualRow)
            .OrderBy(row => row.Tag, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (actual.Count == 0)
        {
            (await fleetPage.GetGridEmptyMessageAsync("No vehicles yet. Add one to start."))
                .Should().Be("No vehicles yet. Add one to start.");
            return;
        }

        var expected = (await SqlHelper.GetFleetGridRowsAsync())
            .Select(ToGridRow)
            .OrderBy(row => row.Tag, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (actual.Count != expected.Count)
        {
            var extra = actual.Select(row => row.Tag).Except(expected.Select(row => row.Tag)).Take(15);
            var missing = expected.Select(row => row.Tag).Except(actual.Select(row => row.Tag)).Take(15);
            throw new AssertionException(
                $"Grid has {actual.Count} rows, database has {expected.Count}. Missing: {string.Join(" || ", missing)}. Extra: {string.Join(" || ", extra)}.");
        }

        actual.Should().Equal(expected);

        var actions = await fleetPage.GetGridActionsAsync();
        actions.Should().HaveCount(actual.Count);
        foreach (var row in actions)
        {
            row.Actions.Should().Contain("View", because: $"row {row.Tag} should have a View button");
            row.Actions.Should().Contain("Edit", because: $"row {row.Tag} should have an Edit button");
            row.Actions.Should().Contain("Delete", because: $"row {row.Tag} should have a Delete button");
        }
    }

    [Test]
    public async Task T05_Fleet_Grid_Sorting()
    {
        var columns = new[]
        {
            "TYPE",
            "TAG",
            "DESCRIPTION",
            "FUEL TYPE",
            "EMISSION TYPE",
            "LATEST PROJECT",
        };

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        var vehicles = await SqlHelper.GetFleetGridRowsAsync();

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
            await AssertCurrentPageSortedAsync(
                fleetPage,
                ExpectedSortedVehicles(vehicles, "TAG", ascending: true),
                $"{column} reset to TAG ASC");
        }
    }

    [Test]
    public async Task T06_Fleet_Grid_Search()
    {
        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();

        (await fleetPage.IsSearchInputVisibleAsync()).Should().BeTrue();
        (await fleetPage.GetSearchPlaceholderAsync()).Should().Be(
            "Search tag, description, emission type, project or assignment...");

        await AssertFleetSearchAsync(fleetPage, RandomFleetSearch());
        await AssertFleetSearchAsync(fleetPage, "tag0");
        await AssertFleetSearchAsync(fleetPage, "\"Dodge RAM\"");
        await AssertFleetSearchAsync(fleetPage, "haskell");
        await AssertFleetSearchAsync(fleetPage, "jane");
        await AssertFleetSearchAsync(fleetPage, "driven");
    }

    [Test]
    public async Task T07_Fleet_ClickViewBtn()
    {
        const string expectedTitle = "View Vehicle";
        var expectedSubtitle = $"Tag {Config.SetupVehicleTag}";

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        var vehiclePage = await fleetPage.ClickViewBtnAsync(Config.SetupVehicleTag);

        (await vehiclePage.GetTitleAsync()).Should().Be(expectedTitle);
        (await vehiclePage.GetSubtitleAsync()).Should().Be(expectedSubtitle);
    }

    [Test]
    public async Task T08_Fleet_ClickEditBtn()
    {
        const string expectedTitle = "Edit Vehicle";
        var expectedSubtitle = $"Tag {Config.SetupVehicleTag}";

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        var vehiclePage = await fleetPage.ClickEditBtnAsync(Config.SetupVehicleTag);

        (await vehiclePage.GetTitleAsync()).Should().Be(expectedTitle);
        (await vehiclePage.GetSubtitleAsync()).Should().Be(expectedSubtitle);
    }

    [Test]
    public async Task T09_Fleet_ClickDeleteBtn()
    {
        var tag = Config.SetupVehicleTag;
        const string expectedTitle = "Delete vehicle";
        var expectedMessage = $"Delete vehicle {tag}? Its line items and their emissions are removed too.";

        try
        {
            var fleetPage = new FleetPage(Fixture.Page);
            await fleetPage.OpenAsync();

            await fleetPage.ClickDeleteBtnAsync(tag);
            (await fleetPage.IsDeleteDialogVisibleAsync()).Should().BeTrue();
            (await fleetPage.GetDeleteDialogTitleAsync()).Should().Be(expectedTitle);
            (await fleetPage.GetDeleteDialogMessageAsync()).Should().Be(expectedMessage);
            (await fleetPage.IsDeleteDialogCancelBtnVisibleAsync()).Should().BeTrue();
            (await fleetPage.IsDeleteDialogConfirmBtnVisibleAsync()).Should().BeTrue();

            await fleetPage.ClickDeleteDialogCancelBtnAsync();
            (await fleetPage.IsDeleteDialogVisibleAsync()).Should().BeFalse();
            (await fleetPage.IsTagInGridAsync(tag)).Should().BeTrue();

            await fleetPage.ClickDeleteBtnAsync(tag);
            await fleetPage.ClickDeleteDialogConfirmBtnAsync();
            (await fleetPage.IsDeleteDialogVisibleAsync()).Should().BeFalse();
            (await fleetPage.IsTagInGridAsync(tag)).Should().BeFalse();
        }
        finally
        {
            await SqlHelper.RestoreVehicleByTagAsync(tag);
        }
    }

    private static async Task AssertFleetSearchAsync(FleetPage fleetPage, string term)
    {
        await fleetPage.SearchAsync(term);

        var phrase = SearchPhrase(term);
        var expected = (await SqlHelper.GetFleetGridRowsAsync())
            .Select(ToGridRow)
            .Where(row => FleetRowContains(row, phrase))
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
        actual.Should().OnlyContain(row => FleetRowContains(row, phrase));
    }

    private static async Task AssertCurrentPageSortedAsync(
        FleetPage fleetPage,
        IReadOnlyList<FleetRow> expected,
        string because)
    {
        var actual = (await fleetPage.GetCurrentPageGridRowsAsync())
            .Select(ToActualRow)
            .ToList();
        actual.Should().Equal(expected.Take(actual.Count), because);
    }

    private static List<FleetRow> ExpectedSortedVehicles(
        IReadOnlyList<FleetGridDbRow> vehicles,
        string column,
        bool ascending)
    {
        IOrderedEnumerable<FleetGridDbRow> ordered = column switch
        {
            "TYPE" => OrderByText(vehicles, row => FormatVehicleType(row.Type), ascending),
            "TAG" => OrderByText(vehicles, row => row.Tag, ascending),
            "DESCRIPTION" => OrderByText(vehicles, row => row.Description, ascending),
            "FUEL TYPE" => OrderByText(vehicles, row => FormatFuelType(row.FuelType), ascending),
            "EMISSION TYPE" => OrderByText(vehicles, row => row.EmissionType, ascending),
            "LATEST PROJECT" => OrderByText(vehicles, row => FormatProject(row.ProjectCode, row.ProjectName), ascending),
            _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown fleet grid column."),
        };

        return ordered.Select(ToGridRow).ToList();
    }

    private static IOrderedEnumerable<FleetGridDbRow> OrderByText(
        IReadOnlyList<FleetGridDbRow> vehicles,
        Func<FleetGridDbRow, string> key,
        bool ascending) =>
        ascending
            ? vehicles.OrderBy(key, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Tag, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id)
            : vehicles.OrderByDescending(key, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Tag, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id);

    private static string SearchPhrase(string term)
    {
        var trimmed = term.Trim();
        return trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"'
            ? trimmed[1..^1]
            : trimmed;
    }

    private static bool FleetRowContains(FleetRow row, string term) =>
        string.Join(
                ' ',
                row.Type,
                row.Tag,
                row.Description,
                row.FuelType,
                row.EmissionType,
                row.LatestProject,
                row.LatestMiles,
                row.LatestAssignment)
            .Contains(term, StringComparison.OrdinalIgnoreCase);

    private static string RandomFleetSearch()
    {
        var chars = GenerateRandomAlphanumericString(10).ToCharArray();
        chars[0] = (char)('a' + Random.Shared.Next(26));
        chars[1] = (char)('0' + Random.Shared.Next(10));
        return new string(chars);
    }

    private static FleetRow ToGridRow(FleetGridDbRow row) =>
        new(
            FormatVehicleType(row.Type),
            row.Tag,
            FormatEmpty(row.Description),
            FormatFuelType(row.FuelType),
            FormatEmpty(row.EmissionType),
            FormatProject(row.ProjectCode, row.ProjectName),
            FormatMiles(row.Miles),
            FormatEmpty(row.Assignment));

    private static FleetRow ToActualRow(FleetGridRow row) =>
        new(
            row.Type,
            row.Tag,
            row.Description,
            row.FuelType,
            row.EmissionType,
            row.LatestProject,
            row.LatestMiles,
            row.LatestAssignment);

    private static string FormatVehicleType(int type) => type switch
    {
        0 => "Other",
        1 => "Truck",
        2 => "SUV",
        3 => "Heavy Machinery",
        _ => type.ToString(CultureInfo.InvariantCulture),
    };

    private static string FormatFuelType(int fuelType) => fuelType switch
    {
        0 => "Gasoline",
        1 => "Diesel",
        2 => "Propane",
        _ => fuelType.ToString(CultureInfo.InvariantCulture),
    };

    private static string FormatProject(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(name))
            return "—";

        return $"{code} — {name}";
    }

    private static string FormatMiles(decimal? miles)
    {
        if (miles is null)
            return "—";

        var culture = CultureInfo.GetCultureInfo("en-US");
        return miles.Value == decimal.Truncate(miles.Value)
            ? decimal.Truncate(miles.Value).ToString("#,##0", culture)
            : miles.Value.ToString("#,##0.##", culture);
    }

    private static string FormatEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? "—" : value;

    private sealed record FleetRow(
        string Type,
        string Tag,
        string Description,
        string FuelType,
        string EmissionType,
        string LatestProject,
        string LatestMiles,
        string LatestAssignment);
}
