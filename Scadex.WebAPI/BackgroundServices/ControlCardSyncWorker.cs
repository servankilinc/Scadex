using Scadex.Business.Abstract;
using Scadex.DataAccess.UoW;
using Scadex.Model.Dtos.Monitoring.Commands;
using Scadex.Model.Enums;
using static Scadex.Model.Enums.EntityEnums;

namespace Scadex.WebAPI.BackgroundServices;

public class ControlCardSyncWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ControlCardSyncWorker> _logger;
    private readonly TimeSpan _interval;
    public ControlCardSyncWorker(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<ControlCardSyncWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;

        int intervalSeconds = configuration.GetValue("Scada:SynchronizationSeconds", 18000);
        _interval = TimeSpan.FromSeconds(Math.Max(5, intervalSeconds));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ControlCardSyncWorker başladı: her {Interval} sn", _interval.TotalSeconds);

        using var timer = new PeriodicTimer(_interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await SweepAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "ControlCardSyncWorker turu basarisiz");
            }
        }
    }

    private async Task SweepAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetService<IUnitOfWork>();
        var channelEventService = scope.ServiceProvider.GetService<IChannelEventService>();
        var automationStatusService = scope.ServiceProvider.GetService<IAutomationStatusService>();
        if (channelEventService == null || unitOfWork == null || automationStatusService == null)
            return;

        var controlCards = await unitOfWork.Devices.GetAllAsync(
            select: d => new
            {
                Id = d.Id,
                Name = d.Name,
                AutomationId = d.AutomationId,
                ScadaBaseUrl = d.ControlCard!.ScadaBaseUrl!,
                PingIntervalSec = d.PingIntervalSec,
            },
            where: d =>
                d.IsActive &&
                d.ComponentTemplate!.DeviceTypeId == (int)EntityEnums.DeviceType.ControlModule &&
                d.Automation!.IsActive &&
                d.ControlCard!.ScadaIsEnabled &&
                d.ControlCard.ScadaBaseUrl != null &&
                d.ControlCard.ScadaBaseUrl != "",
            cancellationToken: stoppingToken
        ) ?? [];

        foreach (var controlCard in controlCards)
        {
            var syncResult = await channelEventService.SyncFromScadaAsync(controlCard.AutomationId, cancellationToken: stoppingToken);

            // kartı Offline'a çekmek yanlış olur, varsayılan bırak.
            if (!syncResult.IsSuccess || syncResult.Data == null)
                continue;

            // Kart cevap verdiyse (hata yanıtı dahil) online dumuna çekilir, yalnızca yanıt yoksa offline durumuna çekilmeli.
            var controlCardProbeResult = syncResult.Data?.Status == CommandStatus.NoResponse
                ? new MonitoredAssetProbeResultDto { Reachable = false, Error = syncResult.Data.Message ?? "Kontorl Kartı yanıt vermedi" }
                : new MonitoredAssetProbeResultDto { Reachable = true };

            var writeResult = await automationStatusService.RecordDeviceProbeResultAsync(controlCard.Id, controlCardProbeResult, stoppingToken);
            if (!writeResult.IsSuccess)
            {
                _logger.LogWarning("Kontrol Kartı {Name} ({Id}) senktonizasyon ulaşılabilir olma sonucu yazılamadı: {Message}", controlCard.Name, controlCard.Id, writeResult.Message);
            }
        }
    }
}
