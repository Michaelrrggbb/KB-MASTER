using Xunit;
using KB.Master.Core.Devices;
using KB.Master.Core.Identity;
using KB.Master.Devices;

namespace KB.Master.Tests;

public class DeviceRegistryTests
{
    [Fact]
    public void Register_NewDevice_ReturnsTrue()
    {
        // Arrange
        var registry = new DeviceRegistry();
        var device = new Device(
            new DeviceId("CNC-001"),
            "Первый станок"
        );

        // Act
        bool result = registry.Register(device);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void Register_DuplicateDevice_ReturnsFalse()
    {
        // Arrange
        var registry = new DeviceRegistry();
        var device = new Device(
            new DeviceId("CNC-001"),
            "Первый станок"
        );

        // Act
        registry.Register(device);
        bool result = registry.Register(device);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void Get_ExistingDevice_ReturnsDevice()
    {
        // Arrange
        var registry = new DeviceRegistry();
        var device = new Device(
            new DeviceId("CNC-001"),
            "Первый станок"
        );

        registry.Register(device);

        // Act
        var result = registry.Get(new DeviceId("CNC-001"));

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Первый станок", result.Name);
    }

    [Fact]
    public void Remove_ExistingDevice_ReturnsTrue()
    {
        // Arrange
        var registry = new DeviceRegistry();
        var device = new Device(
            new DeviceId("CNC-001"),
            "Первый станок"
        );

        registry.Register(device);

        // Act
        bool result = registry.Remove(new DeviceId("CNC-001"));

        // Assert
        Assert.True(result);
        Assert.Null(registry.Get(new DeviceId("CNC-001")));
    }
}
