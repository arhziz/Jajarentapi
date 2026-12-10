using JajaRent.Api.Hosting;

var builder = WebApplication.CreateBuilder(
    args.Where(a => a is not ("--migrate" or "--seed" or "--grant-admin")).ToArray()
);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.WebHost.ConfigureKestrel(o =>
    o.Limits.MaxRequestBodySize = builder.Configuration.GetValue<long>(
        "Http:MaxRequestBodySize",
        1048576
    )
);

ApplicationConfiguration.Configure(builder);
PersistenceRegistration.Configure(builder);
IdentityRegistration.Configure(builder);
ApplicationRegistration.Configure(builder);
ProviderRegistration.Configure(builder);
ApiRegistration.Configure(builder);
HttpSecurityRegistration.Configure(builder);

var app = builder.Build();
if (await MaintenanceCommands.ExecuteAsync(app, args))
    return;
RequestPipeline.Configure(app);
app.Run();

public partial class Program;
