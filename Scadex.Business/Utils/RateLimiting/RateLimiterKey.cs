namespace Scadex.Business.Utils.RateLimiting;

/// <summary> Rate limit politika adları </summary>
public static class RateLimiterKey
{
    /// <summary> Kullanıcı başına (Id yoksa IP başına) — Scadex çekirdek yaılımı ve modül & feature controller'larının varsayılanı </summary>
    public const string Default = "policy_rate_limiter";

    /// <summary> SCADA Kontrol Kartı isteklerinde IP başına, özelleştirilebilir kuralları ile rate limit key'i </summary>
    public const string Scada = "policy_rate_limiter_scada";

    /// <summary> MediaMTX'in Auth istekleri vs. isteklerinde  — IP başına, özelleştirilebilir kuralları ile rate limit key'i </summary>
    public const string MediaGateway = "policy_rate_limiter_media_gateway";
}