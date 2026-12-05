using Hacek.Api.Features.Check;
using Hacek.Api.Infrastructure.Config;

namespace Hacek.Api.Tests.Check;

public class InventedAddressTests
{
    private const string Message = "Vyhrál jsi skin! Přihlas se na bloxy-free.zz/login do 10 minut.";

    [Fact]
    public void A_domain_the_model_made_up_drops_the_sentence()
    {
        var text = "Odkaz vede na cizí stránku. Ověř to na oficiální stránce bloxy.com. Zeptej se dospělého.";
        Assert.Equal("Odkaz vede na cizí stránku. Zeptej se dospělého.", SafetyFilter.Sanitize(text, "fallback", Message));
    }

    [Fact]
    public void A_domain_quoted_from_the_message_stays()
    {
        var text = "Adresa bloxy-free.zz není stránka hry.";
        Assert.Equal(text, SafetyFilter.Sanitize(text, "fallback", Message));
    }

    [Theory]
    [InlineData("Platí to i pro s.r.o. a firmy.")]
    [InlineData("Je to asi 1.5 minuty.")]
    [InlineData("Zavolej na 158.")]
    public void Ordinary_sentences_are_not_addresses(string sentence) =>
        Assert.False(SafetyFilter.InventsAddress(sentence, Message));

    [Fact]
    public void Streamed_answers_drop_invented_addresses()
    {
        var buffer = new SentenceBuffer(Message);
        var output = buffer.Push("Nepiš tam heslo. Podívej se na www.bloxy.com. ") + buffer.Flush();
        Assert.Equal("Nepiš tam heslo. ", output);
    }
}

public class DevOriginTests
{
    [Theory]
    [InlineData("http://localhost:5199", true, true)]
    [InlineData("http://127.0.0.1:5301", true, true)]
    [InlineData("http://[::1]:4000", true, true)]
    [InlineData("http://localhost:5199", false, false)]
    [InlineData("http://evil.example", true, false)]
    [InlineData("http://localhost.evil.example", true, false)]
    [InlineData("https://hacek.example", false, true)]
    public void Loopback_any_port_only_in_development(string origin, bool development, bool allowed)
    {
        var settings = new CorsSettings { Origins = "https://hacek.example" };
        Assert.Equal(allowed, settings.IsAllowed(origin, development));
    }
}
