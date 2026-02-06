using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Paqet.Client.Core.Windows
{
    internal class MacAddressProvider : IMacAddressProvider
    {
        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        private static extern int SendARP(
            int destIp,
            int srcIp,
            byte[] macAddr,
            ref int physicalAddrLen);

        public PhysicalAddress? GetMacAddress(IPAddress ipAddress, string name)
        {
            byte[] macAddr = new byte[6];
            int macAddrLen = macAddr.Length;

            byte[] ipBytes = ipAddress.GetAddressBytes();
            int destIp = BitConverter.ToInt32(ipBytes, 0);

            int result = SendARP(destIp, 0, macAddr, ref macAddrLen);

            if (result != 0)
                return null;

            return new PhysicalAddress(macAddr.Take(macAddrLen).ToArray());
        }
    }
}
