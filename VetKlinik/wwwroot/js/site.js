// Ortak küçük yardımcılar (jQuery)
$(function () {
    // Silme/iptal gibi geri alınamaz işlemlerde onay iste
    $(document).on("submit", "form[data-onay]", function (e) {
        if (!confirm($(this).data("onay"))) e.preventDefault();
    });

    // Bildirimleri 6 sn sonra kapat
    setTimeout(function () { $(".alert-dismissible").alert("close"); }, 6000);
});
