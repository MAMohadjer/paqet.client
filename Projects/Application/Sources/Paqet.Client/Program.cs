
using System.Net;
using System.Net.NetworkInformation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Paqet.Client;
using Paqet.Client.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;


#if RELEASE
if (!Environment.IsPrivilegedProcess)
{
    Console.WriteLine("Permission denied.");
    return;
}
#endif
var configuration = TryGetConfiguration();
if (configuration == null)
    return;

var networkInterface = TryGetNetworkInterface(configuration);
if (networkInterface == null)
    return;

Console.WriteLine($"Selected Network Interface is {networkInterface.Description}");
var remoteIpAddress = GetRemoteIpAddress(configuration);
var remotePort = GetRemotePort(configuration);
var proxyPort = GetProxyPort(configuration);
var shareProxy = GetShareProxy(configuration);
var encryptionKey = GetEncryptionKey(configuration);

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSingleton<PaqetClientRunner>(s => new PaqetClientRunner(networkInterface, remoteIpAddress, remotePort, proxyPort, encryptionKey, shareProxy, s.GetService<ILogger<PaqetClientRunner>>(), s.GetService<IHttpClientFactory>()));
builder.Services.AddHttpClient("WithProxy")
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        Proxy = new WebProxy
        {
            Address = new Uri($"socks5://127.0.0.1:{proxyPort}"),
            BypassProxyOnLocal = true,
            UseDefaultCredentials = false,
        }
    }); ;
builder.Services.AddHostedService<VpnService>();

using IHost host = builder.Build();
await host.RunAsync();


Configuration? TryGetConfiguration()
{
    var configurationFile = Path.Combine(Environment.CurrentDirectory, "config.yaml");
    if (!File.Exists(configurationFile))
        return new Configuration();

    try
    {
        var yaml = File.ReadAllText(configurationFile);
        var deserializer = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
        return deserializer.Deserialize<Configuration>(yaml);
    }
    catch (Exception ex)
    {
        Console.WriteLine(ex);
        return null;
    }
}

NetworkInterface? TryGetNetworkInterface(Configuration config)
{
    var networkAdapterProvider = new NetworkAdapterProvider();
    var networkInterfaces = networkAdapterProvider.GetAvailableAdapter().ToArray();

    if (networkInterfaces.Length == 0)
    {
        Console.WriteLine("There is no available internet connections.");
        return null;
    }

    NetworkInterface? networkInt = null;
    if (config.Interface != null)
    {
        networkInt = networkInterfaces.SingleOrDefault(n => string.Equals(n.Name, configuration.Interface));
        if (networkInt == null)
            Console.WriteLine("Invalid network interface name in configuration file.");

        return networkInt;
    }

    if (networkInterfaces.Length > 1)
    {
        Console.WriteLine("════════════════Select Networks═════════════════════");
        for (int i = 0; i < networkInterfaces.Length; i++)
        {
            Console.WriteLine($"\t{i + 1}: {networkInterfaces[i].Description}");
        }

        Console.WriteLine("═════════════════════════════════════════════════════");
        Console.Write("Please Select a network:");
        if (!int.TryParse(Console.ReadLine(), out var index) || index < 1 || index > networkInterfaces.Length)
        {
            Console.WriteLine("Invalid  selection");
            return null;
        }

        networkInt = networkInterfaces[index - 1];
    }
    else
        networkInt = networkInterfaces.First();

    return networkInt;
}

IPAddress GetRemoteIpAddress(Configuration config)
{
    if (!string.IsNullOrWhiteSpace(config.RemoteIp) && IPAddress.TryParse(config.RemoteIp, out var address))
        return address;

    while (true)
    {
        Console.Write("Please enter remote ip address(Ipv4 only)?");
        var ip = Console.ReadLine();
        if (IPAddress.TryParse(ip, out address))
            return address;
    }
}

int GetRemotePort(Configuration config)
{
    if (config.RemotePort != null)
        return config.RemotePort.Value;

    int port = 9999;
    while (true)
    {
        Console.Write("Please enter remote port(Default:9999)?");
        var input = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(input) || int.TryParse(input, out port))
            return port;
    }
}

int GetProxyPort(Configuration config)
{
    if (config.ProxyPort != null)
        return config.ProxyPort.Value;

    int port = 1080;
    while (true)
    {
        Console.Write("Please enter proxy port(Default:1080)?");
        var input = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(input) || int.TryParse(input, out port))
            return port;
    }
}

bool GetShareProxy(Configuration config)
{
    if (config.ShareProxy != null)
        return config.ShareProxy.Value;

    while (true)
    {
        Console.Write("Do you want share your proxy[Y/N]?");
        var input = Console.ReadKey();
        Console.WriteLine();
        if (input.Key == ConsoleKey.Y)
            return true;

        if (input.Key == ConsoleKey.N)
            return false;
    }
}

string GetEncryptionKey(Configuration config)
{
    if (!string.IsNullOrWhiteSpace(config.EncryptionKey))
        return config.EncryptionKey;

    while (true)
    {
        Console.Write("Please enter encryption key?");
        var input = Console.ReadLine();
        if (!string.IsNullOrWhiteSpace(input))
            return input;
    }
}










