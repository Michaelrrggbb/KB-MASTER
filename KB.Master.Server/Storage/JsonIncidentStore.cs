using System.Text.Json;
using KB.Master.Core.Events;
using KB.Master.Core.Identity;
using KB.Master.Core.Incidents;

namespace KB.Master.Server.Storage;

/// <summary>
/// Файловое хранилище событий KB MASTER.
///
/// Формат JSONL:
/// одна строка файла содержит одно событие в формате JSON.
///
/// Это позволяет дописывать историю событий,
/// не перезаписывая весь файл.
/// </summary>
public sealed class JsonIncidentStore : IIncidentStore
{
    // Полный путь к файлу истории событий.
    private readonly string _filePath;

    // Защищает файл от одновременного чтения и записи
    // через один экземпляр хранилища.
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    // Настройки сериализации JSON.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Создаёт файловое хранилище.
    /// Если каталога ещё нет, он создаётся автоматически.
    /// </summary>
    public JsonIncidentStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException(
                "File path cannot be empty.",
                nameof(filePath));
        }

        // Приводим путь к абсолютному.
        _filePath = Path.GetFullPath(filePath);

        // Получаем каталог, в котором будет храниться файл.
        string? directory = Path.GetDirectoryName(_filePath);

        // Создаём каталог при необходимости.
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }
    }

    /// <summary>
    /// Добавляет новое событие в файл истории.
    /// </summary>
    public async Task AppendAsync(
        DeviceEvent deviceEvent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(deviceEvent);

        // Захватываем блокировку перед работой с файлом.
        await _fileLock.WaitAsync(cancellationToken);

        try
        {
            // Переводим объект события в формат,
            // удобный для хранения и последующего восстановления.
            var record = new IncidentRecord
            {
                EventId = deviceEvent.EventId,
                DeviceId = deviceEvent.DeviceId.Value,
                Type = deviceEvent.Type,
                OccurredAt = deviceEvent.OccurredAt,
                Message = deviceEvent.Message
            };

            // Преобразуем запись в JSON.
            string json = JsonSerializer.Serialize(
                record,
                JsonOptions);

            // Дописываем одну JSON-строку в конец файла.
            await File.AppendAllTextAsync(
                _filePath,
                json + Environment.NewLine,
                cancellationToken);
        }
        finally
        {
            // Освобождаем блокировку даже при возникновении ошибки.
            _fileLock.Release();
        }
    }

    /// <summary>
    /// Загружает всю сохранённую историю событий.
    /// </summary>
    public async Task<IReadOnlyList<DeviceEvent>> ReadAllAsync(
        CancellationToken cancellationToken = default)
    {
        // Не допускаем одновременного чтения и записи.
        await _fileLock.WaitAsync(cancellationToken);

        try
        {
            var incidents = new List<DeviceEvent>();

            // Если файла ещё нет, возвращаем пустую историю.
            if (!File.Exists(_filePath))
            {
                return incidents;
            }

            // Открываем файл для последовательного чтения.
            using var reader = new StreamReader(_filePath);

            // Читаем файл построчно.
            while (await reader.ReadLineAsync(cancellationToken)
                is string line)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Пропускаем пустые строки.
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                // Восстанавливаем запись из JSON.
                var record = JsonSerializer.Deserialize<IncidentRecord>(
                    line,
                    JsonOptions);

                if (record is null)
                {
                    continue;
                }

                // Восстанавливаем исходное событие,
                // сохраняя его EventId и время возникновения.
                incidents.Add(
                    DeviceEvent.Restore(
                        record.EventId,
                        new DeviceId(record.DeviceId),
                        record.Type,
                        record.OccurredAt,
                        record.Message));
            }

            return incidents;
        }
        finally
        {
            // Освобождаем блокировку после чтения.
            _fileLock.Release();
        }
    }

    /// <summary>
    /// Внутренняя модель записи JSONL.
    ///
    /// Отделяем формат хранения от основной модели DeviceEvent.
    /// Это позволит менять формат файла независимо от Core.
    /// </summary>
    private sealed class IncidentRecord
    {
        public Guid EventId { get; set; }

        public string DeviceId { get; set; } = string.Empty;

        public DeviceEventType Type { get; set; }

        public DateTimeOffset OccurredAt { get; set; }

        public string Message { get; set; } = string.Empty;
    }
}