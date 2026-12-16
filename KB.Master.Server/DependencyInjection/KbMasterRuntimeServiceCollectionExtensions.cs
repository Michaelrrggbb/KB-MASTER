using KB.Master.Communication;
using KB.Master.Core.Configuration;
using KB.Master.Core.Devices;
using KB.Master.Core.Events;
using KB.Master.Core.Incidents;
using KB.Master.Devices;
using KB.Master.Devices.Events;
using KB.Master.Devices.Monitoring;
using KB.Master.Server.Controllers;
using KB.Master.Server.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KB.Master.Server.DependencyInjection;

/// <summary>
/// Регистрирует внутреннее ядро KB MASTER в контейнере приложения.
/// WPF и будущие хосты используют один и тот же набор сервисов.
/// </summary>
public static class KbMasterRuntimeServiceCollectionExtensions
{
    /// <summary>
    /// Добавляет реестр оборудования, связь, протокол, хранилища
    /// и фоновые службы KB MASTER.
    /// Виртуальный станок отключён по умолчанию и включается явно.
    /// </summary>
    public static IServiceCollection AddKbMasterRuntime(
        this IServiceCollection services,
        string? dataDirectory = null,
        bool enableVirtualCnc = false)
    {
        ArgumentNullException.ThrowIfNull(services);

        string rootDirectory = dataDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KB-MASTER");

        if (string.IsNullOrWhiteSpace(rootDirectory))
        {
            throw new ArgumentException(
                "Runtime data directory cannot be empty.",
                nameof(dataDirectory));
        }

        string incidentDirectory = Path.Combine(rootDirectory, "Incidents");
        string deviceDirectory = Path.Combine(rootDirectory, "Devices");

        Directory.CreateDirectory(incidentDirectory);
        Directory.CreateDirectory(deviceDirectory);

        // Постоянные хранилища. Все пути находятся в одном корне данных.
        services.AddSingleton<IIncidentStore>(_ =>
            new JsonIncidentStore(Path.Combine(incidentDirectory, "events.jsonl")));
        services.AddSingleton<IDeviceConfigurationStore>(_ =>
            new JsonDeviceConfigurationStore(deviceDirectory));
        services.AddSingleton<ISystemIncidentStore>(_ =>
            new JsonSystemIncidentStore(
                Path.Combine(incidentDirectory, "system-incidents.jsonl")));

        // Единые издатели событий на весь процесс приложения.
        services.AddSingleton<IDeviceEventPublisher, DeviceEventPublisher>();
        services.AddSingleton<ISystemEventPublisher, SystemEventPublisher>();

        // Реестр и мониторинг устройств.
        services.AddSingleton<IDeviceRegistry, DeviceRegistry>();
        services.AddSingleton<DeviceConnectionMonitor>();

        // Транспорт и протокольные сессии.
        services.AddSingleton<ITransportFactory, TransportFactory>();
        services.AddSingleton<IControllerConnectionManager, ControllerConnectionManager>();

        // Фоновые службы жизненного цикла приложения.
        services.AddHostedService<IncidentPersistenceService>();
        services.AddHostedService<SystemIncidentPersistenceService>();
        services.AddHostedService<Worker>();

        // Симулятор никогда не запускается в реальном приложении случайно.
        if (enableVirtualCnc)
        {
            services.AddHostedService<VirtualCncWorker>();
        }

        return services;
    }
}
