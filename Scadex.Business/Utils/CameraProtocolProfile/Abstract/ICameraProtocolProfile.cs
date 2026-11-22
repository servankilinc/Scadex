using Scadex.Model.Dtos.Camera.Queries;
using static Scadex.Model.Enums.EntityEnums;

namespace Scadex.Business.Utils.CameraProtocolProfile.Abstract;

/// <summary>
/// Bir kamera markasının protokol ayrıntıları: RTSP yolu, portu, kanal numaraları, sub stream desteğini belirleyen <c>Camera.Brand</c> (<see cref="CameraEndpoint.Brand"/>).
/// Kamerayalar ile MediaMTX aracılığı (RTSP) ile canlı izleme, anlık görüntü ve klip MediaMTX'in path'leri ile yönetilir. Marka API'si (ISAPI vb.) kullanılmaz.
/// </summary>
public interface ICameraProtocolProfile
{
    /// <summary> Bu profilin karşıladığı marka. Her <see cref="CameraBrand"/> değerinin sadece bir profili olmalı. </summary>
    CameraBrand Brand { get; }
    int RtspPort { get; }

    /// <summary>
    /// Markada ayrı bir düşük çözünürlüklü akım(sub stream) var mı? <c>false</c> ise <see cref="StreamProfile.Sub"/> isteği
    /// <see cref="StreamProfile.Main"/> yoluna düşer — kameraya aynı akım için ikinci bir RTSP bağlantısı açılmaz.
    /// </summary>
    bool HasSubStream { get; }

    /// <summary> Kameranın RTSP adresi; YALNIZCA Media Gateway yolunun kaynağı olur (<c>IMediaGateway.EnsureSourcePathAsync</c>, CameraManagement kurar). Client'a ASLA gitmez icinde kamera parolasi var; loga da maskelenmeden yazılmaz. </summary>
    string BuildRtspUrl(CameraEndpoint camera, StreamProfile profile);
}
