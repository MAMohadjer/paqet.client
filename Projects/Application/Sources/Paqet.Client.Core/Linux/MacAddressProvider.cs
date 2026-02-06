using System;
using System.Net;
using System.Net.NetworkInformation;

namespace Paqet.Client.Core.Linux
{
    internal class MacAddressProvider : IMacAddressProvider
    {
        public PhysicalAddress? GetMacAddress(IPAddress ipAddress, string name)
        {
            const string arpFile = "/proc/net/arp";

            if (!File.Exists(arpFile))
                return null;

            var lines = File.ReadAllLines(arpFile).Skip(1); // skip header

            var gatewayIp = ipAddress.ToString();

            foreach (var line in lines)
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 6)
                    continue;

                string ip = parts[0];
                string mac = parts[3];
                string iface = parts[5];

                if (ip ==  gatewayIp && iface == name)
                {
                    return PhysicalAddress.Parse(mac);
                }
            }

            return  null;
        }
    }
}
