using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace NormativProekt.Windows;

/// <summary>
/// Presentation state for the initial Windows application shell.
/// </summary>
public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    public MainWindowViewModel(WindowsApplicationServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        DatabaseStatus = "Подключена";
        DatabaseLocation = services.StoragePaths.DatabaseFilePath;
        FileStorageStatus = "Служба подключена";
        RegisteredModulesStatus = services.CalculationModules.GetRegisteredModules().Count == 0
            ? "Расчётные модули пока не зарегистрированы"
            : $"Зарегистрировано модулей: {services.CalculationModules.GetRegisteredModules().Count}";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string DatabaseStatus { get; }

    public string DatabaseLocation { get; }

    public string FileStorageStatus { get; }

    public string RegisteredModulesStatus { get; }

    public string ApplicationStatus => "Приложение готово к работе";

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
