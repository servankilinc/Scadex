using Scadex.Signalization.Model.Utils;
using System.Threading.Channels;

namespace Scadex.Signalization.Runtime;

/// <summary> Görüntü yakalama kuyruğu. Ayni kabinin sonraki eventleri (kart okuma, kilit acma) geciktirmemesei için ayrı bir kuyruk yapısı kurduk. </summary>
public sealed class CameraCaptureQueue
{
    // SingleReader: kuyruğu tek bir background worker döngüsü okur
    private readonly Channel<CameraCaptureWorkItem> _channel = Channel.CreateUnbounded<CameraCaptureWorkItem>(
        new UnboundedChannelOptions
        {
            SingleReader = true
        }
    );

    public void Enqueue(CameraCaptureWorkItem job) => _channel.Writer.TryWrite(job);

    public IAsyncEnumerable<CameraCaptureWorkItem> ReadAllAsync(CancellationToken cancellationToken) => _channel.Reader.ReadAllAsync(cancellationToken);
}
