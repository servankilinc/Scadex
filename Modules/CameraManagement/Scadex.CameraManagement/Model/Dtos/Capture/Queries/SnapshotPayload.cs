namespace Scadex.CameraManagement.Model.Dtos.Capture.Queries;

/// <summary>Kameradan alinan tek kare.</summary>
/// <param name="Content">Ham baytlar — <b>veritabanina YAZILMAZ</b>.</param>
/// <param name="ContentType">Her zaman <c>image/jpeg</c>.</param>
public sealed record SnapshotPayload(byte[] Content, string ContentType);