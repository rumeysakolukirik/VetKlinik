using System.ComponentModel;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Mcp;

/// <summary>
/// MCP (Model Context Protocol) araçları. Bir yapay zekâ asistanı (Claude Desktop, VS Code, MCP Inspector)
/// bu metotları "araç" olarak çağırır. Araçlar iş kurallarını kendileri yazmaz; MVC ve REST API ile
/// AYNI servisleri (IRandevuService, IEvcilHayvanService, IKatalogService) kullanır.
/// /mcp ucu JWT ile korunur; her araç yalnızca token sahibinin verisini döndürür.
/// </summary>
[McpServerToolType]
public class VetMcpAraclari(
    IHttpContextAccessor http,
    IKullaniciBaglamiSaglayici baglamSaglayici,
    IRandevuService randevular,
    IEvcilHayvanService hayvanlar,
    IKatalogService katalog)
{
    private Task<KullaniciBaglami> BaglamAsync() =>
        baglamSaglayici.GetirAsync(http.HttpContext?.User ?? throw new UnauthorizedAccessException());

    [McpServerTool(Name = "hizmetleri_listele", ReadOnly = true)]
    [Description("Klinikte verilen hizmetleri (id, ad, süre dakika, ücret TL) listeler. Randevu almadan önce hizmetId bulmak için kullanın.")]
    public Task<List<HizmetDto>> HizmetleriListele() => katalog.HizmetlerAsync();

    [McpServerTool(Name = "evcil_hayvanlarim", ReadOnly = true)]
    [Description("Kullanıcının erişebildiği evcil hayvanları listeler: üye için kendi hayvanları, " +
                 "veteriner hekim için randevusu olan hastaları, admin için tüm hayvanlar.")]
    public async Task<List<EvcilHayvanDto>> EvcilHayvanlarim()
    {
        var k = await BaglamAsync();
        // Rol kuralları (üye/hekim/admin) MVC sayfalarıyla aynı servis sorgusundan gelir.
        var liste = await hayvanlar.Sorgu(k).OrderBy(e => e.Ad).ToListAsync();
        return liste.Select(e => e.ToDto()).ToList();
    }

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
    [Description("Verilen tarihte, seçilen hizmet için boş olan veteriner hekimleri ve başlangıç saatlerini listeler. Hizmet süresi ve mevcut randevular hesaba katılır.")]
    public async Task<object> UygunSaatler(
        [Description("Hizmet Id (hizmetleri_listele aracından)")] int hizmetId,
        [Description("Tarih, YYYY-MM-DD biçiminde. Örn: 2026-11-25")] string tarih)
    {
        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
            return new HataDto("Tarih YYYY-MM-DD biçiminde olmalıdır.");
        var sonuc = await randevular.UygunSaatlerAsync(hizmetId, gun);
        return sonuc is null ? new HataDto($"{hizmetId} numaralı hizmet bulunamadı.") : sonuc;
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
    [Description("Evcil hayvanın geçmiş aşılarını, yaklaşan ve gecikmiş dozlarını döndürür. Örn: 'Pamuk'un bir sonraki aşısı ne zaman?' " +
                 "Aynı adda birden fazla hayvan varsa seçenekleri listeler; o zaman evcilHayvanId ile tekrar çağırın.")]
    public async Task<object> AsiTakvimi(
        [Description("Evcil hayvanın adı, örn. Pamuk")] string hayvanAdi,
        [Description("İsteğe bağlı: aynı adda birden fazla hayvan varsa hangisi olduğu (Id)")] int? evcilHayvanId = null)
    {
        var k = await BaglamAsync();
        if (evcilHayvanId is { } id)
        {
            // Id verilse de yetki servis katmanında denetlenir: görülemeyen hayvan için sonuç yok.
            var takvim = await hayvanlar.AsiTakvimiAsync(id, k);
            return takvim is null ? new HataDto($"{id} numaralı evcil hayvan bulunamadı.") : takvim;
        }

        var eslesenler = await hayvanlar.AdaGoreAraAsync(hayvanAdi, k);
        if (eslesenler.Count == 0)
            return new HataDto(k.IsAdmin || k.IsVeteriner
                ? $"'{hayvanAdi}' adında erişebileceğiniz bir evcil hayvan bulunamadı."
                : $"'{hayvanAdi}' adında size ait bir evcil hayvan bulunamadı.");

        // Kullanıcının kendi hayvanı önceliklidir (bir sahibin aynı adlı iki hayvanı olamaz).
        var secilen = eslesenler.FirstOrDefault(e => e.SahipId == k.UserId)
                      ?? (eslesenler.Count == 1 ? eslesenler[0] : null);
        if (secilen is null)
            return new HataDto($"'{hayvanAdi}' adında birden fazla hayvan var. Lütfen evcilHayvanId belirtin.",
                eslesenler.Select(e => $"{e.Ad} #{e.Id} ({e.Tur}, sahibi {e.Sahip?.AdSoyad})").ToList());
        return (await hayvanlar.AsiTakvimiAsync(secilen.Id, k))!;
    }

    [McpServerTool(Name = "randevularim", ReadOnly = true)]
    [Description("Kullanıcının randevularını listeler: üye için kendi hayvanlarının randevuları, " +
                 "veteriner hekim için kendisine alınan randevular, admin için tüm randevular.")]
    public async Task<List<RandevuDto>> Randevularim(
        [Description("true ise yalnızca bugünden sonraki randevular")] bool sadeceYaklasan = true)
    {
        var k = await BaglamAsync();
        // Rol kuralları (üye/hekim/admin) hekim paneli ve admin sayfalarıyla aynı servis sorgusundan gelir.
        var q = randevular.Sorgu(k);
        if (sadeceYaklasan) q = q.Where(r => r.Baslangic >= DateTime.Today);
        var liste = await q.OrderBy(r => r.Baslangic).ToListAsync();
        return liste.Select(r => r.ToDto()).ToList();
    }

    [McpServerTool(Name = "randevu_olustur", Destructive = false, Idempotent = false)]
    [Description("Evcil hayvan için 'Bekliyor' durumunda randevu oluşturur. Saat uygun değilse (hekim müsait değil, çakışma, çalışma saati dışı) nedenini açıklar. Önce uygun_saatler ile boş saat bulunması önerilir.")]
    public async Task<object> RandevuOlustur(
        [Description("Evcil hayvanın adı, örn. Pamuk")] string hayvanAdi,
        [Description("Hizmet Id")] int hizmetId,
        [Description("Veteriner hekim Id (uygun_saatler sonucundaki veterinerId)")] int veterinerId,
        [Description("Başlangıç tarihi ve saati, 'YYYY-MM-DD HH:mm' biçiminde. Örn: 2026-11-25 10:30")] string tarihSaat,
        [Description("Hekime iletilecek isteğe bağlı not (en fazla 500 karakter)")] string? not = null)
    {
        var k = await BaglamAsync();
        if (!DateTime.TryParseExact(tarihSaat, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var bas))
            return new HataDto("tarihSaat 'YYYY-MM-DD HH:mm' biçiminde olmalıdır.");

        var hayvan = await hayvanlar.AdaGoreBulAsync(hayvanAdi, k);
        if (hayvan is null || hayvan.SahipId != k.UserId)
            return new HataDto($"'{hayvanAdi}' adında size ait bir evcil hayvan bulunamadı.");

        var sonuc = await randevular.OlusturAsync(new RandevuOlusturDto
        {
            EvcilHayvanId = hayvan.Id, HizmetId = hizmetId, VeterinerId = veterinerId, Baslangic = bas, Not = not
        }, k);

        if (!sonuc.Basarili)
            return new HataDto("Randevu oluşturulamadı.", sonuc.Hatalar);
        return new { Mesaj = "Randevu oluşturuldu ve onay bekliyor.", Randevu = sonuc.Veri!.ToDto() };
    }
}
