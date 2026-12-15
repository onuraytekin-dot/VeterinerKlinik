using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Services;

/// <summary>
/// "Authorization: Bearer vk_..." başlığıyla gelen isteklerin kimliğini doğrular.
/// MCP sunucusu yalnızca bu yöntemi kabul eder; REST API hem bunu hem tarayıcı çerezini kabul eder.
/// Anahtar geçerliyse kullanıcı, rolleriyle birlikte (Admin / Veteriner / Uye) isteğe bağlanır;
/// böylece servis katmanındaki yetki kuralları MVC'de olduğu gibi aynen çalışır.
/// </summary>
public class ErisimAnahtariKimlikDogrulama(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ErisimAnahtariServisi anahtarServisi,
    UserManager<ApplicationUser> userManager,
    IUserClaimsPrincipalFactory<ApplicationUser> principalFactory)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Sema = "ErisimAnahtari";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? baslik = Request.Headers.Authorization;
        if (string.IsNullOrEmpty(baslik) || !baslik.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult(); // başlık yok: bu yöntem devreye girmez

        var kullaniciId = await anahtarServisi.DogrulaAsync(baslik["Bearer ".Length..].Trim());
        if (kullaniciId is null) return AuthenticateResult.Fail("Geçersiz veya silinmiş erişim anahtarı.");

        var kullanici = await userManager.FindByIdAsync(kullaniciId);
        if (kullanici is null) return AuthenticateResult.Fail("Anahtarın sahibi bulunamadı.");

        // Çerezle girişte oluşan kimlikle aynı bilgiler (id, e-posta, roller)
        var principal = await principalFactory.CreateAsync(kullanici);
        var kimlik = new ClaimsIdentity(principal.Claims, Sema);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(kimlik), Sema));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        await Response.WriteAsJsonAsync(new Models.Dtos.HataDto(
            "Erişim anahtarı gerekli. Hesabım > Erişim Anahtarları sayfasından anahtar oluşturup " +
            "\"Authorization: Bearer vk_...\" başlığıyla gönderin."));
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        await Response.WriteAsJsonAsync(new Models.Dtos.HataDto("Bu işlem için yetkiniz yok."));
    }
}
