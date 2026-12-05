using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hacek.Api.Features.Check;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Llm;
using Hacek.Api.Infrastructure.Vectors;
using Hacek.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Hacek.Api.Tests.Check;

public sealed class CheckEndpointTests : IClassFixture<CheckApiFactory>, IAsyncLifetime
{
    private readonly CheckApiFactory _factory;
    private const string ScamText = "Dobrý den, platbu přijmete tady: wearly-pay.zz/prijem Zadejte číslo karty a kód z SMS do 30 minut.";

    public CheckEndpointTests(CheckApiFactory factory)
    {
        _factory = factory;
        factory.Llm.Available = true;
        factory.Llm.ChatAnswers.Clear();
        factory.Llm.StreamFailAfter = null;
        factory.Llm.StreamDeltas = ["Řekni to dospělému. ", "Zavolej do banky."];
    }

    public Task InitializeAsync() => _factory.IndexedAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static MultipartFormDataContent Form(string? text = null, byte[]? image = null, string imageType = "image/png")
    {
        var form = new MultipartFormDataContent();
        if (text is not null)
            form.Add(new StringContent(text, Encoding.UTF8), "text");
        if (image is not null)
        {
            var file = new ByteArrayContent(image);
            file.Headers.ContentType = new MediaTypeHeaderValue(imageType);
            form.Add(file, "image", "shot.png");
        }
        return form;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [Fact]
    public async Task Indexer_fills_memory_index_without_database_and_skips_unapproved_articles()
    {
        var index = _factory.Services.GetRequiredService<InMemoryVectorIndex>();
        Assert.True(index.EmbeddedCount >= 2);
        Assert.Contains(CheckApiFactory.ArticleSlug, index.ArticleSlugs);
        Assert.DoesNotContain("draft-article", index.ArticleSlugs);
        Assert.False(_factory.Services.GetRequiredService<ChunkStore>().Active);
    }

    [Fact]
    public async Task Text_check_returns_contract_result_with_exact_quotes_and_filtered_safe_wording()
    {
        _factory.Llm.ChatAnswers.Enqueue(_ => """
            ```json
            {"findings": [
              {"quote": "zadejte číslo karty a kód z SMS", "trick": "codeRequest", "explanation": "Na přijetí peněz kód nepotřebuješ. Zbytek zprávy je bezpečný.", "howToVerify": "Zavolej do banky na číslo z její stránky.", "articleSlug": "kuryr-na-bazaru"},
              {"quote": "do 30 minut", "trick": "spěch", "explanation": "Časový tlak.", "howToVerify": "Nespěchej.", "articleSlug": "neexistuje"}
            ], "helpAlert": false}
            ```
            """);
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check", Form(ScamText));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<CheckResult>(body, HacekJson.Options)!;
        Assert.StartsWith("chk-", result.CheckId);
        Assert.False(result.NoneFound);
        Assert.False(result.HelpAlert);
        Assert.Equal("Odpovídá AI, může se mýlit.", result.Disclaimer);
        Assert.Equal(ScamText, result.ExtractedText);
        Assert.Equal(2, result.Findings.Count);
        Assert.Equal("Zadejte číslo karty a kód z SMS", result.Findings[0].Quote); // exact casing from the message
        Assert.Equal(CheckTrick.CodeRequest, result.Findings[0].Trick);
        Assert.Equal(CheckApiFactory.ArticleSlug, result.Findings[0].ArticleSlug);
        Assert.Equal(CheckTrick.Other, result.Findings[1].Trick);
        Assert.Null(result.Findings[1].ArticleSlug);
        Assert.DoesNotContain("bezpečn", body, StringComparison.OrdinalIgnoreCase);

        // RAG context reached the model; the user text only in the user turn.
        var analysis = _factory.Llm.ChatCalls.Last();
        Assert.Contains($"[{CheckApiFactory.ArticleSlug} | článek]", analysis.Messages[1].Parts[0].Text);
        Assert.True(analysis.JsonMode);
    }

    [Fact]
    public async Task Invalid_json_is_retried_once_then_succeeds()
    {
        _factory.Llm.ChatAnswers.Enqueue(_ => "To je podvod.");
        _factory.Llm.ChatAnswers.Enqueue(_ => """{"findings": [], "helpAlert": false}""");
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check", Form("Ahoj, trénink je v 17:00."));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await Json(response);
        Assert.True(json.GetProperty("noneFound").GetBoolean());
        Assert.Empty(json.GetProperty("findings").EnumerateArray());
    }

    [Fact]
    public async Task Invalid_json_twice_is_503_ai_unavailable()
    {
        _factory.Llm.ChatAnswers.Enqueue(_ => "nope");
        _factory.Llm.ChatAnswers.Enqueue(_ => "still nope");
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check", Form(ScamText));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("aiUnavailable", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Help_signals_raise_help_alert_even_if_the_model_misses_them()
    {
        _factory.Llm.ChatAnswers.Enqueue(_ => """{"findings": [], "helpAlert": false}""");
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check", Form("Pošli mi nahou fotku, jinak to zveřejním všem."));

        Assert.True((await Json(response)).GetProperty("helpAlert").GetBoolean());
    }

    [Fact]
    public async Task Image_is_transcribed_by_the_vision_model_as_a_data_url_without_exif()
    {
        _factory.Llm.ChatAnswers.Enqueue(_ => """{"text": "Váš balíček čeká: postabox.zz/doplatek", "ui": "SMS od PoštaBox"}""");
        _factory.Llm.ChatAnswers.Enqueue(_ => """{"findings": [{"quote": "postabox.zz/doplatek", "trick": "link", "explanation": "Cizí adresa.", "howToVerify": "Otevři appku napřímo.", "articleSlug": null}], "helpAlert": false}""");
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check", Form(image: ImageMetadataTests.JpegWithExif(), imageType: "image/jpeg"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await Json(response);
        Assert.Equal("Váš balíček čeká: postabox.zz/doplatek", json.GetProperty("extractedText").GetString());
        var vision = _factory.Llm.ChatCalls.Reverse().First(c => c.Model == LlmModelKind.Vision);
        var image = vision.Messages[1].Parts.Single(p => p.IsImage);
        Assert.Equal("image/jpeg", image.ImageMediaType);
        Assert.Equal(-1, image.Image.Span.IndexOf("Exif"u8));
    }

    [Fact]
    public async Task Image_without_text_is_400_not_none_found()
    {
        _factory.Llm.ChatAnswers.Enqueue(_ => """{"text": "", "ui": "fotka západu slunce"}""");
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check", Form(image: ImageMetadataTests.JpegWithExif(), imageType: "image/jpeg"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await Json(response);
        Assert.Equal("invalid", json.GetProperty("code").GetString());
        Assert.Equal("Na obrázku jsem nenašel text.", json.GetProperty("errors").GetProperty("image")[0].GetString());
    }

    [Fact]
    public async Task Unparseable_jpeg_is_415_and_never_sent_to_the_model()
    {
        var calls = _factory.Llm.ChatCalls.Count;
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check", Form(image: [0xFF, 0xD8, 0xFF, 0xE1, 0xFF, 0xFF, 0x00], imageType: "image/jpeg"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal(calls, _factory.Llm.ChatCalls.Count);
    }

    [Fact]
    public async Task Validation_and_media_errors_are_contract_problems()
    {
        using var client = _factory.CreateClient();

        var empty = await client.PostAsync("/api/check", Form());
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal("invalid", (await Json(empty)).GetProperty("code").GetString());

        var longText = await client.PostAsync("/api/check", Form(new string('a', CheckMessage.MaxTextChars + 1)));
        Assert.Equal(HttpStatusCode.BadRequest, longText.StatusCode);
        Assert.True((await Json(longText)).GetProperty("errors").TryGetProperty("text", out _));

        var gif = await client.PostAsync("/api/check", Form(image: "GIF89a-----"u8.ToArray(), imageType: "image/png"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, gif.StatusCode);
        Assert.Equal("unsupportedMedia", (await Json(gif)).GetProperty("code").GetString());

        var json = await client.PostAsync("/api/check", new StringContent("{\"text\":\"x\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, json.StatusCode);

        var big = new byte[CheckMessage.MaxImageBytes + 10];
        ImageMetadataTests.PngSignature.CopyTo(big, 0);
        var tooLarge = await client.PostAsync("/api/check", Form(image: big));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        Assert.Equal("tooLarge", (await Json(tooLarge)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Llm_down_is_503_ai_unavailable_without_calling_the_model()
    {
        _factory.Llm.Available = false;
        var calls = _factory.Llm.ChatCalls.Count;
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check", Form(ScamText));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var json = await Json(response);
        Assert.Equal("aiUnavailable", json.GetProperty("code").GetString());
        Assert.Equal("Kontrola je nedostupná", json.GetProperty("title").GetString());
        Assert.Equal(calls, _factory.Llm.ChatCalls.Count);
    }

    private static StringContent AskBody(string question = "Co když jsem už klikla na odkaz?")
    {
        var request = new CheckAskRequest(
            new CheckResult("chk-1", [], true, false, ScamText, CheckPrompts.Disclaimer),
            [new CheckAskMessage(CheckAskRole.User, question)]);
        return new StringContent(JsonSerializer.Serialize(request, HacekJson.Options), Encoding.UTF8, "application/json");
    }

    private static List<CheckAskChunk> ParseSse(string body) =>
        [.. body.Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(e => JsonSerializer.Deserialize<CheckAskChunk>(e["data: ".Length..], HacekJson.Options)!)];

    [Fact]
    public async Task Ask_streams_sse_chunks_and_ends_with_sources()
    {
        _factory.Llm.StreamDeltas = ["Řekni to hned ", "dospělému. Tahle stránka je bezpečná. ", "Nic nemaž."];
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check/ask", AskBody());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        var chunks = ParseSse(await response.Content.ReadAsStringAsync());
        var final = chunks[^1];
        Assert.True(final.Done);
        Assert.Null(final.Error);
        Assert.Contains(CheckApiFactory.ArticleSlug, final.Sources!);
        Assert.All(chunks[..^1], c => Assert.False(c.Done));
        var text = string.Concat(chunks.Select(c => c.Delta));
        Assert.Contains("Řekni to hned dospělému.", text);
        Assert.Contains("Nic nemaž.", text);
        Assert.DoesNotContain("bezpečn", text);
    }

    [Fact]
    public async Task Ask_unsure_answer_cites_no_sources()
    {
        _factory.Llm.StreamDeltas = ["To nevím jistě. ", "Ověř si to u dospělého."];
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check/ask", AskBody());

        var final = ParseSse(await response.Content.ReadAsStringAsync())[^1];
        Assert.True(final.Done);
        Assert.Empty(final.Sources!);
    }

    [Fact]
    public async Task Ask_mid_stream_failure_ends_with_error_chunk()
    {
        _factory.Llm.StreamFailAfter = 1;
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check/ask", AskBody());

        var chunks = ParseSse(await response.Content.ReadAsStringAsync());
        Assert.Equal(CheckAskError.AiUnavailable, chunks[^1].Error);
        Assert.True(chunks[^1].Done);
        Assert.Null(chunks[^1].Sources);
    }

    [Fact]
    public async Task Ask_failure_before_first_token_is_a_problem()
    {
        _factory.Llm.StreamFailAfter = 0;
        _factory.Llm.StreamFailRateLimited = true;
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check/ask", AskBody());
        _factory.Llm.StreamFailRateLimited = false;

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        var problem = await Json(response);
        Assert.Equal("rateLimited", problem.GetProperty("code").GetString());
        Assert.Equal(CheckProblems.UpstreamRetryAfterSeconds, problem.GetProperty("retryAfter").GetInt32());
        Assert.Equal(TimeSpan.FromSeconds(CheckProblems.UpstreamRetryAfterSeconds), response.Headers.RetryAfter?.Delta);
    }

    [Fact]
    public async Task Ask_validates_messages()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/check/ask", AskBody(new string('x', AskFollowUp.MaxContentChars + 1)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid", (await Json(response)).GetProperty("code").GetString());
    }
}

/// <summary>Before Program.cs wires the slice, the endpoints answer 503 instead of crashing.</summary>
public sealed class CheckUnwiredTests(OfflineApiFactory factory) : IClassFixture<OfflineApiFactory>
{
    [Fact]
    public async Task Check_without_slice_services_or_api_key_is_503()
    {
        using var client = factory.CreateClient();
        using var form = new MultipartFormDataContent { { new StringContent("Ahoj"), "text" } };

        var response = await client.PostAsync("/api/check", form);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("aiUnavailable", body.RootElement.GetProperty("code").GetString());
    }
}
