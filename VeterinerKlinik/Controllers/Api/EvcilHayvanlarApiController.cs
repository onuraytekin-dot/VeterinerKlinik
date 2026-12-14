using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models.Dtos;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers.Api;

/// <summary>
/// Evcil hayvanlar ve aşı takvimi. Giriş gerekir.
/// Üye yalnızca kendi hayvanlarını görür; başkasının hayvanı için 404 döner (EvcilHayvanServisi filtreler).
/// </summary>
[Authorize]
[Route("api/evcilhayvanlar")]
public class EvcilHayvanlarApiController(EvcilHayvanServisi hayvanServisi) : ApiTemelController
{
    /// <summary>GET /api/evcilhayvanlar?tur=Kedi</summary>
    [HttpGet]
    [ProducesResponseType<List<EvcilHayvanDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Listele(string? tur)
    {
        var hayvanlar = await hayvanServisi.ListeleAsync(Kim);
        var sonuc = hayvanlar
            .Where(h => string.IsNullOrWhiteSpace(tur) || string.Equals(h.Tur, tur.Trim(), StringComparison.CurrentCultureIgnoreCase))
            .Select(h => h.ToDto())
            .ToList();
        return Ok(sonuc);
    }

    /// <summary>GET /api/evcilhayvanlar/1</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<EvcilHayvanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Getir(int id)
    {
        var hayvan = await hayvanServisi.GetirAsync(id, Kim);
        return hayvan is null ? Bulunamadi("Evcil hayvan bulunamadı.") : Ok(hayvan.ToDto());
    }

    /// <summary>
    /// Hayvanın aşı geçmişi, yaklaşan aşıları (varsayılan 60 gün) ve dozu geciken aşıları.
    /// GET /api/evcilhayvanlar/1/asilar?yaklasanGun=90
    /// </summary>
    [HttpGet("{id:int}/asilar")]
    [ProducesResponseType<AsiTakvimiDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<HataDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Asilar(int id, int yaklasanGun = 60)
    {
        if (yaklasanGun is < 1 or > 365) return Hatali("yaklasanGun 1 ile 365 arasında olmalıdır.");

        var takvim = await hayvanServisi.AsiTakvimiAsync(id, Kim, yaklasanGun);
        return takvim is null ? Bulunamadi("Evcil hayvan bulunamadı.") : Ok(takvim.ToDto());
    }
}
