using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Models;

/// <summary>
/// Kliniğin haftalık çalışma saatleri. Haftanın her günü için bir satır tutulur.
/// </summary>
public class CalismaSaati
{
    public int Id { get; set; }

    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; }

    [Display(Name = "Açılış Saati")]
    public TimeOnly AcilisSaati { get; set; }

    [Display(Name = "Kapanış Saati")]
    public TimeOnly KapanisSaati { get; set; }

    [Display(Name = "Kapalı mı?")]
    public bool KapaliMi { get; set; }
}
