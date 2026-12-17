using System.Globalization;
using EquipAI.Pages;
using EquipAI.Utils;
using FluentAssertions;

namespace EquipAI.Tests;

public class _01_Setup_Data : BaseTest
{
    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T01_Setup_AddProject()
    {
        var isDeleted = await SqlHelper.TryGetProjectIsDeletedByNameAsync(Config.SetupProjectName1);

        if (isDeleted is not null)
        {
            if (isDeleted == false)
                Assert.Pass("Test Project exists.");

            await SqlHelper.RestoreProjectByNameAsync(Config.SetupProjectName1);
            (await SqlHelper.ProjectExistsByNameAsync(Config.SetupProjectName1)).Should().BeTrue();
            Assert.Pass("Test Project updated.");
        }

        await SqlHelper.CreateSetupTestProjectAsync();

        (await SqlHelper.ProjectExistsByNameAsync(Config.SetupProjectName1)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T02_Setup_CreateDefaultUnit1()
    {
        const string code = Config.SetupDefaultUnitCode1;
        const string displayName = Config.SetupDefaultUnitName1;

        var unitsPage = new UnitsPage(Fixture.Page);
        await unitsPage.OpenAsync();

        if (await unitsPage.IsCodeInGridAsync(code))
            Assert.Pass("Default unit 1 already exists.");

        var addUnitPage = await unitsPage.ClickAddUnitBtnAsync();
        await addUnitPage.FillCodeAsync(code);
        await addUnitPage.FillDisplayNameAsync(displayName);
        unitsPage = await addUnitPage.CreateUnitAsync();

        (await unitsPage.IsCodeInGridAsync(code)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T03_Setup_CreateDefaultUnit2()
    {
        const string code = Config.SetupDefaultUnitCode2;
        const string displayName = Config.SetupDefaultUnitName2;

        var unitsPage = new UnitsPage(Fixture.Page);
        await unitsPage.OpenAsync();

        if (await unitsPage.IsCodeInGridAsync(code))
            Assert.Pass("Default unit 2 already exists.");

        var addUnitPage = await unitsPage.ClickAddUnitBtnAsync();
        await addUnitPage.FillCodeAsync(code);
        await addUnitPage.FillDisplayNameAsync(displayName);
        unitsPage = await addUnitPage.CreateUnitAsync();

        (await unitsPage.IsCodeInGridAsync(code)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T04_Setup_CreateUnit1()
    {
        const string code = Config.SetupCode1;
        const string displayName = Config.SetupUnitName1;
        const string symbol = Config.SetupUnitSymbol1;

        var unitsPage = new UnitsPage(Fixture.Page);
        await unitsPage.OpenAsync();

        if (await unitsPage.IsCodeInGridAsync(code))
            Assert.Pass("Unit 1 already exists.");

        var addUnitPage = await unitsPage.ClickAddUnitBtnAsync();
        await addUnitPage.FillCodeAsync(code);
        await addUnitPage.FillDisplayNameAsync(displayName);
        await addUnitPage.FillSymbolAsync(symbol);
        unitsPage = await addUnitPage.CreateUnitAsync();

        (await unitsPage.IsCodeInGridAsync(code)).Should().BeTrue();
        (await unitsPage.GetSymbolByCodeAsync(code)).Should().Be(symbol);
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T05_Setup_CreateUnit2()
    {
        const string code = Config.SetupCode2;
        const string displayName = Config.SetupUnitName2;
        const string symbol = Config.SetupUnitSymbol2;

        var unitsPage = new UnitsPage(Fixture.Page);
        await unitsPage.OpenAsync();

        if (await unitsPage.IsCodeInGridAsync(code))
            Assert.Pass("Unit 2 already exists.");

        var addUnitPage = await unitsPage.ClickAddUnitBtnAsync();
        await addUnitPage.FillCodeAsync(code);
        await addUnitPage.FillDisplayNameAsync(displayName);
        await addUnitPage.FillSymbolAsync(symbol);
        unitsPage = await addUnitPage.CreateUnitAsync();

        (await unitsPage.IsCodeInGridAsync(code)).Should().BeTrue();
        (await unitsPage.GetSymbolByCodeAsync(code)).Should().Be(symbol);
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T06_Setup_CreateEmissionType1()
    {
        const string code = Config.SetupCode1;
        const string displayName = Config.SetupEmissionTypeName1;

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        if (await emissionTypesPage.IsCodeInGridAsync(code))
            Assert.Pass("Emission type 1 already exists.");

        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.FillCodeAsync(code);
        await addEmissionTypePage.FillDisplayNameAsync(displayName);
        await addEmissionTypePage.SelectDefaultUnitByCodeAsync(Config.SetupDefaultUnitCode1);
        await addEmissionTypePage.SelectDefaultEmissionCategoryAsync(Config.SetupDefaultEmissionCategory1);
        emissionTypesPage = await addEmissionTypePage.CreateEmissionTypeAsync();

        (await emissionTypesPage.IsCodeInGridAsync(code)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T07_Setup_CreateEmissionType2()
    {
        const string code = Config.SetupCode2;
        const string displayName = Config.SetupEmissionTypeName2;

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        if (await emissionTypesPage.IsCodeInGridAsync(code))
            Assert.Pass("Emission type 2 already exists.");

        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.FillCodeAsync(code);
        await addEmissionTypePage.FillDisplayNameAsync(displayName);
        await addEmissionTypePage.SelectDefaultUnitByCodeAsync(Config.SetupDefaultUnitCode1);
        await addEmissionTypePage.SelectDefaultEmissionCategoryAsync(Config.SetupDefaultEmissionCategory1);
        emissionTypesPage = await addEmissionTypePage.CreateEmissionTypeAsync();

        (await emissionTypesPage.IsCodeInGridAsync(code)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T08_Setup_CreateEmissionType3()
    {
        const string code = Config.SetupCode3;
        const string displayName = Config.SetupEmissionTypeName3;

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        if (await emissionTypesPage.IsCodeInGridAsync(code))
            Assert.Pass("Emission type 3 already exists.");

        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.FillCodeAsync(code);
        await addEmissionTypePage.FillDisplayNameAsync(displayName);
        await addEmissionTypePage.SelectDefaultUnitByCodeAsync(Config.SetupDefaultUnitCode1);
        await addEmissionTypePage.SelectDefaultEmissionCategoryAsync(Config.SetupDefaultEmissionCategory1);
        emissionTypesPage = await addEmissionTypePage.CreateEmissionTypeAsync();

        (await emissionTypesPage.IsCodeInGridAsync(code)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T09_Setup_CreateEmissionType4()
    {
        const string code = Config.SetupCode4;
        const string displayName = Config.SetupEmissionTypeName4;

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        if (await emissionTypesPage.IsCodeInGridAsync(code))
            Assert.Pass("Emission type 4 already exists.");

        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.FillCodeAsync(code);
        await addEmissionTypePage.FillDisplayNameAsync(displayName);
        await addEmissionTypePage.SelectDefaultUnitByCodeAsync(Config.SetupDefaultUnitCode4);
        await addEmissionTypePage.SelectDefaultEmissionCategoryAsync(Config.SetupDefaultEmissionCategory3);
        emissionTypesPage = await addEmissionTypePage.CreateEmissionTypeAsync();

        (await emissionTypesPage.IsCodeInGridAsync(code)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T10_Setup_CreateEmissionTypePropane()
    {
        const string code = Config.SetupCodePropane;
        const string displayName = Config.SetupEmissionNamePropane;

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        if (await emissionTypesPage.IsCodeInGridAsync(code))
            Assert.Pass("Emission type Propane already exists.");

        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.FillCodeAsync(code);
        await addEmissionTypePage.FillDisplayNameAsync(displayName);
        await addEmissionTypePage.SelectDefaultUnitByCodeAsync(Config.SetupDefaultUnitCode1);
        await addEmissionTypePage.SelectDefaultEmissionCategoryAsync(Config.SetupDefaultEmissionCategory1);
        emissionTypesPage = await addEmissionTypePage.CreateEmissionTypeAsync();

        (await emissionTypesPage.IsCodeInGridAsync(code)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T11_Setup_CreateAliasUnit()
    {
        const string aliasText = Config.SetupAliasUnit;

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickUnitsOfMeasureTabAsync();

        if (await aliasesPage.IsAliasTextInGridAsync(aliasText))
            Assert.Pass("Alias already exists.");

        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
        await addAliasPage.FillAliasTextAsync(aliasText);
        await addAliasPage.SelectTargetKindAsync("Unit of Measure");
        await addAliasPage.SelectUnitOfMeasureAsync(Config.SetupCode1);
        await addAliasPage.FillAliasTextAsync(aliasText);
        aliasesPage = await addAliasPage.CreateAliasAsync();
        await aliasesPage.ClickUnitsOfMeasureTabAsync();

        (await aliasesPage.IsAliasTextInGridAsync(aliasText)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T12_Setup_CreateAliasEmissionType()
    {
        const string aliasText = Config.SetupAliasEmissionType;

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();

        if (await aliasesPage.IsAliasTextInGridAsync(aliasText))
            Assert.Pass("Alias already exists.");

        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
        await addAliasPage.FillAliasTextAsync(aliasText);
        await addAliasPage.SelectContextAsync("Data Ingestion");
        await addAliasPage.SelectTargetKindAsync("Emission Type");
        await addAliasPage.SelectEmissionTypeAsync(Config.SetupCode1);
        await addAliasPage.FillAliasTextAsync(aliasText);
        aliasesPage = await addAliasPage.CreateAliasAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();

        (await aliasesPage.IsAliasTextInGridAsync(aliasText)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T13_Setup_CreateAliasFactor1()
    {
        const string aliasText = Config.SetupAliasFactor1;

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();

        if (await aliasesPage.IsAliasTextInGridAsync(aliasText))
            Assert.Pass("Alias already exists.");

        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
        await addAliasPage.FillAliasTextAsync(aliasText);
        await addAliasPage.SelectContextAsync("Catalog Factor Mapping");
        await addAliasPage.SelectTargetKindAsync("Emission Type");
        await addAliasPage.SelectEmissionTypeAsync(Config.SetupCode1);
        await addAliasPage.SelectEpaFactorSourceAsync();
        await addAliasPage.FillAliasTextAsync(aliasText);
        aliasesPage = await addAliasPage.CreateAliasAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();

        (await aliasesPage.IsAliasTextInGridAsync(aliasText)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T14_Setup_CreateAliasFactorPropane()
    {
        const string aliasText = Config.SetupAliasFactorPropane;

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();

        if (await aliasesPage.IsAliasTextInGridAsync(aliasText))
            Assert.Pass("Alias already exists.");

        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
        await addAliasPage.FillAliasTextAsync(aliasText);
        await addAliasPage.SelectContextAsync("Catalog Factor Mapping");
        await addAliasPage.SelectTargetKindAsync("Emission Type");
        await addAliasPage.SelectEmissionTypeAsync(Config.SetupCodePropane);
        await addAliasPage.SelectEpaFactorSourceAsync();
        await addAliasPage.FillAliasTextAsync(aliasText);
        aliasesPage = await addAliasPage.CreateAliasAsync();
        await aliasesPage.ClickEmissionTypesTabAsync();

        (await aliasesPage.IsAliasTextInGridAsync(aliasText)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T15_Setup_CreateAliasProject1()
    {
        const string aliasText = Config.SetupAliasProject1;

        var aliasesPage = new AliasesPage(Fixture.Page);
        await aliasesPage.OpenAsync();
        await aliasesPage.ClickProjectsTabAsync();

        if (await aliasesPage.IsAliasTextInGridAsync(aliasText))
            Assert.Pass("Alias already exists.");

        var addAliasPage = await aliasesPage.ClickAddAliasBtnAsync();
        await addAliasPage.FillAliasTextAsync(aliasText);
        await addAliasPage.SelectTargetKindAsync("Project");
        await addAliasPage.SelectTelemetryProjectAsync(Config.SetupProjectName1);
        await addAliasPage.FillAliasTextAsync(aliasText);
        aliasesPage = await addAliasPage.CreateAliasAsync();
        await aliasesPage.ClickProjectsTabAsync();

        (await aliasesPage.IsAliasTextInGridAsync(aliasText)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T16_Setup_CreateManualInvoice()
    {
        const string invoiceNumber = Config.SetupInvoiceNumber1;
        const string companyName = Config.SetupCompanyName1;
        const string address = Config.SetupInvoiceAddress1;
        const string invoiceDate = "02/06/2026";
        const string emissionCategory = "Direct Fuel Emissions (Scope 1)";
        const string totalCost = "1562.99";
        const string currency = "USD";
        const string description = Config.SetupInvoiceLineDescription1;
        const string quantity = "421.29";
        const string unitPrice = "3.71";
        const string emissionType = "Diesel (100% mineral diesel)";
        const string unitOfMeasure = "US Gallon (US_GAL)";
        const string expectedStatus = "DRAFT";
        const string expectedSource = "Manual";

        var invoiceDateForInput = DateTime
            .ParseExact(invoiceDate, "dd/MM/yyyy", CultureInfo.InvariantCulture)
            .ToString("yyyy-MM-dd");
        var expectedInvoiceDateDisplay = DateTime
            .ParseExact(invoiceDate, "dd/MM/yyyy", CultureInfo.InvariantCulture)
            .ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

        var invoicesPage = new InvoicesPage(Fixture.Page);
        await invoicesPage.OpenAsync();

        if (await invoicesPage.IsInvoiceNumberInGridAsync(invoiceNumber))
            Assert.Pass("Invoice already exists.");

        if (await SqlHelper.InvoiceExistsByNumberAsync(invoiceNumber))
        {
            await SqlHelper.RestoreInvoiceByNumberAsync(invoiceNumber);
            await invoicesPage.OpenAsync();
            (await invoicesPage.IsInvoiceNumberInGridAsync(invoiceNumber)).Should().BeTrue();
            return;
        }

        var createInvoicePage = await invoicesPage.ClickCreateBtnAsync();
        await createInvoicePage.FillInvoiceFormAsync(
            invoiceNumber,
            companyName,
            address,
            invoiceDateForInput,
            emissionCategory,
            totalCost,
            currency,
            description,
            quantity,
            unitPrice,
            Config.SetupProjectName1,
            emissionType,
            unitOfMeasure);
        invoicesPage = await createInvoicePage.SaveInvoiceAsync();

        (await invoicesPage.IsInvoiceNumberInGridAsync(invoiceNumber)).Should().BeTrue();

        var gridRow = await invoicesPage.GetInvoiceGridRowAsync(invoiceNumber);
        gridRow.Should().NotBeNull();
        gridRow!.Project.Should().Be(Config.SetupProjectName1);
        gridRow.Company.Should().Be(companyName);
        gridRow.Date.Should().Be(expectedInvoiceDateDisplay);
        gridRow.Status.Should().Be(expectedStatus);
        gridRow.Source.Should().Be(expectedSource);
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [CancelAfter(660_000)]
    [Test]
    public async Task T17_Setup_UploadUtilityBill()
    {
        const string fileName = "Test_Utility_Bill_01_2022.pdf";
        const string billDate = "Jan 1, 2022";
        const string project = Config.SetupProjectName1;
        const string company = Config.SetupCompanyName1;
        const string address = Config.SetupAddress1;
        const string expectedStatus = "DRAFT";
        var importDates = new[]
        {
            DateTime.Now.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
            DateTime.Now.AddDays(1).ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
        };

        var utilityBillUploadPage = new UtilityBillUploadPage(Fixture.Page);
        await utilityBillUploadPage.OpenAsync();

        var existingRow = await utilityBillUploadPage.FindGridRowAsync(billDate, project, company);
        if (existingRow is not null)
            Assert.Pass("Utility Bill already exists.");

        var expectedToasterMessage = $"{fileName} has been uploaded and is being processed";
        var importPage = await utilityBillUploadPage.ClickImportPDFBtnAsync();
        await importPage.ImportPdfAsync(fileName, expectedToasterMessage);

        UtilityBillGridRow? importedRow = null;
        var deadline = DateTime.UtcNow.AddMinutes(10);
        while (DateTime.UtcNow < deadline)
        {
            await utilityBillUploadPage.OpenAsync();
            importedRow = await utilityBillUploadPage.FindGridRowAsync(billDate, importDates: importDates, status: "Draft");
            if (importedRow is not null)
                break;

            await Task.Delay(TimeSpan.FromSeconds(10));
        }

        importedRow.Should().NotBeNull(
            $"Utility bill with Bill Date '{billDate}' was not found within 10 minutes.");

        var reviewPage = await utilityBillUploadPage.ClickEditBtnForRowAsync(billDate, importedRow!.ImportDate);
        (await reviewPage.GetTitleAsync()).Should().Be("Review PDF Import");
        await reviewPage.FillReviewCompanyNameAsync(company);
        await reviewPage.FillReviewAddressAsync(address);
        await reviewPage.SelectReviewProjectAsync(project);
        await reviewPage.ClickSaveAsDraftBtnAsync();
        utilityBillUploadPage = await reviewPage.ClickBackToUtilityBillUploadAsync();

        var savedRow = await utilityBillUploadPage.FindGridRowAsync(billDate, project, company, status: expectedStatus);
        savedRow.Should().NotBeNull();
        savedRow!.Date.Should().Be(billDate);
        savedRow.Project.Should().Be(project);
        savedRow.Company.Should().Be(company);
        savedRow.Status.ToUpperInvariant().Should().Be(expectedStatus);
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T18_Setup_ImportTelemetry()
    {
        const string fileName = "Custom_06_22.xlsx";
        const string monthValue = "2022-06";
        const string monthDisplay = "06/2022";
        const string equipmentType1 = "AUTOTEST TYPE 1";
        const string equipmentType2 = "AUTOTEST TYPE 2";

        var telemetryPage = new TelemetryPage(Fixture.Page);
        await telemetryPage.OpenAsync();
        await telemetryPage.SetMonthAsync(monthValue);
        (await telemetryPage.GetMonthFieldDisplayValueAsync()).Should().Be(monthDisplay);

        if (HasAutotestTelemetry(await telemetryPage.GetGridRowsAsync(), equipmentType1, equipmentType2))
            Assert.Pass("Telemetry records already exist.");

        var importPage = await telemetryPage.ClickImportBtnAsync();
        await importPage.UploadFileAsync(fileName);
        await importPage.ClickImportBtnAsync();
        (await importPage.IsPreviewTableVisibleAsync()).Should().BeTrue();
        telemetryPage = await importPage.ClickSaveBtnAsync();

        await telemetryPage.OpenAsync();
        await telemetryPage.SetMonthAsync(monthValue);
        (await telemetryPage.GetMonthFieldDisplayValueAsync()).Should().Be(monthDisplay);

        var gridRows = await telemetryPage.GetGridRowsAsync();
        gridRows.Should().Contain(row => row.EquipmentType == equipmentType1);
        gridRows.Should().Contain(row => row.EquipmentType == equipmentType2);
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T19_Setup_CreateTestUser2()
    {
        var email = Config.TestUserEmail2;
        var expectedRoles = new[]
        {
            "DataSteward",
            "ProjectManager",
            "ProjectsOperator",
            "SuperAdmin",
            "UserManager",
        };
        var expected = new UserGridRecord(
            email,
            $"{Config.TestUserFirstName2} {Config.TestUserLastName2}",
            string.Join(", ", expectedRoles));

        var usersPage = new UsersPage(Fixture.Page);
        await usersPage.OpenAsync();

        if (await usersPage.IsUserInGridAsync(email))
            Assert.Pass("Test User 2 already exists.");

        var addUserPage = await usersPage.ClickAddUserBtnAsync();
        await addUserPage.FillEmailAsync(email);
        await addUserPage.FillFirstNameAsync(Config.TestUserFirstName2);
        await addUserPage.FillLastNameAsync(Config.TestUserLastName2);
        foreach (var role in expectedRoles)
            await addUserPage.SelectRoleAsync(role);
        usersPage = await addUserPage.CreateUserAsync();

        (await usersPage.GetGridRecordByEmailAsync(email)).Should().Be(expected);
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T20_Setup_CreateTestUser3()
    {
        var email = Config.TestUserEmail3;
        var expected = new UserGridRecord(email, "—", "None");

        var usersPage = new UsersPage(Fixture.Page);
        await usersPage.OpenAsync();

        if (await usersPage.IsUserInGridAsync(email))
            Assert.Pass("Test User 3 already exists.");

        var addUserPage = await usersPage.ClickAddUserBtnAsync();
        await addUserPage.FillEmailAsync(email);
        usersPage = await addUserPage.CreateUserAsync();
        (await usersPage.GetGridRecordByEmailAsync(email)).Should().Be(expected);        
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T21_Setup_CreateTestOfficeBills()
    {
        const string name = Config.SetupOfficeName1;
        var startDate = DateTime.ParseExact(Config.SetupOfficeStartDate1, "MM/dd/yyyy", CultureInfo.InvariantCulture);
        var endDate = DateTime.ParseExact(Config.SetupOfficeEndDate1, "MM/dd/yyyy", CultureInfo.InvariantCulture);
        var area = decimal.Parse(Config.SetupOfficeArea1, CultureInfo.InvariantCulture);

        var officesPage = new OfficesPage(Fixture.Page);
        await officesPage.OpenAsync();

        if (await officesPage.IsNameInGridAsync(name))
            Assert.Pass("TestOfficeBills already exists.");

        var addOfficePage = await officesPage.ClickAddOfficeBtnAsync();
        var project = await addOfficePage.SelectProjectAsync(Config.SetupProjectName1);
        await addOfficePage.FillNameAsync(name);
        await addOfficePage.FillAddressLine1Async(Config.SetupAddressLine1);
        await addOfficePage.FillAddressLine2Async(Config.SetupAddressLine2);
        await addOfficePage.FillCityAsync(Config.SetupCity);
        await addOfficePage.FillStateAsync(Config.SetupState);
        await addOfficePage.FillPostalCodeAsync(Config.SetupPostalCode);
        await addOfficePage.SelectCountryAsync(Config.SetupCountry);
        await addOfficePage.FillStartDateAsync(startDate);
        await addOfficePage.FillEndDateAsync(endDate);
        await addOfficePage.FillAreaAsync(Config.SetupOfficeArea1);
        officesPage = await addOfficePage.CreateOfficeAsync();

        await officesPage.SearchAsync(name);
        var actual = await officesPage.GetAllGridRecordsAsync();
        actual.Should().ContainSingle();
        actual[0].Should().Be(new OfficeGridRecord(
            project,
            name,
            "Office",
            $"{Config.SetupAddressLine1}, {Config.SetupAddressLine2}, {Config.SetupCity}, {Config.SetupState} {Config.SetupPostalCode}, {Config.SetupCountry}",
            startDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
            endDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
            decimal.Round(area, 2, MidpointRounding.AwayFromZero).ToString("#,##0.##", CultureInfo.GetCultureInfo("en-US"))));
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T22_Setup_CreateTestOfficeSQFT()
    {
        const string name = Config.SetupOfficeName2;
        var startDate = DateTime.ParseExact(Config.SetupOfficeStartDate2, "MM/dd/yyyy", CultureInfo.InvariantCulture);
        var endDate = DateTime.ParseExact(Config.SetupOfficeEndDate2, "MM/dd/yyyy", CultureInfo.InvariantCulture);
        var area = decimal.Parse(Config.SetupOfficeArea2, CultureInfo.InvariantCulture);

        var officesPage = new OfficesPage(Fixture.Page);
        await officesPage.OpenAsync();

        if (await officesPage.IsNameInGridAsync(name))
            Assert.Pass("TestOfficeSQFT already exists.");

        var addOfficePage = await officesPage.ClickAddOfficeBtnAsync();
        var project = await addOfficePage.SelectProjectAsync(Config.SetupProjectName1);
        await addOfficePage.FillNameAsync(name);
        await addOfficePage.FillAddressLine1Async(Config.SetupAddressLine1);
        await addOfficePage.FillAddressLine2Async(Config.SetupAddressLine2);
        await addOfficePage.FillCityAsync(Config.SetupCity);
        await addOfficePage.FillStateAsync(Config.SetupState);
        await addOfficePage.FillPostalCodeAsync(Config.SetupPostalCode);
        await addOfficePage.SelectCountryAsync(Config.SetupCountry);
        await addOfficePage.FillStartDateAsync(startDate);
        await addOfficePage.FillEndDateAsync(endDate);
        await addOfficePage.FillAreaAsync(Config.SetupOfficeArea2);
        await addOfficePage.ClickEmissionsTabAsync();
        await addOfficePage.TurnCalculateByFootageOnAsync();
        await addOfficePage.SelectEmissionTypeAsync(Config.SetupCode4, Config.SetupEmissionTypeName4);
        officesPage = await addOfficePage.CreateOfficeAsync();

        await officesPage.SearchAsync(name);
        var actual = await officesPage.GetAllGridRecordsAsync();
        actual.Should().ContainSingle();
        actual[0].Should().Be(new OfficeGridRecord(
            project,
            name,
            "Office",
            $"{Config.SetupAddressLine1}, {Config.SetupAddressLine2}, {Config.SetupCity}, {Config.SetupState} {Config.SetupPostalCode}, {Config.SetupCountry}",
            startDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
            endDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
            decimal.Round(area, 2, MidpointRounding.AwayFromZero).ToString("#,##0.##", CultureInfo.GetCultureInfo("en-US"))));
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T23_Setup_CreateTestJobsiteTrailerBills()
    {
        const string name = Config.SetupJobsiteTrailerName1;
        var startDate = DateTime.ParseExact(Config.SetupJobsiteTrailerStartDate1, "MM/dd/yyyy", CultureInfo.InvariantCulture);
        var endDate = DateTime.ParseExact(Config.SetupJobsiteTrailerEndDate1, "MM/dd/yyyy", CultureInfo.InvariantCulture);
        var area = decimal.Parse(Config.SetupJobsiteTrailerArea1, CultureInfo.InvariantCulture);

        var officesPage = new OfficesPage(Fixture.Page);
        await officesPage.OpenAsync();

        if (await officesPage.IsNameInGridAsync(name))
            Assert.Pass("TestJobsiteTrailerBills already exists.");

        var addJobsiteTrailerPage = await officesPage.ClickAddJobsiteTrailerBtnAsync();
        var project = await addJobsiteTrailerPage.SelectProjectAsync(Config.SetupProjectName1);
        await addJobsiteTrailerPage.FillNameAsync(name);
        await addJobsiteTrailerPage.FillAddressLine1Async(Config.SetupAddressLine1);
        await addJobsiteTrailerPage.FillAddressLine2Async(Config.SetupAddressLine2);
        await addJobsiteTrailerPage.FillCityAsync(Config.SetupCity);
        await addJobsiteTrailerPage.FillStateAsync(Config.SetupState);
        await addJobsiteTrailerPage.FillPostalCodeAsync(Config.SetupPostalCode);
        await addJobsiteTrailerPage.SelectCountryAsync(Config.SetupCountry);
        await addJobsiteTrailerPage.FillStartDateAsync(startDate);
        await addJobsiteTrailerPage.FillEndDateAsync(endDate);
        await addJobsiteTrailerPage.FillAreaAsync(Config.SetupJobsiteTrailerArea1);
        officesPage = await addJobsiteTrailerPage.CreateJobsiteTrailerAsync();

        await officesPage.SearchAsync(name);
        var actual = await officesPage.GetAllGridRecordsAsync();
        actual.Should().ContainSingle();
        actual[0].Should().Be(new OfficeGridRecord(
            project,
            name,
            "Jobsite trailer",
            $"{Config.SetupAddressLine1}, {Config.SetupAddressLine2}, {Config.SetupCity}, {Config.SetupState} {Config.SetupPostalCode}, {Config.SetupCountry}",
            startDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
            endDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
            decimal.Round(area, 2, MidpointRounding.AwayFromZero).ToString("#,##0.##", CultureInfo.GetCultureInfo("en-US"))));
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T24_Setup_CreateTestJobsiteTrailerSQFT()
    {
        const string name = Config.SetupJobsiteTrailerName2;
        var startDate = DateTime.ParseExact(Config.SetupJobsiteTrailerStartDate2, "MM/dd/yyyy", CultureInfo.InvariantCulture);
        var endDate = DateTime.ParseExact(Config.SetupJobsiteTrailerEndDate2, "MM/dd/yyyy", CultureInfo.InvariantCulture);
        var area = decimal.Parse(Config.SetupJobsiteTrailerArea2, CultureInfo.InvariantCulture);

        var officesPage = new OfficesPage(Fixture.Page);
        await officesPage.OpenAsync();

        if (await officesPage.IsNameInGridAsync(name))
            Assert.Pass("TestJobsiteTrailerSQFT already exists.");

        var addJobsiteTrailerPage = await officesPage.ClickAddJobsiteTrailerBtnAsync();
        var project = await addJobsiteTrailerPage.SelectProjectAsync(Config.SetupProjectName1);
        await addJobsiteTrailerPage.FillNameAsync(name);
        await addJobsiteTrailerPage.FillAddressLine1Async(Config.SetupAddressLine1);
        await addJobsiteTrailerPage.FillAddressLine2Async(Config.SetupAddressLine2);
        await addJobsiteTrailerPage.FillCityAsync(Config.SetupCity);
        await addJobsiteTrailerPage.FillStateAsync(Config.SetupState);
        await addJobsiteTrailerPage.FillPostalCodeAsync(Config.SetupPostalCode);
        await addJobsiteTrailerPage.SelectCountryAsync(Config.SetupCountry);
        await addJobsiteTrailerPage.FillStartDateAsync(startDate);
        await addJobsiteTrailerPage.FillEndDateAsync(endDate);
        await addJobsiteTrailerPage.FillAreaAsync(Config.SetupJobsiteTrailerArea2);
        await addJobsiteTrailerPage.ClickEmissionsTabAsync();
        await addJobsiteTrailerPage.TurnCalculateByFootageOnAsync();
        await addJobsiteTrailerPage.SelectEmissionTypeAsync(Config.SetupCode4, Config.SetupEmissionTypeName4);
        officesPage = await addJobsiteTrailerPage.CreateJobsiteTrailerAsync();

        await officesPage.SearchAsync(name);
        var actual = await officesPage.GetAllGridRecordsAsync();
        actual.Should().ContainSingle();
        actual[0].Should().Be(new OfficeGridRecord(
            project,
            name,
            "Jobsite trailer",
            $"{Config.SetupAddressLine1}, {Config.SetupAddressLine2}, {Config.SetupCity}, {Config.SetupState} {Config.SetupPostalCode}, {Config.SetupCountry}",
            startDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
            endDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
            decimal.Round(area, 2, MidpointRounding.AwayFromZero).ToString("#,##0.##", CultureInfo.GetCultureInfo("en-US"))));
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T25_Setup_ImportWaste()
    {
        const string fileName = "Republic_correct_06_2022.xlsx";
        const string monthValue = "2022-06";
        const string monthDisplay = "June 2022";
        const string ticketNumber1 = "test101";
        const string ticketNumber2 = "test102";

        var wastePage = new WasteReportPage(Fixture.Page);
        await wastePage.OpenAsync();
        await wastePage.SetMonthAsync(monthValue);
        (await wastePage.GetMonthFieldDisplayValueAsync()).Should().Be(monthDisplay);

        if (HasWasteTickets(await wastePage.GetGridRowsAsync(), ticketNumber1, ticketNumber2))
            Assert.Pass("Waste records already exist.");

        var importPage = await wastePage.ClickImportBtnAsync();
        await importPage.UploadFileAsync(fileName);
        await importPage.ClickImportBtnAsync();
        (await importPage.IsPreviewTableVisibleAsync()).Should().BeTrue();
        wastePage = await importPage.ClickSaveWasteBtnAsync();

        await wastePage.OpenAsync();
        await wastePage.SetMonthAsync(monthValue);
        (await wastePage.GetMonthFieldDisplayValueAsync()).Should().Be(monthDisplay);

        var ticketNumbers = (await wastePage.GetGridRowsAsync()).Select(row => row.TicketNumber).ToList();
        ticketNumbers.Should().Contain(ticketNumber1);
        ticketNumbers.Should().Contain(ticketNumber2);
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T26_Setup_CreateEmissionType5()
    {
        const string code = Config.SetupCode5;
        const string displayName = Config.SetupEmissionTypeName5;

        var emissionTypesPage = new EmissionTypesPage(Fixture.Page);
        await emissionTypesPage.OpenAsync();

        if (await emissionTypesPage.IsCodeInGridAsync(code))
            Assert.Pass("Emission type 5 already exists.");

        var addEmissionTypePage = await emissionTypesPage.ClickAddEmissionTypeBtnAsync();
        await addEmissionTypePage.FillCodeAsync(code);
        await addEmissionTypePage.FillDisplayNameAsync(displayName);
        await addEmissionTypePage.SelectDefaultUnitByCodeAsync(Config.SetupDefaultUnitCodeMiles);
        await addEmissionTypePage.SelectDefaultEmissionCategoryAsync(Config.SetupDefaultEmissionCategory2);
        emissionTypesPage = await addEmissionTypePage.CreateEmissionTypeAsync();

        (await emissionTypesPage.IsCodeInGridAsync(code)).Should().BeTrue();
    }

    [Explicit("Manual setup test. Run before the test suite.")]
    [Test]
    public async Task T27_Setup_CreateVehicle()
    {
        const string type = "Truck";
        const string tag = Config.SetupVehicleTag;
        const string description = Config.SetupInvoiceLineDescription1;
        const string fuelType = "Diesel";
        const string emissionType = Config.SetupEmissionTypeName5;
        const string project = Config.SetupProjectName1;
        var startDate = new DateTime(2000, 1, 1);
        var endDate = new DateTime(2020, 12, 31);
        const string assignment = "John Doe";
        const decimal miles = 100000m;

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        await fleetPage.SearchAsync(tag);
        if ((await fleetPage.GetCurrentPageGridRowsAsync())
            .Any(row => row.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase)))
            Assert.Pass("Vehicle already exists.");

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.SelectTypeAsync(type);
        await addVehiclePage.FillTagAsync(tag);
        await addVehiclePage.FillDescriptionAsync(description);
        await addVehiclePage.SelectFuelTypeAsync(fuelType);
        await addVehiclePage.SelectEmissionTypeAsync(emissionType);
        var selectedProject = await addVehiclePage.SelectProjectAsync(project);
        await addVehiclePage.FillStartDateAsync(startDate);
        await addVehiclePage.FillEndDateAsync(endDate);
        await addVehiclePage.FillMileageAsync(miles.ToString(CultureInfo.InvariantCulture));
        await addVehiclePage.FillAssignmentAsync(assignment);

        fleetPage = await addVehiclePage.SaveVehicleAsync();
        await fleetPage.SearchAsync(tag);
        var row = (await fleetPage.GetCurrentPageGridRowsAsync())
            .Single(gridRow => gridRow.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase));

        row.Type.Should().Be(type);
        row.Description.Should().Be(description);
        row.FuelType.Should().Be(fuelType);
        row.EmissionType.Should().Be(emissionType);
        row.LatestProject.Should().Be(selectedProject);
        row.LatestMiles.Should().Be(miles.ToString("#,##0", CultureInfo.GetCultureInfo("en-US")));
        row.LatestAssignment.Should().Be(assignment);
    }

    private static bool HasAutotestTelemetry(
        IReadOnlyList<TelemetryGridRow> rows,
        string equipmentType1,
        string equipmentType2) =>
        rows.Any(row => row.EquipmentType == equipmentType1)
        && rows.Any(row => row.EquipmentType == equipmentType2);

    private static bool HasWasteTickets(
        IReadOnlyList<WasteReportGridRow> rows,
        string ticketNumber1,
        string ticketNumber2) =>
        rows.Any(row => row.TicketNumber == ticketNumber1)
        && rows.Any(row => row.TicketNumber == ticketNumber2);
}
