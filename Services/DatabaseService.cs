using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using AracKiralamaSistemi.Models;
using Microsoft.Data.Sqlite;

namespace AracKiralamaSistemi.Services;

public static class DatabaseService
{
    // bin/Debug/net8.0 altında oluşur; GitHub push sırasında çakışma çıkarmaz.
    private static readonly string DbPath =
        Path.Combine(AppContext.BaseDirectory, "arac_kiralama.db");

    public static string ConnectionString => $"Data Source={DbPath}";

    public static SqliteConnection GetConnection()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();

        using var pragmaCommand = connection.CreateCommand();
        pragmaCommand.CommandText = "PRAGMA foreign_keys = ON;";
        pragmaCommand.ExecuteNonQuery();

        return connection;
    }

    public static string HashPassword(string password)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes);
    }

    public static void InitializeDatabase()
    {
        using var connection = GetConnection();

        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL,
                Email TEXT NOT NULL UNIQUE,
                Password TEXT NOT NULL,
                Phone TEXT NOT NULL,
                Role TEXT NOT NULL CHECK(Role IN ('Customer', 'Staff', 'Admin'))
            );

            CREATE TABLE IF NOT EXISTS Vehicles (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Plate TEXT NOT NULL UNIQUE,
                Brand TEXT NOT NULL,
                Model TEXT NOT NULL,
                Year INTEGER NOT NULL,
                Category TEXT NOT NULL,
                FuelType TEXT NOT NULL,
                Transmission TEXT NOT NULL,
                Mileage INTEGER NOT NULL CHECK(Mileage >= 0),
                DailyPrice REAL NOT NULL CHECK(DailyPrice > 0),
                ImagePath TEXT DEFAULT '',
                Status TEXT NOT NULL CHECK(Status IN ('Available', 'Maintenance', 'Inactive'))
            );

            CREATE TABLE IF NOT EXISTS Rentals (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER NOT NULL,
                VehicleId INTEGER NOT NULL,
                StartDate TEXT NOT NULL,
                EndDate TEXT NOT NULL,
                TotalDays INTEGER NOT NULL,
                DailyPriceAtBooking REAL NOT NULL,
                TotalPrice REAL NOT NULL,
                Status TEXT NOT NULL CHECK(Status IN ('Pending', 'Approved', 'Rented', 'Returned', 'Rejected', 'Cancelled')),
                DeliveryDate TEXT,
                ReturnDate TEXT,
                DeliveryMileage INTEGER,
                ReturnMileage INTEGER,
                DamageNote TEXT DEFAULT '',
                FOREIGN KEY (UserId) REFERENCES Users(Id),
                FOREIGN KEY (VehicleId) REFERENCES Vehicles(Id)
            );
            """;
        command.ExecuteNonQuery();

        SeedData(connection);
    }

    private static void SeedData(SqliteConnection connection)
    {
        if (GetCount(connection, "Users") == 0)
        {
            InsertSeedUser(connection, "Sistem Yöneticisi", "admin@arackiralama.com", "Admin123", "05001112233", "Admin");
            InsertSeedUser(connection, "Kiralama Personeli", "personel@arackiralama.com", "Staff123", "05004445566", "Staff");
            InsertSeedUser(connection, "Örnek Müşteri", "musteri@arackiralama.com", "Musteri123", "05007778899", "Customer");
        }

        if (GetCount(connection, "Vehicles") == 0)
        {
            InsertSeedVehicle(connection, "34 ABC 101", "Renault", "Clio", 2023, "Hatchback", "Benzin", "Otomatik", 18500, 1200.0, "", "Available");
            InsertSeedVehicle(connection, "34 DEF 202", "Toyota", "Corolla", 2024, "Sedan", "Hibrit", "Otomatik", 12000, 1650.0, "", "Available");
            InsertSeedVehicle(connection, "39 GHI 303", "Volkswagen", "Tiguan", 2022, "SUV", "Dizel", "Otomatik", 42000, 2200.0, "", "Available");
            InsertSeedVehicle(connection, "06 JKL 404", "Fiat", "Egea", 2023, "Sedan", "Dizel", "Manuel", 31000, 1100.0, "", "Available");
            InsertSeedVehicle(connection, "34 MNO 505", "Tesla", "Model Y", 2024, "SUV", "Elektrik", "Otomatik", 9500, 2900.0, "", "Maintenance");
        }

        if (GetCount(connection, "Rentals") == 0)
        {
            int customerId = GetUserIdByEmail(connection, "musteri@arackiralama.com");
            int clioId = GetVehicleIdByPlate(connection, "34 ABC 101");
            int corollaId = GetVehicleIdByPlate(connection, "34 DEF 202");

            if (customerId > 0 && clioId > 0)
            {
                DateTime start = DateTime.Today.AddDays(2);
                DateTime end = DateTime.Today.AddDays(5);
                InsertSeedRental(connection, customerId, clioId, start, end, 3, 1200.0, 3600.0, "Pending", null, null, null, null, "");
            }

            if (customerId > 0 && corollaId > 0)
            {
                DateTime start = DateTime.Today.AddDays(-6);
                DateTime end = DateTime.Today.AddDays(-3);
                InsertSeedRental(connection, customerId, corollaId, start, end, 3, 1650.0, 4950.0, "Returned", start, end, 11650, 12000, "Hasar yok");
            }
        }
    }

    public static User? Login(string email, string password)
    {
        using var connection = GetConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, FullName, Email, Password, Phone, Role
            FROM Users
            WHERE LOWER(Email) = LOWER($email) AND Password = $password
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$email", email.Trim());
        command.Parameters.AddWithValue("$password", HashPassword(password));

        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;

        return new User
        {
            Id = reader.GetInt32(0),
            FullName = reader.GetString(1),
            Email = reader.GetString(2),
            Password = reader.GetString(3),
            Phone = reader.GetString(4),
            Role = reader.GetString(5)
        };
    }

    public static (bool Success, string Message) Register(User user)
    {
        string normalizedEmail = user.Email.Trim().ToLowerInvariant();

        using var connection = GetConnection();

        using (var checkCmd = connection.CreateCommand())
        {
            checkCmd.CommandText = "SELECT COUNT(*) FROM Users WHERE LOWER(Email) = $email;";
            checkCmd.Parameters.AddWithValue("$email", normalizedEmail);
            long existingCount = Convert.ToInt64(checkCmd.ExecuteScalar(), CultureInfo.InvariantCulture);

            if (existingCount > 0)
                return (false, "Bu e-posta adresi zaten kayıtlı.");
        }

        try
        {
            using var insertCmd = connection.CreateCommand();
            insertCmd.CommandText = """
                INSERT INTO Users (FullName, Email, Password, Phone, Role)
                VALUES ($fullName, $email, $password, $phone, $role);
                """;
            insertCmd.Parameters.AddWithValue("$fullName", user.FullName.Trim());
            insertCmd.Parameters.AddWithValue("$email", normalizedEmail);
            insertCmd.Parameters.AddWithValue("$password", HashPassword(user.Password));
            insertCmd.Parameters.AddWithValue("$phone", user.Phone.Trim());
            insertCmd.Parameters.AddWithValue("$role", "Customer");
            insertCmd.ExecuteNonQuery();

            return (true, "Kayıt başarılı! Giriş yapabilirsiniz.");
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            return (false, "Bu e-posta adresi zaten kayıtlı.");
        }
        catch (Exception ex)
        {
            return (false, $"Kayıt sırasında hata oluştu: {ex.Message}");
        }
    }

    private static long GetCount(SqliteConnection connection, string tableName)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM {tableName};";
        return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static int GetUserIdByEmail(SqliteConnection connection, string email)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT Id FROM Users WHERE LOWER(Email) = LOWER($email) LIMIT 1;";
        cmd.Parameters.AddWithValue("$email", email);
        object? result = cmd.ExecuteScalar();
        return result is null ? 0 : Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    private static int GetVehicleIdByPlate(SqliteConnection connection, string plate)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT Id FROM Vehicles WHERE Plate = $plate LIMIT 1;";
        cmd.Parameters.AddWithValue("$plate", plate);
        object? result = cmd.ExecuteScalar();
        return result is null ? 0 : Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    private static void InsertSeedUser(SqliteConnection connection, string fullName, string email, string password, string phone, string role)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Users (FullName, Email, Password, Phone, Role)
            VALUES ($fullName, $email, $password, $phone, $role);
            """;
        cmd.Parameters.AddWithValue("$fullName", fullName);
        cmd.Parameters.AddWithValue("$email", email);
        cmd.Parameters.AddWithValue("$password", HashPassword(password));
        cmd.Parameters.AddWithValue("$phone", phone);
        cmd.Parameters.AddWithValue("$role", role);
        cmd.ExecuteNonQuery();
    }

    private static void InsertSeedVehicle(
        SqliteConnection connection,
        string plate, string brand, string model, int year,
        string category, string fuelType, string transmission,
        int mileage, double dailyPrice, string imagePath, string status)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Vehicles (Plate, Brand, Model, Year, Category, FuelType, Transmission, Mileage, DailyPrice, ImagePath, Status)
            VALUES ($plate, $brand, $model, $year, $category, $fuelType, $transmission, $mileage, $dailyPrice, $imagePath, $status);
            """;
        cmd.Parameters.AddWithValue("$plate", plate);
        cmd.Parameters.AddWithValue("$brand", brand);
        cmd.Parameters.AddWithValue("$model", model);
        cmd.Parameters.AddWithValue("$year", year);
        cmd.Parameters.AddWithValue("$category", category);
        cmd.Parameters.AddWithValue("$fuelType", fuelType);
        cmd.Parameters.AddWithValue("$transmission", transmission);
        cmd.Parameters.AddWithValue("$mileage", mileage);
        cmd.Parameters.AddWithValue("$dailyPrice", dailyPrice);
        cmd.Parameters.AddWithValue("$imagePath", imagePath);
        cmd.Parameters.AddWithValue("$status", status);
        cmd.ExecuteNonQuery();
    }

    private static void InsertSeedRental(
        SqliteConnection connection,
        int userId, int vehicleId, DateTime startDate, DateTime endDate,
        int totalDays, double dailyPrice, double totalPrice, string status,
        DateTime? deliveryDate, DateTime? returnDate,
        int? deliveryMileage, int? returnMileage, string damageNote)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Rentals
            (UserId, VehicleId, StartDate, EndDate, TotalDays, DailyPriceAtBooking, TotalPrice, Status, DeliveryDate, ReturnDate, DeliveryMileage, ReturnMileage, DamageNote)
            VALUES
            ($userId, $vehicleId, $startDate, $endDate, $totalDays, $dailyPrice, $totalPrice, $status, $deliveryDate, $returnDate, $deliveryMileage, $returnMileage, $damageNote);
            """;
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.Parameters.AddWithValue("$vehicleId", vehicleId);
        cmd.Parameters.AddWithValue("$startDate", startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$endDate", endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$totalDays", totalDays);
        cmd.Parameters.AddWithValue("$dailyPrice", dailyPrice);
        cmd.Parameters.AddWithValue("$totalPrice", totalPrice);
        cmd.Parameters.AddWithValue("$status", status);
        cmd.Parameters.AddWithValue("$deliveryDate", deliveryDate.HasValue ? deliveryDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DBNull.Value);
        cmd.Parameters.AddWithValue("$returnDate", returnDate.HasValue ? returnDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DBNull.Value);
        cmd.Parameters.AddWithValue("$deliveryMileage", deliveryMileage.HasValue ? deliveryMileage.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$returnMileage", returnMileage.HasValue ? returnMileage.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$damageNote", damageNote);
        cmd.ExecuteNonQuery();
    }
}