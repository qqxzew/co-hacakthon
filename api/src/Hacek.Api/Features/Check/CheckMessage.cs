using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Llm;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace Hacek.Api.Features.Check;

/// <summary>
/// POST /api/check (multipart: <c>image</c> PNG/JPEG ≤ 5 MB and/or <c>text</c> ≤ 4000 chars) → CheckResult.
/// The rate token and concurrency slot are taken BEFORE the body is read, so parallel uploads can't pile up
/// in memory. The whole form is buffered in memory only (never a temp file: MemoryBufferThreshold covers the
/// body limit). The image is checked by magic bytes and stripped of EXIF/XMP/text metadata
/// (<see cref="ImageMetadata"/>; an image that doesn't parse is rejected with 415), then sent base64 to the
/// vision model. Our byte[] copies are zeroed afterwards; the transient base64/JSON strings built for the
/// provider call can't be zeroed and are left to the GC. Peak per image call ≈ 40 MB, bounded by
/// Check:MaxConcurrent. No body, text or image is ever logged or stored (root CLAUDE.md rules 6, 8).
/// </summary>
public sealed class CheckMessage : IEndpoint
{
    public const long MaxImageBytes = 5 * 1024 * 1024;
    /// <summary>Body limit for this endpoint only (image + text + multipart overhead); the default is 64 KB.</summary>
    public const long MaxBodyBytes = 6 * 1024 * 1024;
    public const int MaxTextChars = 4000;

    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/api/check", Handle)
            .WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes))
            .DisableAntiforgery();

    public static async Task<IResult> Handle(HttpContext context, CancellationToken ct)
    {
        var request = context.Request;
        // The metadata above covers routing-aware servers; set the feature too so the limit holds everywhere.
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
            size.MaxRequestBodySize = MaxBodyBytes;
        if (request.ContentLength > MaxBodyBytes)
            return CheckProblems.TooLarge();
        if (!request.HasFormContentType)
            return CheckProblems.UnsupportedMedia();

        var analyzer = context.RequestServices.GetService<CheckAnalyzer>();
        var llm = context.RequestServices.GetService<ILlmClient>();
        var limiter = context.RequestServices.GetService<CheckLimiter>();
        if (analyzer is null || llm is null || limiter is null || !llm.IsAvailableFor(LlmCircuitKind.Chat))
            return CheckProblems.AiUnavailable();

        // Limits first: the body (up to 6 MB) is read only by a request that holds a slot.
        using var slot = await limiter.TryAcquireAsync(ct);
        if (!slot.Acquired)
            return CheckProblems.RateLimited(slot.RetryAfterSeconds);

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(new FormOptions
            {
                // Keep every section in memory: above this threshold FormFeature would spill to a temp file.
                MemoryBufferThreshold = (int)MaxBodyBytes + 1,
                BufferBodyLengthLimit = MaxBodyBytes,
                MultipartBodyLengthLimit = MaxBodyBytes,
                ValueLengthLimit = MaxTextChars * 4 + 1024,
                ValueCountLimit = 16,
                MultipartHeadersLengthLimit = 16 * 1024,
            }, ct);
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return CheckProblems.TooLarge();
        }
        catch (InvalidDataException ex) when (ex.Message.Contains("value length", StringComparison.OrdinalIgnoreCase))
        {
            return CheckProblems.Invalid("text", $"Text může mít nejvýš {MaxTextChars} znaků.");
        }
        catch (InvalidDataException ex)
        {
            // Multipart limits exceeded (also for chunked bodies without Content-Length) or malformed multipart.
            return request.ContentLength is > MaxImageBytes || IsLimitExceeded(ex)
                ? CheckProblems.TooLarge()
                : CheckProblems.Invalid("image", "Neplatná data formuláře.");
        }

        var text = form.TryGetValue("text", out var t) ? t.ToString() : null;
        if (string.IsNullOrWhiteSpace(text))
            text = null;
        if (text is { Length: > MaxTextChars })
            return CheckProblems.Invalid("text", $"Text může mít nejvýš {MaxTextChars} znaků.");

        var file = form.Files.GetFile("image");
        if (file is null && text is null)
            return CheckProblems.Invalid("image", "Pošli obrázek nebo text zprávy.");
        if (file is { Length: > MaxImageBytes })
            return CheckProblems.TooLarge();
        if (file is { Length: 0 })
            return CheckProblems.Invalid("image", "Obrázek je prázdný.");
        if (file is not null && !llm.IsAvailableFor(LlmCircuitKind.Vision))
            return CheckProblems.AiUnavailable();

        byte[]? bytes = null;
        try
        {
            CheckImage? image = null;
            if (file is not null)
            {
                bytes = new byte[file.Length];
                await using (var stream = file.OpenReadStream())
                    await stream.ReadExactlyAsync(bytes, ct);
                if (Sniff(bytes) is not { } mediaType)
                    return CheckProblems.UnsupportedMedia();
                var stripped = ImageMetadata.Strip(bytes, mediaType);
                if (stripped is null)
                    return CheckProblems.UnsupportedMedia(); // unparseable: never forward possible metadata
                if (!ReferenceEquals(stripped, bytes))
                {
                    Array.Clear(bytes);
                    bytes = stripped;
                }
                image = new CheckImage(bytes, mediaType);
            }

            try
            {
                return TypedResults.Ok(await analyzer.AnalyzeAsync(text, image, ct));
            }
            catch (UnreadableImageException)
            {
                return CheckProblems.Invalid("image", "Na obrázku jsem nenašel text.");
            }
            catch (LlmUnavailableException ex)
            {
                return CheckProblems.FromLlm(ex);
            }
        }
        finally
        {
            if (bytes is not null)
                Array.Clear(bytes);
        }
    }

    /// <summary>FormFeature/MultipartReader report exceeded limits as InvalidDataException with a "limit" message.</summary>
    private static bool IsLimitExceeded(InvalidDataException ex) =>
        ex.Message.Contains("limit", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("exceeded", StringComparison.OrdinalIgnoreCase);

    /// <summary>PNG or JPEG by magic bytes (the declared content type is ignored).</summary>
    public static string? Sniff(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 8 && b[..8].SequenceEqual((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            return "image/png";
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)
            return "image/jpeg";
        return null;
    }
}
