using System.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models;
using VeterinerKlinik.Models.ViewModels;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers;

/// <summary>
/// Ana sayfa rolüne göre değişir:
/// Ziyaretçi → tanıtım, hizmetler, veterinerler, çalışma saatleri;
/// Üye → kendi hayvanları, aşı uyarıları, randevuları;
/// Veteriner → veteriner paneli; Admin → yönetim paneli.
/// </summary>
public class HomeController(
    KlinikServisi klinik,
    EvcilHayvanServisi hayvanServisi,
    RandevuServisi randevuServisi,
    UserManager<ApplicationUser> userManager) : Controller
{
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return View(new ZiyaretciAnaSayfaViewModel
            {
                Hizmetler = await klinik.HizmetleriListeleAsync(),
                Veterinerler = await klinik.VeterinerleriListeleAsync(),
                CalismaSaatleri = await klinik.CalismaSaatleriAsync(),
            });
        }

        var kim = IstekSahibi.From(User);
        if (kim.AdminMi) return RedirectToAction("Index", "Yonetim");
        // Hesabı bir veteriner kaydına bağlı değilse panele yönlendirme (panel buraya geri yönlendirirdi)
        if (kim.VeterinerMi && await randevuServisi.VeterinerIdAsync(kim) is not null)
            return RedirectToAction("Index", "VeterinerPaneli");

        var simdi = DateTime.Now;
        var hayvanlar = await hayvanServisi.ListeleAsync(kim);
        var randevular = await randevuServisi.ListeleAsync(kim);
        return View("UyeAnaSayfa", new UyeAnaSayfaViewModel
        {
            AdSoyad = (await userManager.GetUserAsync(User))?.AdSoyad ?? User.Identity.Name ?? "",
            Hayvanlar = hayvanlar.Select(h => EvcilHayvanServisi.AsiTakvimiHesapla(h)).ToList(),
            YaklasanRandevular = randevular
                .Where(r => r.BaslangicZamani > simdi && r.Durum is RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi)
                .OrderBy(r => r.BaslangicZamani).Take(4).ToList(),
            SonMuayeneler = randevular
                .Where(r => r.Durum == RandevuDurumu.Tamamlandi)
                .OrderByDescending(r => r.BaslangicZamani).Take(3).ToList(),
            CalismaSaatleri = await klinik.CalismaSaatleriAsync(),
        });
    }

    // GET: /Home/Durum/404  (UseStatusCodePagesWithReExecute buraya yönlendirir)
    [Route("Home/Durum/{kod:int}")]
    public IActionResult Durum(int kod)
    {
        ViewBag.Kod = kod;
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
