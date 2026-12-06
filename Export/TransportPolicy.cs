using System;
using System.Net;
using System.Net.Sockets;

namespace TownOfUsStatsExporter.Export;

/// <summary>
/// Decides where credentials may be sent.
/// </summary>
public static class TransportPolicy
{
    /// <summary>
    /// HTTPS anywhere; plain HTTP only for loopback and private (LAN) IP addresses, e.g. a test server.
    /// </summary>
    /// <param name="uri">The API URL.</param>
    /// <returns>True if credentials may be sent to this URL.</returns>
    public static bool IsAllowed(Uri uri)
    {
        if (uri.Scheme == Uri.UriSchemeHttps)
        {
            return true;
        }

        if (uri.Scheme != Uri.UriSchemeHttp)
        {
            return false;
        }

        if (uri.IsLoopback)
        {
            return true;
        }

        if (!IPAddress.TryParse(uri.Host.Trim('[', ']'), out var ip))
        {
            return false;
        }

        var b = ip.MapToIPv4().GetAddressBytes();
        return ip.AddressFamily == AddressFamily.InterNetworkV6 && !ip.IsIPv4MappedToIPv6
            ? ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal
            : b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
    }
}
