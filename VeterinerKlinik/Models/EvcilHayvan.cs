using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Models;

/// <summary>
/// Hayvan sahibine (Üye) ait evcil hayvan.
/// SahipId, yetkilendirmede kullanılır: bir üye yalnızca kendi hayvanlarını görebilir.
/// </summary>
public class EvcilHayvan
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hayvanın adı zorunludur.")]
    [StringLength(50)]
    [Display(Name = "Adı")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür zorunludur.")]
    [StringLength(50)]
    [Display(Name = "Türü")]
    public string Tur { get; set; } = string.Empty;   // Kedi, Köpek, Kuş ...

    [StringLength(50)]
    [Display(Name = "Irkı")]
    public string? Irk { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly DogumTarihi { get; set; }

    [Range(0.01, 500, ErrorMessage = "Kilo 0,01 ile 500 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public double Kilo { get; set; }

    [StringLength(260)]
    [Display(Name = "Fotoğraf")]
    public string? FotografYolu { get; set; }

    // Sahibi (Identity kullanıcısı)
    [Required]
    public string SahipId { get; set; } = string.Empty;
    public ApplicationUser? Sahip { get; set; }

    public ICollection<AsiKaydi> AsiKayitlari { get; set; } = new List<AsiKaydi>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
