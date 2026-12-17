using TakeGift.Services;

namespace TakeGift.Tests;

public class TokenGeneratorTests
{
    [Fact]
    public void Create_returns_40_lowercase_hex_characters()
    {
        var token = TokenGenerator.Create();

        Assert.Equal(40, token.Length);
        Assert.Matches("^[0-9a-f]{40}$", token);
    }

    [Fact]
    public void Create_does_not_repeat()
    {
        var tokens = Enumerable.Range(0, 1000).Select(_ => TokenGenerator.Create()).ToHashSet();

        Assert.Equal(1000, tokens.Count);
    }

    [Fact]
    public void CreatePair_returns_two_different_tokens()
    {
        var (publicToken, manageToken) = TokenGenerator.CreatePair();

        Assert.NotEqual(publicToken, manageToken);
        Assert.True(TokenGenerator.IsWellFormed(publicToken));
        Assert.True(TokenGenerator.IsWellFormed(manageToken));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    [InlineData("0123456789abcdef0123456789abcdef01234567x")]
    public void IsWellFormed_rejects_malformed_tokens(string? token)
    {
        Assert.False(TokenGenerator.IsWellFormed(token));
    }
}
