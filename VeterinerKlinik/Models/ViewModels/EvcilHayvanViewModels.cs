using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VeterinerKlinik.Models.ViewModels;

/// <summary>Evcil hayvan ekleme/düzenleme formu (fotoğraf yükleme dahil).</summary>
public class EvcilHayvanFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hayvanın adı zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla 50 karakter olabilir.")]
    [Display(Name = "Adı")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür seçiniz.")]
    [StringLength(50)]
    [Display(Name = "Türü")]
    public string Tur { get; set; } = string.Empty;

    [StringLength(50)]
    [Display(Name = "Irkı")]
    public string? Irk { get; set; }

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [DataType(DataType.Date)]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly? DogumTarihi { get; set; }

    [Required(ErrorMessage = "Kilo zorunludur.")]
    [Range(0.01, 500, ErrorMessage = "Kilo 0,01 ile 500 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public double? Kilo { get; set; }

    [Display(Name = "Fotoğraf")]
    public IFormFile? Fotograf { get; set; }

    public string? MevcutFotografYolu { get; set; }

    // Yalnızca Admin hayvanın sahibini seçebilir
    [Display(Name = "Sahibi")]
    public string? SahipId { get; set; }
    public List<SelectListItem> SahipSecenekleri { get; set; } = [];

    public static readonly string[] Turler = ["Kedi", "Köpek", "Kuş", "Tavşan", "Hamster", "Balık", "Sürüngen", "Diğer"];
}
