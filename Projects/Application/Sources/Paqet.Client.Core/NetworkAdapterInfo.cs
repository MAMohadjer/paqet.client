using System.Net;
using System.Net.NetworkInformation;

namespace Paqet.Client.Core
{
    public class NetworkAdapterInfo
    {
        public Guid? InterfaceId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        public IPAddress Ipv4 { get; set; } = IPAddress.None;

        public IPAddress? Ipv6 { get; set; }

        public PhysicalAddress? GatewayPhysicalAddress { get; set; }
    }
}
