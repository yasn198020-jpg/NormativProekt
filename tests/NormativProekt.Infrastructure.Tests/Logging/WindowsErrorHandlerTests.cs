using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NormativProekt.Infrastructure.Windows.Logging;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Tests.Logging;

[TestClass]
public sealed class WindowsErrorHandlerTests
{
    [TestMethod]
    public async Task HandleAsync_LogsSafeFailureAndReturnsUserSafeMessage()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "NormativProekt-ErrorHandlerTests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var logger = new WindowsApplicationLogger(new WindowsStoragePaths(root));
            var handler = new WindowsErrorHandler(logger);

            var result = await handler.HandleAsync(
                "DB.OPEN_FAILED",
                new IOException("private path and sensitive details"));

            Assert.AreEqual("DB.OPEN_FAILED", result.EventCode);
            Assert.AreEqual(
                "Не удалось выполнить операцию. Подробности записаны в журнал.",
                result.UserMessage);
            Assert.IsFalse(result.UserMessage.Contains("sensitive", StringComparison.OrdinalIgnoreCase));

            var logPath = Directory.GetFiles(
                Path.Combine(root, "Logs"),
                "application-*.jsonl").Single();

            var line = (await File.ReadAllLinesAsync(logPath)).Single();
            using var document = JsonDocument.Parse(line);
            Assert.AreEqual("Error", document.RootElement.GetProperty("Level").GetString());
            Assert.AreEqual(
                typeof(IOException).FullName,
                document.RootElement.GetProperty("ExceptionType").GetString());
            Assert.IsFalse(line.Contains("private path and sensitive details", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
