namespace AracKiralamaSistemi.Models;

public class Vehicle
{
    public int Id { get; set; }
    public string Plate { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public int Year { get; set; }
    public string Category { get; set; } = "";
    public string FuelType { get; set; } = "";
    public string Transmission { get; set; } = "";
    public int Mileage { get; set; }
    public decimal DailyPrice { get; set; }
    public string ImagePath { get; set; } = "";
    public string Status { get; set; } = "Available";

    public string DisplayName => $"{Brand} {Model} ({Year})";
}