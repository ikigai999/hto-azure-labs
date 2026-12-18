// Файл: Program.cs — точка входу ізольованого воркера Azure Functions
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .Build();

host.Run();
