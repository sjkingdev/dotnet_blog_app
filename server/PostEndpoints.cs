using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using Dapper;
using MySqlConnector;

namespace BlogApi;

public record VisibilityRequest(bool? IsPublished);
public record PostInput(string Title, string Body, bool IsPublished, IFormFile? Image, bool RemoveImage);

public class Post
{
    public int Id { get; set; }
    public int AuthorId { get; set; }
    public string Author { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public bool IsPublished { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    [JsonIgnore] public string? ImageFile { get; set; }
    // The file name in the query string stops the browser showing a replaced image
    public string? ImageUrl => ImageFile is null ? null : $"/api/posts/{Id}/image?v={ImageFile}";

    public bool CanBeSeenBy(int? userId) => IsPublished || AuthorId == userId;
}

public static class PostEndpoints
{
    private const string Select = """
        SELECT p.id AS Id, p.user_id AS AuthorId, u.name AS Author, p.title AS Title, p.body AS Body,
               p.is_published AS IsPublished, p.image_file AS ImageFile,
               CONVERT_TZ(p.created_at, @@session.time_zone, '+00:00') AS CreatedAt,
               CONVERT_TZ(p.updated_at, @@session.time_zone, '+00:00') AS UpdatedAt
        FROM posts p JOIN users u ON u.id = p.user_id
        """;

    public static void MapPostEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/posts");

        // Public list: published posts only
        group.MapGet("/", async (MySqlDataSource db) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var posts = await connection.QueryAsync<Post>($"{Select} WHERE p.is_published = TRUE ORDER BY p.created_at DESC, p.id DESC");
            return Results.Ok(new { posts });
        });

        // The logged-in user's posts, hidden ones included
        group.MapGet("/mine", async (ClaimsPrincipal user, MySqlDataSource db) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var posts = await connection.QueryAsync<Post>(
                $"{Select} WHERE p.user_id = @userId ORDER BY p.created_at DESC, p.id DESC", new { userId = user.Id() });
            return Results.Ok(new { posts });
        }).RequireAuthorization();

        group.MapGet("/{id:int}", async (int id, ClaimsPrincipal user, MySqlDataSource db) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var post = await Find(connection, id);
            // Hidden posts look like missing ones to everyone but the author
            if (post is null || !post.CanBeSeenBy(user.Id())) return NotFound();
            return Results.Ok(new { post });
        });

        // Served through the API so a hidden post's image stays private too
        group.MapGet("/{id:int}/image", async (int id, ClaimsPrincipal user, MySqlDataSource db, Images images, HttpResponse response) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var post = await Find(connection, id);
            if (post?.ImageFile is null || !post.CanBeSeenBy(user.Id())) return NotFound();
            response.Headers.CacheControl = "private, no-cache";
            response.Headers.XContentTypeOptions = "nosniff";
            return TypedResults.PhysicalFile(images.PathTo(post.ImageFile), Images.ContentType(post.ImageFile));
        });

        // Create and update take multipart/form-data so a file can be sent with the text
        group.MapPost("/", async (HttpRequest request, ClaimsPrincipal user, MySqlDataSource db, Images images) =>
        {
            var (input, problem) = await ReadInput(request);
            if (input is null) return problem!;

            var imageFile = input.Image is null ? null : await images.SaveAsync(input.Image);
            await using var connection = await db.OpenConnectionAsync();
            var id = await connection.ExecuteScalarAsync<int>(
                "INSERT INTO posts (user_id, title, body, is_published, image_file) VALUES (@userId, @title, @body, @isPublished, @imageFile); SELECT LAST_INSERT_ID();",
                new { userId = user.Id(), title = input.Title, body = input.Body, isPublished = input.IsPublished, imageFile });
            return Results.Json(new { post = await Find(connection, id) }, statusCode: 201);
        }).RequireAuthorization();

        group.MapPut("/{id:int}", async (int id, HttpRequest request, ClaimsPrincipal user, MySqlDataSource db, Images images) =>
        {
            var (input, problem) = await ReadInput(request);
            if (input is null) return problem!;

            await using var connection = await db.OpenConnectionAsync();
            var existing = await Find(connection, id);
            if (existing is null || existing.AuthorId != user.Id()) return NotFound();

            var imageFile = input.Image is not null ? await images.SaveAsync(input.Image)
                : input.RemoveImage ? null
                : existing.ImageFile;

            // updated_at is set first, while the columns still hold the old values.
            // It only moves when the content changes, not the visibility.
            await connection.ExecuteAsync(
                """
                UPDATE posts SET
                  updated_at = IF(CAST(title AS BINARY) <> CAST(@title AS BINARY)
                                  OR CAST(body AS BINARY) <> CAST(@body AS BINARY)
                                  OR NOT (image_file <=> @imageFile), CURRENT_TIMESTAMP, updated_at),
                  title = @title, body = @body, is_published = @isPublished, image_file = @imageFile
                WHERE id = @id AND user_id = @userId
                """,
                new { id, userId = user.Id(), title = input.Title, body = input.Body, isPublished = input.IsPublished, imageFile });

            if (imageFile != existing.ImageFile) images.Delete(existing.ImageFile);
            return Results.Ok(new { post = await Find(connection, id) });
        }).RequireAuthorization();

        group.MapPatch("/{id:int}/visibility", async (int id, VisibilityRequest input, ClaimsPrincipal user, MySqlDataSource db) =>
        {
            if (input.IsPublished is null) return Error("isPublished must be true or false");
            await using var connection = await db.OpenConnectionAsync();
            var rows = await connection.ExecuteAsync(
                "UPDATE posts SET is_published = @isPublished, updated_at = updated_at WHERE id = @id AND user_id = @userId",
                new { id, userId = user.Id(), isPublished = input.IsPublished });
            return rows == 0 ? NotFound() : Results.Ok(new { post = await Find(connection, id) });
        }).RequireAuthorization();

        group.MapDelete("/{id:int}", async (int id, ClaimsPrincipal user, MySqlDataSource db, Images images) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var post = await Find(connection, id);
            if (post is null || post.AuthorId != user.Id()) return NotFound();
            await connection.ExecuteAsync("DELETE FROM posts WHERE id = @id", new { id });
            images.Delete(post.ImageFile);
            return Results.NoContent();
        }).RequireAuthorization();
    }

    private static Task<Post?> Find(MySqlConnection connection, int id) =>
        connection.QuerySingleOrDefaultAsync<Post?>($"{Select} WHERE p.id = @id", new { id });

    private static async Task<(PostInput? Input, IResult? Problem)> ReadInput(HttpRequest request)
    {
        if (!request.HasFormContentType) return (null, Error("Expected form data"));
        var form = await request.ReadFormAsync();

        var title = form["title"].ToString().Trim();
        // Browsers send CRLF line breaks in form data
        var body = form["body"].ToString().ReplaceLineEndings("\n").Trim();
        var image = form.Files.GetFile("image");

        if (title.Length is 0 or > 150) return (null, Error("Title is required (max 150 characters)"));
        // TEXT columns hold 65,535 bytes
        if (body.Length == 0 || Encoding.UTF8.GetByteCount(body) > 65535) return (null, Error("Body is required (max about 64 KB)"));
        if (!bool.TryParse(form["isPublished"], out var isPublished)) return (null, Error("isPublished must be true or false"));
        if (image is not null && Images.Validate(image) is { } message) return (null, Error(message));

        return (new PostInput(title, body, isPublished, image, form["removeImage"] == "true"), null);
    }

    private static IResult Error(string message) => Results.BadRequest(new { error = message });

    private static IResult NotFound() => Results.NotFound(new { error = "Post not found" });
}
