using System.Net.Http.Headers;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Azure.Storage;
using Azure.Storage.Blobs;
using Microsoft.Data.SqlClient;

namespace EquipAI.Utils;

public static class SqlHelper
{
    private static StorageSharedKeyCredential? _pdfStorageCredential;
    private static readonly SemaphoreSlim PdfStorageCredentialLock = new(1, 1);

    public static async Task SetUserCapabilitiesAsync(string email, int capabilities)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "UPDATE [dbo].[AspNetUsers] SET Capabilities = @capabilities WHERE Email = @email",
            connection);
        command.Parameters.AddWithValue("@capabilities", capabilities);
        command.Parameters.AddWithValue("@email", email);

        await command.ExecuteNonQueryAsync();
    }

    public static async Task<IReadOnlyList<UserGridRow>> GetUserGridRowsAsync()
    {
        var rows = new List<UserGridRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT Email, CONCAT_WS(' ', FirstName, LastName) AS Name, Capabilities
            FROM [dbo].[AspNetUsers]
            WHERE UserName NOT LIKE 'system'
            ORDER BY Email
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var email = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var name = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var capabilities = reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetValue(2));
            rows.Add(new UserGridRow(email, name, capabilities));
        }

        return rows;
    }

    public static async Task<string> GetAspNetUserIdByEmailAsync(string email)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT Id FROM [dbo].[AspNetUsers] WHERE Email = @email",
            connection);
        command.Parameters.AddWithValue("@email", email);
        var result = await command.ExecuteScalarAsync();
        var userId = result is null || result is DBNull ? null : result.ToString();
        if (string.IsNullOrWhiteSpace(userId))
            throw new InvalidOperationException($"User '{email}' was not found.");

        return userId;
    }

    public static async Task ResetAspNetUserToDefaultAsync(string userId)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [dbo].[AspNetUsers]
            SET UserName = @userName,
                NormalizedUserName = @normalizedUserName,
                Email = @email,
                NormalizedEmail = @normalizedEmail,
                FirstName = NULL,
                LastName = NULL,
                Capabilities = 0
            WHERE Id = @id
            """,
            connection);
        command.Parameters.AddWithValue("@userName", "testuser3@devessence.com");
        command.Parameters.AddWithValue("@normalizedUserName", "TESTUSER3@DEVESSENCE.COM");
        command.Parameters.AddWithValue("@email", "testuser3@devessence.com");
        command.Parameters.AddWithValue("@normalizedEmail", "TESTUSER3@DEVESSENCE.COM");
        command.Parameters.AddWithValue("@id", userId);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task DeleteUserByEmailAsync(string email)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

        string? userId;
        await using (var lookup = new SqlCommand(
            "SELECT Id FROM [dbo].[AspNetUsers] WHERE Email = @email",
            connection,
            transaction))
        {
            lookup.Parameters.AddWithValue("@email", email);
            var result = await lookup.ExecuteScalarAsync();
            userId = result is null || result is DBNull ? null : result.ToString();
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            await transaction.CommitAsync();
            return;
        }

        var childTables = new List<(string Schema, string Table, string Column)>();
        await using (var children = new SqlCommand(
            """
            SELECT OBJECT_SCHEMA_NAME(fk.parent_object_id),
                   OBJECT_NAME(fk.parent_object_id),
                   COL_NAME(fkc.parent_object_id, fkc.parent_column_id)
            FROM sys.foreign_keys fk
            JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
            WHERE fk.referenced_object_id = OBJECT_ID(N'dbo.AspNetUsers')
            """,
            connection,
            transaction))
        await using (var reader = await children.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                if (reader.IsDBNull(0) || reader.IsDBNull(1) || reader.IsDBNull(2))
                    continue;

                childTables.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        foreach (var (schema, table, column) in childTables)
        {
            var sql = $"DELETE FROM [{schema.Replace("]", "]]")}].[{table.Replace("]", "]]")}] WHERE [{column.Replace("]", "]]")}] = @id";
            await using var deleteChild = new SqlCommand(sql, connection, transaction);
            deleteChild.Parameters.AddWithValue("@id", userId);
            await deleteChild.ExecuteNonQueryAsync();
        }

        await using (var deleteUser = new SqlCommand(
            "DELETE FROM [dbo].[AspNetUsers] WHERE Id = @id",
            connection,
            transaction))
        {
            deleteUser.Parameters.AddWithValue("@id", userId);
            await deleteUser.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    public static async Task<IReadOnlyList<string>> GetProjectNamesAsync()
    {
        var projectNames = new List<string>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT [Name] FROM [projects].[Project] WHERE IsDeleted = 0",
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(0))
            {
                projectNames.Add(reader.GetString(0).Trim());
            }
        }

        return projectNames;
    }

    public static async Task<IReadOnlyList<ProjectGridRow>> GetProjectGridRowsAsync()
    {
        var rows = new List<ProjectGridRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT
                p.Code,
                p.Name,
                CONCAT_WS(', ',
                    NULLIF(a.AddressLine1, ''),
                    NULLIF(a.AddressLine2, ''),
                    NULLIF(a.City, ''),
                    NULLIF(CONCAT_WS(' ', a.StateProvince, a.PostalCode), '')) AS Address,
                NULLIF(a.CountryCode, '') AS CountryCode,
                p.StartDate,
                p.IsActive
            FROM [projects].[Project] AS p
            LEFT JOIN [projects].[Address] AS a
                ON p.AddressId = a.Id
            WHERE p.IsDeleted = 0
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var code = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var name = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var address = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            var countryCode = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
            DateTime? startDate = reader.IsDBNull(4) ? null : Convert.ToDateTime(reader.GetValue(4));
            var isActive = !reader.IsDBNull(5) && Convert.ToBoolean(reader.GetValue(5));
            rows.Add(new ProjectGridRow(code, name, address, countryCode, startDate, isActive));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<(string Code, string Name)>> GetProjectsWithOfficesAsync()
    {
        var rows = new List<(string Code, string Name)>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT Code, Name
            FROM [projects].[Project]
            WHERE HasOffices = 1 AND IsDeleted = 0
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var code = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var name = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            rows.Add((code, name));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<string>> GetOfficeProjectDropdownOptionsAsync()
    {
        var options = new List<string>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT CONCAT_WS(N' — ', Code, Name)
            FROM [projects].[Project]
            WHERE HasOffices = 1 AND IsDeleted = 0
            ORDER BY Code
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var option = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            if (!string.IsNullOrEmpty(option))
                options.Add(option);
        }

        return options;
    }

    public static async Task<IReadOnlyList<string>> GetActiveProjectDropdownOptionsAsync()
    {
        var options = new List<string>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT CONCAT_WS(N' — ', Code, Name)
            FROM [projects].[Project]
            WHERE IsActive = 1 AND IsDeleted = 0
            ORDER BY Code
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var option = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            if (!string.IsNullOrEmpty(option))
                options.Add(option);
        }

        return options;
    }

    public static async Task<IReadOnlyList<string>> GetMilesEmissionTypeDisplayNamesAsync()
    {
        var names = new List<string>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT t.DisplayName
            FROM [emissions].[EmissionType] AS t
            INNER JOIN [emissions].[UnitOfMeasure] AS u
                ON u.Id = t.DefaultUnitOfMeasureId
            WHERE t.IsDeleted = 0
              AND u.IsDeleted = 0
              AND u.Code = 'MI'
            ORDER BY t.DisplayName
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var name = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            if (!string.IsNullOrEmpty(name))
                names.Add(name);
        }

        return names;
    }

    public static async Task RestoreVehicleByTagAsync(string tag)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "UPDATE [fleet].[Vehicle] SET IsDeleted = 0 WHERE UnitNumber = @tag",
            connection);
        command.Parameters.AddWithValue("@tag", tag);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<VehicleRestoreState> GetVehicleRestoreStateByTagAsync(string tag)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        long vehicleId;
        string unitNumber;
        string? vin;
        string description;
        byte type;
        byte status;
        string? assignedTo;
        DateTimeOffset createdAt;
        DateTimeOffset updatedAt;
        bool isDeleted;
        Guid createdByUserId;
        Guid? updatedByUserId;
        long emissionTypeId;
        byte fuelType;

        await using (var vehicleCommand = new SqlCommand(
            """
            SELECT Id, UnitNumber, Vin, Description, Type, Status, AssignedTo,
                   CreatedAt, UpdatedAt, IsDeleted, CreatedByUserId, UpdatedByUserId,
                   EmissionTypeId, FuelType
            FROM [fleet].[Vehicle]
            WHERE UnitNumber = @tag AND IsDeleted = 0
            """,
            connection))
        {
            vehicleCommand.Parameters.AddWithValue("@tag", tag);
            await using var reader = await vehicleCommand.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                throw new InvalidOperationException($"Vehicle '{tag}' was not found.");

            vehicleId = Convert.ToInt64(reader.GetValue(0));
            unitNumber = reader.GetString(1);
            vin = reader.IsDBNull(2) ? null : reader.GetString(2);
            description = reader.GetString(3);
            type = Convert.ToByte(reader.GetValue(4));
            status = Convert.ToByte(reader.GetValue(5));
            assignedTo = reader.IsDBNull(6) ? null : reader.GetString(6);
            createdAt = reader.GetFieldValue<DateTimeOffset>(7);
            updatedAt = reader.GetFieldValue<DateTimeOffset>(8);
            isDeleted = reader.GetBoolean(9);
            createdByUserId = reader.GetGuid(10);
            updatedByUserId = reader.IsDBNull(11) ? null : reader.GetGuid(11);
            emissionTypeId = Convert.ToInt64(reader.GetValue(12));
            fuelType = Convert.ToByte(reader.GetValue(13));
        }

        var periods = new List<VehiclePeriodRestoreState>();
        await using (var periodCommand = new SqlCommand(
            """
            SELECT Id, StartDate, EndDate, ProjectId, Miles, Odometer, Source, SourceNote,
                   AssignedTo, CreatedAt, UpdatedAt, IsDeleted, CreatedByUserId, UpdatedByUserId,
                   LinePosition
            FROM [fleet].[VehiclePeriod]
            WHERE VehicleId = @vehicleId
            ORDER BY LinePosition, Id
            """,
            connection))
        {
            periodCommand.Parameters.AddWithValue("@vehicleId", vehicleId);
            await using var reader = await periodCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                periods.Add(new VehiclePeriodRestoreState(
                    Convert.ToInt64(reader.GetValue(0)),
                    reader.GetDateTime(1),
                    reader.GetDateTime(2),
                    Convert.ToInt64(reader.GetValue(3)),
                    reader.GetDecimal(4),
                    reader.IsDBNull(5) ? null : reader.GetInt32(5),
                    Convert.ToByte(reader.GetValue(6)),
                    reader.IsDBNull(7) ? null : reader.GetString(7),
                    reader.IsDBNull(8) ? null : reader.GetString(8),
                    reader.GetFieldValue<DateTimeOffset>(9),
                    reader.GetFieldValue<DateTimeOffset>(10),
                    reader.GetBoolean(11),
                    reader.GetGuid(12),
                    reader.IsDBNull(13) ? null : reader.GetGuid(13),
                    reader.GetInt32(14)));
            }
        }

        var activities = new List<VehicleActivityRestoreState>();
        await using (var activityCommand = new SqlCommand(
            """
            SELECT Id, ProjectId, TypeId, Quantity, ActivityDate, CreatedAt, UpdatedAt, IsDeleted,
                   CreatedByUserId, UpdatedByUserId, Cost, CurrencyCode, Description, SourceId,
                   UnitPrice, CategoryId, OfficeId, VehicleId
            FROM [emissions].[Activity]
            WHERE VehicleId = @vehicleId
            ORDER BY Id
            """,
            connection))
        {
            activityCommand.Parameters.AddWithValue("@vehicleId", vehicleId);
            await using var reader = await activityCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                activities.Add(new VehicleActivityRestoreState(
                    Convert.ToInt64(reader.GetValue(0)),
                    Convert.ToInt64(reader.GetValue(1)),
                    Convert.ToInt64(reader.GetValue(2)),
                    reader.GetDecimal(3),
                    reader.GetDateTime(4),
                    reader.GetFieldValue<DateTimeOffset>(5),
                    reader.GetFieldValue<DateTimeOffset>(6),
                    reader.GetBoolean(7),
                    reader.GetGuid(8),
                    reader.IsDBNull(9) ? null : reader.GetGuid(9),
                    reader.IsDBNull(10) ? null : reader.GetDecimal(10),
                    reader.IsDBNull(11) ? null : reader.GetString(11),
                    reader.IsDBNull(12) ? null : reader.GetString(12),
                    Convert.ToInt64(reader.GetValue(13)),
                    reader.IsDBNull(14) ? null : reader.GetDecimal(14),
                    Convert.ToByte(reader.GetValue(15)),
                    reader.IsDBNull(16) ? null : Convert.ToInt64(reader.GetValue(16)),
                    reader.IsDBNull(17) ? null : Convert.ToInt64(reader.GetValue(17))));
            }
        }

        return new VehicleRestoreState(
            vehicleId,
            unitNumber,
            vin,
            description,
            type,
            status,
            assignedTo,
            createdAt,
            updatedAt,
            isDeleted,
            createdByUserId,
            updatedByUserId,
            emissionTypeId,
            fuelType,
            periods,
            activities);
    }

    public static async Task RestoreVehicleStateAsync(VehicleRestoreState state)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

        await using (var updateVehicle = new SqlCommand(
            """
            UPDATE [fleet].[Vehicle]
            SET UnitNumber = @unitNumber,
                Vin = @vin,
                Description = @description,
                Type = @type,
                Status = @status,
                AssignedTo = @assignedTo,
                CreatedAt = @createdAt,
                UpdatedAt = @updatedAt,
                IsDeleted = @isDeleted,
                CreatedByUserId = @createdByUserId,
                UpdatedByUserId = @updatedByUserId,
                EmissionTypeId = @emissionTypeId,
                FuelType = @fuelType
            WHERE Id = @id
            """,
            connection,
            transaction))
        {
            updateVehicle.Parameters.AddWithValue("@id", state.Id);
            updateVehicle.Parameters.AddWithValue("@unitNumber", state.UnitNumber);
            updateVehicle.Parameters.AddWithValue("@vin", (object?)state.Vin ?? DBNull.Value);
            updateVehicle.Parameters.AddWithValue("@description", state.Description);
            updateVehicle.Parameters.AddWithValue("@type", state.Type);
            updateVehicle.Parameters.AddWithValue("@status", state.Status);
            updateVehicle.Parameters.AddWithValue("@assignedTo", (object?)state.AssignedTo ?? DBNull.Value);
            updateVehicle.Parameters.AddWithValue("@createdAt", state.CreatedAt);
            updateVehicle.Parameters.AddWithValue("@updatedAt", state.UpdatedAt);
            updateVehicle.Parameters.AddWithValue("@isDeleted", state.IsDeleted);
            updateVehicle.Parameters.AddWithValue("@createdByUserId", state.CreatedByUserId);
            updateVehicle.Parameters.AddWithValue("@updatedByUserId", (object?)state.UpdatedByUserId ?? DBNull.Value);
            updateVehicle.Parameters.AddWithValue("@emissionTypeId", state.EmissionTypeId);
            updateVehicle.Parameters.AddWithValue("@fuelType", state.FuelType);
            await updateVehicle.ExecuteNonQueryAsync();
        }

        foreach (var period in state.Periods)
        {
            await using var updatePeriod = new SqlCommand(
                """
                UPDATE [fleet].[VehiclePeriod]
                SET StartDate = @startDate,
                    EndDate = @endDate,
                    ProjectId = @projectId,
                    Miles = @miles,
                    Odometer = @odometer,
                    Source = @source,
                    SourceNote = @sourceNote,
                    AssignedTo = @assignedTo,
                    CreatedAt = @createdAt,
                    UpdatedAt = @updatedAt,
                    IsDeleted = @isDeleted,
                    CreatedByUserId = @createdByUserId,
                    UpdatedByUserId = @updatedByUserId,
                    LinePosition = @linePosition
                WHERE Id = @id AND VehicleId = @vehicleId
                """,
                connection,
                transaction);
            AddPeriodParameters(updatePeriod, state.Id, period);
            if (await updatePeriod.ExecuteNonQueryAsync() > 0)
                continue;

            await using var insertPeriod = new SqlCommand(
                """
                SET IDENTITY_INSERT [fleet].[VehiclePeriod] ON;
                INSERT INTO [fleet].[VehiclePeriod]
                    (Id, VehicleId, StartDate, EndDate, ProjectId, Miles, Odometer, Source, SourceNote,
                     AssignedTo, CreatedAt, UpdatedAt, IsDeleted, CreatedByUserId, UpdatedByUserId, LinePosition)
                VALUES
                    (@id, @vehicleId, @startDate, @endDate, @projectId, @miles, @odometer, @source, @sourceNote,
                     @assignedTo, @createdAt, @updatedAt, @isDeleted, @createdByUserId, @updatedByUserId, @linePosition);
                SET IDENTITY_INSERT [fleet].[VehiclePeriod] OFF;
                """,
                connection,
                transaction);
            AddPeriodParameters(insertPeriod, state.Id, period);
            await insertPeriod.ExecuteNonQueryAsync();
        }

        await DeleteRowsNotInSnapshotAsync(
            connection,
            transaction,
            "DELETE FROM [fleet].[VehiclePeriod] WHERE VehicleId = @vehicleId",
            "DELETE FROM [fleet].[VehiclePeriod] WHERE VehicleId = @vehicleId AND Id NOT IN ({0})",
            state.Id,
            state.Periods.Select(period => period.Id).ToArray());

        foreach (var activity in state.Activities)
        {
            await using var updateActivity = new SqlCommand(
                """
                UPDATE [emissions].[Activity]
                SET ProjectId = @projectId,
                    TypeId = @typeId,
                    Quantity = @quantity,
                    ActivityDate = @activityDate,
                    CreatedAt = @createdAt,
                    UpdatedAt = @updatedAt,
                    IsDeleted = @isDeleted,
                    CreatedByUserId = @createdByUserId,
                    UpdatedByUserId = @updatedByUserId,
                    Cost = @cost,
                    CurrencyCode = @currencyCode,
                    Description = @description,
                    SourceId = @sourceId,
                    UnitPrice = @unitPrice,
                    CategoryId = @categoryId,
                    OfficeId = @officeId,
                    VehicleId = @vehicleId
                WHERE Id = @id
                """,
                connection,
                transaction);
            AddActivityParameters(updateActivity, activity);
            if (await updateActivity.ExecuteNonQueryAsync() > 0)
                continue;

            await using var insertActivity = new SqlCommand(
                """
                SET IDENTITY_INSERT [emissions].[Activity] ON;
                INSERT INTO [emissions].[Activity]
                    (Id, ProjectId, TypeId, Quantity, ActivityDate, CreatedAt, UpdatedAt, IsDeleted,
                     CreatedByUserId, UpdatedByUserId, Cost, CurrencyCode, Description, SourceId,
                     UnitPrice, CategoryId, OfficeId, VehicleId)
                VALUES
                    (@id, @projectId, @typeId, @quantity, @activityDate, @createdAt, @updatedAt, @isDeleted,
                     @createdByUserId, @updatedByUserId, @cost, @currencyCode, @description, @sourceId,
                     @unitPrice, @categoryId, @officeId, @vehicleId);
                SET IDENTITY_INSERT [emissions].[Activity] OFF;
                """,
                connection,
                transaction);
            AddActivityParameters(insertActivity, activity);
            await insertActivity.ExecuteNonQueryAsync();
        }

        await DeleteRowsNotInSnapshotAsync(
            connection,
            transaction,
            "DELETE FROM [emissions].[Activity] WHERE VehicleId = @vehicleId",
            "DELETE FROM [emissions].[Activity] WHERE VehicleId = @vehicleId AND Id NOT IN ({0})",
            state.Id,
            state.Activities.Select(activity => activity.Id).ToArray());

        await transaction.CommitAsync();
    }

    private static async Task DeleteRowsNotInSnapshotAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string deleteAllSql,
        string deleteExceptSql,
        long vehicleId,
        IReadOnlyList<long> keptIds)
    {
        var sql = keptIds.Count == 0
            ? deleteAllSql
            : string.Format(System.Globalization.CultureInfo.InvariantCulture, deleteExceptSql, string.Join(",", keptIds));
        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("@vehicleId", vehicleId);
        await command.ExecuteNonQueryAsync();
    }

    private static void AddPeriodParameters(SqlCommand command, long vehicleId, VehiclePeriodRestoreState period)
    {
        command.Parameters.AddWithValue("@id", period.Id);
        command.Parameters.AddWithValue("@vehicleId", vehicleId);
        command.Parameters.AddWithValue("@startDate", period.StartDate);
        command.Parameters.AddWithValue("@endDate", period.EndDate);
        command.Parameters.AddWithValue("@projectId", period.ProjectId);
        command.Parameters.AddWithValue("@miles", period.Miles);
        command.Parameters.AddWithValue("@odometer", (object?)period.Odometer ?? DBNull.Value);
        command.Parameters.AddWithValue("@source", period.Source);
        command.Parameters.AddWithValue("@sourceNote", (object?)period.SourceNote ?? DBNull.Value);
        command.Parameters.AddWithValue("@assignedTo", (object?)period.AssignedTo ?? DBNull.Value);
        command.Parameters.AddWithValue("@createdAt", period.CreatedAt);
        command.Parameters.AddWithValue("@updatedAt", period.UpdatedAt);
        command.Parameters.AddWithValue("@isDeleted", period.IsDeleted);
        command.Parameters.AddWithValue("@createdByUserId", period.CreatedByUserId);
        command.Parameters.AddWithValue("@updatedByUserId", (object?)period.UpdatedByUserId ?? DBNull.Value);
        command.Parameters.AddWithValue("@linePosition", period.LinePosition);
    }

    private static void AddActivityParameters(SqlCommand command, VehicleActivityRestoreState activity)
    {
        command.Parameters.AddWithValue("@id", activity.Id);
        command.Parameters.AddWithValue("@projectId", activity.ProjectId);
        command.Parameters.AddWithValue("@typeId", activity.TypeId);
        command.Parameters.AddWithValue("@quantity", activity.Quantity);
        command.Parameters.AddWithValue("@activityDate", activity.ActivityDate);
        command.Parameters.AddWithValue("@createdAt", activity.CreatedAt);
        command.Parameters.AddWithValue("@updatedAt", activity.UpdatedAt);
        command.Parameters.AddWithValue("@isDeleted", activity.IsDeleted);
        command.Parameters.AddWithValue("@createdByUserId", activity.CreatedByUserId);
        command.Parameters.AddWithValue("@updatedByUserId", (object?)activity.UpdatedByUserId ?? DBNull.Value);
        command.Parameters.AddWithValue("@cost", (object?)activity.Cost ?? DBNull.Value);
        command.Parameters.AddWithValue("@currencyCode", (object?)activity.CurrencyCode ?? DBNull.Value);
        command.Parameters.AddWithValue("@description", (object?)activity.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("@sourceId", activity.SourceId);
        command.Parameters.AddWithValue("@unitPrice", (object?)activity.UnitPrice ?? DBNull.Value);
        command.Parameters.AddWithValue("@categoryId", activity.CategoryId);
        command.Parameters.AddWithValue("@officeId", (object?)activity.OfficeId ?? DBNull.Value);
        command.Parameters.AddWithValue("@vehicleId", (object?)activity.VehicleId ?? DBNull.Value);
    }

    public static async Task DeleteVehicleByTagAsync(string tag)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            DECLARE @VehicleId bigint =
                (SELECT Id FROM [fleet].[Vehicle] WHERE UnitNumber = @tag);

            IF @VehicleId IS NULL
                RETURN;

            IF COL_LENGTH(N'emissions.Activity', N'VehicleId') IS NOT NULL
            BEGIN
                EXEC sp_executesql
                    N'DELETE FROM [emissions].[Activity] WHERE VehicleId = @VehicleId',
                    N'@VehicleId bigint',
                    @VehicleId = @VehicleId;
            END

            DELETE FROM [fleet].[VehiclePeriod] WHERE VehicleId = @VehicleId;
            DELETE FROM [fleet].[Vehicle] WHERE Id = @VehicleId;
            """,
            connection);
        command.Parameters.AddWithValue("@tag", tag);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<IReadOnlyList<string>> GetSqftEmissionTypeDisplayNamesAsync()
    {
        var names = new List<string>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT DisplayName
            FROM [emissions].[EmissionType]
            WHERE DefaultUnitOfMeasureId = (
                SELECT Id FROM [emissions].[UnitOfMeasure] WHERE Code = 'SQFT'
            )
            ORDER BY DisplayName
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var name = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            if (!string.IsNullOrEmpty(name))
                names.Add(name);
        }

        return names;
    }

    public static async Task<(long OfficeId, long AddressId, string CountryCode)> GetOfficeIdAndAddressIdByNameAsync(string name)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT o.Id, o.AddressId, a.CountryCode
            FROM [projects].[Office] AS o
            LEFT JOIN [projects].[Address] AS a ON a.Id = o.AddressId
            WHERE o.Name = @name
            """,
            connection);
        command.Parameters.AddWithValue("@name", name);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync() || reader.IsDBNull(0) || reader.IsDBNull(1))
            throw new InvalidOperationException($"Office '{name}' was not found.");

        var officeId = Convert.ToInt64(reader.GetValue(0));
        var addressId = Convert.ToInt64(reader.GetValue(1));
        var countryCode = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
        return (officeId, addressId, countryCode);
    }

    public static async Task RestoreSetupOffice1Async(long officeId, long addressId, string countryCode)
    {
        var startDate = DateTime.ParseExact(Config.SetupOfficeStartDate1, "MM/dd/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var endDate = DateTime.ParseExact(Config.SetupOfficeEndDate1, "MM/dd/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var area = decimal.Parse(Config.SetupOfficeArea1, System.Globalization.CultureInfo.InvariantCulture);

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var updateOffice = new SqlCommand(
            """
            UPDATE [projects].[Office]
            SET ProjectId = (SELECT Id FROM [projects].[Project] WHERE Name = @projectName),
                Name = @officeName,
                AddressId = @addressId,
                StartDate = @startDate,
                EndDate = @endDate,
                AreaSquareFeet = @area,
                AreaEmissionTypeId = NULL
            WHERE Id = @officeId
            """,
            connection))
        {
            updateOffice.Parameters.AddWithValue("@projectName", Config.SetupProjectName1);
            updateOffice.Parameters.AddWithValue("@officeName", Config.SetupOfficeName1);
            updateOffice.Parameters.AddWithValue("@addressId", addressId);
            updateOffice.Parameters.AddWithValue("@startDate", startDate);
            updateOffice.Parameters.AddWithValue("@endDate", endDate);
            updateOffice.Parameters.AddWithValue("@area", area);
            updateOffice.Parameters.AddWithValue("@officeId", officeId);
            await updateOffice.ExecuteNonQueryAsync();
        }

        await using var updateAddress = new SqlCommand(
            """
            UPDATE [projects].[Address]
            SET AddressLine1 = @addressLine1,
                AddressLine2 = @addressLine2,
                City = @city,
                StateProvince = @state,
                PostalCode = @postalCode,
                CountryCode = @countryCode
            WHERE Id = @addressId
            """,
            connection);
        updateAddress.Parameters.AddWithValue("@addressLine1", Config.SetupAddressLine1);
        updateAddress.Parameters.AddWithValue("@addressLine2", Config.SetupAddressLine2);
        updateAddress.Parameters.AddWithValue("@city", Config.SetupCity);
        updateAddress.Parameters.AddWithValue("@state", Config.SetupState);
        updateAddress.Parameters.AddWithValue("@postalCode", Config.SetupPostalCode);
        updateAddress.Parameters.AddWithValue("@countryCode", countryCode);
        updateAddress.Parameters.AddWithValue("@addressId", addressId);
        await updateAddress.ExecuteNonQueryAsync();
    }

    public static async Task RestoreSetupJobsiteTrailer1Async(long officeId, long addressId, string countryCode)
    {
        var startDate = DateTime.ParseExact(Config.SetupJobsiteTrailerStartDate1, "MM/dd/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var endDate = DateTime.ParseExact(Config.SetupJobsiteTrailerEndDate1, "MM/dd/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var area = decimal.Parse(Config.SetupJobsiteTrailerArea1, System.Globalization.CultureInfo.InvariantCulture);

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var updateOffice = new SqlCommand(
            """
            UPDATE [projects].[Office]
            SET ProjectId = (SELECT Id FROM [projects].[Project] WHERE Name = @projectName),
                Name = @officeName,
                AddressId = @addressId,
                StartDate = @startDate,
                EndDate = @endDate,
                AreaSquareFeet = @area,
                AreaEmissionTypeId = NULL
            WHERE Id = @officeId
            """,
            connection))
        {
            updateOffice.Parameters.AddWithValue("@projectName", Config.SetupProjectName1);
            updateOffice.Parameters.AddWithValue("@officeName", Config.SetupJobsiteTrailerName1);
            updateOffice.Parameters.AddWithValue("@addressId", addressId);
            updateOffice.Parameters.AddWithValue("@startDate", startDate);
            updateOffice.Parameters.AddWithValue("@endDate", endDate);
            updateOffice.Parameters.AddWithValue("@area", area);
            updateOffice.Parameters.AddWithValue("@officeId", officeId);
            await updateOffice.ExecuteNonQueryAsync();
        }

        await using var updateAddress = new SqlCommand(
            """
            UPDATE [projects].[Address]
            SET AddressLine1 = @addressLine1,
                AddressLine2 = @addressLine2,
                City = @city,
                StateProvince = @state,
                PostalCode = @postalCode,
                CountryCode = @countryCode
            WHERE Id = @addressId
            """,
            connection);
        updateAddress.Parameters.AddWithValue("@addressLine1", Config.SetupAddressLine1);
        updateAddress.Parameters.AddWithValue("@addressLine2", Config.SetupAddressLine2);
        updateAddress.Parameters.AddWithValue("@city", Config.SetupCity);
        updateAddress.Parameters.AddWithValue("@state", Config.SetupState);
        updateAddress.Parameters.AddWithValue("@postalCode", Config.SetupPostalCode);
        updateAddress.Parameters.AddWithValue("@countryCode", countryCode);
        updateAddress.Parameters.AddWithValue("@addressId", addressId);
        await updateAddress.ExecuteNonQueryAsync();
    }

    public static async Task<IReadOnlyList<OfficeGridDbRow>> GetOfficeGridRowsAsync()
    {
        var rows = new List<OfficeGridDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT CONCAT_WS(N' — ', p.Code, p.Name) AS Project,
                   o.Name,
                   CASE
                       WHEN o.kind = 0 THEN 'Office'
                       WHEN o.kind = 1 THEN 'Jobsite trailer'
                       ELSE NULL
                   END AS Kind,
                   CONCAT_WS(', ',
                       NULLIF(a.AddressLine1, ''),
                       NULLIF(a.AddressLine2, ''),
                       NULLIF(a.City, ''),
                       NULLIF(CONCAT_WS(' ', a.StateProvince, a.PostalCode), '')) AS Address,
                   NULLIF(a.CountryCode, '') AS CountryCode,
                   o.StartDate,
                   o.EndDate,
                   o.AreaSquareFeet
            FROM [projects].[Office] AS o
            LEFT JOIN [projects].[Project] AS p
                ON o.ProjectId = p.Id
            LEFT JOIN [projects].[Address] AS a
                ON o.AddressId = a.Id
            WHERE o.IsDeleted = 0
            ORDER BY o.Name
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var project = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var name = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var kind = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            var address = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
            var countryCode = reader.IsDBNull(4) ? string.Empty : reader.GetString(4).Trim();
            DateTime? startDate = reader.IsDBNull(5) ? null : ReadLocalDateTime(reader.GetValue(5));
            DateTime? endDate = reader.IsDBNull(6) ? null : ReadLocalDateTime(reader.GetValue(6));
            decimal? area = reader.IsDBNull(7) ? null : Convert.ToDecimal(reader.GetValue(7));
            rows.Add(new OfficeGridDbRow(project, name, kind, address, countryCode, startDate, endDate, area));
        }

        return rows;
    }

    public static async Task DeleteOfficeByNameAsync(string name)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var deleteActivitiesCommand = new SqlCommand(
            """
            DELETE FROM [emissions].[Activity]
            WHERE [OfficeId] IN (
                SELECT [Id] FROM [projects].[Office] WHERE [Name] = @name
            )
            """,
            connection))
        {
            deleteActivitiesCommand.Parameters.AddWithValue("@name", name);
            await deleteActivitiesCommand.ExecuteNonQueryAsync();
        }

        await using var command = new SqlCommand(
            "DELETE FROM [projects].[Office] WHERE Name = @name",
            connection);
        command.Parameters.AddWithValue("@name", name);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task DeleteGeneratedTestOfficesAsync()
    {
        var names = new List<string>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var command = new SqlCommand(
            """
            SELECT o.Name
            FROM [projects].[Office] AS o
            INNER JOIN [projects].[Address] AS a ON a.Id = o.AddressId
            WHERE (
                    o.Name LIKE 'Office[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'
                    OR o.Name LIKE 'Trailer[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'
                  )
              AND a.AddressLine1 LIKE 'Address1[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'
            """,
            connection))
        {
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                names.Add(reader.GetString(0));
        }

        foreach (var name in names)
            await DeleteOfficeByNameAsync(name);
    }

    public static async Task<bool?> TryGetProjectIsDeletedByNameAsync(string name)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT [IsDeleted] FROM [projects].[Project] WHERE [Name] = @name",
            connection);
        command.Parameters.AddWithValue("@name", name);

        var result = await command.ExecuteScalarAsync();
        if (result is null or DBNull)
            return null;

        return Convert.ToBoolean(result);
    }

    public static async Task RestoreProjectByNameAsync(string name)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "UPDATE [projects].[Project] SET [IsDeleted] = 0 WHERE [Name] = @name",
            connection);
        command.Parameters.AddWithValue("@name", name);

        await command.ExecuteNonQueryAsync();
    }

    public static async Task<bool> ProjectExistsByNameAsync(string name)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT [Name] FROM [projects].[Project] WHERE [Name] = @name",
            connection);
        command.Parameters.AddWithValue("@name", name);

        var result = await command.ExecuteScalarAsync();
        return result is not null;
    }

    public static async Task CreateSetupTestProjectAsync()
    {
        const string createdByUserId = "367DA46B-C6A9-4FE0-8854-D5CFBCF545AA";
        var timestamp = "2026-06-25 08:02:27.3477977 +00:00";

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var insertAddressCommand = new SqlCommand(
            """
            INSERT INTO [projects].[Address]
                (AddressLine1, AddressLine2, City, StateProvince, PostalCode, CountryCode, CreatedAt, UpdatedAt, IsDeleted, CreatedByUserId)
            VALUES
                (@addressLine1, @addressLine2, @city, @stateProvince, @postalCode, @countryCode, @createdAt, @updatedAt, 0, @createdByUserId)
            """,
            connection);
        insertAddressCommand.Parameters.AddWithValue("@addressLine1", Config.SetupAddressLine1);
        insertAddressCommand.Parameters.AddWithValue("@addressLine2", Config.SetupAddressLine2);
        insertAddressCommand.Parameters.AddWithValue("@city", Config.SetupCity);
        insertAddressCommand.Parameters.AddWithValue("@stateProvince", Config.SetupState);
        insertAddressCommand.Parameters.AddWithValue("@postalCode", Config.SetupPostalCode);
        insertAddressCommand.Parameters.AddWithValue("@countryCode", Config.SetupCountry);
        insertAddressCommand.Parameters.AddWithValue("@createdAt", timestamp);
        insertAddressCommand.Parameters.AddWithValue("@updatedAt", timestamp);
        insertAddressCommand.Parameters.AddWithValue("@createdByUserId", Guid.Parse(createdByUserId));
        await insertAddressCommand.ExecuteNonQueryAsync();

        await using var insertProjectCommand = new SqlCommand(
            """
            INSERT INTO [projects].[Project]
                (Code, Name, AddressId, CreatedAt, UpdatedAt, IsDeleted, CreatedByUserId, IsActive, HasOffices)
            VALUES
                ('TEST-1', @projectName, (SELECT Id FROM [projects].[Address] WHERE AddressLine1 = @addressLine1), @createdAt, @updatedAt, 0, @createdByUserId, 1, 1)
            """,
            connection);
        insertProjectCommand.Parameters.AddWithValue("@projectName", Config.SetupProjectName1);
        insertProjectCommand.Parameters.AddWithValue("@addressLine1", Config.SetupAddressLine1);
        insertProjectCommand.Parameters.AddWithValue("@createdAt", timestamp);
        insertProjectCommand.Parameters.AddWithValue("@updatedAt", timestamp);
        insertProjectCommand.Parameters.AddWithValue("@createdByUserId", Guid.Parse(createdByUserId));
        await insertProjectCommand.ExecuteNonQueryAsync();
    }

    public static async Task<bool> InvoiceExistsByNumberAsync(string invoiceNumber)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT [InvoiceNumber] FROM [invoices].[Invoice] WHERE [InvoiceNumber] = @invoiceNumber",
            connection);
        command.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);

        var result = await command.ExecuteScalarAsync();
        return result is not null;
    }

    public static async Task RestoreInvoiceByNumberAsync(string invoiceNumber)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "UPDATE [invoices].[Invoice] SET [IsDeleted] = 0 WHERE [InvoiceNumber] = @invoiceNumber",
            connection);
        command.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);

        await command.ExecuteNonQueryAsync();
    }

    public static async Task<DateTime> SetInvoiceRejectedAsync(string invoiceNumber, string rejectionReason)
    {
        var updatedAt = DateTime.Now;

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [invoices].[Invoice]
            SET [Status] = 'Rejected',
                [RejectionReason] = @rejectionReason,
                [UpdatedAt] = @updatedAt
            WHERE [InvoiceNumber] = @invoiceNumber
            """,
            connection);
        command.Parameters.AddWithValue("@rejectionReason", rejectionReason);
        command.Parameters.AddWithValue("@updatedAt", updatedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        command.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);

        await command.ExecuteNonQueryAsync();
        return updatedAt;
    }

    public static async Task SetInvoiceDraftAsync(string invoiceNumber)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [invoices].[Invoice]
            SET [Status] = 'Draft',
                [RejectionReason] = NULL,
                [ApprovedAt] = NULL,
                [ApprovedByUserId] = NULL
            WHERE [InvoiceNumber] = @invoiceNumber;

            UPDATE [invoices].[InvoiceLineItem]
            SET [ApprovedActivityId] = NULL
            WHERE [InvoiceId] = (
                SELECT [Id] FROM [invoices].[Invoice] WHERE [InvoiceNumber] = @invoiceNumber
            );

            DELETE FROM [emissions].[Activity]
            WHERE [SourceId] = (
                SELECT [SourceId] FROM [invoices].[Invoice] WHERE [InvoiceNumber] = @invoiceNumber
            );
            """,
            connection);
        command.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);

        await command.ExecuteNonQueryAsync();
    }

    public static async Task<DateTime> SetInvoiceApprovedAsync(string invoiceNumber)
    {
        const string approvedByUserId = "367DA46B-C6A9-4FE0-8854-D5CFBCF545AA";
        var approvedAt = DateTime.Now;

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [invoices].[Invoice]
            SET [Status] = 'Approved',
                [ApprovedAt] = @approvedAt,
                [ApprovedByUserId] = @approvedByUserId
            WHERE [InvoiceNumber] = @invoiceNumber
            """,
            connection);
        command.Parameters.AddWithValue("@approvedAt", approvedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        command.Parameters.AddWithValue("@approvedByUserId", Guid.Parse(approvedByUserId));
        command.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);

        await command.ExecuteNonQueryAsync();
        return approvedAt;
    }

    public static Task<DateTime> SetUtilityBillRejectedAsync(string projectName, string companyName, DateTime billDate, string rejectionReason) =>
        UpdateUtilityBillStatusAsync(
            projectName,
            companyName,
            billDate,
            rejectionReason,
            """
            UPDATE i
            SET i.[Status] = 'Rejected',
                i.[RejectionReason] = @rejectionReason,
                i.[UpdatedAt] = @updatedAt
            """);

    public static Task<DateTime> SetUtilityBillApprovedAsync(string projectName, string companyName, DateTime billDate) =>
        UpdateUtilityBillStatusAsync(
            projectName,
            companyName,
            billDate,
            rejectionReason: null,
            """
            UPDATE i
            SET i.[Status] = 'Approved',
                i.[ApprovedAt] = @approvedAt,
                i.[ApprovedByUserId] = @approvedByUserId
            """);

    public static async Task<DateTime> SetUtilityBillDraftAsync(string projectName, string companyName, DateTime billDate)
    {
        var timestamp = await UpdateUtilityBillStatusAsync(
            projectName,
            companyName,
            billDate,
            rejectionReason: null,
            """
            UPDATE i
            SET i.[Status] = 'Draft',
                i.[RejectionReason] = NULL,
                i.[ApprovedAt] = NULL,
                i.[ApprovedByUserId] = NULL
            """);

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [invoices].[InvoiceLineItem]
            SET [ApprovedActivityId] = NULL
            WHERE [InvoiceId] = (
                SELECT i.[Id]
                FROM [invoices].[Invoice] AS i
                INNER JOIN [projects].[Project] AS p
                    ON i.ProjectId = p.Id
                INNER JOIN [ingestion].[InvoiceRecognition] AS r
                    ON i.Id = r.InvoiceId
                WHERE p.Name = @projectName
                  AND i.CompanyName = @companyName
                  AND CAST(i.InvoiceDate AS date) = @billDate
                  AND i.IsDeleted = 0
                  AND r.DocumentKindId = 2
            );

            DELETE FROM [emissions].[Activity]
            WHERE [SourceId] = (
                SELECT i.[SourceId]
                FROM [invoices].[Invoice] AS i
                INNER JOIN [projects].[Project] AS p
                    ON i.ProjectId = p.Id
                INNER JOIN [ingestion].[InvoiceRecognition] AS r
                    ON i.Id = r.InvoiceId
                WHERE p.Name = @projectName
                  AND i.CompanyName = @companyName
                  AND CAST(i.InvoiceDate AS date) = @billDate
                  AND i.IsDeleted = 0
                  AND r.DocumentKindId = 2
            );
            """,
            connection);
        command.Parameters.AddWithValue("@projectName", projectName);
        command.Parameters.AddWithValue("@companyName", companyName);
        command.Parameters.AddWithValue("@billDate", billDate.Date);
        await command.ExecuteNonQueryAsync();

        return timestamp;
    }

    private static async Task<DateTime> UpdateUtilityBillStatusAsync(
        string projectName,
        string companyName,
        DateTime billDate,
        string? rejectionReason,
        string setClause)
    {
        const string approvedByUserId = "367DA46B-C6A9-4FE0-8854-D5CFBCF545AA";
        var timestamp = DateTime.Now;

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            $"""
            {setClause}
            FROM [invoices].[Invoice] AS i
            INNER JOIN [projects].[Project] AS p
                ON i.ProjectId = p.Id
            INNER JOIN [ingestion].[InvoiceRecognition] AS r
                ON i.Id = r.InvoiceId
            WHERE p.Name = @projectName
              AND i.CompanyName = @companyName
              AND CAST(i.InvoiceDate AS date) = @billDate
              AND i.IsDeleted = 0
              AND r.DocumentKindId = 2
            """,
            connection);
        command.Parameters.AddWithValue("@projectName", projectName);
        command.Parameters.AddWithValue("@companyName", companyName);
        command.Parameters.AddWithValue("@billDate", billDate.Date);
        command.Parameters.AddWithValue("@rejectionReason", (object?)rejectionReason ?? DBNull.Value);
        command.Parameters.AddWithValue("@updatedAt", timestamp.ToString("yyyy-MM-dd HH:mm:ss"));
        command.Parameters.AddWithValue("@approvedAt", timestamp.ToString("yyyy-MM-dd HH:mm:ss"));
        command.Parameters.AddWithValue("@approvedByUserId", Guid.Parse(approvedByUserId));

        var updated = await command.ExecuteNonQueryAsync();
        if (updated == 0)
            throw new InvalidOperationException(
                $"Utility bill for '{companyName}' on {billDate:yyyy-MM-dd} was not found.");

        return timestamp;
    }

    public static async Task<object> GetInvoiceIdByInvoiceNumberAsync(string invoiceNumber)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT [Id] FROM [invoices].[Invoice] WHERE [InvoiceNumber] = @invoiceNumber",
            connection);
        command.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);

        var result = await command.ExecuteScalarAsync();
        if (result is null or DBNull)
            throw new InvalidOperationException($"Invoice '{invoiceNumber}' was not found.");

        return result;
    }

    public static async Task RestoreSetupManualInvoiceAsync(object invoiceId, string addedLineDescription)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var updateInvoiceCommand = new SqlCommand(
            """
            UPDATE [invoices].[Invoice]
            SET Status = 'Draft',
                TotalCost = '1562.99',
                InvoiceDate = '2026-06-02',
                InvoiceNumber = @invoiceNumber,
                CompanyName = @companyName,
                Address = @address,
                CurrencyCode = 'USD',
                EmissionCategoryId = 1,
                ProjectId = (SELECT [Id] FROM [projects].[Project] WHERE Name = @projectName)
            WHERE Id = @invoiceId
            """,
            connection);
        updateInvoiceCommand.Parameters.AddWithValue("@invoiceNumber", Config.SetupInvoiceNumber1);
        updateInvoiceCommand.Parameters.AddWithValue("@companyName", Config.SetupCompanyName1);
        updateInvoiceCommand.Parameters.AddWithValue("@address", Config.SetupInvoiceAddress1);
        updateInvoiceCommand.Parameters.AddWithValue("@projectName", Config.SetupProjectName1);
        updateInvoiceCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
        await updateInvoiceCommand.ExecuteNonQueryAsync();

        await using var deleteLineItemCommand = new SqlCommand(
            """
            DELETE FROM [invoices].[InvoiceLineItem]
            WHERE InvoiceId = @invoiceId
              AND LineDescription = @lineDescription
            """,
            connection);
        deleteLineItemCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
        deleteLineItemCommand.Parameters.AddWithValue("@lineDescription", addedLineDescription);
        await deleteLineItemCommand.ExecuteNonQueryAsync();

        await using var updateLineItemCommand = new SqlCommand(
            """
            UPDATE [invoices].[InvoiceLineItem]
            SET LineDescription = @lineDescription,
                Quantity = '421.2900',
                UnitPrice = '3.710000',
                Cost = '1562.99',
                EmissionTypeId = 1,
                UnitOfMeasureId = 1
            WHERE InvoiceId = @invoiceId
            """,
            connection);
        updateLineItemCommand.Parameters.AddWithValue("@lineDescription", Config.SetupInvoiceLineDescription1);
        updateLineItemCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
        await updateLineItemCommand.ExecuteNonQueryAsync();
    }

    public static async Task DeleteInvoiceByInvoiceNumberAsync(string invoiceNumber)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var deleteLineItemsCommand = new SqlCommand(
            "DELETE FROM [invoices].[InvoiceLineItem] WHERE InvoiceId = (SELECT Id FROM [invoices].[Invoice] WHERE InvoiceNumber = @invoiceNumber)",
            connection);
        deleteLineItemsCommand.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);
        await deleteLineItemsCommand.ExecuteNonQueryAsync();

        await using var deleteInvoiceCommand = new SqlCommand(
            "DELETE FROM [invoices].[Invoice] WHERE InvoiceNumber = @invoiceNumber",
            connection);
        deleteInvoiceCommand.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);
        await deleteInvoiceCommand.ExecuteNonQueryAsync();
    }

    public static async Task DeleteImportedInvoiceByInvoiceNumberAsync(string invoiceNumber)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        object? invoiceId = null;
        object? sourceId = null;
        await using (var getIdsCommand = new SqlCommand(
            """
            SELECT [Id], [SourceId]
            FROM [invoices].[Invoice]
            WHERE [InvoiceNumber] = @invoiceNumber
            """,
            connection))
        {
            getIdsCommand.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);
            await using var reader = await getIdsCommand.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                invoiceId = reader.GetValue(0);
                sourceId = reader.IsDBNull(1) ? null : reader.GetValue(1);
            }
        }

        if (invoiceId is not null)
        {
            await using (var deleteLineRecognitionsCommand = new SqlCommand(
                """
                DELETE FROM [ingestion].[InvoiceLineRecognition]
                WHERE [InvoiceLineItemId] IN (
                    SELECT [Id] FROM [invoices].[InvoiceLineItem] WHERE [InvoiceId] = @invoiceId
                )
                """,
                connection))
            {
                deleteLineRecognitionsCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
                await deleteLineRecognitionsCommand.ExecuteNonQueryAsync();
            }

            await using (var deleteInvoiceRecognitionCommand = new SqlCommand(
                "DELETE FROM [ingestion].[InvoiceRecognition] WHERE [InvoiceId] = @invoiceId",
                connection))
            {
                deleteInvoiceRecognitionCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
                await deleteInvoiceRecognitionCommand.ExecuteNonQueryAsync();
            }

            await using (var deleteLineItemsCommand = new SqlCommand(
                "DELETE FROM [invoices].[InvoiceLineItem] WHERE InvoiceId = @invoiceId",
                connection))
            {
                deleteLineItemsCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
                await deleteLineItemsCommand.ExecuteNonQueryAsync();
            }

            await using var deleteInvoiceCommand = new SqlCommand(
                "DELETE FROM [invoices].[Invoice] WHERE Id = @invoiceId",
                connection);
            deleteInvoiceCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
            await deleteInvoiceCommand.ExecuteNonQueryAsync();
        }

        if (sourceId is not null)
        {
            await using (var deleteActivitiesCommand = new SqlCommand(
                "DELETE FROM [emissions].[Activity] WHERE [SourceId] = @sourceId",
                connection))
            {
                deleteActivitiesCommand.Parameters.AddWithValue("@sourceId", sourceId);
                await deleteActivitiesCommand.ExecuteNonQueryAsync();
            }

            await using var deleteActivitySourceCommand = new SqlCommand(
                "DELETE FROM [sources].[ActivitySource] WHERE Id = @sourceId",
                connection);
            deleteActivitySourceCommand.Parameters.AddWithValue("@sourceId", sourceId);
            await deleteActivitySourceCommand.ExecuteNonQueryAsync();
        }
    }

    public static async Task DeleteActivitySourceByCsvFileAsync(string fileName)
    {
        var filePath = Path.Combine(AppContext.BaseDirectory, "TestData", fileName);
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Test data file was not found: {filePath}");

        var fileBytes = await File.ReadAllBytesAsync(filePath);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fileBytes)).ToLowerInvariant();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var deleteActivitiesCommand = new SqlCommand(
            """
            DELETE FROM [emissions].[Activity]
            WHERE [SourceId] IN (
                SELECT [Id] FROM [sources].[ActivitySource]
                WHERE [SourceType] = 'BulkCsv'
                  AND [OriginalDocumentBlobUrl] LIKE '%' + @hash + '%'
            )
            """,
            connection))
        {
            deleteActivitiesCommand.Parameters.AddWithValue("@hash", hash);
            await deleteActivitiesCommand.ExecuteNonQueryAsync();
        }

        await using var command = new SqlCommand(
            """
            DELETE FROM [sources].[ActivitySource]
            WHERE [SourceType] = 'BulkCsv'
              AND [OriginalDocumentBlobUrl] LIKE '%' + @hash + '%'
            """,
            connection);
        command.Parameters.AddWithValue("@hash", hash);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task DeleteActivitySourceByPdfFileAsync(string fileName)
    {
        var filePath = ResolveTestDataPath(fileName);
        var fileBytes = await File.ReadAllBytesAsync(filePath);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fileBytes)).ToLowerInvariant();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var deleteActivitiesCommand = new SqlCommand(
            """
            DELETE FROM [emissions].[Activity]
            WHERE [SourceId] IN (
                SELECT [Id] FROM [sources].[ActivitySource]
                WHERE [SourceType] IN ('AiInvoice', 'UtilityBill', 'AiUtilityBill')
                  AND (
                        [OriginalDocumentBlobUrl] LIKE '%' + @hash + '%'
                     OR [OriginalDocumentBlobUrl] LIKE '%' + @fileName + '%' ESCAPE '\'
                  )
            )
            """,
            connection))
        {
            deleteActivitiesCommand.Parameters.AddWithValue("@hash", hash);
            deleteActivitiesCommand.Parameters.AddWithValue("@fileName", EscapeLikePattern(fileName));
            await deleteActivitiesCommand.ExecuteNonQueryAsync();
        }

        await using var command = new SqlCommand(
            """
            DELETE FROM [sources].[ActivitySource]
            WHERE [SourceType] IN ('AiInvoice', 'UtilityBill', 'AiUtilityBill')
              AND (
                    [OriginalDocumentBlobUrl] LIKE '%' + @hash + '%'
                 OR [OriginalDocumentBlobUrl] LIKE '%' + @fileName + '%' ESCAPE '\'
              )
            """,
            connection);
        command.Parameters.AddWithValue("@hash", hash);
        command.Parameters.AddWithValue("@fileName", EscapeLikePattern(fileName));
        await command.ExecuteNonQueryAsync();
    }

    public static async Task DeleteImportedInvoiceByPdfFileAsync(string fileName)
    {
        var filePath = ResolveTestDataPath(fileName);
        var fileBytes = await File.ReadAllBytesAsync(filePath);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fileBytes)).ToLowerInvariant();
        var likeFileName = EscapeLikePattern(fileName);

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        var sourceIds = new List<object>();
        await using (var getSourcesCommand = new SqlCommand(
            """
            SELECT [Id]
            FROM [sources].[ActivitySource]
            WHERE [SourceType] IN ('AiInvoice', 'UtilityBill', 'AiUtilityBill')
              AND (
                    [OriginalDocumentBlobUrl] LIKE '%' + @hash + '%'
                 OR [OriginalDocumentBlobUrl] LIKE '%' + @fileName + '%' ESCAPE '\'
              )
            """,
            connection))
        {
            getSourcesCommand.Parameters.AddWithValue("@hash", hash);
            getSourcesCommand.Parameters.AddWithValue("@fileName", likeFileName);
            await using var reader = await getSourcesCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                sourceIds.Add(reader.GetValue(0));
        }

        foreach (var sourceId in sourceIds)
        {
            object? invoiceId = null;
            await using (var getInvoiceCommand = new SqlCommand(
                """
                SELECT [Id]
                FROM [invoices].[Invoice]
                WHERE [SourceId] = @sourceId
                """,
                connection))
            {
                getInvoiceCommand.Parameters.AddWithValue("@sourceId", sourceId);
                invoiceId = await getInvoiceCommand.ExecuteScalarAsync();
            }

            if (invoiceId is not null && invoiceId is not DBNull)
            {
                await using (var deleteLineRecognitionsCommand = new SqlCommand(
                    """
                    DELETE FROM [ingestion].[InvoiceLineRecognition]
                    WHERE [InvoiceLineItemId] IN (
                        SELECT [Id] FROM [invoices].[InvoiceLineItem] WHERE [InvoiceId] = @invoiceId
                    )
                    """,
                    connection))
                {
                    deleteLineRecognitionsCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
                    await deleteLineRecognitionsCommand.ExecuteNonQueryAsync();
                }

                await using (var deleteInvoiceRecognitionCommand = new SqlCommand(
                    "DELETE FROM [ingestion].[InvoiceRecognition] WHERE [InvoiceId] = @invoiceId",
                    connection))
                {
                    deleteInvoiceRecognitionCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
                    await deleteInvoiceRecognitionCommand.ExecuteNonQueryAsync();
                }

                await using (var deleteLineItemsCommand = new SqlCommand(
                    "DELETE FROM [invoices].[InvoiceLineItem] WHERE InvoiceId = @invoiceId",
                    connection))
                {
                    deleteLineItemsCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
                    await deleteLineItemsCommand.ExecuteNonQueryAsync();
                }

                await using var deleteInvoiceCommand = new SqlCommand(
                    "DELETE FROM [invoices].[Invoice] WHERE Id = @invoiceId",
                    connection);
                deleteInvoiceCommand.Parameters.AddWithValue("@invoiceId", invoiceId);
                await deleteInvoiceCommand.ExecuteNonQueryAsync();
            }

            await using (var deleteActivitiesCommand = new SqlCommand(
                "DELETE FROM [emissions].[Activity] WHERE [SourceId] = @sourceId",
                connection))
            {
                deleteActivitiesCommand.Parameters.AddWithValue("@sourceId", sourceId);
                await deleteActivitiesCommand.ExecuteNonQueryAsync();
            }

            await using var deleteActivitySourceCommand = new SqlCommand(
                "DELETE FROM [sources].[ActivitySource] WHERE Id = @sourceId",
                connection);
            deleteActivitySourceCommand.Parameters.AddWithValue("@sourceId", sourceId);
            await deleteActivitySourceCommand.ExecuteNonQueryAsync();
        }
    }

    public static async Task DeleteWasteReportByExternalReferenceAsync(string externalReferenceId)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var deleteReadingsCommand = new SqlCommand(
            """
            DELETE FROM [waste].[WasteReportReading]
            WHERE SourceId = (
                SELECT Id FROM [sources].[ActivitySource]
                WHERE ExternalReferenceId = @externalReferenceId
            )
            """,
            connection))
        {
            deleteReadingsCommand.Parameters.AddWithValue("@externalReferenceId", externalReferenceId);
            await deleteReadingsCommand.ExecuteNonQueryAsync();
        }

        await using (var deleteActivitiesCommand = new SqlCommand(
            """
            DELETE FROM [emissions].[Activity]
            WHERE SourceId = (
                SELECT Id FROM [sources].[ActivitySource]
                WHERE ExternalReferenceId = @externalReferenceId
            )
            """,
            connection))
        {
            deleteActivitiesCommand.Parameters.AddWithValue("@externalReferenceId", externalReferenceId);
            await deleteActivitiesCommand.ExecuteNonQueryAsync();
        }

        await using var deleteSourceCommand = new SqlCommand(
            """
            DELETE FROM [sources].[ActivitySource]
            WHERE ExternalReferenceId = @externalReferenceId
            """,
            connection);
        deleteSourceCommand.Parameters.AddWithValue("@externalReferenceId", externalReferenceId);
        await deleteSourceCommand.ExecuteNonQueryAsync();
    }

    public static async Task DeleteTelemetryByExternalReferenceAsync(string externalReferenceId)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var deleteReadingsCommand = new SqlCommand(
            """
            DELETE FROM [telemetry].[EquipmentReading]
            WHERE SourceId = (
                SELECT Id FROM [sources].[ActivitySource]
                WHERE ExternalReferenceId = @externalReferenceId
            )
            """,
            connection))
        {
            deleteReadingsCommand.Parameters.AddWithValue("@externalReferenceId", externalReferenceId);
            await deleteReadingsCommand.ExecuteNonQueryAsync();
        }

        await using var deleteSourceCommand = new SqlCommand(
            """
            DELETE FROM [sources].[ActivitySource]
            WHERE ExternalReferenceId = @externalReferenceId
            """,
            connection);
        deleteSourceCommand.Parameters.AddWithValue("@externalReferenceId", externalReferenceId);
        await deleteSourceCommand.ExecuteNonQueryAsync();
    }

    public static async Task<IReadOnlyList<TelemetryGridDbRow>> GetTelemetryGridRowsAsync(DateTime reportingMonth)
    {
        var rows = new List<TelemetryGridDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT e.ReportingMonth, e.EquipmentTag, e.EquipmentType,
                   CONCAT_WS(' — ', p.Code, p.Name) AS Location,
                   e.OperatingHours, e.FuelType, e.CreatedAt, s.SourceType, e.Id
            FROM [telemetry].[EquipmentReading] AS e
            LEFT JOIN [projects].[Project] AS p
                ON e.ProjectId = p.Id
            LEFT JOIN [sources].[ActivitySource] AS s
                ON e.SourceId = s.Id
            WHERE e.ReportingMonth = @reportingMonth
              AND e.IsDeleted = 0
            """,
            connection);
        command.Parameters.AddWithValue("@reportingMonth", reportingMonth.Date);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var month = ReadLocalDateTime(reader.GetValue(0));
            var equipmentTag = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var equipmentType = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            var location = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
            decimal? operatingHours = reader.IsDBNull(4) ? null : Convert.ToDecimal(reader.GetValue(4));
            var fuelType = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
            DateTime? createdAt = reader.IsDBNull(6) ? null : ReadLocalDateTime(reader.GetValue(6));
            var sourceType = reader.IsDBNull(7) ? string.Empty : reader.GetValue(7).ToString()?.Trim() ?? string.Empty;
            var id = Convert.ToInt64(reader.GetValue(8));
            rows.Add(new TelemetryGridDbRow(
                month, equipmentTag, equipmentType, location, operatingHours, fuelType, createdAt, sourceType, id));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<FleetGridDbRow>> GetFleetGridRowsAsync()
    {
        var rows = new List<FleetGridDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT
                v.Id,
                v.UnitNumber,
                v.Description,
                v.Type,
                v.FuelType,
                et.DisplayName,
                pr.Code,
                pr.Name,
                p.Miles,
                p.AssignedTo
            FROM [fleet].[Vehicle] AS v
            OUTER APPLY (
                SELECT TOP (1)
                    period.ProjectId,
                    period.Miles,
                    period.AssignedTo
                FROM [fleet].[VehiclePeriod] AS period
                WHERE period.VehicleId = v.Id
                  AND period.IsDeleted = 0
                ORDER BY period.StartDate DESC, period.Id DESC
            ) AS p
            LEFT JOIN [projects].[Project] AS pr
                ON pr.Id = p.ProjectId
            LEFT JOIN [emissions].[EmissionType] AS et
                ON et.Id = v.EmissionTypeId
            WHERE v.IsDeleted = 0
            """,
            connection);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var id = Convert.ToInt64(reader.GetValue(0));
            var tag = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var description = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            var type = reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3));
            var fuelType = reader.IsDBNull(4) ? 0 : Convert.ToInt32(reader.GetValue(4));
            var emissionType = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
            var projectCode = reader.IsDBNull(6) ? string.Empty : reader.GetString(6).Trim();
            var projectName = reader.IsDBNull(7) ? string.Empty : reader.GetString(7).Trim();
            decimal? miles = reader.IsDBNull(8) ? null : Convert.ToDecimal(reader.GetValue(8));
            var assignment = reader.IsDBNull(9) ? string.Empty : reader.GetString(9).Trim();
            rows.Add(new FleetGridDbRow(
                id, tag, description, type, fuelType, emissionType, projectCode, projectName, miles, assignment));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<TelemetryGridDbRow>> GetProjectTelemetryReadingsAsync(string projectName)
    {
        var rows = new List<TelemetryGridDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT e.ReportingMonth, e.EquipmentTag, e.EquipmentType,
                   CONCAT_WS(' — ', p.Code, p.Name) AS Location,
                   e.OperatingHours, e.FuelType, e.CreatedAt, s.SourceType, e.Id
            FROM [telemetry].[EquipmentReading] AS e
            LEFT JOIN [projects].[Project] AS p
                ON e.ProjectId = p.Id
            LEFT JOIN [sources].[ActivitySource] AS s
                ON e.SourceId = s.Id
            WHERE e.IsDeleted = 0 AND p.Name = @ProjectName
            ORDER BY e.ReportingMonth, e.EquipmentTag, e.Id
            """,
            connection);
        command.Parameters.AddWithValue("@ProjectName", projectName);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var month = ReadLocalDateTime(reader.GetValue(0));
            var equipmentTag = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var equipmentType = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            var location = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
            decimal? operatingHours = reader.IsDBNull(4) ? null : Convert.ToDecimal(reader.GetValue(4));
            var fuelType = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
            DateTime? createdAt = reader.IsDBNull(6) ? null : ReadLocalDateTime(reader.GetValue(6));
            var sourceType = reader.IsDBNull(7) ? string.Empty : reader.GetValue(7).ToString()?.Trim() ?? string.Empty;
            var id = reader.IsDBNull(8) ? 0L : Convert.ToInt64(reader.GetValue(8));
            rows.Add(new TelemetryGridDbRow(
                month, equipmentTag, equipmentType, location, operatingHours, fuelType, createdAt, sourceType, id));
        }

        return rows;
    }

    public static async Task<DateTime?> GetLatestWasteReportMonthAsync()
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT MAX(ReportingMonth)
            FROM [waste].[WasteReportReading]
            WHERE IsDeleted = 0
            """,
            connection);
        var result = await command.ExecuteScalarAsync();
        if (result is null or DBNull)
            return null;

        return ReadLocalDateTime(result).Date;
    }

    public static async Task<IReadOnlyList<WasteReportGridDbRow>> GetWasteReportGridRowsAsync(DateTime reportingMonth)
    {
        var rows = new List<WasteReportGridDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT r.Id, r.TicketNumber, r.ContainerId, r.SiteName, r.SiteAddress,
                   p.Code, p.Name, r.HaulDate, r.Tonnage, e.DisplayName, r.VendorName
            FROM [waste].[WasteReportReading] AS r
            LEFT JOIN [projects].[Project] AS p
                ON r.ProjectId = p.Id
            LEFT JOIN [emissions].[EmissionType] AS e
                ON r.EmissionTypeId = e.Id
            WHERE r.IsDeleted = 0
              AND r.ReportingMonth = @reportingMonth
            """,
            connection);
        command.Parameters.AddWithValue("@reportingMonth", reportingMonth.Date);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var id = Convert.ToInt64(reader.GetValue(0));
            var ticketNumber = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var containerId = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            var siteName = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
            var siteAddress = reader.IsDBNull(4) ? string.Empty : reader.GetString(4).Trim();
            var projectCode = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
            var projectName = reader.IsDBNull(6) ? string.Empty : reader.GetString(6).Trim();
            DateTime? haulDate = reader.IsDBNull(7) ? null : ReadLocalDateTime(reader.GetValue(7));
            decimal? tonnage = reader.IsDBNull(8) ? null : Convert.ToDecimal(reader.GetValue(8));
            var emissionType = reader.IsDBNull(9) ? string.Empty : reader.GetString(9).Trim();
            var company = reader.IsDBNull(10) ? string.Empty : reader.GetString(10).Trim();
            rows.Add(new WasteReportGridDbRow(
                id, ticketNumber, containerId, siteName, siteAddress,
                projectCode, projectName, haulDate, tonnage, emissionType, company));
        }

        return rows;
    }

    public static async Task DeleteCustomFactorImportAsync(string batchId, int year = 2001)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        var batchIdValue = long.Parse(batchId);

        await using (var deleteFactorsCommand = new SqlCommand(
            """
            DELETE FROM [factors].[EmissionFactor]
            WHERE FactorLibraryVersionId IN (
                SELECT Id FROM [factors].[FactorLibraryVersion] WHERE Year = @year
            )
            """,
            connection))
        {
            deleteFactorsCommand.Parameters.AddWithValue("@year", year);
            await deleteFactorsCommand.ExecuteNonQueryAsync();
        }

        await using (var deleteLinesCommand = new SqlCommand(
            """
            DELETE FROM [factors].[FactorImportLine]
            WHERE BatchId = @batchId
            """,
            connection))
        {
            deleteLinesCommand.Parameters.AddWithValue("@batchId", batchIdValue);
            await deleteLinesCommand.ExecuteNonQueryAsync();
        }

        await using (var deleteBatchCommand = new SqlCommand(
            """
            DELETE FROM [factors].[FactorImportBatch]
            WHERE Id = @batchId
            """,
            connection))
        {
            deleteBatchCommand.Parameters.AddWithValue("@batchId", batchIdValue);
            await deleteBatchCommand.ExecuteNonQueryAsync();
        }

        await using var deleteLibraryCommand = new SqlCommand(
            """
            DELETE FROM [factors].[FactorLibraryVersion]
            WHERE Year = @year
            """,
            connection);
        deleteLibraryCommand.Parameters.AddWithValue("@year", year);
        await deleteLibraryCommand.ExecuteNonQueryAsync();
    }

    public static async Task DeleteCustomFactorImportByYearAsync(int year = 2001)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var deleteFactorsCommand = new SqlCommand(
            """
            DELETE FROM [factors].[EmissionFactor]
            WHERE FactorLibraryVersionId IN (
                SELECT Id FROM [factors].[FactorLibraryVersion] WHERE Year = @year
            )
            """,
            connection))
        {
            deleteFactorsCommand.Parameters.AddWithValue("@year", year);
            await deleteFactorsCommand.ExecuteNonQueryAsync();
        }

        await using (var deleteLinesCommand = new SqlCommand(
            """
            DELETE FROM [factors].[FactorImportLine]
            WHERE BatchId IN (
                SELECT Id FROM [factors].[FactorImportBatch] WHERE Year = @year
            )
            """,
            connection))
        {
            deleteLinesCommand.Parameters.AddWithValue("@year", year);
            await deleteLinesCommand.ExecuteNonQueryAsync();
        }

        await using (var deleteBatchesCommand = new SqlCommand(
            """
            DELETE FROM [factors].[FactorImportBatch]
            WHERE Year = @year
            """,
            connection))
        {
            deleteBatchesCommand.Parameters.AddWithValue("@year", year);
            await deleteBatchesCommand.ExecuteNonQueryAsync();
        }

        await using var deleteLibraryCommand = new SqlCommand(
            """
            DELETE FROM [factors].[FactorLibraryVersion]
            WHERE Year = @year
            """,
            connection);
        deleteLibraryCommand.Parameters.AddWithValue("@year", year);
        await deleteLibraryCommand.ExecuteNonQueryAsync();
    }

    public static async Task DeletePdfBlobByFileAsync(string fileName)
    {
        var filePath = ResolveTestDataPath(fileName);
        var fileBytes = await File.ReadAllBytesAsync(filePath);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fileBytes)).ToLowerInvariant();
        var likeFileName = EscapeLikePattern(fileName);

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        var blobUrls = new List<string>();
        await using (var command = new SqlCommand(
            """
            SELECT [OriginalDocumentBlobUrl]
            FROM [sources].[ActivitySource]
            WHERE [SourceType] IN ('AiInvoice', 'UtilityBill', 'AiUtilityBill')
              AND (
                    [OriginalDocumentBlobUrl] LIKE '%' + @hash + '%'
                 OR [OriginalDocumentBlobUrl] LIKE '%' + @fileName + '%' ESCAPE '\'
              )
            """,
            connection))
        {
            command.Parameters.AddWithValue("@hash", hash);
            command.Parameters.AddWithValue("@fileName", likeFileName);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                if (!reader.IsDBNull(0))
                {
                    var url = reader.GetString(0).Trim();
                    if (!string.IsNullOrWhiteSpace(url))
                        blobUrls.Add(url);
                }
            }
        }

        if (blobUrls.Count == 0)
        {
            blobUrls.Add(
                $"https://{Config.PdfBlobStorageAccountName}.blob.core.windows.net/{Config.PdfBlobStorageContainerName}/{hash}.pdf");
        }

        var sharedKey = await GetPdfStorageSharedKeyCredentialAsync();
        foreach (var blobUrl in blobUrls.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var blobClient = new BlobClient(new Uri(blobUrl), sharedKey);
            await blobClient.DeleteIfExistsAsync();
        }
    }

    private static async Task<StorageSharedKeyCredential> GetPdfStorageSharedKeyCredentialAsync()
    {
        if (_pdfStorageCredential is not null)
            return _pdfStorageCredential;

        await PdfStorageCredentialLock.WaitAsync();
        try
        {
            if (_pdfStorageCredential is not null)
                return _pdfStorageCredential;

            var token = await new DefaultAzureCredential().GetTokenAsync(
                new TokenRequestContext(["https://management.azure.com/.default"]));

            var listKeysUrl =
                $"https://management.azure.com/subscriptions/{Config.PdfBlobStorageSubscriptionId}" +
                $"/resourceGroups/{Config.PdfBlobStorageResourceGroup}" +
                $"/providers/Microsoft.Storage/storageAccounts/{Config.PdfBlobStorageAccountName}" +
                "/listKeys?api-version=2023-01-01";

            using var http = new HttpClient();
            using var request = new HttpRequestMessage(HttpMethod.Post, listKeysUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);

            using var response = await http.SendAsync(request);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);
            var key = doc.RootElement.GetProperty("keys")[0].GetProperty("value").GetString();
            if (string.IsNullOrWhiteSpace(key))
                throw new InvalidOperationException("Storage account key was empty.");

            _pdfStorageCredential = new StorageSharedKeyCredential(Config.PdfBlobStorageAccountName, key);
            return _pdfStorageCredential;
        }
        finally
        {
            PdfStorageCredentialLock.Release();
        }
    }

    private static string ResolveTestDataPath(string fileName)
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "TestData", fileName),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "TestData", fileName)),
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
                return candidate;
        }

        throw new FileNotFoundException($"Test data file was not found: {fileName}");
    }

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    public static async Task DeleteUnitOfMeasureByCodeAsync(string code)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "DELETE FROM [emissions].[UnitOfMeasure] WHERE Code = @code",
            connection);
        command.Parameters.AddWithValue("@code", code);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<object> GetUnitOfMeasureIdByCodeAsync(string code)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT [Id] FROM [emissions].[UnitOfMeasure] WHERE Code = @code",
            connection);
        command.Parameters.AddWithValue("@code", code);

        var result = await command.ExecuteScalarAsync();
        if (result is null or DBNull)
            throw new InvalidOperationException($"Unit of measure '{code}' was not found.");

        return result;
    }

    public static async Task<(int? Dimension, decimal? ScaleToCanonical)> GetUnitOfMeasureDimensionAndScaleAsync(object id)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT [Dimension], [ScaleToCanonical] FROM [emissions].[UnitOfMeasure] WHERE Id = @id",
            connection);
        command.Parameters.AddWithValue("@id", id);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            throw new InvalidOperationException($"Unit of measure id '{id}' was not found.");

        int? dimension = reader.IsDBNull(0) ? null : reader.GetInt32(0);
        decimal? scaleToCanonical = reader.IsDBNull(1) ? null : reader.GetDecimal(1);
        return (dimension, scaleToCanonical);
    }

    public static async Task<IReadOnlyList<UnitGridRow>> GetUnitGridRowsAsync()
    {
        var rows = new List<UnitGridRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT Code, DisplayName, Symbol, Dimension, ScaleToCanonical
            FROM [emissions].[UnitOfMeasure]
            WHERE IsDeleted = 0
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var code = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var displayName = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var symbol = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            int? dimension = reader.IsDBNull(3) ? null : Convert.ToInt32(reader.GetValue(3));
            decimal? scale = reader.IsDBNull(4) ? null : Convert.ToDecimal(reader.GetValue(4));
            rows.Add(new UnitGridRow(code, displayName, symbol, dimension, scale));
        }

        return rows;
    }

    public static async Task RestoreUnitOfMeasureAsync(
        object id,
        string code,
        string displayName,
        string symbol,
        int? dimension = null,
        decimal? scaleToCanonical = null)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [emissions].[UnitOfMeasure]
            SET Code = @code,
                DisplayName = @displayName,
                Symbol = @symbol,
                Dimension = @dimension,
                ScaleToCanonical = @scaleToCanonical
            WHERE Id = @id
            """,
            connection);
        command.Parameters.AddWithValue("@code", code);
        command.Parameters.AddWithValue("@displayName", displayName);
        command.Parameters.AddWithValue("@symbol", symbol);
        command.Parameters.AddWithValue("@dimension", dimension is null ? DBNull.Value : dimension);
        command.Parameters.AddWithValue("@scaleToCanonical", scaleToCanonical is null ? DBNull.Value : scaleToCanonical);
        command.Parameters.AddWithValue("@id", id);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task RestoreUnitOfMeasureByCodeAsync(string code)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "UPDATE [emissions].[UnitOfMeasure] SET IsDeleted = 0 WHERE Code = @code",
            connection);
        command.Parameters.AddWithValue("@code", code);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task DeleteEmissionTypeByCodeAsync(string code)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "DELETE FROM [emissions].[EmissionType] WHERE Code = @code",
            connection);
        command.Parameters.AddWithValue("@code", code);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<object> GetEmissionTypeIdByCodeAsync(string code)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT [Id] FROM [emissions].[EmissionType] WHERE Code = @code",
            connection);
        command.Parameters.AddWithValue("@code", code);

        var result = await command.ExecuteScalarAsync();
        if (result is null or DBNull)
            throw new InvalidOperationException($"Emission type '{code}' was not found.");

        return result;
    }

    public static async Task RestoreEmissionTypeAsync(object id, string code, string displayName, string defaultUnitCode, string defaultEmissionCategory)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [emissions].[EmissionType]
            SET Code = @code,
                DisplayName = @displayName,
                DefaultUnitOfMeasureId = (SELECT [Id] FROM [emissions].[UnitOfMeasure] WHERE Code = @defaultUnitCode),
                DefaultCategoryId = (
                    SELECT [Id]
                    FROM [emissions].[EmissionCategory]
                    WHERE CONCAT(DisplayName, ' (Scope ', CAST(GhgScope AS varchar(10)), ')') = @defaultEmissionCategory
                )
            WHERE Id = @id
            """,
            connection);
        command.Parameters.AddWithValue("@code", code);
        command.Parameters.AddWithValue("@displayName", displayName);
        command.Parameters.AddWithValue("@defaultUnitCode", defaultUnitCode);
        command.Parameters.AddWithValue("@defaultEmissionCategory", defaultEmissionCategory);
        command.Parameters.AddWithValue("@id", id);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<IReadOnlyList<EmissionCategoryGridRow>> GetEmissionCategoryGridRowsAsync()
    {
        var rows = new List<EmissionCategoryGridRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT DisplayName, GhgScope
            FROM [emissions].[EmissionCategory]
            WHERE IsDeleted = 0
            ORDER BY DisplayName
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var displayName = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var ghgScope = reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1));
            rows.Add(new EmissionCategoryGridRow(displayName, ghgScope));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<EmissionTypeGridRow>> GetEmissionTypeGridRowsAsync()
    {
        var rows = new List<EmissionTypeGridRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT e.Code, e.DisplayName, CONCAT_WS(' — ', u.Code, u.DisplayName) AS [Default Unit]
            FROM [emissions].[EmissionType] AS e
            LEFT JOIN [emissions].[UnitOfMeasure] AS u
                ON e.DefaultUnitOfMeasureId = u.Id
            WHERE e.IsDeleted = 0
            ORDER BY e.Code
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var code = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var displayName = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var defaultUnit = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            rows.Add(new EmissionTypeGridRow(code, displayName, defaultUnit));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<FactorImportBatchGridDbRow>> GetFactorImportBatchGridRowsAsync()
    {
        var rows = new List<FactorImportBatchGridDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT b.Id, b.Source, b.Year, v.Label, COUNT(i.Id) AS N, b.CreatedAt
            FROM [factors].[FactorImportBatch] AS b
            LEFT JOIN [factors].[FactorLibraryVersion] AS v
                ON b.FactorLibraryVersionId = v.Id
            LEFT JOIN [factors].[FactorImportLine] AS i
                ON b.Id = i.BatchId
                AND i.IsDeleted = 0
            WHERE b.IsDeleted = 0
            GROUP BY b.Id, b.Source, b.Year, v.Label, b.CreatedAt
            ORDER BY b.Id DESC
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var id = Convert.ToInt64(reader.GetValue(0));
            var source = FormatFactorImportSource(reader.GetValue(1));
            int? year = reader.IsDBNull(2) ? null : Convert.ToInt32(reader.GetValue(2));
            var library = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
            var lines = Convert.ToInt32(reader.GetValue(4));
            var createdAt = ReadLocalDateTime(reader.GetValue(5));
            rows.Add(new FactorImportBatchGridDbRow(id, source, year, library, lines, createdAt));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<InvoiceGridDbRow>> GetInvoiceGridRowsAsync()
    {
        var rows = new List<InvoiceGridDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.Id, p.Name, i.InvoiceNumber, i.CompanyName, i.InvoiceDate, i.Status, i.CreatedAt,
                   CASE i.Status
                       WHEN 'Approved' THEN i.ApprovedAt
                       WHEN 'Rejected' THEN i.UpdatedAt
                   END AS ApproveDate,
                   s.SourceType
            FROM [invoices].[Invoice] AS i
            FULL JOIN [ingestion].[InvoiceRecognition] AS r
                ON i.Id = r.InvoiceId
            LEFT JOIN [projects].[Project] AS p
                ON i.ProjectId = p.Id
            LEFT JOIN [sources].[ActivitySource] AS s
                ON i.SourceId = s.Id
            WHERE i.IsDeleted = 0
              AND (r.DocumentKindId != 2 OR r.DocumentKindId IS NULL)
            ORDER BY i.InvoiceDate DESC, i.CreatedAt DESC, i.Id DESC
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var id = Convert.ToInt64(reader.GetValue(0));
            var project = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var invoiceNumber = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            var company = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
            DateTime? invoiceDate = reader.IsDBNull(4) ? null : ReadLocalDateTime(reader.GetValue(4));
            var status = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
            DateTime? importDate = reader.IsDBNull(6) ? null : ReadLocalDateTime(reader.GetValue(6));
            DateTime? approveDate = reader.IsDBNull(7) ? null : ReadLocalDateTime(reader.GetValue(7));
            var source = reader.IsDBNull(8) ? string.Empty : reader.GetValue(8).ToString()?.Trim() ?? string.Empty;
            rows.Add(new InvoiceGridDbRow(id, project, invoiceNumber, company, invoiceDate, status, importDate, approveDate, source));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<UtilityBillGridDbRow>> GetUtilityBillGridRowsAsync()
    {
        var rows = new List<UtilityBillGridDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.Id, p.Name, i.CompanyName, i.InvoiceDate, i.Status, i.CreatedAt,
                   CASE i.Status
                       WHEN 'Approved' THEN i.ApprovedAt
                       WHEN 'Rejected' THEN i.UpdatedAt
                   END AS ApproveDate,
                   s.SourceType
            FROM [invoices].[Invoice] AS i
            FULL JOIN [ingestion].[InvoiceRecognition] AS r
                ON i.Id = r.InvoiceId
            LEFT JOIN [projects].[Project] AS p
                ON i.ProjectId = p.Id
            LEFT JOIN [sources].[ActivitySource] AS s
                ON i.SourceId = s.Id
            WHERE i.IsDeleted = 0
              AND r.DocumentKindId = 2
            ORDER BY i.InvoiceDate DESC, i.CreatedAt DESC, i.Id DESC
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var id = Convert.ToInt64(reader.GetValue(0));
            var project = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            var company = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            DateTime? billDate = reader.IsDBNull(3) ? null : ReadLocalDateTime(reader.GetValue(3));
            var status = reader.IsDBNull(4) ? string.Empty : reader.GetString(4).Trim();
            DateTime? importDate = reader.IsDBNull(5) ? null : ReadLocalDateTime(reader.GetValue(5));
            DateTime? approveDate = reader.IsDBNull(6) ? null : ReadLocalDateTime(reader.GetValue(6));
            var source = reader.IsDBNull(7) ? string.Empty : reader.GetValue(7).ToString()?.Trim() ?? string.Empty;
            rows.Add(new UtilityBillGridDbRow(id, project, company, billDate, status, importDate, approveDate, source));
        }

        return rows;
    }

    public static async Task<UtilityBillViewHeaderRow> GetUtilityBillViewHeaderAsync(string companyName, DateTime billDate)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.CompanyName, i.Address, p.Name AS Project, i.InvoiceDate AS BillDate,
                   CONCAT_WS(' ', i.TotalCost, i.CurrencyCode) AS Total
            FROM [invoices].[Invoice] AS i
            LEFT JOIN [projects].[Project] AS p
                ON i.ProjectId = p.Id
            WHERE i.CompanyName = @companyName
              AND CAST(i.InvoiceDate AS date) = @billDate
            """,
            connection);
        command.Parameters.AddWithValue("@companyName", companyName);
        command.Parameters.AddWithValue("@billDate", billDate.Date);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            throw new InvalidOperationException($"Utility bill for '{companyName}' on {billDate:yyyy-MM-dd} was not found.");

        var company = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
        var address = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
        var project = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
        DateTime? invoiceDate = reader.IsDBNull(3) ? null : ReadLocalDateTime(reader.GetValue(3));
        var total = reader.IsDBNull(4) ? string.Empty : reader.GetValue(4).ToString()?.Trim() ?? string.Empty;
        return new UtilityBillViewHeaderRow(company, address, project, invoiceDate, total);
    }

    public static async Task<UtilityBillEditHeaderRow> GetUtilityBillEditHeaderAsync(string companyName, DateTime billDate)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.CompanyName, i.Address, p.Name AS Project, i.InvoiceDate AS BillDate,
                   i.TotalCost, i.CurrencyCode
            FROM [invoices].[Invoice] AS i
            LEFT JOIN [projects].[Project] AS p
                ON i.ProjectId = p.Id
            WHERE i.CompanyName = @companyName
              AND CAST(i.InvoiceDate AS date) = @billDate
            """,
            connection);
        command.Parameters.AddWithValue("@companyName", companyName);
        command.Parameters.AddWithValue("@billDate", billDate.Date);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            throw new InvalidOperationException($"Utility bill for '{companyName}' on {billDate:yyyy-MM-dd} was not found.");

        var company = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
        var address = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
        var project = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
        DateTime? invoiceDate = reader.IsDBNull(3) ? null : ReadLocalDateTime(reader.GetValue(3));
        decimal? totalCost = reader.IsDBNull(4) ? null : Convert.ToDecimal(reader.GetValue(4));
        var currencyCode = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
        return new UtilityBillEditHeaderRow(company, address, project, invoiceDate, totalCost, currencyCode);
    }

    public static async Task<IReadOnlyList<UtilityBillEditLineItemRow>> GetUtilityBillEditLineItemsAsync(string companyName, DateTime billDate)
    {
        var rows = new List<UtilityBillEditLineItemRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.LinePosition, i.LineDescription, i.Quantity, i.Cost,
                   CONCAT(u.DisplayName, ' (', u.Code, ')') AS Unit,
                   t.DisplayName AS EmissionType,
                   CONCAT(c.DisplayName, ' (Scope ', c.GhgScope, ')') AS EmissionCategory
            FROM [invoices].[InvoiceLineItem] AS i
            LEFT JOIN [emissions].[EmissionType] AS t
                ON i.EmissionTypeId = t.Id
            LEFT JOIN [emissions].[UnitOfMeasure] AS u
                ON i.UnitOfMeasureId = u.Id
            LEFT JOIN [emissions].[EmissionCategory] AS c
                ON i.CategoryId = c.Id
            WHERE i.InvoiceId = (
                SELECT Id
                FROM [invoices].[Invoice]
                WHERE CompanyName = @companyName
                  AND CAST(InvoiceDate AS date) = @billDate
            )
            ORDER BY i.LinePosition
            """,
            connection);
        command.Parameters.AddWithValue("@companyName", companyName);
        command.Parameters.AddWithValue("@billDate", billDate.Date);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var linePosition = Convert.ToInt32(reader.GetValue(0));
            var description = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            decimal? quantity = reader.IsDBNull(2) ? null : Convert.ToDecimal(reader.GetValue(2));
            decimal? cost = reader.IsDBNull(3) ? null : Convert.ToDecimal(reader.GetValue(3));
            var unit = reader.IsDBNull(4) ? string.Empty : reader.GetString(4).Trim();
            var emissionType = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
            var emissionCategory = reader.IsDBNull(6) ? string.Empty : reader.GetString(6).Trim();
            rows.Add(new UtilityBillEditLineItemRow(linePosition, description, quantity, cost, unit, emissionType, emissionCategory));
        }

        return rows;
    }

    public static async Task<UtilityBillEditSnapshot> GetUtilityBillEditSnapshotAsync(string companyName, DateTime billDate)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        long invoiceId;
        string company;
        string address;
        long? projectId;
        DateTime? invoiceDate;
        decimal? totalCost;
        string currencyCode;
        long? emissionCategoryId;

        await using (var command = new SqlCommand(
            """
            SELECT i.Id, i.CompanyName, i.Address, i.ProjectId, i.InvoiceDate, i.TotalCost, i.CurrencyCode, i.EmissionCategoryId
            FROM [invoices].[Invoice] AS i
            INNER JOIN [ingestion].[InvoiceRecognition] AS r
                ON i.Id = r.InvoiceId
            WHERE i.CompanyName = @companyName
              AND CAST(i.InvoiceDate AS date) = @billDate
              AND i.IsDeleted = 0
              AND r.DocumentKindId = 2
            """,
            connection))
        {
            command.Parameters.AddWithValue("@companyName", companyName);
            command.Parameters.AddWithValue("@billDate", billDate.Date);
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                throw new InvalidOperationException($"Utility bill for '{companyName}' on {billDate:yyyy-MM-dd} was not found.");

            invoiceId = Convert.ToInt64(reader.GetValue(0));
            company = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            address = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            projectId = reader.IsDBNull(3) ? null : Convert.ToInt64(reader.GetValue(3));
            invoiceDate = reader.IsDBNull(4) ? null : ReadLocalDateTime(reader.GetValue(4));
            totalCost = reader.IsDBNull(5) ? null : Convert.ToDecimal(reader.GetValue(5));
            currencyCode = reader.IsDBNull(6) ? string.Empty : reader.GetString(6).Trim();
            emissionCategoryId = reader.IsDBNull(7) ? null : Convert.ToInt64(reader.GetValue(7));
        }

        var lines = new List<UtilityBillEditLineSnapshot>();
        await using (var command = new SqlCommand(
            """
            SELECT Id, LinePosition, LineDescription, Quantity, UnitPrice, Cost, EmissionTypeId, UnitOfMeasureId, CategoryId
            FROM [invoices].[InvoiceLineItem]
            WHERE InvoiceId = @invoiceId
            ORDER BY LinePosition
            """,
            connection))
        {
            command.Parameters.AddWithValue("@invoiceId", invoiceId);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lines.Add(new UtilityBillEditLineSnapshot(
                    Convert.ToInt64(reader.GetValue(0)),
                    Convert.ToInt32(reader.GetValue(1)),
                    reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim(),
                    reader.IsDBNull(3) ? null : Convert.ToDecimal(reader.GetValue(3)),
                    reader.IsDBNull(4) ? null : Convert.ToDecimal(reader.GetValue(4)),
                    reader.IsDBNull(5) ? null : Convert.ToDecimal(reader.GetValue(5)),
                    reader.IsDBNull(6) ? null : Convert.ToInt64(reader.GetValue(6)),
                    reader.IsDBNull(7) ? null : Convert.ToInt64(reader.GetValue(7)),
                    reader.IsDBNull(8) ? null : Convert.ToInt64(reader.GetValue(8))));
            }
        }

        return new UtilityBillEditSnapshot(
            invoiceId,
            company,
            address,
            projectId,
            invoiceDate,
            totalCost,
            currencyCode,
            emissionCategoryId,
            lines);
    }

    public static async Task RestoreUtilityBillEditSnapshotAsync(UtilityBillEditSnapshot snapshot)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var command = new SqlCommand(
            """
            UPDATE [invoices].[Invoice]
            SET CompanyName = @companyName,
                Address = @address,
                ProjectId = @projectId,
                InvoiceDate = @billDate,
                TotalCost = @totalCost,
                CurrencyCode = @currencyCode,
                EmissionCategoryId = @emissionCategoryId,
                Status = 'Draft'
            WHERE Id = @invoiceId
            """,
            connection))
        {
            command.Parameters.AddWithValue("@companyName", snapshot.CompanyName);
            command.Parameters.AddWithValue("@address", snapshot.Address);
            command.Parameters.AddWithValue("@projectId", (object?)snapshot.ProjectId ?? DBNull.Value);
            command.Parameters.AddWithValue("@billDate", (object?)snapshot.BillDate?.Date ?? DBNull.Value);
            command.Parameters.AddWithValue("@totalCost", (object?)snapshot.TotalCost ?? DBNull.Value);
            command.Parameters.AddWithValue("@currencyCode", snapshot.CurrencyCode);
            command.Parameters.AddWithValue("@emissionCategoryId", (object?)snapshot.EmissionCategoryId ?? DBNull.Value);
            command.Parameters.AddWithValue("@invoiceId", snapshot.InvoiceId);
            await command.ExecuteNonQueryAsync();
        }

        if (snapshot.Lines.Count > 0)
        {
            var keepParameters = snapshot.Lines.Select((_, index) => $"@keep{index}").ToArray();
            var keepClause = string.Join(", ", keepParameters);

            await using (var command = new SqlCommand(
                $"""
                DELETE FROM [ingestion].[InvoiceLineRecognition]
                WHERE InvoiceLineItemId IN (
                    SELECT Id
                    FROM [invoices].[InvoiceLineItem]
                    WHERE InvoiceId = @invoiceId
                      AND Id NOT IN ({keepClause})
                )
                """,
                connection))
            {
                command.Parameters.AddWithValue("@invoiceId", snapshot.InvoiceId);
                for (var i = 0; i < snapshot.Lines.Count; i++)
                    command.Parameters.AddWithValue(keepParameters[i], snapshot.Lines[i].Id);
                await command.ExecuteNonQueryAsync();
            }

            await using (var command = new SqlCommand(
                $"""
                DELETE FROM [invoices].[InvoiceLineItem]
                WHERE InvoiceId = @invoiceId
                  AND Id NOT IN ({keepClause})
                """,
                connection))
            {
                command.Parameters.AddWithValue("@invoiceId", snapshot.InvoiceId);
                for (var i = 0; i < snapshot.Lines.Count; i++)
                    command.Parameters.AddWithValue(keepParameters[i], snapshot.Lines[i].Id);
                await command.ExecuteNonQueryAsync();
            }
        }

        foreach (var line in snapshot.Lines)
        {
            await using var command = new SqlCommand(
                """
                UPDATE [invoices].[InvoiceLineItem]
                SET LinePosition = @linePosition,
                    LineDescription = @lineDescription,
                    Quantity = @quantity,
                    UnitPrice = @unitPrice,
                    Cost = @cost,
                    EmissionTypeId = @emissionTypeId,
                    UnitOfMeasureId = @unitOfMeasureId,
                    CategoryId = @categoryId
                WHERE Id = @id
                """,
                connection);
            command.Parameters.AddWithValue("@linePosition", line.LinePosition);
            command.Parameters.AddWithValue("@lineDescription", line.LineDescription);
            command.Parameters.AddWithValue("@quantity", (object?)line.Quantity ?? DBNull.Value);
            command.Parameters.AddWithValue("@unitPrice", (object?)line.UnitPrice ?? DBNull.Value);
            command.Parameters.AddWithValue("@cost", (object?)line.Cost ?? DBNull.Value);
            command.Parameters.AddWithValue("@emissionTypeId", (object?)line.EmissionTypeId ?? DBNull.Value);
            command.Parameters.AddWithValue("@unitOfMeasureId", (object?)line.UnitOfMeasureId ?? DBNull.Value);
            command.Parameters.AddWithValue("@categoryId", (object?)line.CategoryId ?? DBNull.Value);
            command.Parameters.AddWithValue("@id", line.Id);
            var updated = await command.ExecuteNonQueryAsync();
            if (updated == 0)
                throw new InvalidOperationException($"Utility bill line {line.Id} was not restored.");
        }
    }

    public static async Task<IReadOnlyList<UtilityBillViewLineItemRow>> GetUtilityBillViewLineItemsAsync(string companyName, DateTime billDate)
    {
        var rows = new List<UtilityBillViewLineItemRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.LinePosition, i.LineDescription, i.Quantity, i.Cost, t.DisplayName, c.DisplayName,
                   CONCAT(u.DisplayName, ' (', u.Code, ')') AS Unit,
                   o.Name AS Office
            FROM [invoices].[InvoiceLineItem] AS i
            LEFT JOIN [emissions].[EmissionType] AS t
                ON i.EmissionTypeId = t.Id
            LEFT JOIN [emissions].[EmissionCategory] AS c
                ON i.CategoryId = c.Id
            LEFT JOIN [emissions].[UnitOfMeasure] AS u
                ON i.UnitOfMeasureId = u.Id
            LEFT JOIN [projects].[Office] AS o
                ON i.OfficeId = o.Id
            WHERE i.InvoiceId = (
                SELECT Id
                FROM [invoices].[Invoice]
                WHERE CompanyName = @companyName
                  AND CAST(InvoiceDate AS date) = @billDate
            )
            ORDER BY i.LinePosition
            """,
            connection);
        command.Parameters.AddWithValue("@companyName", companyName);
        command.Parameters.AddWithValue("@billDate", billDate.Date);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var linePosition = Convert.ToInt32(reader.GetValue(0));
            var description = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            decimal? quantity = reader.IsDBNull(2) ? null : Convert.ToDecimal(reader.GetValue(2));
            decimal? cost = reader.IsDBNull(3) ? null : Convert.ToDecimal(reader.GetValue(3));
            var emissionType = reader.IsDBNull(4) ? string.Empty : reader.GetString(4).Trim();
            var category = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
            var unit = reader.IsDBNull(6) ? string.Empty : reader.GetString(6).Trim();
            var office = reader.IsDBNull(7) ? string.Empty : reader.GetString(7).Trim();
            rows.Add(new UtilityBillViewLineItemRow(linePosition, description, quantity, cost, emissionType, category, unit, office));
        }

        return rows;
    }

    public static async Task<InvoiceViewHeaderRow> GetInvoiceViewHeaderAsync(string companyName, string invoiceNumber)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.CompanyName, i.Address, p.Name AS Project, i.InvoiceDate,
                   c.DisplayName AS EmissionCategory, CONCAT_WS(' ', i.TotalCost, i.CurrencyCode) AS Total
            FROM [invoices].[Invoice] AS i
            LEFT JOIN [projects].[Project] AS p
                ON i.ProjectId = p.Id
            LEFT JOIN [emissions].[EmissionCategory] AS c
                ON i.EmissionCategoryId = c.Id
            WHERE i.CompanyName = @companyName
              AND i.InvoiceNumber = @invoiceNumber
            """,
            connection);
        command.Parameters.AddWithValue("@companyName", companyName);
        command.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            throw new InvalidOperationException($"Invoice '{invoiceNumber}' for '{companyName}' was not found.");

        var company = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
        var address = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
        var project = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
        DateTime? invoiceDate = reader.IsDBNull(3) ? null : ReadLocalDateTime(reader.GetValue(3));
        var emissionCategory = reader.IsDBNull(4) ? string.Empty : reader.GetString(4).Trim();
        var total = reader.IsDBNull(5) ? string.Empty : reader.GetValue(5).ToString()?.Trim() ?? string.Empty;
        return new InvoiceViewHeaderRow(company, address, project, invoiceDate, emissionCategory, total);
    }

    public static async Task<InvoiceEditHeaderRow> GetInvoiceEditHeaderAsync(string companyName, string invoiceNumber)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.InvoiceNumber, i.CompanyName, i.Address, p.Name AS Project, i.InvoiceDate,
                   CONCAT(c.DisplayName, ' (Scope ', c.GhgScope, ')') AS EmissionCategory,
                   i.TotalCost, i.CurrencyCode
            FROM [invoices].[Invoice] AS i
            LEFT JOIN [projects].[Project] AS p
                ON i.ProjectId = p.Id
            LEFT JOIN [emissions].[EmissionCategory] AS c
                ON i.EmissionCategoryId = c.Id
            WHERE i.CompanyName = @companyName
              AND i.InvoiceNumber = @invoiceNumber
            """,
            connection);
        command.Parameters.AddWithValue("@companyName", companyName);
        command.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            throw new InvalidOperationException($"Invoice '{invoiceNumber}' for '{companyName}' was not found.");

        var number = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
        var company = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
        var address = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
        var project = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
        DateTime? invoiceDate = reader.IsDBNull(4) ? null : ReadLocalDateTime(reader.GetValue(4));
        var emissionCategory = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
        decimal? totalCost = reader.IsDBNull(6) ? null : Convert.ToDecimal(reader.GetValue(6));
        var currencyCode = reader.IsDBNull(7) ? string.Empty : reader.GetString(7).Trim();
        return new InvoiceEditHeaderRow(number, company, address, project, invoiceDate, emissionCategory, totalCost, currencyCode);
    }

    public static async Task<IReadOnlyList<InvoiceViewLineItemRow>> GetInvoiceViewLineItemsAsync(string companyName, string invoiceNumber)
    {
        var rows = new List<InvoiceViewLineItemRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.LinePosition, i.LineDescription, i.Quantity, i.UnitPrice, i.Cost,
                   t.DisplayName AS EmissionType, CONCAT(u.DisplayName, ' (', u.Code, ')') AS Unit,
                   o.Name AS Office
            FROM [invoices].[InvoiceLineItem] AS i
            LEFT JOIN [emissions].[EmissionType] AS t
                ON i.EmissionTypeId = t.Id
            LEFT JOIN [emissions].[UnitOfMeasure] AS u
                ON i.UnitOfMeasureId = u.Id
            LEFT JOIN [projects].[Office] AS o
                ON i.OfficeId = o.Id
            WHERE i.InvoiceId = (
                SELECT Id
                FROM [invoices].[Invoice]
                WHERE CompanyName = @companyName
                  AND InvoiceNumber = @invoiceNumber
            )
            ORDER BY i.LinePosition
            """,
            connection);
        command.Parameters.AddWithValue("@companyName", companyName);
        command.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var linePosition = Convert.ToInt32(reader.GetValue(0));
            var description = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            decimal? quantity = reader.IsDBNull(2) ? null : Convert.ToDecimal(reader.GetValue(2));
            decimal? unitPrice = reader.IsDBNull(3) ? null : Convert.ToDecimal(reader.GetValue(3));
            decimal? cost = reader.IsDBNull(4) ? null : Convert.ToDecimal(reader.GetValue(4));
            var emissionType = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
            var unit = reader.IsDBNull(6) ? string.Empty : reader.GetString(6).Trim();
            var office = reader.IsDBNull(7) ? string.Empty : reader.GetString(7).Trim();
            rows.Add(new InvoiceViewLineItemRow(linePosition, description, quantity, unitPrice, cost, emissionType, unit, office));
        }

        return rows;
    }

    private static string FormatFactorImportSource(object value) => value switch
    {
        string text => text.Trim(),
        _ => Convert.ToInt32(value) switch
        {
            0 => "EPA",
            1 => "DEFRA",
            2 => "CUSTOM",
            var other => other.ToString(),
        },
    };

    private static DateTime ReadLocalDateTime(object value) => value switch
    {
        DateTimeOffset offset => offset.LocalDateTime,
        DateTime dateTime when dateTime.Kind == DateTimeKind.Utc => dateTime.ToLocalTime(),
        DateTime dateTime => dateTime,
        _ => Convert.ToDateTime(value),
    };

    public static async Task<object> GetEmissionCategoryIdByDisplayNameAsync(string displayName)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT [Id] FROM [emissions].[EmissionCategory] WHERE [DisplayName] = @displayName",
            connection);
        command.Parameters.AddWithValue("@displayName", displayName);

        var result = await command.ExecuteScalarAsync();
        if (result is null or DBNull)
            throw new InvalidOperationException($"Emission category '{displayName}' was not found.");

        return result;
    }

    public static async Task RestoreEmissionCategoryAsync(object id, string displayName, int ghgScope)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [emissions].[EmissionCategory]
            SET [DisplayName] = @displayName,
                [GhgScope] = @ghgScope
            WHERE [Id] = @id
            """,
            connection);
        command.Parameters.AddWithValue("@displayName", displayName);
        command.Parameters.AddWithValue("@ghgScope", ghgScope);
        command.Parameters.AddWithValue("@id", id);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task RestoreEmissionTypeByCodeAsync(string code)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "UPDATE [emissions].[EmissionType] SET IsDeleted = 0 WHERE Code = @code",
            connection);
        command.Parameters.AddWithValue("@code", code);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<IReadOnlyList<UnitAliasGridRow>> GetUnitAliasGridRowsAsync()
    {
        var rows = new List<UnitAliasGridRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT a.AliasText, CONCAT_WS(' — ', u.Code, u.DisplayName) AS Resolves
            FROM [emissions].[ReferenceAlias] AS a
            LEFT JOIN [emissions].[UnitOfMeasure] AS u
                ON a.UnitOfMeasureId = u.Id
            WHERE a.IsDeleted = 0 AND a.TargetEntityType = 0
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var aliasText = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var resolvesTo = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            rows.Add(new UnitAliasGridRow(aliasText, resolvesTo));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<EmissionTypeAliasGridRow>> GetEmissionTypeAliasGridRowsAsync()
    {
        var rows = new List<EmissionTypeAliasGridRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT a.Context, a.AliasText, a.FactorSource, CONCAT_WS(' — ', u.Code, u.DisplayName) AS Resolves
            FROM [emissions].[ReferenceAlias] AS a
            LEFT JOIN [emissions].[EmissionType] AS u
                ON a.EmissionTypeId = u.Id
            WHERE a.IsDeleted = 0 AND a.TargetEntityType = 1
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var context = reader.IsDBNull(0) ? 0 : Convert.ToInt32(reader.GetValue(0));
            var aliasText = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            int? factorSource = reader.IsDBNull(2) ? null : Convert.ToInt32(reader.GetValue(2));
            var resolvesTo = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
            rows.Add(new EmissionTypeAliasGridRow(context, aliasText, factorSource, resolvesTo));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<UnitAliasGridRow>> GetProjectAliasGridRowsAsync()
    {
        var rows = new List<UnitAliasGridRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT a.AliasText, CONCAT_WS(' — ', u.Code, u.Name) AS Resolves
            FROM [emissions].[ReferenceAlias] AS a
            LEFT JOIN [projects].[Project] AS u
                ON a.ProjectId = u.Id
            WHERE a.IsDeleted = 0 AND a.TargetEntityType = 2
            ORDER BY a.AliasText
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var aliasText = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var resolvesTo = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            rows.Add(new UnitAliasGridRow(aliasText, resolvesTo));
        }

        return rows;
    }

    public static async Task DeleteReferenceAliasByAliasTextAsync(string aliasText)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "DELETE FROM [emissions].[ReferenceAlias] WHERE AliasText = @aliasText",
            connection);
        command.Parameters.AddWithValue("@aliasText", aliasText);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<object> GetReferenceAliasIdByAliasTextAsync(string aliasText)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT [Id] FROM [emissions].[ReferenceAlias] WHERE AliasText = @aliasText",
            connection);
        command.Parameters.AddWithValue("@aliasText", aliasText);

        var result = await command.ExecuteScalarAsync();
        if (result is null or DBNull)
            throw new InvalidOperationException($"Reference alias '{aliasText}' was not found.");

        return result;
    }

    public static async Task RestoreReferenceAliasUnitAsync(object id, string aliasText, string unitOfMeasureCode)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [emissions].[ReferenceAlias]
            SET AliasText = @aliasText,
                UnitOfMeasureId = (SELECT [Id] FROM [emissions].[UnitOfMeasure] WHERE Code = @unitOfMeasureCode)
            WHERE Id = @id
            """,
            connection);
        command.Parameters.AddWithValue("@aliasText", aliasText);
        command.Parameters.AddWithValue("@unitOfMeasureCode", unitOfMeasureCode);
        command.Parameters.AddWithValue("@id", id);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task RestoreReferenceAliasEmissionTypeAsync(object id, string aliasText, string emissionTypeCode)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [emissions].[ReferenceAlias]
            SET AliasText = @aliasText,
                EmissionTypeId = (SELECT [Id] FROM [emissions].[EmissionType] WHERE Code = @emissionTypeCode)
            WHERE Id = @id
            """,
            connection);
        command.Parameters.AddWithValue("@aliasText", aliasText);
        command.Parameters.AddWithValue("@emissionTypeCode", emissionTypeCode);
        command.Parameters.AddWithValue("@id", id);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task RestoreReferenceAliasFactorAsync(
        object id,
        string aliasText,
        string emissionTypeCode,
        int factorSource = 0)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [emissions].[ReferenceAlias]
            SET AliasText = @aliasText,
                EmissionTypeId = (SELECT [Id] FROM [emissions].[EmissionType] WHERE Code = @emissionTypeCode),
                FactorSource = @factorSource
            WHERE Id = @id
            """,
            connection);
        command.Parameters.AddWithValue("@aliasText", aliasText);
        command.Parameters.AddWithValue("@emissionTypeCode", emissionTypeCode);
        command.Parameters.AddWithValue("@factorSource", factorSource);
        command.Parameters.AddWithValue("@id", id);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task EnsureSetupProjectAliasAsync()
    {
        var isDeleted = await TryGetProjectIsDeletedByNameAsync(Config.SetupProjectName1);
        if (isDeleted is null)
            await CreateSetupTestProjectAsync();
        else if (isDeleted == true)
            await RestoreProjectByNameAsync(Config.SetupProjectName1);

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [emissions].[ReferenceAlias]
            SET IsDeleted = 0,
                AliasText = @aliasText,
                ProjectId = (
                    SELECT TOP (1) [Id]
                    FROM [projects].[Project]
                    WHERE [Name] = @projectName AND [IsDeleted] = 0)
            WHERE AliasText = @aliasText
               OR AliasText = @aliasText + N' UPDATED'
            """,
            connection);
        command.Parameters.AddWithValue("@aliasText", Config.SetupAliasProject1);
        command.Parameters.AddWithValue("@projectName", Config.SetupProjectName1);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task RestoreReferenceAliasProjectAsync(object id, string aliasText, string projectName)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE [emissions].[ReferenceAlias]
            SET AliasText = @aliasText,
                ProjectId = (SELECT [Id] FROM [projects].[Project] WHERE Name = @projectName)
            WHERE Id = @id
            """,
            connection);
        command.Parameters.AddWithValue("@aliasText", aliasText);
        command.Parameters.AddWithValue("@projectName", projectName);
        command.Parameters.AddWithValue("@id", id);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task EnsureSetupUnitAliasAsync()
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var restoreCommand = new SqlCommand(
            """
            UPDATE [emissions].[ReferenceAlias]
            SET IsDeleted = 0,
                AliasText = @aliasText,
                UnitOfMeasureId = (SELECT [Id] FROM [emissions].[UnitOfMeasure] WHERE Code = @unitCode),
                EmissionTypeId = NULL,
                FactorSource = NULL
            WHERE UnitOfMeasureId IS NOT NULL
              AND (
                    UnitOfMeasureId = (SELECT [Id] FROM [emissions].[UnitOfMeasure] WHERE Code = @unitCode)
                 OR AliasText = @aliasText
                 OR AliasText = @aliasText + N' UPDATED'
              )
            """,
            connection))
        {
            restoreCommand.Parameters.AddWithValue("@aliasText", Config.SetupAliasUnit);
            restoreCommand.Parameters.AddWithValue("@unitCode", Config.SetupCode1);
            var updated = await restoreCommand.ExecuteNonQueryAsync();
            if (updated > 0)
                return;
        }

        await using var insertCommand = new SqlCommand(
            """
            INSERT INTO [emissions].[ReferenceAlias]
                (AliasText, UnitOfMeasureId, IsDeleted)
            VALUES
                (@aliasText, (SELECT [Id] FROM [emissions].[UnitOfMeasure] WHERE Code = @unitCode), 0)
            """,
            connection);
        insertCommand.Parameters.AddWithValue("@aliasText", Config.SetupAliasUnit);
        insertCommand.Parameters.AddWithValue("@unitCode", Config.SetupCode1);
        await insertCommand.ExecuteNonQueryAsync();
    }

    public static async Task EnsureSetupEmissionTypeAliasAsync()
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using (var restoreCommand = new SqlCommand(
            """
            UPDATE [emissions].[ReferenceAlias]
            SET IsDeleted = 0,
                AliasText = @aliasText,
                EmissionTypeId = (SELECT [Id] FROM [emissions].[EmissionType] WHERE Code = @emissionTypeCode),
                UnitOfMeasureId = NULL,
                FactorSource = NULL
            WHERE UnitOfMeasureId IS NULL
              AND (
                    AliasText = @aliasText
                 OR AliasText = @aliasText + N' UPDATED'
                 OR (
                        EmissionTypeId = (SELECT [Id] FROM [emissions].[EmissionType] WHERE Code = @emissionTypeCode)
                    AND FactorSource IS NULL
                    AND AliasText LIKE N'DONT DELETE ALIAS EMISSION TYPE%'
                    )
              )
            """,
            connection))
        {
            restoreCommand.Parameters.AddWithValue("@aliasText", Config.SetupAliasEmissionType);
            restoreCommand.Parameters.AddWithValue("@emissionTypeCode", Config.SetupCode1);
            var updated = await restoreCommand.ExecuteNonQueryAsync();
            if (updated > 0)
                return;
        }

        await using var insertCommand = new SqlCommand(
            """
            INSERT INTO [emissions].[ReferenceAlias]
                (AliasText, EmissionTypeId, IsDeleted)
            VALUES
                (@aliasText, (SELECT [Id] FROM [emissions].[EmissionType] WHERE Code = @emissionTypeCode), 0)
            """,
            connection);
        insertCommand.Parameters.AddWithValue("@aliasText", Config.SetupAliasEmissionType);
        insertCommand.Parameters.AddWithValue("@emissionTypeCode", Config.SetupCode1);
        await insertCommand.ExecuteNonQueryAsync();
    }

    public static async Task RestoreReferenceAliasByAliasTextAsync(string aliasText)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "UPDATE [emissions].[ReferenceAlias] SET IsDeleted = 0 WHERE AliasText = @aliasText",
            connection);
        command.Parameters.AddWithValue("@aliasText", aliasText);
        await command.ExecuteNonQueryAsync();
    }

    public static Task<decimal> GetTotalCarbonEmissionsTonnesAsync() =>
        GetTotalCarbonEmissionsTonnesAsync(year: null);

    public static async Task<decimal> GetTotalCarbonEmissionsTonnesAsync(
        int? year,
        string? projectName = null,
        bool excludeProject = false)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            WITH DedupedActivity AS (
                SELECT
                    a.ProjectId,
                    a.CategoryId,
                    a.TypeId,
                    a.Quantity,
                    a.ActivityDate,
                    CASE
                        WHEN u.Code = N'USD' THEN ROW_NUMBER() OVER (
                            PARTITION BY a.ProjectId, a.TypeId, a.Quantity
                            ORDER BY a.ActivityDate DESC, a.Id DESC)
                        ELSE 1
                    END AS SpendDuplicateRank
                FROM emissions.Activity AS a
                LEFT JOIN emissions.EmissionType AS spendType
                    ON spendType.Id = a.TypeId AND spendType.IsDeleted = 0
                LEFT JOIN emissions.UnitOfMeasure AS u
                    ON u.Id = spendType.DefaultUnitOfMeasureId
                WHERE a.IsDeleted = 0
            ),
            ActivityTotals AS (
                SELECT
                    a.CategoryId,
                    COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) AS Co2eTonnes
                FROM projects.Project AS p
                INNER JOIN DedupedActivity AS a
                    ON a.ProjectId = p.Id
                    AND a.SpendDuplicateRank = 1
                    AND (@Year IS NULL OR a.ActivityDate >= DATEFROMPARTS(@Year, 1, 1))
                    AND a.ActivityDate <= CASE
                        WHEN @Year IS NULL OR @Year = YEAR(GETUTCDATE()) THEN CAST(GETUTCDATE() AS date)
                        ELSE DATEFROMPARTS(@Year, 12, 31)
                    END
                LEFT JOIN emissions.EmissionType AS t ON t.Id = a.TypeId AND t.IsDeleted = 0
                LEFT JOIN factors.FactorLibraryVersion AS flv
                    ON flv.IsDeleted = 0
                    AND flv.Year = YEAR(a.ActivityDate)
                LEFT JOIN factors.EmissionFactor AS ef
                    ON ef.FactorLibraryVersionId = flv.Id
                    AND ef.TypeId = t.Id
                    AND ef.UnitOfMeasureId = t.DefaultUnitOfMeasureId
                    AND ef.IsDeleted = 0
                WHERE p.IsDeleted = 0
                  AND (
                        @ProjectName IS NULL
                        OR (@ExcludeProject = 0 AND p.Name = @ProjectName)
                        OR (@ExcludeProject = 1 AND p.Name <> @ProjectName)
                      )
                GROUP BY a.CategoryId
            )
            SELECT
                COALESCE(SUM(totals.Co2eTonnes), 0) AS Co2eTonnes
            FROM emissions.EmissionCategory AS ec
            LEFT JOIN ActivityTotals AS totals ON totals.CategoryId = ec.Id
            WHERE ec.IsDeleted = 0;
            """,
            connection);
        command.Parameters.AddWithValue("@Year", (object?)year ?? DBNull.Value);
        command.Parameters.AddWithValue("@ProjectName", (object?)projectName ?? DBNull.Value);
        command.Parameters.AddWithValue("@ExcludeProject", excludeProject);

        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? 0m : Convert.ToDecimal(result);
    }

    public static async Task<decimal> GetCarbonEmissionsTonnesByScopeAsync(
        int? year,
        int ghgScope,
        string? projectName = null,
        bool excludeProject = false)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            DECLARE @PeriodStart date = IIF(@Year IS NULL, NULL, DATEFROMPARTS(@Year, 1, 1));
            DECLARE @PeriodEnd   date = IIF(@Year IS NULL OR @Year = YEAR(GETUTCDATE()),
                                            CAST(GETUTCDATE() AS date),
                                            DATEFROMPARTS(@Year, 12, 31));

            WITH DedupedActivity AS (
                SELECT
                    a.ProjectId,
                    a.CategoryId,
                    a.TypeId,
                    a.Quantity,
                    a.ActivityDate,
                    CASE
                        WHEN u.Code = N'USD' THEN ROW_NUMBER() OVER (
                            PARTITION BY a.ProjectId, a.TypeId, a.Quantity
                            ORDER BY a.ActivityDate DESC, a.Id DESC)
                        ELSE 1
                    END AS SpendDuplicateRank
                FROM emissions.Activity AS a
                LEFT JOIN emissions.EmissionType AS spendType
                    ON spendType.Id = a.TypeId AND spendType.IsDeleted = 0
                LEFT JOIN emissions.UnitOfMeasure AS u
                    ON u.Id = spendType.DefaultUnitOfMeasureId
                WHERE a.IsDeleted = 0
            ),
            ActivityTotals AS (
                SELECT
                    a.CategoryId,
                    COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) AS Co2eTonnes
                FROM projects.Project AS p
                INNER JOIN DedupedActivity AS a
                    ON a.ProjectId = p.Id
                    AND a.SpendDuplicateRank = 1
                    AND (@PeriodStart IS NULL OR a.ActivityDate >= @PeriodStart)
                    AND a.ActivityDate <= @PeriodEnd
                LEFT JOIN emissions.EmissionType AS t ON t.Id = a.TypeId AND t.IsDeleted = 0
                LEFT JOIN factors.FactorLibraryVersion AS flv
                    ON flv.IsDeleted = 0
                    AND flv.Year = YEAR(a.ActivityDate)
                LEFT JOIN factors.EmissionFactor AS ef
                    ON ef.FactorLibraryVersionId = flv.Id
                    AND ef.TypeId = t.Id
                    AND ef.UnitOfMeasureId = t.DefaultUnitOfMeasureId
                    AND ef.IsDeleted = 0
                WHERE p.IsDeleted = 0
                  AND (
                        @ProjectName IS NULL
                        OR (@ExcludeProject = 0 AND p.Name = @ProjectName)
                        OR (@ExcludeProject = 1 AND p.Name <> @ProjectName)
                      )
                GROUP BY a.CategoryId
            )
            SELECT COALESCE(SUM(COALESCE(totals.Co2eTonnes, 0)), 0) AS Co2eTonnes
            FROM emissions.EmissionCategory AS ec
            LEFT JOIN ActivityTotals AS totals ON totals.CategoryId = ec.Id
            WHERE ec.IsDeleted = 0 AND ec.GhgScope = @GhgScope;
            """,
            connection);
        command.Parameters.AddWithValue("@Year", (object?)year ?? DBNull.Value);
        command.Parameters.AddWithValue("@GhgScope", ghgScope);
        command.Parameters.AddWithValue("@ProjectName", (object?)projectName ?? DBNull.Value);
        command.Parameters.AddWithValue("@ExcludeProject", excludeProject);

        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? 0m : Convert.ToDecimal(result);
    }

    public static async Task<int> GetTotalActiveProjectsCountAsync()
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT COUNT(*)
            FROM [projects].[Project]
            WHERE IsActive = 1 AND IsDeleted = 0
            """,
            connection);

        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? 0 : Convert.ToInt32(result);
    }

    public static async Task<int> GetReportingActiveProjectsCountAsync()
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT COALESCE(SUM(CASE WHEN reporting.ProjectId IS NOT NULL THEN 1 ELSE 0 END), 0) AS Reporting
            FROM projects.Project AS p
            LEFT JOIN (
                SELECT DISTINCT a.ProjectId
                FROM emissions.Activity AS a
                WHERE a.IsDeleted = 0
            ) AS reporting ON reporting.ProjectId = p.Id
            WHERE p.IsDeleted = 0
              AND p.IsActive = 1
            """,
            connection);

        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? 0 : Convert.ToInt32(result);
    }

    public static async Task<IReadOnlyList<object>> GetInactiveProjectIdsAsync()
    {
        var ids = new List<object>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT Id
            FROM [projects].[Project]
            WHERE IsActive = 0
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(0))
                ids.Add(reader.GetValue(0));
        }

        return ids;
    }

    public static async Task DeactivateAllProjectsAsync()
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "UPDATE [projects].[Project] SET IsActive = 0",
            connection);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task RestoreActiveProjectsExceptAsync(IReadOnlyList<object> inactiveProjectIds)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        if (inactiveProjectIds.Count == 0)
        {
            await using var restoreAllCommand = new SqlCommand(
                "UPDATE [projects].[Project] SET IsActive = 1",
                connection);
            await restoreAllCommand.ExecuteNonQueryAsync();
            return;
        }

        var parameterNames = inactiveProjectIds
            .Select((_, index) => $"@id{index}")
            .ToList();
        await using var command = new SqlCommand(
            $"""
            UPDATE [projects].[Project]
            SET IsActive = 1
            WHERE Id NOT IN ({string.Join(", ", parameterNames)})
            """,
            connection);

        for (var i = 0; i < inactiveProjectIds.Count; i++)
            command.Parameters.AddWithValue(parameterNames[i], inactiveProjectIds[i]);

        await command.ExecuteNonQueryAsync();
    }

    public static async Task<IReadOnlyList<ActiveProjectEmissionsRow>> GetTopActiveProjectsByEmissionsAsync(int limit = 9)
    {
        var rows = new List<ActiveProjectEmissionsRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            WITH DedupedActivity AS (
                SELECT
                    a.Id,
                    a.ProjectId,
                    a.TypeId,
                    a.Quantity,
                    a.ActivityDate,
                    CASE
                        WHEN u.Code = N'USD' THEN ROW_NUMBER() OVER (
                            PARTITION BY a.ProjectId, a.TypeId, a.Quantity
                            ORDER BY a.ActivityDate DESC, a.Id DESC)
                        ELSE 1
                    END AS SpendDuplicateRank
                FROM emissions.Activity AS a
                LEFT JOIN emissions.EmissionType AS spendType
                    ON spendType.Id = a.TypeId AND spendType.IsDeleted = 0
                LEFT JOIN emissions.UnitOfMeasure AS u
                    ON u.Id = spendType.DefaultUnitOfMeasureId
                WHERE a.IsDeleted = 0
            )
            SELECT TOP (@Limit)
                p.Name,
                COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) AS TotalCo2eTonnes
            FROM projects.Project AS p
            LEFT JOIN DedupedActivity AS a
                ON a.ProjectId = p.Id
                AND a.SpendDuplicateRank = 1
            LEFT JOIN emissions.EmissionType AS t ON t.Id = a.TypeId AND t.IsDeleted = 0
            OUTER APPLY (
                SELECT TOP (1) efMatch.Co2eTonnesPerActivityUnit
                FROM factors.EmissionFactor AS efMatch
                INNER JOIN factors.FactorLibraryVersion AS flv
                    ON flv.Id = efMatch.FactorLibraryVersionId
                    AND flv.IsDeleted = 0
                WHERE efMatch.IsDeleted = 0
                  AND efMatch.TypeId = t.Id
                  AND efMatch.UnitOfMeasureId = t.DefaultUnitOfMeasureId
                  AND flv.Year = YEAR(a.ActivityDate)
                ORDER BY efMatch.Id
            ) AS ef
            WHERE p.IsDeleted = 0
              AND p.IsActive = 1
            GROUP BY p.Id, p.Code, p.Name, p.ProjectType, p.StartDate, p.CompletionDate
            HAVING COUNT(a.Id) > 0
            ORDER BY TotalCo2eTonnes DESC, p.Name ASC;
            """,
            connection);
        command.Parameters.AddWithValue("@Limit", limit);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var name = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var tonnes = reader.IsDBNull(1) ? 0m : reader.GetDecimal(1);
            rows.Add(new ActiveProjectEmissionsRow(name, tonnes));
        }

        return rows;
    }

    public static Task<decimal?> GetActiveProjectTotalCo2eTonnesAsync(string projectName) =>
        GetActiveProjectTotalCo2eTonnesAsync(projectName, null);

    public static async Task<decimal?> GetActiveProjectTotalCo2eTonnesAsync(string projectName, int? year)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT TOP (8)
                p.Name,
                COALESCE(SUM(a.Quantity * exactFactor.Co2eTonnesPerActivityUnit), 0) AS TotalCo2eTonnes
            FROM projects.Project AS p
            LEFT JOIN emissions.Activity AS a
                ON a.ProjectId = p.Id AND a.IsDeleted = 0
                AND (@year IS NULL OR YEAR(a.ActivityDate) = @year)
            LEFT JOIN emissions.EmissionType AS t ON t.Id = a.TypeId AND t.IsDeleted = 0
            OUTER APPLY (
                SELECT TOP (1) ef.Co2eTonnesPerActivityUnit
                FROM factors.EmissionFactor AS ef
                INNER JOIN factors.FactorLibraryVersion AS flv
                    ON flv.Id = ef.FactorLibraryVersionId
                    AND flv.IsDeleted = 0
                WHERE ef.IsDeleted = 0
                  AND ef.TypeId = t.Id
                  AND ef.UnitOfMeasureId = t.DefaultUnitOfMeasureId
                  AND flv.Year = YEAR(a.ActivityDate)
                ORDER BY ef.Id
            ) AS exactFactor
            WHERE p.IsDeleted = 0
              AND p.IsActive = 1
              AND p.Name = @projectName
            GROUP BY p.Id, p.Code, p.Name, p.ProjectType, p.StartDate, p.CompletionDate
            """,
            connection);
        command.Parameters.AddWithValue("@projectName", projectName);
        command.Parameters.Add(new SqlParameter("@year", System.Data.SqlDbType.Int)
        {
            Value = year.HasValue ? year.Value : DBNull.Value,
        });

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync() || reader.IsDBNull(1))
            return null;

        return reader.GetDecimal(1);
    }

    public static Task<decimal> GetProjectScopeTotalCo2eTonnesAsync(string projectName, int ghgScope) =>
        GetProjectScopeTotalCo2eTonnesAsync(projectName, ghgScope, null);

    public static async Task<decimal> GetProjectScopeTotalCo2eTonnesAsync(string projectName, int ghgScope, int? year)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            $"""
            DECLARE @ProjectId bigint =
                (SELECT TOP (1) Id
                 FROM projects.Project
                 WHERE IsDeleted = 0
                   AND Name LIKE @projectName);

            SELECT
                COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) AS ScopeTotalCo2eTonnes
            FROM projects.Project AS p
            INNER JOIN emissions.Activity AS a
                ON a.ProjectId = p.Id
                AND a.IsDeleted = 0
                AND (@year IS NULL OR YEAR(a.ActivityDate) = @year)
            INNER JOIN emissions.EmissionCategory AS ec
                ON ec.Id = a.CategoryId
                AND ec.IsDeleted = 0
            INNER JOIN emissions.EmissionType AS t
                ON t.Id = a.TypeId
                AND t.IsDeleted = 0
            {FactorLibraryJoinSql}
            WHERE p.IsDeleted = 0
              AND p.Id = @ProjectId
              AND ec.GhgScope = @ghgScope;
            """,
            connection);
        command.Parameters.AddWithValue("@projectName", $"%{projectName}%");
        command.Parameters.AddWithValue("@ghgScope", ghgScope);
        command.Parameters.Add(new SqlParameter("@year", System.Data.SqlDbType.Int)
        {
            Value = year.HasValue ? year.Value : DBNull.Value,
        });

        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? 0m : Convert.ToDecimal(result);
    }

    public static Task<IReadOnlyList<ProjectScopeEmissionTypeRow>> GetProjectScopeEmissionTypesAsync(
        string projectName,
        int ghgScope) =>
        GetProjectScopeEmissionTypesAsync(projectName, ghgScope, null);

    public static async Task<IReadOnlyList<ProjectScopeEmissionTypeRow>> GetProjectScopeEmissionTypesAsync(
        string projectName,
        int ghgScope,
        int? year)
    {
        var rows = new List<ProjectScopeEmissionTypeRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            $"""
            DECLARE @ProjectId bigint =
                (SELECT TOP (1) Id
                 FROM projects.Project
                 WHERE IsDeleted = 0
                   AND Name LIKE @projectName);

            WITH Rated AS (
                SELECT
                    t.DisplayName AS TypeName,
                    u.Symbol AS UnitSymbol,
                    u.DisplayName AS UnitName,
                    a.Quantity,
                    ef.Id AS FactorId,
                    ef.Co2eTonnesPerActivityUnit,
                    o.AreaSquareFeet,
                    ROW_NUMBER() OVER (
                        PARTITION BY t.Id, a.OfficeId
                        ORDER BY CASE WHEN ef.Id IS NOT NULL THEN 0 ELSE 1 END, a.Id
                    ) AS OfficeSequence
                FROM projects.Project AS p
                INNER JOIN emissions.Activity AS a
                    ON a.ProjectId = p.Id
                    AND a.IsDeleted = 0
                    AND (@year IS NULL OR YEAR(a.ActivityDate) = @year)
                INNER JOIN emissions.EmissionCategory AS ec
                    ON ec.Id = a.CategoryId
                    AND ec.IsDeleted = 0
                INNER JOIN emissions.EmissionType AS t
                    ON t.Id = a.TypeId
                    AND t.IsDeleted = 0
                INNER JOIN emissions.UnitOfMeasure AS u
                    ON u.Id = t.DefaultUnitOfMeasureId
                LEFT JOIN projects.Office AS o
                    ON o.Id = a.OfficeId
                    AND o.IsDeleted = 0
                {FactorLibraryJoinSql}
                WHERE p.IsDeleted = 0
                  AND p.Id = @ProjectId
                  AND ec.GhgScope = @ghgScope
            )
            SELECT
                TypeName,
                CASE
                    WHEN UnitName = N'Square foot'
                    THEN COALESCE(SUM(CASE WHEN FactorId IS NOT NULL AND OfficeSequence = 1 THEN AreaSquareFeet ELSE 0 END), 0)
                    ELSE COALESCE(SUM(CASE WHEN FactorId IS NOT NULL THEN Quantity ELSE 0 END), 0)
                END AS Quantity,
                COALESCE(SUM(Quantity * Co2eTonnesPerActivityUnit), 0) AS Co2eTonnes,
                UnitSymbol
            FROM Rated
            GROUP BY TypeName, UnitName, UnitSymbol
            HAVING COALESCE(SUM(Quantity * Co2eTonnesPerActivityUnit), 0) > 0
            ORDER BY TypeName;
            """,
            connection);
        command.Parameters.AddWithValue("@projectName", $"%{projectName}%");
        command.Parameters.AddWithValue("@ghgScope", ghgScope);
        command.Parameters.Add(new SqlParameter("@year", System.Data.SqlDbType.Int)
        {
            Value = year.HasValue ? year.Value : DBNull.Value,
        });

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var typeName = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var quantity = reader.IsDBNull(1) ? 0m : Convert.ToDecimal(reader.GetValue(1));
            var tonnes = reader.IsDBNull(2) ? 0m : Convert.ToDecimal(reader.GetValue(2));
            var unitSymbol = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
            rows.Add(new ProjectScopeEmissionTypeRow(typeName, quantity, tonnes, unitSymbol));
        }

        return rows;
    }

    private const string FactorLibraryJoinSql =
        """
        OUTER APPLY (
            SELECT TOP (1) efMatch.Id, efMatch.Co2eTonnesPerActivityUnit
            FROM factors.EmissionFactor AS efMatch
            INNER JOIN factors.FactorLibraryVersion AS flv
                ON flv.Id = efMatch.FactorLibraryVersionId
                AND flv.IsDeleted = 0
            WHERE efMatch.IsDeleted = 0
              AND efMatch.TypeId = t.Id
              AND efMatch.UnitOfMeasureId = t.DefaultUnitOfMeasureId
              AND flv.Year = YEAR(a.ActivityDate)
            ORDER BY efMatch.Id
        ) AS ef
        """;

    public static async Task<IReadOnlyList<string>> GetActivityYearsAsync()
    {
        var years = new List<string>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT DISTINCT YEAR(ActivityDate) AS ActivityYear
            FROM [emissions].[Activity] WHERE IsDeleted=0
            ORDER BY ActivityYear DESC
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(0))
                years.Add(reader.GetInt32(0).ToString());
        }

        return years;
    }

    public static async Task<IReadOnlyList<string>> GetProjectActivityYearsAsync(string projectName)
    {
        var years = new List<string>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT DISTINCT YEAR(a.ActivityDate) AS ActivityYear
            FROM [emissions].[Activity] AS a
            INNER JOIN [projects].[Project] AS p
                ON a.ProjectId = p.Id
            WHERE a.IsDeleted = 0
              AND p.IsDeleted = 0
              AND p.Name LIKE @ProjectName
            ORDER BY ActivityYear DESC
            """,
            connection);
        command.Parameters.AddWithValue("@ProjectName", $"%{projectName}%");
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(0))
                years.Add(reader.GetInt32(0).ToString());
        }

        return years;
    }

    public static async Task<IReadOnlyList<ChartMonthEmissionsRow>> GetChartScopeMonthlyEmissionsAsync(
        int year,
        int ghgScope,
        string? projectName = null,
        bool excludeProject = false)
    {
        var rows = new List<ChartMonthEmissionsRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            DECLARE @PeriodStart date = DATEFROMPARTS(@Year, 1, 1);
            DECLARE @PeriodEnd   date = IIF(@Year = YEAR(GETUTCDATE()),
                                            CAST(GETUTCDATE() AS date),
                                            DATEFROMPARTS(@Year, 12, 31));

            WITH DedupedActivity AS (
                SELECT
                    a.ProjectId,
                    a.CategoryId,
                    a.TypeId,
                    a.Quantity,
                    a.ActivityDate,
                    CASE
                        WHEN u.Code = N'USD' THEN ROW_NUMBER() OVER (
                            PARTITION BY a.ProjectId, a.TypeId, a.Quantity
                            ORDER BY a.ActivityDate DESC, a.Id DESC)
                        ELSE 1
                    END AS SpendDuplicateRank
                FROM emissions.Activity AS a
                LEFT JOIN emissions.EmissionType AS spendType
                    ON spendType.Id = a.TypeId AND spendType.IsDeleted = 0
                LEFT JOIN emissions.UnitOfMeasure AS u
                    ON u.Id = spendType.DefaultUnitOfMeasureId
                WHERE a.IsDeleted = 0
            )
            SELECT
                CAST(MONTH(a.ActivityDate) AS tinyint) AS Month,
                COALESCE(SUM(CASE WHEN u.Code = N'USD' THEN 0 ELSE a.Quantity * ef.Co2eTonnesPerActivityUnit END), 0) AS DirectTonnes,
                COALESCE(SUM(CASE WHEN u.Code = N'USD' THEN a.Quantity * ef.Co2eTonnesPerActivityUnit END), 0) AS SpendTonnes
            FROM projects.Project AS p
            INNER JOIN DedupedActivity AS a
                ON a.ProjectId = p.Id
                AND a.SpendDuplicateRank = 1
                AND a.ActivityDate >= @PeriodStart
                AND a.ActivityDate <= @PeriodEnd
            INNER JOIN emissions.EmissionCategory AS ec
                ON ec.Id = a.CategoryId AND ec.IsDeleted = 0
            LEFT JOIN emissions.EmissionType AS t ON t.Id = a.TypeId AND t.IsDeleted = 0
            LEFT JOIN emissions.UnitOfMeasure AS u ON u.Id = t.DefaultUnitOfMeasureId
            LEFT JOIN factors.FactorLibraryVersion AS flv
                ON flv.IsDeleted = 0
                AND flv.Year = YEAR(a.ActivityDate)
            LEFT JOIN factors.EmissionFactor AS ef
                ON ef.FactorLibraryVersionId = flv.Id
                AND ef.TypeId = t.Id
                AND ef.UnitOfMeasureId = t.DefaultUnitOfMeasureId
                AND ef.IsDeleted = 0
            WHERE p.IsDeleted = 0 AND ec.GhgScope = @GhgScope
              AND (
                    @ProjectName IS NULL
                    OR (@ExcludeProject = 0 AND p.Name = @ProjectName)
                    OR (@ExcludeProject = 1 AND p.Name <> @ProjectName)
                  )
            GROUP BY MONTH(a.ActivityDate)
            ORDER BY Month;
            """,
            connection);
        command.Parameters.AddWithValue("@Year", year);
        command.Parameters.AddWithValue("@GhgScope", ghgScope);
        command.Parameters.AddWithValue("@ProjectName", (object?)projectName ?? DBNull.Value);
        command.Parameters.AddWithValue("@ExcludeProject", excludeProject);
        await using var reader = await command.ExecuteReaderAsync();

        var directByMonth = new Dictionary<int, decimal>();
        var spendTonnes = 0m;
        while (await reader.ReadAsync())
        {
            var month = Convert.ToInt32(reader.GetValue(0));
            var direct = reader.IsDBNull(1) ? 0m : Convert.ToDecimal(reader.GetValue(1));
            var spend = reader.IsDBNull(2) ? 0m : Convert.ToDecimal(reader.GetValue(2));
            if (direct > 0m)
                directByMonth[month] = direct;
            spendTonnes += spend;
        }

        if (spendTonnes == 0m)
        {
            foreach (var month in directByMonth.Keys.OrderBy(month => month))
                rows.Add(new ChartMonthEmissionsRow(month, directByMonth[month]));
            return rows;
        }

        // Spend recorded on a single date is shown as a daily share of the whole calendar year.
        var daysInYear = DateTime.IsLeapYear(year) ? 366m : 365m;
        for (var month = 1; month <= 12; month++)
        {
            directByMonth.TryGetValue(month, out var direct);
            var tonnes = direct + spendTonnes * DateTime.DaysInMonth(year, month) / daysInYear;
            if (tonnes > 0m)
                rows.Add(new ChartMonthEmissionsRow(month, tonnes));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<ChartYearEmissionsRow>> GetChartScopeYearlyEmissionsAsync(
        int ghgScope,
        string? projectName = null,
        bool excludeProject = false)
    {
        var rows = new List<ChartYearEmissionsRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            WITH DedupedActivity AS (
                SELECT
                    a.ProjectId,
                    a.CategoryId,
                    a.TypeId,
                    a.Quantity,
                    a.ActivityDate,
                    CASE
                        WHEN u.Code = N'USD' THEN ROW_NUMBER() OVER (
                            PARTITION BY a.ProjectId, a.TypeId, a.Quantity
                            ORDER BY a.ActivityDate DESC, a.Id DESC)
                        ELSE 1
                    END AS SpendDuplicateRank
                FROM emissions.Activity AS a
                LEFT JOIN emissions.EmissionType AS spendType
                    ON spendType.Id = a.TypeId AND spendType.IsDeleted = 0
                LEFT JOIN emissions.UnitOfMeasure AS u
                    ON u.Id = spendType.DefaultUnitOfMeasureId
                WHERE a.IsDeleted = 0
            )
            SELECT
                YEAR(a.ActivityDate) AS ActivityYear,
                COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) AS Co2eTonnes
            FROM projects.Project AS p
            INNER JOIN DedupedActivity AS a
                ON a.ProjectId = p.Id
                AND a.SpendDuplicateRank = 1
                AND a.ActivityDate <= CAST(GETUTCDATE() AS date)
            INNER JOIN emissions.EmissionCategory AS ec
                ON ec.Id = a.CategoryId AND ec.IsDeleted = 0
            LEFT JOIN emissions.EmissionType AS t ON t.Id = a.TypeId AND t.IsDeleted = 0
            LEFT JOIN factors.FactorLibraryVersion AS flv
                ON flv.IsDeleted = 0
                AND flv.Year = YEAR(a.ActivityDate)
            LEFT JOIN factors.EmissionFactor AS ef
                ON ef.FactorLibraryVersionId = flv.Id
                AND ef.TypeId = t.Id
                AND ef.UnitOfMeasureId = t.DefaultUnitOfMeasureId
                AND ef.IsDeleted = 0
            WHERE p.IsDeleted = 0 AND ec.GhgScope = @GhgScope
              AND (
                    @ProjectName IS NULL
                    OR (@ExcludeProject = 0 AND p.Name = @ProjectName)
                    OR (@ExcludeProject = 1 AND p.Name <> @ProjectName)
                  )
            GROUP BY YEAR(a.ActivityDate)
            HAVING COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) > 0
            ORDER BY ActivityYear;
            """,
            connection);
        command.Parameters.AddWithValue("@GhgScope", ghgScope);
        command.Parameters.AddWithValue("@ProjectName", (object?)projectName ?? DBNull.Value);
        command.Parameters.AddWithValue("@ExcludeProject", excludeProject);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var year = Convert.ToInt32(reader.GetValue(0));
            var tonnes = reader.IsDBNull(1) ? 0m : Convert.ToDecimal(reader.GetValue(1));
            rows.Add(new ChartYearEmissionsRow(year, tonnes));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<ChartMonthEmissionsRow>> GetProjectChartScopeMonthlyEmissionsAsync(
        string projectName,
        int year,
        int ghgScope)
    {
        var rows = new List<ChartMonthEmissionsRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            $"""
            DECLARE @PeriodStart date = DATEFROMPARTS(@Year, 1, 1);
            DECLARE @PeriodEnd   date = IIF(@Year = YEAR(GETUTCDATE()),
                                            CAST(GETUTCDATE() AS date),
                                            DATEFROMPARTS(@Year, 12, 31));

            SELECT
                CAST(MONTH(a.ActivityDate) AS tinyint) AS Month,
                COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) AS Co2eTonnes
            FROM projects.Project AS p
            INNER JOIN emissions.Activity AS a
                ON a.ProjectId = p.Id AND a.IsDeleted = 0
                AND a.ActivityDate >= @PeriodStart
                AND a.ActivityDate <= @PeriodEnd
            INNER JOIN emissions.EmissionCategory AS ec
                ON ec.Id = a.CategoryId AND ec.IsDeleted = 0
            LEFT JOIN emissions.EmissionType AS t ON t.Id = a.TypeId AND t.IsDeleted = 0
            {FactorLibraryJoinSql}
            WHERE p.IsDeleted = 0
              AND p.Name LIKE @ProjectName
              AND ec.GhgScope = @GhgScope
            GROUP BY ec.GhgScope, MONTH(a.ActivityDate)
            HAVING COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) > 0
            ORDER BY Month;
            """,
            connection);
        command.Parameters.AddWithValue("@ProjectName", $"%{projectName}%");
        command.Parameters.AddWithValue("@Year", year);
        command.Parameters.AddWithValue("@GhgScope", ghgScope);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var month = Convert.ToInt32(reader.GetValue(0));
            var tonnes = reader.IsDBNull(1) ? 0m : Convert.ToDecimal(reader.GetValue(1));
            rows.Add(new ChartMonthEmissionsRow(month, tonnes));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<ChartYearEmissionsRow>> GetProjectChartScopeYearlyEmissionsAsync(
        string projectName,
        int ghgScope)
    {
        var rows = new List<ChartYearEmissionsRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            $"""
            DECLARE @Today date = CAST(GETUTCDATE() AS date);

            SELECT
                YEAR(a.ActivityDate) AS ActivityYear,
                COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) AS Co2eTonnes
            FROM projects.Project AS p
            INNER JOIN emissions.Activity AS a
                ON a.ProjectId = p.Id AND a.IsDeleted = 0
                AND a.ActivityDate <= @Today
            INNER JOIN emissions.EmissionCategory AS ec
                ON ec.Id = a.CategoryId AND ec.IsDeleted = 0
            LEFT JOIN emissions.EmissionType AS t ON t.Id = a.TypeId AND t.IsDeleted = 0
            {FactorLibraryJoinSql}
            WHERE p.IsDeleted = 0
              AND p.Name LIKE @ProjectName
              AND ec.GhgScope = @GhgScope
            GROUP BY YEAR(a.ActivityDate)
            HAVING COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) > 0
            ORDER BY ActivityYear;
            """,
            connection);
        command.Parameters.AddWithValue("@ProjectName", $"%{projectName}%");
        command.Parameters.AddWithValue("@GhgScope", ghgScope);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var year = Convert.ToInt32(reader.GetValue(0));
            var tonnes = reader.IsDBNull(1) ? 0m : Convert.ToDecimal(reader.GetValue(1));
            rows.Add(new ChartYearEmissionsRow(year, tonnes));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<ProjectFuelInvoiceDbRow>> GetProjectFuelInvoicesAsync(string projectName)
    {
        var rows = new List<ProjectFuelInvoiceDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.InvoiceNumber, i.CompanyName, i.InvoiceDate, i.Status, i.CreatedAt, i.TotalCost, i.CurrencyCode, s.SourceType, c.DisplayName
            FROM [invoices].[Invoice] AS i
            FULL JOIN [ingestion].[InvoiceRecognition] AS r
                ON i.Id = r.InvoiceId
            LEFT JOIN [projects].[Project] AS p
                ON i.ProjectId = p.Id
            LEFT JOIN [sources].[ActivitySource] AS s
                ON i.SourceId = s.Id
            LEFT JOIN [emissions].[EmissionCategory] AS c
                ON i.EmissionCategoryId = c.Id
            WHERE i.IsDeleted = 0 AND p.Name = @ProjectName
              AND (r.DocumentKindId != 2 OR r.DocumentKindId IS NULL)
            ORDER BY i.InvoiceNumber
            """,
            connection);
        command.Parameters.AddWithValue("@ProjectName", projectName);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var invoiceNumber = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var company = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            DateTime? invoiceDate = reader.IsDBNull(2) ? null : ReadLocalDateTime(reader.GetValue(2));
            var status = reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim();
            DateTime? createdAt = reader.IsDBNull(4) ? null : ReadLocalDateTime(reader.GetValue(4));
            decimal? totalCost = reader.IsDBNull(5) ? null : Convert.ToDecimal(reader.GetValue(5));
            var currencyCode = reader.IsDBNull(6) ? string.Empty : reader.GetString(6).Trim();
            var source = reader.IsDBNull(7) ? string.Empty : reader.GetValue(7).ToString()?.Trim() ?? string.Empty;
            var category = reader.IsDBNull(8) ? string.Empty : reader.GetString(8).Trim();
            rows.Add(new ProjectFuelInvoiceDbRow(
                invoiceNumber,
                company,
                invoiceDate,
                status,
                createdAt,
                totalCost,
                currencyCode,
                source,
                category));
        }

        return rows;
    }

    public static async Task<bool> GetProjectHasOfficesAsync(string projectName)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT HasOffices
            FROM [projects].[Project]
            WHERE Name = @ProjectName
            """,
            connection);
        command.Parameters.AddWithValue("@ProjectName", projectName);
        var value = await command.ExecuteScalarAsync();
        return value switch
        {
            null or DBNull => false,
            bool bit => bit,
            _ => Convert.ToInt32(value) == 1,
        };
    }

    public static async Task<IReadOnlyList<ProjectOfficesDashboardDbRow>> GetProjectOfficesDashboardAsync(
        string projectName,
        DateTime? periodStart,
        DateTime? periodEnd,
        int? kind = null)
    {
        var rows = new List<ProjectOfficesDashboardDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            DECLARE @ProjectId bigint = (
                SELECT Id
                FROM projects.Project
                WHERE Name = @ProjectName
                  AND IsDeleted = 0
            );

            SELECT
                o.Id AS OfficeId,
                o.Name,
                ad.City,
                ad.StateProvince,
                o.AreaSquareFeet,
                CASE
                    WHEN o.AreaEmissionTypeId IS NULL THEN 'Bills'
                    ELSE 'SQ FT'
                END AS AreaEmissionType,
                o.StartDate,
                o.EndDate,
                (
                    SELECT STRING_AGG(names.DisplayName, ', ')
                        WITHIN GROUP (ORDER BY names.DisplayName)
                    FROM (
                        SELECT DISTINCT t2.DisplayName
                        FROM emissions.Activity AS a2
                        INNER JOIN emissions.EmissionType AS t2
                            ON t2.Id = a2.TypeId
                           AND t2.IsDeleted = 0
                        WHERE a2.OfficeId = o.Id
                          AND a2.IsDeleted = 0
                          AND (@PeriodStart IS NULL OR a2.ActivityDate >= @PeriodStart)
                          AND (@PeriodEnd IS NULL OR a2.ActivityDate <= @PeriodEnd)
                    ) AS names
                ) AS EmissionTypes,
                COALESCE(SUM(x.Co2eTonnes), CAST(0 AS decimal(38, 15))) AS TotalCo2eTonnes,
                COALESCE(SUM(x.Co2eTonnes), CAST(0 AS decimal(38, 15)))
                    / NULLIF(CAST(o.AreaSquareFeet AS decimal(38, 15)), 0) AS TotalPerSQFT
            FROM projects.Project AS p
            INNER JOIN projects.Office AS o
                ON o.ProjectId = p.Id
               AND o.IsDeleted = 0
               AND (@Kind IS NULL OR o.Kind = @Kind)
            LEFT JOIN projects.Address AS ad
                ON ad.Id = o.AddressId
            LEFT JOIN emissions.Activity AS a
                ON a.OfficeId = o.Id
               AND a.IsDeleted = 0
               AND (@PeriodStart IS NULL OR a.ActivityDate >= @PeriodStart)
               AND (@PeriodEnd IS NULL OR a.ActivityDate <= @PeriodEnd)
            LEFT JOIN emissions.EmissionCategory AS ec
                ON ec.Id = a.CategoryId
               AND ec.IsDeleted = 0
            LEFT JOIN emissions.EmissionType AS t
                ON t.Id = a.TypeId
               AND t.IsDeleted = 0
            OUTER APPLY (
                SELECT TOP (1)
                    efPick.Id,
                    efPick.UnitOfMeasureId,
                    efPick.Co2eTonnesPerActivityUnit,
                    flvPick.Year
                FROM factors.EmissionFactor AS efPick
                INNER JOIN factors.FactorLibraryVersion AS flvPick
                    ON flvPick.Id = efPick.FactorLibraryVersionId
                   AND flvPick.IsDeleted = 0
                WHERE efPick.TypeId = t.Id
                  AND efPick.IsDeleted = 0
                  AND flvPick.Year = YEAR(a.ActivityDate)
                  AND (
                        efPick.UnitOfMeasureId = t.DefaultUnitOfMeasureId
                        OR EXISTS (
                            SELECT 1
                            FROM emissions.UnitOfMeasure AS du
                            INNER JOIN emissions.UnitOfMeasure AS u
                                ON u.IsDeleted = 0
                               AND u.Dimension = du.Dimension
                               AND u.Code = CASE du.Dimension
                                   WHEN 0 THEN 'US_GAL'
                                   WHEN 1 THEN 'T'
                                   WHEN 2 THEN 'KWH'
                                   WHEN 4 THEN 'SQFT'
                                   ELSE du.Code
                               END
                            WHERE du.Id = t.DefaultUnitOfMeasureId
                        )
                  )
                ORDER BY
                    CASE WHEN efPick.UnitOfMeasureId = t.DefaultUnitOfMeasureId THEN 0 ELSE 1 END,
                    efPick.Id
            ) AS ef
            OUTER APPLY (
                SELECT TOP (1) du.Id, du.ScaleToCanonical
                FROM emissions.UnitOfMeasure AS du
                WHERE du.Id = t.DefaultUnitOfMeasureId
                  AND du.IsDeleted = 0
            ) AS defaultUom
            OUTER APPLY (
                SELECT TOP (1) u.Id, u.ScaleToCanonical
                FROM emissions.UnitOfMeasure AS du
                INNER JOIN emissions.UnitOfMeasure AS u
                    ON u.IsDeleted = 0
                   AND u.Dimension = du.Dimension
                   AND u.Code = CASE du.Dimension
                       WHEN 0 THEN 'US_GAL'
                       WHEN 1 THEN 'T'
                       WHEN 2 THEN 'KWH'
                       WHEN 4 THEN 'SQFT'
                       ELSE du.Code
                   END
                WHERE du.Id = t.DefaultUnitOfMeasureId
                  AND du.IsDeleted = 0
            ) AS factorUom
            CROSS APPLY (
                SELECT CAST(
                    CASE
                        WHEN ef.Id IS NULL THEN NULL
                        WHEN factorUom.Id IS NOT NULL
                            AND ef.UnitOfMeasureId = factorUom.Id
                            AND defaultUom.Id IS NOT NULL
                            AND ef.UnitOfMeasureId <> defaultUom.Id
                            AND defaultUom.ScaleToCanonical IS NOT NULL
                            AND defaultUom.ScaleToCanonical <> 0
                        THEN
                            CAST(a.Quantity AS decimal(38, 15))
                            * CAST(ef.Co2eTonnesPerActivityUnit AS decimal(38, 15))
                            * CAST(factorUom.ScaleToCanonical / defaultUom.ScaleToCanonical AS decimal(38, 15))
                        ELSE
                            CAST(a.Quantity AS decimal(38, 15))
                            * CAST(ef.Co2eTonnesPerActivityUnit AS decimal(38, 15))
                    END
                    AS decimal(38, 15)
                ) AS Co2eTonnes
            ) AS x
            WHERE p.IsDeleted = 0
              AND p.Id = @ProjectId
              AND (@PeriodEnd IS NULL OR o.StartDate <= @PeriodEnd)
              AND (
                    @PeriodStart IS NULL
                    OR o.EndDate IS NULL
                    OR o.EndDate >= @PeriodStart
              )
            GROUP BY
                o.Id,
                o.Name,
                ad.City,
                ad.StateProvince,
                o.AreaSquareFeet,
                o.AreaEmissionTypeId,
                o.StartDate,
                o.EndDate
            ORDER BY TotalCo2eTonnes DESC, o.Name;
            """,
            connection);
        command.Parameters.AddWithValue("@ProjectName", projectName);
        command.Parameters.Add(new SqlParameter("@PeriodStart", System.Data.SqlDbType.Date)
        {
            Value = periodStart.HasValue ? periodStart.Value.Date : DBNull.Value,
        });
        command.Parameters.Add(new SqlParameter("@PeriodEnd", System.Data.SqlDbType.Date)
        {
            Value = periodEnd.HasValue ? periodEnd.Value.Date : DBNull.Value,
        });
        command.Parameters.Add(new SqlParameter("@Kind", System.Data.SqlDbType.Int)
        {
            Value = kind.HasValue ? kind.Value : DBNull.Value,
        });

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new ProjectOfficesDashboardDbRow(
                Convert.ToInt64(reader.GetValue(0)),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim(),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim(),
                reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim(),
                reader.IsDBNull(4) ? null : Convert.ToDecimal(reader.GetValue(4)),
                reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim(),
                reader.IsDBNull(6) ? null : ReadLocalDateTime(reader.GetValue(6)),
                reader.IsDBNull(7) ? null : ReadLocalDateTime(reader.GetValue(7)),
                reader.IsDBNull(8) ? string.Empty : reader.GetString(8).Trim(),
                reader.IsDBNull(9) ? 0m : Convert.ToDecimal(reader.GetValue(9)),
                reader.IsDBNull(10) ? null : Convert.ToDecimal(reader.GetValue(10))));
        }

        return rows;
    }

    public static async Task<bool> GetProjectHasFleetAsync(string projectName)
    {
        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM projects.Project AS p
                INNER JOIN fleet.VehiclePeriod AS period
                    ON period.ProjectId = p.Id
                   AND period.IsDeleted = 0
                INNER JOIN fleet.Vehicle AS v
                    ON v.Id = period.VehicleId
                   AND v.IsDeleted = 0
                WHERE p.Name = @ProjectName
                  AND p.IsDeleted = 0
            ) THEN 1 ELSE 0 END
            """,
            connection);
        command.Parameters.AddWithValue("@ProjectName", projectName);
        var value = await command.ExecuteScalarAsync();
        return value is not null and not DBNull && Convert.ToInt32(value) == 1;
    }

    public static async Task<IReadOnlyList<ProjectFleetDashboardDbRow>> GetProjectFleetDashboardAsync(
        string projectName,
        int? year)
    {
        var rows = new List<ProjectFleetDashboardDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            DECLARE @ProjectId bigint = (
                SELECT Id
                FROM projects.Project
                WHERE Name = @ProjectName
                  AND IsDeleted = 0
            );
            DECLARE @YearStart date = CASE WHEN @Year IS NULL THEN NULL ELSE DATEFROMPARTS(@Year, 1, 1) END;
            DECLARE @YearEnd date = CASE WHEN @Year IS NULL THEN NULL ELSE DATEFROMPARTS(@Year, 12, 31) END;

            SELECT
                v.Id,
                v.Type,
                v.UnitNumber,
                v.Description,
                v.FuelType,
                et.DisplayName,
                COALESCE(miles.Miles, CAST(0 AS decimal(38, 15))) AS Miles,
                assignment.Assignment,
                COALESCE(emissions.Co2eTonnes, CAST(0 AS decimal(38, 15))) AS Co2eTonnes
            FROM projects.Project AS p
            INNER JOIN fleet.Vehicle AS v
                ON v.IsDeleted = 0
            LEFT JOIN emissions.EmissionType AS et
                ON et.Id = v.EmissionTypeId
               AND et.IsDeleted = 0
            OUTER APPLY (
                SELECT SUM(CAST(a.Quantity AS decimal(38, 15))) AS Miles
                FROM emissions.Activity AS a
                WHERE a.ProjectId = p.Id
                  AND a.VehicleId = v.Id
                  AND a.IsDeleted = 0
                  AND (@Year IS NULL OR YEAR(a.ActivityDate) = @Year)
            ) AS miles
            OUTER APPLY (
                SELECT STRING_AGG(assigned.AssignedTo, ', ')
                    WITHIN GROUP (ORDER BY assigned.FirstStart, assigned.FirstId) AS Assignment
                FROM (
                    SELECT
                        LTRIM(RTRIM(period.AssignedTo)) AS AssignedTo,
                        MIN(period.StartDate) AS FirstStart,
                        MIN(period.Id) AS FirstId
                    FROM fleet.VehiclePeriod AS period
                    WHERE period.VehicleId = v.Id
                      AND period.ProjectId = p.Id
                      AND period.IsDeleted = 0
                      AND NULLIF(LTRIM(RTRIM(period.AssignedTo)), '') IS NOT NULL
                      AND (
                            @Year IS NULL
                            OR (
                                period.StartDate <= @YearEnd
                                AND period.EndDate >= @YearStart
                            )
                      )
                    GROUP BY LTRIM(RTRIM(period.AssignedTo))
                ) AS assigned
            ) AS assignment
            OUTER APPLY (
                SELECT SUM(
                    CAST(a.Quantity AS decimal(38, 15))
                    * CAST(ef.Co2eTonnesPerActivityUnit AS decimal(38, 15))
                ) AS Co2eTonnes
                FROM emissions.Activity AS a
                INNER JOIN emissions.EmissionType AS t
                    ON t.Id = a.TypeId
                   AND t.IsDeleted = 0
                OUTER APPLY (
                    SELECT TOP (1) efMatch.Co2eTonnesPerActivityUnit
                    FROM factors.EmissionFactor AS efMatch
                    INNER JOIN factors.FactorLibraryVersion AS flv
                        ON flv.Id = efMatch.FactorLibraryVersionId
                       AND flv.IsDeleted = 0
                    WHERE efMatch.IsDeleted = 0
                      AND efMatch.TypeId = t.Id
                      AND efMatch.UnitOfMeasureId = t.DefaultUnitOfMeasureId
                      AND flv.Year = YEAR(a.ActivityDate)
                    ORDER BY efMatch.Id
                ) AS ef
                WHERE a.ProjectId = p.Id
                  AND a.VehicleId = v.Id
                  AND a.IsDeleted = 0
                  AND ef.Co2eTonnesPerActivityUnit IS NOT NULL
                  AND (@Year IS NULL OR YEAR(a.ActivityDate) = @Year)
            ) AS emissions
            WHERE p.Id = @ProjectId
              AND p.IsDeleted = 0
              AND EXISTS (
                    SELECT 1
                    FROM fleet.VehiclePeriod AS period
                    WHERE period.VehicleId = v.Id
                      AND period.ProjectId = p.Id
                      AND period.IsDeleted = 0
                      AND (
                            @Year IS NULL
                            OR (
                                period.StartDate <= @YearEnd
                                AND period.EndDate >= @YearStart
                            )
                      )
              )
            ORDER BY Co2eTonnes DESC, v.UnitNumber;
            """,
            connection);
        command.Parameters.AddWithValue("@ProjectName", projectName);
        command.Parameters.Add(new SqlParameter("@Year", System.Data.SqlDbType.Int)
        {
            Value = year.HasValue ? year.Value : DBNull.Value,
        });

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new ProjectFleetDashboardDbRow(
                Convert.ToInt64(reader.GetValue(0)),
                reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1)),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim(),
                reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim(),
                reader.IsDBNull(4) ? 0 : Convert.ToInt32(reader.GetValue(4)),
                reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim(),
                reader.IsDBNull(6) ? 0m : Convert.ToDecimal(reader.GetValue(6)),
                reader.IsDBNull(7) ? string.Empty : reader.GetString(7).Trim(),
                reader.IsDBNull(8) ? 0m : Convert.ToDecimal(reader.GetValue(8))));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<ProjectUtilityBillDbRow>> GetProjectUtilityBillsAsync(string projectName)
    {
        var rows = new List<ProjectUtilityBillDbRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT i.CompanyName AS Company, i.InvoiceDate AS BillDate, i.Status, i.CreatedAt AS ImportDate, i.TotalCost, i.CurrencyCode, s.SourceType,
                   COALESCE(
                       (
                           SELECT STRING_AGG(cat.DisplayName, ', ') WITHIN GROUP (ORDER BY cat.DisplayName)
                           FROM (
                               SELECT DISTINCT cLine.DisplayName
                               FROM [invoices].[InvoiceLineItem] AS li
                               INNER JOIN [emissions].[EmissionCategory] AS cLine
                                   ON li.CategoryId = cLine.Id
                               WHERE li.InvoiceId = i.Id
                                 AND cLine.DisplayName IS NOT NULL
                                 AND (
                                       li.ApprovedActivityId IS NOT NULL
                                       OR NOT EXISTS (
                                           SELECT 1
                                           FROM [invoices].[InvoiceLineItem] AS approvedLine
                                           WHERE approvedLine.InvoiceId = i.Id
                                             AND approvedLine.ApprovedActivityId IS NOT NULL
                                       )
                                     )
                           ) AS cat
                       ),
                       c.DisplayName) AS DisplayName,
                   i.Id
            FROM [invoices].[Invoice] AS i
            FULL JOIN [ingestion].[InvoiceRecognition] AS r
                ON i.Id = r.InvoiceId
            LEFT JOIN [projects].[Project] AS p
                ON i.ProjectId = p.Id
            LEFT JOIN [sources].[ActivitySource] AS s
                ON i.SourceId = s.Id
            LEFT JOIN [emissions].[EmissionCategory] AS c
                ON i.EmissionCategoryId = c.Id
            WHERE i.IsDeleted = 0 AND p.Name = @ProjectName
              AND r.DocumentKindId = 2
            ORDER BY i.CreatedAt, i.CompanyName, i.InvoiceDate, i.Id
            """,
            connection);
        command.Parameters.AddWithValue("@ProjectName", projectName);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var company = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            DateTime? billDate = reader.IsDBNull(1) ? null : ReadLocalDateTime(reader.GetValue(1));
            var status = reader.IsDBNull(2) ? string.Empty : reader.GetString(2).Trim();
            DateTime? importDate = reader.IsDBNull(3) ? null : ReadLocalDateTime(reader.GetValue(3));
            decimal? totalCost = reader.IsDBNull(4) ? null : Convert.ToDecimal(reader.GetValue(4));
            var currencyCode = reader.IsDBNull(5) ? string.Empty : reader.GetString(5).Trim();
            var source = reader.IsDBNull(6) ? string.Empty : reader.GetValue(6).ToString()?.Trim() ?? string.Empty;
            var category = reader.IsDBNull(7) ? string.Empty : reader.GetString(7).Trim();
            var id = reader.IsDBNull(8) ? 0L : Convert.ToInt64(reader.GetValue(8));
            rows.Add(new ProjectUtilityBillDbRow(
                company,
                billDate,
                status,
                importDate,
                totalCost,
                currencyCode,
                source,
                category,
                id));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<CategoryEmissionsRow>> GetEmissionsByCategoryAsync(
        int? year,
        int ghgScope,
        string? projectName = null,
        bool excludeProject = false)
    {
        var rows = new List<CategoryEmissionsRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            DECLARE @PeriodStart date = IIF(@Year IS NULL, NULL, DATEFROMPARTS(@Year, 1, 1));
            DECLARE @PeriodEnd   date = IIF(@Year IS NULL OR @Year = YEAR(GETUTCDATE()),
                                            CAST(GETUTCDATE() AS date),
                                            DATEFROMPARTS(@Year, 12, 31));

            WITH DedupedActivity AS (
                SELECT
                    a.ProjectId,
                    a.CategoryId,
                    a.TypeId,
                    a.Quantity,
                    a.ActivityDate,
                    CASE
                        WHEN u.Code = N'USD' THEN ROW_NUMBER() OVER (
                            PARTITION BY a.ProjectId, a.TypeId, a.Quantity
                            ORDER BY a.ActivityDate DESC, a.Id DESC)
                        ELSE 1
                    END AS SpendDuplicateRank
                FROM emissions.Activity AS a
                LEFT JOIN emissions.EmissionType AS spendType
                    ON spendType.Id = a.TypeId AND spendType.IsDeleted = 0
                LEFT JOIN emissions.UnitOfMeasure AS u
                    ON u.Id = spendType.DefaultUnitOfMeasureId
                WHERE a.IsDeleted = 0
            ),
            ActivityTotals AS (
                SELECT
                    a.CategoryId,
                    COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) AS Co2eTonnes
                FROM projects.Project AS p
                INNER JOIN DedupedActivity AS a
                    ON a.ProjectId = p.Id
                    AND a.SpendDuplicateRank = 1
                    AND (@PeriodStart IS NULL OR a.ActivityDate >= @PeriodStart)
                    AND a.ActivityDate <= @PeriodEnd
                LEFT JOIN emissions.EmissionType AS t ON t.Id = a.TypeId AND t.IsDeleted = 0
                LEFT JOIN factors.FactorLibraryVersion AS flv
                    ON flv.IsDeleted = 0
                    AND flv.Year = YEAR(a.ActivityDate)
                LEFT JOIN factors.EmissionFactor AS ef
                    ON ef.FactorLibraryVersionId = flv.Id
                    AND ef.TypeId = t.Id
                    AND ef.UnitOfMeasureId = t.DefaultUnitOfMeasureId
                    AND ef.IsDeleted = 0
                WHERE p.IsDeleted = 0
                  AND (
                        @ProjectName IS NULL
                        OR (@ExcludeProject = 0 AND p.Name = @ProjectName)
                        OR (@ExcludeProject = 1 AND p.Name <> @ProjectName)
                      )
                GROUP BY a.CategoryId
            )
            SELECT
                ec.DisplayName AS CategoryName,
                COALESCE(totals.Co2eTonnes, 0) AS Co2eTonnes
            FROM emissions.EmissionCategory AS ec
            LEFT JOIN ActivityTotals AS totals ON totals.CategoryId = ec.Id
            WHERE ec.IsDeleted = 0 AND ec.GhgScope = @GhgScope
            ORDER BY Co2eTonnes DESC, CategoryName ASC;
            """,
            connection);
        command.Parameters.AddWithValue("@Year", (object?)year ?? DBNull.Value);
        command.Parameters.AddWithValue("@GhgScope", ghgScope);
        command.Parameters.AddWithValue("@ProjectName", (object?)projectName ?? DBNull.Value);
        command.Parameters.AddWithValue("@ExcludeProject", excludeProject);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var name = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var tonnes = reader.IsDBNull(1) ? 0m : Convert.ToDecimal(reader.GetValue(1));
            rows.Add(new CategoryEmissionsRow(name, tonnes));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<ScopeEmissionCategoryRow>> GetEmissionCategoriesByScopeAsync(int ghgScope)
    {
        var rows = new List<ScopeEmissionCategoryRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT DisplayName, Code
            FROM [emissions].[EmissionCategory]
            WHERE GhgScope = @GhgScope
            """,
            connection);
        command.Parameters.AddWithValue("@GhgScope", ghgScope);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var displayName = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var code = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
            rows.Add(new ScopeEmissionCategoryRow(displayName, code));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<string>> GetEmissionTypeDisplayNamesByCategoryCodeAsync(string categoryCode)
    {
        var displayNames = new List<string>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT DisplayName
            FROM [emissions].[EmissionType]
            WHERE IsDeleted = 0
              AND DefaultCategoryId = (
                  SELECT Id
                  FROM [emissions].[EmissionCategory]
                  WHERE Code = @Code)
            ORDER BY DisplayName
            """,
            connection);
        command.Parameters.AddWithValue("@Code", categoryCode);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(0))
                displayNames.Add(reader.GetString(0).Trim());
        }

        return displayNames;
    }

    public static async Task<IReadOnlyList<EmissionTypeEmissionsRow>> GetEmissionTypeEmissionsByCategoryCodeAsync(
        int? year,
        string categoryCode,
        string? projectName = null,
        bool excludeProject = false)
    {
        var rows = new List<EmissionTypeEmissionsRow>();

        await using var connection = new SqlConnection(Config.SqlConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            DECLARE @PeriodStart date = IIF(@Year IS NULL, NULL, DATEFROMPARTS(@Year, 1, 1));
            DECLARE @PeriodEnd   date = IIF(@Year IS NULL OR @Year = YEAR(GETUTCDATE()),
                                            CAST(GETUTCDATE() AS date),
                                            DATEFROMPARTS(@Year, 12, 31));

            WITH DedupedActivity AS (
                SELECT
                    a.ProjectId,
                    a.CategoryId,
                    a.TypeId,
                    a.Quantity,
                    a.ActivityDate,
                    CASE
                        WHEN u.Code = N'USD' THEN ROW_NUMBER() OVER (
                            PARTITION BY a.ProjectId, a.TypeId, a.Quantity
                            ORDER BY a.ActivityDate DESC, a.Id DESC)
                        ELSE 1
                    END AS SpendDuplicateRank
                FROM emissions.Activity AS a
                LEFT JOIN emissions.EmissionType AS spendType
                    ON spendType.Id = a.TypeId AND spendType.IsDeleted = 0
                LEFT JOIN emissions.UnitOfMeasure AS u
                    ON u.Id = spendType.DefaultUnitOfMeasureId
                WHERE a.IsDeleted = 0
            ),
            ActivityTotals AS (
                SELECT
                    a.TypeId,
                    COALESCE(SUM(a.Quantity * ef.Co2eTonnesPerActivityUnit), 0) AS Co2eTonnes
                FROM projects.Project AS p
                INNER JOIN DedupedActivity AS a
                    ON a.ProjectId = p.Id
                    AND a.SpendDuplicateRank = 1
                    AND (@PeriodStart IS NULL OR a.ActivityDate >= @PeriodStart)
                    AND a.ActivityDate <= @PeriodEnd
                    AND a.CategoryId = (
                        SELECT Id
                        FROM emissions.EmissionCategory
                        WHERE Code = @Code)
                LEFT JOIN emissions.EmissionType AS t ON t.Id = a.TypeId AND t.IsDeleted = 0
                LEFT JOIN factors.FactorLibraryVersion AS flv
                    ON flv.IsDeleted = 0
                    AND flv.Year = YEAR(a.ActivityDate)
                LEFT JOIN factors.EmissionFactor AS ef
                    ON ef.FactorLibraryVersionId = flv.Id
                    AND ef.TypeId = t.Id
                    AND ef.UnitOfMeasureId = t.DefaultUnitOfMeasureId
                    AND ef.IsDeleted = 0
                WHERE p.IsDeleted = 0
                  AND (
                        @ProjectName IS NULL
                        OR (@ExcludeProject = 0 AND p.Name = @ProjectName)
                        OR (@ExcludeProject = 1 AND p.Name <> @ProjectName)
                      )
                GROUP BY a.TypeId
            )
            SELECT
                et.DisplayName,
                COALESCE(totals.Co2eTonnes, 0) AS Co2eTonnes
            FROM emissions.EmissionType AS et
            LEFT JOIN ActivityTotals AS totals ON totals.TypeId = et.Id
            WHERE et.IsDeleted = 0
              AND et.DefaultCategoryId = (
                  SELECT Id
                  FROM emissions.EmissionCategory
                  WHERE Code = @Code)
            ORDER BY et.DisplayName;
            """,
            connection);
        command.Parameters.AddWithValue("@Year", (object?)year ?? DBNull.Value);
        command.Parameters.AddWithValue("@Code", categoryCode);
        command.Parameters.AddWithValue("@ProjectName", (object?)projectName ?? DBNull.Value);
        command.Parameters.AddWithValue("@ExcludeProject", excludeProject);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var displayName = reader.IsDBNull(0) ? string.Empty : reader.GetString(0).Trim();
            var tonnes = reader.IsDBNull(1) ? 0m : Convert.ToDecimal(reader.GetValue(1));
            rows.Add(new EmissionTypeEmissionsRow(displayName, tonnes));
        }

        return rows;
    }
}

public sealed record ActiveProjectEmissionsRow(string Name, decimal TotalCo2eTonnes);

public sealed record ProjectScopeEmissionTypeRow(
    string TypeName,
    decimal Quantity,
    decimal Co2eTonnes,
    string UnitSymbol);

public sealed record ChartMonthEmissionsRow(int Month, decimal Co2eTonnes);

public sealed record ChartYearEmissionsRow(int Year, decimal Co2eTonnes);

public sealed record CategoryEmissionsRow(string CategoryName, decimal Co2eTonnes);

public sealed record ScopeEmissionCategoryRow(string DisplayName, string Code);

public sealed record EmissionCategoryGridRow(string DisplayName, int GhgScope);

public sealed record EmissionTypeGridRow(string Code, string DisplayName, string DefaultUnit);

public sealed record InvoiceEditHeaderRow(
    string InvoiceNumber,
    string CompanyName,
    string Address,
    string Project,
    DateTime? InvoiceDate,
    string EmissionCategory,
    decimal? TotalCost,
    string CurrencyCode);

public sealed record InvoiceViewHeaderRow(
    string CompanyName,
    string Address,
    string Project,
    DateTime? InvoiceDate,
    string EmissionCategory,
    string Total);

public sealed record InvoiceViewLineItemRow(
    int LinePosition,
    string LineDescription,
    decimal? Quantity,
    decimal? UnitPrice,
    decimal? Cost,
    string EmissionType,
    string Unit,
    string Office);

public sealed record UtilityBillEditSnapshot(
    long InvoiceId,
    string CompanyName,
    string Address,
    long? ProjectId,
    DateTime? BillDate,
    decimal? TotalCost,
    string CurrencyCode,
    long? EmissionCategoryId,
    IReadOnlyList<UtilityBillEditLineSnapshot> Lines);

public sealed record UtilityBillEditLineSnapshot(
    long Id,
    int LinePosition,
    string LineDescription,
    decimal? Quantity,
    decimal? UnitPrice,
    decimal? Cost,
    long? EmissionTypeId,
    long? UnitOfMeasureId,
    long? CategoryId);

public sealed record UtilityBillEditHeaderRow(
    string CompanyName,
    string Address,
    string Project,
    DateTime? BillDate,
    decimal? TotalCost,
    string CurrencyCode);

public sealed record UtilityBillEditLineItemRow(
    int LinePosition,
    string LineDescription,
    decimal? Quantity,
    decimal? Cost,
    string Unit,
    string EmissionType,
    string EmissionCategory);

public sealed record UtilityBillViewHeaderRow(
    string CompanyName,
    string Address,
    string Project,
    DateTime? BillDate,
    string Total);

public sealed record UtilityBillViewLineItemRow(
    int LinePosition,
    string LineDescription,
    decimal? Quantity,
    decimal? Cost,
    string EmissionType,
    string Category,
    string Unit,
    string Office);

public sealed record UtilityBillGridDbRow(
    long Id,
    string Project,
    string Company,
    DateTime? BillDate,
    string Status,
    DateTime? ImportDate,
    DateTime? ApproveRejectDate,
    string Source);

public sealed record FleetGridDbRow(
    long Id,
    string Tag,
    string Description,
    int Type,
    int FuelType,
    string EmissionType,
    string ProjectCode,
    string ProjectName,
    decimal? Miles,
    string Assignment);

public sealed record TelemetryGridDbRow(
    DateTime ReportingMonth,
    string EquipmentTag,
    string EquipmentType,
    string Location,
    decimal? OperatingHours,
    string FuelType,
    DateTime? CreatedAt,
    string SourceType,
    long Id);

public sealed record WasteReportGridDbRow(
    long Id,
    string TicketNumber,
    string ContainerId,
    string SiteName,
    string SiteAddress,
    string ProjectCode,
    string ProjectName,
    DateTime? HaulDate,
    decimal? Tonnage,
    string EmissionType,
    string Company);

public sealed record ProjectFleetDashboardDbRow(
    long VehicleId,
    int Type,
    string Tag,
    string Description,
    int FuelType,
    string EmissionType,
    decimal Miles,
    string Assignment,
    decimal Co2eTonnes);

public sealed record ProjectOfficesDashboardDbRow(
    long OfficeId,
    string Name,
    string City,
    string StateProvince,
    decimal? AreaSquareFeet,
    string Method,
    DateTime? StartDate,
    DateTime? EndDate,
    string EmissionTypes,
    decimal TotalCo2eTonnes,
    decimal? TotalPerSqFt);

public sealed record ProjectUtilityBillDbRow(
    string Company,
    DateTime? BillDate,
    string Status,
    DateTime? ImportDate,
    decimal? TotalCost,
    string CurrencyCode,
    string SourceType,
    string Category,
    long Id);

public sealed record ProjectFuelInvoiceDbRow(
    string InvoiceNumber,
    string CompanyName,
    DateTime? InvoiceDate,
    string Status,
    DateTime? CreatedAt,
    decimal? TotalCost,
    string CurrencyCode,
    string SourceType,
    string Category);

public sealed record InvoiceGridDbRow(
    long Id,
    string Project,
    string InvoiceNumber,
    string Company,
    DateTime? InvoiceDate,
    string Status,
    DateTime? ImportDate,
    DateTime? ApproveRejectDate,
    string Source);

public sealed record FactorImportBatchGridDbRow(
    long Id,
    string Source,
    int? Year,
    string Library,
    int Lines,
    DateTime CreatedAt);

public sealed record EmissionTypeEmissionsRow(string DisplayName, decimal Co2eTonnes);

public sealed record VehicleRestoreState(
    long Id,
    string UnitNumber,
    string? Vin,
    string Description,
    byte Type,
    byte Status,
    string? AssignedTo,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool IsDeleted,
    Guid CreatedByUserId,
    Guid? UpdatedByUserId,
    long EmissionTypeId,
    byte FuelType,
    IReadOnlyList<VehiclePeriodRestoreState> Periods,
    IReadOnlyList<VehicleActivityRestoreState> Activities);

public sealed record VehiclePeriodRestoreState(
    long Id,
    DateTime StartDate,
    DateTime EndDate,
    long ProjectId,
    decimal Miles,
    int? Odometer,
    byte Source,
    string? SourceNote,
    string? AssignedTo,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool IsDeleted,
    Guid CreatedByUserId,
    Guid? UpdatedByUserId,
    int LinePosition);

public sealed record VehicleActivityRestoreState(
    long Id,
    long ProjectId,
    long TypeId,
    decimal Quantity,
    DateTime ActivityDate,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool IsDeleted,
    Guid CreatedByUserId,
    Guid? UpdatedByUserId,
    decimal? Cost,
    string? CurrencyCode,
    string? Description,
    long SourceId,
    decimal? UnitPrice,
    byte CategoryId,
    long? OfficeId,
    long? VehicleId);

public sealed record ProjectGridRow(string Code, string Name, string Address, string CountryCode, DateTime? StartDate, bool IsActive);

public sealed record OfficeGridDbRow(
    string Project,
    string Name,
    string Kind,
    string Address,
    string CountryCode,
    DateTime? StartDate,
    DateTime? EndDate,
    decimal? AreaSquareFeet);

public sealed record UserGridRow(string Email, string Name, int Capabilities);

public sealed record UnitGridRow(
    string Code,
    string DisplayName,
    string Symbol,
    int? Dimension,
    decimal? Scale);

public sealed record UnitAliasGridRow(string AliasText, string ResolvesTo);

public sealed record EmissionTypeAliasGridRow(int Context, string AliasText, int? FactorSource, string ResolvesTo);
