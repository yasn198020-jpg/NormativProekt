namespace NormativProekt.Infrastructure.Windows.Logging;

/// <summary>
/// Records an operation failure and returns a safe message suitable for presentation.
/// The caller remains responsible for deciding where and when to display that message.
/// </summary>
public sealed class WindowsErrorHandler
{
    private const string SafeUserMessage =
        "Не удалось выполнить операцию. Подробности записаны в журнал.";

    private readonly WindowsApplicationLogger _logger;

    public WindowsErrorHandler(WindowsApplicationLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public async Task<WindowsOperationError> HandleAsync(
        string eventCode,
        Exception exception,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventCode);
        ArgumentNullException.ThrowIfNull(exception);

        await _logger.LogErrorAsync(
            eventCode,
            "Операция завершилась ошибкой.",
            exception,
            cancellationToken);

        return new WindowsOperationError(eventCode, SafeUserMessage);
    }
}
