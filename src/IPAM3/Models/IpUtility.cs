using System.Net;

namespace IPAM3.Models;

public static class IpUtility
{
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
            for (var i = networkUint; i <= broadcastUint; i++)
                yield return UintToIp(i);
        }
        else
        {
            for (var i = networkUint + 1; i < broadcastUint; i++)
                yield return UintToIp(i);
        }
    }

    public static bool IsInSubnet(string ipAddress, string cidr)
    {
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
