using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models;
using VeterinerKlinik.Models.Dtos;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers.Api;

/// <summary>
/// Randevular. Giriş gerekir. Admin tüm randevuları, veteriner kendi randevularını,
/// üye kendi hayvanlarının randevularını görür (RandevuServisi filtreler).
/// Tüm iş kuralları (çakışma, müsaitlik, onay) MVC sayfalarıyla aynı servisten gelir.
/// </summary>
[Authorize]
[Route("api/randevular")]
public class RandevularApiController(RandevuServisi randevuServisi) : ApiTemelController
{
    /// <summary>
    /// GET /api/randevular?durum=Bekliyor&amp;baslangic=2026-12-01&amp;bitis=2026-12-31&amp;veterinerId=1&amp;evcilHayvanId=2
    /// </summary>
    [HttpGet]
    [ProducesResponseType<List<RandevuDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Listele(RandevuDurumu? durum, DateOnly? baslangic, DateOnly? bitis,
                                             int? veterinerId, int? evcilHayvanId)
    {
        if (baslangic > bitis) return Hatali("baslangic tarihi bitis tarihinden sonra olamaz.");

        var randevular = await randevuServisi.ListeleAsync(Kim,
            new RandevuFiltresi(durum, baslangic, bitis, veterinerId, evcilHayvanId));
        return Ok(randevular.Select(r => r.ToDto()).ToList());
    }

    /// <summary>GET /api/randevular/5</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<RandevuDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Getir(int id)
    {
        var randevu = await randevuServisi.GetirAsync(id, Kim);
        return randevu is null ? Bulunamadi("Randevu bulunamadı.") : Ok(randevu.ToDto());
    }

    /// <summary>
    /// Yeni randevu oluşturur ("Bekliyor" durumunda). Başarılıysa 201 Created ve Location başlığı döner;
    /// saat uygun değilse 400 ve nedeni döner.
    /// POST /api/randevular  { "evcilHayvanId": 1, "hizmetId": 1, "veterinerId": 1, "baslangic": "2026-12-16T10:00", "sahipNotu": "..." }
    /// </summary>
    [HttpPost]
    [Authorize(Roles = $"{Roller.Uye},{Roller.Admin}")]
    [ProducesResponseType<RandevuDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<HataDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Olustur(RandevuOlusturDto dto)
    {
        // Zorunlu alanlar [ApiController] tarafından zaten kontrol edildi (eksikse otomatik 400)
        var sonuc = await randevuServisi.OlusturAsync(Kim, dto.EvcilHayvanId!.Value, dto.HizmetId!.Value,
            dto.VeterinerId!.Value, dto.Baslangic!.Value, dto.SahipNotu);
        if (!sonuc.Basarili) return Hatali(sonuc.Hata!);

        var randevu = await randevuServisi.GetirAsync(sonuc.Randevu!.Id, Kim);
        return CreatedAtAction(nameof(Getir), new { id = randevu!.Id }, randevu.ToDto());
    }

    /// <summary>POST /api/randevular/5/iptal (randevu sahibi veya Admin)</summary>
    [HttpPost("{id:int}/iptal")]
    [ProducesResponseType<RandevuDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<HataDto>(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Iptal(int id) =>
        DurumDegistir(id, () => randevuServisi.IptalEtAsync(id, Kim));

    /// <summary>POST /api/randevular/5/onayla (Admin veya randevunun veterineri)</summary>
    [HttpPost("{id:int}/onayla")]
    [Authorize(Roles = $"{Roller.Veteriner},{Roller.Admin}")]
    [ProducesResponseType<RandevuDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<HataDto>(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Onayla(int id) =>
        DurumDegistir(id, () => randevuServisi.OnaylaAsync(id, Kim));

    /// <summary>POST /api/randevular/5/reddet  { "neden": "..." } (Admin veya randevunun veterineri)</summary>
    [HttpPost("{id:int}/reddet")]
    [Authorize(Roles = $"{Roller.Veteriner},{Roller.Admin}")]
    [ProducesResponseType<RandevuDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<HataDto>(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Reddet(int id, RedDto? dto) =>
        DurumDegistir(id, () => randevuServisi.ReddetAsync(id, Kim, dto?.Neden));

    /// <summary>
    /// Randevu görünmüyorsa 404; görünüyor ama işlem kurala takılıyorsa 400 (nedeniyle); başarılıysa 200.
    /// </summary>
    private async Task<IActionResult> DurumDegistir(int id, Func<Task<RandevuSonucu>> islem)
    {
        var mevcut = await randevuServisi.GetirAsync(id, Kim);
        if (mevcut is null) return Bulunamadi("Randevu bulunamadı.");

        var sonuc = await islem();
        if (!sonuc.Basarili)
            return sonuc.Hata == "Randevu bulunamadı." ? Bulunamadi(sonuc.Hata) : Hatali(sonuc.Hata!);

        var guncel = await randevuServisi.GetirAsync(id, Kim);
        return Ok(guncel!.ToDto());
    }
}

public record RedDto(string? Neden);
