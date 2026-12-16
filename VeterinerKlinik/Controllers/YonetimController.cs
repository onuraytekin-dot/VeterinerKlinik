using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers;

/// <summary>Admin paneli: özet, üyeler ve klinik çalışma saatleri. Yalnızca Admin.</summary>
[Authorize(Roles = Roller.Admin)]
public class YonetimController(KlinikServisi klinik, RandevuServisi randevuServisi) : Controller
{
    // GET: /Yonetim
    public async Task<IActionResult> Index()
    {
        ViewBag.OnayBekleyenler = (await randevuServisi.PanelAsync(IstekSahibi.From(User))).OnayBekleyen.Take(5).ToList();
        return View(await klinik.YonetimOzetiAsync());
    }

    // GET: /Yonetim/Uyeler?arama=zeynep
    public async Task<IActionResult> Uyeler(string? arama)
    {
        ViewBag.Arama = arama;
        return View(await klinik.KullanicilariListeleAsync(arama));
    }

    // GET: /Yonetim/CalismaSaatleri
    public async Task<IActionResult> CalismaSaatleri() => View(await klinik.CalismaSaatleriAsync());

    // POST: /Yonetim/CalismaSaatleri
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CalismaSaatleri(List<CalismaSaati> saatler)
    {
        // Yalnızca gün, açılış, kapanış ve kapalı bilgisi kullanılır (Id vb. formdan alınmaz)
        var temiz = saatler.Select(s => new CalismaSaati
        {
            Gun = s.Gun, AcilisSaati = s.AcilisSaati, KapanisSaati = s.KapanisSaati, KapaliMi = s.KapaliMi,
        }).ToList();

        if (!ModelState.IsValid)
        {
            ModelState.AddModelError("", "Lütfen saatleri SS:dd biçiminde girin.");
            return View(temiz);
        }

        var (hatalar, disaKalan) = await klinik.CalismaSaatleriniGuncelleAsync(temiz);
        if (hatalar.Count > 0)
        {
            foreach (var h in hatalar) ModelState.AddModelError("", h);
            return View(temiz);
        }

        TempData["Basari"] = "Klinik çalışma saatleri güncellendi. Yeni randevular bu saatlere göre alınacak.";
        if (disaKalan > 0)
            TempData["Uyari"] = $"Dikkat: Yeni saatlerin dışında kalan {disaKalan} adet gelecek randevu var. " +
                                "Bu randevular iptal edilmedi; Randevular sayfasından kontrol edip gerekirse hasta sahipleriyle görüşün.";
        return RedirectToAction(nameof(CalismaSaatleri));
    }
}
