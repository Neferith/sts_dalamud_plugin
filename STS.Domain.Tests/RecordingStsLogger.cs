using STS.Domain;

namespace STS.Domain.Tests;

internal sealed class RecordingStsLogger : IStsLogger
{
    public List<string> DebugMessages { get; } = [];

    public List<string> Warnings { get; } = [];

    public void Information(string message) { }

    public void Debug(string message) => DebugMessages.Add(message);

    public void Warning(Exception? exception, string message, params object[] values)
        => Warnings.Add($"{message} {string.Join(" ", values)}");

    public void Error(Exception? exception, string message, params object[] values) { }
}
