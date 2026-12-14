using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models.Dtos;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers.Api;

/// <summary>
/// REST API controller'larının ortak tabanı.
/// [ApiController]: model doğrulaması başarısızsa action çalışmadan otomatik 400 döner,
/// gövde (body) JSON'dan okunur.
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiTemelController : ControllerBase
{
    /// <summary>İsteği yapan kullanıcı (servis katmanına yetki kontrolü için verilir).</summary>
    protected IstekSahibi Kim => IstekSahibi.From(User);

    protected NotFoundObjectResult Bulunamadi(string mesaj) => NotFound(new HataDto(mesaj));

    protected BadRequestObjectResult Hatali(string mesaj) => BadRequest(new HataDto(mesaj));
}
