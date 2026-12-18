using System.Globalization;
using EquipAI.Pages;
using EquipAI.Utils;
using FluentAssertions;

namespace EquipAI.Tests;

public class ViewVehicleTests : BaseTest
{
    [Test]
    public async Task T01_ViewVehicle_DefaultView()
    {
        const string expectedTitle = "View Vehicle";
        var expectedSubtitle = $"Tag {Config.SetupVehicleTag}";
        var expectedHeaders = new[]
        {
            "#",
            "PROJECT",
            "START DATE",
            "END DATE",
            "MILEAGE",
            "ASSIGNMENT",
        };
        var expectedStartDate = new DateTime(2000, 1, 1).ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
        var expectedEndDate = new DateTime(2020, 12, 31).ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

        var viewVehiclePage = await OpenViewSetupVehicleAsync();

        (await viewVehiclePage.GetTitleAsync()).Should().Be(expectedTitle);
        (await viewVehiclePage.GetSubtitleAsync()).Should().Be(expectedSubtitle);
        (await viewVehiclePage.IsBackBtnVisibleAsync()).Should().BeTrue();
        (await viewVehiclePage.IsEditBtnVisibleAsync()).Should().BeTrue();
        (await viewVehiclePage.IsDeleteBtnVisibleAsync()).Should().BeTrue();
        (await viewVehiclePage.IsHeaderSectionVisibleAsync()).Should().BeTrue();
        (await viewVehiclePage.IsLineItemsSectionVisibleAsync()).Should().BeTrue();
        (await viewVehiclePage.GetFieldAsync("Type")).Should().Be("Truck");
        (await viewVehiclePage.GetFieldAsync("Tag")).Should().Be(Config.SetupVehicleTag);
        (await viewVehiclePage.GetFieldAsync("Description")).Should().Be(Config.SetupInvoiceLineDescription1);
        (await viewVehiclePage.GetFieldAsync("Fuel type")).Should().Be("Diesel");
        (await viewVehiclePage.GetFieldAsync("Emission type")).Should().Be(Config.SetupEmissionTypeName5);
        (await viewVehiclePage.GetLineItemHeadersAsync()).Should().Equal(expectedHeaders);

        var rows = await viewVehiclePage.GetLineItemRowsAsync();
        rows.Should().HaveCount(1);
        rows[0].Should().HaveCount(6);
        rows[0][0].Should().Be("1");
        rows[0][1].Should().EndWith(Config.SetupProjectName1);
        rows[0][2].Should().Be(expectedStartDate);
        rows[0][3].Should().Be(expectedEndDate);
        rows[0][4].Should().Be("100,000");
        rows[0][5].Should().Be("John Doe");
    }

    [Test]
    public async Task T02_ViewVehicle_ClickBack()
    {
        var viewVehiclePage = await OpenViewSetupVehicleAsync();
        var fleetPage = await viewVehiclePage.ClickBackBtnAsync();

        (await fleetPage.GetTitleAsync()).Should().Be("Fleet");
    }

    [Test]
    public async Task T03_ViewVehicle_ClickEdit()
    {
        const string expectedTitle = "Edit Vehicle";
        var expectedSubtitle = $"Tag {Config.SetupVehicleTag}";

        var viewVehiclePage = await OpenViewSetupVehicleAsync();
        var editVehiclePage = await viewVehiclePage.ClickEditBtnAsync();

        (await editVehiclePage.GetTitleAsync()).Should().Be(expectedTitle);
        (await editVehiclePage.GetSubtitleAsync()).Should().Be(expectedSubtitle);
    }

    [Test]
    public async Task T04_ViewVehicle_ClickDelete()
    {
        const string expectedTitle = "Delete vehicle";
        var expectedMessage = $"Delete vehicle {Config.SetupVehicleTag}? Its line items and their emissions are removed too.";

        var vehicle = await SqlHelper.GetVehicleRestoreStateByTagAsync(Config.SetupVehicleTag);

        try
        {
            var viewVehiclePage = await OpenViewSetupVehicleAsync();
            await viewVehiclePage.ClickDeleteBtnAsync();

            (await viewVehiclePage.IsDeleteDialogVisibleAsync()).Should().BeTrue();
            (await viewVehiclePage.GetDeleteDialogTitleAsync()).Should().Be(expectedTitle);
            (await viewVehiclePage.GetDeleteDialogMessageAsync()).Should().Be(expectedMessage);
            (await viewVehiclePage.IsDeleteDialogCancelBtnVisibleAsync()).Should().BeTrue();
            (await viewVehiclePage.IsDeleteDialogConfirmBtnVisibleAsync()).Should().BeTrue();

            await viewVehiclePage.ClickDeleteDialogCancelBtnAsync();
            (await viewVehiclePage.IsDeleteDialogVisibleAsync()).Should().BeFalse();
            (await viewVehiclePage.GetTitleAsync()).Should().Be("View Vehicle");
            (await viewVehiclePage.GetFieldAsync("Tag")).Should().Be(Config.SetupVehicleTag);
            (await viewVehiclePage.GetLineItemRowsAsync()).Should().HaveCount(1);

            await viewVehiclePage.ClickDeleteBtnAsync();
            await viewVehiclePage.ClickDeleteDialogConfirmBtnAsync();
            (await viewVehiclePage.IsDeleteDialogVisibleAsync()).Should().BeFalse();

            var fleetPage = new FleetPage(Fixture.Page);
            await fleetPage.OpenAsync();
            (await fleetPage.IsTagInGridAsync(Config.SetupVehicleTag)).Should().BeFalse();
        }
        finally
        {
            await SqlHelper.RestoreVehicleStateAsync(vehicle);
        }
    }

    private async Task<ViewVehiclePage> OpenViewSetupVehicleAsync()
    {
        var fleetPage = new FleetPage(Fixture.Page);
        await fleetPage.OpenAsync();
        return await fleetPage.ClickViewBtnAsync(Config.SetupVehicleTag);
    }
}
