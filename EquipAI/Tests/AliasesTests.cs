using EquipAI.Pages;
using EquipAI.Utils;
using FluentAssertions;

namespace EquipAI.Tests;

public class AliasesTests : BaseTest
{
    [Test]
    public async Task T01_Aliases_DefaultView()
    {
        const string expectedPageTitle = "Aliases";
        const string expectedMessage =
            "Manage import-time synonyms. Unit aliases are global (invoice ingestion and factor catalogs). Emission-type aliases are scoped by context — invoice ingestion vs EPA/DEFRA catalog mapping. Project aliases map vendor project names during import.";

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();

        (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await aliasesPage.GetMessageAsync()).Should().Be(expectedMessage);
        (await aliasesPage.IsAddAliasBtnVisibleAsync()).Should().BeTrue();
        (await aliasesPage.IsAddAliasBtnEnabledAsync()).Should().BeTrue();
        (await aliasesPage.IsGridVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T02_Aliases_ClickAddAliasBtn()
    {
        const string expectedPageTitle = "Add Alias";

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();

        (await addAliasPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
    }

    [Test]
    public async Task T03_Aliases_Units_GridColumns()
    {
        var expectedColumns = new[]
        {
            "ALIAS TEXT",
            "RESOLVES TO",
            "ACTIONS",
        };

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickUnitsOfMeasureTabAsync();

        (await aliasesPage.GetGridColumnHeadersAsync()).Should().Equal(expectedColumns);
    }

    [Test]
    public async Task T04_Aliases_Units_GridRecords()
    {
        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickUnitsOfMeasureTabAsync();

        var aliases = await SqlHelper.GetUnitAliasGridRowsAsync();
        if (aliases.Count == 0)
            Assert.Pass("No Unit aliases");

        var actualRecords = await aliasesPage.GetAllUnitAliasGridRecordsAsync();
        var expectedRecords = aliases
            .Select(alias => new AliasUnitGridRow
            {
                Context = string.Empty,
                AliasText = alias.AliasText,
                ResolvesTo = alias.ResolvesTo,
            })
            .ToList();

        actualRecords.Should().BeEquivalentTo(expectedRecords);
    }

    [Test]
    public async Task T05_Aliases_Units_GridSorting()
    {
        var columns = new[] { "ALIAS TEXT", "RESOLVES TO" };

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickUnitsOfMeasureTabAsync();

        var aliases = await SqlHelper.GetUnitAliasGridRowsAsync();
        if (aliases.Count == 0)
            Assert.Pass("No Unit aliases");

        await AssertFirstPageSortCycleAsync(
            aliasesPage,
            columns,
            resetColumn: "ALIAS TEXT",
            (column, ascending) => ExpectedSortedUnitAliases(aliases, column, ascending),
            page => page.GetCurrentUnitAliasPageRecordsAsync());
    }

    [Test]
    public async Task T06_Aliases_EmissionTypes_GridColumns()
    {
        var expectedColumns = new[]
        {
            "CONTEXT",
            "ALIAS TEXT",
            "FACTOR SOURCE",
            "RESOLVES TO",
            "ACTIONS",
        };

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();

        (await aliasesPage.GetGridColumnHeadersAsync()).Should().Equal(expectedColumns);
    }

    [Test]
    public async Task T07_Aliases_EmissionTypes_GridRecords()
    {
        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();

        var aliases = await SqlHelper.GetEmissionTypeAliasGridRowsAsync();
        if (aliases.Count == 0)
            Assert.Pass("No Emission Type aliases");

        var actualRecords = await aliasesPage.GetAllEmissionTypeAliasGridRecordsAsync();
        var expectedRecords = aliases
            .Select(alias => new AliasEmissionTypeGridRow
            {
                Context = FormatAliasContext(alias.Context),
                AliasText = alias.AliasText,
                FactorSource = FormatFactorSource(alias.FactorSource),
                ResolvesTo = alias.ResolvesTo,
            })
            .ToList();

        actualRecords.Should().BeEquivalentTo(expectedRecords);
    }

    [Test]
    public async Task T08_Aliases_EmissionTypes_GridSorting()
    {
        var columns = new[] { "CONTEXT", "ALIAS TEXT", "FACTOR SOURCE", "RESOLVES TO" };

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();

        var aliases = await SqlHelper.GetEmissionTypeAliasGridRowsAsync();
        if (aliases.Count == 0)
            Assert.Pass("No Emission Type aliases");

        var displayRows = aliases
            .Select(alias => new AliasEmissionTypeGridRow
            {
                Context = FormatAliasContext(alias.Context),
                AliasText = alias.AliasText,
                FactorSource = FormatFactorSource(alias.FactorSource),
                ResolvesTo = alias.ResolvesTo,
            })
            .ToList();

        await AssertFirstPageSortCycleAsync(
            aliasesPage,
            columns,
            resetColumn: "CONTEXT, ALIAS TEXT",
            (column, ascending) => ExpectedSortedEmissionTypeAliases(displayRows, column, ascending),
            page => page.GetCurrentEmissionTypeAliasPageRecordsAsync(),
            () => ExpectedDefaultEmissionTypeAliases(displayRows));
    }

    [Test]
    public async Task T09_Aliases_Projects_GridColumns()
    {
        var expectedColumns = new[]
        {
            "ALIAS TEXT",
            "RESOLVES TO",
            "ACTIONS",
        };

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickProjectsTabAsync();

        (await aliasesPage.GetGridColumnHeadersAsync()).Should().Equal(expectedColumns);
    }

    [Test]
    public async Task T10_Aliases_Projects_GridRecords()
    {
        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickProjectsTabAsync();

        var aliases = await SqlHelper.GetProjectAliasGridRowsAsync();
        if (aliases.Count == 0)
            Assert.Pass("No Project aliases");

        var actualRecords = await aliasesPage.GetAllProjectAliasGridRecordsAsync();
        var expectedRecords = aliases
            .Select(alias => new AliasUnitGridRow
            {
                Context = string.Empty,
                AliasText = alias.AliasText,
                ResolvesTo = alias.ResolvesTo,
            })
            .ToList();

        actualRecords.Should().BeEquivalentTo(expectedRecords);
    }

    [Test]
    public async Task T11_Aliases_Projects_GridSorting()
    {
        var columns = new[] { "ALIAS TEXT", "RESOLVES TO" };

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickProjectsTabAsync();

        var aliases = await SqlHelper.GetProjectAliasGridRowsAsync();
        if (aliases.Count == 0)
            Assert.Pass("No Project aliases");

        await AssertFirstPageSortCycleAsync(
            aliasesPage,
            columns,
            resetColumn: "ALIAS TEXT",
            (column, ascending) => ExpectedSortedUnitAliases(aliases, column, ascending),
            page => page.GetCurrentProjectAliasPageRecordsAsync());
    }

    [Test]
    public async Task T12_Aliases_Add_DefaultView()
    {
        const string expectedPageTitle = "Add Alias";

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();

        (await addAliasPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await addAliasPage.IsContextDropdownVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsAliasTextInputVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsTargetKindDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsUnitOfMeasureDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsCreateAliasBtnVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsCancelBtnVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T13_Aliases_Add_ContextDropdown()
    {
        const string dataIngestionOption = "Data Ingestion";
        const string catalogFactorMappingOption = "Catalog Factor Mapping";
        const string expectedDataIngestionMessage =
            "Invoices and uploads: text on an invoice or uploaded line that means this type.";
        const string expectedCatalogFactorMappingMessage =
            "Factor workbooks: the EPA, DEFRA or Custom row whose emission factor this type uses. One per emission type; saving it rebuilds the factors.";

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
        await addAliasPage.SelectTargetKindAsync("Emission Type");
        var contextOptions = await addAliasPage.GetContextOptionsAsync();
        contextOptions.Should().Contain(dataIngestionOption);
        contextOptions.Should().Contain(catalogFactorMappingOption);

        await addAliasPage.SelectContextAsync(dataIngestionOption);
        (await addAliasPage.GetContextHelpMessageAsync()).Should().Be(expectedDataIngestionMessage);

        await addAliasPage.SelectContextAsync(catalogFactorMappingOption);
        (await addAliasPage.GetContextHelpMessageAsync()).Should().Be(expectedCatalogFactorMappingMessage);
    }

    [Test]
    public async Task T14_Aliases_Add_FieldsList()
    {
        const string targetKindOption = "Emission Type";
        const string catalogFactorMappingOption = "Catalog Factor Mapping";

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();

        (await addAliasPage.IsAliasTextInputVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsTargetKindDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsUnitOfMeasureDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsContextDropdownVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsEmissionTypeDropdownVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsFactorSourceTitleVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsFactorSourceMessageVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsEpaBtnVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsDefraBtnVisibleAsync()).Should().BeFalse();

        await addAliasPage.SelectTargetKindAsync(targetKindOption);
        (await addAliasPage.IsAliasTextInputVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsTargetKindDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsContextDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsUnitOfMeasureDropdownVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsEmissionTypeDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsFactorSourceTitleVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsFactorSourceMessageVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsEpaBtnVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsDefraBtnVisibleAsync()).Should().BeFalse();

        await addAliasPage.SelectContextAsync(catalogFactorMappingOption);
        (await addAliasPage.IsAliasTextInputVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsTargetKindDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsContextDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsEmissionTypeDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsFactorSourceTitleVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsFactorSourceMessageVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsEpaBtnVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsDefraBtnVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsUnitOfMeasureDropdownVisibleAsync()).Should().BeFalse();
    }

    [Test]
    public async Task T15_Aliases_Add_AliasTextTooLong()
    {
        const string expectedAliasTextError = "Alias text must be at most 256 characters.";
        var randomAliasText = GenerateRandomString(257);

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
        await addAliasPage.FillAliasTextAsync(randomAliasText);
        await addAliasPage.ClickCreateAliasBtnAsync();

        (await addAliasPage.GetAliasTextErrorAsync()).Should().Be(expectedAliasTextError);
    }

    [Test]
    public async Task T16_Aliases_Add_TargetKind()
    {
        const string unitOfMeasureOption = "Unit of Measure";
        const string emissionTypeOption = "Emission Type";
        const string telemetryProjectOption = "Project";

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();

        var targetKindOptions = await addAliasPage.GetTargetKindOptionsAsync();
        targetKindOptions.Should().Contain(unitOfMeasureOption);
        targetKindOptions.Should().Contain(emissionTypeOption);
        targetKindOptions.Should().Contain(telemetryProjectOption);

        await addAliasPage.SelectTargetKindAsync(unitOfMeasureOption);
        (await addAliasPage.IsUnitOfMeasureDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsEmissionTypeDropdownVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsTelemetryProjectDropdownVisibleAsync()).Should().BeFalse();

        await addAliasPage.SelectTargetKindAsync(emissionTypeOption);
        (await addAliasPage.IsEmissionTypeDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsUnitOfMeasureDropdownVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsTelemetryProjectDropdownVisibleAsync()).Should().BeFalse();

        await addAliasPage.SelectTargetKindAsync(telemetryProjectOption);
        (await addAliasPage.IsTelemetryProjectDropdownVisibleAsync()).Should().BeTrue();
        (await addAliasPage.IsEmissionTypeDropdownVisibleAsync()).Should().BeFalse();
        (await addAliasPage.IsUnitOfMeasureDropdownVisibleAsync()).Should().BeFalse();
    }

    [Test]
    public async Task T17_Aliases_Add_UnitOfMeasure()
    {
        var unitsPage = new UnitsPage(Fixture.Page);
        await unitsPage.OpenAsync();
        var units = await unitsPage.GetAllCodesAndDisplayNamesAsync();
        var expectedOptions = units
            .Select(unit => $"{unit.Code} — {unit.DisplayName}")
            .ToList();

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
        await addAliasPage.SelectTargetKindAsync("Unit of Measure");

        var unitOfMeasureOptions = await addAliasPage.GetUnitOfMeasureOptionsAsync();
        unitOfMeasureOptions.Should().Contain(expectedOptions);
    }

    [Test]
    public async Task T18_Aliases_Add_Project()
    {
        var projectsPage = new ProjectsPage(Fixture.Page);
        await projectsPage.OpenAsync();
        var projects = await projectsPage.GetAllCodesAndNamesAsync();
        var expectedOptions = projects
            .Select(project => $"{project.Code} — {project.Name}")
            .ToList();

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
        await addAliasPage.SelectTargetKindAsync("Project");

        var projectOptions = await addAliasPage.GetTelemetryProjectOptionsAsync();
        projectOptions.Should().Contain(expectedOptions);
    }

    [Test]
    public async Task T19_Aliases_Add_EmptyFields()
    {
        const string dataIngestionOption = "Data ingestion";
        const string catalogFactorMappingOption = "Catalog factor mapping";
        const string unitOfMeasureOption = "Unit of Measure";
        const string emissionTypeOption = "Emission Type";
        const string telemetryProjectOption = "Project";
        const string expectedAliasTextError = "Alias text is required.";
        const string expectedUnitError = "Unit is required.";
        const string expectedEmissionTypeError = "Emission type is required.";
        const string expectedFactorSourceError = "Factor source is required.";
        const string expectedTelemetryProjectError = "Project is required.";

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();

        await addAliasPage.SelectTargetKindAsync(unitOfMeasureOption);
        await addAliasPage.ClickCreateAliasBtnAsync();
        (await addAliasPage.GetAliasTextErrorAsync()).Should().Be(expectedAliasTextError);
        (await addAliasPage.GetUnitOfMeasureErrorAsync()).Should().Be(expectedUnitError);

        await addAliasPage.SelectTargetKindAsync(emissionTypeOption);
        await addAliasPage.SelectContextAsync(dataIngestionOption);
        await addAliasPage.SelectTargetKindAsync(emissionTypeOption);
        await addAliasPage.ClickCreateAliasBtnAsync();
        (await addAliasPage.GetAliasTextErrorAsync()).Should().Be(expectedAliasTextError);
        (await addAliasPage.GetEmissionTypeErrorAsync()).Should().Be(expectedEmissionTypeError);

        await addAliasPage.SelectContextAsync(catalogFactorMappingOption);
        await addAliasPage.SelectTargetKindAsync(emissionTypeOption);
        await addAliasPage.ClickCreateAliasBtnAsync();
        (await addAliasPage.GetAliasTextErrorAsync()).Should().Be(expectedAliasTextError);
        (await addAliasPage.GetEmissionTypeErrorAsync()).Should().Be(expectedEmissionTypeError);
        (await addAliasPage.GetFactorSourceErrorAsync()).Should().Be(expectedFactorSourceError);

        await addAliasPage.SelectTargetKindAsync(telemetryProjectOption);
        await addAliasPage.ClickCreateAliasBtnAsync();
        (await addAliasPage.GetAliasTextErrorAsync()).Should().Be(expectedAliasTextError);
        (await addAliasPage.GetTelemetryProjectErrorAsync()).Should().Be(expectedTelemetryProjectError);
    }

    [Test]
    public async Task T20_Aliases_Add_ClickCancel()
    {
        const string expectedPageTitle = "Aliases";
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var aliasText = $"Alias{stamp}";

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
        await addAliasPage.FillAliasTextAsync(aliasText);
        await addAliasPage.SelectUnitOfMeasureAsync(Config.SetupCode1);
        aliasesPage = await addAliasPage.ClickCancelBtnAsync();

        (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await aliasesPage.IsAliasTextInGridAsync(aliasText)).Should().BeFalse();
    }

    [Test]
    public async Task T21_Aliases_Add_Success_Unit()
    {
        const string expectedPageTitle = "Aliases";
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var aliasText = $"Alias{stamp}";

        try
        {
            var aliasesPage = new AliasesPage(Fixture.Page);
            await aliasesPage.OpenAsync();
            var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
            await addAliasPage.FillAliasTextAsync(aliasText);
            await addAliasPage.SelectTargetKindAsync("Unit of Measure");
            var expectedResolvesTo = await addAliasPage.SelectUnitOfMeasureAsync(Config.SetupCode1);
            await addAliasPage.FillAliasTextAsync(aliasText);
            aliasesPage = await addAliasPage.CreateAliasAsync();

            (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
            await aliasesPage.ClickUnitsOfMeasureTabAsync();

            var gridRow = await aliasesPage.GetUnitAliasGridRowAsync(aliasText);
            gridRow.Should().NotBeNull();
            gridRow!.AliasText.Should().Be(aliasText);
            gridRow.ResolvesTo.Should().Be(expectedResolvesTo);
        }
        finally
        {
            await SqlHelper.DeleteReferenceAliasByAliasTextAsync(aliasText);
        }
    }

    [Test]
    public async Task T22_Aliases_Add_Success_EmissionType()
    {
        const string expectedPageTitle = "Aliases";
        const string expectedContext = "Data Ingestion";
        const string expectedFactorSource = "—";
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var aliasText = $"Alias{stamp}";

        try
        {
            var aliasesPage = new AliasesPage(Fixture.Page);
            await aliasesPage.OpenAsync();
            var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
            await addAliasPage.SelectTargetKindAsync("Emission Type");
            await addAliasPage.SelectContextAsync(expectedContext);
            await addAliasPage.FillAliasTextAsync(aliasText);
            var expectedResolvesTo = await addAliasPage.SelectEmissionTypeAsync(Config.SetupCode1);
            await addAliasPage.FillAliasTextAsync(aliasText);
            aliasesPage = await addAliasPage.CreateAliasAsync();

            (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
            await aliasesPage.ClickEmissionTypesTabAsync();

            var gridRow = await aliasesPage.GetEmissionTypeAliasGridRowAsync(aliasText);
            gridRow.Should().NotBeNull();
            gridRow!.Context.Should().Be(expectedContext);
            gridRow.AliasText.Should().Be(aliasText);
            gridRow.FactorSource.Should().Be(expectedFactorSource);
            gridRow.ResolvesTo.Should().Be(expectedResolvesTo);
        }
        finally
        {
            await SqlHelper.DeleteReferenceAliasByAliasTextAsync(aliasText);
        }
    }

    [Test]
    public async Task T23_Aliases_Add_Success_CatalogEmissionType()
    {
        const string expectedPageTitle = "Aliases";
        const string expectedContext = "Catalog Factor Mapping";
        const string expectedFactorSource = "EPA";
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var aliasText = $"Alias{stamp}";

        try
        {
            var aliasesPage = new AliasesPage(Fixture.Page);
            await aliasesPage.OpenAsync();
            var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
            await addAliasPage.SelectTargetKindAsync("Emission Type");
            await addAliasPage.SelectContextAsync(expectedContext);
            await addAliasPage.FillAliasTextAsync(aliasText);
            var expectedResolvesTo = await addAliasPage.SelectEmissionTypeAsync(Config.SetupCode2);
            await addAliasPage.SelectEpaFactorSourceAsync();
            await addAliasPage.FillAliasTextAsync(aliasText);
            aliasesPage = await addAliasPage.CreateAliasAsync();

            (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
            await aliasesPage.ClickEmissionTypesTabAsync();

            var gridRow = await aliasesPage.GetEmissionTypeAliasGridRowAsync(aliasText, expectedContext);
            gridRow.Should().NotBeNull();
            gridRow!.Context.Should().Be(expectedContext);
            gridRow.AliasText.Should().Be(aliasText);
            gridRow.FactorSource.Should().Be(expectedFactorSource);
            gridRow.ResolvesTo.Should().Be(expectedResolvesTo);
        }
        finally
        {
            await SqlHelper.DeleteReferenceAliasByAliasTextAsync(aliasText);
        }
    }

    [Test]
    public async Task T24_Aliases_Add_Success_Project()
    {
        const string expectedPageTitle = "Aliases";
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var aliasText = $"Alias{stamp}";

        try
        {
            var aliasesPage = new AliasesPage(Fixture.Page);
            await aliasesPage.OpenAsync();
            var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
            await addAliasPage.FillAliasTextAsync(aliasText);
            await addAliasPage.SelectTargetKindAsync("Project");
            var expectedResolvesTo = await addAliasPage.SelectAnyTelemetryProjectAsync();
            await addAliasPage.FillAliasTextAsync(aliasText);
            aliasesPage = await addAliasPage.CreateAliasAsync();

            (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
            await aliasesPage.ClickProjectsTabAsync();

            var gridRow = await aliasesPage.GetProjectAliasGridRowAsync(aliasText);
            gridRow.Should().NotBeNull();
            gridRow!.AliasText.Should().Be(aliasText);
            gridRow.ResolvesTo.Should().Be(expectedResolvesTo);
        }
        finally
        {
            await SqlHelper.DeleteReferenceAliasByAliasTextAsync(aliasText);
        }
    }

    [Test]
    public async Task T25_Aliases_ClickEdit()
    {
        var expectedPageTitle = "Edit Alias " + Config.SetupAliasUnit;

        var editAliasPage = await OpenEditAliasUnitPageAsync();

        (await editAliasPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
    }

    [Test]
    public async Task T26_Aliases_Edit_Unit_DefaultView()
    {
        var expectedPageTitle = "Edit Alias " + Config.SetupAliasUnit;
        const string expectedTargetKind = "Unit of Measure";

        var editAliasPage = await OpenEditAliasUnitPageAsync();

        (await editAliasPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await editAliasPage.GetSubtitleAsync()).Should().Be(Config.SetupAliasUnit);
        (await editAliasPage.IsContextDropdownVisibleAsync()).Should().BeFalse();
        (await editAliasPage.GetAliasTextAsync()).Should().Be(Config.SetupAliasUnit);
        (await editAliasPage.GetTargetKindAsync()).Should().Be(expectedTargetKind);
        (await editAliasPage.GetUnitOfMeasureAsync()).Should().Match(value =>
            value.Equals(Config.SetupCode1, StringComparison.Ordinal)
            || value.StartsWith(Config.SetupCode1 + " —", StringComparison.Ordinal)
            || value.StartsWith(Config.SetupCode1 + " -", StringComparison.Ordinal));
        (await editAliasPage.IsBackToAliasesBtnVisibleAsync()).Should().BeTrue();
        (await editAliasPage.IsSaveAliasBtnVisibleAsync()).Should().BeTrue();
        (await editAliasPage.IsCancelBtnVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T27_Aliases_Edit_Unit_EmptyAliasText()
    {
        const string expectedAliasTextError = "Alias text is required.";

        var editAliasPage = await OpenEditAliasUnitPageAsync();
        await editAliasPage.ClearAliasTextAsync();
        await editAliasPage.ClickSaveAliasBtnAsync();

        (await editAliasPage.GetAliasTextErrorAsync()).Should().Be(expectedAliasTextError);
    }

    [Test]
    public async Task T28_Aliases_Edit_Unit_ExistingAliasText()
    {
        const string expectedAlertMessage = "Alias text should be unique.";
        var conflictingAliasText = $"AliasConflict{DateTime.Now:yyyyMMddHHmmss}";

        try
        {
            await SqlHelper.EnsureSetupUnitAliasAsync();

            var aliasesPage = new AliasesPage(Fixture.Page);
            await aliasesPage.OpenAsync();
            var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
            await addAliasPage.FillAliasTextAsync(conflictingAliasText);
            await addAliasPage.SelectTargetKindAsync("Unit of Measure");
            await addAliasPage.SelectUnitOfMeasureAsync(Config.SetupCode2);
            await addAliasPage.FillAliasTextAsync(conflictingAliasText);
            await addAliasPage.CreateAliasAsync();

            var editAliasPage = await OpenEditAliasUnitPageAsync();
            await editAliasPage.ClearAliasTextAsync();
            await editAliasPage.FillAliasTextAsync(conflictingAliasText);
            await editAliasPage.ClickSaveAliasBtnAsync();

            (await editAliasPage.GetAlertMessageAsync()).Should().Be(expectedAlertMessage);
        }
        finally
        {
            await SqlHelper.DeleteReferenceAliasByAliasTextAsync(conflictingAliasText);
        }
    }

    [Test]
    public async Task T29_Aliases_Edit_Unit_AliasTextTooLong()
    {
        const string expectedAliasTextError = "Alias text must be at most 256 characters.";
        var randomAliasText = GenerateRandomString(257);

        var editAliasPage = await OpenEditAliasUnitPageAsync();
        await editAliasPage.ClearAliasTextAsync();
        await editAliasPage.FillAliasTextAsync(randomAliasText);
        await editAliasPage.ClickSaveAliasBtnAsync();

        (await editAliasPage.GetAliasTextErrorAsync()).Should().Be(expectedAliasTextError);
    }

    [Test]
    public async Task T30_Aliases_Edit_Unit_ClickCancel()
    {
        const string expectedPageTitle = "Aliases";
        const string updatedAliasText = $"{Config.SetupAliasUnit} UPDATED";
        const string expectedResolvesTo = $"{Config.SetupCode1} — {Config.SetupUnitName1}";

        var editAliasPage = await OpenEditAliasUnitPageAsync();
        await editAliasPage.FillAliasTextAsync(updatedAliasText);
        await editAliasPage.SelectUnitOfMeasureAsync(Config.SetupCode2);
        var aliasesPage = await editAliasPage.ClickCancelBtnAsync();

        (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        await aliasesPage.ClickUnitsOfMeasureTabAsync();
        (await aliasesPage.IsAliasTextInGridAsync(updatedAliasText)).Should().BeFalse();

        var gridRow = await aliasesPage.GetUnitAliasGridRowAsync(Config.SetupAliasUnit);
        gridRow.Should().NotBeNull();
        gridRow!.AliasText.Should().Be(Config.SetupAliasUnit);
        gridRow.ResolvesTo.Should().Be(expectedResolvesTo);
    }

    [Test]
    public async Task T31_Aliases_Edit_Unit_Success()
    {
        const string expectedPageTitle = "Aliases";
        var updatedAliasText = $"{Config.SetupAliasUnit} UPDATED";
        var expectedResolvesTo = $"{Config.SetupCode2} — {Config.SetupUnitName2}";
        object? aliasId = null;

        try
        {
            aliasId = await SqlHelper.GetReferenceAliasIdByAliasTextAsync(Config.SetupAliasUnit);

            var editAliasPage = await OpenEditAliasUnitPageAsync();
            await editAliasPage.FillAliasTextAsync(updatedAliasText);
            await editAliasPage.SelectUnitOfMeasureAsync(Config.SetupCode2);
            var aliasesPage = await editAliasPage.SaveAliasAsync();

            (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
            await aliasesPage.ClickUnitsOfMeasureTabAsync();
            (await aliasesPage.IsAliasTextInGridAsync(Config.SetupAliasUnit)).Should().BeFalse();

            var gridRow = await aliasesPage.GetUnitAliasGridRowAsync(updatedAliasText);
            gridRow.Should().NotBeNull();
            gridRow!.AliasText.Should().Be(updatedAliasText);
            gridRow.ResolvesTo.Should().Be(expectedResolvesTo);
        }
        finally
        {
            if (aliasId is not null)
                await SqlHelper.RestoreReferenceAliasUnitAsync(aliasId, Config.SetupAliasUnit, Config.SetupCode1);
        }
    }

    [Test]
    public async Task T32_Aliases_Edit_EmissionType_DefaultView()
    {
        var expectedPageTitle = "Edit Alias " + Config.SetupAliasEmissionType;
        const string expectedContext = "Data Ingestion";
        const string expectedTargetKind = "Emission Type";

        var editAliasPage = await OpenEditAliasEmissionTypePageAsync();

        (await editAliasPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await editAliasPage.GetSubtitleAsync()).Should().Be(Config.SetupAliasEmissionType);
        (await editAliasPage.GetContextAsync()).Should().Be(expectedContext);
        (await editAliasPage.GetAliasTextAsync()).Should().Be(Config.SetupAliasEmissionType);
        (await editAliasPage.GetTargetKindAsync()).Should().Be(expectedTargetKind);
        (await editAliasPage.GetEmissionTypeAsync()).Should().Match(value =>
            value.Equals(Config.SetupCode1, StringComparison.Ordinal)
            || value.StartsWith(Config.SetupCode1 + " —", StringComparison.Ordinal)
            || value.StartsWith(Config.SetupCode1 + " -", StringComparison.Ordinal));
        (await editAliasPage.IsPreparedFactorsPreviewTextVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T33_Aliases_Edit_EmissionType_Success()
    {
        const string expectedPageTitle = "Aliases";
        var updatedAliasText = $"{Config.SetupAliasEmissionType} UPDATED";
        var expectedResolvesTo = $"{Config.SetupCode2} — {Config.SetupEmissionTypeName2}";
        object? aliasId = null;

        try
        {
            await SqlHelper.EnsureSetupEmissionTypeAliasAsync();
            aliasId = await SqlHelper.GetReferenceAliasIdByAliasTextAsync(Config.SetupAliasEmissionType);

            var editAliasPage = await OpenEditAliasEmissionTypePageAsync();
            await editAliasPage.FillAliasTextAsync(updatedAliasText);
            await editAliasPage.SelectEmissionTypeAsync(Config.SetupCode2);
            await editAliasPage.FillAliasTextAsync(updatedAliasText);
            var aliasesPage = await editAliasPage.SaveAliasAsync();

            (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
            await aliasesPage.ClickEmissionTypesTabAsync();

            var gridRow = await aliasesPage.GetEmissionTypeAliasGridRowAsync(updatedAliasText);
            gridRow.Should().NotBeNull();
            gridRow!.AliasText.Should().Be(updatedAliasText);
            gridRow.ResolvesTo.Should().Be(expectedResolvesTo);
            (await aliasesPage.IsAliasTextInGridAsync(Config.SetupAliasEmissionType)).Should().BeFalse();
        }
        finally
        {
            if (aliasId is not null)
                await SqlHelper.RestoreReferenceAliasEmissionTypeAsync(
                    aliasId,
                    Config.SetupAliasEmissionType,
                    Config.SetupCode1);
        }
    }

    [Test]
    public async Task T34_Aliases_Edit_Factor_DefaultView()
    {
        var expectedPageTitle = "Edit Alias " + Config.SetupAliasFactor1;
        const string expectedContext = "Catalog Factor Mapping";
        const string expectedTargetKind = "Emission Type";

        var editAliasPage = await OpenEditAliasFactorPageAsync();

        (await editAliasPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await editAliasPage.GetSubtitleAsync()).Should().Be(Config.SetupAliasFactor1);
        (await editAliasPage.GetContextAsync()).Should().Be(expectedContext);
        (await editAliasPage.GetAliasTextAsync()).Should().Be(Config.SetupAliasFactor1);
        (await editAliasPage.GetTargetKindAsync()).Should().Be(expectedTargetKind);
        (await editAliasPage.GetEmissionTypeAsync()).Should().Match(value =>
            value.Equals(Config.SetupCode1, StringComparison.Ordinal)
            || value.StartsWith(Config.SetupCode1 + " —", StringComparison.Ordinal)
            || value.StartsWith(Config.SetupCode1 + " -", StringComparison.Ordinal));
        (await editAliasPage.IsEpaFactorSourceSelectedAsync()).Should().BeTrue();
        (await editAliasPage.IsPreparedFactorsPreviewTextVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T35_Aliases_Edit_Factor_Success()
    {
        const string expectedPageTitle = "Aliases";
        const string expectedFactorSource = "DEFRA";
        var updatedAliasText = $"{Config.SetupAliasFactor1} UPDATED";
        var expectedResolvesTo = $"{Config.SetupCode2} — {Config.SetupEmissionTypeName2}";
        object? aliasId = null;

        try
        {
            aliasId = await SqlHelper.GetReferenceAliasIdByAliasTextAsync(Config.SetupAliasFactor1);

            var editAliasPage = await OpenEditAliasFactorPageAsync();
            await editAliasPage.FillAliasTextAsync(updatedAliasText);
            await editAliasPage.SelectEmissionTypeAsync(Config.SetupCode2);
            await editAliasPage.SelectDefraFactorSourceAsync();
            await editAliasPage.FillAliasTextAsync(updatedAliasText);
            var aliasesPage = await editAliasPage.SaveAliasAsync();

            (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
            await aliasesPage.ClickEmissionTypesTabAsync();

            var gridRow = await aliasesPage.GetEmissionTypeAliasGridRowAsync(updatedAliasText);
            gridRow.Should().NotBeNull();
            gridRow!.AliasText.Should().Be(updatedAliasText);
            gridRow.FactorSource.Should().Be(expectedFactorSource);
            gridRow.ResolvesTo.Should().Be(expectedResolvesTo);
            (await aliasesPage.IsAliasTextInGridAsync(Config.SetupAliasFactor1)).Should().BeFalse();
        }
        finally
        {
            if (aliasId is not null)
                await SqlHelper.RestoreReferenceAliasFactorAsync(
                    aliasId,
                    Config.SetupAliasFactor1,
                    Config.SetupCode1);
        }
    }

    [Test]
    public async Task T36_Aliases_Edit_Project_DefaultView()
    {
        var expectedPageTitle = "Edit Alias " + Config.SetupAliasProject1;
        const string expectedTargetKind = "Project";

        var editAliasPage = await OpenEditAliasProjectPageAsync();

        (await editAliasPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
        (await editAliasPage.GetSubtitleAsync()).Should().Be(Config.SetupAliasProject1);
        (await editAliasPage.GetAliasTextAsync()).Should().Be(Config.SetupAliasProject1);
        (await editAliasPage.GetTargetKindAsync()).Should().Be(expectedTargetKind);
        (await editAliasPage.GetTelemetryProjectAsync()).Should().Match(value =>
            value.Equals(Config.SetupProjectName1, StringComparison.Ordinal)
            || value.EndsWith(" — " + Config.SetupProjectName1, StringComparison.Ordinal)
            || value.EndsWith(" - " + Config.SetupProjectName1, StringComparison.Ordinal)
            || value.Contains(Config.SetupProjectName1, StringComparison.Ordinal));
        (await editAliasPage.IsBackToAliasesBtnVisibleAsync()).Should().BeTrue();
        (await editAliasPage.IsSaveAliasBtnVisibleAsync()).Should().BeTrue();
        (await editAliasPage.IsCancelBtnVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T37_Aliases_Edit_Project_Success()
    {
        const string expectedPageTitle = "Aliases";
        var updatedAliasText = $"{Config.SetupAliasProject1} UPDATED";
        object? aliasId = null;

        try
        {
            aliasId = await SqlHelper.GetReferenceAliasIdByAliasTextAsync(Config.SetupAliasProject1);

            var editAliasPage = await OpenEditAliasProjectPageAsync();
            await editAliasPage.FillAliasTextAsync(updatedAliasText);
            var expectedResolvesTo = await editAliasPage.SelectDifferentTelemetryProjectAsync(
                Config.SetupProjectName1);
            await editAliasPage.FillAliasTextAsync(updatedAliasText);
            var aliasesPage = await editAliasPage.SaveAliasAsync();

            (await aliasesPage.GetPageTitleAsync()).Should().Be(expectedPageTitle);
            await aliasesPage.ClickProjectsTabAsync();

            var gridRow = await aliasesPage.GetProjectAliasGridRowAsync(updatedAliasText);
            gridRow.Should().NotBeNull();
            gridRow!.AliasText.Should().Be(updatedAliasText);
            gridRow.ResolvesTo.Should().Be(expectedResolvesTo);
            (await aliasesPage.IsAliasTextInGridAsync(Config.SetupAliasProject1)).Should().BeFalse();
        }
        finally
        {
            if (aliasId is not null)
                await SqlHelper.RestoreReferenceAliasProjectAsync(
                    aliasId,
                    Config.SetupAliasProject1,
                    Config.SetupProjectName1);
        }
    }

    [Test]
    public async Task T38_Aliases_ClickDeactivate()
    {
        const string expectedTitle = "Deactivate Alias";
        var expectedMessage =
            $"Deactivate alias \"{Config.SetupAliasUnit}\"? Imports will no longer resolve this text.";

        await SqlHelper.EnsureSetupUnitAliasAsync();

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickUnitsOfMeasureTabAsync();
        await aliasesPage.ClickDeactivateBtnAsync(Config.SetupAliasUnit);

        (await aliasesPage.IsDeactivateDialogVisibleAsync()).Should().BeTrue();
        (await aliasesPage.GetDeactivateDialogTitleAsync()).Should().Be(expectedTitle);
        (await aliasesPage.GetDeactivateDialogMessageAsync()).Should().Be(expectedMessage);
        (await aliasesPage.IsDeactivateDialogCancelBtnVisibleAsync()).Should().BeTrue();
        (await aliasesPage.IsDeactivateDialogCancelBtnEnabledAsync()).Should().BeTrue();
        (await aliasesPage.IsDeactivateDialogConfirmBtnVisibleAsync()).Should().BeTrue();
        (await aliasesPage.IsDeactivateDialogConfirmBtnEnabledAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T39_Aliases_Deactivate_Cancel()
    {
        await SqlHelper.EnsureSetupUnitAliasAsync();

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickUnitsOfMeasureTabAsync();
        await aliasesPage.ClickDeactivateBtnAsync(Config.SetupAliasUnit);
        await aliasesPage.ClickDeactivateDialogCancelBtnAsync();

        (await aliasesPage.IsDeactivateDialogVisibleAsync()).Should().BeFalse();
        (await aliasesPage.IsAliasTextInGridAsync(Config.SetupAliasUnit)).Should().BeTrue();
    }

    [Test]
    public async Task T40_Aliases_Deactivate_Success()
    {
        try
        {
            await SqlHelper.EnsureSetupUnitAliasAsync();

            var aliasesPage = new AliasesPage(Fixture.Page);
            await aliasesPage.OpenAsync();
            await aliasesPage.ClickUnitsOfMeasureTabAsync();
            await aliasesPage.ClickDeactivateBtnAsync(Config.SetupAliasUnit);
            await aliasesPage.ClickDeactivateDialogConfirmBtnAsync(Config.SetupAliasUnit);

            (await aliasesPage.IsDeactivateDialogVisibleAsync()).Should().BeFalse();
            (await aliasesPage.IsAliasTextInGridAsync(Config.SetupAliasUnit)).Should().BeFalse();
        }
        finally
        {
            await SqlHelper.RestoreReferenceAliasByAliasTextAsync(Config.SetupAliasUnit);
        }
    }

    private async Task<EditAliasPage> OpenEditAliasUnitPageAsync()
    {
        await SqlHelper.EnsureSetupUnitAliasAsync();

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickUnitsOfMeasureTabAsync();
        return await aliasesPage.ClickEditBtnAsync(Config.SetupAliasUnit);
    }

    private async Task<EditAliasPage> OpenEditAliasEmissionTypePageAsync()
    {
        await SqlHelper.EnsureSetupEmissionTypeAliasAsync();

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();
        return await aliasesPage.ClickEditBtnAsync(Config.SetupAliasEmissionType);
    }

    private async Task<EditAliasPage> OpenEditAliasFactorPageAsync()
    {
        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();
        return await aliasesPage.ClickEditBtnAsync(Config.SetupAliasFactor1);
    }

    private async Task<EditAliasPage> OpenEditAliasProjectPageAsync()
    {
        await SqlHelper.EnsureSetupProjectAliasAsync();

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickProjectsTabAsync();
        return await aliasesPage.ClickEditBtnAsync(Config.SetupAliasProject1);
    }

    private static async Task AssertFirstPageSortCycleAsync<T>(
        AliasesPage aliasesPage,
        IReadOnlyList<string> columns,
        string resetColumn,
        Func<string, bool, List<T>> expected,
        Func<AliasesPage, Task<IReadOnlyList<T>>> readPage,
        Func<List<T>>? resetExpected = null)
    {
        foreach (var column in columns)
        {
            await aliasesPage.ClickGridColumnAsync(column);
            await AssertFirstPageSortedAsync(aliasesPage, expected(column, true), readPage, $"{column} ASC");

            await aliasesPage.ClickGridColumnAsync(column);
            await AssertFirstPageSortedAsync(aliasesPage, expected(column, false), readPage, $"{column} DESC");

            await aliasesPage.ClickGridColumnAsync(column);
            await AssertFirstPageSortedAsync(
                aliasesPage,
                resetExpected?.Invoke() ?? expected(resetColumn, true),
                readPage,
                $"{column} reset to {resetColumn} ASC");
        }
    }

    private static async Task AssertFirstPageSortedAsync<T>(
        AliasesPage aliasesPage,
        List<T> expected,
        Func<AliasesPage, Task<IReadOnlyList<T>>> readPage,
        string because)
    {
        var actual = await readPage(aliasesPage);
        actual.Should().BeEquivalentTo(
            expected.Take(actual.Count),
            options => options.WithStrictOrdering(),
            because);
    }

    private static List<AliasUnitGridRow> ExpectedSortedUnitAliases(
        IReadOnlyList<UnitAliasGridRow> aliases,
        string column,
        bool ascending)
    {
        Func<UnitAliasGridRow, string> key = column switch
        {
            "ALIAS TEXT" => alias => alias.AliasText,
            "RESOLVES TO" => alias => alias.ResolvesTo,
            _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown aliases grid column."),
        };

        var comparer = column == "RESOLVES TO"
            ? StringComparer.InvariantCultureIgnoreCase
            : StringComparer.OrdinalIgnoreCase;
        var ordered = OrderByText(
            aliases,
            key,
            ascending,
            comparer,
            alias => alias.AliasText,
            alias => alias.ResolvesTo);
        return ordered
            .Select(alias => new AliasUnitGridRow
            {
                Context = string.Empty,
                AliasText = alias.AliasText,
                ResolvesTo = alias.ResolvesTo,
            })
            .ToList();
    }

    private static List<AliasEmissionTypeGridRow> ExpectedSortedEmissionTypeAliases(
        IReadOnlyList<AliasEmissionTypeGridRow> aliases,
        string column,
        bool ascending)
    {
        Func<AliasEmissionTypeGridRow, string> key = column switch
        {
            "CONTEXT" => alias => alias.Context,
            "ALIAS TEXT" => alias => alias.AliasText,
            "FACTOR SOURCE" => alias => alias.FactorSource == "—" ? "" : alias.FactorSource,
            "RESOLVES TO" => alias => alias.ResolvesTo,
            _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown aliases grid column."),
        };

        return OrderByText(
                aliases,
                key,
                ascending,
                alias => alias.Context == "Data Ingestion" ? "0" : "1",
                alias => alias.AliasText,
                alias => alias.FactorSource == "—" ? "" : alias.FactorSource,
                alias => alias.ResolvesTo)
            .ToList();
    }

    private static List<AliasEmissionTypeGridRow> ExpectedDefaultEmissionTypeAliases(
        IReadOnlyList<AliasEmissionTypeGridRow> aliases) =>
        aliases
            .OrderBy(alias => alias.Context == "Catalog Factor Mapping")
            .ThenBy(alias => alias.AliasText, StringComparer.OrdinalIgnoreCase)
            .ThenBy(alias => alias.FactorSource, StringComparer.OrdinalIgnoreCase)
            .ThenBy(alias => alias.ResolvesTo, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static IEnumerable<T> OrderByText<T>(
        IReadOnlyList<T> rows,
        Func<T, string> key,
        bool ascending,
        params Func<T, string>[] tieBreakers) =>
        OrderByText(rows, key, ascending, StringComparer.OrdinalIgnoreCase, tieBreakers);

    private static IEnumerable<T> OrderByText<T>(
        IReadOnlyList<T> rows,
        Func<T, string> key,
        bool ascending,
        StringComparer comparer,
        params Func<T, string>[] tieBreakers)
    {
        IOrderedEnumerable<T> ordered = ascending
            ? rows.OrderBy(key, comparer)
            : rows.OrderByDescending(key, comparer);

        foreach (var tieBreaker in tieBreakers)
            ordered = ordered.ThenBy(tieBreaker, comparer);

        return ordered;
    }

    private static string FormatAliasContext(int context) => context switch
    {
        0 => "Data Ingestion",
        1 => "Catalog Factor Mapping",
        _ => throw new ArgumentOutOfRangeException(nameof(context), context, "Unknown alias context."),
    };

    private static string FormatFactorSource(int? factorSource) => factorSource switch
    {
        null => "—",
        0 => "EPA",
        1 => "DEFRA",
        2 => "Custom",
        _ => throw new ArgumentOutOfRangeException(nameof(factorSource), factorSource, "Unknown factor source."),
    };
}
