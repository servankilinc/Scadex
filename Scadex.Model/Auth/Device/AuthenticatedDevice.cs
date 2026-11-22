namespace Scadex.Model.Auth.Device;

/// <summary> Kimliği doğrulanan saha cihazı: kim olduğu ve hangi otomasyona yazdığı. </summary>
public sealed record AuthenticatedDevice(Guid DeviceId, Guid AutomationId);
