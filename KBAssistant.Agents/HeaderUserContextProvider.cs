using KBAssistant.Core;
using KBAssistant.Core.Models;
using KBAssistant.Core.Search;

using Microsoft.Extensions.Options;

namespace KBAssistant.Agents;

/// <summary>PoC identity: groups come from the X-KB-Groups header, falling back to configured defaults. Replace with real Entra claims in production.</summary>
public sealed class HeaderUserContextProvider(IHttpContextAccessor accessor, IOptions<KbOptions> options) : IUserContextProvider
{
    public const string GroupsHeader = "X-KB-Groups";
    public const string UserHeader = "X-KB-User";

    public UserContext Current
    {
        get
        {
            var headers = accessor.HttpContext?.Request.Headers;
            var groups = headers?[GroupsHeader].ToString();
            var user = headers?[UserHeader].ToString();

            return new UserContext(
                string.IsNullOrWhiteSpace(user) ? options.Value.DefaultUserId : user,
                Split(string.IsNullOrWhiteSpace(groups) ? options.Value.DefaultGroups : groups));
        }
    }

    private static string[] Split(string value) =>
        value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
