using System;

namespace AracKiralamaSistemi.Models;

public class Rental
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int VehicleId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int TotalDays { get; set; }
    public decimal DailyPriceAtBooking { get; set; }
    public decimal TotalPrice { get; set; }
    // "Pending", "Approved", "Rented", "Returned", "Rejected", "Cancelled"
    public string Status { get; set; } = "Pending";
    public DateTime? DeliveryDate { get; set; }
    public DateTime? ReturnDate { get; set; }
    public int? DeliveryMileage { get; set; }
    public int? ReturnMileage { get; set; }
    public string DamageNote { get; set; } = string.Empty;
}