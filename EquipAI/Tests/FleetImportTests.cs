using EquipAI.Pages;
using FluentAssertions;

namespace EquipAI.Tests;

public class FleetImportTests : BaseTest
{
    [Test]
    public async Task T01_FleetImport_DefaultView()
    {
        const string expectedTitle = "Import Fleet File";
        const string expectedMessage =
            "Upload the yearly vehicle mileage list (.xlsx or .xls). A file named FLEET_ and the year (for example FLEET_2025.xlsx) fills in Year. Vehicles are recognized by Identification #, or by THC when it is empty. Review the recognized rows, Year, and each vehicle's project before saving.";

        var importPage = new ImportPage(Fixture.Page);
        await importPage.OpenFleetAsync();

        (await importPage.GetTitleAsync()).Should().Be(expectedTitle);
        (await importPage.GetMessageAsync()).Should().Be(expectedMessage);
        (await importPage.IsBackBtnVisibleAsync()).Should().BeTrue();
        (await importPage.IsFleetFileLabelVisibleAsync()).Should().BeTrue();
        (await importPage.IsSelectFileSectionVisibleAsync()).Should().BeTrue();
        (await importPage.IsImportBtnVisibleAsync()).Should().BeTrue();
        (await importPage.IsImportBtnEnabledAsync()).Should().BeFalse();
    }

    [Test]
    public async Task T02_FleetImport_ClickBackBtn()
    {
        const string expectedTitle = "Fleet Upload";

        var importPage = new ImportPage(Fixture.Page);
        await importPage.OpenFleetAsync();
        var fleetPage = await importPage.ClickBackToFleetAsync();

        (await fleetPage.GetTitleAsync()).Should().Be(expectedTitle);
    }

    [Test]
    public async Task T03_FleetImport_IncorrectFormat()
    {
        await AssertImportAlertAsync("SC_Fuels_3.pdf", "Only .xlsx or .xls files are accepted.");
    }

    [Test]
    public async Task T04_FleetImport_IncorrectFileName()
    {
        await AssertYearRequiredAsync("Incorrect_File_Name.xlsx");
    }

    [Test]
    public async Task T05_FleetImport_OnlyHeaders()
    {
        await AssertImportAlertAsync(
            @"Fleet\FLEET_2025_only_headers.xlsx",
            "The list has no vehicle rows under its header row.");
    }

    [Test]
    public async Task T06_FleetImport_NoThc()
    {
        await AssertImportAlertAsync(@"Fleet\FLEET_2025_no_THC.xlsx", "Missing required column(s): THC.");
    }

    [Test]
    public async Task T07_FleetImport_NoIdentification()
    {
        await AssertImportAlertAsync(
            @"Fleet\FLEET_2025_no_Identification.xlsx",
            "Missing required column(s): IDENTIFICATION #.");
    }

    [Test]
    public async Task T08_FleetImport_NoDescription()
    {
        await AssertImportAlertAsync(
            @"Fleet\FLEET_2025_no_Description.xlsx",
            "Missing required column(s): DESCRIPTION.");
    }

    [Test]
    public async Task T09_FleetImport_NoMiles()
    {
        await AssertImportAlertAsync(
            @"Fleet\FLEET_2025_no_Miles.xlsx",
            "Missing required column(s): MILES DRIVEN.");
    }

    [Test]
    public async Task T10_FleetImport_NoAssignment()
    {
        await AssertImportAlertAsync(
            @"Fleet\FLEET_2025_no_Assignment.xlsx",
            "Missing required column(s): ASSIGNMENT.");
    }

    [Test]
    public async Task T11_FleetImport_NoMultipleValues()
    {
        const string expectedLead =
            "They are omitted from the table. Required columns: THC and Miles Driven.";
        const string expectedList =
            """
            Row 7: THC is missing.
            THC: —
            Description: 2017 CHEV 2500 CREW
            Identification #: 1GC1CUEG4HF187423
            Miles Driven: 18110.64
            Assignment: RICK SNOKE
            Row 10: Miles Driven is missing.
            THC: 1707
            Description: 2019 CHEV 2500 CREW
            Identification #: 1GC1CREG9KF137993
            Miles Driven: —
            Assignment: AVAILABLE
            Row 12: THC is missing.
            THC: —
            Description: —
            Identification #: —
            Miles Driven: 13204.92
            Assignment: —
            Row 14: THC is missing.
            THC: —
            Description: —
            Identification #: 1GC1KREG3KF214621
            Miles Driven: 3715.91
            Assignment: AVAILABLE
            Row 15: THC and Miles Driven are missing.
            THC: —
            Description: —
            Identification #: —
            Miles Driven: —
            Assignment: WES LANCASTER
            Row 16: Miles Driven is missing.
            THC: 1727
            Description: 2020 CHEV 2500 CREW 4wd
            Identification #: 1GC4YLE70LF128337
            Miles Driven: —
            Assignment: —
            Row 18: Miles Driven is missing.
            THC: 1729
            Description: —
            Identification #: —
            Miles Driven: —
            Assignment: —
            Row 19: THC is missing.
            THC: —
            Description: —
            Identification #: —
            Miles Driven: 4661.21
            Assignment: —
            Row 20: THC and Miles Driven are missing.
            THC: —
            Description: 2020 CHEV 2500 CREW 4wd
            Identification #: —
            Miles Driven: —
            Assignment: —
            Row 21: THC and Miles Driven are missing.
            THC: —
            Description: —
            Identification #: 1GC4YLE75LF124607
            Miles Driven: —
            Assignment: —
            Row 22: THC is missing.
            THC: —
            Description: —
            Identification #: —
            Miles Driven: 16360.05
            Assignment: —
            """;

        var importPage = new ImportPage(Fixture.Page);
        await importPage.OpenFleetAsync();
        await importPage.UploadFileAsync(@"Fleet\FLEET_2025_no_multiple_values.xlsx");
        await importPage.ClickImportBtnAsync();

        (await importPage.GetFleetValidationLeadAsync()).Should().Be(expectedLead);
        (await importPage.GetFleetValidationListTextAsync()).Should().Be(expectedList.Replace("\r\n", "\n").Trim());
    }

    [Test]
    public async Task T12_FleetImport_NoYear()
    {
        await AssertYearRequiredAsync("FLEET_no_Year.xlsx");
    }

    private async Task AssertYearRequiredAsync(string fileName)
    {
        var importPage = new ImportPage(Fixture.Page);
        await importPage.OpenFleetAsync();
        await importPage.UploadFileAsync(Path.Combine("Fleet", fileName));
        await importPage.ClickImportBtnAsync();

        (await importPage.IsPreviewTableVisibleAsync()).Should().BeTrue();
        (await importPage.GetFleetYearValueAsync()).Should().BeEmpty();
        (await importPage.GetFleetYearErrorAsync()).Should().Be("Year is required.");
    }

    private async Task AssertImportAlertAsync(string fileName, string expectedAlertMessage)
    {
        var importPage = new ImportPage(Fixture.Page);
        await importPage.OpenFleetAsync();
        await importPage.UploadFileAsync(fileName);
        await importPage.ClickImportBtnAsync();

        (await importPage.GetAlertMessageAsync()).Should().Be(expectedAlertMessage);
    }
}
