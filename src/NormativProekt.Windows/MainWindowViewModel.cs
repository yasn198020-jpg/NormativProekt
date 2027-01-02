namespace NormativProekt.Windows;

/// <summary>
/// Presentation state for the initial Windows application shell.
/// </summary>
public sealed class MainWindowViewModel
{
    public MainWindowViewModel(WindowsApplicationServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        DatabaseStatus = "Доступна";
        DatabaseLocation = services.StoragePaths.DatabaseFilePath;
        FileStorageStatus = "Служба подключена";

        var moduleCount = services.CalculationModules.GetRegisteredModules().Count;
        RegisteredModulesStatus = moduleCount == 0
            ? "Расчётные модули пока не зарегистрированы"
            : $"Зарегистрировано модулей: {moduleCount}";
    }

    public string DatabaseStatus { get; }

    public string DatabaseLocation { get; }

    public string FileStorageStatus { get; }

    public string RegisteredModulesStatus { get; }

    public string ApplicationStatus => "Приложение готово к работе";
}
