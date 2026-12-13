using System.Net;
using System.Net.Sockets;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>Is an address one a public web server has? The SSRF guard of the metadata fetch refuses everything else: loopback, private, link-local, shared (CGNAT), multicast, reserved and the IPv6 equivalents, looking through IPv4-mapped forms.</summary>
public static class PublicAddress
{
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.None))
        {
            return false;
        }

        return address.AddressFamily switch
        {
            AddressFamily.InterNetwork => IsPublicV4(address.GetAddressBytes()),
            AddressFamily.InterNetworkV6 => IsPublicV6(address),
            _ => false,
        };
    }

    private static bool IsPublicV4(byte[] b) =>
        !(b[0] == 0
          || b[0] == 10
          || (b[0] == 100 && b[1] is >= 64 and <= 127)       // shared address space (CGNAT)
          || b[0] == 127
          || (b[0] == 169 && b[1] == 254)                    // link-local, includes the cloud metadata address
          || (b[0] == 172 && b[1] is >= 16 and <= 31)
          || (b[0] == 192 && b[1] == 0 && b[2] is 0 or 2)    // IETF protocol assignments, TEST-NET-1
          || (b[0] == 192 && b[1] == 168)
          || (b[0] == 198 && b[1] is 18 or 19)               // benchmarking
          || (b[0] == 198 && b[1] == 51 && b[2] == 100)      // TEST-NET-2
          || (b[0] == 203 && b[1] == 0 && b[2] == 113)       // TEST-NET-3
          || b[0] >= 224);                                   // multicast and reserved

    private static bool IsPublicV6(IPAddress address)
    {
        if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast || address.IsIPv6UniqueLocal || address.IsIPv6Teredo)
        {
            return false;
        }

        var b = address.GetAddressBytes();

        // NAT64 (64:ff9b::/96) and 6to4 (2002::/16) embed an IPv4 address: judge that one.
        if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b && b[4..12].All(x => x == 0))
        {
            return IsPublicV4(b[12..16]);
        }

        if (b[0] == 0x20 && b[1] == 0x02)
        {
            return IsPublicV4(b[2..6]);
        }

        // Documentation prefix 2001:db8::/32.
        return !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0d && b[3] == 0xb8);
    }
}
