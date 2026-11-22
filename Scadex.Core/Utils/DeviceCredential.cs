using Scadex.Core.Utils.Auth;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Scadex.Core.Utils;

/// <summary>
/// RemoteDesk PC'sinin Basic Auth kimliği (kontrol kartı 2026-10-28'den beri MAC header'ıyla tanınır — <c>MacAddressFormat</c>).
/// Kullanıcı adı cihazın Id'sidir; parola sistemin ürettiği <see cref="SecretLength"/> karakterlik onaltılık sırdır (128 bit).
/// Sunucuda yalnızca SHA-256 hash'i saklanır. Sır yüksek entropili olduğu için yavaş hash (PBKDF2) gerekmez:
/// doğrulama PcHub negotiate'inin ve PC dosya uçlarının her isteğinde çalışır.
/// <para/>
/// Sırrı tarayıcı üretir (diyagram paneli) ve diyagramın cihaz uçlarıyla gönderir; bu sınıf yalnızca BİÇİMİ zorlar ki elle zayıf
/// parola girilemesin.
/// </summary>
public static class DeviceCredential
{
    public const int SecretLength = 32;

    /// <summary> Tam olarak <see cref="SecretLength"/> küçük harf onaltılık karakter. </summary>
    public static bool IsValidSecret(string? secret)
    {
        if (secret is null || secret.Length != SecretLength)
            return false;

        foreach (char c in secret)
        {
            if (c is not ((>= '0' and <= '9') or (>= 'a' and <= 'f')))
                return false;
        }
        return true;
    }

    /// <summary> Saklanan biçim: SHA-256, büyük harf onaltılık (64 karakter). </summary>
    public static string HashPassword(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <summary> Sabit zamanlı karşılaştırma; hash yoksa (kimlik bilgisi iptal edilmiş) her zaman <c>false</c>. </summary>
    public static bool VerifyPassword(string secret, string? storedHash)
    {
        if (string.IsNullOrEmpty(storedHash))
            return false;

        byte[] actual = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        byte[] expected;
        try { expected = Convert.FromHexString(storedHash); }
        catch (FormatException) { return false; }

        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }


    /// <summary> Cihaz kimliğiyle doğrulanmış isteğin otomasyonu (yoksa <c>null</c>). </summary>
    public static Guid? GetDeviceAutomationId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(AppClaimTypes.AutomationId), out var id) ? id : null;


    /// <summary> Cihaz kimliğiyle doğrulanmış isteğin cihaz Id'si (yoksa <c>null</c>). </summary>
    public static Guid? GetDeviceId(this ClaimsPrincipal principal) =>
        principal.HasClaim(c => c.Type == AppClaimTypes.DeviceType)
        && Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

}
