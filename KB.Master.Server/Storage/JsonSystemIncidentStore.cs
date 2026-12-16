using System.Text.Json;
using KB.Master.Core.Events;
using KB.Master.Core.Incidents;

namespace KB.Master.Server.Storage;

/// <summary>
/// JSONL-хранилище системных событий KB MASTER.
///
/// Каждое событие записывается отдельной строкой JSON.
/// Это позволяет добавлять события без перезаписи
/// всего журнала.
/// </summary>
public sealed class JsonSystemIncidentStore : ISystemIncidentStore
{
    private readonly string _filePath;

    // Защищает файл от одновременной записи и чтения.
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true
    };

    public JsonSystemIncidentStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path cannot be empty.");

        _filePath = Path.GetFullPath(filePath);

        string? directory = Path.GetDirectoryName(_filePath);

        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);
    }

    /// <summary>
    /// Добавляет системное событие в конец журнала.
    /// </summary>
    public async Task AppendAsync(
        SystemEvent systemEvent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(systemEvent);

        await _semaphore.WaitAsync(cancellationToken);

        try
        {
            string json = JsonSerializer.Serialize(
                systemEvent,
                _jsonOptions);

            await File.AppendAllTextAsync(
                _filePath,
                json + Environment.NewLine,
                cancellationToken);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// Загружает все системные события из журнала.
    /// </summary>
    public async Task<IReadOnlyList<SystemEvent>> ReadAllAsync(
        CancellationToken cancellationToken = default)
    {
        await _semaphore.WaitAsync(cancellationToken);

        try
        {
            if (!File.Exists(_filePath))
                return Array.Empty<SystemEvent>();

            var events = new List<SystemEvent>();

            using var reader = new StreamReader(_filePath);

            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                SystemEvent? systemEvent =
                    JsonSerializer.Deserialize<SystemEvent>(
                        line,
                        _jsonOptions);

                if (systemEvent is not null)
                    events.Add(systemEvent);
            }

            return events;
        }
        finally
        {
            _semaphore.Release();
        }
    }
}
