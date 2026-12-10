// jQuery Validation kütüphanesinin hazır İngilizce mesajlarının Türkçesi.
// (Model'de kendi mesajı yazılmış kurallar zaten Türkçedir; bunlar ör. number kutusundaki
//  min/max/step gibi HTML niteliklerinden gelen kurallar için kullanılır.)
$.extend($.validator.messages, {
    required: "Bu alan zorunludur.",
    remote: "Lütfen bu alanı düzeltin.",
    email: "Geçerli bir e-posta adresi girin.",
    url: "Geçerli bir web adresi girin.",
    date: "Geçerli bir tarih girin.",
    dateISO: "Geçerli bir tarih girin (YYYY-AA-GG).",
    number: "Geçerli bir sayı girin.",
    digits: "Yalnızca rakam girin.",
    equalTo: "Aynı değeri tekrar girin.",
    maxlength: $.validator.format("En fazla {0} karakter girin."),
    minlength: $.validator.format("En az {0} karakter girin."),
    rangelength: $.validator.format("{0} ile {1} karakter arasında bir değer girin."),
    range: $.validator.format("{0} ile {1} arasında bir değer girin."),
    max: $.validator.format("{0} veya daha küçük bir değer girin."),
    min: $.validator.format("{0} veya daha büyük bir değer girin."),
    step: $.validator.format("{0} değerinin katı olan bir değer girin.")
});
$.validator.messages.number = "Geçerli bir sayı girin (ör. 4,5).";

// Türkçede ondalık ayırıcı virgüldür: "4,5" ve "4.5" ikisi de 4,5 kabul edilir.
// (Sunucu tarafında aynı işi OndalikSayiBinder yapar.)
(function () {
    var m = $.validator.methods;
    var asil = { min: m.min, max: m.max, range: m.range, step: m.step };
    // Yalnızca ondalık virgüllü sayılar ("4,5") için devreye girer; tarih gibi diğer değerlerde
    // kütüphanenin kendi kuralı çalışır (ör. tarih kutusundaki min/max).
    function virgulluSayi(v) { return /^-?\d+,\d+$/.test($.trim(v)); }
    function sayi(v) { return parseFloat($.trim(v).replace(",", ".")); }
    m.number = function (v, el) { return this.optional(el) || /^-?\d+(?:[.,]\d+)?$/.test($.trim(v)); };
    // Sayı olmayan bir değer ("abc") için min/max/step kuralı susar; "Geçerli bir sayı girin" uyarısını number kuralı verir.
    function sayiDegil(v, el) { return el.type !== "date" && !/^-?\d+(?:[.,]\d+)?$/.test($.trim(v)); }
    m.min = function (v, el, p) { if (sayiDegil(v, el)) return true; return virgulluSayi(v) ? (this.optional(el) || sayi(v) >= p) : asil.min.call(this, v, el, p); };
    m.max = function (v, el, p) { if (sayiDegil(v, el)) return true; return virgulluSayi(v) ? (this.optional(el) || sayi(v) <= p) : asil.max.call(this, v, el, p); };
    m.range = function (v, el, p) { if (sayiDegil(v, el)) return true; return virgulluSayi(v) ? (this.optional(el) || (sayi(v) >= p[0] && sayi(v) <= p[1])) : asil.range.call(this, v, el, p); };
    m.step = function (v, el, p) {
        if (sayiDegil(v, el)) return true;
        if (!virgulluSayi(v)) return asil.step.call(this, v, el, p);
        if (this.optional(el)) return true;
        var kat = sayi(v) / p;
        return Math.abs(kat - Math.round(kat)) < 1e-6;
    };

    // Tarih kutularında min/max uyarısı "2026-12-10 veya daha küçük bir değer" yerine okunur tarihle yazılsın
    function trTarih(iso) { var p = String(iso).split("-"); return p.length === 3 ? p[2] + "." + p[1] + "." + p[0] : iso; }
    var minMesaj = $.validator.messages.min, maxMesaj = $.validator.messages.max;
    $.validator.messages.min = function (p, el) { return el.type === "date" ? "Tarih " + trTarih(p) + " veya sonrası olmalıdır." : minMesaj(p, el); };
    $.validator.messages.max = function (p, el) { return el.type === "date" ? "Tarih " + trTarih(p) + " veya öncesi olmalıdır." : maxMesaj(p, el); };
})();
