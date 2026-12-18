using System.Globalization;
using EquipAI.Pages;
using EquipAI.Utils;
using FluentAssertions;

namespace EquipAI.Tests;

public class EditVehicleTests : BaseTest
{
    [Test]
    public async Task T01_EditVehicle_DefaultView()
    {
        const string expectedTitle = "Edit Vehicle";
        var expectedSubtitle = $"Tag {Config.SetupVehicleTag}";

        var editVehiclePage = await OpenEditSetupVehicleAsync();

        (await editVehiclePage.GetTitleAsync()).Should().Be(expectedTitle);
        (await editVehiclePage.GetSubtitleAsync()).Should().Be(expectedSubtitle);
        (await editVehiclePage.IsBackBtnVisibleAsync()).Should().BeTrue();
        (await editVehiclePage.IsDeleteBtnVisibleAsync()).Should().BeTrue();
        (await editVehiclePage.IsCancelBtnVisibleAsync()).Should().BeTrue();
        (await editVehiclePage.IsSaveBtnVisibleAsync()).Should().BeTrue();
        (await editVehiclePage.IsTagInputVisibleAsync()).Should().BeTrue();
        (await editVehiclePage.IsDescriptionInputVisibleAsync()).Should().BeTrue();
        (await editVehiclePage.GetSelectedTypeAsync()).Should().Be("Truck");
        (await editVehiclePage.GetTagAsync()).Should().Be(Config.SetupVehicleTag);
        (await editVehiclePage.GetDescriptionAsync()).Should().Be(Config.SetupInvoiceLineDescription1);
        (await editVehiclePage.GetSelectedFuelTypeAsync()).Should().Be("Diesel");
        (await editVehiclePage.GetSelectedEmissionTypeAsync()).Should().Be(Config.SetupEmissionTypeName5);
        (await editVehiclePage.GetSelectedProjectAsync()).Should().EndWith(Config.SetupProjectName1);
        (await editVehiclePage.GetStartDateAsync()).Should().Be("01/01/2000");
        (await editVehiclePage.GetEndDateAsync()).Should().Be("12/31/2020");
        (await editVehiclePage.GetMileageAsync()).Should().Be("100000");
        (await editVehiclePage.GetAssignmentAsync()).Should().Be("John Doe");
    }

    [Test]
    public async Task T02_EditVehicle_ClickBack()
    {
        var editVehiclePage = await OpenEditSetupVehicleAsync();
        var fleetPage = await editVehiclePage.ClickBackBtnAsync();

        (await fleetPage.GetTitleAsync()).Should().Be("Fleet");
    }

    [Test]
    public async Task T03_EditVehicle_ClickCancel()
    {
        var changedTag = GenerateRandomAlphanumericString(12);

        try
        {
            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.FillTagAsync(changedTag);
            var fleetPage = await editVehiclePage.ClickCancelBtnAsync();

            (await fleetPage.GetTitleAsync()).Should().Be("Fleet");
            (await fleetPage.IsTagInGridAsync(Config.SetupVehicleTag)).Should().BeTrue();
            (await fleetPage.IsTagInGridAsync(changedTag)).Should().BeFalse();
        }
        finally
        {
            await RestoreSetupVehicleAsync(changedTag);
        }
    }

    [Test]
    public async Task T04_EditVehicle_EmptyFields()
    {
        const string expectedTagError = "Tag is required.";
        const string expectedDescriptionError = "Description is required.";
        const string expectedStartDateError = "Start date is required.";
        const string expectedEndDateError = "End date is required.";
        const string expectedMileageError = "Mileage is required.";
        const string expectedAssignmentError = "Assignment is required.";
        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.ClearTagAsync();
            await editVehiclePage.ClearDescriptionAsync();
            await editVehiclePage.ClearStartDateAsync();
            await editVehiclePage.ClearEndDateAsync();
            await editVehiclePage.ClearMileageAsync();
            await editVehiclePage.ClearAssignmentAsync();
            await editVehiclePage.ClickSaveBtnAsync();

            (await editVehiclePage.GetTagErrorAsync()).Should().Be(expectedTagError);
            (await editVehiclePage.GetDescriptionErrorAsync()).Should().Be(expectedDescriptionError);
            (await editVehiclePage.GetStartDateErrorAsync()).Should().Be(expectedStartDateError);
            (await editVehiclePage.GetEndDateErrorAsync()).Should().Be(expectedEndDateError);
            (await editVehiclePage.GetMileageErrorAsync()).Should().Be(expectedMileageError);
            (await editVehiclePage.GetAssignmentErrorAsync()).Should().Be(expectedAssignmentError);
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    [Test]
    public async Task T05_EditVehicle_TagTooLong()
    {
        const string expectedTagError = "Tag must be at most 32 characters.";
        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.FillTagAsync(GenerateRandomAlphanumericString(33));
            await editVehiclePage.ClickSaveBtnAsync();

            (await editVehiclePage.GetTagErrorAsync()).Should().Be(expectedTagError);
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    [Test]
    public async Task T06_EditVehicle_DescriptionTooLong()
    {
        const string expectedDescriptionError = "Description must be at most 256 characters.";
        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.FillDescriptionAsync(GenerateRandomAlphanumericString(257));
            await editVehiclePage.ClickSaveBtnAsync();

            (await editVehiclePage.GetDescriptionErrorAsync()).Should().Be(expectedDescriptionError);
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    [Test]
    public async Task T07_EditVehicle_InvalidStartDate()
    {
        const string expectedStartDateError = "Start date is required.";
        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.FillInvalidStartDateAsync("40/32/3000");
            await editVehiclePage.ClickSaveBtnAsync();

            (await editVehiclePage.GetStartDateErrorAsync()).Should().Be(expectedStartDateError);
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    [Test]
    public async Task T08_EditVehicle_InvalidEndDate()
    {
        const string expectedEndDateError = "End date is required.";
        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.FillInvalidEndDateAsync("40/32/3000");
            await editVehiclePage.ClickSaveBtnAsync();

            (await editVehiclePage.GetEndDateErrorAsync()).Should().Be(expectedEndDateError);
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    [Test]
    public async Task T09_EditVehicle_IncorrectEndDate()
    {
        const string expectedEndDateError = "End date must not be before the start date.";
        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.FillStartDateAsync(new DateTime(2020, 2, 2));
            await editVehiclePage.FillEndDateAsync(new DateTime(2020, 1, 1));
            await editVehiclePage.ClickSaveBtnAsync();

            (await editVehiclePage.GetEndDateErrorAsync()).Should().Be(expectedEndDateError);
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    [Test]
    public async Task T10_EditVehicle_InvalidMileage()
    {
        const string expectedMileageError = "Mileage is required.";
        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.ClearMileageAsync();
            await editVehiclePage.FillMileageAsync("m");
            await editVehiclePage.ClickSaveBtnAsync();

            (await editVehiclePage.GetMileageErrorAsync()).Should().Be(expectedMileageError);
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    [Test]
    public async Task T11_EditVehicle_AssignmentTooLong()
    {
        const string expectedAssignmentError = "Assignment must be at most 256 characters.";
        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.FillAssignmentAsync(GenerateRandomAlphanumericString(257));
            await editVehiclePage.ClickSaveBtnAsync();

            (await editVehiclePage.GetAssignmentErrorAsync()).Should().Be(expectedAssignmentError);
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    [Test]
    public async Task T12_EditVehicle_CorrectData()
    {
        const string editedTag = "EDIT-DONT-Delete-TAG";
        const string editedDescription = "EDIT-DONT-DELETE-Description";
        const string editedAssignment = "Jane Roe";
        const string secondAssignment = "John Smith";
        const decimal editedMiles = 2500m;
        const decimal secondMiles = 3000m;
        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var emissionTypes = await SqlHelper.GetMilesEmissionTypeDisplayNamesAsync();
            var editedEmissionType = emissionTypes.First(name =>
                !name.Equals(Config.SetupEmissionTypeName5, StringComparison.Ordinal));

            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.SelectTypeAsync("SUV");
            await editVehiclePage.FillTagAsync(editedTag);
            await editVehiclePage.FillDescriptionAsync(editedDescription);
            await editVehiclePage.SelectFuelTypeAsync("Gasoline");
            await editVehiclePage.SelectEmissionTypeAsync(editedEmissionType);
            var editedProject = await editVehiclePage.SelectProjectAsync(Config.DefaultEnterpriseProjectName);
            await editVehiclePage.FillStartDateAsync(new DateTime(2021, 2, 2));
            await editVehiclePage.FillEndDateAsync(new DateTime(2022, 3, 3));
            await editVehiclePage.FillMileageAsync(editedMiles.ToString(CultureInfo.InvariantCulture));
            await editVehiclePage.FillAssignmentAsync(editedAssignment);

            await editVehiclePage.ClickAddRowBtnAsync();
            var secondProject = await editVehiclePage.SelectProjectAsync(Config.SetupProjectName1, 1);
            await editVehiclePage.FillStartDateAsync(new DateTime(2023, 4, 4), 1);
            await editVehiclePage.FillEndDateAsync(new DateTime(2023, 5, 5), 1);
            await editVehiclePage.FillMileageAsync(secondMiles.ToString(CultureInfo.InvariantCulture), 1);
            await editVehiclePage.FillAssignmentAsync(secondAssignment, 1);

            await editVehiclePage.SaveChangesAsync();

            var fleetPage = new FleetPage(Fixture.Page);
            await fleetPage.OpenAsync();
            (await fleetPage.IsTagInGridAsync(Config.SetupVehicleTag)).Should().BeFalse();
            editVehiclePage = await fleetPage.ClickEditBtnAsync(editedTag);

            (await editVehiclePage.GetSelectedTypeAsync()).Should().Be("SUV");
            (await editVehiclePage.GetTagAsync()).Should().Be(editedTag);
            (await editVehiclePage.GetDescriptionAsync()).Should().Be(editedDescription);
            (await editVehiclePage.GetSelectedFuelTypeAsync()).Should().Be("Gasoline");
            (await editVehiclePage.GetSelectedEmissionTypeAsync()).Should().Be(editedEmissionType);
            (await editVehiclePage.GetSelectedProjectAsync()).Should().Be(editedProject);
            (await editVehiclePage.GetStartDateAsync()).Should().Be("02/02/2021");
            (await editVehiclePage.GetEndDateAsync()).Should().Be("03/03/2022");
            (await editVehiclePage.GetMileageAsync()).Should().Be(editedMiles.ToString(CultureInfo.InvariantCulture));
            (await editVehiclePage.GetAssignmentAsync()).Should().Be(editedAssignment);
            (await editVehiclePage.GetLineCountAsync()).Should().Be(2);
            (await editVehiclePage.GetSelectedProjectAsync(1)).Should().Be(secondProject);
            (await editVehiclePage.GetStartDateAsync(1)).Should().Be("04/04/2023");
            (await editVehiclePage.GetEndDateAsync(1)).Should().Be("05/05/2023");
            (await editVehiclePage.GetMileageAsync(1)).Should().Be(secondMiles.ToString(CultureInfo.InvariantCulture));
            (await editVehiclePage.GetAssignmentAsync(1)).Should().Be(secondAssignment);
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    [Test]
    public async Task T13_EditVehicle_ClickDelete()
    {
        const string expectedTitle = "Delete vehicle";
        var expectedMessage = $"Delete vehicle {Config.SetupVehicleTag}? Its line items and their emissions are removed too.";
        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var editVehiclePage = await OpenEditSetupVehicleAsync();
            await editVehiclePage.ClickDeleteBtnAsync();

            (await editVehiclePage.IsDeleteDialogVisibleAsync()).Should().BeTrue();
            (await editVehiclePage.GetDeleteDialogTitleAsync()).Should().Be(expectedTitle);
            (await editVehiclePage.GetDeleteDialogMessageAsync()).Should().Be(expectedMessage);
            (await editVehiclePage.IsDeleteDialogCancelBtnVisibleAsync()).Should().BeTrue();
            (await editVehiclePage.IsDeleteDialogConfirmBtnVisibleAsync()).Should().BeTrue();

            await editVehiclePage.ClickDeleteDialogCancelBtnAsync();
            (await editVehiclePage.IsDeleteDialogVisibleAsync()).Should().BeFalse();
            (await editVehiclePage.GetTitleAsync()).Should().Be("Edit Vehicle");
            (await editVehiclePage.GetTagAsync()).Should().Be(Config.SetupVehicleTag);

            await editVehiclePage.ClickDeleteBtnAsync();
            await editVehiclePage.ClickDeleteDialogConfirmBtnAsync();
            (await editVehiclePage.IsDeleteDialogVisibleAsync()).Should().BeFalse();

            var fleetPage = new FleetPage(Fixture.Page);
            await fleetPage.OpenAsync();
            (await fleetPage.IsTagInGridAsync(Config.SetupVehicleTag)).Should().BeFalse();
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    [Test]
    public async Task T14_EditVehicle_AddRemoveRow()
    {
        var editVehiclePage = await OpenEditSetupVehicleAsync();

        (await editVehiclePage.GetLineCountAsync()).Should().Be(1);
        (await editVehiclePage.GetMileageAsync()).Should().Be("100000");
        (await editVehiclePage.GetAssignmentAsync()).Should().Be("John Doe");

        await editVehiclePage.ClickAddRowBtnAsync();

        (await editVehiclePage.GetLineCountAsync()).Should().Be(2);

        await editVehiclePage.ClickRemoveRowBtnAsync(2);

        (await editVehiclePage.GetLineCountAsync()).Should().Be(1);
        (await editVehiclePage.GetMileageAsync()).Should().Be("100000");
        (await editVehiclePage.GetAssignmentAsync()).Should().Be("John Doe");
        (await editVehiclePage.GetTagAsync()).Should().Be(Config.SetupVehicleTag);

        var fleetPage = await editVehiclePage.ClickCancelBtnAsync();
        editVehiclePage = await fleetPage.ClickEditBtnAsync(Config.SetupVehicleTag);

        (await editVehiclePage.GetLineCountAsync()).Should().Be(1);
        (await editVehiclePage.GetMileageAsync()).Should().Be("100000");
        (await editVehiclePage.GetAssignmentAsync()).Should().Be("John Doe");
        (await editVehiclePage.GetTagAsync()).Should().Be(Config.SetupVehicleTag);
    }

    private async Task<EditVehiclePage> OpenEditSetupVehicleAsync()
    {
        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        return await fleetPage.ClickEditBtnAsync(Config.SetupVehicleTag);
    }

    private async Task RestoreSetupVehicleAsync(string? editedTag = null)
    {
        if (!string.IsNullOrWhiteSpace(editedTag)
            && !editedTag.Equals(Config.SetupVehicleTag, StringComparison.OrdinalIgnoreCase))
            await SqlHelper.DeleteVehicleByTagAsync(editedTag);

        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        if (await fleetPage.IsTagInGridAsync(Config.SetupVehicleTag))
            return;

        var addVehiclePage = new AddVehiclePage(Fixture.Page);
        await addVehiclePage.OpenAsync();
        await addVehiclePage.SelectTypeAsync("Truck");
        await addVehiclePage.FillTagAsync(Config.SetupVehicleTag);
        await addVehiclePage.FillDescriptionAsync(Config.SetupInvoiceLineDescription1);
        await addVehiclePage.SelectFuelTypeAsync("Diesel");
        await addVehiclePage.SelectEmissionTypeAsync(Config.SetupEmissionTypeName5);
        await addVehiclePage.SelectProjectAsync(Config.SetupProjectName1);
        await addVehiclePage.FillStartDateAsync(new DateTime(2000, 1, 1));
        await addVehiclePage.FillEndDateAsync(new DateTime(2020, 12, 31));
        await addVehiclePage.FillMileageAsync("100000");
        await addVehiclePage.FillAssignmentAsync("John Doe");
        await addVehiclePage.SaveVehicleAsync();
    }
}
