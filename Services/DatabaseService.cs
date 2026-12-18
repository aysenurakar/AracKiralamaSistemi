using AracKiralamaSistemi.Models;
using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;

namespace AracKiralamaSistemi.Services;

public static class DatabaseService
{
    private static readonly string DbPath =
        Path.Combine(AppContext.BaseDirectory, "arac_kiralama.db");

    private static string ConnectionString =>
        $"Data Source={DbPath}";

    public static SqliteConnection GetConnection()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = ON;";
        command.ExecuteNonQuery();

        return connection;
    }

    public static string HashPassword(string password)
    {
        using SHA256 sha256 = SHA256.Create();

        byte[] bytes = Encoding.UTF8.GetBytes(password);
        byte[] hash = sha256.ComputeHash(bytes);

        return Convert.ToBase64String(hash);
    }

    public static void InitializeDatabase()
    {
        using var connection = GetConnection();

        string sql = @"
        CREATE TABLE IF NOT EXISTS Users (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            FullName TEXT NOT NULL,
            Email TEXT NOT NULL UNIQUE,
            Password TEXT NOT NULL,
            Phone TEXT NOT NULL,
            Role TEXT NOT NULL CHECK(Role IN ('Customer','Staff','Admin'))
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
            ImagePath TEXT,
            Status TEXT NOT NULL CHECK(Status IN ('Available','Maintenance','Inactive'))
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
            Status TEXT NOT NULL CHECK(
                Status IN ('Pending','Approved','Rented','Returned','Rejected','Cancelled')
            ),
            DeliveryDate TEXT,
            ReturnDate TEXT,
            DeliveryMileage INTEGER,
            ReturnMileage INTEGER,
            DamageNote TEXT,
            FOREIGN KEY(UserId) REFERENCES Users(Id),
            FOREIGN KEY(VehicleId) REFERENCES Vehicles(Id)
        );";

        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();

        SeedData(connection);
    }

    private static void SeedData(SqliteConnection connection)
    {
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT COUNT(*) FROM Users;";
            long count = (long)command.ExecuteScalar()!;

            if (count == 0)
            {
                InsertUser(connection, "Yönetici", "admin@arackiralama.com",
                    "Admin123", "05550000001", "Admin");

                InsertUser(connection, "Personel", "personel@arackiralama.com",
                    "Staff123", "05550000002", "Staff");

                InsertUser(connection, "Örnek Müşteri", "musteri@arackiralama.com",
                    "Musteri123", "05550000003", "Customer");
            }
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT COUNT(*) FROM Vehicles;";
            long count = (long)command.ExecuteScalar()!;

            if (count == 0)
            {
                InsertVehicle(connection, "34 ABC 101", "Renault", "Clio",
                    2023, "Hatchback", "Benzin", "Otomatik", 18500, 1200, "Available");

                InsertVehicle(connection, "34 DEF 202", "Toyota", "Corolla",
                    2024, "Sedan", "Hibrit", "Otomatik", 12000, 1650, "Available");

                InsertVehicle(connection, "39 GHI 303", "Volkswagen", "Tiguan",
                    2022, "SUV", "Dizel", "Otomatik", 42000, 2200, "Available");

                InsertVehicle(connection, "06 JKL 404", "Fiat", "Egea",
                    2023, "Sedan", "Dizel", "Manuel", 31000, 1100, "Available");

                InsertVehicle(connection, "34 MNO 505", "Tesla", "Model Y",
                    2024, "SUV", "Elektrik", "Otomatik", 9500, 2900, "Maintenance");
            }
        }
    }

    private static void InsertUser(
        SqliteConnection connection,
        string fullName,
        string email,
        string password,
        string phone,
        string role)
    {
        using var command = connection.CreateCommand();

        command.CommandText = @"
            INSERT INTO Users (FullName, Email, Password, Phone, Role)
            VALUES ($name, $email, $password, $phone, $role);";

        command.Parameters.AddWithValue("$name", fullName);
        command.Parameters.AddWithValue("$email", email.ToLowerInvariant());
        command.Parameters.AddWithValue("$password", HashPassword(password));
        command.Parameters.AddWithValue("$phone", phone);
        command.Parameters.AddWithValue("$role", role);

        command.ExecuteNonQuery();
    }

    private static void InsertVehicle(
        SqliteConnection connection,
        string plate,
        string brand,
        string model,
        int year,
        string category,
        string fuelType,
        string transmission,
        int mileage,
        decimal dailyPrice,
        string status)
    {
        using var command = connection.CreateCommand();

        command.CommandText = @"
            INSERT INTO Vehicles
            (Plate, Brand, Model, Year, Category, FuelType,
             Transmission, Mileage, DailyPrice, Status)
            VALUES
            ($plate, $brand, $model, $year, $category, $fuel,
             $transmission, $mileage, $price, $status);";

        command.Parameters.AddWithValue("$plate", plate);
        command.Parameters.AddWithValue("$brand", brand);
        command.Parameters.AddWithValue("$model", model);
        command.Parameters.AddWithValue("$year", year);
        command.Parameters.AddWithValue("$category", category);
        command.Parameters.AddWithValue("$fuel", fuelType);
        command.Parameters.AddWithValue("$transmission", transmission);
        command.Parameters.AddWithValue("$mileage", mileage);
        command.Parameters.AddWithValue("$price", (double)dailyPrice);
        command.Parameters.AddWithValue("$status", status);

        command.ExecuteNonQuery();
    }

    public static User? Login(string email, string password)
    {
        using var connection = GetConnection();
        using var command = connection.CreateCommand();

        command.CommandText = @"
            SELECT Id, FullName, Email, Password, Phone, Role
            FROM Users
            WHERE Email = $email AND Password = $password;";

        command.Parameters.AddWithValue("$email", email.Trim().ToLowerInvariant());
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

    public static (bool Success, string Message) Register(
        string fullName,
        string email,
        string password,
        string phone)
    {
        try
        {
            using var connection = GetConnection();

            using var checkCommand = connection.CreateCommand();
            checkCommand.CommandText =
                "SELECT COUNT(*) FROM Users WHERE Email = $email;";
            checkCommand.Parameters.AddWithValue(
                "$email", email.Trim().ToLowerInvariant());

            long count = (long)checkCommand.ExecuteScalar()!;

            if (count > 0)
                return (false, "Bu e-posta adresi zaten kayıtlı.");

            InsertUser(
                connection,
                fullName.Trim(),
                email.Trim().ToLowerInvariant(),
                password,
                phone.Trim(),
                "Customer");

            return (true, "Kayıt başarılı. Giriş yapabilirsiniz.");
        }
        catch (Exception ex)
        {
            return (false, "Kayıt sırasında hata oluştu: " + ex.Message);
        }
    }

    public static List<Vehicle> GetAvailableVehicles()
    {
        var vehicles = new List<Vehicle>();

        using var connection = GetConnection();
        using var command = connection.CreateCommand();

        command.CommandText = @"
            SELECT Id, Plate, Brand, Model, Year, Category, FuelType,
                   Transmission, Mileage, DailyPrice, ImagePath, Status
            FROM Vehicles
            WHERE Status = 'Available'
            ORDER BY Brand, Model;";

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            vehicles.Add(new Vehicle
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
                DailyPrice = Convert.ToDecimal(reader.GetDouble(9)),
                ImagePath = reader.IsDBNull(10) ? "" : reader.GetString(10),
                Status = reader.GetString(11)
            });
        }

        return vehicles;
    }

    public static List<Rental> GetRentalsForUser(int userId)
    {
        var rentals = new List<Rental>();

        using var connection = GetConnection();
        using var command = connection.CreateCommand();

        command.CommandText = @"
            SELECT
                r.Id, r.UserId, r.VehicleId, r.StartDate, r.EndDate,
                r.TotalDays, r.DailyPriceAtBooking, r.TotalPrice, r.Status,
                r.DeliveryDate, r.ReturnDate, r.DeliveryMileage,
                r.ReturnMileage, r.DamageNote,
                v.Brand || ' ' || v.Model, v.Plate
            FROM Rentals r
            INNER JOIN Vehicles v ON r.VehicleId = v.Id
            WHERE r.UserId = $userId
            ORDER BY r.Id DESC;";

        command.Parameters.AddWithValue("$userId", userId);

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            rentals.Add(new Rental
            {
                Id = reader.GetInt32(0),
                UserId = reader.GetInt32(1),
                VehicleId = reader.GetInt32(2),
                StartDate = DateTime.Parse(reader.GetString(3)),
                EndDate = DateTime.Parse(reader.GetString(4)),
                TotalDays = reader.GetInt32(5),
                DailyPriceAtBooking = Convert.ToDecimal(reader.GetDouble(6)),
                TotalPrice = Convert.ToDecimal(reader.GetDouble(7)),
                Status = reader.GetString(8),
                DeliveryDate = reader.IsDBNull(9) ? null : DateTime.Parse(reader.GetString(9)),
                ReturnDate = reader.IsDBNull(10) ? null : DateTime.Parse(reader.GetString(10)),
                DeliveryMileage = reader.IsDBNull(11) ? null : reader.GetInt32(11),
                ReturnMileage = reader.IsDBNull(12) ? null : reader.GetInt32(12),
                DamageNote = reader.IsDBNull(13) ? "" : reader.GetString(13),
                VehicleName = reader.GetString(14),
                Plate = reader.GetString(15)
            });
        }

        return rentals;
    }

    public static (bool Success, string Message) CreateRental(
        int userId,
        int vehicleId,
        DateTime startDate,
        DateTime endDate)
    {
        startDate = startDate.Date;
        endDate = endDate.Date;

        string? dateError =
            ValidationService.ValidateRentalDates(startDate, endDate);

        if (dateError != null)
            return (false, dateError);

        int totalDays = (endDate - startDate).Days;

        if (totalDays <= 0)
            return (false, "Kiralama süresi en az 1 gün olmalıdır.");

        using var connection = GetConnection();
        using var transaction = connection.BeginTransaction();

        try
        {
            // Aracın varlığını ve durumunu kontrol et.
            using var vehicleCommand = connection.CreateCommand();
            vehicleCommand.Transaction = transaction;
            vehicleCommand.CommandText = @"
                SELECT DailyPrice, Status
                FROM Vehicles
                WHERE Id = $id;";

            vehicleCommand.Parameters.AddWithValue("$id", vehicleId);

            using var vehicleReader = vehicleCommand.ExecuteReader();

            if (!vehicleReader.Read())
            {
                vehicleReader.Close();
                transaction.Rollback();
                return (false, "Araç bulunamadı.");
            }

            decimal dailyPrice =
                Convert.ToDecimal(vehicleReader.GetDouble(0));

            string vehicleStatus = vehicleReader.GetString(1);
            vehicleReader.Close();

            if (vehicleStatus != "Available")
            {
                transaction.Rollback();
                return (false, "Bu araç şu anda kiralamaya uygun değil.");
            }

            // Onaylanmış veya aktif kiralamalarla tarih çakışmasını kontrol et.
            using var overlapCommand = connection.CreateCommand();
            overlapCommand.Transaction = transaction;

            overlapCommand.CommandText = @"
                SELECT COUNT(*)
                FROM Rentals
                WHERE VehicleId = $vehicleId
                  AND Status IN ('Approved', 'Rented')
                  AND date(StartDate) < date($endDate)
                  AND date(EndDate) > date($startDate);";

            overlapCommand.Parameters.AddWithValue("$vehicleId", vehicleId);
            overlapCommand.Parameters.AddWithValue(
                "$startDate", startDate.ToString("yyyy-MM-dd"));
            overlapCommand.Parameters.AddWithValue(
                "$endDate", endDate.ToString("yyyy-MM-dd"));

            long overlapCount = (long)overlapCommand.ExecuteScalar()!;

            if (overlapCount > 0)
            {
                transaction.Rollback();
                return (false, "Araç seçtiğiniz tarihlerde başka bir müşteriye ayrılmış.");
            }

            decimal totalPrice = totalDays * dailyPrice;

            using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;

            insertCommand.CommandText = @"
                INSERT INTO Rentals
                (UserId, VehicleId, StartDate, EndDate, TotalDays,
                 DailyPriceAtBooking, TotalPrice, Status)
                VALUES
                ($userId, $vehicleId, $startDate, $endDate, $days,
                 $dailyPrice, $totalPrice, 'Pending');";

            insertCommand.Parameters.AddWithValue("$userId", userId);
            insertCommand.Parameters.AddWithValue("$vehicleId", vehicleId);
            insertCommand.Parameters.AddWithValue(
                "$startDate", startDate.ToString("yyyy-MM-dd"));
            insertCommand.Parameters.AddWithValue(
                "$endDate", endDate.ToString("yyyy-MM-dd"));
            insertCommand.Parameters.AddWithValue("$days", totalDays);
            insertCommand.Parameters.AddWithValue(
                "$dailyPrice", (double)dailyPrice);
            insertCommand.Parameters.AddWithValue(
                "$totalPrice", (double)totalPrice);

            insertCommand.ExecuteNonQuery();

            transaction.Commit();

            return (true,
                $"Kiralama talebiniz oluşturuldu. Toplam: {totalPrice:N2} TL");
        }
        catch (Exception ex)
        {
            try { transaction.Rollback(); } catch { }

            return (false, "Kiralama sırasında hata oluştu: " + ex.Message);
        }
    }

    public static (bool Success, string Message) CancelRental(
        int rentalId,
        int userId)
    {
        using var connection = GetConnection();
        using var command = connection.CreateCommand();

        command.CommandText = @"
            UPDATE Rentals
            SET Status = 'Cancelled'
            WHERE Id = $rentalId
              AND UserId = $userId
              AND Status = 'Pending';";

        command.Parameters.AddWithValue("$rentalId", rentalId);
        command.Parameters.AddWithValue("$userId", userId);

        int affectedRows = command.ExecuteNonQuery();

        if (affectedRows == 0)
        {
            return (false,
                "Talep bulunamadı veya yalnızca bekleyen talepler iptal edilebilir.");
        }

        return (true, "Kiralama talebiniz iptal edildi.");
    }
}