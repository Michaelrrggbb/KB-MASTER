using KB.Master.Core.Configuration;
using KB.Master.Core.Devices;
using KB.Master.Core.Identity;
using KB.Master.Server.Controllers;
using KB.Master.Communication.Serial;
using System.Collections.ObjectModel;
using System.Windows;

namespace KB.Master.CncApp;

/// <summary>
/// Первый рабочий экран приложения.
/// На этом этапе реализованы просмотр профилей и безопасное
/// управление физическим подключением. Отправка G-code намеренно
/// не добавлена до появления Job Manager и межблокировок.
/// </summary>
public partial class MainWindow : Window
{
    private readonly IDeviceConfigurationStore _configurationStore;
    private readonly IDeviceRegistry _deviceRegistry;
    private readonly IControllerConnectionManager _connectionManager;
    private bool _operationInProgress;

    public ObservableCollection<DeviceRow> Devices { get; } = [];

    public MainWindow(
        IDeviceConfigurationStore configurationStore,
        IDeviceRegistry deviceRegistry,
        IControllerConnectionManager connectionManager)
    {
        InitializeComponent();

        _configurationStore = configurationStore;
        _deviceRegistry = deviceRegistry;
        _connectionManager = connectionManager;

        DevicesGrid.ItemsSource = Devices;
        Loaded += async (_, _) => await RefreshDevicesAsync();
    }

    private async void AddDevice_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show("Обработчик AddDevice_Click вызван.");
        if (_operationInProgress) return;
        var editor = new DeviceEditorWindow(
            ports: SerialPortScanner.GetAvailablePorts());
        editor.Owner = this;
        if (editor.ShowDialog() != true || editor.Configuration is null) return;

        try
        {
            if (!_configurationStore.Add(editor.Configuration))
            {
                MessageBox.Show("Станок с таким ID уже существует.", "KB MASTER",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            StatusText.Text = $"Профиль {editor.Configuration.DeviceId} добавлен.";
            await RefreshDevicesAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Не удалось добавить станок",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void EditDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_operationInProgress) return;
        if (DevicesGrid.SelectedItem is not DeviceRow selected)
        {
            StatusText.Text = "Сначала выберите станок.";
            return;
        }
        var id = new DeviceId(selected.DeviceId);
        if (_connectionManager.GetSession(id) is not null)
        {
            MessageBox.Show("Перед редактированием отключите станок.",
                "KB MASTER", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DeviceConfiguration? current = _configurationStore.Get(selected.DeviceId);
        if (current is null) { await RefreshDevicesAsync(); return; }

        var editor = new DeviceEditorWindow(current, SerialPortScanner.GetAvailablePorts())
        { Owner = this };
        if (editor.ShowDialog() != true || editor.Configuration is null) return;

        try
        {
            if (!_configurationStore.Update(editor.Configuration))
                throw new InvalidOperationException("Профиль не найден для обновления.");
            StatusText.Text = $"Профиль {selected.DeviceId} обновлён.";
            await RefreshDevicesAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Не удалось изменить станок",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void DeleteDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_operationInProgress) return;
        if (DevicesGrid.SelectedItem is not DeviceRow selected)
        {
            StatusText.Text = "Сначала выберите станок.";
            return;
        }
        var id = new DeviceId(selected.DeviceId);
        if (_connectionManager.GetSession(id) is not null)
        {
            MessageBox.Show("Нельзя удалить подключённый станок. Сначала отключите его.",
                "KB MASTER", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (MessageBox.Show($"Удалить профиль «{selected.Name}» ({selected.DeviceId})?",
            "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Question)
            != MessageBoxResult.Yes) return;

        try
        {
            if (!_configurationStore.Remove(selected.DeviceId))
                throw new InvalidOperationException("Профиль не найден.");
            StatusText.Text = $"Профиль {selected.DeviceId} удалён.";
            await RefreshDevicesAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Не удалось удалить станок",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await RefreshDevicesAsync();
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        DeviceRow? selected = DevicesGrid.SelectedItem as DeviceRow;
        if (selected is null || _operationInProgress)
        {
            StatusText.Text = "Выберите станок в списке.";
            return;
        }

        await RunDeviceOperationAsync(
            $"Подключение {selected.DeviceId}...",
            () => _connectionManager.Connect(new DeviceId(selected.DeviceId)));
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        DeviceRow? selected = DevicesGrid.SelectedItem as DeviceRow;
        if (selected is null || _operationInProgress)
        {
            StatusText.Text = "Выберите станок в списке.";
            return;
        }

        await RunDeviceOperationAsync(
            $"Отключение {selected.DeviceId}...",
            () => _connectionManager.Disconnect(new DeviceId(selected.DeviceId)));
    }

    private async Task RunDeviceOperationAsync(string message, Action operation)
    {
        _operationInProgress = true;
        StatusText.Text = message;

        try
        {
            // Открытие COM-порта может занять время — не блокируем UI-поток.
            await Task.Run(operation);
            StatusText.Text = "Операция завершена.";
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Ошибка: {exception.Message}";
            MessageBox.Show(
                exception.Message,
                "KB MASTER — операция не выполнена",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _operationInProgress = false;
            await RefreshDevicesAsync();
        }
    }

    private async Task RefreshDevicesAsync()
    {
        try
        {
            DeviceRow[] rows = await Task.Run(() =>
                _configurationStore.GetAll()
                    .OrderBy(configuration => configuration.DeviceId)
                    .Select(CreateRow)
                    .ToArray());

            Devices.Clear();
            foreach (DeviceRow row in rows)
            {
                Devices.Add(row);
            }

            int connected = rows.Count(row => row.IsConnected);
            TotalDevicesText.Text = rows.Length.ToString();
            ConnectedDevicesText.Text = connected.ToString();
            DisconnectedDevicesText.Text = (rows.Length - connected).ToString();
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Не удалось обновить список: {exception.Message}";
        }
    }

    private DeviceRow CreateRow(DeviceConfiguration configuration)
    {
        DeviceId id = new(configuration.DeviceId);
        Device? device = _deviceRegistry.Get(id);
        bool connected = _connectionManager.GetSession(id) is not null;

        string state = connected
            ? device?.ConnectionState.ToString() ?? "Connected"
            : "Disconnected";

        return new DeviceRow(
            configuration.DeviceId,
            configuration.Name,
            configuration.Controller.ToString(),
            configuration.ConnectionAddress,
            state,
            connected);
    }

    public sealed record DeviceRow(
        string DeviceId,
        string Name,
        string Controller,
        string Address,
        string ConnectionState,
        bool IsConnected);
}
