using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VeterinerKlinik.Models;

public enum RandevuDurumu
{
    [Display(Name = "Bekliyor")] Bekliyor = 0,
    [Display(Name = "Onaylandı")] Onaylandi = 1,
    [Display(Name = "Reddedildi")] Reddedildi = 2,
    [Display(Name = "Tamamlandı")] Tamamlandi = 3,
    [Display(Name = "İptal Edildi")] IptalEdildi = 4
}

/// <summary>
/// Evcil hayvan için bir hekimden belirli bir hizmete alınan randevu.
/// Süre ve ücret, randevu anındaki değerleriyle kopyalanır; hizmetin fiyatı sonradan
/// değişse bile eski randevuların ücreti (ve ciro raporu) bozulmaz.
/// </summary>
public class Randevu
{
    public int Id { get; set; }

    public int EvcilHayvanId { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }

    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    public int HizmetId { get; set; }
    public Hizmet? Hizmet { get; set; }

    [Display(Name = "Tarih / Saat")]
    public DateTime BaslangicZamani { get; set; }

    [Display(Name = "Süre (dk)")]
    public int SureDakika { get; set; }

    [DataType(DataType.Currency)]
    [Display(Name = "Ücret (₺)")]
    public decimal Ucret { get; set; }

    [Display(Name = "Durum")]
    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;

    [StringLength(500)]
    [Display(Name = "Sahibin Notu")]
    public string? SahipNotu { get; set; }

    // Randevu tamamlandığında hekimin girdiği muayene notu
    [StringLength(2000)]
    [Display(Name = "Muayene Notu")]
    public string? MuayeneNotu { get; set; }

    // Veteriner/Admin randevuyu reddederken yazdığı açıklama (sahibe gösterilir)
    [StringLength(500)]
    [Display(Name = "Red Nedeni")]
    public string? RedNedeni { get; set; }

    [Display(Name = "Oluşturulma")]
    public DateTime OlusturulmaZamani { get; set; } = DateTime.Now;

    // Veritabanında tutulmaz, hesaplanır: çakışma kontrolünde kullanılır
    [NotMapped]
    public DateTime BitisZamani => BaslangicZamani.AddMinutes(SureDakika);
}
