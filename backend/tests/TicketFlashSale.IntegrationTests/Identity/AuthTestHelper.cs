using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using TicketFlashSale.API.Services;

namespace TicketFlashSale.IntegrationTests.Identity;

internal static class AuthTestHelper
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static (string Value, string RawHeader) ExtractRefreshCookie(HttpResponseMessage response)
    {
        response.Headers.TryGetValues("Set-Cookie", out var setCookies).Should().BeTrue();
        var cookieHeader = setCookies!.SingleOrDefault(h =>
            h.StartsWith($"{AuthCookieService.RefreshTokenCookieName}=", StringComparison.Ordinal));

        cookieHeader.Should().NotBeNull("response must set refresh token cookie");

        var firstSegment = cookieHeader!.Split(';', 2)[0];
        var rawEncodedValue = firstSegment[(AuthCookieService.RefreshTokenCookieName.Length + 1)..];
        var decodedValue = Uri.UnescapeDataString(rawEncodedValue);

        return (decodedValue, cookieHeader);
    }

    public static HttpRequestMessage CreateCookiePostRequest(
        string path,
        string refreshTokenValue,
        string? origin = "http://localhost:3000")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (!string.IsNullOrEmpty(origin))
        {
            request.Headers.Add("Origin", origin);
        }

        request.Headers.Add(
            "Cookie",
            $"{AuthCookieService.RefreshTokenCookieName}={Uri.EscapeDataString(refreshTokenValue)}");

        return request;
    }

    public static async Task<ProblemDetails> ReadProblemDetailsAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        return problem!;
    }

    public static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        var problem = await ReadProblemDetailsAsync(response);
        return problem.Extensions.TryGetValue("code", out var value) ? value?.ToString() : null;
    }

    public static async Task<HttpResponseMessage> GetWithBearerAsync(
        HttpClient client,
        string path,
        string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await client.SendAsync(request);
    }
}
