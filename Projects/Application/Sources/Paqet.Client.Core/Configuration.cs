using System;

namespace Paqet.Client.Core
{
    public class Configuration
    {
        public string? Interface { get; set; }

        public string? RemoteIp { get; set; }

        public int? RemotePort { get; set; }

        public int? ProxyPort { get; set; }

        public bool? ShareProxy { get; set; }

        public string? EncryptionKey { get; set; }
    }
}
