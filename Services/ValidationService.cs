using System.Linq;
using System.Text.RegularExpressions;

namespace AracKiralamaSistemi.Services;

public static class ValidationService
{
    public static (bool IsValid, string ErrorMessage) ValidateLogin(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email))
            return (false, "E-posta alanı boş bırakılamaz.");

        if (!IsValidEmail(email))
            return (false, "Geçerli bir e-posta adresi giriniz.");

        if (string.IsNullOrWhiteSpace(password))
            return (false, "Parola alanı boş bırakılamaz.");

        return (true, string.Empty);
    }

    public static (bool IsValid, string ErrorMessage) ValidateRegister(
        string fullName, string email, string password, string phone)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return (false, "Ad-soyad alanı boş bırakılamaz.");

        if (string.IsNullOrWhiteSpace(email))
            return (false, "E-posta alanı boş bırakılamaz.");

        if (!IsValidEmail(email))
            return (false, "Geçerli bir e-posta adresi giriniz.");

        if (string.IsNullOrWhiteSpace(phone))
            return (false, "Telefon alanı boş bırakılamaz.");

        if (string.IsNullOrWhiteSpace(password))
            return (false, "Parola alanı boş bırakılamaz.");

        if (!IsStrongPassword(password))
            return (false, "Parola en az 8 karakter olmalı ve bir büyük harf, bir küçük harf ile bir sayı içermelidir.");

        return (true, string.Empty);
    }

    public static bool IsValidEmail(string email)
    {
        return Regex.IsMatch(email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
    }

    public static bool IsStrongPassword(string password)
    {
        return password.Length >= 8
            && password.Any(char.IsUpper)
            && password.Any(char.IsLower)
            && password.Any(char.IsDigit);
    }
}