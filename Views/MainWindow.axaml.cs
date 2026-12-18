using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using AracKiralamaSistemi.Models;
using AracKiralamaSistemi.Services;

namespace AracKiralamaSistemi.Views;

public partial class MainWindow : Window
{
    private bool _isRegisterMode = false;
    private User? _currentUser;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void OnToggleModeClick(object? sender, RoutedEventArgs e)
    {
        _isRegisterMode = !_isRegisterMode;
        MessageText.IsVisible = false;

        FullNameBox.IsVisible = _isRegisterMode;
        PhoneBox.IsVisible = _isRegisterMode;

        if (_isRegisterMode)
        {
            FormTitleText.Text = "Yeni müşteri hesabı oluşturun";
            SubmitButton.Content = "Kayıt Ol";
            ToggleModeButton.Content = "Zaten hesabınız var mı? Giriş Yap";
        }
        else
        {
            FormTitleText.Text = "Hesabınıza giriş yapın";
            SubmitButton.Content = "Giriş Yap";
            ToggleModeButton.Content = "Hesabınız yok mu? Kayıt Ol";
        }
    }

    private void OnSubmitClick(object? sender, RoutedEventArgs e)
    {
        string email = EmailBox.Text?.Trim() ?? string.Empty;
        string password = PasswordBox.Text ?? string.Empty;

        if (_isRegisterMode)
        {
            string fullName = FullNameBox.Text?.Trim() ?? string.Empty;
            string phone = PhoneBox.Text?.Trim() ?? string.Empty;

            var validation = ValidationService.ValidateRegister(fullName, email, password, phone);
            if (!validation.IsValid)
            {
                ShowMessage(validation.ErrorMessage, isError: true);
                return;
            }

            var newUser = new User
            {
                FullName = fullName,
                Email = email,
                Password = password,
                Phone = phone,
                Role = "Customer"
            };

            var result = DatabaseService.Register(newUser);
            ShowMessage(result.Message, isError: !result.Success);

            if (result.Success)
            {
                FullNameBox.Text = string.Empty;
                PhoneBox.Text = string.Empty;
                PasswordBox.Text = string.Empty;
                _isRegisterMode = false;
                FullNameBox.IsVisible = false;
                PhoneBox.IsVisible = false;
                FormTitleText.Text = "Hesabınıza giriş yapın";
                SubmitButton.Content = "Giriş Yap";
                ToggleModeButton.Content = "Hesabınız yok mu? Kayıt Ol";
            }
        }
        else
        {
            var validation = ValidationService.ValidateLogin(email, password);
            if (!validation.IsValid)
            {
                ShowMessage(validation.ErrorMessage, isError: true);
                return;
            }

            var user = DatabaseService.Login(email, password);
            if (user is null)
            {
                ShowMessage("E-posta veya parola hatalı.", isError: true);
                return;
            }

            _currentUser = user;
            OpenDashboard(user);
        }
    }

    private void OpenDashboard(User user)
    {
        AuthPanel.IsVisible = false;
        DashboardPanel.IsVisible = true;
        WelcomeText.Text = $"Hoş geldiniz, {user.FullName}";

        switch (user.Role)
        {
            case "Admin":
                RoleBadgeText.Text = "Yönetici";
                DashboardTitleText.Text = "Yönetici Paneli";
                DashboardDescText.Text = "Araç filosu yönetimi, kullanıcı yönetimi ve raporlar bu alanda yer alacaktır.";
                break;
            case "Staff":
                RoleBadgeText.Text = "Personel";
                DashboardTitleText.Text = "Personel Paneli";
                DashboardDescText.Text = "Kiralama talepleri, teslim/iade işlemleri ve günlük özet bu alanda yer alacaktır.";
                break;
            default:
                RoleBadgeText.Text = "Müşteri";
                DashboardTitleText.Text = "Müşteri Paneli";
                DashboardDescText.Text = "Araç listesi, filtreleme, kiralama talebi ve takip ekranları bu alanda yer alacaktır.";
                break;
        }
    }

    private void OnLogoutClick(object? sender, RoutedEventArgs e)
    {
        _currentUser = null;
        PasswordBox.Text = string.Empty;
        MessageText.IsVisible = false;
        DashboardPanel.IsVisible = false;
        AuthPanel.IsVisible = true;
    }

    private void ShowMessage(string text, bool isError)
    {
        MessageText.Text = text;
        MessageText.Foreground = isError
            ? Brushes.Crimson
            : Brushes.ForestGreen;
        MessageText.IsVisible = true;
    }
}