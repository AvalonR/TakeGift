using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TakeGift.Tests;

/// <summary>A browser-like client: keeps cookies, sends antiforgery tokens, does not follow redirects.</summary>
public sealed partial class WebClient(TakeGiftFactory factory)
{
    private readonly HttpClient _http = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    public Task<HttpResponseMessage> GetAsync(string url) => _http.GetAsync(url);

    public async Task<string> GetHtmlAsync(string url)
    {
        var response = await _http.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// Loads <paramref name="pageUrl"/> for its antiforgery token, then posts the form.
    /// A page without forms (e.g. every item already claimed) falls back to the home page's token,
    /// like a visitor whose page went stale.
    /// </summary>
    public async Task<HttpResponseMessage> PostFormAsync(string pageUrl, string postUrl,
        IDictionary<string, string> fields, bool htmx = false)
    {
        var token = AntiforgeryToken().Match(await GetHtmlAsync(pageUrl)).Groups[1].Value;
        if (string.IsNullOrEmpty(token))
        {
            token = AntiforgeryToken().Match(await GetHtmlAsync("/")).Groups[1].Value;
        }

        Assert.False(string.IsNullOrEmpty(token), "page has no antiforgery token");

        return await PostFormWithTokenAsync(postUrl, fields, token, htmx);
    }

    /// <summary>Posts a form with a caller-supplied token, e.g. to simulate a stale or tampered page.</summary>
    public async Task<HttpResponseMessage> PostFormWithTokenAsync(string postUrl, IDictionary<string, string> fields,
        string token, bool htmx = false)
    {
        var form = new Dictionary<string, string>(fields) { ["__RequestVerificationToken"] = token };
        using var request = new HttpRequestMessage(HttpMethod.Post, postUrl) { Content = new FormUrlEncodedContent(form) };
        if (htmx)
        {
            request.Headers.Add("HX-Request", "true");
        }

        return await _http.SendAsync(request);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
