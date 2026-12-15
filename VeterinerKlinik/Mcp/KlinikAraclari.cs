using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using VeterinerKlinik.Helpers;
using VeterinerKlinik.Models;
using VeterinerKlinik.Models.Dtos;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Mcp;

/// <summary>
/// MCP sunucusunun araçları (tools). Bir yapay zekâ istemcisi (Claude Desktop, MCP Inspector vb.)
/// bu araçları çağırarak klinikle konuşabilir: "Pamuk'un aşısı ne zaman?", "Yarın muayene için boş saat var mı?",
/// "Karabaş'a Cuma 10:00'a randevu al".
///
/// - İş kuralları yeniden yazılmaz: MVC ve REST API'nin kullandığı servisler (RandevuServisi,
///   EvcilHayvanServisi, KlinikServisi) aynen kullanılır.
/// - /mcp uç noktası yalnızca kişisel erişim anahtarıyla çağrılabilir (Program.cs); araçlar isteği yapan
///   kullanıcıyı anahtardan öğrenir ve servisler yalnızca o kullanıcının verisini döndürür.
/// - Hata durumunda McpException fırlatılır; mesajı istemciye (yapay zekâya) iletilir.
/// </summary>
[McpServerToolType]
public class KlinikAraclari(
    IHttpContextAccessor http,
    KlinikServisi klinik,
    RandevuServisi randevuServisi,
    EvcilHayvanServisi hayvanServisi)
{
    private IstekSahibi Kim => IstekSahibi.From(http.HttpContext?.User
        ?? throw new McpException("Kimlik doğrulanamadı."));

    // ============================== Araçlar ==============================

    [McpServerTool(Name = "klinik_bilgisi", Title = "Hizmetler ve veterinerler", ReadOnly = true)]
    [Description("Kliniğin hizmetlerini (süre ve ücretiyle) ve veterinerleri (uzmanlıkları, verdikleri hizmetler, çalışma saatleri) listeler. " +
                 "Hangi hizmet ya da hekim adının kullanılacağını öğrenmek için önce bu aracı çağırın.")]
    public Task<object> KlinikBilgisi() => Guvenli(async () =>
    {
        var hizmetler = await klinik.HizmetleriListeleAsync();
        var veterinerler = await klinik.VeterinerleriListeleAsync();
        return new
        {
            Hizmetler = hizmetler.Select(h => h.ToDto()),
            Veterinerler = veterinerler.Select(v => v.ToDto()),
        };
    });

    [McpServerTool(Name = "uygun_saatler", Title = "Uygun randevu saatleri", ReadOnly = true)]
    [Description("Belirli bir gün ve hizmet için boş randevu saatlerini hekimlere göre listeler. " +
                 "Hekimin çalışma saatleri, kliniğin açık olduğu saatler, mevcut randevular ve hizmetin süresi hesaba katılır.")]
    public Task<object> UygunSaatler(
        [Description("Hizmet adı veya numarası, örn. \"Genel Muayene\", \"aşı\" ya da 1")] string hizmet,
        [Description("Tarih: 2026-12-16, 16.12.2026, \"bugün\" veya \"yarın\"")] string tarih,
        [Description("İsteğe bağlı hekim adı veya numarası, örn. \"Ayşe\"")] string? veteriner = null) => Guvenli(async () =>
    {
        var h = await HizmetBulAsync(hizmet);
        var gun = TarihCoz(tarih);
        if (gun < Bugun) throw new McpException("Geçmiş bir tarih için uygun saat sorgulanamaz.");
        int? vetId = veteriner is null ? null : (await VeterinerBulAsync(veteriner)).Id;

        var uygunlar = (await randevuServisi.UygunSaatlerAsync(h.Id, gun, vetId))
            .Where(u => u.Saatler.Count > 0).ToList();

        return new
        {
            Hizmet = h.Ad,
            h.SureDakika,
            Ucret = Gosterim.Para(h.Ucret),
            Tarih = $"{Gosterim.Tarih(gun)} {Gosterim.GunAdi(gun.DayOfWeek)}",
            Mesaj = uygunlar.Count == 0
                ? "Bu gün için uygun saat yok. Klinik kapalı olabilir, hekimler çalışmıyor olabilir ya da tüm saatler dolu olabilir; başka bir gün deneyin."
                : $"{uygunlar.Count} hekimde toplam {uygunlar.Sum(u => u.Saatler.Count)} boş başlangıç saati var.",
            Veterinerler = uygunlar.Select(u => new
            {
                u.VeterinerId,
                u.AdSoyad,
                Saatler = u.Saatler.Select(s => s.ToString("HH:mm")),
            }),
        };
    });

    [McpServerTool(Name = "asi_takvimi", Title = "Aşı takvimi", ReadOnly = true)]
    [Description("Evcil hayvan(lar)ınızın aşı geçmişini, önümüzdeki günlerde yapılması gereken aşıları ve dozu gecikmiş aşıları gösterir. " +
                 "Hayvan adı verilmezse tüm hayvanlarınız için döner.")]
    public Task<object> AsiTakvimi(
        [Description("İsteğe bağlı hayvan adı, örn. \"Pamuk\"")] string? hayvan = null,
        [Description("Kaç gün içindeki aşılar \"yaklaşan\" sayılsın (1-365, varsayılan 60)")] int yaklasanGun = 60) => Guvenli(async () =>
    {
        if (yaklasanGun is < 1 or > 365) throw new McpException("yaklasanGun 1 ile 365 arasında olmalıdır.");

        var hayvanlar = string.IsNullOrWhiteSpace(hayvan)
            ? await hayvanServisi.ListeleAsync(Kim)
            : await HayvanlariBulAsync(hayvan);
        if (hayvanlar.Count == 0) throw new McpException("Kayıtlı evcil hayvanınız yok.");

        return hayvanlar.Select(x =>
        {
            var t = EvcilHayvanServisi.AsiTakvimiHesapla(x, yaklasanGun);
            return new
            {
                Hayvan = $"{x.Ad} ({x.Tur})",
                Ozet = t.Geciken.Count > 0
                    ? $"DİKKAT: {t.Geciken.Count} aşının dozu gecikmiş: {string.Join(", ", t.Geciken.Select(a => $"{a.AsiAdi} ({Gosterim.Tarih(a.SonrakiDozTarihi!.Value)})"))}."
                    : t.Yaklasan.Count > 0
                        ? $"{yaklasanGun} gün içinde yapılacak aşı: {string.Join(", ", t.Yaklasan.Select(a => $"{a.AsiAdi} ({Gosterim.Tarih(a.SonrakiDozTarihi!.Value)})"))}."
                        : "Gecikmiş veya yaklaşan aşı yok.",
                Takvim = t.ToDto(),
            };
        }).ToList();
    });

    [McpServerTool(Name = "randevularim", Title = "Randevularım", ReadOnly = true)]
    [Description("Randevularınızı yeniden eskiye listeler (en fazla 20). Duruma göre süzülebilir.")]
    public Task<object> Randevularim(
        [Description("İsteğe bağlı durum: Bekliyor, Onaylandi, Reddedildi, Tamamlandi, IptalEdildi")] string? durum = null) => Guvenli(async () =>
    {
        RandevuDurumu? d = null;
        if (!string.IsNullOrWhiteSpace(durum))
        {
            if (!Enum.TryParse<RandevuDurumu>(durum.Trim(), ignoreCase: true, out var x) || !Enum.IsDefined(x))
                throw new McpException($"Geçersiz durum: \"{durum}\". Geçerli değerler: {string.Join(", ", Enum.GetNames<RandevuDurumu>())}.");
            d = x;
        }
        var liste = await randevuServisi.ListeleAsync(Kim, d);
        return liste.Take(20).Select(r => r.ToDto()).ToList();
    });

    [McpServerTool(Name = "randevu_olustur", Title = "Randevu oluştur", ReadOnly = false, Destructive = false)]
    [Description("Evcil hayvanınız için yeni randevu oluşturur. Randevu \"Bekliyor\" durumunda oluşur; veteriner veya yönetici onaylar. " +
                 "Saat uygun değilse nedeni ve o gün için boş saatler döner. Hekim belirtilmezse o saatte boş olan ilk hekim seçilir.")]
    public Task<object> RandevuOlustur(
        [Description("Hayvanınızın adı, örn. \"Karabaş\"")] string hayvan,
        [Description("Hizmet adı veya numarası, örn. \"Genel Muayene\"")] string hizmet,
        [Description("Tarih: 2026-12-16, 16.12.2026, \"bugün\" veya \"yarın\"")] string tarih,
        [Description("Başlangıç saati, örn. \"10:30\"")] string saat,
        [Description("İsteğe bağlı hekim adı veya numarası")] string? veteriner = null,
        [Description("İsteğe bağlı not / şikayet (en fazla 500 karakter)")] string? not = null) => Guvenli(async () =>
    {
        var kim = Kim;
        var hayvanlar = await HayvanlariBulAsync(hayvan, yalnizcaKendi: true);
        if (hayvanlar.Count > 1) throw new McpException($"\"{hayvan}\" adında birden fazla hayvan var; adı tam yazın.");
        var hy = hayvanlar[0];
        var h = await HizmetBulAsync(hizmet);
        var gun = TarihCoz(tarih);
        var baslangic = gun.ToDateTime(SaatCoz(saat));
        if (not?.Length > 500) throw new McpException("Not en fazla 500 karakter olabilir.");

        int vetId;
        if (veteriner is not null)
        {
            vetId = (await VeterinerBulAsync(veteriner)).Id;
        }
        else
        {
            // Hekim seçilmediyse: o saatte boş olan ilk hekim
            var bos = (await randevuServisi.UygunSaatlerAsync(h.Id, gun))
                .FirstOrDefault(u => u.Saatler.Contains(TimeOnly.FromDateTime(baslangic)));
            if (bos is null)
                throw new McpException($"{Gosterim.Tarih(gun)} {baslangic:HH:mm} için \"{h.Ad}\" hizmetinde boş hekim yok. " +
                                       await BosSaatOnerisiAsync(h.Id, gun));
            vetId = bos.VeterinerId;
        }

        var sonuc = await randevuServisi.OlusturAsync(kim, hy.Id, h.Id, vetId, baslangic, not);
        if (!sonuc.Basarili)
            throw new McpException($"Randevu oluşturulamadı: {sonuc.Hata} {await BosSaatOnerisiAsync(h.Id, gun, vetId)}");

        var r = await randevuServisi.GetirAsync(sonuc.Randevu!.Id, kim);
        return new
        {
            Mesaj = $"Randevu oluşturuldu (#{r!.Id}). Durum: Bekliyor — veteriner onayladığında kesinleşecek.",
            Randevu = r.ToDto(),
        };
    });

    [McpServerTool(Name = "randevu_iptal", Title = "Randevu iptal", ReadOnly = false, Destructive = true)]
    [Description("Gelecekteki bekleyen veya onaylı bir randevunuzu iptal eder.")]
    public Task<object> RandevuIptal(
        [Description("Randevu numarası (randevularim aracındaki id)")] int randevuId) => Guvenli(async () =>
    {
        var sonuc = await randevuServisi.IptalEtAsync(randevuId, Kim);
        if (!sonuc.Basarili) throw new McpException(sonuc.Hata!);
        return new { Mesaj = $"Randevu #{randevuId} iptal edildi." };
    });

    // ============================== Yardımcılar ==============================

    /// <summary>
    /// Aracı çalıştırır; iş kuralı hatasında (McpException) mesajı olduğu gibi, "hata" işaretli sonuç olarak döndürür.
    /// Böylece yapay zekâ nedeni okuyup kullanıcıya açıklayabilir veya başka bir saat önerebilir.
    /// </summary>
    private static async Task<object> Guvenli(Func<Task<object>> islem)
    {
        try
        {
            return await islem();
        }
        catch (McpException e)
        {
            return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = e.Message }] };
        }
    }

    private static DateOnly Bugun => DateOnly.FromDateTime(DateTime.Today);

    private static readonly string[] TarihBicimleri = ["yyyy-MM-dd", "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy"];

    private static DateOnly TarihCoz(string metin)
    {
        var t = metin.Trim().ToLower(new CultureInfo("tr-TR"));
        if (t is "bugün" or "bugun") return Bugun;
        if (t is "yarın" or "yarin") return Bugun.AddDays(1);
        if (DateOnly.TryParseExact(metin.Trim(), TarihBicimleri, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d;
        throw new McpException($"Tarih anlaşılamadı: \"{metin}\". Örnek: 2026-12-16 veya 16.12.2026.");
    }

    private static TimeOnly SaatCoz(string metin)
    {
        if (TimeOnly.TryParseExact(metin.Trim().Replace('.', ':'), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var s))
            return s;
        throw new McpException($"Saat anlaşılamadı: \"{metin}\". Örnek: 10:30.");
    }

    private static bool Esit(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private static bool Icerir(string metin, string aranan) =>
        CultureInfo.CurrentCulture.CompareInfo.IndexOf(metin, aranan.Trim(), CompareOptions.IgnoreCase) >= 0;

    /// <summary>Numara, tam ad veya ad parçasıyla hizmet bulur. Birden fazla eşleşirse seçenekleri söyler.</summary>
    private async Task<Hizmet> HizmetBulAsync(string metin)
    {
        var tumu = await klinik.HizmetleriListeleAsync();
        var bulunan = int.TryParse(metin, out var id) ? tumu.Where(h => h.Id == id).ToList()
                    : tumu.Where(h => Esit(h.Ad, metin)).ToList() is { Count: > 0 } tam ? tam
                    : tumu.Where(h => Icerir(h.Ad, metin)).ToList();
        return bulunan.Count switch
        {
            1 => bulunan[0],
            0 => throw new McpException($"\"{metin}\" adlı hizmet bulunamadı. Hizmetler: {string.Join(", ", tumu.Select(h => h.Ad))}."),
            _ => throw new McpException($"\"{metin}\" birden fazla hizmetle eşleşiyor: {string.Join(", ", bulunan.Select(h => h.Ad))}."),
        };
    }

    private async Task<Veteriner> VeterinerBulAsync(string metin)
    {
        var tumu = await klinik.VeterinerleriListeleAsync();
        var bulunan = int.TryParse(metin, out var id) ? tumu.Where(v => v.Id == id).ToList()
                    : tumu.Where(v => Icerir(v.AdSoyad, metin.Replace("Dr.", "").Trim())).ToList();
        return bulunan.Count switch
        {
            1 => bulunan[0],
            0 => throw new McpException($"\"{metin}\" adlı veteriner bulunamadı. Veterinerler: {string.Join(", ", tumu.Select(v => v.AdSoyad))}."),
            _ => throw new McpException($"\"{metin}\" birden fazla veterinerle eşleşiyor: {string.Join(", ", bulunan.Select(v => v.AdSoyad))}."),
        };
    }

    /// <summary>
    /// Kullanıcının GÖREBİLDİĞİ hayvanlar içinde adla arar (üye: yalnızca kendi hayvanları).
    /// yalnizcaKendi: randevu alırken Admin/Veteriner bile yalnızca kendi hayvanını kullanabilir.
    /// </summary>
    private async Task<List<EvcilHayvan>> HayvanlariBulAsync(string ad, bool yalnizcaKendi = false)
    {
        var kim = Kim;
        var gorunen = await hayvanServisi.ListeleAsync(kim);
        if (yalnizcaKendi && !kim.AdminMi) gorunen = gorunen.Where(h => h.SahipId == kim.KullaniciId).ToList();

        var bulunan = gorunen.Where(h => Esit(h.Ad, ad)).ToList();
        if (bulunan.Count > 0) return bulunan;

        var kendi = gorunen.Where(h => h.SahipId == kim.KullaniciId).Select(h => h.Ad).ToList();
        throw new McpException($"\"{ad}\" adında bir evcil hayvanınız bulunamadı." +
            (kendi.Count > 0 ? $" Hayvanlarınız: {string.Join(", ", kendi)}." : " Henüz kayıtlı hayvanınız yok."));
    }

    /// <summary>Randevu alınamadığında yapay zekânın kullanıcıya önerebilmesi için o günün ilk boş saatleri.</summary>
    private async Task<string> BosSaatOnerisiAsync(int hizmetId, DateOnly gun, int? vetId = null)
    {
        if (gun < Bugun) return "";
        var uygun = (await randevuServisi.UygunSaatlerAsync(hizmetId, gun, vetId)).Where(u => u.Saatler.Count > 0).ToList();
        if (uygun.Count == 0) return "Bu gün için hiç boş saat yok; başka bir gün deneyin.";
        return "O gün için boş saatler: " + string.Join("; ", uygun.Select(u =>
            $"{u.AdSoyad}: {string.Join(", ", u.Saatler.Take(8).Select(s => s.ToString("HH:mm")))}{(u.Saatler.Count > 8 ? " ..." : "")}")) + ".";
    }
}
