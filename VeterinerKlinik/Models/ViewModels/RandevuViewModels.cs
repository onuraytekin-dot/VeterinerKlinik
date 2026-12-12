using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VeterinerKlinik.Models.ViewModels;

/// <summary>Randevu alma / düzenleme formu.</summary>
public class RandevuFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Evcil hayvan seçiniz.")]
    [Display(Name = "Evcil Hayvan")]
    public int? EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "Hizmet seçiniz.")]
    [Display(Name = "Hizmet")]
    public int? HizmetId { get; set; }

    [Required(ErrorMessage = "Veteriner seçiniz.")]
    [Display(Name = "Veteriner")]
    public int? VeterinerId { get; set; }

    [Required(ErrorMessage = "Tarih seçiniz.")]
    [DataType(DataType.Date)]
    [Display(Name = "Tarih")]
    public DateOnly? Tarih { get; set; }

    [Required(ErrorMessage = "Saat seçiniz.")]
    [DataType(DataType.Time)]
    [Display(Name = "Saat")]
    public TimeOnly? Saat { get; set; }

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")]
    [Display(Name = "Notunuz (şikayet, istek vb.)")]
    public string? SahipNotu { get; set; }

    // Açılır listeler (controller doldurur)
    public List<SelectListItem> HayvanSecenekleri { get; set; } = [];
    public List<SelectListItem> HizmetSecenekleri { get; set; } = [];
    public List<SelectListItem> VeterinerSecenekleri { get; set; } = [];

    // Düzenleme ekranında değiştirilemeyen bilgiler
    public string? HayvanAdi { get; set; }
    public string? HizmetAdi { get; set; }
}
