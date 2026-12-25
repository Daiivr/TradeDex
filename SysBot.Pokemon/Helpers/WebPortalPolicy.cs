using System;
using System.Collections.Generic;
using System.Net;

namespace SysBot.Pokemon.Helpers;

/// <summary>Keep administrative HTTP routes separate from public trade routes.</summary>
public static class WebPortalPolicy
{
    public static bool IsAdminRoute(string path) =>
        path is "/" or "/BotControlPanel.js" or "/BotControlPanel.css" ||
        (path.StartsWith("/api/bot/", StringComparison.OrdinalIgnoreCase) &&
         !path.Equals("/api/bot/localization", StringComparison.OrdinalIgnoreCase));

    public static bool IsReadOnlyAdminRoute(string path) =>
        path is "/" or "/BotControlPanel.js" or "/BotControlPanel.css" or "/api/bot/instances" or
            "/api/bot/queue/status" or "/api/bot/update/check" or "/api/bot/update/idle-status" or
            "/api/bot/update/active" or "/api/bot/restart/status" or "/api/bot/restart/schedule" ||
        (path.StartsWith("/api/bot/instances/", StringComparison.Ordinal) && path.EndsWith("/bots", StringComparison.Ordinal));

    public static bool IsDirectLocalRequest(IPAddress? remote, Uri? requestUri, IEnumerable<string?> forwardedHeaders)
    {
        if (remote is null || !IPAddress.IsLoopback(remote) || requestUri is null || !requestUri.IsLoopback)
            return false;
        foreach (var header in forwardedHeaders)
            if (!string.IsNullOrWhiteSpace(header)) return false;
        return true;
    }

    public static bool IsSameOrigin(string? origin, Uri? requestUri, string? configuredCallback, bool directLocal)
    {
        // Local CLI callers have no Origin. Browser writes from other origins are rejected.
        if (string.IsNullOrWhiteSpace(origin)) return directLocal;
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var caller) ||
            caller.Scheme is not ("http" or "https") || caller.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(caller.Query) || !string.IsNullOrEmpty(caller.Fragment) ||
            !string.IsNullOrEmpty(caller.UserInfo))
            return false;
        if (requestUri is not null && caller.GetLeftPart(UriPartial.Authority).Equals(requestUri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
            return true;
        // A tunnel forwards the HTTPS public hostname to a local HTTP listener.
        return !directLocal && Uri.TryCreate(configuredCallback, UriKind.Absolute, out var callback) &&
            callback.Scheme == "https" &&
            caller.GetLeftPart(UriPartial.Authority).Equals(callback.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
    }
}
