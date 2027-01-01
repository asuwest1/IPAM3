using System.Net;
using System.Net.Sockets;

namespace IPAM3.Models;

public static class IpUtility
{
    /// <summary>
    /// Largest block a VLAN may cover. The details page lists every address, so bigger
    /// blocks can exhaust the server's memory.
    /// </summary>
    public const int MinVlanPrefix = 12;

    /// <summary>True if the text is an IPv4 address followed by a prefix from 0 to 32.</summary>
    public static bool IsValidCidr(string? cidr)
    {
        var parts = cidr?.Split('/');
        return parts?.Length == 2
            && IPAddress.TryParse(parts[0], out var ip)
            && ip.AddressFamily == AddressFamily.InterNetwork
            && int.TryParse(parts[1], out var prefix)
            && prefix is >= 0 and <= 32;
    }

    /// <summary>Returns why the CIDR cannot be used for a VLAN, or null if it can.</summary>
    public static string? GetVlanCidrError(string? cidr)
    {
        if (!IsValidCidr(cidr))
            return "Invalid CIDR notation.";

        return int.Parse(cidr!.Split('/')[1]) < MinVlanPrefix
            ? $"CIDR prefix must be between /{MinVlanPrefix} and /32."
            : null;
    }

    public static int GetTotalUsableAddresses(string cidr)
    {
        if (string.IsNullOrEmpty(cidr) || !cidr.Contains('/'))
            return 0;

        var parts = cidr.Split('/');
        if (!int.TryParse(parts[1], out var prefix) || prefix < 0 || prefix > 32)
            return 0;

        if (prefix == 32) return 1;
        if (prefix == 31) return 2;

        return (int)Math.Pow(2, 32 - prefix) - 2;
    }

    public static IPAddress GetNetworkAddress(string cidr)
    {
        var parts = cidr.Split('/');
        var ip = IPAddress.Parse(parts[0]);
        var prefix = int.Parse(parts[1]);

        var ipBytes = ip.GetAddressBytes();
        var maskBytes = GetSubnetMaskBytes(prefix);

        var networkBytes = new byte[4];
        for (int i = 0; i < 4; i++)
            networkBytes[i] = (byte)(ipBytes[i] & maskBytes[i]);

        return new IPAddress(networkBytes);
    }

    public static IPAddress GetBroadcastAddress(string cidr)
    {
        var parts = cidr.Split('/');
        var prefix = int.Parse(parts[1]);

        var networkBytes = GetNetworkAddress(cidr).GetAddressBytes();
        var maskBytes = GetSubnetMaskBytes(prefix);

        var broadcastBytes = new byte[4];
        for (int i = 0; i < 4; i++)
            broadcastBytes[i] = (byte)(networkBytes[i] | ~maskBytes[i]);

        return new IPAddress(broadcastBytes);
    }

    public static IEnumerable<string> GetAllUsableAddresses(string cidr)
    {
        var parts = cidr.Split('/');
        var prefix = int.Parse(parts[1]);

        var networkUint = IpToUint(GetNetworkAddress(cidr));
        var broadcastUint = IpToUint(GetBroadcastAddress(cidr));

        if (prefix >= 31)
        {
            // Count with a long: a uint would wrap around at 255.255.255.255 and never finish.
            for (long i = networkUint; i <= broadcastUint; i++)
                yield return UintToIp((uint)i);
        }
        else
        {
            for (var i = networkUint + 1; i < broadcastUint; i++)
                yield return UintToIp(i);
        }
    }

    public static bool IsInSubnet(string ipAddress, string cidr)
    {
        // A VLAN saved with a bad CIDR must not break lookups for the others.
        if (!IsValidCidr(cidr))
            return false;

        var ip = IPAddress.Parse(ipAddress);
        var parts = cidr.Split('/');
        var prefix = int.Parse(parts[1]);
        var maskBytes = GetSubnetMaskBytes(prefix);
        var networkBytes = GetNetworkAddress(cidr).GetAddressBytes();
        var ipBytes = ip.GetAddressBytes();

        for (int i = 0; i < 4; i++)
        {
            if ((ipBytes[i] & maskBytes[i]) != networkBytes[i])
                return false;
        }
        return true;
    }

    private static byte[] GetSubnetMaskBytes(int prefix)
    {
        var mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
        return new[]
        {
            (byte)(mask >> 24),
            (byte)(mask >> 16),
            (byte)(mask >> 8),
            (byte)mask
        };
    }

    private static uint IpToUint(IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        return (uint)(bytes[0] << 24 | bytes[1] << 16 | bytes[2] << 8 | bytes[3]);
    }

    private static string UintToIp(uint ip)
    {
        return $"{ip >> 24}.{(ip >> 16) & 0xFF}.{(ip >> 8) & 0xFF}.{ip & 0xFF}";
    }
}
