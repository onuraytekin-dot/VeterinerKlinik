using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Models;

/// <summary>
/// Hekimin haftalık müsaitlik aralığı. Örn: Pazartesi 09:00 - 13:00.
/// Hayvan sahipleri yalnızca bu aralıklara randevu alabilir.
/// </summary>
public class VeterinerMusaitlik
{
    public int Id { get; set; }

    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; }

    [Display(Name = "Başlangıç Saati")]
    public TimeOnly BaslangicSaati { get; set; }

    [Display(Name = "Bitiş Saati")]
    public TimeOnly BitisSaati { get; set; }
}
