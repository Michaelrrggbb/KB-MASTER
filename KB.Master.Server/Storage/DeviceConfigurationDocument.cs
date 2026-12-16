using System.Text.Json.Serialization;
using KB.Master.Core.Configuration;

namespace KB.Master.Server.Storage;

/// <summary>
/// Обёртка JSON-документа конфигурации станка.
/// Позволяет определять версию формата и выполнять миграции.
/// </summary>
public sealed class DeviceConfigurationDocument
{
    /// <summary>
    /// Текущая версия структуры JSON-документа.
    /// При несовместимых изменениях формата увеличивается.
    /// </summary>
    public int SchemaVersion { get; }

    /// <summary>
    /// Постоянная конфигурация оборудования.
    /// </summary>
    public DeviceConfiguration Configuration { get; }

    [JsonConstructor]
    public DeviceConfigurationDocument(
        int schemaVersion,
        DeviceConfiguration configuration)
    {
        if (schemaVersion <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(schemaVersion));

        ArgumentNullException.ThrowIfNull(configuration);

        SchemaVersion = schemaVersion;
        Configuration = configuration;
    }
}