using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinik.Models;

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

    /// <summary>Doğum tarihinden yaş metni: "2 yaş 3 ay" veya "5 aylık"</summary>
    public static string Yas(DateOnly dogum)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var ay = (bugun.Year - dogum.Year) * 12 + bugun.Month - dogum.Month;
        if (bugun.Day < dogum.Day) ay--;
        if (ay < 0) return "—";
        if (ay < 12) return $"{ay} aylık";
        return ay % 12 == 0 ? $"{ay / 12} yaş" : $"{ay / 12} yaş {ay % 12} ay";
    }

    /// <summary>Randevu durumunun Türkçe adı ve Bootstrap rozet rengi.</summary>
    public static (string Ad, string Css) Durum(Models.RandevuDurumu d) => d switch
    {
        Models.RandevuDurumu.Bekliyor => ("Bekliyor", "bg-warning text-dark"),
        Models.RandevuDurumu.Onaylandi => ("Onaylandı", "bg-success"),
        Models.RandevuDurumu.Reddedildi => ("Reddedildi", "bg-danger"),
        Models.RandevuDurumu.Tamamlandi => ("Tamamlandı", "bg-primary"),
        Models.RandevuDurumu.IptalEdildi => ("İptal Edildi", "bg-secondary"),
        _ => (d.ToString(), "bg-light text-dark")
    };

    /// <summary>12.12.2026 Cumartesi 14:30</summary>
    public static string TarihSaat(DateTime t) => t.ToString("dd.MM.yyyy dddd HH:mm", Tr);

    /// <summary>4.2 -> "4,2 kg"</summary>
    public static string Kilo(double kilo) => kilo.ToString("0.##", Tr) + " kg";

    /// <summary>01.12.2026 biçiminde tarih</summary>
    public static string Tarih(DateOnly? tarih) => tarih?.ToString("dd.MM.yyyy", Tr) ?? "—";

    /// <summary>Sıralama için: Pazartesi=0 ... Pazar=6</summary>
    public static int GunSirasi(DayOfWeek gun) => ((int)gun + 6) % 7;

    /// <summary>Kısa gün adı: Pzt, Sal, Çar, Per, Cum, Cmt, Paz.</summary>
    public static string GunKisa(DayOfWeek gun) =>
        new[] { "Paz", "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt" }[(int)gun];

    /// <summary>Fotoğrafı olmayan hayvanlar için türüne göre simge; bilinmeyen türde pati simgesi.</summary>
    public static Microsoft.AspNetCore.Html.IHtmlContent TurIkonu(string? tur) => new Microsoft.AspNetCore.Html.HtmlString(
        (tur?.Trim().ToLower(Tr)) switch
        {
            "kedi" => "🐱",
            "köpek" => "🐶",
            "kuş" => "🐦",
            "tavşan" => "🐰",
            "hamster" => "🐹",
            "balık" => "🐟",
            "kaplumbağa" => "🐢",
            _ => "<span class=\"pati text-primary\" aria-hidden=\"true\"></span>",
        });

    /// <summary>Hizmet adına göre simge (kart ve başlıklarda). Eşleşme yoksa stetoskop.</summary>
    public static string HizmetIkonu(string? ad)
    {
        var a = (ad ?? "").ToLower(Tr);
        return a.Contains("aşı") ? "💉"
             : a.Contains("diş") ? "🦷"
             : a.Contains("kısır") || a.Contains("ameliyat") || a.Contains("operasyon") || a.Contains("cerrah") ? "🏥"
             : a.Contains("tıraş") || a.Contains("bakım") || a.Contains("banyo") ? "✂️"
             : a.Contains("çip") ? "📡"
             : a.Contains("röntgen") || a.Contains("ultrason") || a.Contains("tahlil") || a.Contains("kan") ? "🔬"
             : "🩺";
    }

    /// <summary>Hekimin bir gündeki müsaitlik aralıkları, örn. "09:00–13:00, 14:00–18:00". Yoksa null.</summary>
    public static string? GunAraliklari(Veteriner v, DayOfWeek gun)
    {
        var araliklar = v.Musaitlikler.Where(m => m.Gun == gun).OrderBy(m => m.BaslangicSaati)
            .Select(m => $"{m.BaslangicSaati:HH\\:mm}–{m.BitisSaati:HH\\:mm}").ToList();
        return araliklar.Count == 0 ? null : string.Join(", ", araliklar);
    }

    /// <summary>"Bugün", "Yarın" ya da "21.12 Pazartesi".</summary>
    public static string GunEtiketi(DateOnly tarih)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        return tarih == bugun ? "Bugün"
             : tarih == bugun.AddDays(1) ? "Yarın"
             : $"{tarih:dd.MM} {GunAdi(tarih.DayOfWeek)}";
    }

    /// <summary>Ad soyadın baş harfleri, örn. "Dr. Ayşe Yılmaz" → "AY".</summary>
    public static string BasHarfler(string adSoyad) =>
        string.Concat(adSoyad.Replace("Dr.", "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(p => char.ToUpper(p[0], Tr)));
}
