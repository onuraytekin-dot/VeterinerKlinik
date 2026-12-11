using System.Security.Claims;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Services;

/// <summary>
/// İşlemi yapan kullanıcının kimliği ve rolleri.
/// Servis katmanı HttpContext'e bağımlı olmasın diye bu küçük nesneyi alır;
/// böylece aynı servisler MVC sayfalarından, REST API'den ve MCP araçlarından çağrılabilir.
/// </summary>
public record IstekSahibi(string KullaniciId, bool AdminMi, bool VeterinerMi)
{
    /// <summary>Admin ve veteriner tüm hayvanları görebilir; üye yalnızca kendi hayvanlarını.</summary>
    public bool TumHayvanlariGorebilir => AdminMi || VeterinerMi;

    public static IstekSahibi From(ClaimsPrincipal user) => new(
        user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Giriş yapmış kullanıcı bulunamadı."),
        user.IsInRole(Roller.Admin),
        user.IsInRole(Roller.Veteriner));
}
