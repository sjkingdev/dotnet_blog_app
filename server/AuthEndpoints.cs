using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using MySqlConnector;

namespace BlogApi;

public record RegisterRequest(string? Name, string? Email, string? Password);
public record LoginRequest(string? Email, string? Password);
public record UserDto(int Id, string Name, string Email);

public class UserRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
}

public static class AuthEndpoints
{
    private const string SelectUser = "SELECT id AS Id, name AS Name, email AS Email, password_hash AS PasswordHash FROM users";

    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapPost("/register", async (RegisterRequest input, MySqlDataSource db, Tokens tokens, HttpResponse response) =>
        {
            var name = input.Name?.Trim() ?? "";
            var email = input.Email?.Trim().ToLowerInvariant() ?? "";
            var password = input.Password ?? "";

            if (name.Length is 0 or > 80) return Error("Name is required (max 80 characters)");
            if (email.Length > 255 || !Regex.IsMatch(email, @"^\S+@\S+\.\S+$")) return Error("Enter a valid email");
            // bcrypt ignores everything after 72 bytes
            if (password.Length < 8 || Encoding.UTF8.GetByteCount(password) > 72) return Error("Password must be 8 to 72 characters");

            var hash = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);
            await using var connection = await db.OpenConnectionAsync();
            try
            {
                var id = await connection.ExecuteScalarAsync<int>(
                    "INSERT INTO users (name, email, password_hash) VALUES (@name, @email, @hash); SELECT LAST_INSERT_ID();",
                    new { name, email, hash });
                tokens.SignIn(response, id);
                return Results.Json(new { user = new UserDto(id, name, email) }, statusCode: 201);
            }
            catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
            {
                return Error("That email is already registered", 409);
            }
        }).RequireRateLimiting("auth");

        group.MapPost("/login", async (LoginRequest input, MySqlDataSource db, Tokens tokens, HttpResponse response) =>
        {
            var email = input.Email?.Trim().ToLowerInvariant() ?? "";
            await using var connection = await db.OpenConnectionAsync();
            var user = await connection.QuerySingleOrDefaultAsync<UserRow>($"{SelectUser} WHERE email = @email", new { email });

            if (user is null || !BCrypt.Net.BCrypt.Verify(input.Password ?? "", user.PasswordHash))
                return Error("Wrong email or password", 401);

            tokens.SignIn(response, user.Id);
            return Results.Ok(new { user = new UserDto(user.Id, user.Name, user.Email) });
        }).RequireRateLimiting("auth");

        group.MapPost("/logout", (Tokens tokens, HttpResponse response) =>
        {
            tokens.SignOut(response);
            return Results.NoContent();
        });

        group.MapGet("/me", async (ClaimsPrincipal principal, MySqlDataSource db) =>
        {
            UserRow? user = null;
            if (principal.Id() is int id)
            {
                await using var connection = await db.OpenConnectionAsync();
                user = await connection.QuerySingleOrDefaultAsync<UserRow>($"{SelectUser} WHERE id = @id", new { id });
            }
            return Results.Ok(new { user = user is null ? null : new UserDto(user.Id, user.Name, user.Email) });
        });
    }

    private static IResult Error(string message, int status = 400) =>
        Results.Json(new { error = message }, statusCode: status);
}
