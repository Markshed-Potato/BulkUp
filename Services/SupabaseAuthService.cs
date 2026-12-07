using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace BulkUp.Services;

public sealed record SupabaseAuthResult(
    string? UserId,
    string? Email,
    string? AccessToken,
    string? RefreshToken,
    int ExpiresIn,
    string? Error)
{
    public bool Succeeded =>
        UserId is not null &&
        AccessToken is not null &&
        RefreshToken is not null &&
        ExpiresIn > 0;
}

public sealed class SupabaseAuthService(IHttpClientFactory httpClientFactory, IConfiguration configuration)
{
    public Task<SupabaseAuthResult> SignUpAsync(string email, string password, CancellationToken cancellationToken) =>
        SendAsync("signup", new { email, password }, cancellationToken);

    public Task<SupabaseAuthResult> SignInAsync(string email, string password, CancellationToken cancellationToken) =>
        SendAsync("token?grant_type=password", new { email, password }, cancellationToken);

    public Task<SupabaseAuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken) =>
        SendAsync("token?grant_type=refresh_token", new { refresh_token = refreshToken }, cancellationToken);

    public async Task<string?> RevokeSessionAsync(string accessToken, CancellationToken cancellationToken)
    {
        var (url, apiKey) = GetConfiguration();
        if (url is null || apiKey is null)
            return "Supabase authentication is not configured for this deployment.";

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{url}/auth/v1/logout");
        request.Headers.Add("apikey", apiKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await httpClientFactory.CreateClient("SupabaseAuth")
            .SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
            return null;

        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        return ReadErrorMessage(content) ?? $"Supabase sign-out failed with status {(int)response.StatusCode}.";
    }

    private async Task<SupabaseAuthResult> SendAsync(string endpoint, object payload, CancellationToken cancellationToken)
    {
        var (url, apiKey) = GetConfiguration();
        if (url is null || apiKey is null)
            return new(null, null, null, null, 0, "Supabase authentication is not configured for this deployment.");

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{url}/auth/v1/{endpoint}");
        request.Headers.Add("apikey", apiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = JsonContent.Create(payload);

        using var response = await httpClientFactory.CreateClient("SupabaseAuth")
            .SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            return new(null, null, null, null, 0, ReadErrorMessage(content) ?? "Supabase could not authenticate this request.");

        var authResponse = JsonSerializer.Deserialize<AuthResponse>(content);
        if (authResponse?.User?.Id is null ||
            !Guid.TryParse(authResponse.User.Id, out _) ||
            string.IsNullOrWhiteSpace(authResponse.AccessToken) ||
            string.IsNullOrWhiteSpace(authResponse.RefreshToken) ||
            authResponse.ExpiresIn <= 0)
            return new(null, null, null, null, 0,
                "Supabase email confirmation is enabled. Disable Confirm email in Supabase Auth settings to use this setup.");

        return new(
            authResponse.User.Id,
            authResponse.User.Email,
            authResponse.AccessToken,
            authResponse.RefreshToken,
            authResponse.ExpiresIn,
            null);
    }

    private (string? Url, string? ApiKey) GetConfiguration()
    {
        var url = configuration["Supabase:Url"]?.TrimEnd('/');
        var apiKey = configuration["Supabase:AnonKey"];
        return string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(apiKey)
            ? (null, null)
            : (url, apiKey);
    }

    private static string? ReadErrorMessage(string content)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var name in new[] { "msg", "message", "error_description", "error" })
            {
                if (document.RootElement.TryGetProperty(name, out var value) &&
                    value.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(value.GetString()))
                    return value.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private sealed class AuthResponse
    {
        [JsonPropertyName("access_token")]
        public string? AccessToken { get; set; }

        [JsonPropertyName("user")]
        public AuthUser? User { get; set; }

        [JsonPropertyName("refresh_token")]
        public string? RefreshToken { get; set; }

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; set; }
    }

    private sealed class AuthUser
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("email")]
        public string? Email { get; set; }
    }
}
