using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models;
using VeterinerKlinik.Models.ViewModels;

namespace VeterinerKlinik.Controllers;

/// <summary>
/// Üye olma, giriş ve çıkış işlemleri.
/// UserManager: kullanıcı oluşturma / rol atama, SignInManager: oturum açma / kapatma.
/// </summary>
public class HesapController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager) : Controller
{
    // GET: /Hesap/Kayit
    [HttpGet]
    public IActionResult Kayit()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View();
    }

    // POST: /Hesap/Kayit
    [HttpPost]
    [ValidateAntiForgeryToken] // Sahte site üzerinden form gönderimini (CSRF) engeller
    public async Task<IActionResult> Kayit(KayitViewModel model)
    {
        // Sunucu tarafı doğrulama: tarayıcıdaki JavaScript kapatılsa bile kurallar burada kontrol edilir
        if (!ModelState.IsValid) return View(model);

        var kullanici = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            AdSoyad = model.AdSoyad
        };

        // Şifre veritabanına düz metin olarak değil, özetlenmiş (hash) olarak kaydedilir
        var sonuc = await userManager.CreateAsync(kullanici, model.Sifre);
        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
                ModelState.AddModelError(string.Empty, HataMesajiCevir(hata));
            return View(model);
        }

        // Kendi kendine kayıt olan herkes "Üye" (hayvan sahibi) rolünü alır
        await userManager.AddToRoleAsync(kullanici, Roller.Uye);
        await signInManager.SignInAsync(kullanici, isPersistent: false);

        TempData["Basari"] = $"Hoş geldiniz, {kullanici.AdSoyad}! Kaydınız oluşturuldu.";
        return RedirectToAction("Index", "Home");
    }

    // GET: /Hesap/Giris
    [HttpGet]
    public IActionResult Giris(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    // POST: /Hesap/Giris
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Giris(GirisViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(model);

        var sonuc = await signInManager.PasswordSignInAsync(
            model.Email, model.Sifre, model.BeniHatirla, lockoutOnFailure: false);

        if (!sonuc.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "E-posta veya şifre hatalı.");
            return View(model);
        }

        // Url.IsLocalUrl: başka bir siteye yönlendirme saldırısını (open redirect) engeller
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }

    // POST: /Hesap/Cikis
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cikis()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    // GET: /Hesap/ErisimEngellendi  (rolü yetmeyen kullanıcı buraya yönlendirilir)
    [HttpGet]
    public IActionResult ErisimEngellendi() => View();

    /// <summary>Identity'nin İngilizce hata mesajlarını Türkçeye çevirir.</summary>
    private static string HataMesajiCevir(IdentityError hata) => hata.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Bu e-posta adresiyle zaten bir hesap var.",
        "InvalidEmail" => "Geçersiz e-posta adresi.",
        "PasswordTooShort" => "Şifre çok kısa.",
        _ => hata.Description
    };
}
