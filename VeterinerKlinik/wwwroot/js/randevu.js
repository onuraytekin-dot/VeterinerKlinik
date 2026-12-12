// Randevu formu: hizmet veya tarih değişince uygun hekim/saatleri sunucudan (JSON) getirir.
// Kullanıcı bir saat butonuna tıklarsa Veteriner ve Saat alanları otomatik doldurulur.
// Kullanıcı saati elle de girebilir; uygun değilse sunucu nedenini açıklayan bir uyarı döner.
$(function () {
    const $form = $('#randevu-formu');
    if ($form.length === 0) return;

    const uygunUrl = $form.data('uygun-url');
    const veterinerUrl = $form.data('veteriner-url');
    const $hizmet = $('#HizmetId');
    const $tarih = $('#Tarih');
    const $veteriner = $('#VeterinerId');
    const $saat = $('#Saat');
    const $panel = $('#uygun-saatler');

    // Hizmet değişince yalnızca o hizmeti veren hekimleri listele
    function veterinerleriYukle() {
        const hizmetId = $hizmet.val();
        const secili = $veteriner.val();
        $veteriner.empty().append('<option value="">-- Veteriner seçiniz --</option>');
        if (!hizmetId) return;

        $.getJSON(veterinerUrl, { hizmetId: hizmetId }, function (liste) {
            liste.forEach(function (v) {
                $veteriner.append($('<option>').val(v.id).text(v.adSoyad));
            });
            $veteriner.val(secili);
        });
    }

    // Seçilen gün ve hizmet için boş saatleri buton olarak göster
    function uygunSaatleriYukle() {
        const hizmetId = $hizmet.val();
        const tarih = $tarih.val();
        if (!hizmetId || !tarih) {
            $panel.html('<p class="text-muted small mb-0">Uygun saatleri görmek için hizmet ve tarih seçin.</p>');
            return;
        }

        $panel.html('<p class="text-muted small mb-0">Yükleniyor...</p>');
        $.getJSON(uygunUrl, { hizmetId: hizmetId, tarih: tarih }, function (liste) {
            if (liste.length === 0) {
                $panel.html('<div class="alert alert-warning mb-0">Bu tarihte seçilen hizmet için boş saat yok. Lütfen başka bir gün seçin.</div>');
                return;
            }
            $panel.empty();
            liste.forEach(function (hekim) {
                const $grup = $('<div class="mb-3">').append($('<div class="fw-semibold mb-1">').text(hekim.adSoyad));
                const $butonlar = $('<div class="d-flex flex-wrap gap-1">');
                hekim.saatler.forEach(function (saat) {
                    $('<button type="button" class="btn btn-sm btn-outline-success saat-secimi">')
                        .text(saat)
                        .attr('data-veteriner', hekim.veterinerId)
                        .attr('data-saat', saat)
                        .appendTo($butonlar);
                });
                $panel.append($grup.append($butonlar));
            });
            seciliyiIsaretle();
        });
    }

    function seciliyiIsaretle() {
        $('.saat-secimi').removeClass('active');
        $('.saat-secimi[data-veteriner="' + $veteriner.val() + '"][data-saat="' + ($saat.val() || '').substring(0, 5) + '"]').addClass('active');
    }

    // Saat butonuna tıklanınca formu doldur
    $panel.on('click', '.saat-secimi', function () {
        $veteriner.val($(this).data('veteriner'));
        $saat.val($(this).data('saat'));
        $veteriner.valid && $veteriner.valid(); // jQuery Validation hata mesajını temizle
        $saat.valid && $saat.valid();
        seciliyiIsaretle();
    });

    $hizmet.on('change', function () { veterinerleriYukle(); uygunSaatleriYukle(); });
    $tarih.on('change', uygunSaatleriYukle);
    $veteriner.add($saat).on('change', seciliyiIsaretle);

    uygunSaatleriYukle();
});
