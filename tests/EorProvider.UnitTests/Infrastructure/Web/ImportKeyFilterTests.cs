using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class ImportKeyFilterTests
{
    [Fact]
    public void ProvidedKey_NoHeaders_ReturnsEmpty() =>
        ImportKeyFilter.ProvidedKey(Request()).ShouldBe(string.Empty);

    [Fact]
    public void ProvidedKey_ImportKeyHeader_ReturnsIt() =>
        ImportKeyFilter.ProvidedKey(Request(importKey: "secret")).ShouldBe("secret");

    [Theory]
    [InlineData("Bearer secret")]
    [InlineData("bearer secret")]
    [InlineData("BEARER secret")]
    [InlineData("Bearer   secret  ")]
    [InlineData("  Bearer secret")]
    [InlineData("Bearer\tsecret")]
    public void ProvidedKey_BearerAuthorization_ReturnsToken(string authorization) =>
        ImportKeyFilter.ProvidedKey(Request(authorization: authorization)).ShouldBe("secret");

    [Fact]
    public void ProvidedKey_BothHeaders_ImportKeyWins() =>
        ImportKeyFilter.ProvidedKey(Request(importKey: "from-header", authorization: "Bearer from-bearer")).ShouldBe("from-header");

    [Fact]
    public void ProvidedKey_EmptyImportKeyHeader_FallsBackToBearer() =>
        ImportKeyFilter.ProvidedKey(Request(importKey: "", authorization: "Bearer secret")).ShouldBe("secret");

    [Theory]
    [InlineData("Basic c2VjcmV0")]
    [InlineData("Bearer")]
    [InlineData("Bearer   ")]
    [InlineData("Bearersecret")]
    [InlineData("secret")]
    [InlineData("")]
    public void ProvidedKey_NotABearerToken_ReturnsEmpty(string authorization) =>
        ImportKeyFilter.ProvidedKey(Request(authorization: authorization)).ShouldBe(string.Empty);

    [Fact]
    public void ProvidedKey_TokenWithInnerSpace_KeepsItWhole() =>
        // The token is compared as-is with the configured key, so nothing after "Bearer " is dropped.
        ImportKeyFilter.ProvidedKey(Request(authorization: "Bearer two words")).ShouldBe("two words");

    private static HttpRequest Request(string? importKey = null, string? authorization = null)
    {
        var context = new DefaultHttpContext();
        if (importKey is not null)
        {
            context.Request.Headers[ImportKeyFilter.Header] = importKey;
        }

        if (authorization is not null)
        {
            context.Request.Headers.Authorization = authorization;
        }

        return context.Request;
    }
}
