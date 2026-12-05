// Owner: content.

namespace Hacek.Api.Infrastructure.Content;

/// <summary>Config section "Content".</summary>
public sealed class ContentOptions
{
    public const string Section = "Content";

    /// <summary>Path of the content/ seed folder. Empty → search upward from AppContext.BaseDirectory for a
    /// folder named "content" containing brands.json (repo checkout, tests); the image copies it to /app/content.</summary>
    public string Directory { get; set; } = "";

    /// <summary>Alias of <see cref="Directory"/>, used when Directory is empty: the api image sets
    /// Content__Path=/app/content and the RAG sources read Content:Path.</summary>
    public string Path { get; set; } = "";

    public int CacheSeconds { get; set; } = 60;

    /// <summary>DB read timeout before falling back to JSON.</summary>
    public int DbTimeoutMs { get; set; } = 2000;

    /// <summary>Insert missing seed items into Postgres at startup (never overwrites).</summary>
    public bool Seed { get; set; } = true;
}
