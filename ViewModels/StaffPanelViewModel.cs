using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using AracKiralamaSistemi.Models;
using AracKiralamaSistemi.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AracKiralamaSistemi.ViewModels;

public partial class StaffPanelViewModel : ViewModelBase
{
    private readonly User _currentUser;
    private List<StaffRentalItem> _activeRentals = new();
    private bool _suppressAutoFilter;
    private bool _preserveMessages;

    public string CurrentStaffName => _currentUser.FullName;

    public ObservableCollection<StaffRentalItem> Rentals { get; } = new();

    public ObservableCollection<string> StatusFilters { get; } = new()
    {
        "Tümü",
        "Beklemede",
        "Onaylandı",
        "Kirada",
        "Gecikmiş",
        "İade Edildi",
        "Reddedildi",
        "İptal Edildi",
        "Bugün Teslim Edilecek",
        "Bugün Teslim Edilen",
        "Bugün İade Edilecek",
        "Bugün İade Edilen"
    };

    // Filtreleme ve günlük özet tarihi
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private string _selectedStatusFilter = "Tümü";
    [ObservableProperty] private DateTimeOffset _summaryDate = DateTimeOffset.Now.Date;
    [ObservableProperty] private string _summaryDateText = DateTime.Today.ToString("dd.MM.yyyy");

    // Günlük operasyon özet sayıları
    [ObservableProperty] private int _pendingCount;
    [ObservableProperty] private int _expectedDeliveryCount;
    [ObservableProperty] private int _deliveredCount;
    [ObservableProperty] private int _expectedReturnCount;
    [ObservableProperty] private int _returnedCount;
    [ObservableProperty] private int _overdueCount;
    [ObservableProperty] private int _activeRentedCount;

    // Seçili kiralama ve işlem formları
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedRental))]
    [NotifyPropertyChangedFor(nameof(IsPendingSelected))]
    [NotifyPropertyChangedFor(nameof(IsApprovedSelected))]
    [NotifyPropertyChangedFor(nameof(IsRentedSelected))]
    [NotifyPropertyChangedFor(nameof(IsReadOnlySelected))]
    [NotifyPropertyChangedFor(nameof(HasSelectedDamageNote))]
    [NotifyPropertyChangedFor(nameof(SelectedMinimumReturnMileage))]
    [NotifyCanExecuteChangedFor(nameof(ApproveRentalCommand))]
    [NotifyCanExecuteChangedFor(nameof(RejectRentalCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeliverRentalCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReturnRentalCommand))]
    private StaffRentalItem? _selectedRental;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasVehicleBlockWarning))]
    [NotifyCanExecuteChangedFor(nameof(DeliverRentalCommand))]
    private string _vehicleBlockWarning = string.Empty;

    [ObservableProperty] private string _rejectionReasonText = string.Empty;

    [ObservableProperty] private DateTimeOffset _deliveryDate = DateTimeOffset.Now.Date;
    [ObservableProperty] private string _deliveryMileageText = string.Empty;
    [ObservableProperty] private string _deliveryNoteText = string.Empty;

    [ObservableProperty] private DateTimeOffset _returnDate = DateTimeOffset.Now.Date;
    [ObservableProperty] private string _returnMileageText = string.Empty;
    [ObservableProperty] private string _returnDamageNoteText = string.Empty;
    [ObservableProperty] private bool _sendToMaintenance;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrorMessage))]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuccessMessage))]
    private string _successMessage = string.Empty;

    // View görünürlük ve bilgi özellikleri
    public bool HasSelectedRental => SelectedRental is not null;
    public bool IsPendingSelected => SelectedRental?.CanApprove == true;
    public bool IsApprovedSelected => SelectedRental?.CanDeliver == true;
    public bool IsRentedSelected => SelectedRental?.CanReturn == true;
    public bool IsReadOnlySelected => SelectedRental is not null && !IsPendingSelected && !IsApprovedSelected && !IsRentedSelected;
    public bool HasSelectedDamageNote => SelectedRental is not null && !string.IsNullOrWhiteSpace(SelectedRental.DamageNote);
    public bool HasVehicleBlockWarning => !string.IsNullOrEmpty(VehicleBlockWarning);
    public bool HasErrorMessage => !string.IsNullOrEmpty(ErrorMessage);
    public bool HasSuccessMessage => !string.IsNullOrEmpty(SuccessMessage);
    public bool HasNoRentals => Rentals.Count == 0;
    public int TotalListedCount => Rentals.Count;
    public int SelectedMinimumReturnMileage => SelectedRental is null
        ? 0
        : (SelectedRental.DeliveryMileage ?? SelectedRental.VehicleCurrentMileage);

    public StaffPanelViewModel(User currentUser)
    {
        _currentUser = currentUser;
        LoadData();
    }

    partial void OnSelectedStatusFilterChanged(string value)
    {
        if (_suppressAutoFilter) return;
        LoadData(preserveSelectionId: SelectedRental?.Id, preserveMessages: false);
    }

    partial void OnSummaryDateChanged(DateTimeOffset value)
    {
        SummaryDateText = value.Date.ToString("dd.MM.yyyy");
        if (_suppressAutoFilter) return;
        LoadData(preserveSelectionId: SelectedRental?.Id, preserveMessages: false);
    }

    partial void OnSelectedRentalChanged(StaffRentalItem? value)
    {
        if (!_preserveMessages)
        {
            ErrorMessage = string.Empty;
            SuccessMessage = string.Empty;
        }

        RejectionReasonText = string.Empty;

        if (value is null)
        {
            DeliveryMileageText = string.Empty;
            DeliveryNoteText = string.Empty;
            ReturnMileageText = string.Empty;
            ReturnDamageNoteText = string.Empty;
            SendToMaintenance = false;
            VehicleBlockWarning = string.Empty;
            return;
        }

        if (value.CanDeliver)
        {
            DeliveryDate = DateTimeOffset.Now.Date;
            DeliveryMileageText = value.VehicleCurrentMileage.ToString(CultureInfo.InvariantCulture);
            DeliveryNoteText = string.Empty;
        }
        else if (value.CanReturn)
        {
            ReturnDate = DateTimeOffset.Now.Date;
            int minKm = value.DeliveryMileage ?? value.VehicleCurrentMileage;
            ReturnMileageText = minKm.ToString(CultureInfo.InvariantCulture);
            ReturnDamageNoteText = string.Empty;
            SendToMaintenance = false;
        }

        UpdateVehicleBlockWarning(value);
    }

    private void UpdateVehicleBlockWarning(StaffRentalItem? item)
    {
        if (item is null || !item.CanDeliver)
        {
            VehicleBlockWarning = string.Empty;
            DeliverRentalCommand.NotifyCanExecuteChanged();
            return;
        }

        if (item.VehicleStatus != "Available")
        {
            VehicleBlockWarning = $"Teslim engellendi: {item.Plate} plakalı araç şu anda {item.VehicleStatusTurkish} durumda.";
            DeliverRentalCommand.NotifyCanExecuteChanged();
            return;
        }

        var blockingRental = _activeRentals.FirstOrDefault(r =>
            r.VehicleId == item.VehicleId && r.Id != item.Id);

        if (blockingRental is not null)
        {
            if (blockingRental.IsOverdue)
            {
                VehicleBlockWarning =
                    $"Teslim engellendi: {item.Plate} plakalı araç #{blockingRental.Id} numaralı kiralamada gecikmiş durumda (Planlanan iade: {blockingRental.EndDate:dd.MM.yyyy}). Önce iade alınmalıdır.";
            }
            else
            {
                VehicleBlockWarning =
                    $"Teslim engellendi: {item.Plate} plakalı araç şu anda #{blockingRental.Id} numaralı kiralamada müşteride. Önce iade alınmalıdır.";
            }
        }
        else
        {
            VehicleBlockWarning = string.Empty;
        }

        DeliverRentalCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void RefreshData()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
        LoadData(preserveSelectionId: SelectedRental?.Id, preserveMessages: false);
    }

    [RelayCommand]
    private void ApplyFilters()
    {
        LoadData(preserveSelectionId: SelectedRental?.Id, preserveMessages: false);
    }

    [RelayCommand]
    private void ClearFilters()
    {
        _suppressAutoFilter = true;
        SearchText = string.Empty;
        SelectedStatusFilter = "Tümü";
        SummaryDate = DateTimeOffset.Now.Date;
        _suppressAutoFilter = false;

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
        LoadData(preserveSelectionId: null, preserveMessages: false);
    }

    [RelayCommand]
    private void FilterBySummary(string? filterName)
    {
        if (string.IsNullOrWhiteSpace(filterName))
            return;

        _suppressAutoFilter = true;
        SelectedStatusFilter = filterName;
        _suppressAutoFilter = false;

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
        LoadData(preserveSelectionId: null, preserveMessages: false);
    }

    private bool CanApproveSelected() => SelectedRental?.CanApprove == true;

    [RelayCommand(CanExecute = nameof(CanApproveSelected))]
    private void ApproveRental()
    {
        if (SelectedRental is null) return;

        int id = SelectedRental.Id;
        var result = StaffService.ApproveRental(id);
        SetStatusMessage(result);
        LoadData(preserveSelectionId: id, preserveMessages: true);
    }

    private bool CanRejectSelected() => SelectedRental?.CanReject == true;

    [RelayCommand(CanExecute = nameof(CanRejectSelected))]
    private void RejectRental()
    {
        if (SelectedRental is null) return;

        int id = SelectedRental.Id;
        var result = StaffService.RejectRental(id, RejectionReasonText);
        SetStatusMessage(result);
        LoadData(preserveSelectionId: id, preserveMessages: true);
    }

    private bool CanDeliverSelected() =>
        SelectedRental?.CanDeliver == true && string.IsNullOrEmpty(VehicleBlockWarning);

    [RelayCommand(CanExecute = nameof(CanDeliverSelected))]
    private void DeliverRental()
    {
        if (SelectedRental is null) return;

        if (!TryParseMileage(DeliveryMileageText, out int deliveryMileage))
        {
            ErrorMessage = "Teslim kilometresi alanına geçerli bir tam sayı giriniz (örn: 18500).";
            SuccessMessage = string.Empty;
            return;
        }

        int id = SelectedRental.Id;
        var result = StaffService.DeliverRental(id, DeliveryDate.Date, deliveryMileage, DeliveryNoteText);
        SetStatusMessage(result);
        LoadData(preserveSelectionId: id, preserveMessages: true);
    }

    private bool CanReturnSelected() => SelectedRental?.CanReturn == true;

    [RelayCommand(CanExecute = nameof(CanReturnSelected))]
    private void ReturnRental()
    {
        if (SelectedRental is null) return;

        if (!TryParseMileage(ReturnMileageText, out int returnMileage))
        {
            ErrorMessage = "İade kilometresi alanına geçerli bir tam sayı giriniz (örn: 19200).";
            SuccessMessage = string.Empty;
            return;
        }

        int minMileage = SelectedRental.DeliveryMileage ?? SelectedRental.VehicleCurrentMileage;
        if (returnMileage < minMileage)
        {
            ErrorMessage = $"İade kilometresi teslim kilometresinden ({minMileage:N0} km) küçük olamaz.";
            SuccessMessage = string.Empty;
            return;
        }

        int id = SelectedRental.Id;
        var result = StaffService.ReturnRental(
            id,
            ReturnDate.Date,
            returnMileage,
            ReturnDamageNoteText,
            SendToMaintenance);
        SetStatusMessage(result);
        LoadData(preserveSelectionId: id, preserveMessages: true);
    }

    private void LoadData(int? preserveSelectionId = null, bool preserveMessages = false)
    {
        DateTime targetDate = SummaryDate.Date;
        SummaryDateText = targetDate.ToString("dd.MM.yyyy");

        var summary = StaffService.GetDailySummary(targetDate);
        PendingCount = summary.PendingCount;
        ExpectedDeliveryCount = summary.ExpectedDeliveryCount;
        DeliveredCount = summary.DeliveredCount;
        ExpectedReturnCount = summary.ExpectedReturnCount;
        ReturnedCount = summary.ReturnedCount;
        OverdueCount = summary.OverdueCount;
        ActiveRentedCount = summary.ActiveRentedCount;

        _activeRentals = StaffService.GetRentals(statusFilter: "Kirada", targetDate: targetDate);
        var items = StaffService.GetRentals(SearchText, SelectedStatusFilter, targetDate);

        _preserveMessages = preserveMessages;
        try
        {
            Rentals.Clear();
            foreach (var item in items)
                Rentals.Add(item);

            OnPropertyChanged(nameof(TotalListedCount));
            OnPropertyChanged(nameof(HasNoRentals));

            SelectedRental = preserveSelectionId.HasValue
                ? Rentals.FirstOrDefault(r => r.Id == preserveSelectionId.Value)
                : null;
        }
        finally
        {
            _preserveMessages = false;
        }
    }

    private void SetStatusMessage((bool Success, string Message) result)
    {
        if (result.Success)
        {
            SuccessMessage = result.Message;
            ErrorMessage = string.Empty;
        }
        else
        {
            ErrorMessage = result.Message;
            SuccessMessage = string.Empty;
        }
    }

    private static bool TryParseMileage(string? text, out int mileage)
    {
        mileage = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string cleaned = text.Trim().Replace(" ", string.Empty);
        return int.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out mileage)
               && mileage >= 0;
    }
}