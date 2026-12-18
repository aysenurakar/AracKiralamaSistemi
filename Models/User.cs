namespace AracKiralamaSistemi.Models;

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    // "Customer", "Staff" veya "Admin"
    public string Role { get; set; } = "Customer";
}