using Erp.Infrastructure;
using Erp.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
var infrastructure = builder.Configuration.GetSection("Erp").Get<ErpInfrastructureOptions>() ?? new ErpInfrastructureOptions();
builder.Services.AddErpInfrastructure(infrastructure);
builder.Services.AddOptions<CellWorkerOptions>()
    .Bind(builder.Configuration.GetSection("Worker"))
    .Validate(options => options.TenantPageSize is >= 1 and <= 1000, "Worker:TenantPageSize phải từ 1 đến 1000.")
    .Validate(options => options.PollInterval >= TimeSpan.FromSeconds(1) && options.PollInterval <= TimeSpan.FromMinutes(5), "Worker:PollInterval phải từ 1 giây đến 5 phút.")
    .ValidateOnStart();
builder.Services.AddHostedService<CellWorker>();
await builder.Build().RunAsync().ConfigureAwait(false);
