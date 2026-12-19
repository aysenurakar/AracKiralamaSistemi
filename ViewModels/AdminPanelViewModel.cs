using System;
using System.Collections.ObjectModel;
using System.Globalization;
using AracKiralamaSistemi.Models;
using AracKiralamaSistemi.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AracKiralamaSistemi.ViewModels;

public partial class AdminPanelViewModel : ViewModelBase
{
    private readonly User _currentUser;

    public string CurrentAdminName => _currentUser.FullName;

    public ObservableCollection<Vehicle> Vehicles { get; } = new();
    public ObservableCollection<User> Users { get; } = new();
    public ObservableCollection<AdminTopVehicleItem> TopVehicles { get; } = new();

    public ObservableCollection<string> VehicleStatuses { get; } = new() { "Available", "Maintenance", "Inactive" };
    public ObservableCollection<string> Roles { get; } = new() { "Customer", "Staff", "Admin" };
    public ObservableCollection<string> Categories { get; } = new() { "Sedan", "Hatchback", "SUV", "Pickup", "Minivan" };
    public ObservableCollection<string> FuelTypes { get; } = new() { "Benzin", "Dizel", "Hibrit", "Elektrik", "LPG" };
    public ObservableCollection<string> Transmissions { get; } = new() { "Otomatik", "Manuel" };

    // Bildirim mesajları
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isError;
    public bool HasMessage => !string.IsNullOrEmpty(StatusMessage);

    // Araç arama ve form alanları
    [ObservableProperty] private string _vehicleSearchText = string.Empty;
    [ObservableProperty] private Vehicle? _selectedVehicle;
    [ObservableProperty] private string _plate = string.Empty;
    [ObservableProperty] private string _brand = string.Empty;
    [ObservableProperty] private string _model = string.Empty;
    [ObservableProperty] private string _yearText = DateTime.Today.Year.ToString(CultureInfo.InvariantCulture);
    [ObservableProperty] private string _category = "Sedan";
    [ObservableProperty] private string _fuelType = "Benzin";
    [ObservableProperty] private string _transmission = "Otomatik";
    [ObservableProperty] private string _mileageText = "0";
    [ObservableProperty] private string _dailyPriceText = string.Empty;
    [ObservableProperty] private string _vehicleStatus = "Available";

    // Kullanıcı arama ve rol değiştirme
    [ObservableProperty] private string _userSearchText = string.Empty;
    [ObservableProperty] private User? _selectedUser;
    [ObservableProperty] private string _selectedRole = "Customer";

    // Rapor özeti
    [ObservableProperty] private AdminReportSummary _report = new();

    public AdminPanelViewModel(User currentUser)
    {
        _currentUser = currentUser;
        RefreshAll();
    }

    partial void OnStatusMessageChanged(string value) => OnPropertyChanged(nameof(HasMessage));

    partial void OnSelectedVehicleChanged(Vehicle? value)
    {
        if (value is null) return;
        Plate = value.Plate;
        Brand = value.Brand;
        Model = value.Model;
        YearText = value.Year.ToString(CultureInfo.InvariantCulture);
        Category = value.Category;
        FuelType = value.FuelType;
        Transmission = value.Transmission;
        MileageText = value.Mileage.ToString(CultureInfo.InvariantCulture);
        DailyPriceText = value.DailyPrice.ToString(CultureInfo.InvariantCulture);
        VehicleStatus = value.Status;
    }

    partial void OnSelectedUserChanged(User? value)
    {
        if (value is null) return;
        SelectedRole = value.Role;
    }

    [RelayCommand]
    private void RefreshAll()
    {
        LoadVehicles();
        LoadUsers();
        LoadReports();
    }

    [RelayCommand]
    private void LoadVehicles()
    {
        Vehicles.Clear();
        foreach (var v in AdminService.GetAllVehicles(VehicleSearchText))
            Vehicles.Add(v);
    }

    [RelayCommand]
    private void ClearVehicleForm()
    {
        SelectedVehicle = null;
        Plate = string.Empty;
        Brand = string.Empty;
        Model = string.Empty;
        YearText = DateTime.Today.Year.ToString(CultureInfo.InvariantCulture);
        Category = "Sedan";
        FuelType = "Benzin";
        Transmission = "Otomatik";
        MileageText = "0";
        DailyPriceText = string.Empty;
        VehicleStatus = "Available";
    }

    [RelayCommand]
    private void AddVehicle()
    {
        if (!TryBuildVehicle(0, out var vehicle, out var error))
        {
            ShowMessage(error, true);
            return;
        }

        var result = AdminService.AddVehicle(vehicle);
        ShowMessage(result.Message, !result.Success);
        if (result.Success)
        {
            ClearVehicleForm();
            LoadVehicles();
            LoadReports();
        }
    }

    [RelayCommand]
    private void UpdateVehicle()
    {
        if (SelectedVehicle is null)
        {
            ShowMessage("Lütfen güncellemek için listeden bir araç seçin.", true);
            return;
        }

        if (!TryBuildVehicle(SelectedVehicle.Id, out var vehicle, out var error))
        {
            ShowMessage(error, true);
            return;
        }

        var result = AdminService.UpdateVehicle(vehicle);
        ShowMessage(result.Message, !result.Success);
        if (result.Success)
        {
            LoadVehicles();
            LoadReports();
        }
    }

    [RelayCommand]
    private void LoadUsers()
    {
        Users.Clear();
        foreach (var u in AdminService.GetAllUsers(UserSearchText))
            Users.Add(u);
    }

    [RelayCommand]
    private void UpdateUserRole()
    {
        if (SelectedUser is null)
        {
            ShowMessage("Lütfen listeden bir kullanıcı seçin.", true);
            return;
        }

        var result = AdminService.UpdateUserRole(SelectedUser.Id, SelectedRole, _currentUser.Id);
        ShowMessage(result.Message, !result.Success);
        if (result.Success)
        {
            LoadUsers();
            LoadReports();
        }
    }

    [RelayCommand]
    private void LoadReports()
    {
        Report = AdminService.GetReportSummary();
        TopVehicles.Clear();
        foreach (var item in AdminService.GetTopVehicles(5))
            TopVehicles.Add(item);
    }

    private bool TryBuildVehicle(int id, out Vehicle vehicle, out string error)
    {
        vehicle = new Vehicle();
        error = string.Empty;

        if (!int.TryParse(YearText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int year))
        {
            error = "Model yılı geçerli bir sayı olmalıdır.";
            return false;
        }

        if (!int.TryParse(MileageText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int mileage))
        {
            error = "Kilometre geçerli bir sayı olmalıdır.";
            return false;
        }

        if (!decimal.TryParse(DailyPriceText.Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal price))
        {
            error = "Günlük ücret geçerli bir sayı olmalıdır.";
            return false;
        }

        vehicle = new Vehicle
        {
            Id = id,
            Plate = Plate,
            Brand = Brand,
            Model = Model,
            Year = year,
            Category = Category,
            FuelType = FuelType,
            Transmission = Transmission,
            Mileage = mileage,
            DailyPrice = price,
            Status = VehicleStatus
        };
        return true;
    }

    private void ShowMessage(string message, bool isError)
    {
        StatusMessage = message;
        IsError = isError;
    }
}