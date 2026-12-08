using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;

namespace Scadex.WebAPI.Hubs;

[Authorize]
[DisableRateLimiting]
public class AutomationHub : Hub<IAutomationHubClientContract>
{
    #region Grup Defination
    /// <summary> Sadece ilgili Otomasyonu takip eden client'ları temsil eden grup ismi </summary>
    public static string GroupName(Guid automationId) => $"automation:{automationId}";

    /// <summary> Tum otomasyonların ortak izleyen client'lar gurubu örn. toplu bir şekilde Otomasyon durumlarını izlediğimiz harita ekranı </summary>
    public const string OverviewGroupName = "automations";
    #endregion

    /// <summary> Client ilgili otomasyonun bildirimlerini dinlemek istiyor </summary>
    public Task Subscribe(Guid automationId)
    {
        return this.Groups.AddToGroupAsync(
            connectionId: Context.ConnectionId,
            groupName: GroupName(automationId),
            cancellationToken: Context.ConnectionAborted
        );
    }

    /// <summary> Client ilgili otomasyonun bildirimlerini artık dinlemek istemiyor </summary>
    public Task Unsubscribe(Guid automationId)
    {
        return this.Groups.RemoveFromGroupAsync(
            connectionId: Context.ConnectionId,
            groupName: GroupName(automationId),
            cancellationToken: Context.ConnectionAborted
        );
    }

    /// <summary> Client tum otomasyonların bildirimlerini dinlemek istiyor </summary>
    public Task SubscribeAutomations()
    {
        return this.Groups.AddToGroupAsync(
            connectionId: Context.ConnectionId,
            groupName: OverviewGroupName,
            cancellationToken: Context.ConnectionAborted
        );
    }

    /// <summary> Client tum otomasyonların bildirimlerini artık dinlemek istemiyor </summary>
    public Task UnsubscribeAutomations()
    {
        return this.Groups.RemoveFromGroupAsync(
            connectionId: Context.ConnectionId,
            groupName: OverviewGroupName,
            cancellationToken: Context.ConnectionAborted
        );
    }
}
