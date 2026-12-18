using System;
using System.Collections.Generic;
using System.Globalization;
using AracKiralamaSistemi.Models;

namespace AracKiralamaSistemi.Services;

public class RentalDisplayItem
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public string VehicleInfo { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int TotalDays { get; set; }
    public decimal TotalPrice { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusTurkish => Status switch
    {
        "Pending" => "Beklemede",
        "Approved" => "Onaylandı",
        "Rented" => "Kiralandı",
        "Returned" => "İade Edildi",
        "Rejected" => "Reddedildi",
        "Cancelled" => "İptal Edildi",
        _ => Status
    };
    public bool CanCancel => Status == "Pending";
}

public static class RentalService
{
    public static bool IsVehicleAvailable(int vehicleId, DateTime startDate, DateTime endDate)
    {
        using var connection = DatabaseService.GetConnection();

        using (var statusCmd = connection.CreateCommand())
        {
            statusCmd.CommandText = "SELECT Status FROM Vehicles WHERE Id = $id LIMIT 1;";
            statusCmd.Parameters.AddWithValue("$id", vehicleId);
            var statusObj = statusCmd.ExecuteScalar();
            if (statusObj is null || statusObj.ToString() != "Available")
                return false;
        }

        using (var overlapCmd = connection.CreateCommand())
        {
            overlapCmd.CommandText = """
                SELECT COUNT(*) FROM Rentals
                WHERE VehicleId = $vehicleId
                  AND Status IN ('Approved', 'Rented')
                  AND date(StartDate) < date($endDate)
                  AND date(EndDate) > date($startDate);
                """;
            overlapCmd.Parameters.AddWithValue("$vehicleId", vehicleId);
            overlapCmd.Parameters.AddWithValue("$startDate", startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            overlapCmd.Parameters.AddWithValue("$endDate", endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            long count = Convert.ToInt64(overlapCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            return count == 0;
        }
    }

    public static (bool Success, string Message) CreateRentalRequest(
        int userId, Vehicle vehicle, DateTime startDate, DateTime endDate)
    {
        DateTime start = startDate.Date;
        DateTime end = endDate.Date;
        DateTime today = DateTime.Today;

        // 1. Önce tarih doğrulamalarını kontrol et
        if (start < today)
            return (false, "Başlangıç tarihi geçmiş bir tarih olamaz.");

        if (end <= start)
            return (false, "Bitiş tarihi başlangıç tarihinden sonra olmalıdır.");

        // 2. Sonra araç durumu ve tarih çakışmasını kontrol et
        if (!IsVehicleAvailable(vehicle.Id, start, end))
            return (false, "Bu araç seçilen tarih aralığında müsait değildir.");

        int totalDays = (end - start).Days;
        decimal totalPrice = totalDays * vehicle.DailyPrice;

        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Rentals
            (UserId, VehicleId, StartDate, EndDate, TotalDays, DailyPriceAtBooking, TotalPrice, Status, DamageNote)
            VALUES
            ($userId, $vehicleId, $startDate, $endDate, $totalDays, $dailyPrice, $totalPrice, 'Pending', '');
            """;
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.Parameters.AddWithValue("$vehicleId", vehicle.Id);
        cmd.Parameters.AddWithValue("$startDate", start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$endDate", end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$totalDays", totalDays);
        cmd.Parameters.AddWithValue("$dailyPrice", Convert.ToDouble(vehicle.DailyPrice, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$totalPrice", Convert.ToDouble(totalPrice, CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();

        return (true, $"Kiralama talebi oluşturuldu. ({totalDays} gün, Toplam: {totalPrice:N2} ₺)");
    }

    public static List<RentalDisplayItem> GetRentalsByUser(int userId)
    {
        var list = new List<RentalDisplayItem>();
        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT r.Id, r.VehicleId, v.Brand || ' ' || v.Model || ' (' || v.Plate || ')',
                   r.StartDate, r.EndDate, r.TotalDays, r.TotalPrice, r.Status
            FROM Rentals r
            INNER JOIN Vehicles v ON v.Id = r.VehicleId
            WHERE r.UserId = $userId
            ORDER BY r.Id DESC;
            """;
        cmd.Parameters.AddWithValue("$userId", userId);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new RentalDisplayItem
            {
                Id = reader.GetInt32(0),
                VehicleId = reader.GetInt32(1),
                VehicleInfo = reader.GetString(2),
                StartDate = DateTime.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                EndDate = DateTime.ParseExact(reader.GetString(4), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                TotalDays = reader.GetInt32(5),
                TotalPrice = Convert.ToDecimal(reader.GetDouble(6), CultureInfo.InvariantCulture),
                Status = reader.GetString(7)
            });
        }

        return list;
    }

    public static (bool Success, string Message) CancelRental(int rentalId, int userId)
    {
        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE Rentals
            SET Status = 'Cancelled'
            WHERE Id = $rentalId AND UserId = $userId AND Status = 'Pending';
            """;
        cmd.Parameters.AddWithValue("$rentalId", rentalId);
        cmd.Parameters.AddWithValue("$userId", userId);

        int affected = cmd.ExecuteNonQuery();
        return affected > 0
            ? (true, "Talep başarıyla iptal edildi.")
            : (false, "Sadece beklemedeki talepler iptal edilebilir.");
    }
}