using System;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Paqet.Client.Core
{
    public class NetworkAdapterProvider
    {
        private static readonly IMacAddressProvider MacAddressProvider;

        static NetworkAdapterProvider()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                MacAddressProvider = new Windows.MacAddressProvider();
            else
                MacAddressProvider = new Linux.MacAddressProvider();
        }

        public IEnumerable<NetworkInterface> GetAvailableAdapter()
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n =>
                    n.OperationalStatus == OperationalStatus.Up &&
                    n.GetIPProperties().GatewayAddresses.Any() &&
                    n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .ToList();
        }

        public NetworkAdapterInfo GetNetworkAdapterInfo(NetworkInterface networkInterface)
        {
            var ipProp = networkInterface.GetIPProperties();
            var gateIp = ipProp.GatewayAddresses.SingleOrDefault(i => i.Address.AddressFamily == AddressFamily.InterNetwork)?.Address;
            PhysicalAddress? gatewayPhysicalAddress = null;
            if (gateIp != null)
                gatewayPhysicalAddress = MacAddressProvider.GetMacAddress(gateIp, networkInterface.Name);

            Guid.TryParse(networkInterface.Id, out var interfaceGuid);
            return new NetworkAdapterInfo
            {
                InterfaceId = interfaceGuid,
                Name = networkInterface.Name,
                Description = networkInterface.Description,
                Ipv4 = ipProp.UnicastAddresses.Single(i => i.Address.AddressFamily == AddressFamily.InterNetwork).Address,
                Ipv6 = ipProp.UnicastAddresses.SingleOrDefault(i => i.Address.AddressFamily == AddressFamily.InterNetworkV6)?.Address,
                GatewayPhysicalAddress = gatewayPhysicalAddress
            };
        }
    }
}
