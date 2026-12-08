using Scadex.Signalization.Model.Realtime.Notifications;

namespace Scadex.Signalization.Hubs.Notifiers;

/// <summary>
/// Sinyalizasyon canli yayini. Cekirdegin <c>IAutomationNotifier</c>'i ile ayni kalip; uygulama hata FIRLATMAZ — yayin basarisizligi
/// yayini yapan kaydi bozmamali.
/// </summary>
public interface ISignalizationNotifier
{
    /// <summary> Bir operator islemi eklendi ya da guncellendi. Kaydin BASARILI olmasindan sonra cagrilir. </summary>
    Task OperatorSessionChangedAsync(OperatorSessionChangedNotify message, CancellationToken cancellationToken = default);

    /// <summary> Kabinin bir cikisi (siren / aydinlatma / kilit) degisti. Kanal degeri cekirdekte db ye YAZILDIKTAN sonra cagrilir. </summary>
    Task SignalCabinetStateChangedAsync(SignalCabinetStateChangedNotify message, CancellationToken cancellationToken = default);

    /// <summary> Bir kapinin anahtari degisti. Kanal degeri cekirdekte YAZILDIKTAN sonra cagrilir. </summary>
    Task SignalDoorSwitchChangedAsync(SignalDoorSwitchChangedNotify message, CancellationToken cancellationToken = default);

    /// <summary> Kart okutuldu ve motor sonucu belirledi. Kabul edilen okumada olay satiri YAZILDIKTAN sonra cagrilir. </summary>
    Task SignalCardPresentedAsync(SignalCardPresentedNotify message, CancellationToken cancellationToken = default);
}
