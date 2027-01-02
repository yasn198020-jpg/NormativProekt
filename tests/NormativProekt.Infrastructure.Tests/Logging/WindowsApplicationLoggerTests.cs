using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NormativProekt.Infrastructure.Windows.Logging;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Tests.Logging;

[TestClass]
public sealed class WindowsApplicationLoggerTests
{
    [TestMethod]
    public async Task LogMethods_CreateDailyJsonLinesFileWithSafeExceptionMetadata()
    {
        var root = CreateTemporaryDirectory();

        try
        {
            var logger = new WindowsApplicationLogger(new WindowsStoragePaths(root));
            var exception = new InvalidOperationException("sensitive exception text");

            await logger.LogInformationAsync("APP.STARTED", "Application started.");
            await logger.LogWarningAsync("DOC.SOURCE_UNAVAILABLE", "Document source is unavailable.");
            await logger.LogErrorAsync("DB.OPEN_FAILED", "Database operation failed.", exception);

            var logFiles = Directory.GetFiles(
                Path.Combine(root, "Logs"),
                "application-*.jsonl");

            Assert.AreEqual(1, logFiles.Length);

            var lines = await File.ReadAllLinesAsync(logFiles[0]);
            Assert.AreEqual(3, lines.Length);

            using var information = JsonDocument.Parse(lines[0]);
            Assert.AreEqual("Information", information.RootElement.GetProperty("Level").GetString());
            Assert.AreEqual("APP.STARTED", information.RootElement.GetProperty("EventCode").GetString());

            using var warning = JsonDocument.Parse(lines[1]);
            Assert.AreEqual("Warning", warning.RootElement.GetProperty("Level").GetString());

            using var error = JsonDocument.Parse(lines[2]);
            Assert.AreEqual("Error", error.RootElement.GetProperty("Level").GetString());
            Assert.AreEqual(
                typeof(InvalidOperationException).FullName,
                error.RootElement.GetProperty("ExceptionType").GetString());
            Assert.IsFalse(lines[2].Contains("sensitive exception text", StringComparison.Ordinal));
            Assert.IsFalse(error.RootElement.TryGetProperty("StackTrace", out _));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public async Task ConcurrentWrites_FromOneLogger_ProduceCompleteEntries()
    {
        var root = CreateTemporaryDirectory();

        try
        {
            var logger = new WindowsApplicationLogger(new WindowsStoragePaths(root));

            await Task.WhenAll(Enumerable.Range(0, 40).Select(index =>
                logger.LogInformationAsync($"TEST.{index}", $"Entry {index}.")));

            var logPath = Directory.GetFiles(
                Path.Combine(root, "Logs"),
                "application-*.jsonl").Single();

            var lines = await File.ReadAllLinesAsync(logPath);
            Assert.AreEqual(40, lines.Length);

            foreach (var line in lines)
            {
                using var document = JsonDocument.Parse(line);
                Assert.IsTrue(document.RootElement.TryGetProperty("EventCode", out _));
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public async Task CancelledWrite_DoesNotCreateLogDirectory()
    {
        var root = CreateTemporaryDirectory();

        try
        {
            var logger = new WindowsApplicationLogger(new WindowsStoragePaths(root));
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
                logger.LogInformationAsync("TEST.CANCELLED", "Must not be written.", cancellation.Token));

            Assert.IsFalse(Directory.Exists(Path.Combine(root, "Logs")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public async Task LogMethods_RejectInvalidEventCodeAndMessage()
    {
        var root = CreateTemporaryDirectory();

        try
        {
            var logger = new WindowsApplicationLogger(new WindowsStoragePaths(root));

            await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                logger.LogInformationAsync(" ", "Message."));
            await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                logger.LogInformationAsync("TEST.INVALID", " "));
            await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                logger.LogInformationAsync(new string('x', 129), "Message."));
            await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                logger.LogInformationAsync("TEST.INVALID", new string('x', 4097)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "NormativProekt-LoggerTests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(path);
        return path;
    }
}
