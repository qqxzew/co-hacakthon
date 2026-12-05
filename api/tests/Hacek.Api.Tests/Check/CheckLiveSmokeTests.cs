using System.Text;
using System.Text.Json;
using Hacek.Api.Features.Check;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Vectors;
using Hacek.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace Hacek.Api.Tests.Check;

/// <summary>
/// Manual smoke test against the real hackathon LLM. Runs only with HACEK_LIVE_SMOKE=1 and Llm__ApiKey in the
/// process environment (load infra/.env into the shell; never into a file). Sends synthetic text only: the
/// provider logs every request. Costs a handful of calls; otherwise it returns immediately.
/// </summary>
public sealed class CheckLiveSmokeTests(ITestOutputHelper output)
{
    private sealed class LiveFactory : OfflineApiFactory
    {
        protected override IReadOnlyDictionary<string, string?> Overrides => new Dictionary<string, string?>
        {
            ["Llm:ApiKey"] = System.Environment.GetEnvironmentVariable("Llm__ApiKey"),
        };

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices((ctx, services) => services.AddHacekCheck(ctx.Configuration));
        }
    }

    [Fact]
    public async Task Live_check_and_ask_with_synthetic_text()
    {
        if (System.Environment.GetEnvironmentVariable("HACEK_LIVE_SMOKE") != "1" || string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("Llm__ApiKey")))
            return;

        await using var factory = new LiveFactory();
        using var client = factory.CreateClient();
        await factory.Services.GetRequiredService<RagIndexer>().FirstPass.WaitAsync(TimeSpan.FromMinutes(2));
        var index = factory.Services.GetRequiredService<InMemoryVectorIndex>();
        output.WriteLine($"index: {index.EmbeddedCount}/{index.Count} chunks embedded");

        const string text = "Dobrý den, mikinu jsem už zaplatila přes DPX, kurýr si ji zítra vyzvedne. Platbu přijmete tady: wearly-pay.zz/prijem-platby Pro přijetí peněz zadejte číslo karty a kód z SMS. Je potřeba to potvrdit do 30 minut.";
        using var form = new MultipartFormDataContent { { new StringContent(text, Encoding.UTF8), "text" } };
        var started = DateTime.UtcNow;
        var response = await client.PostAsync("/api/check", form);
        var body = await response.Content.ReadAsStringAsync();
        output.WriteLine($"check: {(int)response.StatusCode} in {(DateTime.UtcNow - started).TotalSeconds:F1} s");
        output.WriteLine(body);
        Assert.True(response.IsSuccessStatusCode);
        var result = JsonSerializer.Deserialize<CheckResult>(body, HacekJson.Options)!;
        Assert.Equal(CheckPrompts.Disclaimer, result.Disclaimer);

        var ask = new CheckAskRequest(result, [new CheckAskMessage(CheckAskRole.User, "Co mám dělat, když jsem tam už zadala číslo karty?")]);
        started = DateTime.UtcNow;
        var askResponse = await client.PostAsync("/api/check/ask",
            new StringContent(JsonSerializer.Serialize(ask, HacekJson.Options), Encoding.UTF8, "application/json"));
        var sse = await askResponse.Content.ReadAsStringAsync();
        output.WriteLine($"ask: {(int)askResponse.StatusCode} in {(DateTime.UtcNow - started).TotalSeconds:F1} s");
        output.WriteLine(sse);
        Assert.True(askResponse.IsSuccessStatusCode);
        Assert.Contains("\"done\":true", sse);
    }
}
