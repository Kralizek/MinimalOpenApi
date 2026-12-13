using System.Security.Claims;

namespace MinimalOpenAPI.Samples.AuthenticatedUser;

/// <summary>The authenticated caller of the current request, as the application needs it.</summary>
public interface ICurrentUser
{
    /// <summary>The caller's stable identifier.</summary>
    string Id { get; }
}

/// <summary>
/// Reads the caller from <see cref="IHttpContextAccessor"/> each time it is asked, so it always sees the
/// principal of the request being executed rather than one captured when the service was constructed.
/// </summary>
public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string Id =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user
            && user.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
            ? id
            // Every endpoint requires an authenticated caller, so this means a missing authorization policy
            // or a call outside an HTTP request.
            : throw new InvalidOperationException("There is no authenticated user in the current request.");
}