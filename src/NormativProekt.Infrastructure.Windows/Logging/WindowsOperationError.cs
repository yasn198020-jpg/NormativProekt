namespace NormativProekt.Infrastructure.Windows.Logging;

/// <summary>
/// Safe error information that can be presented to the user without exposing exception details.
/// </summary>
public sealed record WindowsOperationError(string EventCode, string UserMessage);
