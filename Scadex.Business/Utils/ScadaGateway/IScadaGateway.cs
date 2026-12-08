using Scadex.Business.Utils.ScadaGateway.Model;
using Scadex.Model.Scada.Commands;

namespace Scadex.Business.Utils.ScadaGateway;

public interface IScadaGateway
{
    public const string HttpClientName = "http_client_scada";
    Task<ScadaCommandResponse> SendAsync(string baseUrl, ScadaCommandEnvelope envelope, TimeSpan timeout);

    /// <summary>
    /// Kartın kanal değerlerini okur: <paramref name="channels"/> <c>null</c> ise <c>GET /status</c> (tüm kanallar), doluysa
    /// <c>POST /status</c> (yalnızca istenenler). Yeniden deneme yoktur.
    /// </summary>
    Task<ScadaStatusResponse> ReadStatusAsync(string baseUrl, IReadOnlyCollection<ScadaChannelRef>? channels, TimeSpan timeout);
}
