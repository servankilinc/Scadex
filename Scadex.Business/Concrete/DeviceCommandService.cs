using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Scadex.Business.Abstract;
using Scadex.Business.Utils.OutputPolarity.Abstract;
using Scadex.Business.Utils.Realtime.EventObservers;
using Scadex.Business.Utils.Realtime.Notifiers;
using Scadex.Business.Utils.ScadaGateway;
using Scadex.Business.Utils.ScadaGateway.Model;
using Scadex.Core.Utils;
using Scadex.Core.Utils.HttpContextManager;
using Scadex.Core.Utils.ResultPattern;
using Scadex.Core.Utils.Validation;
using Scadex.DataAccess.UoW;
using Scadex.Model.Dtos.DeviceCommand.Commands;
using Scadex.Model.Dtos.DeviceCommand.Queries;
using Scadex.Model.Entities;
using Scadex.Model.Realtime.Events;
using Scadex.Model.Realtime.Notifications;
using Scadex.Model.Scada.Commands;
using System.Text.Json;
using static Scadex.Model.Entities.DeviceCommand;
using static Scadex.Model.Enums.EntityEnums;

namespace Scadex.Business.Concrete;

public partial class DeviceCommandService : IDeviceCommandService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidationService _validationService;
    private readonly IMapper _mapper;
    private readonly IScadaGateway _scadaCommandGateway;
    private readonly IAutomationNotifier _notifier;
    private readonly IHttpContextManager _httpContextManager;
    private readonly ILogger<DeviceCommandService> _logger;
    private readonly IOutputPolarityResolver _polarityResolver;
    private readonly IEnumerable<IScadaEventObserver> _observers;
    private readonly IAutomationStatusService _automationStatusService;
    public DeviceCommandService(IUnitOfWork unitOfWork, IValidationService validationService, IMapper mapper, IScadaGateway scadaCommandGateway, IAutomationNotifier notifier, IHttpContextManager httpContextManager, ILogger<DeviceCommandService> logger, IOutputPolarityResolver polarityResolver, IEnumerable<IScadaEventObserver> observers, IAutomationStatusService automationStatusService)
    {
        _unitOfWork = unitOfWork;
        _validationService = validationService;
        _mapper = mapper;
        _scadaCommandGateway = scadaCommandGateway;
        _notifier = notifier;
        _httpContextManager = httpContextManager;
        _logger = logger;
        _polarityResolver = polarityResolver;
        _observers = observers;
        _automationStatusService = automationStatusService;
    }

    /// <inheritdoc />
    public async Task<Result<DeviceCommandResultDto>> SendAsync(Guid deviceId, DeviceCommandSendRequest request, CancellationToken cancellationToken = default)
    {
        // 1) Validation
        var validationResult = await _validationService.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
            return Result<DeviceCommandResultDto>.Validation(validationResult.Failures, description: "Validation failed for DeviceCommandSendRequest");


        // 2) Komutun gönderileceği komponent bulunur
        var device = await _unitOfWork.Devices.GetAsync(
            where: d => d.Id == deviceId && d.IsActive,
            include: i => i.Include(d => d.Automation),
            tracking: false,
            cancellationToken: cancellationToken
        );
        if (device == null)
            return Result<DeviceCommandResultDto>.NotFound(description: "Cihaz bulunamadi veya pasif durumda");


        // 3) Komutun gönderileceği otomasyon bulunur
        var automation = device.Automation;
        if (automation == null || !automation.IsActive)
            return Result<DeviceCommandResultDto>.NotFound(description: "Cihazin otomasyonu bulunamadi veya pasif durumda");


        // 4) SCADA (otomasyonun kontrol kartı) ve kanal ile iletişim için gerekli kontroller
        var card = await _unitOfWork.ControlCards.GetByAutomationAsync(automation.Id, cancellationToken: cancellationToken);
        if (card == null)
            return Result<DeviceCommandResultDto>.Failure($"Bu otomasyonda({automation.Id}) kontrol kartı yok; komut gönderilemez");
        if (!card.ScadaIsEnabled)
            return Result<DeviceCommandResultDto>.Failure($"Bu otomasyonda({automation.Id}) SCADA kapalı; komut gönderilemez");
        if (string.IsNullOrWhiteSpace(card.ScadaBaseUrl))
            return Result<DeviceCommandResultDto>.Failure($"Otomasyonun({automation.Id}) kontrol kartının SCADA adresi tanımlı değil");
        if (request.IoChannelId is not Guid channelId)
            return Result<DeviceCommandResultDto>.Failure("Komut için hedef kanal zorunlu");

        var channel = await _unitOfWork.IoChannels.GetAsync(
            where: c => c.Id == channelId && c.DeviceId == deviceId,
            tracking: false,
            cancellationToken: cancellationToken
        );
        if (channel == null)
            return Result<DeviceCommandResultDto>.Failure($"Kanal bu cihaza ait değil", $"channel:{channelId}, device:{deviceId}");
        if (!channel.IsEnabled)
            return Result<DeviceCommandResultDto>.Failure($"Kanal devre dışı, channel:{channelId}");
        if (channel.Direction != PinDirection.Output)
            return Result<DeviceCommandResultDto>.Failure($"Komut sadece Output kanallarına gönderilebilir", $"channel:{channelId}");


        // 5) Kanalın pini çözülür (NO/NC) ve SCADA'ya gönderilecek değer belirlenir
        var polarity = await _polarityResolver.ResolveAsync(channel.Id, cancellationToken);
        if (!polarity.IsSuccess)
        {
            _logger.LogWarning(polarity.Description);
            return Result<DeviceCommandResultDto>.Failure(polarity.Description);
        }


        // 6) SCADA'ya gönderilecek değer belirlenir
        bool turnOn = polarity.ToPhysical(request.TurnOn!.Value);
        string sentValue = turnOn ? "1" : "0";


        // 7) Komut kaydı oluşturulur ve veritabanına yazdır
        var identifier = _httpContextManager.GetNameIdentifier();
        Guid? requestedByUserId = !identifier.IsSuccess ? null : (Guid.TryParse(identifier.Data, out var userId) ? userId : null);

        var command = new DeviceCommand
        {
            DeviceId = device.Id,
            IoChannelId = channel.Id,
            PayloadJson = JsonSerializer.Serialize(new ScadaCommandPayload(turnOn, sentValue, polarity.Contact), ProjectJsonOptions.SerializerOptions),
            Status = CommandStatus.Sent,
            RequestedByUserId = requestedByUserId,
            SentAt = DateTime.UtcNow
        };
        await _unitOfWork.DeviceCommands.AddAndSaveAsync(command, cancellationToken);


        // 8) SCADA'ya gönderilir ve sonucu beklenir
        var outcome = await _scadaCommandGateway.SendAsync(
            card.ScadaBaseUrl,
            new ScadaCommandEnvelope
            {
                AutomationId = automation.Id,
                // Pin = ScadaPinAddress.Format(channel.Direction, channel.ChannelNumber), // "OUT1", "OUT2" gibi SCADA'ya iletilir
                ChannelNumber = channel.ChannelNumber, // karta "output=1", "output=2" olarak iletilir
                Value = sentValue,
                IssuedAtUtc = DateTime.UtcNow
            },
            TimeSpan.FromMilliseconds(Math.Clamp(card.ScadaCommandTimeoutMs, 5000, 180000)) // min: 5sn, max: 3dk
        );

        // 9) Komut bilgileri SCADA'dan gelen yanıta göre güncellenir ve veritabanına yazdırılır
        command.Status = outcome.Status;
        command.ResultMessage = outcome.Message;
        command.RespondedAt = DateTime.UtcNow;

        await _unitOfWork.DeviceCommands.UpdateAndSaveAsync(command, CancellationToken.None);

        // 9.0) Komutun sonucu SCADA kartının omline olup olmadığı çıkar: yanıt verdiyse temas, zaman aşımı / bağlantı hatası ise kayıp.
        if (outcome.Status == CommandStatus.Succeeded)
            await _automationStatusService.RecordScadaContactAsync(automation.Id, CancellationToken.None);
        else if (outcome.Status == CommandStatus.NoResponse)
            await _automationStatusService.RecordScadaUnreachableAsync(automation.Id, outcome.Message, CancellationToken.None);

        // 9.1) Başarılı komut, kanalın mevcut değerini yazar; başarısız/zaman aşımı değeri değiştirmez.
        ChannelValueChangeNotify? channelChange = null;
        ChannelChangedEvent? observerNotification = null;

        if (outcome.Status == CommandStatus.Succeeded)
        {
            var now = command.RespondedAt.Value;

            var previousValue = await _unitOfWork.IoChannels.GetAsync(select: c => c.CurrentValue, where: c => c.Id == channel.Id, cancellationToken: CancellationToken.None);
            bool changed = await _unitOfWork.IoChannels.SetCurrentValueIfChangedAsync(channel.Id, sentValue, now, CancellationToken.None);

            if (changed)
            {
                // Komutun kanal üzerindeki SONUCU olay günlüğüne yazılır (2026-10-31): Olaylar ekranında kanalın zaman çizelgesi
                // tam olsun, "Komuttan sapma" satırı karşılaştırıldığı komutu da göstersin. Komutun kendisi (kim, aç/kapat, NO/NC,
                // başarısızlar) DeviceCommand'dadır. Değer fizikseldir (NC'de "aç" = "0"); önceki değer null olabilir (ilk komut).
                _unitOfWork.ChannelEvents.Add(new ChannelEvent
                {
                    IoChannelId = channel.Id,
                    AutomationId = automation.Id,
                    Value = sentValue,
                    PreviousValue = previousValue,
                    OccurredAtUtc = now,
                    ReceivedAtUtc = now,
                    Source = ChannelChangeSource.Command
                });
                await _unitOfWork.SaveChangesAsync(CancellationToken.None);

                observerNotification = new ChannelChangedEvent
                {
                    AutomationId = automation.Id,
                    IoChannelId = channel.Id,
                    DeviceId = channel.DeviceId,
                    Direction = channel.Direction,
                    ChannelNumber = channel.ChannelNumber,
                    Value = sentValue,
                    PreviousValue = previousValue,
                    TurnOn = request.TurnOn!.Value,
                    OccurredAtUtc = now,
                    ReceivedAtUtc = now,
                    Source = ChannelChangeSource.Command
                };

                channelChange = new ChannelValueChangeNotify
                {
                    IoChannelId = channel.Id,
                    DeviceId = channel.DeviceId,
                    ChannelNumber = channel.ChannelNumber,
                    Value = sentValue,
                    UpdatedAt = now
                };
            }
        }

        // 9.2) Kanal değeri değiştiyse izleyen client'lara bildirilir
        if (channelChange != null)
            await _notifier.ChannelValuesChangedAsync(automation.Id, [channelChange], CancellationToken.None);

        // 10) Komutun tamamlandığı, otomasyondaki diğer izleyici client'lara yayınlanır
        var userNameResult = _httpContextManager.GetName();
        string? requestedByName = userNameResult.IsSuccess ? userNameResult.Data : null;

        // NOT: Yayın sadece komutu gönderene degil ayni otomasyonu izleyen herkese gider.
        await _notifier.CommandCompletedAsync(automation.Id, new CommandCompletedNotify
        {
            CommandId = command.Id,
            DeviceId = device.Id,
            IoChannelId = channel.Id,
            ChannelNumber = channel.ChannelNumber,
            Status = command.Status,
            ResultMessage = command.ResultMessage,
            RespondedAt = command.RespondedAt,
            RequestedByName = requestedByName
        }, CancellationToken.None);

        // 11) Değişen çıkış kanalı, Scadex'in dış modüllerine (dinleyicilere) yayınlanır
        if (observerNotification != null)
            await _observers.PublishAsync(o => o.OnChannelChangedAsync(observerNotification, CancellationToken.None), _logger, nameof(IScadaEventObserver.OnChannelChangedAsync));

        // 12) Komutun kendisi (başarılı/başarısız, gönderenle) dış modüllere yayınlanır — ör. elle manuel gönderilen komutun o an açık operatör işlemine yazılması
        var commandNotification = new OutputCommandEvent
        {
            AutomationId = automation.Id,
            DeviceId = device.Id,
            IoChannelId = channel.Id,
            CommandId = command.Id,
            TurnOn = request.TurnOn!.Value,
            Status = command.Status,
            ResultMessage = command.ResultMessage,
            RequestedByUserId = requestedByUserId,
            OccurredAtUtc = command.RespondedAt!.Value
        };
        await _observers.PublishAsync(o => o.OnOutputCommandCompletedAsync(commandNotification, CancellationToken.None), _logger, nameof(IScadaEventObserver.OnOutputCommandCompletedAsync));

        return Result<DeviceCommandResultDto>.Success(command.ToResultDto(channel.ChannelNumber, requestedByName));
    }

    /// <inheritdoc />
    public async Task<Result<ICollection<DeviceCommandResultDto>>> GetRecentAsync(Guid deviceId, int take, CancellationToken cancellationToken = default)
    {
        int MaxHistoryTake = 100;

        var rows = await _unitOfWork.DeviceCommands.GetLastCommandsByDeviceAsync(deviceId, Math.Clamp(take, 1, MaxHistoryTake), cancellationToken);

        ICollection<DeviceCommandResultDto> list = rows
            .Select(devCom => devCom.ToResultDto(devCom.IoChannel?.ChannelNumber, devCom.RequesterUser?.FullName ?? devCom.RequesterUser?.UserName))
            .ToList();

        return Result<ICollection<DeviceCommandResultDto>>.Success(list);
    }
}