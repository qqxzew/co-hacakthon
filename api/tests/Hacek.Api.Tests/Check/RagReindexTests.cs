using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Llm;
using Hacek.Api.Infrastructure.Vectors;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Tests.Check;

public sealed class RagReindexTests
{
    private sealed class MutableSource : IRagDocumentSource
    {
        public List<RagDocument> Docs { get; } = [];
        public Task<IReadOnlyList<RagDocument>> LoadAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RagDocument>>([.. Docs]);
    }

    private sealed class CountingLlm : ILlmClient
    {
        public int Embedded;
        public bool IsAvailable => true;
        public string EmbeddingModel => "fake-embed";
        public Task<string> ChatAsync(LlmChatRequest request, CancellationToken ct) => Task.FromResult("");
        public IAsyncEnumerable<string> StreamChatAsync(LlmChatRequest request, CancellationToken ct) => AsyncEnumerable.Empty<string>();
        public Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken ct)
        {
            Interlocked.Add(ref Embedded, inputs.Count);
            return Task.FromResult<IReadOnlyList<float[]>>([.. inputs.Select(FakeLlm.Embed)]);
        }
    }

    [Fact]
    public async Task Content_change_reindexes_adding_new_and_dropping_withdrawn_articles_without_reembedding_unchanged()
    {
        var source = new MutableSource();
        source.Docs.Add(new RagDocument("stary-clanek", RagSourceKinds.Article, "Starý", "Kurýr na bazaru chce kód z SMS."));
        source.Docs.Add(new RagDocument("research", RagSourceKinds.Research, "Research", "Podvodníci tlačí na spěch."));
        var llm = new CountingLlm();
        var index = new InMemoryVectorIndex();
        var store = new ChunkStore(Options.Create(new DatabaseOptions()), NullLoggerFactory.Instance);
        var indexer = new RagIndexer(source, llm, store, index, Options.Create(new LlmRuntimeOptions()),
            new ServiceCollection().BuildServiceProvider(), TimeProvider.System, NullLogger<RagIndexer>.Instance);

        await indexer.StartAsync(CancellationToken.None);
        await indexer.FirstPass.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("stary-clanek", index.ArticleSlugs);
        Assert.Equal(2, llm.Embedded);

        // Admin approves a new article and withdraws the old one.
        source.Docs.RemoveAt(0);
        source.Docs.Add(new RagDocument("novy-clanek", RagSourceKinds.Article, "Nový", "Falešná výhra chce heslo."));
        IContentChangeObserver observer = indexer;
        observer.OnContentChanged();
        observer.OnContentChanged(); // debounced into one pass

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (indexer.Passes < 2 && DateTime.UtcNow < deadline)
            await Task.Delay(100);
        await indexer.StopAsync(CancellationToken.None);

        Assert.Equal(2, indexer.Passes);
        Assert.Equal(["novy-clanek"], index.ArticleSlugs);
        Assert.Equal(3, llm.Embedded); // research reused from the previous pass
    }
}
