// AI Asistan sayfasındaki "Araçları deneyin" bölümü.
// Yapay zekâ asistanının yaptığını tarayıcıdan yapar: /mcp ucuna JSON-RPC "tools/call" isteği gönderir
// ve gelen cevabı tablo olarak gösterir. Yapay zekâ kullanılmaz; sadece MCP araçları çağrılır.
$(function () {
    var $kutu = $("#mcp-dene");
    if (!$kutu.length) return;

    var anahtar = $kutu.data("anahtar");   // sunucunun bu sayfa için ürettiği 1 saatlik JWT
    var $sonuc = $("#dene-sonuc");
    var istekNo = 0;

    // HTML'e yazılacak metni güvenli hale getirir (XSS önlemi)
    function kacis(metin) {
        return $("<div>").text(metin == null ? "" : String(metin)).html();
    }

    // Bir MCP aracını çağırır. Sunucu cevabı "data: {...}" satırı olarak (SSE) döndürür.
    // sessiz = true ise ham cevap kutusu güncellenmez (sayfa açılışındaki liste doldurma çağrıları için)
    function aracCagir(ad, parametreler, sessiz) {
        var istek = { jsonrpc: "2.0", id: ++istekNo, method: "tools/call", params: { name: ad, arguments: parametreler || {} } };
        return fetch("/mcp", {
            method: "POST",
            credentials: "omit",
            headers: {
                "Content-Type": "application/json",
                "Accept": "application/json, text/event-stream",
                "Authorization": "Bearer " + anahtar
            },
            body: JSON.stringify(istek)
        }).then(function (cevap) {
            if (cevap.status === 401) throw new Error("Oturum süresi doldu. Sayfayı yenileyip tekrar deneyin.");
            if (!cevap.ok) throw new Error("MCP sunucusu " + cevap.status + " döndürdü.");
            return cevap.text();
        }).then(function (govde) {
            var satir = govde.split("\n").filter(function (s) { return s.indexOf("data:") === 0; }).pop();
            var json = JSON.parse(satir ? satir.substring(5) : govde);
            if (!sessiz) $("#dene-ham").text(JSON.stringify(json, null, 2));
            if (json.error) throw new Error(json.error.message);
            var metin = json.result.content[0].text;
            var veri;
            try { veri = JSON.parse(metin); } catch (e) { veri = { mesaj: metin }; }
            if (json.result.isError && !veri.mesaj) veri = { mesaj: metin };
            return veri;
        });
    }

    function yukleniyor() {
        $sonuc.html('<div class="text-muted small"><span class="spinner-border spinner-border-sm"></span> Araç çağrılıyor...</div>');
    }

    // Araç {mesaj, detaylar} döndürdüyse (HataDto) uyarı olarak gösterir
    function hataVarMi(veri) {
        if (!veri || Array.isArray(veri) || !veri.mesaj) return false;
        var html = '<div class="alert alert-warning mb-0">' + kacis(veri.mesaj);
        if (veri.detaylar && veri.detaylar.length) {
            html += "<ul class='mb-0 mt-1 small'>" + veri.detaylar.map(function (d) { return "<li>" + kacis(d) + "</li>"; }).join("") + "</ul>";
        }
        $sonuc.html(html + "</div>");
        return true;
    }

    function hataGoster(hata) {
        $sonuc.html('<div class="alert alert-danger mb-0">' + kacis(hata.message) + "</div>");
    }

    function tarihTr(iso) {   // "2026-12-22" -> "22.12.2026"
        if (!iso) return "-";
        var p = iso.split("-");
        return p.length === 3 ? p[2] + "." + p[1] + "." + p[0] : iso;
    }

    // ---- asi_takvimi ----
    $("#dene-asi").on("click", function () {
        var ad = $.trim($("#dene-hayvan").val());
        if (!ad) { $sonuc.html('<div class="alert alert-info mb-0">Önce bir hayvan adı yazın veya seçin.</div>'); return; }
        yukleniyor();
        aracCagir("asi_takvimi", { hayvanAdi: ad }).then(function (v) {
            if (hataVarMi(v)) return;
            function grup(baslik, renk, liste, alan) {
                var h = '<h3 class="h6 mt-2">' + baslik + ' <span class="badge bg-' + renk + '">' + liste.length + "</span></h3>";
                if (!liste.length) return h + '<p class="small text-muted mb-2">Yok.</p>';
                return h + '<ul class="small mb-2">' + liste.map(function (a) {
                    return "<li><strong>" + kacis(a.asiAdi) + "</strong> — " + tarihTr(a[alan]) + "</li>";
                }).join("") + "</ul>";
            }
            $sonuc.html('<div class="border rounded p-3"><h3 class="h5 mb-1">' + kacis(v.hayvanAdi) + " · Aşı takvimi</h3>" +
                grup("Gecikmiş dozlar", "danger", v.gecikmisDozlar, "sonrakiDozTarihi") +
                grup("Yaklaşan dozlar", "primary", v.yaklasanDozlar, "sonrakiDozTarihi") +
                grup("Geçmiş aşılar", "secondary", v.gecmisAsilar, "yapildigiTarih") + "</div>");
        }).catch(hataGoster);
    });

    // ---- uygun_saatler ----
    $("#dene-saat").on("click", function () {
        var hizmetId = parseInt($("#dene-hizmet").val(), 10);
        var tarih = $("#dene-tarih").val();
        if (!hizmetId || !tarih) { $sonuc.html('<div class="alert alert-info mb-0">Hizmet ve tarih seçin.</div>'); return; }
        yukleniyor();
        aracCagir("uygun_saatler", { hizmetId: hizmetId, tarih: tarih }).then(function (v) {
            if (hataVarMi(v)) return;
            var dolu = v.hekimler.filter(function (h) { return h.bosSaatler.length; });
            var html = '<div class="border rounded p-3"><h3 class="h5 mb-2">' + kacis(v.hizmet) + " · " + tarihTr(v.tarih) +
                ' <span class="small text-muted">(' + v.sureDakika + " dk, ₺" + v.ucret + ")</span></h3>";
            if (!dolu.length) html += '<p class="mb-0 text-muted">Bu tarihte boş saat yok.</p>';
            dolu.forEach(function (h) {
                html += '<div class="mb-2"><strong>' + kacis(h.adSoyad) + '</strong> <span class="small text-muted">' +
                    h.bosSaatler.length + " boş saat</span><div>" +
                    h.bosSaatler.map(function (s) { return '<span class="badge bg-light text-dark border me-1">' + kacis(s.baslangic) + "</span>"; }).join("") +
                    "</div></div>";
            });
            $sonuc.html(html + "</div>");
        }).catch(hataGoster);
    });

    // ---- randevularim ----
    $("#dene-randevu").on("click", function () {
        yukleniyor();
        aracCagir("randevularim", { sadeceYaklasan: false }).then(function (liste) {
            if (hataVarMi(liste)) return;
            if (!liste.length) { $sonuc.html('<div class="alert alert-info mb-0">Kayıtlı randevunuz yok.</div>'); return; }
            var html = '<div class="table-responsive"><table class="table table-sm align-middle mb-0"><thead><tr>' +
                "<th>Tarih / Saat</th><th>Hayvan</th><th>Hizmet</th><th>Hekim</th><th>Durum</th></tr></thead><tbody>";
            liste.forEach(function (r) {
                html += "<tr><td>" + kacis(r.baslangic) + "</td><td>" + kacis(r.evcilHayvan) + "</td><td>" + kacis(r.hizmet) +
                    "</td><td>" + kacis(r.veteriner) + "</td><td>" + kacis(r.durum) + "</td></tr>";
            });
            $sonuc.html(html + "</tbody></table></div>");
        }).catch(hataGoster);
    });

    // ---- Sayfa açılınca listeleri yine MCP araçlarıyla doldur ----
    var yarin = new Date(); yarin.setDate(yarin.getDate() + 1);
    $("#dene-tarih").val(yarin.getFullYear() + "-" + String(yarin.getMonth() + 1).padStart(2, "0") + "-" + String(yarin.getDate()).padStart(2, "0"));

    aracCagir("evcil_hayvanlarim", {}, true).then(function (liste) {
        if (!Array.isArray(liste)) return;
        $("#dene-hayvanlar").html(liste.map(function (h) { return '<option value="' + kacis(h.ad) + '">'; }).join(""));
        if (liste.length) $("#dene-hayvan").val(liste[0].ad);
    }).catch(function () { });

    aracCagir("hizmetleri_listele", {}, true).then(function (liste) {
        if (!Array.isArray(liste)) return;
        $("#dene-hizmet").html(liste.map(function (h) {
            return '<option value="' + h.id + '">' + kacis(h.ad) + " (" + h.sureDakika + " dk)</option>";
        }).join(""));
    }).catch(function () { });
});
