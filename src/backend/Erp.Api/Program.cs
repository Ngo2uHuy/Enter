using Erp.Api;
using Erp.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var infrastructure = builder.Configuration.GetSection("Erp").Get<ErpInfrastructureOptions>() ?? new ErpInfrastructureOptions();
builder.Services.AddErpInfrastructure(infrastructure);
builder.Services.AddErpApi(builder.Configuration);

var app = builder.Build();
app.UseErpApi();
app.Run();
