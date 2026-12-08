using Microsoft.AspNetCore.SignalR;
using Scadex.Business.Utils.Realtime.Notifiers;
using Scadex.Core.Utils.Logging;
using Scadex.Model.Realtime.Notifications;

namespace Scadex.WebAPI.Hubs.Notifiers;

public class AutomationNotifier : IAutomationNotifier
{
    private readonly IHubContext<AutomationHub, IAutomationHubClientContract> _hub;
    private readonly ILoggingService _logger;
    public AutomationNotifier(IHubContext<AutomationHub, IAutomationHubClientContract> hub, ILoggingService logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public async Task ChannelValuesChangedAsync(Guid automationId, IReadOnlyList<ChannelValueChangeNotify> changes, CancellationToken cancellationToken = default)
    {
        try
        {
            string groupName = AutomationHub.GroupName(automationId);
            await _hub.Clients.Group(groupName).ChannelValuesChanged(automationId, changes);
        }
        catch (Exception exception)
        {
            _logger.LogError($"SignalR(ChannelValuesChanged): bildirim başarısız oldu. Otomasyon: {automationId}", exception);
        }
    }

    public async Task DeviceStatusesChangedAsync(Guid automationId, IReadOnlyList<DeviceStatusChangeNotify> changes, CancellationToken cancellationToken = default)
    {
        try
        {
            string groupName = AutomationHub.GroupName(automationId);
            await _hub.Clients.Group(groupName).DeviceStatusChanged(automationId, changes);
        }
        catch (Exception exception)
        {
            _logger.LogError($"SignalR(DeviceStatusesChanged): bildirim başarısız oldu. Otomasyon: {automationId}", exception);
        }
    }

    public async Task AutomationStatusChangedAsync(AutomationStatusChangeNotify change, CancellationToken cancellationToken = default)
    {
        try
        {
            string groupName = AutomationHub.GroupName(change.AutomationId);
            await _hub.Clients.Group(groupName).AutomationStatusChanged(change);
        }
        catch (Exception exception)
        {
            _logger.LogError($"SignalR(AutomationStatusChanged): bildirim başarısız oldu. Otomasyon: {change.AutomationId}", exception);
        }
    }

    public async Task AutomationStatusChangedForAllAsync(AutomationStatusChangeNotify change, CancellationToken cancellationToken = default)
    {
        try
        {
            await _hub.Clients.Group(AutomationHub.OverviewGroupName).AutomationStatusChanged(change);
        }
        catch (Exception exception)
        {
            _logger.LogError($"SignalR(AutomationStatusChangedForAll): bildirim başarısız oldu. Otomasyon: {change.AutomationId}", exception);
        }
    }

    public async Task CommandCompletedAsync(Guid automationId, CommandCompletedNotify change, CancellationToken cancellationToken = default)
    {
        try
        {
            string groupName = AutomationHub.GroupName(automationId);
            await _hub.Clients.Group(groupName).CommandCompleted(automationId, change);
        }
        catch (Exception exception)
        {
            _logger.LogError($"SignalR(CommandCompleted): bildirim başarısız oldu. Otomasyon: {automationId}", exception);
        }
    }

    public async Task CardReadAsync(Guid automationId, CardReadNotify change, CancellationToken cancellationToken = default)
    {
        try
        {
            string groupName = AutomationHub.GroupName(automationId);
            await _hub.Clients.Group(groupName).CardRead(automationId, change);
        }
        catch (Exception exception)
        {
            _logger.LogError($"SignalR(CardRead): bildirim başarısız oldu. Otomasyon: {automationId}", exception);
        }
    }
}
