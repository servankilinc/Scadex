using Scadex.Core.Model;
using System.Text.Json.Serialization;

namespace Scadex.Business.Utils.ScadaGateway.Model;

/// <summary> Scadex'in karta GONDERDIGI komutun parametreleri — ingest'in ters yönü. </summary>
public class ScadaCommandEnvelope : IDto
{
    /// <summary>Tele cikmaz: bir otomasyon = bir kart oldugu icin hedef zaten kartin adresinde ortuktur.</summary>
    public Guid AutomationId { get; set; }

    /// <summary> Hedef nokta numarasi — gövdedeki <c>channelNumber</c>'a ham olarak gider. Adresler örenğin: <c>1-16</c> role, <c>17-24</c> LED. </summary>
    public int ChannelNumber { get; set; }

    /// <summary>Gövdedeki <c>value</c>'ya giden deger (<c>"1"</c> / <c>"0"</c>). NO/NC cozumu ustte yapilmistir; burada tersleme YOKTUR.</summary>
    public string? Value { get; set; }

    /// <summary>Tele cikmaz. Komutun SUNUCUDA olustugu an.</summary>
    public DateTime IssuedAtUtc { get; set; }
}
