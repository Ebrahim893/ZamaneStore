using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace ZamaneStore.Infrastructure.Services;

// ── Interface ─────────────────────────────────────────────────────────────

public interface IImageService
{
    /// <summary>
    /// Validates, resizes, compresses, and saves an uploaded product image as WebP.
    /// Returns the relative URL path, e.g. <c>/uploads/products/abc123.webp</c>.
    /// Throws <see cref="InvalidOperationException"/> for unsupported formats.
    /// </summary>
    Task<string> SaveProductImageAsync(IFormFile file);

    /// <summary>
    /// Deletes an image file by its relative path. Silently ignores missing files.
    /// </summary>
    Task DeleteImageAsync(string relativePath);
}

// ── Implementation ────────────────────────────────────────────────────────

/// <summary>
/// Uses SixLabors.ImageSharp to compress and convert product images to WebP.
///
/// Strategy:
///   - Max dimension: 800 × 800 px (ResizeMode.Max — never upscales)
///   - Format: WebP at 75% quality (~60% smaller than JPEG at equivalent quality)
///   - Output: /wwwroot/uploads/products/{guid}.webp
///   - Server RAM impact: ImageSharp processes the stream then disposes — no
///     large heap objects are retained after the save completes.
/// </summary>
public class ImageService : IImageService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<ImageService> _logger;

    private const int MaxWidth = 800;
    private const int MaxHeight = 800;
    private const int WebpQuality = 75;
    private const long MaxFileSize = 10 * 1024 * 1024; // 10 MB upload limit

    private static readonly HashSet<string> _allowedMime = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/jpg", "image/png", "image/webp", "image/gif"
    };

    public ImageService(IWebHostEnvironment env, ILogger<ImageService> logger)
    {
        _env = env;
        _logger = logger;
    }

    // ─────────────────────────────────────────────────────────────────────
    public async Task<string> SaveProductImageAsync(IFormFile file)
    {
        // ── Guard clauses ─────────────────────────────────────────────────
        if (file is null || file.Length == 0)
            throw new ArgumentException("No file was provided or the file is empty.");

        if (file.Length > MaxFileSize)
            throw new InvalidOperationException(
                $"File size exceeds the maximum allowed size of {MaxFileSize / 1024 / 1024} MB.");

        if (!_allowedMime.Contains(file.ContentType))
            throw new InvalidOperationException(
                $"Unsupported image format '{file.ContentType}'. " +
                "Allowed: JPEG, PNG, WebP, GIF.");

        // ── Prepare output path ───────────────────────────────────────────
        var fileName = $"{Guid.NewGuid():N}.webp";
        var uploadDir = Path.Combine(_env.WebRootPath, "uploads", "products");

        // Directory.CreateDirectory is idempotent — safe to call every time
        Directory.CreateDirectory(uploadDir);

        var fullPath = Path.Combine(uploadDir, fileName);

        // ── Load → Resize → Encode → Save ────────────────────────────────
        await using var inputStream = file.OpenReadStream();
        using var image = await Image.LoadAsync(inputStream);

        // Only downscale — never upscale a small image
        if (image.Width > MaxWidth || image.Height > MaxHeight)
        {
            image.Mutate(ctx => ctx.Resize(new ResizeOptions
            {
                Size = new Size(MaxWidth, MaxHeight),
                Mode = ResizeMode.Max   // maintains aspect ratio, never upscales
            }));
        }

        var encoder = new WebpEncoder { Quality = WebpQuality };
        await image.SaveAsync(fullPath, encoder);

        var savedBytes = new FileInfo(fullPath).Length;
        _logger.LogInformation(
            "Product image saved | file: {FileName} | original: {OriginalKB} KB | saved: {SavedKB} KB",
            fileName,
            file.Length / 1024,
            savedBytes / 1024);

        return $"/uploads/products/{fileName}";
    }

    // ─────────────────────────────────────────────────────────────────────
    public Task DeleteImageAsync(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return Task.CompletedTask;

        try
        {
            // Sanitize — strip leading slash before combining with WebRootPath
            var fullPath = Path.Combine(
                _env.WebRootPath,
                relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
                _logger.LogInformation("Deleted image: {Path}", fullPath);
            }
        }
        catch (Exception ex)
        {
            // Non-critical — log and continue. A missing file is not fatal.
            _logger.LogWarning(ex, "Failed to delete image at path: {Path}", relativePath);
        }

        return Task.CompletedTask;
    }
}