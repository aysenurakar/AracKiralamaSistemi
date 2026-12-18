using System;
using System.Collections.ObjectModel;
using AracKiralamaSistemi.Models;
using AracKiralamaSistemi.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AracKiralamaSistemi.ViewModels;

public partial class CustomerHomeViewModel : ViewModelBase
{
    private readonly User _currentUser;

    public ObservableCollection<Vehicle> Vehicles { get; } = new();
    public ObservableCollection<RentalDisplayItem> MyRentals { get; } = new();

    public ObservableCollection<string> Brands { get; } = new();
    public ObservableCollection<string> Categories { get; } = new();
    public ObservableCollection<string> FuelTypes { get; } = new();
    public ObservableCollection<string> Transmissions { get; } = new();

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private string _selectedBrand = "Tümü";
    [ObservableProperty] private string _selectedCategory = "Tümü";
    [ObservableProperty] private string _selectedFuelType = "Tümü";
    [ObservableProperty] private string _selectedTransmission = "Tümü";
    [ObservableProperty] private string _maxPriceText = string.Empty;

    [ObservableProperty] private Vehicle? _selectedVehicle;
    [ObservableProperty] private DateTimeOffset _startDate = DateTimeOffset.Now.Date.AddDays(1);
    [ObservableProperty] private DateTimeOffset _endDate = DateTimeOffset.Now.Date.AddDays(3);
    [ObservableProperty] private int _calculatedDays;
    [ObservableProperty] private decimal _calculatedTotalPrice;

    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private string _successMessage = string.Empty;

    public CustomerHomeViewModel(User currentUser)
    {
        _currentUser = currentUser;
        LoadFilterOptions();
        FilterVehicles();
        LoadRentals();
        RecalculatePrice();
    }

    private void LoadFilterOptions()
    {
        Brands.Clear();
        foreach (var item in VehicleRepository.GetDistinctValues("Brand")) Brands.Add(item);

        Categories.Clear();
        foreach (var item in VehicleRepository.GetDistinctValues("Category")) Categories.Add(item);

        FuelTypes.Clear();
        foreach (var item in VehicleRepository.GetDistinctValues("FuelType")) FuelTypes.Add(item);

        Transmissions.Clear();
        foreach (var item in VehicleRepository.GetDistinctValues("Transmission")) Transmissions.Add(item);
    }

    partial void OnSelectedVehicleChanged(Vehicle? value)
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
        RecalculatePrice();
    }

    partial void OnStartDateChanged(DateTimeOffset value) => RecalculatePrice();
    partial void OnEndDateChanged(DateTimeOffset value) => RecalculatePrice();

    private void RecalculatePrice()
    {
        if (SelectedVehicle is null)
        {
            CalculatedDays = 0;
            CalculatedTotalPrice = 0;
            return;
        }

        int days = (EndDate.Date - StartDate.Date).Days;
        if (days > 0)
        {
            CalculatedDays = days;
            CalculatedTotalPrice = days * SelectedVehicle.DailyPrice;
        }
        else
        {
            CalculatedDays = 0;
            CalculatedTotalPrice = 0;
        }
    }

    [RelayCommand]
    private void FilterVehicles()
    {
        decimal? maxPrice = null;
        if (decimal.TryParse(MaxPriceText, out var parsed) && parsed > 0)
            maxPrice = parsed;

        Vehicles.Clear();
        var list = VehicleRepository.GetFilteredVehicles(
            SearchText, SelectedBrand, SelectedCategory, SelectedFuelType, SelectedTransmission, maxPrice);
        foreach (var v in list)
            Vehicles.Add(v);
    }

    [RelayCommand]
    private void ClearFilters()
    {
        SearchText = string.Empty;
        SelectedBrand = "Tümü";
        SelectedCategory = "Tümü";
        SelectedFuelType = "Tümü";
        SelectedTransmission = "Tümü";
        MaxPriceText = string.Empty;
        FilterVehicles();
    }

    [RelayCommand]
    private void CreateRental()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        if (SelectedVehicle is null)
        {
            ErrorMessage = "Lütfen önce bir araç seçiniz.";
            return;
        }

        var result = RentalService.CreateRentalRequest(
            _currentUser.Id, SelectedVehicle, StartDate.Date, EndDate.Date);

        if (result.Success)
        {
            SuccessMessage = result.Message;
            LoadRentals();
        }
        else
        {
            ErrorMessage = result.Message;
        }
    }

    [RelayCommand]
    private void LoadRentals()
    {
        MyRentals.Clear();
        foreach (var item in RentalService.GetRentalsByUser(_currentUser.Id))
            MyRentals.Add(item);
    }

    [RelayCommand]
    private void CancelRental(RentalDisplayItem? item)
    {
        if (item is null) return;

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        var result = RentalService.CancelRental(item.Id, _currentUser.Id);
        if (result.Success)
        {
            SuccessMessage = result.Message;
            LoadRentals();
        }
        else
        {
            ErrorMessage = result.Message;
        }
    }
}