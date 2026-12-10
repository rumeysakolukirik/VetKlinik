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
