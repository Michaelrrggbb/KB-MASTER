using KB.Master.Communication.Serial;

// Создаём транспорт связи с контроллером.
using var cnc = new SerialTransport();

// Приём сообщений от ESP32.
cnc.DataReceived += data =>
{
    Console.Write(data);
};

// Обработка ошибок связи.
cnc.CommunicationError += error =>
{
    Console.WriteLine();
    Console.WriteLine($"[ОШИБКА СВЯЗИ] {error.Message}");
};

try
{
    Console.WriteLine("==================================");
    Console.WriteLine("       KB MASTER CNC TERMINAL");
    Console.WriteLine("==================================");

    Console.WriteLine("Подключение к COM3...");

    cnc.Open("COM3", 115200);

    Console.WriteLine("Контроллер подключён!");
    Console.WriteLine();
    Console.WriteLine("Команды:");
    Console.WriteLine("?       - состояние контроллера");
    Console.WriteLine("G90     - абсолютные координаты");
    Console.WriteLine("G91     - относительные координаты");
    Console.WriteLine("G21     - миллиметры");
    Console.WriteLine("G20     - дюймы");
    Console.WriteLine("M17     - включить драйверы");
    Console.WriteLine("M18     - выключить драйверы");
    Console.WriteLine("!       - аварийное прерывание движения");
    Console.WriteLine("~       - продолжить после паузы");
    Console.WriteLine("exit    - отключиться");
    Console.WriteLine();

    // Запрашиваем начальное состояние.
    cnc.SendCommand("?");

    // Основной цикл терминала.
    while (true)
    {
        Console.WriteLine();
        Console.Write("KB-MASTER> ");

        string? command = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(command))
        {
            continue;
        }

        command = command.Trim();

        if (command.Equals("exit", StringComparison.OrdinalIgnoreCase))
        {
            break;
        }

        try
        {
            // Символы реального времени отправляются
            // без перевода строки.
            if (command == "!" || command == "~")
            {
                cnc.SendRealtime(command[0]);
            }
            else
            {
                // Обычные команды отправляются с переводом строки.
                cnc.SendCommand(command);
            }

            Console.WriteLine("[ОТПРАВЛЕНО]");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ОШИБКА] {ex.Message}");
        }
    }
}
catch (Exception ex)
{
    Console.WriteLine($"Ошибка подключения: {ex.Message}");
}

Console.WriteLine("Соединение закрывается...");