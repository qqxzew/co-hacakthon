namespace Hacek.Api.Infrastructure.Config;

// Options are plain classes, not records: a record's generated ToString would print secrets
// (ApiKey, Token, passwords in connection strings) if an options object were ever logged.
// Env var names: infra/.env.example (e.g. Llm__ApiKey → Llm:ApiKey).

public sealed class LlmOptions
{
    public const string Section = "Llm";
    public string BaseUrl { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string VisionModel { get; set; } = "";
    public string ChatModel { get; set; } = "";
    public string EmbeddingModel { get; set; } = "";
}

public sealed class EngineOptions
{
    public const string Section = "Engine";
    /// <summary>lean (default: the rule until enough past lessons, then LEAN) | rule | thompson | classBandit.</summary>
    public string Policy { get; set; } = "lean";
    /// <summary>LEAN decides only once its prior rests on at least this many past lessons (before that the rule
    /// scores higher in the simulator).</summary>
    public int LeanMinLessons { get; set; } = 20;
    /// <summary>Try the native Rust library first; falls back to the managed policy if it can't load.</summary>
    public bool Native { get; set; } = true;
}

public sealed class AdminOptions
{
    public const string Section = "Admin";
    /// <summary>Shared secret expected in X-Admin-Token. Known only to the SvelteKit server.</summary>
    public string Token { get; set; } = "";
}

public sealed class RedisOptions
{
    public const string Section = "Redis";
    /// <summary>StackExchange.Redis configuration string, e.g. "redis:6379".</summary>
    public string Connection { get; set; } = "";

    /// <summary>SignalR Redis backplane (Redis:Backplane): required with more than one api replica, so events reach
    /// connections on every replica. Off with one replica: hub events then never depend on Redis.</summary>
    public bool Backplane { get; set; }
}

public sealed class DatabaseOptions
{
    public const string Section = "Database";
    /// <summary>From ConnectionStrings:Content (env ConnectionStrings__Content).</summary>
    public string ConnectionString { get; set; } = "";
    /// <summary>Apply EF migrations at startup (Database:Migrate).</summary>
    public bool Migrate { get; set; }
}

public sealed class CorsSettings
{
    public const string Section = "Cors";
    /// <summary>Comma-separated browser origins allowed to call the API and open the hub.</summary>
    public string Origins { get; set; } = "";

    public string[] OriginList =>
        Origins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Listed origins always; in Development also any loopback origin on any port
    /// (http(s)://localhost, 127.0.0.1, [::1]), so dev servers on random ports can play.</summary>
    public bool IsAllowed(string? origin, bool development)
    {
        if (string.IsNullOrEmpty(origin))
            return false;
        if (OriginList.Contains(origin, StringComparer.OrdinalIgnoreCase))
            return true;
        return development && IsLoopback(origin);
    }

    public static bool IsLoopback(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && uri.AbsolutePath == "/" && string.IsNullOrEmpty(uri.Query)
        && (uri.IsLoopback || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase));
}
