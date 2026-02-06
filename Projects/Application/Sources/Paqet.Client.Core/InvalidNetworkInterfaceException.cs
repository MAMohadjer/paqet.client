using System;

namespace Paqet.Client.Core
{
    public class InvalidNetworkInterfaceException(string code, string message) : Exception(message)
    {
        public string Code { get; } = code;
    }
}
