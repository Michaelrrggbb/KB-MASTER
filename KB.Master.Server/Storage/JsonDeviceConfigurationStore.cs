using System.Text.Json;
using KB.Master.Core.Configuration;
namespace KB.Master.Server.Storage;
/// <summary>
/// Файловое JSON-хранилище конфигураций станков.
/// Каждый станок хранится в отдельном JSON-файле.
/// Поддерживает версионирование формата документов.
/// </summary>
public sealed class JsonDeviceConfigurationStore : IDeviceConfigurationStore
{
    /// <summary>
    /// Текущая версия формата JSON-документа.
    /// </summary>
    private const int CurrentSchemaVersion = 1;
    private readonly string _directory;
    private readonly object _lock = new();
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true
    };
    public JsonDeviceConfigurationStore(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            throw new ArgumentException("Directory cannot be empty.");
        _directory = directory;
        Directory.CreateDirectory(_directory);
    }
    /// <summary>
    /// Загружает все конфигурации из JSON-файлов.
    /// Некорректные документы пропускаются,
    /// чтобы один повреждённый профиль не блокировал остальные.
    /// </summary>
    public IReadOnlyCollection<DeviceConfiguration> GetAll()
    {
        lock (_lock)
        {
            var configurations = new List<DeviceConfiguration>();

            foreach (string file in Directory.GetFiles(_directory, "*.json"))
            {
                try
                {
                    var configuration = ReadFile(file);

                    if (configuration != null)
                        configurations.Add(configuration);
                }
                catch (JsonException)
                {
                    // Файл содержит некорректный JSON.
                    // Пропускаем его, не прерывая загрузку остальных.
                    continue;
                }
                catch (InvalidDataException)
                {
                    // Структура документа не соответствует ожидаемой.
                    continue;
                }
                catch (NotSupportedException)
                {
                    // Версия формата документа пока не поддерживается.
                    continue;
                }
            }

            return configurations.AsReadOnly();
        }
    }
    /// <summary>
    /// Ищет конфигурацию по ID.
    /// </summary>
    public DeviceConfiguration? Get(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return null;
        string file = GetFilePath(deviceId);
        lock (_lock)
        {
            return File.Exists(file) ? ReadFile(file) : null;
        }
    }
    /// <summary>
    /// Добавляет новую конфигурацию.
    /// Если файл уже существует, возвращает false.
    /// </summary>
    public bool Add(DeviceConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string file = GetFilePath(configuration.DeviceId);
        lock (_lock)
        {
            if (File.Exists(file))
                return false;
            WriteFile(file, configuration);
            return true;
        }
    }
    /// <summary>
    /// Обновляет существующий профиль.
    /// </summary>
    public bool Update(DeviceConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string file = GetFilePath(configuration.DeviceId);
        lock (_lock)
        {
            if (!File.Exists(file))
                return false;
            WriteFile(file, configuration);
            return true;
        }
    }
    /// <summary>
    /// Удаляет профиль станка.
    /// </summary>
    public bool Remove(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return false;
        string file = GetFilePath(deviceId);
        lock (_lock)
        {
            if (!File.Exists(file))
                return false;
            File.Delete(file);
            return true;
        }
    }
    /// <summary>
    /// Формирует безопасный путь к файлу по ID станка.
    /// </summary>
    private string GetFilePath(string deviceId)
    {
        string safeId = deviceId.Trim().ToUpperInvariant();
        if (safeId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
        safeId.Contains('/') ||
        safeId.Contains('\\'))
        {
            throw new ArgumentException("Invalid device ID.");
        }
        return Path.Combine(_directory, safeId + ".json");
    }
    /// <summary>
    /// Читает конфигурацию и определяет версию документа.
    /// Поддерживает старый формат без SchemaVersion.
    /// </summary>
    private DeviceConfiguration? ReadFile(string file)
    {
        string json = File.ReadAllText(file);
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException(
            $"Invalid configuration document: {file}");
        // Проверяем, присутствует ли версия документа.
        if (root.TryGetProperty("SchemaVersion", out _))
        {
            var versionedDocument =
            JsonSerializer.Deserialize<DeviceConfigurationDocument>(
            json,
            _jsonOptions);
            if (versionedDocument == null)
                throw new InvalidDataException(
                $"Cannot read configuration document: {file}");
            if (versionedDocument.SchemaVersion != CurrentSchemaVersion)
                throw new NotSupportedException(
                $"Unsupported configuration schema version: " +
                $"{versionedDocument.SchemaVersion}");
            return versionedDocument.Configuration;
        }
        // Старый формат: непосредственно DeviceConfiguration.
        return JsonSerializer.Deserialize<DeviceConfiguration>(
        json,
        _jsonOptions);
    }
    /// <summary>
    /// Записывает конфигурацию в актуальном формате.
    /// </summary>
    /// <summary>
    /// Записывает конфигурацию через временный файл.
    /// Сначала полностью сохраняет новый документ,
    /// затем заменяет основной файл.
    /// </summary>
    private void WriteFile(
        string file,
        DeviceConfiguration configuration)
    {
        var document = new DeviceConfigurationDocument(
            CurrentSchemaVersion,
            configuration);

        string json = JsonSerializer.Serialize(
            document,
            _jsonOptions);

        // Создаём временный файл в той же папке,
        // чтобы замена происходила в пределах одного тома.
        string temporaryFile = file + "." +
            Guid.NewGuid().ToString("N") + ".tmp";

        try
        {
            // Создаём файл и записываем JSON.
            using (var stream = new FileStream(
                temporaryFile,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None))
            {
                using var writer = new StreamWriter(stream);
                writer.Write(json);
                writer.Flush();

                // Просим ОС сбросить данные файла на диск.
                stream.Flush(flushToDisk: true);
            }

            // Если основной файл существует,
            // атомарно заменяем его новым.
            if (File.Exists(file))
            {
                File.Replace(
                    temporaryFile,
                    file,
                    destinationBackupFileName: null);
            }
            else
            {
                // Для первой записи просто перемещаем временный файл.
                File.Move(temporaryFile, file);
            }
        }
        finally
        {
            // Удаляем временный файл, если он остался после ошибки.
            if (File.Exists(temporaryFile))
                File.Delete(temporaryFile);
            
        }
    } 
}
