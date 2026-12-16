using KB.Master.Core.Configuration;
using System.Windows;
using System.Windows.Controls;

namespace KB.Master.CncApp;

/// <summary>
/// Диалог создания и редактирования профиля станка.
/// Существующие параметры осей и кинематики сохраняются при редактировании.
/// </summary>
public sealed class DeviceEditorWindow : Window
{
    private readonly TextBox _id = new();
    private readonly TextBox _name = new();
    private readonly ComboBox _controller = new();
    private readonly ComboBox _transport = new();
    private readonly ComboBox _address = new();
    private readonly TextBox _baud = new();
    private readonly DeviceConfiguration? _original;

    public DeviceConfiguration? Configuration { get; private set; }

    public DeviceEditorWindow(
        DeviceConfiguration? existing = null,
        IReadOnlyList<string>? ports = null)
    {
        _original = existing;
        Title = existing is null ? "Добавить станок" : "Изменить профиль станка";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        MinWidth = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        Background = System.Windows.Media.Brushes.White;

        foreach (ControllerType item in Enum.GetValues<ControllerType>())
            _controller.Items.Add(item);
        foreach (CommunicationTransport item in Enum.GetValues<CommunicationTransport>())
            _transport.Items.Add(item);

        _address.IsEditable = true;
        _address.IsTextSearchEnabled = false;
        foreach (string port in ports ?? Array.Empty<string>())
            _address.Items.Add(port);

        _baud.Text = "115200";
        _id.IsReadOnly = existing is not null;
        if (existing is not null)
        {
            _id.Text = existing.DeviceId;
            _name.Text = existing.Name;
            _controller.SelectedItem = existing.Controller;
            _transport.SelectedItem = existing.Transport;
            _address.Text = existing.ConnectionAddress;
            _baud.Text = existing.BaudRate.ToString();
        }
        else
        {
            _controller.SelectedItem = ControllerType.Esp32GCode;
            _transport.SelectedItem = CommunicationTransport.Serial;
            _address.Text = ports?.FirstOrDefault() ?? "COM3";
        }

        _transport.SelectionChanged += (_, _) => UpdateTransportFields();

        var root = new DockPanel { Margin = new Thickness(22) };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0)
        };
        var cancel = new Button { Content = "Отмена", Padding = new Thickness(16, 8, 16, 8), Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
        var save = new Button { Content = "Сохранить", Padding = new Thickness(16, 8, 16, 8), IsDefault = true, MinWidth = 110 };
        save.Click += Save_Click;
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);

        var fields = new StackPanel();
        AddField(fields, "Идентификатор (например, KB-CNC-001)", _id);
        AddField(fields, "Название станка", _name);
        AddField(fields, "Тип контроллера", _controller);
        AddField(fields, "Интерфейс связи", _transport);
        AddField(fields, "COM-порт или IP-адрес", _address);
        AddField(fields, "Скорость COM-порта (бод)", _baud);
        root.Children.Add(fields);
        Content = root;

        UpdateTransportFields();
    }

    private static void AddField(Panel panel, string caption, Control control)
    {
        panel.Children.Add(new TextBlock
        {
            Text = caption,
            Margin = new Thickness(0, 8, 0, 4),
            Foreground = System.Windows.Media.Brushes.DimGray
        });
        control.Margin = new Thickness(0, 0, 0, 2);
        control.MinHeight = 30;
        panel.Children.Add(control);
    }

    private void UpdateTransportFields()
    {
        bool serial = _transport.SelectedItem is CommunicationTransport.Serial;
        _baud.IsEnabled = serial;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_controller.SelectedItem is not ControllerType controller)
                throw new ArgumentException("Выберите тип контроллера.");
            if (_transport.SelectedItem is not CommunicationTransport transport)
                throw new ArgumentException("Выберите интерфейс связи.");
            if (!int.TryParse(_baud.Text.Trim(), out int baud) || baud <= 0)
                throw new ArgumentException("Скорость должна быть положительным целым числом.");

            IReadOnlyList<AxisConfiguration> axes;
            KinematicsConfiguration kinematics;
            if (_original is not null)
            {
                axes = _original.Axes;
                kinematics = _original.Kinematics;
            }
            else
            {
                axes = new[]
                {
                    new AxisConfiguration("X", AxisMotionType.Linear),
                    new AxisConfiguration("Y", AxisMotionType.Linear),
                    new AxisConfiguration("Z", AxisMotionType.Linear)
                };
                kinematics = new KinematicsConfiguration(
                    KinematicsType.Cartesian, new[] { "X", "Y", "Z" });
            }

            Configuration = new DeviceConfiguration(
                _id.Text, _name.Text, controller, transport,
                _address.Text, baud, axes, kinematics);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Проверьте параметры профиля",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
