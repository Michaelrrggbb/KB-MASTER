using KB.Master.Core.Configuration;
using KB.Master.Server.Storage;
using System.Text.Json;

namespace KB.Master.Tests.Storage;

public sealed class JsonDeviceConfigurationStoreTests
{
    [Fact]
    public void Get_Should_Read_Legacy_Json_Without_SchemaVersion()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        try
        {
            Directory.CreateDirectory(directory);

            string json = """
        {
          "DeviceId": "KB-LEGACY-001",
          "Name": "Старый станок",
          "Controller": 1,
          "Transport": 0,
          "ConnectionAddress": "COM5",
          "BaudRate": 115200,
          "Axes": [
            {
              "Name": "X",
              "MotionType": 0,
              "MinimumPosition": null,
              "MaximumPosition": null,
              "StepsPerUnit": null,
              "MaximumVelocity": null,
              "MaximumAcceleration": null
            }
          ],
          "Kinematics": {
            "Type": 0,
            "AxisNames": ["X"]
          }
        }
        """;

            string file = Path.Combine(
                directory,
                "KB-LEGACY-001.json");

            File.WriteAllText(file, json);

            var store = new JsonDeviceConfigurationStore(directory);

            DeviceConfiguration? loaded =
                store.Get("KB-LEGACY-001");

            Assert.NotNull(loaded);
            Assert.Equal("KB-LEGACY-001", loaded.DeviceId);
            Assert.Equal("Старый станок", loaded.Name);
            Assert.Single(loaded.Axes);
            Assert.Equal(KinematicsType.Cartesian, loaded.Kinematics.Type);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
    [Fact]
    public void Add_Should_Write_Versioned_Json_Document()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        try
        {
            var store = new JsonDeviceConfigurationStore(directory);

            var configuration = new DeviceConfiguration(
                "KB-CNC-002",
                "Тестовый станок",
                ControllerType.Esp32GCode,
                CommunicationTransport.Serial,
                "COM4",
                115200,
                [
                    new AxisConfiguration("X"),
                new AxisConfiguration("Y"),
                new AxisConfiguration("Z")
                ],
                new KinematicsConfiguration(
                    KinematicsType.Cartesian,
                    ["X", "Y", "Z"]));

            Assert.True(store.Add(configuration));

            string file = Path.Combine(directory, "KB-CNC-002.json");

            using JsonDocument document =
                JsonDocument.Parse(File.ReadAllText(file));

            JsonElement root = document.RootElement;

            Assert.Equal(
                1,
                root.GetProperty("SchemaVersion").GetInt32());

            Assert.True(root.TryGetProperty("Configuration", out _));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
    [Fact]
    public void Add_And_Get_Should_Preserve_DeviceConfiguration()
    {
        // Создаём временную папку для тестового хранилища.
        string directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        try
        {
            var store = new JsonDeviceConfigurationStore(directory);

            // Создаём конфигурацию трёхкоординатного станка.
            var configuration = new DeviceConfiguration(
                deviceId: "KB-CNC-001",
                name: "Тестовый станок",
                controller: ControllerType.Esp32GCode,
                transport: CommunicationTransport.Serial,
                connectionAddress: "COM3",
                baudRate: 115200,
                axes:
                [
                    new AxisConfiguration(
                        "X",
                        AxisMotionType.Linear,
                        minimumPosition: 0,
                        maximumPosition: 100,
                        stepsPerUnit: 80),

                    new AxisConfiguration(
                        "Y",
                        AxisMotionType.Linear,
                        stepsPerUnit: 80),

                    new AxisConfiguration(
                        "Z",
                        AxisMotionType.Linear,
                        stepsPerUnit: 80)
                ],
                kinematics: new KinematicsConfiguration(
                    KinematicsType.Cartesian,
                    ["X", "Y", "Z"]));

            // Сохраняем конфигурацию.
            bool added = store.Add(configuration);

            Assert.True(added);

            // Загружаем конфигурацию из JSON.
            DeviceConfiguration? loaded =
                store.Get("KB-CNC-001");

            Assert.NotNull(loaded);

            // Проверяем основные параметры.
            Assert.Equal("KB-CNC-001", loaded.DeviceId);
            Assert.Equal("Тестовый станок", loaded.Name);
            Assert.Equal(ControllerType.Esp32GCode, loaded.Controller);
            Assert.Equal(CommunicationTransport.Serial, loaded.Transport);
            Assert.Equal("COM3", loaded.ConnectionAddress);
            Assert.Equal(115200, loaded.BaudRate);

            // Проверяем физические оси.
            Assert.Equal(3, loaded.Axes.Count);
            Assert.Equal("X", loaded.Axes[0].Name);
            Assert.Equal(80, loaded.Axes[0].StepsPerUnit);

            // Проверяем кинематику.
            Assert.Equal(
                KinematicsType.Cartesian,
                loaded.Kinematics.Type);

            Assert.Equal(
                new[] { "X", "Y", "Z" },
                loaded.Kinematics.AxisNames);
        }
        finally
        {
            // Удаляем временные файлы после завершения теста.
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Add_Should_Reject_Duplicate_DeviceId()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        try
        {
            var store = new JsonDeviceConfigurationStore(directory);

            var configuration = new DeviceConfiguration(
                "KB-CNC-001",
                "Тестовый станок",
                ControllerType.Esp32GCode,
                CommunicationTransport.Serial,
                "COM3",
                115200,
                [
                    new AxisConfiguration("X")
                ],
                new KinematicsConfiguration(
                    KinematicsType.Cartesian,
                    ["X"]));

            Assert.True(store.Add(configuration));

            // Повторное добавление того же ID должно завершиться отказом.
            Assert.False(store.Add(configuration));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
    [Fact]
    public void GetAll_Should_Skip_Invalid_Json_And_Load_Valid_Configurations()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        try
        {
            var store = new JsonDeviceConfigurationStore(directory);

            // Создаём два исправных профиля.
            var firstConfiguration = new DeviceConfiguration(
                "KB-CNC-101",
                "Первый станок",
                ControllerType.Esp32GCode,
                CommunicationTransport.Serial,
                "COM3",
                115200,
                [new AxisConfiguration("X")],
                new KinematicsConfiguration(
                    KinematicsType.Cartesian,
                    ["X"]));

            var secondConfiguration = new DeviceConfiguration(
                "KB-CNC-102",
                "Второй станок",
                ControllerType.Esp32GCode,
                CommunicationTransport.Serial,
                "COM4",
                115200,
                [new AxisConfiguration("X")],
                new KinematicsConfiguration(
                    KinematicsType.Cartesian,
                    ["X"]));

            Assert.True(store.Add(firstConfiguration));
            Assert.True(store.Add(secondConfiguration));

            // Создаём повреждённый JSON-файл.
            string invalidFile = Path.Combine(
                directory,
                "KB-CNC-INVALID.json");

            File.WriteAllText(invalidFile, "{ invalid json }");

            // Загружаем все конфигурации.
            IReadOnlyCollection<DeviceConfiguration> configurations =
                store.GetAll();

            // Повреждённый файл не должен мешать загрузке остальных.
            Assert.Equal(2, configurations.Count);

            Assert.Contains(
                configurations,
                configuration => configuration.DeviceId == "KB-CNC-101");

            Assert.Contains(
                configurations,
                configuration => configuration.DeviceId == "KB-CNC-102");
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
