using Scadex.Signalization.Model.Realtime.Notifications;

namespace Scadex.Signalization.Hubs;

/// <summary> Sinyalizasyon hub'inin Client arayuzu: Client'lara hangi mesajlarin gonderilebilecegini tanimlar. </summary>
public interface ISignalizationHubClientContract
{
    /// <summary> Bir operator islemi eklendi ya da guncellendi (acildi, kapandi, bayrak/siren/zamanlayici degisti). </summary>
    Task OperatorSessionChanged(OperatorSessionChangedNotify message);

    /// <summary> 
    /// Kabinin bir output cihazı (siren / dış kapı aydınlatma / iç kapı kilidi) değişti. 
    /// NOT: Scadex çekirdeğinde("/hubs/automation") output değişimleri yayınlanıyor ancak burada işlenmiş modül için spesifik bir yaynılama yapıyoruz 
    /// </summary>
    Task SignalCabinetStateChanged(SignalCabinetStateChangedNotify message);

    /// <summary>
    /// Bir kapının anahtarı (input) değişti. Sanal kabin girişleri de bu hub'dan alır; 
    /// NOT: Scadex çekirdeğinde("/hubs/automation") input değişimleri yayınlanıyor ancak burada işlenmiş modül için spesifik bir yaynılama yapıyoruz
    /// </summary>
    Task SignalDoorSwitchChanged(SignalDoorSwitchChangedNotify message);

    /// <summary> Kabinin kart okuyucusuna kart okutuldu (kabul ya da red). </summary>
    Task SignalCardPresented(SignalCardPresentedNotify message);
}
