using System.Globalization;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Hacek.Api.Infrastructure.Logging;

/// <summary>
/// Privacy-safe logging (root CLAUDE.md rules 5–6): logs carry no IPs, nicknames, session ids,
/// ConnectionIds, request paths (they contain room codes and tokens) or bodies.
/// - Configured in code, not from appsettings, so a config change can't switch on request logging.
/// - Microsoft.AspNetCore at Warning hides the per-request "Request starting GET /api/rooms/…" lines.
/// - No UseSerilogRequestLogging and no AddHttpLogging, on purpose.
/// - <see cref="PrivacyEnricher"/> drops the per-request properties ASP.NET puts in log scopes.
/// </summary>
public static class LoggingSetup
{
    private const string Template = "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}";

    public static IServiceCollection AddHacekLogging(this IServiceCollection services) =>
        services.AddSerilog(log => log
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .MinimumLevel.Override("System.Net.Http.HttpClient", LogEventLevel.Warning)
            .Enrich.With(new PrivacyEnricher())
            .WriteTo.Console(outputTemplate: Template, formatProvider: CultureInfo.InvariantCulture),
            preserveStaticLogger: true); // no global Log.Logger: test hosts run side by side
}

/// <summary>Removes scope properties that identify a request, connection or client.</summary>
internal sealed class PrivacyEnricher : ILogEventEnricher
{
    private static readonly string[] Forbidden =
    [
        "RequestId", "RequestPath", "ConnectionId", "TransportConnectionId", "HubConnectionId",
        "TraceId", "SpanId", "ParentId", "Scope", "RemoteIpAddress", "ClientIp", "UserAgent", "QueryString",
    ];

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        foreach (var name in Forbidden)
            logEvent.RemovePropertyIfPresent(name);
    }
}
