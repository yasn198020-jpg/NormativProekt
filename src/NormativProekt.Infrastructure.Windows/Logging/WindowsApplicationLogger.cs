using System.Text.Json;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Windows.Logging;

/// <summary>
/// Writes append-only JSON Lines application logs under the Windows local data root.
/// Callers must provide safe operational messages and must not include secrets or user data.
/// Exception messages and stack traces are deliberately excluded from persisted logs.
/// </summary>
public sealed class WindowsApplicationLogger
{
    private const int MaximumEventCodeLength = 128;
    private const int MaximumMessageLength = 4096;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false
    };

    private readonly WindowsStoragePaths _paths;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public WindowsApplicationLogger(WindowsStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    public Task LogInformationAsync(
        string eventCode,
        string message,
        CancellationToken cancellationToken = default) =>
        WriteAsync(WindowsLogLevel.Information, eventCode, message, null, cancellationToken);

    public Task LogWarningAsync(
        string eventCode,
        string message,
        CancellationToken cancellationToken = default) =>
        WriteAsync(WindowsLogLevel.Warning, eventCode, message, null, cancellationToken);

    public Task LogErrorAsync(
        string eventCode,
        string message,
        Exception? exception = null,
        CancellationToken cancellationToken = default) =>
        WriteAsync(WindowsLogLevel.Error, eventCode, message, exception, cancellationToken);

    private async Task WriteAsync(
        WindowsLogLevel level,
        string eventCode,
        string message,
        Exception? exception,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(level))
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(eventCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (eventCode.Length > MaximumEventCodeLength)
        {
            throw new ArgumentException(
                $"Event code cannot exceed {MaximumEventCodeLength} characters.",
                nameof(eventCode));
        }

        if (message.Length > MaximumMessageLength)
        {
            throw new ArgumentException(
                $"Log message cannot exceed {MaximumMessageLength} characters.",
                nameof(message));
        }

        cancellationToken.ThrowIfCancellationRequested();
        await _writeLock.WaitAsync(cancellationToken);

        try
        {
            Directory.CreateDirectory(_paths.LogsDirectory);

            var timestamp = DateTimeOffset.UtcNow;
            var entry = new LogEntry(
                timestamp,
                level.ToString(),
                eventCode,
                message,
                exception?.GetType().FullName);

            var payload = JsonSerializer.SerializeToUtf8Bytes(entry, JsonOptions);
            Array.Resize(ref payload, payload.Length + 1);
            payload[^1] = (byte)'\n';

            var logPath = Path.Combine(
                _paths.LogsDirectory,
                $"application-{timestamp:yyyyMMdd}.jsonl");

            await using var stream = new FileStream(
                logPath,
                FileMode.Append,
                FileAccess.Write,
                FileShare.Read,
                4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough);

            await stream.WriteAsync(payload, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private sealed record LogEntry(
        DateTimeOffset TimestampUtc,
        string Level,
        string EventCode,
        string Message,
        string? ExceptionType);
}
