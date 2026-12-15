using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers;

/// <summary>
/// Kullanıcının MCP istemcisi / REST API için kişisel erişim anahtarlarını yönettiği sayfa.
/// Her kullanıcı yalnızca kendi anahtarlarını görür ve siler.
/// </summary>
[Authorize]
public class ErisimAnahtarlariController(ErisimAnahtariServisi anahtarServisi) : Controller
{
    private string KullaniciId => IstekSahibi.From(User).KullaniciId;

    // GET: /ErisimAnahtarlari
    public async Task<IActionResult> Index()
    {
        ViewBag.McpAdresi = $"{Request.Scheme}://{Request.Host}/mcp";
        return View(await anahtarServisi.ListeleAsync(KullaniciId));
    }

    // POST: /ErisimAnahtarlari/Olustur
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Olustur(string ad)
    {
        var (_, anahtar, hata) = await anahtarServisi.OlusturAsync(KullaniciId, ad);
        if (hata is not null) TempData["Hata"] = hata;
        else TempData["YeniAnahtar"] = anahtar; // yalnızca bir kez gösterilir, veritabanında özeti var
        return RedirectToAction(nameof(Index));
    }

    // POST: /ErisimAnahtarlari/Sil/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Sil(int id)
    {
        if (!await anahtarServisi.SilAsync(id, KullaniciId)) return NotFound();
        TempData["Basari"] = "Anahtar silindi; bu anahtarla yapılan istekler artık reddedilecek.";
        return RedirectToAction(nameof(Index));
    }
}
