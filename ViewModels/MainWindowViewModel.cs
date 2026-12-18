using CommunityToolkit.Mvvm.ComponentModel;

namespace AracKiralamaSistemi.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty]
    private string greeting = "Araç Kiralama Sistemine Hoş Geldiniz!";
}