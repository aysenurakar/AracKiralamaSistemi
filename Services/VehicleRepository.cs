using System;
using System.Collections.Generic;
using System.Globalization;
using AracKiralamaSistemi.Models;

namespace AracKiralamaSistemi.Services;

public static class VehicleRepository
{
    public static List<Vehicle> GetFilteredVehicles(
        string? searchText = null,
        string? brand = null,
        string? category = null,
        string? fuelType = null,
        string? transmission = null,
        decimal? maxDailyPrice = null)
    {
        var vehicles = new List<Vehicle>();
        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();

        var conditions = new List<string> { "1 = 1" };

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            conditions.Add("(LOWER(Brand) LIKE $search OR LOWER(Model) LIKE $search OR LOWER(Plate) LIKE $search)");
            cmd.Parameters.AddWithValue("$search", $"%{searchText.Trim().ToLowerInvariant()}%");
        }

        if (!string.IsNullOrWhiteSpace(brand) && brand != "Tümü")
        {
            conditions.Add("Brand = $brand");
            cmd.Parameters.AddWithValue("$brand", brand);
        }

        if (!string.IsNullOrWhiteSpace(category) && category != "Tümü")
        {
            conditions.Add("Category = $category");
            cmd.Parameters.AddWithValue("$category", category);
        }

        if (!string.IsNullOrWhiteSpace(fuelType) && fuelType != "Tümü")
        {
            conditions.Add("FuelType = $fuelType");
            cmd.Parameters.AddWithValue("$fuelType", fuelType);
        }

        if (!string.IsNullOrWhiteSpace(transmission) && transmission != "Tümü")
        {
            conditions.Add("Transmission = $transmission");
            cmd.Parameters.AddWithValue("$transmission", transmission);
        }

        if (maxDailyPrice.HasValue && maxDailyPrice.Value > 0)
        {
            conditions.Add("DailyPrice <= $maxPrice");
            cmd.Parameters.AddWithValue("$maxPrice", Convert.ToDouble(maxDailyPrice.Value, CultureInfo.InvariantCulture));
        }

        cmd.CommandText = $"""
            SELECT Id, Plate, Brand, Model, Year, Category, FuelType, Transmission, Mileage, DailyPrice, ImagePath, Status
            FROM Vehicles
            WHERE {string.Join(" AND ", conditions)}
            ORDER BY DailyPrice ASC;
            """;

        using var reader = cmd.ExecuteReader();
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
                DailyPrice = Convert.ToDecimal(reader.GetDouble(9), CultureInfo.InvariantCulture),
                ImagePath = reader.IsDBNull(10) ? string.Empty : reader.GetString(10),
                Status = reader.GetString(11)
            });
        }

        return vehicles;
    }

    public static List<string> GetDistinctValues(string columnName)
    {
        var list = new List<string> { "Tümü" };
        if (columnName is not ("Brand" or "Category" or "FuelType" or "Transmission"))
            return list;

        using var connection = DatabaseService.GetConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT DISTINCT {columnName} FROM Vehicles ORDER BY {columnName};";

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(reader.GetString(0));
        }

        return list;
    }
}