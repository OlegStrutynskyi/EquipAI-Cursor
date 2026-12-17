using System.Globalization;
using EquipAI.Pages;
using EquipAI.Utils;
using FluentAssertions;

namespace EquipAI.Tests;

public class AddVehicleTests : BaseTest
{
    [Test]
    public async Task T01_AddVehicle_DefaultView()
    {
        const string expectedTitle = "Add Vehicle";

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();

        (await addVehiclePage.GetTitleAsync()).Should().Be(expectedTitle);
        (await addVehiclePage.IsBackBtnVisibleAsync()).Should().BeTrue();
        (await addVehiclePage.IsHeaderSectionVisibleAsync()).Should().BeTrue();
        (await addVehiclePage.IsLineItemsSectionVisibleAsync()).Should().BeTrue();
        (await addVehiclePage.IsTagInputVisibleAsync()).Should().BeTrue();
        (await addVehiclePage.IsDescriptionInputVisibleAsync()).Should().BeTrue();
        (await addVehiclePage.IsMileageInputVisibleAsync()).Should().BeTrue();
        (await addVehiclePage.IsAssignmentInputVisibleAsync()).Should().BeTrue();
        (await addVehiclePage.IsCancelBtnVisibleAsync()).Should().BeTrue();
        (await addVehiclePage.IsCreateVehicleBtnVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task T02_AddVehicle_ClickBack()
    {
        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        var fleetPage = await addVehiclePage.ClickBackBtnAsync();

        (await fleetPage.GetTitleAsync()).Should().Be("Fleet");
    }

    [Test]
    public async Task T03_AddVehicle_ClickCancel()
    {
        var tag = GenerateRandomAlphanumericString(12);

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.FillTagAsync(tag);
        var fleetPage = await addVehiclePage.ClickCancelBtnAsync();

        (await fleetPage.GetTitleAsync()).Should().Be("Fleet");
        await fleetPage.SearchAsync(tag);
        (await fleetPage.GetGridEmptyMessageAsync()).Should().Be("No vehicles match your search.");
    }

    [Test]
    public async Task T04_AddVehicle_EmptyFields()
    {
        const string expectedTypeError = "Type is required.";
        const string expectedTagError = "Tag is required.";
        const string expectedDescriptionError = "Description is required.";
        const string expectedFuelTypeError = "Fuel type is required.";
        const string expectedEmissionTypeError = "Emission type is required.";
        const string expectedStartDateError = "Start date is required.";
        const string expectedEndDateError = "End date is required.";
        const string expectedMileageError = "Mileage is required.";
        const string expectedAssignmentError = "Assignment is required.";

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.ClickCreateVehicleBtnAsync();

        (await addVehiclePage.GetTypeErrorAsync()).Should().Be(expectedTypeError);
        (await addVehiclePage.GetTagErrorAsync()).Should().Be(expectedTagError);
        (await addVehiclePage.GetDescriptionErrorAsync()).Should().Be(expectedDescriptionError);
        (await addVehiclePage.GetFuelTypeErrorAsync()).Should().Be(expectedFuelTypeError);
        (await addVehiclePage.GetEmissionTypeErrorAsync()).Should().Be(expectedEmissionTypeError);
        (await addVehiclePage.GetStartDateErrorAsync()).Should().Be(expectedStartDateError);
        (await addVehiclePage.GetEndDateErrorAsync()).Should().Be(expectedEndDateError);
        (await addVehiclePage.GetMileageErrorAsync()).Should().Be(expectedMileageError);
        (await addVehiclePage.GetAssignmentErrorAsync()).Should().Be(expectedAssignmentError);
    }

    [Test]
    public async Task T05_AddVehicle_TypeDropdown()
    {
        var expectedOptions = new[] { "Truck", "SUV", "Heavy Machinery", "Other" };

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();

        var options = await addVehiclePage.GetTypeOptionsAsync();
        options.Should().Equal(expectedOptions);
    }

    [Test]
    public async Task T06_AddVehicle_TagTooLong()
    {
        const string expectedTagError = "Tag must be at most 32 characters.";

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.FillTagAsync(GenerateRandomAlphanumericString(33));
        await addVehiclePage.ClickCreateVehicleBtnAsync();

        (await addVehiclePage.GetTagErrorAsync()).Should().Be(expectedTagError);
    }

    [Test]
    public async Task T07_AddVehicle_DescriptionTooLong()
    {
        const string expectedDescriptionError = "Description must be at most 256 characters.";

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.FillDescriptionAsync(GenerateRandomAlphanumericString(257));
        await addVehiclePage.ClickCreateVehicleBtnAsync();

        (await addVehiclePage.GetDescriptionErrorAsync()).Should().Be(expectedDescriptionError);
    }

    [Test]
    public async Task T08_AddVehicle_FuelTypeDropdown()
    {
        var expectedOptions = new[] { "Gasoline", "Diesel", "Propane" };

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();

        var options = await addVehiclePage.GetFuelTypeOptionsAsync();
        options.Should().Equal(expectedOptions);
    }

    [Test]
    public async Task T09_AddVehicle_EmissionTypeDropdown()
    {
        var expectedOptions = await SqlHelper.GetMilesEmissionTypeDisplayNamesAsync();

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();

        var options = await addVehiclePage.GetEmissionTypeOptionsAsync();
        options.Should().BeEquivalentTo(expectedOptions);
    }

    [Test]
    public async Task T10_AddVehicle_ProjectDropdown()
    {
        var expectedOptions = await SqlHelper.GetActiveProjectDropdownOptionsAsync();

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();

        (await addVehiclePage.GetSelectedProjectAsync()).Should().Be("000000 — Haskell");
        var options = await addVehiclePage.GetProjectOptionsAsync();
        options.Should().BeEquivalentTo(expectedOptions);
    }

    [Test]
    public async Task T11_AddVehicle_InvalidStartDate()
    {
        const string expectedStartDateError = "Start date is required.";

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.FillInvalidStartDateAsync("40/32/3000");
        await addVehiclePage.ClickCreateVehicleBtnAsync();

        (await addVehiclePage.GetStartDateErrorAsync()).Should().Be(expectedStartDateError);
    }

    [Test]
    public async Task T12_AddVehicle_InvalidEndDate()
    {
        const string expectedEndDateError = "End date is required.";

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.FillInvalidEndDateAsync("40/32/3000");
        await addVehiclePage.ClickCreateVehicleBtnAsync();

        (await addVehiclePage.GetEndDateErrorAsync()).Should().Be(expectedEndDateError);
    }

    [Test]
    public async Task T13_AddVehicle_IncorrectEndDate()
    {
        const string expectedEndDateError = "End date must not be before the start date.";

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.FillStartDateAsync(new DateTime(2020, 2, 2));
        await addVehiclePage.FillEndDateAsync(new DateTime(2020, 1, 1));
        await addVehiclePage.ClickCreateVehicleBtnAsync();

        (await addVehiclePage.GetEndDateErrorAsync()).Should().Be(expectedEndDateError);
    }

    [Test]
    public async Task T14_AddVehicle_InvalidMileage()
    {
        const string expectedMileageError = "Mileage is required.";

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.FillMileageAsync("m");
        await addVehiclePage.ClickCreateVehicleBtnAsync();

        (await addVehiclePage.GetMileageErrorAsync()).Should().Be(expectedMileageError);
    }

    [Test]
    public async Task T15_AddVehicle_AssignmentTooLong()
    {
        const string expectedAssignmentError = "Assignment must be at most 256 characters.";

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.FillAssignmentAsync(GenerateRandomAlphanumericString(257));
        await addVehiclePage.ClickCreateVehicleBtnAsync();

        (await addVehiclePage.GetAssignmentErrorAsync()).Should().Be(expectedAssignmentError);
    }

    [Test]
    public async Task T16_AddVehicle_AddRemoveRow()
    {
        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();

        (await addVehiclePage.GetLineCountAsync()).Should().Be(1);

        await addVehiclePage.ClickAddRowBtnAsync();

        (await addVehiclePage.GetLineCountAsync()).Should().Be(2);
        (await addVehiclePage.IsRemoveRowDisabledAsync(1)).Should().BeFalse();
        (await addVehiclePage.IsRemoveRowDisabledAsync(2)).Should().BeFalse();

        await addVehiclePage.ClickRemoveRowBtnAsync(2);

        (await addVehiclePage.GetLineCountAsync()).Should().Be(1);
    }

    [Test]
    public async Task T17_AddVehicle_CorrectData()
    {
        var tag = GenerateRandomAlphanumericString(16);
        const string type = "Truck";
        const string description = "Ford F-150";
        const string fuelType = "Diesel";
        const string assignment = "Jane Doe";
        const decimal miles = 1500m;

        try
        {
            var emissionTypes = await SqlHelper.GetMilesEmissionTypeDisplayNamesAsync();
            emissionTypes.Should().NotBeEmpty();
            var emissionType = emissionTypes[0];

            var addVehiclePage = new AddVehiclePage(Fixture.Page);
            await addVehiclePage.OpenAsync();
            await addVehiclePage.SelectTypeAsync(type);
            await addVehiclePage.FillTagAsync(tag);
            await addVehiclePage.FillDescriptionAsync(description);
            await addVehiclePage.SelectFuelTypeAsync(fuelType);
            await addVehiclePage.SelectEmissionTypeAsync(emissionType);
            var project = await addVehiclePage.SelectProjectAsync(Config.SetupProjectName1);
            await addVehiclePage.FillStartDateAsync(new DateTime(2020, 2, 2));
            await addVehiclePage.FillEndDateAsync(new DateTime(2020, 3, 3));
            await addVehiclePage.FillMileageAsync(miles.ToString(CultureInfo.InvariantCulture));
            await addVehiclePage.FillAssignmentAsync(assignment);

            var fleetPage = await addVehiclePage.SaveVehicleAsync();
            await fleetPage.SearchAsync(tag);
            var row = (await fleetPage.GetCurrentPageGridRowsAsync())
                .Single(gridRow => gridRow.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase));

            row.Type.Should().Be(type);
            row.Description.Should().Be(description);
            row.FuelType.Should().Be(fuelType);
            row.EmissionType.Should().Be(emissionType);
            row.LatestProject.Should().Be(project);
            row.LatestMiles.Should().Be(miles.ToString("#,##0", CultureInfo.GetCultureInfo("en-US")));
            row.LatestAssignment.Should().Be(assignment);
        }
        finally
        {
            await SqlHelper.DeleteVehicleByTagAsync(tag);
        }
    }

    [Test]
    public async Task T18_AddVehicle_ExistingTag()
    {
        const string expectedAlertMessage = "Another vehicle already has this tag.";
        const string description = "Ford F-150";
        const string assignment = "Jane Doe";

        var emissionTypes = await SqlHelper.GetMilesEmissionTypeDisplayNamesAsync();
        emissionTypes.Should().NotBeEmpty();

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.SelectTypeAsync("Truck");
        await addVehiclePage.FillTagAsync(Config.SetupVehicleTag);
        await addVehiclePage.FillDescriptionAsync(description);
        await addVehiclePage.SelectFuelTypeAsync("Diesel");
        await addVehiclePage.SelectEmissionTypeAsync(emissionTypes[0]);
        await addVehiclePage.SelectProjectAsync(Config.SetupProjectName1);
        await addVehiclePage.FillStartDateAsync(new DateTime(2020, 2, 2));
        await addVehiclePage.FillEndDateAsync(new DateTime(2020, 3, 3));
        await addVehiclePage.FillMileageAsync("1500");
        await addVehiclePage.FillAssignmentAsync(assignment);

        (await addVehiclePage.CreateVehicleAndGetAlertAsync()).Should().Be(expectedAlertMessage);
    }
}
