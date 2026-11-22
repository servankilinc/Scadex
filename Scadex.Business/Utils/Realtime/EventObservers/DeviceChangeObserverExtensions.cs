using Microsoft.Extensions.Logging;

namespace Scadex.Business.Utils.Realtime.EventObservers;

public static class DeviceChangeObserverExtensions
{
    /// <summary> Kayıtlı her dinleyici sırayla çağırılır </summary>
    public static async Task PublishAsync(this IEnumerable<IDeviceChangeObserver> observers, Func<IDeviceChangeObserver, Task> publish, ILogger logger, string eventName)
    {
        foreach (var observer in observers)
        {
            try
            {
                await publish(observer);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Device(EventObserver) dinleyicisi {Observer} '{Event}' olayinda hata verdi; istek etkilenmedi.", observer.GetType().Name, eventName);
            }
        }
    }
}
