// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Net;
using System.Net.Sockets;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static partial class MarkdownMedia
{
    private static readonly HttpClient PublicImages = new(
        new SocketsHttpHandler { UseProxy = false, ConnectCallback = ConnectPublicImageAsync });

    private static readonly IPNetwork GlobalV6 = IPNetwork.Parse("2000::/3");

    private static readonly IPNetwork[] NonPublic = Array.ConvertAll(
        new[]
        {
            "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "172.16.0.0/12", "192.0.0.0/24",
            "192.0.2.0/24", "192.88.99.0/24", "192.168.0.0/16", "198.18.0.0/15", "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/4",
            "240.0.0.0/4", "2001::/23", "2001:db8::/32", "2002::/16", "3fff::/20",
        }, IPNetwork.Parse);

    private static async ValueTask<Stream> ConnectPublicImageAsync(SocketsHttpConnectionContext context, CancellationToken token)
    {
        var endpoint = context.DnsEndPoint;
        if (!endpoint.Host.TrimEnd('.').Contains('.') && !IPAddress.TryParse(endpoint.Host, out _))
        {
            throw new HttpRequestException("A public image host is required.");
        }

        var addresses = await Dns.GetHostAddressesAsync(endpoint.Host, token).ConfigureAwait(false);
        var allowed = Array.FindAll(addresses, IsPublicImageAddress);
        if (allowed.Length == 0)
        {
            throw new HttpRequestException("A public image address is required.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(allowed, endpoint.Port, token).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    internal static bool IsPublicImageAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6 && !GlobalV6.Contains(address))
        {
            return false;
        }

        return !Array.Exists(NonPublic, network => network.Contains(address));
    }
}
