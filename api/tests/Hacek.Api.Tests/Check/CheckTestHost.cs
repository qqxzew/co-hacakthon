using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Hacek.Api.Features.Check;
using Hacek.Api.Infrastructure.Llm;
using Hacek.Api.Infrastructure.Vectors;
using Hacek.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hacek.Api.Tests.Check;

/// <summary>Scriptable LLM: deterministic bag-of-words embeddings, queued chat answers, scripted streams.</summary>
public sealed class FakeLlm : ILlmClient
{
    public bool Available { get; set; } = true;
    public bool IsAvailable => Available;
    public string EmbeddingModel => "fake-embed";

    public ConcurrentQueue<Func<LlmChatRequest, string>> ChatAnswers { get; } = new();
    public ConcurrentQueue<LlmChatRequest> ChatCalls { get; } = new();
    public string[] StreamDeltas { get; set; } = ["Řekni to dospělému. ", "Zavolej do banky."];
    public int? StreamFailAfter { get; set; }
    public bool StreamFailRateLimited { get; set; }

    public Task<string> ChatAsync(LlmChatRequest request, CancellationToken ct)
    {
        ChatCalls.Enqueue(request);
        if (!Available)
            throw new LlmUnavailableException("down");
        return Task.FromResult(ChatAnswers.TryDequeue(out var answer) ? answer(request) : """{"findings": [], "helpAlert": false}""");
    }

    public async IAsyncEnumerable<string> StreamChatAsync(LlmChatRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        ChatCalls.Enqueue(request);
        await Task.Yield();
        for (var i = 0; i < StreamDeltas.Length; i++)
        {
            if (StreamFailAfter == i)
                throw new LlmUnavailableException("stream down", StreamFailRateLimited);
            yield return StreamDeltas[i];
        }
        if (StreamFailAfter == StreamDeltas.Length)
            throw new LlmUnavailableException("stream down", StreamFailRateLimited);
    }

    public Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken ct)
    {
        if (!Available)
            throw new LlmUnavailableException("down");
        return Task.FromResult<IReadOnlyList<float[]>>([.. inputs.Select(Embed)]);
    }

    public static float[] Embed(string text)
    {
        var v = new float[2560];
        foreach (var term in InMemoryVectorIndex.Terms(text))
            v[(int)((uint)term.GetHashCode(StringComparison.Ordinal) % 2560)] += 1;
        v[0] += 0.01f;
        return v;
    }
}

/// <summary>The API with the check slice registered (as Program.cs will after wiring) and a fake LLM.
/// Content comes from a temp dir with one article and a research file.</summary>
public class CheckApiFactory : OfflineApiFactory
{
    public FakeLlm Llm { get; } = new();
    public string ContentDir { get; }

    public const string ArticleSlug = "kuryr-na-bazaru";

    public CheckApiFactory()
    {
        ContentDir = Path.Combine(Path.GetTempPath(), "hacek-check-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(ContentDir, "articles"));
        File.WriteAllText(Path.Combine(ContentDir, "articles", $"{ArticleSlug}.json"), $$"""
            {
              "slug": "{{ArticleSlug}}", "approved": true, "world": "marketplace", "trick": "authority",
              "title": "Kurýr na bazaru", "lead": "Kupující pošle odkaz na přijetí platby a chce kartu a kód z SMS.",
              "whyItWorks": ["Vypadá to jako platba od kurýra."], "whatToDo": ["Kód z SMS nikomu nedávej."], "realCase": null
            }
            """);
        File.WriteAllText(Path.Combine(ContentDir, "articles", "draft.json"), """
            { "slug": "draft-article", "approved": false, "title": "Draft", "lead": "neschváleno" }
            """);
        File.WriteAllText(Path.Combine(ContentDir, "research.md"), "# Research\n\nZastav – Zavěs – Zkontroluj. Kód z SMS nikdy nesdílej.");
    }

    protected override IReadOnlyDictionary<string, string?> Overrides => new Dictionary<string, string?>
    {
        ["Content:Path"] = ContentDir,
        ["Check:RequestsPerMinute"] = "1000",
        ["Check:AskMinSourceScore"] = "0",
        ["Llm:BackoffBaseMs"] = "0",
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices((ctx, services) => services.AddHacekCheck(ctx.Configuration));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILlmClient>();
            services.AddSingleton<ILlmClient>(Llm);
        });
    }

    /// <summary>Waits until the background indexer has filled the in-memory index.</summary>
    public async Task IndexedAsync()
    {
        _ = CreateClient();
        await Services.GetRequiredService<RagIndexer>().FirstPass.WaitAsync(TimeSpan.FromSeconds(30));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(ContentDir, recursive: true); } catch (IOException) { }
    }
}
