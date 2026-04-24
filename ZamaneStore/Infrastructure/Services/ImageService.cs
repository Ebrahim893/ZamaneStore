using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace ZamaneStore.Infrastructure.Services;

public interface IImageService
{
    /// <summary>Saves compressed WebP. Returns relative path like /uploads/products/abc123.webp</summary>
    Task<string> SaveProductImageAsync(IFormFile file);
    Task DeleteImageAsync(string relativePath);
}

public class ImageService : IImageService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<ImageService> _logger;

    // Constraints — chosen to balance quality vs. server storage/RAM
    private const int MaxWidth = 800;
    private const int MaxHeight = 800;
    private const int WebpQuality = 75;     // 75% quality saves ~60% file size vs JPEG

    public ImageService(IWebHostEnvironment env, ILogger<ImageService> logger)
    {
        _env = env;
        _logger = logger;
    }

    public async Task<string> SaveProductImageAsync(IFormFile file)
    {
        if (file is null || file.Length == 0)
            throw new ArgumentException("No file provided.");

        // Validate MIME type
        var allowed = new[] { "image/jpeg", "image/png", "image/webp", "image/gif" };
        if (!allowed.Contains(file.ContentType.ToLower()))
            throw new InvalidOperationException("Unsupported image format.");

        var fileName = $"{Guid.NewGuid():N}.webp";
        var uploadDir = Path.Combine(_env.WebRootPath, "uploads", "products");
        Directory.CreateDirectory(uploadDir);       // idempotent
        var fullPath = Path.Combine(uploadDir, fileName);

        await using var inputStream = file.OpenReadStream();
        using var image = await Image.LoadAsync(inputStream);

        // Resize if larger than max dimensions (preserves aspect ratio)
        if (image.Width > MaxWidth || image.Height > MaxHeight)
        {
            image.Mutate(x => x.Resize(new ResizeOptions
            {
                Size = new Size(MaxWidth, MaxHeight),
                Mode = ResizeMode.Max          // never upscale
            }));
        }

        var encoder = new WebpEncoder { Quality = WebpQuality };
        await image.SaveAsync(fullPath, encoder);

        _logger.LogInformation("Image saved: {Path} ({Bytes} bytes)", fullPath,
            new FileInfo(fullPath).Length);

        return $"/uploads/products/{fileName}";
    }

    public Task DeleteImageAsync(string relativePath)
    {
        try
        {
            var fullPath = Path.Combine(_env.WebRootPath, relativePath.TrimStart('/'));
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete image: {Path}", relativePath);
        }
        return Task.CompletedTask;
    }
}