using System.Windows;
using NormativProekt.Infrastructure.Windows.Logging;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Windows;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var services = await WindowsApplicationServices.CreateAsync();
            var mainWindow = new MainWindow(services);

            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception exception)
        {
            var safeMessage =
                "Не удалось запустить приложение. Подробности записаны в журнал.";

            try
            {
                var storagePaths = new WindowsStoragePaths();
                var logger = new WindowsApplicationLogger(storagePaths);
                var errorHandler = new WindowsErrorHandler(logger);
                var operationError = await errorHandler.HandleAsync(
                    "APP_STARTUP_FAILED",
                    exception);

                safeMessage = operationError.UserMessage;
            }
            catch
            {
                safeMessage += Environment.NewLine +
                    "Не удалось записать сведения об ошибке в журнал.";
            }

            MessageBox.Show(
                safeMessage,
                "НормативПроект",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(-1);
        }
    }
}
