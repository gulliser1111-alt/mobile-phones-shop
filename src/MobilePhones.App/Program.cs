using MobilePhones.App;
using MobilePhones.App.Cli;
using MobilePhones.App.Data;

// Точка входа ИС «Мобильные телефоны».
//   dotnet run            — интерактивный консольный интерфейс
//   dotnet run -- demo    — приемочный сценарий (демонстрация работоспособности)

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args.Length > 0 && args[0] == "demo")
{
    Demo.Run();
    return;
}

var dbPath = Path.Combine(AppContext.BaseDirectory, "mobilephones.db");
var firstRun = !File.Exists(dbPath);
using var conn = Database.Connect(dbPath);
if (firstRun)
{
    Database.Seed(conn);
    Console.WriteLine($"Создана база данных {dbPath} с тестовыми данными.");
}
new ConsoleApp(conn).Run();
