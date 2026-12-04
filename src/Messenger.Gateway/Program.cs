using Messenger.Shared.Auth;
using Messenger.Shared.Health;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMessengerJwt(builder.Configuration);
builder.Services.AddMessengerHealthChecks();
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var allowedOrigins = ReadAllowedOrigins(builder.Configuration);

// Открытый CORS — только для Development (LAN, Expo, iOS-эмулятор).
// В Production флаг игнорируется, работают только точные origin'ы из env.
var allowAllInDevelopment = builder.Environment.IsDevelopment()
    && builder.Configuration.GetValue<bool>("Cors:AllowAllInDevelopment");
var corsEnabled = allowAllInDevelopment || allowedOrigins.Length > 0;

builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
    {
        if (allowAllInDevelopment)
        {
            policy.SetIsOriginAllowed(_ => true);
        }
        else if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins);
        }

        policy
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .WithExposedHeaders("X-Correlation-Id");
    });
});

var app = builder.Build();

app.Logger.LogInformation(
    "CORS: {Origins}",
    allowAllInDevelopment
        ? "all origins (Development)"
        : allowedOrigins.Length > 0
            ? string.Join(", ", allowedOrigins)
            : "disabled");

if (corsEnabled)
{
    app.UseCors("frontend");
}

app.UseAuthentication();
app.UseAuthorization();

app.MapMessengerHealthChecks();
app.MapReverseProxy();
app.MapGet("/", () => Results.Ok(new { service = "gateway", status = "ok" }));

app.Run();

static string[] ReadAllowedOrigins(IConfiguration configuration)
{
    var section = configuration.GetSection("Cors:AllowedOrigins");

    string?[] values = section.GetChildren().Any()
        ? section.Get<string[]>() ?? []
        : new string?[] { section.Value };

    return values
        .Where(value => !string.IsNullOrWhiteSpace(value))
        .SelectMany(value => value!.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .Where(origin => !string.IsNullOrWhiteSpace(origin))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();
}
