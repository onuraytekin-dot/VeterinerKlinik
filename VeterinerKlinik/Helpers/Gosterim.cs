using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VeterinerKlinik.Helpers;

/// <summary>
/// Görünümlerde (View) kullanılan biçimlendirme yardımcıları: para, gün adı vb.
/// </summary>
public static class Gosterim
{
    private static readonly CultureInfo Tr = new("tr-TR");

    /// <summary>750.5 -> "750,50 ₺"</summary>
    public static string Para(decimal tutar) => tutar.ToString("N2", Tr) + " ₺";

    /// <summary>DayOfWeek.Monday -> "Pazartesi"</summary>
    public static string GunAdi(DayOfWeek gun) => Tr.DateTimeFormat.GetDayName(gun);

    /// <summary>Pazartesi'den başlayan gün seçim listesi (açılır liste için).</summary>
    public static IEnumerable<SelectListItem> GunSecenekleri() =>
        HaftaGunleri.Select(g => new SelectListItem(GunAdi(g), ((int)g).ToString()));

    /// <summary>Türkiye'de hafta Pazartesi başlar; DayOfWeek ise Pazar (0) ile başlar.</summary>
    public static readonly DayOfWeek[] HaftaGunleri =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    ];

    /// <summary>Sıralama için: Pazartesi=0 ... Pazar=6</summary>
    public static int GunSirasi(DayOfWeek gun) => ((int)gun + 6) % 7;
}
