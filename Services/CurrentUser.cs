using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace BulkUp.Services;

public sealed class CurrentUser(AuthenticationStateProvider authenticationStateProvider)
{
    public async Task<string> GetRequiredIdAsync()
    {
        var state = await authenticationStateProvider.GetAuthenticationStateAsync();
        return state.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("An authenticated user is required.");
    }
}
