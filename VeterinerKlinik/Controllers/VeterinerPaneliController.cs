using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers;

/// <summary>
/// Veterinerin günlük çalışma ekranı: bugünkü randevular, onay bekleyenler, muayene notu bekleyenler.
/// Veteriner yalnızca kendi randevularını görür (RandevuServisi filtreler); Admin tüm hekimlerinkini.
/// </summary>
[Authorize(Roles = $"{Roller.Veteriner},{Roller.Admin}")]
public class VeterinerPaneliController(RandevuServisi randevuServisi) : Controller
{
    public async Task<IActionResult> Index()
    {
        var kim = IstekSahibi.From(User);
        if (kim.VeterinerMi && !kim.AdminMi && await randevuServisi.VeterinerIdAsync(kim) is null)
        {
            TempData["Hata"] = "Hesabınız henüz bir veteriner kaydına bağlanmamış. Lütfen yöneticiye başvurun.";
            return RedirectToAction("Index", "Home");
        }
        return View(await randevuServisi.PanelAsync(kim));
    }
}
