using KB.Master.Communication.Serial;

namespace KB.Master.Tests;

/// <summary>
/// Проверки поиска и сортировки последовательных портов.
/// </summary>
public sealed class SerialPortScannerTests
{
    [Fact]
    public void SortPortNames_Should_Sort_ComPorts_Numerically()
    {
        // Arrange
        string[] ports =
        [
            "COM10",
            "COM2",
            "COM1",
            "COM7",
            "COM3"
        ];

        // Act
        IReadOnlyList<string> result =
            SerialPortScanner.SortPortNames(ports);

        // Assert
        Assert.Equal(
            new[]
            {
                "COM1",
                "COM2",
                "COM3",
                "COM7",
                "COM10"
            },
            result);
    }

    [Fact]
    public void SortPortNames_Should_Remove_Duplicates()
    {
        // Arrange
        string[] ports =
        [
            "COM3",
            "com3",
            "COM1"
        ];

        // Act
        IReadOnlyList<string> result =
            SerialPortScanner.SortPortNames(ports);

        // Assert
        Assert.Equal(
            new[]
            {
                "COM1",
                "COM3"
            },
            result);
    }

    [Fact]
    public void SortPortNames_Should_Put_NonComPorts_After_ComPorts()
    {
        // Arrange
        string[] ports =
        [
            "LPT1",
            "COM10",
            "COM2",
            "USB"
        ];

        // Act
        IReadOnlyList<string> result =
            SerialPortScanner.SortPortNames(ports);

        // Assert
        Assert.Equal(
            new[]
            {
                "COM2",
                "COM10",
                "LPT1",
                "USB"
            },
            result);
    }

    [Fact]
    public void SortPortNames_Should_Ignore_Empty_Values()
    {
        // Arrange
        string[] ports =
        [
            "COM3",
            "",
            " ",
            "COM1"
        ];

        // Act
        IReadOnlyList<string> result =
            SerialPortScanner.SortPortNames(ports);

        // Assert
        Assert.Equal(
            new[]
            {
                "COM1",
                "COM3"
            },
            result);
    }

    [Fact]
    public void SortPortNames_Should_Throw_When_Input_Is_Null()
    {
        // Act + Assert
        Assert.Throws<ArgumentNullException>(
            () => SerialPortScanner.SortPortNames(null!));
    }
}