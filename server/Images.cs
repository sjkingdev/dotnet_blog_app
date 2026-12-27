namespace BlogApi;

public class Images(IWebHostEnvironment env)
{
    private const long MaxBytes = 5 * 1024 * 1024;
    private readonly string _folder = Path.Combine(env.ContentRootPath, "uploads");

    public static string? Validate(IFormFile file) =>
        file.Length > MaxBytes ? "Image must be 5 MB or smaller"
        : Extension(file) is null ? "Image must be a JPG, PNG, GIF or WebP"
        : null;

    // Decides the type from the file's first bytes, not from the name the browser sent
    private static string? Extension(IFormFile file)
    {
        var header = new byte[12];
        using var stream = file.OpenReadStream();
        var read = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        ReadOnlySpan<byte> bytes = header.AsSpan(0, read);

        if (bytes.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })) return ".jpg";
        if (bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8)) return ".gif";
        if (read == 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }

    public async Task<string> SaveAsync(IFormFile file)
    {
        Directory.CreateDirectory(_folder);
        var name = $"{Guid.NewGuid():N}{Extension(file)}";
        await using var target = File.Create(Path.Combine(_folder, name));
        await file.CopyToAsync(target);
        return name;
    }

    public string PathTo(string name) => Path.Combine(_folder, name);

    public void Delete(string? name)
    {
        if (name is not null) File.Delete(PathTo(name));
    }

    public static string ContentType(string name) => Path.GetExtension(name) switch
    {
        ".jpg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        _ => "image/webp",
    };
}
