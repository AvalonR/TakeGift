using System.Security.Cryptography;

namespace TakeGift.Services;

/// <summary>Creates the unguessable tokens used in list links and the visitor cookie.</summary>
public static class TokenGenerator
{
    /// <summary>20 random bytes, 40 lowercase hex characters.</summary>
    public const int TokenLength = 40;

    public static string Create() =>
        Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(TokenLength / 2));

    /// <summary>A public and a manage token that are never equal.</summary>
    public static (string PublicToken, string ManageToken) CreatePair()
    {
        var publicToken = Create();
        string manageToken;
        do
        {
            manageToken = Create();
        } while (manageToken == publicToken);

        return (publicToken, manageToken);
    }

    /// <summary>True when the value has the shape of a token, so bad links can 404 without a query.</summary>
    public static bool IsWellFormed(string? token) =>
        token is { Length: TokenLength } && token.All(Uri.IsHexDigit);
}
