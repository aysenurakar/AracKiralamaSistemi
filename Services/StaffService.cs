using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace AracKiralamaSistemi.Services;

public class StaffRentalItem
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;

    public int VehicleId { get; set; }
    public string VehicleInfo { get; set; } = string.Empty;
    public string Plate { get; set; } = string.Empty;
    public int VehicleCurrentMileage { get; set; }
    public string VehicleStatus { get; set; } = string.Empty;

    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int TotalDays { get; set; }
    public decimal DailyPriceAtBooking { get; set; }
    public decimal TotalPrice { get; set; }
    public string Status { get; set; } = string.Empty;

    public DateTime? DeliveryDate { get; set; }
    public DateTime? ReturnDate { get; set; }
    public int? DeliveryMileage { get; set; }
    public int? ReturnMileage { get; set; }
    public string DamageNote { get; set; } = string.Empty;

    public bool IsOverdue => Status == "Rented" && EndDate.Date < DateTime.Today;
    public int OverdueDays => IsOverdue ? (DateTime.Today - EndDate.Date).Days : 0;

    public string DateRangeText => $"{StartDate:dd.MM.yyyy} - {EndDate:dd.MM.yyyy} ({TotalDays} gün)";

    public string StatusTurkish => IsOverdue
        ? $"Gecikmiş ({OverdueDays} gün)"
        : Status switch
        {
            "Pending" => "Beklemede",
            "Approved" => "Onaylandı",
            "Rented" => "Kirada",
            "Returned" => "İade Edildi",
            "Rejected" => "Reddedildi",
            "Cancelled" => "İptal Edildi",
            _ => Status
        };

    public string VehicleStatusTurkish => VehicleStatus switch
    {
        "Available" => "Müsait",
        "Maintenance" => "Bakımda",
        "Inactive" => "Pasif",
        _ => VehicleStatus
    };

    public bool CanApprove => Status == "Pending";
    public bool CanReject => Status == "Pending";
    public bool CanDeliver => Status == "Approved";
    public bool CanReturn => Status == "Rented";
}

public class DailyOperationsSummary
{
    public DateTime Date { get; set; }
    public int PendingCount { get; set; }
    public int ExpectedDeliveryCount { get; set; }
    public int DeliveredCount { get; set; }
    public int ExpectedReturnCount { get; set; }
    public int ReturnedCount { get; set; }
    public int OverdueCount { get; set; }
    public int ActiveRentedCount { get; set; }
}

public static class StaffService
{
    private static readonly CompareInfo TurkishCompare =
        CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    public static List<StaffRentalItem> GetRentals(
        string? searchText = null,
        string? statusFilter = null,
        DateTime? targetDate = null)
    {
        var list = new List<StaffRentalItem>();
        DateTime today = DateTime.Today;
        DateTime selectedDate = (targetDate ?? DateTime.Today).Date;
        string todayText = FormatDbDate(today);
        string targetDateText = FormatDbDate(selectedDate);

        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();

        var conditions = new List<string> { "1 = 1" };

        switch (statusFilter)
        {
            case "Beklemede":
                conditions.Add("r.Status = 'Pending'");
                break;
            case "Onaylandı":
                conditions.Add("r.Status = 'Approved'");
                break;
            case "Kirada":
                conditions.Add("r.Status = 'Rented'");
                break;
            case "Gecikmiş":
                conditions.Add("r.Status = 'Rented' AND date(r.EndDate) < date($today)");
                cmd.Parameters.AddWithValue("$today", todayText);
                break;
            case "İade Edildi":
                conditions.Add("r.Status = 'Returned'");
                break;
            case "Reddedildi":
                conditions.Add("r.Status = 'Rejected'");
                break;
            case "İptal Edildi":
                conditions.Add("r.Status = 'Cancelled'");
                break;
            case "Bugün Teslim Edilecek":
                conditions.Add("r.Status = 'Approved' AND date(r.StartDate) = date($targetDate)");
                cmd.Parameters.AddWithValue("$targetDate", targetDateText);
                break;
            case "Bugün Teslim Edilen":
                conditions.Add("r.Status IN ('Rented', 'Returned') AND r.DeliveryDate IS NOT NULL AND date(r.DeliveryDate) = date($targetDate)");
                cmd.Parameters.AddWithValue("$targetDate", targetDateText);
                break;
            case "Bugün İade Edilecek":
                conditions.Add("r.Status = 'Rented' AND date(r.EndDate) = date($targetDate)");
                cmd.Parameters.AddWithValue("$targetDate", targetDateText);
                break;
            case "Bugün İade Edilen":
                conditions.Add("r.Status = 'Returned' AND r.ReturnDate IS NOT NULL AND date(r.ReturnDate) = date($targetDate)");
                cmd.Parameters.AddWithValue("$targetDate", targetDateText);
                break;
        }

        cmd.Parameters.AddWithValue("$orderToday", todayText);

        cmd.CommandText = $"""
            SELECT
                r.Id,
                r.UserId,
                u.FullName,
                u.Email,
                u.Phone,
                r.VehicleId,
                v.Brand || ' ' || v.Model || ' (' || v.Year || ')',
                v.Plate,
                v.Mileage,
                v.Status,
                r.StartDate,
                r.EndDate,
                r.TotalDays,
                r.DailyPriceAtBooking,
                r.TotalPrice,
                r.Status,
                r.DeliveryDate,
                r.ReturnDate,
                r.DeliveryMileage,
                r.ReturnMileage,
                r.DamageNote
            FROM Rentals r
            INNER JOIN Users u ON u.Id = r.UserId
            INNER JOIN Vehicles v ON v.Id = r.VehicleId
            WHERE {string.Join(" AND ", conditions)}
            ORDER BY
                CASE
                    WHEN r.Status = 'Rented' AND date(r.EndDate) < date($orderToday) THEN 0
                    WHEN r.Status = 'Pending' THEN 1
                    WHEN r.Status = 'Approved' THEN 2
                    WHEN r.Status = 'Rented' THEN 3
                    ELSE 4
                END,
                r.Id DESC;
            """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new StaffRentalItem
            {
                Id = reader.GetInt32(0),
                UserId = reader.GetInt32(1),
                CustomerName = reader.GetString(2),
                CustomerEmail = reader.GetString(3),
                CustomerPhone = reader.GetString(4),
                VehicleId = reader.GetInt32(5),
                VehicleInfo = reader.GetString(6),
                Plate = reader.GetString(7),
                VehicleCurrentMileage = reader.GetInt32(8),
                VehicleStatus = reader.GetString(9),
                StartDate = ParseDbDate(reader.GetString(10)),
                EndDate = ParseDbDate(reader.GetString(11)),
                TotalDays = reader.GetInt32(12),
                DailyPriceAtBooking = Convert.ToDecimal(reader.GetDouble(13), CultureInfo.InvariantCulture),
                TotalPrice = Convert.ToDecimal(reader.GetDouble(14), CultureInfo.InvariantCulture),
                Status = reader.GetString(15),
                DeliveryDate = reader.IsDBNull(16) ? null : ParseDbDate(reader.GetString(16)),
                ReturnDate = reader.IsDBNull(17) ? null : ParseDbDate(reader.GetString(17)),
                DeliveryMileage = reader.IsDBNull(18) ? null : reader.GetInt32(18),
                ReturnMileage = reader.IsDBNull(19) ? null : reader.GetInt32(19),
                DamageNote = reader.IsDBNull(20) ? string.Empty : reader.GetString(20)
            });
        }

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            string query = searchText.Trim();
            list = list.Where(item =>
                ContainsTurkish(item.Id.ToString(CultureInfo.InvariantCulture), query) ||
                ContainsTurkish(item.CustomerName, query) ||
                ContainsTurkish(item.CustomerEmail, query) ||
                ContainsTurkish(item.CustomerPhone, query) ||
                ContainsTurkish(item.VehicleInfo, query) ||
                ContainsTurkish(item.Plate, query)).ToList();
        }

        return list;
    }

    public static DailyOperationsSummary GetDailySummary(DateTime? targetDate = null)
    {
        DateTime selectedDate = (targetDate ?? DateTime.Today).Date;
        string targetDateText = FormatDbDate(selectedDate);

        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                COALESCE(SUM(CASE WHEN Status = 'Pending' THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Status = 'Approved' AND date(StartDate) = date($targetDate) THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Status IN ('Rented', 'Returned') AND DeliveryDate IS NOT NULL AND date(DeliveryDate) = date($targetDate) THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Status = 'Rented' AND date(EndDate) = date($targetDate) THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Status = 'Returned' AND ReturnDate IS NOT NULL AND date(ReturnDate) = date($targetDate) THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Status = 'Rented' AND date(EndDate) < date($targetDate) THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Status = 'Rented' THEN 1 ELSE 0 END), 0)
            FROM Rentals;
            """;
        cmd.Parameters.AddWithValue("$targetDate", targetDateText);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return new DailyOperationsSummary { Date = selectedDate };

        return new DailyOperationsSummary
        {
            Date = selectedDate,
            PendingCount = reader.GetInt32(0),
            ExpectedDeliveryCount = reader.GetInt32(1),
            DeliveredCount = reader.GetInt32(2),
            ExpectedReturnCount = reader.GetInt32(3),
            ReturnedCount = reader.GetInt32(4),
            OverdueCount = reader.GetInt32(5),
            ActiveRentedCount = reader.GetInt32(6)
        };
    }

    public static (bool Success, string Message) ApproveRental(int rentalId)
    {
        using var connection = DatabaseService.GetConnection();
        using var transaction = connection.BeginTransaction();

        try
        {
            int vehicleId;
            string currentStatus;
            string startDateText;
            string endDateText;

            using (var rentalCmd = connection.CreateCommand())
            {
                rentalCmd.Transaction = transaction;
                rentalCmd.CommandText = """
                    SELECT VehicleId, Status, StartDate, EndDate
                    FROM Rentals
                    WHERE Id = $rentalId;
                    """;
                rentalCmd.Parameters.AddWithValue("$rentalId", rentalId);

                using var reader = rentalCmd.ExecuteReader();
                if (!reader.Read())
                {
                    reader.Close();
                    transaction.Rollback();
                    return (false, "Kiralama talebi bulunamadı.");
                }

                vehicleId = reader.GetInt32(0);
                currentStatus = reader.GetString(1);
                startDateText = reader.GetString(2);
                endDateText = reader.GetString(3);
            }

            if (currentStatus != "Pending")
            {
                transaction.Rollback();
                return (false, "Yalnızca beklemedeki talepler onaylanabilir.");
            }

            string vehicleStatus;
            using (var vehicleCmd = connection.CreateCommand())
            {
                vehicleCmd.Transaction = transaction;
                vehicleCmd.CommandText = "SELECT Status FROM Vehicles WHERE Id = $vehicleId;";
                vehicleCmd.Parameters.AddWithValue("$vehicleId", vehicleId);

                object? result = vehicleCmd.ExecuteScalar();
                if (result is null)
                {
                    transaction.Rollback();
                    return (false, "İlgili araç bulunamadı.");
                }

                vehicleStatus = result.ToString() ?? string.Empty;
            }

            if (vehicleStatus != "Available")
            {
                transaction.Rollback();
                return (false, $"Araç şu anda kiralamaya uygun değil (Durum: {vehicleStatus}). Onay verilemez.");
            }

            using (var overlapCmd = connection.CreateCommand())
            {
                overlapCmd.Transaction = transaction;
                overlapCmd.CommandText = """
                    SELECT Id, StartDate, EndDate
                    FROM Rentals
                    WHERE VehicleId = $vehicleId
                      AND Id <> $rentalId
                      AND Status IN ('Approved', 'Rented')
                      AND date(StartDate) < date($endDate)
                      AND date(EndDate) > date($startDate)
                    LIMIT 1;
                    """;
                overlapCmd.Parameters.AddWithValue("$vehicleId", vehicleId);
                overlapCmd.Parameters.AddWithValue("$rentalId", rentalId);
                overlapCmd.Parameters.AddWithValue("$startDate", startDateText);
                overlapCmd.Parameters.AddWithValue("$endDate", endDateText);

                using var reader = overlapCmd.ExecuteReader();
                if (reader.Read())
                {
                    int conflictId = reader.GetInt32(0);
                    DateTime conflictStart = ParseDbDate(reader.GetString(1));
                    DateTime conflictEnd = ParseDbDate(reader.GetString(2));
                    reader.Close();
                    transaction.Rollback();
                    return (false, $"Tarih çakışması: Bu araç #{conflictId} numaralı kiralama ({conflictStart:dd.MM.yyyy} - {conflictEnd:dd.MM.yyyy}) ile çakışıyor.");
                }
            }

            int? overdueRentalId = null;
            using (var overdueCmd = connection.CreateCommand())
            {
                overdueCmd.Transaction = transaction;
                overdueCmd.CommandText = """
                    SELECT Id
                    FROM Rentals
                    WHERE VehicleId = $vehicleId
                      AND Id <> $rentalId
                      AND Status = 'Rented'
                      AND date(EndDate) < date($today)
                    ORDER BY date(EndDate) ASC
                    LIMIT 1;
                    """;
                overdueCmd.Parameters.AddWithValue("$vehicleId", vehicleId);
                overdueCmd.Parameters.AddWithValue("$rentalId", rentalId);
                overdueCmd.Parameters.AddWithValue("$today", FormatDbDate(DateTime.Today));

                object? result = overdueCmd.ExecuteScalar();
                if (result is not null && result != DBNull.Value)
                    overdueRentalId = Convert.ToInt32(result, CultureInfo.InvariantCulture);
            }

            using (var updateCmd = connection.CreateCommand())
            {
                updateCmd.Transaction = transaction;
                updateCmd.CommandText = """
                    UPDATE Rentals
                    SET Status = 'Approved'
                    WHERE Id = $rentalId AND Status = 'Pending';
                    """;
                updateCmd.Parameters.AddWithValue("$rentalId", rentalId);

                if (updateCmd.ExecuteNonQuery() != 1)
                {
                    transaction.Rollback();
                    return (false, "Talep onaylanamadı. Kayıt durumu değişmiş olabilir.");
                }
            }

            transaction.Commit();

            if (overdueRentalId.HasValue)
            {
                return (true, $"#{rentalId} numaralı talep onaylandı. Uyarı: Bu aracın #{overdueRentalId.Value} numaralı kiralaması gecikmiş durumda; iade alınmadan teslim edilemez.");
            }

            return (true, $"#{rentalId} numaralı kiralama talebi onaylandı.");
        }
        catch (SqliteException ex)
        {
            SafeRollback(transaction);
            return (false, "Veritabanı hatası: " + ex.Message);
        }
    }

    public static (bool Success, string Message) RejectRental(int rentalId, string? reason = null)
    {
        using var connection = DatabaseService.GetConnection();
        using var transaction = connection.BeginTransaction();

        try
        {
            string currentStatus;
            string existingNote;

            using (var rentalCmd = connection.CreateCommand())
            {
                rentalCmd.Transaction = transaction;
                rentalCmd.CommandText = """
                    SELECT Status, DamageNote
                    FROM Rentals
                    WHERE Id = $rentalId;
                    """;
                rentalCmd.Parameters.AddWithValue("$rentalId", rentalId);

                using var reader = rentalCmd.ExecuteReader();
                if (!reader.Read())
                {
                    reader.Close();
                    transaction.Rollback();
                    return (false, "Kiralama talebi bulunamadı.");
                }

                currentStatus = reader.GetString(0);
                existingNote = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            }

            if (currentStatus != "Pending")
            {
                transaction.Rollback();
                return (false, "Yalnızca beklemedeki talepler reddedilebilir.");
            }

            string updatedNote = AppendNote(existingNote, "Red", reason);

            using (var updateCmd = connection.CreateCommand())
            {
                updateCmd.Transaction = transaction;
                updateCmd.CommandText = """
                    UPDATE Rentals
                    SET Status = 'Rejected',
                        DamageNote = $damageNote
                    WHERE Id = $rentalId AND Status = 'Pending';
                    """;
                updateCmd.Parameters.AddWithValue("$rentalId", rentalId);
                updateCmd.Parameters.AddWithValue("$damageNote", updatedNote);

                if (updateCmd.ExecuteNonQuery() != 1)
                {
                    transaction.Rollback();
                    return (false, "Talep reddedilemedi. Kayıt durumu değişmiş olabilir.");
                }
            }

            transaction.Commit();
            return (true, $"#{rentalId} numaralı kiralama talebi reddedildi.");
        }
        catch (SqliteException ex)
        {
            SafeRollback(transaction);
            return (false, "Veritabanı hatası: " + ex.Message);
        }
    }

    public static (bool Success, string Message) DeliverRental(
        int rentalId,
        DateTime deliveryDate,
        int deliveryMileage,
        string? deliveryNote = null)
    {
        if (deliveryMileage < 0)
            return (false, "Teslim kilometresi negatif olamaz.");

        DateTime normalizedDate = deliveryDate.Date;

        using var connection = DatabaseService.GetConnection();
        using var transaction = connection.BeginTransaction();

        try
        {
            int vehicleId;
            string currentStatus;
            string existingNote;

            using (var rentalCmd = connection.CreateCommand())
            {
                rentalCmd.Transaction = transaction;
                rentalCmd.CommandText = """
                    SELECT VehicleId, Status, DamageNote
                    FROM Rentals
                    WHERE Id = $rentalId;
                    """;
                rentalCmd.Parameters.AddWithValue("$rentalId", rentalId);

                using var reader = rentalCmd.ExecuteReader();
                if (!reader.Read())
                {
                    reader.Close();
                    transaction.Rollback();
                    return (false, "Kiralama kaydı bulunamadı.");
                }

                vehicleId = reader.GetInt32(0);
                currentStatus = reader.GetString(1);
                existingNote = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
            }

            if (currentStatus != "Approved")
            {
                transaction.Rollback();
                return (false, "Yalnızca onaylanmış talepler teslim edilebilir.");
            }

            int currentVehicleMileage;
            string vehicleStatus;
            string plate;

            using (var vehicleCmd = connection.CreateCommand())
            {
                vehicleCmd.Transaction = transaction;
                vehicleCmd.CommandText = """
                    SELECT Mileage, Status, Plate
                    FROM Vehicles
                    WHERE Id = $vehicleId;
                    """;
                vehicleCmd.Parameters.AddWithValue("$vehicleId", vehicleId);

                using var reader = vehicleCmd.ExecuteReader();
                if (!reader.Read())
                {
                    reader.Close();
                    transaction.Rollback();
                    return (false, "İlgili araç bulunamadı.");
                }

                currentVehicleMileage = reader.GetInt32(0);
                vehicleStatus = reader.GetString(1);
                plate = reader.GetString(2);
            }

            if (vehicleStatus != "Available")
            {
                transaction.Rollback();
                return (false, $"{plate} plakalı araç şu anda teslimata uygun değil (Durum: {vehicleStatus}).");
            }

            using (var activeCmd = connection.CreateCommand())
            {
                activeCmd.Transaction = transaction;
                activeCmd.CommandText = """
                    SELECT Id, EndDate
                    FROM Rentals
                    WHERE VehicleId = $vehicleId
                      AND Id <> $rentalId
                      AND Status = 'Rented'
                    ORDER BY date(EndDate) ASC
                    LIMIT 1;
                    """;
                activeCmd.Parameters.AddWithValue("$vehicleId", vehicleId);
                activeCmd.Parameters.AddWithValue("$rentalId", rentalId);

                using var reader = activeCmd.ExecuteReader();
                if (reader.Read())
                {
                    int otherId = reader.GetInt32(0);
                    DateTime otherEndDate = ParseDbDate(reader.GetString(1));
                    reader.Close();
                    transaction.Rollback();

                    if (otherEndDate.Date < DateTime.Today)
                    {
                        return (false, $"Teslim engellendi: {plate} plakalı araç #{otherId} numaralı kiralamada gecikmiş durumda (Planlanan iade: {otherEndDate:dd.MM.yyyy}). Önce iade alınmalıdır.");
                    }

                    return (false, $"Teslim engellendi: {plate} plakalı araç şu anda #{otherId} numaralı kiralamada müşteride. Önce iade alınmalıdır.");
                }
            }

            if (deliveryMileage < currentVehicleMileage)
            {
                transaction.Rollback();
                return (false, $"Teslim kilometresi aracın mevcut kilometresinden ({currentVehicleMileage:N0} km) küçük olamaz.");
            }

            string updatedNote = AppendNote(existingNote, "Teslim", deliveryNote);

            using (var updateRentalCmd = connection.CreateCommand())
            {
                updateRentalCmd.Transaction = transaction;
                updateRentalCmd.CommandText = """
                    UPDATE Rentals
                    SET Status = 'Rented',
                        DeliveryDate = $deliveryDate,
                        DeliveryMileage = $deliveryMileage,
                        DamageNote = $damageNote
                    WHERE Id = $rentalId AND Status = 'Approved';
                    """;
                updateRentalCmd.Parameters.AddWithValue("$rentalId", rentalId);
                updateRentalCmd.Parameters.AddWithValue("$deliveryDate", FormatDbDate(normalizedDate));
                updateRentalCmd.Parameters.AddWithValue("$deliveryMileage", deliveryMileage);
                updateRentalCmd.Parameters.AddWithValue("$damageNote", updatedNote);

                if (updateRentalCmd.ExecuteNonQuery() != 1)
                {
                    transaction.Rollback();
                    return (false, "Araç teslim edilemedi. Kayıt durumu değişmiş olabilir.");
                }
            }

            if (deliveryMileage > currentVehicleMileage)
            {
                using var updateVehicleCmd = connection.CreateCommand();
                updateVehicleCmd.Transaction = transaction;
                updateVehicleCmd.CommandText = """
                    UPDATE Vehicles
                    SET Mileage = $mileage
                    WHERE Id = $vehicleId;
                    """;
                updateVehicleCmd.Parameters.AddWithValue("$mileage", deliveryMileage);
                updateVehicleCmd.Parameters.AddWithValue("$vehicleId", vehicleId);
                updateVehicleCmd.ExecuteNonQuery();
            }

            transaction.Commit();
            return (true, $"#{rentalId} numaralı kiralama için {plate} teslim edildi ({normalizedDate:dd.MM.yyyy}, {deliveryMileage:N0} km).");
        }
        catch (SqliteException ex)
        {
            SafeRollback(transaction);
            return (false, "Veritabanı hatası: " + ex.Message);
        }
    }

    public static (bool Success, string Message) ReturnRental(
        int rentalId,
        DateTime returnDate,
        int returnMileage,
        string? damageNote = null,
        bool sendToMaintenance = false)
    {
        if (returnMileage < 0)
            return (false, "İade kilometresi negatif olamaz.");

        DateTime normalizedDate = returnDate.Date;

        using var connection = DatabaseService.GetConnection();
        using var transaction = connection.BeginTransaction();

        try
        {
            int vehicleId;
            string currentStatus;
            DateTime endDate;
            DateTime? deliveryDate;
            int? deliveryMileage;
            string existingNote;

            using (var rentalCmd = connection.CreateCommand())
            {
                rentalCmd.Transaction = transaction;
                rentalCmd.CommandText = """
                    SELECT VehicleId, Status, EndDate, DeliveryDate, DeliveryMileage, DamageNote
                    FROM Rentals
                    WHERE Id = $rentalId;
                    """;
                rentalCmd.Parameters.AddWithValue("$rentalId", rentalId);

                using var reader = rentalCmd.ExecuteReader();
                if (!reader.Read())
                {
                    reader.Close();
                    transaction.Rollback();
                    return (false, "Kiralama kaydı bulunamadı.");
                }

                vehicleId = reader.GetInt32(0);
                currentStatus = reader.GetString(1);
                endDate = ParseDbDate(reader.GetString(2));
                deliveryDate = reader.IsDBNull(3) ? null : ParseDbDate(reader.GetString(3));
                deliveryMileage = reader.IsDBNull(4) ? null : reader.GetInt32(4);
                existingNote = reader.IsDBNull(5) ? string.Empty : reader.GetString(5);
            }

            if (currentStatus != "Rented")
            {
                transaction.Rollback();
                return (false, "Yalnızca kiradaki (teslim edilmiş) araçlar iade alınabilir.");
            }

            int currentVehicleMileage;
            string plate;

            using (var vehicleCmd = connection.CreateCommand())
            {
                vehicleCmd.Transaction = transaction;
                vehicleCmd.CommandText = "SELECT Mileage, Plate FROM Vehicles WHERE Id = $vehicleId;";
                vehicleCmd.Parameters.AddWithValue("$vehicleId", vehicleId);

                using var reader = vehicleCmd.ExecuteReader();
                if (!reader.Read())
                {
                    reader.Close();
                    transaction.Rollback();
                    return (false, "İlgili araç bulunamadı.");
                }

                currentVehicleMileage = reader.GetInt32(0);
                plate = reader.GetString(1);
            }

            if (deliveryDate.HasValue && normalizedDate < deliveryDate.Value.Date)
            {
                transaction.Rollback();
                return (false, $"İade tarihi teslim tarihinden ({deliveryDate.Value:dd.MM.yyyy}) önce olamaz.");
            }

            int minMileage = deliveryMileage ?? currentVehicleMileage;
            if (returnMileage < minMileage)
            {
                transaction.Rollback();
                return (false, $"İade kilometresi teslim kilometresinden ({minMileage:N0} km) küçük olamaz.");
            }

            int lateDays = normalizedDate > endDate.Date
                ? (normalizedDate - endDate.Date).Days
                : 0;

            string updatedNote = AppendNote(existingNote, "İade", damageNote);
            if (lateDays > 0)
            {
                updatedNote = AppendNote(updatedNote, "Gecikme", $"{lateDays} gün gecikmeli iade edildi.");
            }

            using (var updateRentalCmd = connection.CreateCommand())
            {
                updateRentalCmd.Transaction = transaction;
                updateRentalCmd.CommandText = """
                    UPDATE Rentals
                    SET Status = 'Returned',
                        ReturnDate = $returnDate,
                        ReturnMileage = $returnMileage,
                        DamageNote = $damageNote
                    WHERE Id = $rentalId AND Status = 'Rented';
                    """;
                updateRentalCmd.Parameters.AddWithValue("$rentalId", rentalId);
                updateRentalCmd.Parameters.AddWithValue("$returnDate", FormatDbDate(normalizedDate));
                updateRentalCmd.Parameters.AddWithValue("$returnMileage", returnMileage);
                updateRentalCmd.Parameters.AddWithValue("$damageNote", updatedNote);

                if (updateRentalCmd.ExecuteNonQuery() != 1)
                {
                    transaction.Rollback();
                    return (false, "İade işlemi tamamlanamadı. Kayıt durumu değişmiş olabilir.");
                }
            }

            using (var updateVehicleCmd = connection.CreateCommand())
            {
                updateVehicleCmd.Transaction = transaction;
                updateVehicleCmd.CommandText = """
                    UPDATE Vehicles
                    SET Mileage = $mileage,
                        Status = CASE WHEN $maintenance = 1 THEN 'Maintenance' ELSE Status END
                    WHERE Id = $vehicleId;
                    """;
                updateVehicleCmd.Parameters.AddWithValue("$mileage", returnMileage);
                updateVehicleCmd.Parameters.AddWithValue("$maintenance", sendToMaintenance ? 1 : 0);
                updateVehicleCmd.Parameters.AddWithValue("$vehicleId", vehicleId);
                updateVehicleCmd.ExecuteNonQuery();
            }

            transaction.Commit();

            int drivenKm = returnMileage - minMileage;
            string extraInfo = string.Empty;
            if (lateDays > 0)
                extraInfo += $" ({lateDays} gün gecikmeli)";
            if (sendToMaintenance)
                extraInfo += " — Araç bakıma alındı.";

            return (true, $"#{rentalId} numaralı kiralama iade alındı ({plate}, +{drivenKm:N0} km).{extraInfo}");
        }
        catch (SqliteException ex)
        {
            SafeRollback(transaction);
            return (false, "Veritabanı hatası: " + ex.Message);
        }
    }

    private static bool ContainsTurkish(string source, string query)
    {
        return TurkishCompare.IndexOf(source, query, CompareOptions.IgnoreCase) >= 0;
    }

    private static string AppendNote(string existingNote, string label, string? newNote)
    {
        if (string.IsNullOrWhiteSpace(newNote))
            return existingNote;

        string formatted = $"[{label}] {newNote.Trim()}";
        return string.IsNullOrWhiteSpace(existingNote)
            ? formatted
            : $"{existingNote.Trim()}{Environment.NewLine}{formatted}";
    }

    private static string FormatDbDate(DateTime date)
    {
        return date.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static DateTime ParseDbDate(string value)
    {
        if (DateTime.TryParseExact(
                value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime exactDate))
        {
            return exactDate;
        }

        return DateTime.Parse(value, CultureInfo.InvariantCulture);
    }

    private static void SafeRollback(SqliteTransaction transaction)
    {
        try { transaction.Rollback(); } catch { }
    }
}