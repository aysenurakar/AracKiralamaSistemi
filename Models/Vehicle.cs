namespace AracKiralamaSistemi.Models;

public class Vehicle
{
    public int Id { get; set; }
    public string Plate { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int Year { get; set; }
    public string Category { get; set; } = string.Empty;     // Sedan, SUV, Hatchback vb.
    public string FuelType { get; set; } = string.Empty;     // Benzin, Dizel, Elektrik, Hibrit
    public string Transmission { get; set; } = string.Empty; // Otomatik, Manuel
    public int Mileage { get; set; }
    public decimal DailyPrice { get; set; }
    public string ImagePath { get; set; } = string.Empty;
    // "Available" (Müsait), "Maintenance" (Bakımda), "Inactive" (Pasif)
    public string Status { get; set; } = "Available";
}