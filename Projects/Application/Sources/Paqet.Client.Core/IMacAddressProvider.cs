using System;
using System.Net;
using System.Net.NetworkInformation;

namespace Paqet.Client.Core
{
    internal interface IMacAddressProvider
    {
        PhysicalAddress? GetMacAddress(IPAddress ipAddress, string name);
    }
}
