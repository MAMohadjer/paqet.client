using System;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Paqet.Client.Core
{
    public class PaqetClientRunner(NetworkInterface networkInterface, IPAddress remoteAddress, int port, int proxyPort, string key, bool shareProxy, ILogger<PaqetClientRunner>? logger, IHttpClientFactory? httpClientFactory)
    {
        private static readonly NetworkAdapterProvider NetworkAdapterProvider = new NetworkAdapterProvider();
        private Process? _process;
        private string? _lastConfigFilePath;
        private static readonly Regex LogRegex = new("^.{24}\\[(?<level>.*)\\]\\s(?<log>.*)");

        public bool Start()
        {

            if (_process != null)
                throw new InvalidOperationException("Runner was started");

            var networkAdapterInfo = NetworkAdapterProvider.GetNetworkAdapterInfo(networkInterface);

            var paqetExecutionFile = GetPaqetFileName();
            var executionPath = Environment.CurrentDirectory;
            var paqetPath = Path.Combine(executionPath, paqetExecutionFile);

            if (!File.Exists(paqetPath))
                throw new PaqetNotFoundException();

            var configFile = InitialConfigFile(networkAdapterInfo);

            _process = new Process();

            if (logger != null)
            {
                _process.OutputDataReceived += (sender, args) =>
                {
                    if (args.Data != null)
                    {
                        var match = LogRegex.Match(args.Data);
                        if (match.Success)
                            logger.Log(GetLogLevel(match.Groups["level"].Value), match.Groups["log"].Value);
                    }
                };

                _process.ErrorDataReceived += (sender, args) =>
                {
                    if (args.Data != null)
                        logger.LogError(args.Data);
                };
            }


            _process.StartInfo = new ProcessStartInfo
            {
                FileName = paqetExecutionFile,
                Arguments = $" run -c {configFile}",
                WorkingDirectory = Environment.CurrentDirectory,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = false,
                UseShellExecute = false
            };

            if (_process.Start())
            {
                _process.BeginOutputReadLine();
                _process.BeginErrorReadLine();
                _lastConfigFilePath = configFile;
                return true;
            }

            Console.WriteLine("Stopped");
            _process.Dispose();
            _process= null;
            File.Delete(configFile);
            return false;
        }

        public void Stop()
        {

            if (_process == null)
                throw new InvalidOperationException("Runner was stopped");


            _process.Kill();
            _process.Dispose();
            _process = null;


            if (_lastConfigFilePath != null)
                File.Delete(_lastConfigFilePath);
        }

        public async Task<TimeSpan?> PingAsync(CancellationToken cancellationToken)
        {
            if (httpClientFactory == null)
                return null;

            try
            {
                using var client = httpClientFactory.CreateClient("WithProxy");
                var stopWatch = new Stopwatch();
                stopWatch.Start();
                await client.GetAsync("https://httpbin.org/ip", cancellationToken);
                stopWatch.Stop();

                return stopWatch.Elapsed;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error in ping");
            }

            return null;
        }

        private string InitialConfigFile(NetworkAdapterInfo networkAdapter)
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = "Paqet.Client.Core.Config.config.yaml";
            using Stream? stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
                throw new FileNotFoundException("Resource not found: " + resourceName);

            var yaml = new YamlStream();
            using StreamReader reader = new StreamReader(stream);
            yaml.Load(reader);

            // Access the root mapping
            var root = (YamlMappingNode)yaml.Documents[0].RootNode;

            var socksElement = (YamlSequenceNode)root["socks5"];
            socksElement.Children.Clear();
            socksElement.Add(new YamlMappingNode(
                new KeyValuePair<YamlNode, YamlNode>("listen",  new YamlScalarNode($"{(shareProxy ? "0.0.0.0" : "127.0.0.1")}:{proxyPort}")
                    { Style = ScalarStyle.DoubleQuoted})));

            var networkElement = (YamlMappingNode) root.Children["network"];
            networkElement.Children["interface"] = new YamlScalarNode(networkAdapter.Name) { Style = ScalarStyle.DoubleQuoted };
            if (networkAdapter.InterfaceId != null && RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                networkElement.Children["guid"] = new YamlScalarNode($"\\Device\\NPF_{{{networkAdapter.InterfaceId}}}") { Style = ScalarStyle.DoubleQuoted };

            if (networkAdapter.GatewayPhysicalAddress == null)
                throw new InvalidNetworkInterfaceException("missing_gateway_mac", "There is no physical address for gateway");
            
            var routerPhysicalAddress = string.Join(":", networkAdapter.GatewayPhysicalAddress.GetAddressBytes().Select(b => b.ToString("X2")));

            var ipv4Element = (YamlMappingNode)networkElement.Children["ipv4"];
            ipv4Element.Children["addr"] = new YamlScalarNode($"{networkAdapter.Ipv4}:0") { Style = ScalarStyle.DoubleQuoted };
            ipv4Element.Children["router_mac"] = new YamlScalarNode(routerPhysicalAddress) { Style = ScalarStyle.DoubleQuoted };

            if (networkAdapter.Ipv6 != null)
            {
                var ipv6Element = new YamlMappingNode(new KeyValuePair<YamlNode, YamlNode>("addr", new YamlScalarNode($"[{networkAdapter.Ipv6}]:0") { Style = ScalarStyle.DoubleQuoted }), new KeyValuePair<YamlNode, YamlNode>("router_mac", new YamlScalarNode(routerPhysicalAddress) { Style = ScalarStyle.DoubleQuoted }));
                networkElement.Children.Add("ipv6", ipv6Element);
            }

            var serverElement = (YamlMappingNode)root.Children["server"];
            serverElement.Children["addr"] = new YamlScalarNode($"{remoteAddress}:{port}") { Style = ScalarStyle.DoubleQuoted };

            var transportElement = (YamlMappingNode)root.Children["transport"];
            var kcpElement = (YamlMappingNode)transportElement.Children["kcp"];
            kcpElement.Children["key"] = new YamlScalarNode(key) { Style = ScalarStyle.DoubleQuoted };

            var configFile = Path.GetTempFileName();
            using var writer = new StreamWriter(configFile);
            yaml.Save(writer, false);

            return configFile;
        }

        private string GetPaqetFileName()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return "paqet_windows_amd64.exe";

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                return "paqet_linux_amd64";

            throw new PlatformNotSupportedException();
        }

        private LogLevel GetLogLevel(string level)
        {
            if (string.Equals(level, "INFO", StringComparison.OrdinalIgnoreCase))
                return LogLevel.Information;

            if (string.Equals(level, "ERROR", StringComparison.OrdinalIgnoreCase))
                return LogLevel.Error;

            if (string.Equals(level, "WARNING", StringComparison.OrdinalIgnoreCase))
                return LogLevel.Warning;

            return LogLevel.Debug;
        }
    }
}
