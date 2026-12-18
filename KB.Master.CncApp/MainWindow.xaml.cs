using KB.Master.Core.Configuration;
using KB.Master.Core.Devices;
using KB.Master.Core.Identity;
using KB.Master.Server.Controllers;
using KB.Master.Communication.Serial;
using KB.Master.Protocol.Commands;
using KB.Master.Protocol.Messages;
using System.Collections.ObjectModel;
using System.Windows;
using Microsoft.Win32;
using System.Globalization;
using System.Windows.Controls;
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
    private long _receivedMessageCount;
    private DateTimeOffset? _lastReceivedAt;
    private ControllerStatus? _latestStatus;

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

    /// <summary>Отправляет только диагностические запросы, не команды движения.</summary>
    private void QueryAll_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetActiveEsp32Session(out ControllerSession? session)) return;
        try
        {
            session!.SendRealtime(RealtimeCommand.QueryStatus);
            AddLog("[TX] ? (запрос состояния)");
            session.SendGCode("M114");
            AddLog("[TX] M114 (запрос координат)");
            StatusText.Text = "Отправлены запросы состояния и координат.";
        }
        catch (Exception ex) { ShowCommunicationError(ex); }
    }

    private void ExportLog_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Сохранить журнал обмена KB MASTER",
            Filter = "Текстовый файл (*.txt)|*.txt|Все файлы (*.*)|*.*",
            FileName = $"KB_MASTER_communication_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            System.IO.File.WriteAllLines(dialog.FileName, CommunicationLog);
            StatusText.Text = $"Журнал сохранён: {dialog.FileName}";
        }
        catch (Exception ex) { ShowCommunicationError(ex); }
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

    /// <summary>
    /// Отправляет одну вручную введённую G-code команду.
    /// Потоковые программы и автоматическая очередь в этом обновлении не запускаются.
    /// </summary>
    private void SendGCode_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetActiveEsp32Session(out ControllerSession? session)) return;

        string command = GCodeInput.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(command))
        {
            StatusText.Text = "Введите одну команду G-code.";
            GCodeInput.Focus();
            return;
        }

        // Форматтер контроллера дополнительно проверит ASCII, длину и управляющие символы.
        if (command.Contains('\r') || command.Contains('\n'))
        {
            StatusText.Text = "Разрешена только одна команда в строке.";
            return;
        }

        if (GCodeCommandSafety.MayMoveMachine(command))
        {
            MessageBoxResult confirmation = MessageBox.Show(
                $"Команда может вызвать движение станка:\n\n{command}\n\nУбедитесь, что рабочая зона свободна, заготовка закреплена, а аварийная остановка доступна. Отправить команду?",
                "Подтверждение команды движения",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (confirmation != MessageBoxResult.Yes)
            {
                AddLog($"[CANCELLED] {command}");
                return;
            }
        }

        try
        {
            session!.SendGCode(command);
            AddLog($"[TX GCODE] {command}");
            StatusText.Text = "Команда отправлена. Ожидается ответ контроллера.";
            GCodeInput.Clear();
            GCodeInput.Focus();
        }
        catch (Exception ex)
        {
            ShowCommunicationError(ex);
        }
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
        _receivedMessageCount = 0;
        _lastReceivedAt = null;
        _latestStatus = null;
        DiagnosticsText.Text = "RX: 0 | Последний ответ: —";
        TelemetryText.Text = "Ожидание данных контроллера";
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
        _latestStatus = null;
        TelemetryText.Text = "Ожидание данных контроллера";
        DiagnosticsText.Text = "RX: 0 | Последний ответ: —";
        ControllerLinkText.Text = "Контроллер не выбран";
        ControllerStateText.Text = "—";
        CoordinatesText.Text = "X: —   Y: —   Z: —";
    }

    private void OnControllerMessageReceived(ControllerMessage message)
    {
        Dispatcher.InvokeAsync(() =>
        {
            AddLog($"[RX] {message.RawText}");
            _receivedMessageCount++;
            _lastReceivedAt = DateTimeOffset.Now;
            DiagnosticsText.Text = $"RX: {_receivedMessageCount} | Последний ответ: {_lastReceivedAt:HH:mm:ss.fff} | Тип: {message.Kind}";
            if (message.Kind == ControllerMessageKind.Status && message.Status is not null)
            {
                _latestStatus = message.Status;
                ControllerStateText.Text = message.Status.State ?? "Статус получен";
                CoordinatesText.Text = $"X: {FormatCoordinate(message.Status.X)}   Y: {FormatCoordinate(message.Status.Y)}   Z: {FormatCoordinate(message.Status.Z)}";
                string extras = string.Join(" | ", new[]
                {
                    message.Status.Mode is null ? null : $"Режим: {message.Status.Mode}",
                    message.Status.Units is null ? null : $"Единицы: {message.Status.Units}",
                    message.Status.Drivers is null ? null : $"Драйверы: {message.Status.Drivers}",
                    message.Status.Feed.HasValue ? $"Подача: {message.Status.Feed.Value.ToString("0.###", CultureInfo.InvariantCulture)}" : null
                }.Where(value => value is not null));
                TelemetryText.Text = string.IsNullOrEmpty(extras) ? "Получен пакет координат/состояния." : extras;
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
            {
                var saved = _configurationStore.GetAll()
                    .OrderBy(c => c.DeviceId)
                    .Select(CreateRow)
                    .ToList();

                var knownPorts = saved
                    .Select(r => r.Address)
                    .Where(a => !string.IsNullOrWhiteSpace(a))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var port in SerialPortScanner.GetAvailablePorts())
                {
                    if (knownPorts.Contains(port)) continue;
                    saved.Add(new DeviceRow(
                        $"PORT:{port}",
                        $"COM-порт {port} (не настроен)",
                        "-",
                        port,
                        "Not configured",
                        false));
                }

                return saved.ToArray();
            });

            Devices.Clear();
            foreach (var row in rows) Devices.Add(row);

            int connected = rows.Count(r => r.IsConnected);
            TotalDevicesText.Text = rows.Length.ToString();
            ConnectedDevicesText.Text = connected.ToString();
            DisconnectedDevicesText.Text = (rows.Length - connected).ToString();

            if (rows.Length == 0)
                StatusText.Text = "Станков не найдено. Нажмите «Добавить станок».";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Не удалось обновить список: {ex.Message}";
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
    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string tag) return;

        // Подсветка активного пункта.
        foreach (Button nav in FindNavButtons())
        {
            bool active = ReferenceEquals(nav, button);
            nav.Background = active
                ? (System.Windows.Media.Brush)FindResource("KbBlue")
                : System.Windows.Media.Brushes.Transparent;
            nav.Foreground = active
                ? System.Windows.Media.Brushes.White
                : (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom("#B7C7D6")!;
            nav.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }

        if (tag == "Overview")
        {
            ViewOverview.Visibility = Visibility.Visible;
            ViewPlaceholder.Visibility = Visibility.Collapsed;
            return;
        }

        ViewOverview.Visibility = Visibility.Collapsed;
        ViewPlaceholder.Visibility = Visibility.Visible;
        PlaceholderTitle.Text = tag switch
        {
            "Jobs" => "Задания ЧПУ",
            "Programs" => "Программы",
            "Events" => "Журнал событий",
            "Settings" => "Настройки",
            _ => tag
        };
    }

    private IEnumerable<Button> FindNavButtons()
    {
        // Кнопки лежат в левой панели; ищем по тегам.
        foreach (string tag in new[] { "Overview", "Jobs", "Programs", "Events", "Settings" })
        {
            if (FindName("Nav" + tag) is Button b) yield return b;
        }
        // Для остальных кнопок без x:Name — ищем по дереву.
        foreach (var b in FindVisualChildren<Button>(this))
        {
            if (b.Tag is string s && new[] { "Overview", "Jobs", "Programs", "Events", "Settings" }.Contains(s))
                yield return b;
        }
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T t) yield return t;
            foreach (var sub in FindVisualChildren<T>(child)) yield return sub;
        }
    }

    public sealed record DeviceRow(
        string DeviceId,
        string Name,
        string Controller,
        string Address,
        string ConnectionState,
        bool IsConnected);
}
