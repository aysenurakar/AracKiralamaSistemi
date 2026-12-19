using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using AracKiralamaSistemi.Models;
using AracKiralamaSistemi.Services;
using AracKiralamaSistemi.ViewModels;

namespace AracKiralamaSistemi.Views;

public partial class MainWindow : Window
{
    private bool _isRegisterMode;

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
        MessageText.IsVisible = false;

        string email = EmailBox.Text ?? string.Empty;
        string password = PasswordBox.Text ?? string.Empty;

        if (_isRegisterMode)
        {
            string fullName = FullNameBox.Text ?? string.Empty;
            string phone = PhoneBox.Text ?? string.Empty;

            string? validationError = ValidationService.ValidateRegister(fullName, email, password, phone);
            if (!string.IsNullOrEmpty(validationError))
            {
                ShowMessage(validationError, isError: true);
                return;
            }

            var result = DatabaseService.Register(fullName, email, password, phone);
            ShowMessage(result.Message, isError: !result.Success);

            if (result.Success)
            {
                FullNameBox.Text = string.Empty;
                PhoneBox.Text = string.Empty;
                PasswordBox.Text = string.Empty;
            }
        }
        else
        {
            string? validationError = ValidationService.ValidateLogin(email, password);
            if (!string.IsNullOrEmpty(validationError))
            {
                ShowMessage(validationError, isError: true);
                return;
            }

            var user = DatabaseService.Login(email, password);
            if (user is null)
            {
                ShowMessage("E-posta veya parola hatalı.", isError: true);
                return;
            }

            OpenDashboard(user);
        }
    }

    private void OpenDashboard(User user)
    {
        AuthPanel.IsVisible = false;
        DashboardPanel.IsVisible = true;
        WelcomeText.Text = $"Hoş geldiniz, {user.FullName}";
        RoleBadgeText.Text = user.Role;

        if (user.Role == "Customer")
        {
            MainContentHost.Content = new CustomerHomeView
            {
                DataContext = new CustomerHomeViewModel(user)
            };
        }

        else if (user.Role == "Staff")
        {
            MainContentHost.Content = new StaffPanelView
            {
                DataContext = new StaffPanelViewModel(user)
            };
        }
        
        else
        {
            MainContentHost.Content = new TextBlock
            {
                Text = $"{user.Role} paneli hazırlanıyor...",
                FontSize = 18,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            };
        }
    }

    private void OnLogoutClick(object? sender, RoutedEventArgs e)
    {
        DashboardPanel.IsVisible = false;
        AuthPanel.IsVisible = true;
        MainContentHost.Content = null;
        PasswordBox.Text = string.Empty;
        MessageText.IsVisible = false;
    }

    private void ShowMessage(string message, bool isError)
    {
        MessageText.Text = message;
        MessageText.Foreground = isError ? Brushes.Red : Brushes.Green;
        MessageText.IsVisible = true;
    }
}