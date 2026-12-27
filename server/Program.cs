using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using BlogApi;
using Dapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Blog")
    ?? throw new InvalidOperationException("Missing connection string 'Blog'");

var secret = builder.Configuration["Jwt:Secret"];
if (string.IsNullOrEmpty(secret) && builder.Environment.IsDevelopment())
{
    // Development only: create a random secret once and keep it in a git-ignored file
    var path = Path.Combine(builder.Environment.ContentRootPath, ".jwtsecret");
    if (!File.Exists(path))
        File.WriteAllText(path, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    secret = File.ReadAllText(path).Trim();
}
if (secret is null || secret.Length < 32)
    throw new InvalidOperationException("Set Jwt:Secret (at least 32 characters)");

var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));

builder.Services.AddSingleton(new MySqlDataSource(connectionString));
builder.Services.AddSingleton<Images>();
builder.Services.AddSingleton(new Tokens(key, secure: !builder.Environment.IsDevelopment()));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            IssuerSigningKey = key,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuer = false,
            ValidateAudience = false,
        };
        options.Events = new JwtBearerEvents
        {
            // The token travels in an httpOnly cookie, not the Authorization header
            OnMessageReceived = context =>
            {
                context.Token = context.Request.Cookies[Tokens.Cookie];
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return context.Response.WriteAsJsonAsync(new { error = "Please log in" });
            },
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(new { error = "Too many attempts, try again later" }, token);
    };
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(15) }));
});

var app = builder.Build();

app.UseExceptionHandler(handler => handler.Run(context =>
    context.Response.WriteAsJsonAsync(new { error = "Something went wrong" })));
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapAuthEndpoints();
app.MapPostEndpoints();

await CreateTablesAsync(app);
app.Run();

// Creates the tables if needed, waiting for MySQL while it starts up
static async Task CreateTablesAsync(WebApplication app)
{
    var db = app.Services.GetRequiredService<MySqlDataSource>();
    var sql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "schema.sql"));

    for (var attempt = 1; ; attempt++)
    {
        try
        {
            await using var connection = await db.OpenConnectionAsync();
            await connection.ExecuteAsync(sql);

            // Adds the image column to a posts table made by an earlier version
            var hasImage = await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'posts' AND column_name = 'image_file'");
            if (hasImage == 0)
                await connection.ExecuteAsync("ALTER TABLE posts ADD COLUMN image_file VARCHAR(64) NULL");
            return;
        }
        catch (MySqlException ex) when (attempt < 15)
        {
            app.Logger.LogWarning("Waiting for MySQL: {Message}", ex.Message);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}
