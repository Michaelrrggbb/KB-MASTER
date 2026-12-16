using KB.Master.Server.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Windows;

namespace KB.Master.CncApp;

/// <summary>
/// Точка входа настольного приложения.
/// WPF запускает Generic Host в том же процессе, поэтому UI,
/// реестр станков, менеджер подключений и фоновые службы используют
/// один контейнер зависимостей и один набор singleton-объектов.
/// </summary>
public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            HostApplicationBuilder builder = Host.CreateApplicationBuilder(e.Args);

            // Для обычной работы симулятор выключен.
            // Его можно включить отдельной настройкой в следующем этапе.
            builder.Services.AddKbMasterRuntime(enableVirtualCnc: false);
            builder.Services.AddSingleton<MainWindow>();

            _host = builder.Build();
            await _host.StartAsync();

            MainWindow window = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = window;
            window.Show();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Не удалось запустить KB MASTER.{exception}","KB MASTER — ошибка запуска",MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }
    
    protected override void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            try
            {
                // Останавливаем фоновые службы до освобождения контейнера.
                using var shutdownTimeout = new CancellationTokenSource(
                    TimeSpan.FromSeconds(10));
                _host.StopAsync(shutdownTimeout.Token)
                    .GetAwaiter()
                    .GetResult();
            }
            finally
            {
                _host.Dispose();
                _host = null;
            }
        }

        base.OnExit(e);
    }
}
