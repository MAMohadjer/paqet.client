using System;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Paqet.Client.Core;

namespace Paqet.Client
{
    internal class VpnService(PaqetClientRunner runner, ILogger<VpnService> logger) : IHostedService
    {
        private Task? _pingTask;
        private CancellationTokenSource? _cancellationTokenSource;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            if (_cancellationTokenSource != null)
            {
                logger.LogWarning("Service was not stopped");
            }
            else
            {
                runner.Start();

                _cancellationTokenSource = new CancellationTokenSource();
                _pingTask = Ping(_cancellationTokenSource.Token);
            }

            return Task.CompletedTask;
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            if (_cancellationTokenSource == null || _pingTask == null)
            {
                logger.LogWarning("Service was stopped");
            }
            else
            {
                await _cancellationTokenSource.CancelAsync();
                await _pingTask.WaitAsync(cancellationToken);
                runner.Stop();

                _cancellationTokenSource = null;
                _pingTask = null;
            }

        }

        private async Task Ping(CancellationToken cancellationToken)
        {
            try
            {
                while (true)
                {
                    var pingTime = await runner.PingAsync(cancellationToken);
                    if (pingTime != null)
                        logger.LogInformation("Ping success. {time}", pingTime);
                    else
                        logger.LogWarning("Can not ping server.");

                    await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}
