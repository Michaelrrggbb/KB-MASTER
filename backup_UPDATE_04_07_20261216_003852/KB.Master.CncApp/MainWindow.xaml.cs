using KB.Master.Core.Configuration;
using KB.Master.Core.Devices;
using KB.Master.Core.Identity;
using KB.Master.Server.Controllers;
using KB.Master.Communication.Serial;
using System.Collections.ObjectModel;
using System.Windows;

namespace KB.Master.CncApp;

/// <summary>
/// Главный экран KB MASTER.
/// Обработчики кнопок подключаются явно в конструкторе,
/// чтобы исключить зависимость от XAML-атрибутов Click.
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
        DevicesGrid.SelectionChanged += (_, _) => UpdateActionButtons();

        // Явная регистрация событий. В XAML атрибутов Click нет,
        // поэтому обработчик не может быть случайно зарегистрирован дважды.
        AddDeviceButton.Click += AddDevice_Click;
        EditDeviceButton.Click += EditDevice_Click;
        DeleteDeviceButton.Click += DeleteDevice_Click;
        ConnectButton.Click += Connect_Click;
        DisconnectButton.Click += Disconnect_Click;
        RefreshButton.Click += Refresh_Click;

        Loaded += MainWindow_Loaded;
        UpdateActionButtons();
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        await RefreshDevicesAsync();
    }

    private async void AddDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_operationInProgress) return;

        try
        {
            IReadOnlyList<string> ports = GetAvailablePortsSafely();
            var editor = new DeviceEditorWindow(ports: ports) { Owner = this };
            if (editor.ShowDialog() != true || editor.Configuration is null)
                return;

            if (!_configurationStore.Add(editor.Configuration))
            {
                ShowWarning("Станок с таким ID уже существует.");
                return;
            }

            StatusText.Text = $"Профиль {editor.Configuration.DeviceId} добавлен.";
            await RefreshDevicesAsync();
        }
        catch (Exception exception)
        {
            ShowError("Не удалось добавить станок", exception);
        }
    }

    private async void EditDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_operationInProgress) return;
        if (DevicesGrid.SelectedItem is not DeviceRow selected)
        {
            StatusText.Text = "Сначала выберите станок в списке.";
            return;
        }

        try
        {
            var id = new DeviceId(selected.DeviceId);
            if (_connectionManager.GetSession(id) is not null)
            {
                ShowWarning("Перед редактированием отключите станок.");
                return;
            }

            DeviceConfiguration? current = _configurationStore.Get(selected.DeviceId);
            if (current is null)
            {
                StatusText.Text = "Профиль уже отсутствует. Обновляю список.";
                await RefreshDevicesAsync();
                return;
            }

            var editor = new DeviceEditorWindow(current, GetAvailablePortsSafely())
            {
                Owner = this
            };
            if (editor.ShowDialog() != true || editor.Configuration is null)
                return;

            if (!_configurationStore.Update(editor.Configuration))
                throw new InvalidOperationException("Профиль не найден для обновления.");

            StatusText.Text = $"Профиль {selected.DeviceId} обновлён.";
            await RefreshDevicesAsync();
        }
        catch (Exception exception)
        {
            ShowError("Не удалось изменить станок", exception);
        }
    }

    private async void DeleteDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_operationInProgress) return;
        if (DevicesGrid.SelectedItem is not DeviceRow selected)
        {
            StatusText.Text = "Сначала выберите станок в списке.";
            return;
        }

        try
        {
            var id = new DeviceId(selected.DeviceId);
            if (_connectionManager.GetSession(id) is not null)
            {
                ShowWarning("Нельзя удалить подключённый станок. Сначала отключите его.");
                return;
            }

            MessageBoxResult answer = MessageBox.Show(
                $"Удалить профиль «{selected.Name}» ({selected.DeviceId})?",
                "Подтверждение удаления",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            if (!_configurationStore.Remove(selected.DeviceId))
                throw new InvalidOperationException("Профиль не найден.");

            StatusText.Text = $"Профиль {selected.DeviceId} удалён.";
            await RefreshDevicesAsync();
        }
        catch (Exception exception)
        {
            ShowError("Не удалось удалить станок", exception);
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await RefreshDevicesAsync();
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedDevice(out DeviceRow selected)) return;
        await RunDeviceOperationAsync(
            $"Подключение {selected.DeviceId}...",
            () => _connectionManager.Connect(new DeviceId(selected.DeviceId)));
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedDevice(out DeviceRow selected)) return;
        await RunDeviceOperationAsync(
            $"Отключение {selected.DeviceId}...",
            () => _connectionManager.Disconnect(new DeviceId(selected.DeviceId)));
    }

    private bool TryGetSelectedDevice(out DeviceRow selected)
    {
        if (DevicesGrid.SelectedItem is DeviceRow current && !_operationInProgress)
        {
            selected = current;
            return true;
        }
        selected = null!;
        StatusText.Text = _operationInProgress
            ? "Дождитесь завершения текущей операции."
            : "Выберите станок в списке.";
        return false;
    }

    private async Task RunDeviceOperationAsync(string message, Action operation)
    {
        if (_operationInProgress) return;
        SetOperationState(true);
        StatusText.Text = message;

        try
        {
            await Task.Run(operation);
            StatusText.Text = "Операция завершена.";
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Ошибка: {exception.Message}";
            ShowError("Операция не выполнена", exception);
        }
        finally
        {
            SetOperationState(false);
            await RefreshDevicesAsync();
        }
    }

    private async Task RefreshDevicesAsync()
    {
        try
        {
            DeviceConfiguration[] configurations = await Task.Run(() =>
                _configurationStore.GetAll()
                    .OrderBy(configuration => configuration.DeviceId)
                    .ToArray());

            // Чтение UI-состояния и обновление ObservableCollection выполняются
            // в UI-потоке, после завершения фонового чтения конфигураций.
            DeviceRow[] rows = configurations.Select(CreateRow).ToArray();
            string? selectedId = (DevicesGrid.SelectedItem as DeviceRow)?.DeviceId;

            Devices.Clear();
            foreach (DeviceRow row in rows)
                Devices.Add(row);

            if (selectedId is not null)
                DevicesGrid.SelectedItem = Devices.FirstOrDefault(row => row.DeviceId == selectedId);

            int connected = rows.Count(row => row.IsConnected);
            TotalDevicesText.Text = rows.Length.ToString();
            ConnectedDevicesText.Text = connected.ToString();
            DisconnectedDevicesText.Text = (rows.Length - connected).ToString();
            UpdateActionButtons();
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Не удалось обновить список: {exception.Message}";
            ShowError("Ошибка обновления списка станков", exception);
        }
    }

    private DeviceRow CreateRow(DeviceConfiguration configuration)
    {
        var id = new DeviceId(configuration.DeviceId);
        Device? device = _deviceRegistry.Get(id);
        bool connected = _connectionManager.GetSession(id) is not null;
        string state = connected
            ? device?.ConnectionState.ToString() ?? "Connected"
            : "Отключён";

        return new DeviceRow(
            configuration.DeviceId,
            configuration.Name,
            configuration.Controller.ToString(),
            configuration.ConnectionAddress,
            state,
            connected);
    }

    private static IReadOnlyList<string> GetAvailablePortsSafely()
    {
        try
        {
            return SerialPortScanner.GetAvailablePorts();
        }
        catch
        {
            // Редактор всё равно позволяет ввести COM-порт вручную.
            return Array.Empty<string>();
        }
    }

    private void SetOperationState(bool inProgress)
    {
        _operationInProgress = inProgress;
        RefreshButton.IsEnabled = !inProgress;
        UpdateActionButtons();
    }

    private void UpdateActionButtons()
    {
        bool hasSelection = DevicesGrid?.SelectedItem is DeviceRow;
        AddDeviceButton.IsEnabled = !_operationInProgress;
        EditDeviceButton.IsEnabled = !_operationInProgress && hasSelection;
        DeleteDeviceButton.IsEnabled = !_operationInProgress && hasSelection;
        ConnectButton.IsEnabled = !_operationInProgress && hasSelection;
        DisconnectButton.IsEnabled = !_operationInProgress && hasSelection;
    }

    private void ShowWarning(string message)
    {
        StatusText.Text = message;
        MessageBox.Show(message, "KB MASTER", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void ShowError(string title, Exception exception)
    {
        StatusText.Text = $"{title}: {exception.Message}";
        MessageBox.Show(exception.ToString(), $"KB MASTER — {title}",
            MessageBoxButton.OK, MessageBoxImage.Error);
    }

    public sealed record DeviceRow(
        string DeviceId,
        string Name,
        string Controller,
        string Address,
        string ConnectionState,
        bool IsConnected);
}
