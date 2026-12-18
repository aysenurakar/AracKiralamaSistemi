using System.Text.RegularExpressions;

namespace AracKiralamaSistemi.Services;

public static class ValidationService
{
    public static string? ValidateLogin(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email))
            return "E-posta adresini giriniz.";

        if (!IsValidEmail(email))
            return "Geçerli bir e-posta adresi giriniz.";

        if (string.IsNullOrWhiteSpace(password))
            return "Şifrenizi giriniz.";

        return null;
    }

    public static string? ValidateRegister(
        string fullName,
        string email,
        string phone,
        string password)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "Ad ve soyad alanı boş bırakılamaz.";

        if (string.IsNullOrWhiteSpace(email))
            return "E-posta alanı boş bırakılamaz.";

        if (!IsValidEmail(email))
            return "Geçerli bir e-posta adresi giriniz.";

        if (string.IsNullOrWhiteSpace(phone))
            return "Telefon alanı boş bırakılamaz.";

        if (string.IsNullOrWhiteSpace(password))
            return "Şifre alanı boş bırakılamaz.";

        if (!IsStrongPassword(password))
            return "Şifre en az 8 karakter olmalı; büyük harf, küçük harf ve rakam içermelidir.";

        return null;
    }

    public static bool IsValidEmail(string email)
    {
        return Regex.IsMatch(
            email,
            @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
    }

    public static bool IsStrongPassword(string password)
    {
        return password.Length >= 8
               && Regex.IsMatch(password, "[A-Z]")
               && Regex.IsMatch(password, "[a-z]")
               && Regex.IsMatch(password, "[0-9]");
    }

    public static string? ValidateRentalDates(
        DateTime startDate,
        DateTime endDate)
    {
        startDate = startDate.Date;
        endDate = endDate.Date;

        if (startDate < DateTime.Today)
            return "Başlangıç tarihi geçmiş bir tarih olamaz.";

        if (endDate <= startDate)
            return "Bitiş tarihi başlangıç tarihinden sonra olmalıdır.";

        return null;
    }
}