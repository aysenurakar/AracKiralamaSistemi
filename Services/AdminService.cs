using System;
using System.Collections.Generic;
using System.Globalization;
using AracKiralamaSistemi.Models;
using Microsoft.Data.Sqlite;

namespace AracKiralamaSistemi.Services;

public class AdminReportSummary
{
    public int TotalVehicles { get; set; }
    public int AvailableVehicles { get; set; }
    public int MaintenanceVehicles { get; set; }
    public int InactiveVehicles { get; set; }

    public int TotalUsers { get; set; }
    public int TotalCustomers { get; set; }
    public int TotalStaff { get; set; }
    public int TotalAdmins { get; set; }

    public int TotalRentals { get; set; }
    public int ActiveRentals { get; set; }
    public int ReturnedRentals { get; set; }
    public int OverdueRentals { get; set; }
    public int PendingRentals { get; set; }

    public decimal TotalRevenue { get; set; }
    public decimal ProjectedRevenue { get; set; }
}

public class AdminTopVehicleItem
{
    public string Plate { get; set; } = string.Empty;
    public string VehicleName { get; set; } = string.Empty;
    public int RentalCount { get; set; }
    public decimal TotalRevenue { get; set; }
}

public static class AdminService
{
    // --- ARAÇ FİLOSU YÖNETİMİ ---
    public static List<Vehicle> GetAllVehicles(string? searchText = null)
    {
        var list = new List<Vehicle>();
        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            cmd.CommandText = """
                SELECT Id, Plate, Brand, Model, Year, Category, FuelType, Transmission, Mileage, DailyPrice, ImagePath, Status
                FROM Vehicles
                WHERE LOWER(Plate) LIKE $q OR LOWER(Brand) LIKE $q OR LOWER(Model) LIKE $q
                ORDER BY Id DESC;
                """;
            cmd.Parameters.AddWithValue("$q", $"%{searchText.Trim().ToLowerInvariant()}%");
        }
        else
        {
            cmd.CommandText = """
                SELECT Id, Plate, Brand, Model, Year, Category, FuelType, Transmission, Mileage, DailyPrice, ImagePath, Status
                FROM Vehicles
                ORDER BY Id DESC;
                """;
        }

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Vehicle
            {
                Id = reader.GetInt32(0),
                Plate = reader.GetString(1),
                Brand = reader.GetString(2),
                Model = reader.GetString(3),
                Year = reader.GetInt32(4),
                Category = reader.GetString(5),
                FuelType = reader.GetString(6),
                Transmission = reader.GetString(7),
                Mileage = reader.GetInt32(8),
                DailyPrice = Convert.ToDecimal(reader.GetDouble(9), CultureInfo.InvariantCulture),
                ImagePath = reader.IsDBNull(10) ? string.Empty : reader.GetString(10),
                Status = reader.GetString(11)
            });
        }

        return list;
    }

    public static (bool Success, string Message) AddVehicle(Vehicle vehicle)
    {
        string? validation = ValidateVehicle(vehicle);
        if (validation != null) return (false, validation);

        try
        {
            using var connection = DatabaseService.GetConnection();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT INTO Vehicles
                (Plate, Brand, Model, Year, Category, FuelType, Transmission, Mileage, DailyPrice, ImagePath, Status)
                VALUES
                ($plate, $brand, $model, $year, $category, $fuelType, $transmission, $mileage, $dailyPrice, $imagePath, $status);
                """;
            BindVehicleParameters(cmd, vehicle);
            cmd.ExecuteNonQuery();
            return (true, $"{vehicle.Plate} plakalı araç filoya eklendi.");
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            return (false, "Bu plaka zaten sistemde kayıtlı.");
        }
        catch (Exception ex)
        {
            return (false, "Araç eklenirken hata oluştu: " + ex.Message);
        }
    }

    public static (bool Success, string Message) UpdateVehicle(Vehicle vehicle)
    {
        if (vehicle.Id <= 0) return (false, "Güncellenecek araç seçilmedi.");
        string? validation = ValidateVehicle(vehicle);
        if (validation != null) return (false, validation);

        try
        {
            using var connection = DatabaseService.GetConnection();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                UPDATE Vehicles
                SET Plate = $plate,
                    Brand = $brand,
                    Model = $model,
                    Year = $year,
                    Category = $category,
                    FuelType = $fuelType,
                    Transmission = $transmission,
                    Mileage = $mileage,
                    DailyPrice = $dailyPrice,
                    ImagePath = $imagePath,
                    Status = $status
                WHERE Id = $id;
                """;
            cmd.Parameters.AddWithValue("$id", vehicle.Id);
            BindVehicleParameters(cmd, vehicle);

            int affected = cmd.ExecuteNonQuery();
            return affected > 0
                ? (true, $"{vehicle.Plate} plakalı araç güncellendi.")
                : (false, "Araç bulunamadı.");
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            return (false, "Bu plaka başka bir araca ait.");
        }
        catch (Exception ex)
        {
            return (false, "Araç güncellenirken hata oluştu: " + ex.Message);
        }
    }

    public static (bool Success, string Message) UpdateVehicleStatus(int vehicleId, string newStatus)
    {
        if (newStatus is not ("Available" or "Maintenance" or "Inactive"))
            return (false, "Geçersiz araç durumu.");

        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE Vehicles SET Status = $status WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$status", newStatus);
        cmd.Parameters.AddWithValue("$id", vehicleId);

        int affected = cmd.ExecuteNonQuery();
        string trStatus = newStatus switch
        {
            "Available" => "Müsait",
            "Maintenance" => "Bakımda",
            "Inactive" => "Pasif",
            _ => newStatus
        };
        return affected > 0
            ? (true, $"Araç durumu '{trStatus}' olarak güncellendi.")
            : (false, "Araç bulunamadı.");
    }

    private static string? ValidateVehicle(Vehicle v)
    {
        if (string.IsNullOrWhiteSpace(v.Plate)) return "Plaka alanı boş bırakılamaz.";
        if (string.IsNullOrWhiteSpace(v.Brand)) return "Marka alanı boş bırakılamaz.";
        if (string.IsNullOrWhiteSpace(v.Model)) return "Model alanı boş bırakılamaz.";
        if (v.Year < 1990 || v.Year > DateTime.Today.Year + 1) return "Geçerli bir model yılı giriniz.";
        if (v.Mileage < 0) return "Kilometre negatif olamaz.";
        if (v.DailyPrice <= 0) return "Günlük ücret 0'dan büyük olmalıdır.";
        if (v.Status is not ("Available" or "Maintenance" or "Inactive")) return "Geçersiz araç durumu.";
        return null;
    }

    private static void BindVehicleParameters(SqliteCommand cmd, Vehicle v)
    {
        cmd.Parameters.AddWithValue("$plate", v.Plate.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("$brand", v.Brand.Trim());
        cmd.Parameters.AddWithValue("$model", v.Model.Trim());
        cmd.Parameters.AddWithValue("$year", v.Year);
        cmd.Parameters.AddWithValue("$category", string.IsNullOrWhiteSpace(v.Category) ? "Sedan" : v.Category.Trim());
        cmd.Parameters.AddWithValue("$fuelType", string.IsNullOrWhiteSpace(v.FuelType) ? "Benzin" : v.FuelType.Trim());
        cmd.Parameters.AddWithValue("$transmission", string.IsNullOrWhiteSpace(v.Transmission) ? "Otomatik" : v.Transmission.Trim());
        cmd.Parameters.AddWithValue("$mileage", v.Mileage);
        cmd.Parameters.AddWithValue("$dailyPrice", Convert.ToDouble(v.DailyPrice, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$imagePath", v.ImagePath ?? string.Empty);
        cmd.Parameters.AddWithValue("$status", v.Status);
    }

    // --- KULLANICI / ROL YÖNETİMİ ---
    public static List<User> GetAllUsers(string? searchText = null)
    {
        var list = new List<User>();
        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            cmd.CommandText = """
                SELECT Id, FullName, Email, Phone, Role
                FROM Users
                WHERE LOWER(FullName) LIKE $q OR LOWER(Email) LIKE $q OR LOWER(Role) LIKE $q
                ORDER BY Id ASC;
                """;
            cmd.Parameters.AddWithValue("$q", $"%{searchText.Trim().ToLowerInvariant()}%");
        }
        else
        {
            cmd.CommandText = "SELECT Id, FullName, Email, Phone, Role FROM Users ORDER BY Id ASC;";
        }

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new User
            {
                Id = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Email = reader.GetString(2),
                Phone = reader.GetString(3),
                Role = reader.GetString(4)
            });
        }

        return list;
    }

    public static (bool Success, string Message) UpdateUserRole(int userId, string newRole, int currentAdminId)
    {
        if (newRole is not ("Customer" or "Staff" or "Admin"))
            return (false, "Geçersiz rol seçimi.");

        if (userId == currentAdminId && newRole != "Admin")
            return (false, "Kendi yönetici yetkinizi düşüremezsiniz.");

        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE Users SET Role = $role WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$role", newRole);
        cmd.Parameters.AddWithValue("$id", userId);

        int affected = cmd.ExecuteNonQuery();
        return affected > 0
            ? (true, $"Kullanıcı rolü '{newRole}' olarak güncellendi.")
            : (false, "Kullanıcı bulunamadı.");
    }

    // --- RAPORLAR & İSTATİSTİKLER ---
    public static AdminReportSummary GetReportSummary()
    {
        var summary = new AdminReportSummary();
        using var connection = DatabaseService.GetConnection();

        using (var vCmd = connection.CreateCommand())
        {
            vCmd.CommandText = """
                SELECT
                    COUNT(*),
                    COALESCE(SUM(CASE WHEN Status = 'Available' THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN Status = 'Maintenance' THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN Status = 'Inactive' THEN 1 ELSE 0 END), 0)
                FROM Vehicles;
                """;
            using var r = vCmd.ExecuteReader();
            if (r.Read())
            {
                summary.TotalVehicles = r.GetInt32(0);
                summary.AvailableVehicles = r.GetInt32(1);
                summary.MaintenanceVehicles = r.GetInt32(2);
                summary.InactiveVehicles = r.GetInt32(3);
            }
        }

        using (var uCmd = connection.CreateCommand())
        {
            uCmd.CommandText = """
                SELECT
                    COUNT(*),
                    COALESCE(SUM(CASE WHEN Role = 'Customer' THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN Role = 'Staff' THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN Role = 'Admin' THEN 1 ELSE 0 END), 0)
                FROM Users;
                """;
            using var r = uCmd.ExecuteReader();
            if (r.Read())
            {
                summary.TotalUsers = r.GetInt32(0);
                summary.TotalCustomers = r.GetInt32(1);
                summary.TotalStaff = r.GetInt32(2);
                summary.TotalAdmins = r.GetInt32(3);
            }
        }

        using (var rCmd = connection.CreateCommand())
        {
            string todayText = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            rCmd.CommandText = """
                SELECT
                    COUNT(*),
                    COALESCE(SUM(CASE WHEN Status = 'Pending' THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN Status = 'Rented' THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN Status = 'Returned' THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN Status = 'Rented' AND date(EndDate) < date($today) THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN Status = 'Returned' THEN TotalPrice ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN Status IN ('Approved', 'Rented') THEN TotalPrice ELSE 0 END), 0)
                FROM Rentals;
                """;
            rCmd.Parameters.AddWithValue("$today", todayText);
            using var r = rCmd.ExecuteReader();
            if (r.Read())
            {
                summary.TotalRentals = r.GetInt32(0);
                summary.PendingRentals = r.GetInt32(1);
                summary.ActiveRentals = r.GetInt32(2);
                summary.ReturnedRentals = r.GetInt32(3);
                summary.OverdueRentals = r.GetInt32(4);
                summary.TotalRevenue = Convert.ToDecimal(r.GetDouble(5), CultureInfo.InvariantCulture);
                summary.ProjectedRevenue = Convert.ToDecimal(r.GetDouble(6), CultureInfo.InvariantCulture);
            }
        }

        return summary;
    }

    public static List<AdminTopVehicleItem> GetTopVehicles(int limit = 5)
    {
        var list = new List<AdminTopVehicleItem>();
        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                v.Plate,
                v.Brand || ' ' || v.Model || ' (' || v.Year || ')',
                COUNT(r.Id) AS RentalCount,
                COALESCE(SUM(CASE WHEN r.Status IN ('Approved', 'Rented', 'Returned') THEN r.TotalPrice ELSE 0 END), 0) AS Revenue
            FROM Vehicles v
            LEFT JOIN Rentals r ON r.VehicleId = v.Id
            GROUP BY v.Id
            ORDER BY RentalCount DESC, Revenue DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", limit);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new AdminTopVehicleItem
            {
                Plate = reader.GetString(0),
                VehicleName = reader.GetString(1),
                RentalCount = reader.GetInt32(2),
                TotalRevenue = Convert.ToDecimal(reader.GetDouble(3), CultureInfo.InvariantCulture)
            });
        }

        return list;
    }
}