using KB.Master.Core.Configuration;
using KB.Master.Core.Devices;
using KB.Master.Core.Identity;
using KB.Master.Server.Controllers;
using KB.Master.Communication.Serial;
using KB.Master.Protocol.Commands;
using KB.Master.Protocol.Messages;
using System.Collections.ObjectModel;
using System.Windows;

namespace KB.Master.CncApp;

/// <summary>
/// Первый рабочий экран приложения.
/// Реализованы профили оборудования, подключение и безопасная
/// диагностика канала связи. Команды перемещения и Jog пока отсутствуют.
/// </summary>
public partial class MainWindow : Window
{
    private readonly IDeviceConfigurationStore _configurationStore;
    private readonly IDeviceRegistry _deviceRegistry;
    private readonly IControllerConnectionManager _connectionManager;
    private bool _operationInProgress;
    private ControllerSession? _activeSession;
    private DeviceId? _activeDeviceId;
    private ControllerType? _activeControllerType;

    public ObservableCollection<DeviceRow> Devices { get; } = [];
    public ObservableCollection<string> CommunicationLog { get; } = [];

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
        CommunicationLogList.ItemsSource = CommunicationLog;
        Loaded += async (_, _) => await RefreshDevicesAsync();
        Closed += (_, _) => DetachSession();
    }

    private async void AddDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_operationInProgress) return;

        try
        {
            // Сканирование COM-портов и создание окна тоже находятся
            // внутри try: ошибка на любом этапе будет показана пользователю.
            IReadOnlyList<string> ports = SerialPortScanner.GetAvailablePorts();
            var editor = new DeviceEditorWindow(ports: ports) { Owner = this };
            if (editor.ShowDialog() != true || editor.Configuration is null) return;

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
            MessageBox.Show(ex.ToString(), "Не удалось добавить станок",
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

        DeviceId id = new(selected.DeviceId);
        DeviceConfiguration? configuration = _configurationStore.Get(selected.DeviceId);
        if (configuration is null)
        {
            StatusText.Text = "Профиль станка не найден.";
            return;
        }

        await RunDeviceOperationAsync(
            $"Подключение {selected.DeviceId}...",
            () => _connectionManager.Connect(id),
            () =>
            {
                ControllerSession session = _connectionManager.GetSession(id)
                    ?? throw new InvalidOperationException("Сессия не создана после подключения.");
                AttachSession(id, configuration.Controller, session);
                AddLog($"[SYSTEM] Подключено: {configuration.Name} ({selected.Address}).");

                // Запрос '?' является только запросом состояния и не запускает движение.
                if (configuration.Controller == ControllerType.Esp32GCode)
                {
                    session.SendRealtime(RealtimeCommand.QueryStatus);
                    AddLog("[TX] ? (запрос состояния)");
                }
            });
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        DeviceRow? selected = DevicesGrid.SelectedItem as DeviceRow;
        if (selected is null || _operationInProgress)
        {
            StatusText.Text = "Выберите станок в списке.";
            return;
        }

        DeviceId id = new(selected.DeviceId);
        await RunDeviceOperationAsync(
            $"Отключение {selected.DeviceId}...",
            () => _connectionManager.Disconnect(id),
            () =>
            {
                if (_activeDeviceId == id) DetachSession();
                AddLog($"[SYSTEM] Отключено: {selected.Name}.");
            });
    }

    private void QueryStatus_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetActiveEsp32Session(out ControllerSession? session)) return;
        try
        {
            session!.SendRealtime(RealtimeCommand.QueryStatus);
            AddLog("[TX] ? (запрос состояния)");
        }
        catch (Exception ex) { ShowCommunicationError(ex); }
    }

    private void QueryPosition_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetActiveEsp32Session(out ControllerSession? session)) return;
        try
        {
            // M114 — запрос координат; перемещение не выполняет.
            session!.SendGCode("M114");
            AddLog("[TX] M114 (запрос координат)");
        }
        catch (Exception ex) { ShowCommunicationError(ex); }
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e)
    {
        CommunicationLog.Clear();
        StatusText.Text = "Журнал обмена очищен.";
    }

    private bool TryGetActiveEsp32Session(out ControllerSession? session)
    {
        session = _activeSession;
        if (session is null || session.State != ControllerSessionState.Connected)
        {
            StatusText.Text = "Сначала подключите контроллер.";
            return false;
        }
        if (_activeControllerType != ControllerType.Esp32GCode)
        {
            StatusText.Text = "Диагностические команды доступны только для профиля ESP32 G-code.";
            return false;
        }
        return true;
    }

    private void AttachSession(DeviceId id, ControllerType controllerType, ControllerSession session)
    {
        DetachSession();
        _activeDeviceId = id;
        _activeControllerType = controllerType;
        _activeSession = session;
        session.MessageReceived += OnControllerMessageReceived;
        session.CommunicationError += OnControllerCommunicationError;
        session.StateChanged += OnControllerSessionStateChanged;
        ControllerLinkText.Text = "Канал открыт; ожидается ответ контроллера";
        ControllerStateText.Text = "Неизвестно";
        CoordinatesText.Text = "X: —   Y: —   Z: —";
    }

    private void DetachSession()
    {
        if (_activeSession is not null)
        {
            _activeSession.MessageReceived -= OnControllerMessageReceived;
            _activeSession.CommunicationError -= OnControllerCommunicationError;
            _activeSession.StateChanged -= OnControllerSessionStateChanged;
        }
        _activeSession = null;
        _activeDeviceId = null;
        _activeControllerType = null;
        ControllerLinkText.Text = "Контроллер не выбран";
        ControllerStateText.Text = "—";
        CoordinatesText.Text = "X: —   Y: —   Z: —";
    }

    private void OnControllerMessageReceived(ControllerMessage message)
    {
        Dispatcher.InvokeAsync(() =>
        {
            AddLog($"[RX] {message.RawText}");
            if (message.Kind == ControllerMessageKind.Status && message.Status is not null)
            {
                ControllerStateText.Text = message.Status.State ?? "Статус получен";
                CoordinatesText.Text = $"X: {FormatCoordinate(message.Status.X)}   Y: {FormatCoordinate(message.Status.Y)}   Z: {FormatCoordinate(message.Status.Z)}";
                ControllerLinkText.Text = "Контроллер отвечает";
            }
            else if (message.Kind == ControllerMessageKind.Error)
            {
                ControllerLinkText.Text = "Контроллер сообщил об ошибке";
            }
            else if (message.Kind == ControllerMessageKind.Unknown)
            {
                ControllerLinkText.Text = "Ответ получен; формат пока не распознан";
            }
        });
    }

    private void OnControllerCommunicationError(Exception exception)
    {
        Dispatcher.InvokeAsync(() =>
        {
            AddLog($"[COMM ERROR] {exception.Message}");
            ControllerLinkText.Text = "Ошибка канала связи";
            StatusText.Text = $"Ошибка связи: {exception.Message}";
        });
    }

    private void OnControllerSessionStateChanged(ControllerSessionState state)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (state == ControllerSessionState.Faulted)
            {
                ControllerLinkText.Text = "Соединение потеряно";
                AddLog("[SYSTEM] Сессия перешла в Faulted.");
            }
            else if (state == ControllerSessionState.Disconnected)
            {
                ControllerLinkText.Text = "Отключено";
            }
        });
    }

    private void ShowCommunicationError(Exception exception)
    {
        AddLog($"[TX ERROR] {exception.Message}");
        StatusText.Text = $"Ошибка отправки: {exception.Message}";
        MessageBox.Show(exception.Message, "KB MASTER — ошибка связи",
            MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void AddLog(string line)
    {
        CommunicationLog.Add($"{DateTime.Now:HH:mm:ss.fff} {line}");
        while (CommunicationLog.Count > 500) CommunicationLog.RemoveAt(0);
        if (CommunicationLog.Count > 0) CommunicationLogList.ScrollIntoView(CommunicationLog[^1]);
    }

    private static string FormatCoordinate(double? value) =>
        value?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? "—";

    private async Task RunDeviceOperationAsync(string message, Action operation, Action? afterSuccess = null)
    {
        _operationInProgress = true;
        StatusText.Text = message;

        try
        {
            // Открытие COM-порта может занять время — не блокируем UI-поток.
            await Task.Run(operation);
            afterSuccess?.Invoke();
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
