using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>
/// Evcil hayvan CRUD. Tüm sorgular IEvcilHayvanService.Sorgu(k) üzerinden yapılır; bu yüzden
/// adres çubuğunda id değiştiren bir üye başka birinin hayvanını göremez (404 alır).
/// </summary>
[Authorize]
public class EvcilHayvanlarController(
    AppDbContext db,
    IEvcilHayvanService hayvanlar,
    IRandevuService randevular,
    UserManager<ApplicationUser> users,
    IWebHostEnvironment env) : AppController
{
    private static readonly string[] IzinliUzantilar = [".jpg", ".jpeg", ".png", ".webp"];

    public async Task<IActionResult> Index(string? ara)
    {
        var k = await BaglamAsync();
        var liste = await hayvanlar.Sorgu(k).OrderBy(e => e.Ad).ToListAsync();
        // Ad, tür veya ırkta Türkçe harf duyarsız arama (pamuk = Pamuk, karabaş = KARABAŞ)
        if (!string.IsNullOrWhiteSpace(ara))
            liste = liste.Where(e => TurkceArama.Icerir(e.Ad, ara) || TurkceArama.Icerir(e.Tur, ara)
                                     || TurkceArama.Icerir(e.Irk, ara)).ToList();
        ViewBag.Ara = ara;
        ViewBag.Baglam = k;
        // Her kartta aşı durumu (gecikmiş / sonraki doz) gösterilir; hesap detay sayfasıyla aynı servisten gelir.
        var takvimler = new Dictionary<int, AsiTakvimiDto>();
        foreach (var e in liste)
            if (await hayvanlar.AsiTakvimiAsync(e.Id, k) is { } t) takvimler[e.Id] = t;
        ViewBag.Takvimler = takvimler;
        return View(liste);
    }

    public async Task<IActionResult> Details(int id)
    {
        var k = await BaglamAsync();
        var hayvan = await hayvanlar.GetirAsync(id, k);
        if (hayvan is null) return NotFound();

        ViewBag.Takvim = await hayvanlar.AsiTakvimiAsync(id, k);
        ViewBag.Randevular = await randevular.Sorgu(k).Where(r => r.EvcilHayvanId == id)
            .OrderByDescending(r => r.Baslangic).ToListAsync();
        ViewBag.Duzenleyebilir = hayvanlar.DuzenleyebilirMi(hayvan, k);
        return View(hayvan);
    }

    public async Task<IActionResult> Create()
    {
        var vm = new EvcilHayvanFormVm();
        await SahipListesiHazirlaAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EvcilHayvanFormVm vm)
    {
        var k = await BaglamAsync();
        FotografDogrula(vm.Fotograf);
        if (k.IsAdmin && string.IsNullOrEmpty(vm.SahipId))
            ModelState.AddModelError(nameof(vm.SahipId), "Sahip seçin.");
        else if (k.IsAdmin)
        {
            // Formdan gelen sahip gerçekten var olan bir üye olmalı (hekim/admin hayvan sahibi olamaz).
            var sahip = await users.FindByIdAsync(vm.SahipId!);
            if (sahip is null || !await users.IsInRoleAsync(sahip, Roller.Uye))
                ModelState.AddModelError(nameof(vm.SahipId), "Geçerli bir üye seçin.");
        }
        var sahipId = k.IsAdmin ? vm.SahipId : k.UserId;
        if (!string.IsNullOrWhiteSpace(vm.Hayvan.Ad) && sahipId is not null
            && await hayvanlar.AyniAdVarMiAsync(sahipId, vm.Hayvan.Ad))
            ModelState.AddModelError("Hayvan.Ad", "Bu adda kayıtlı bir hayvan zaten var. Lütfen farklı bir ad verin.");

        if (!ModelState.IsValid)
        {
            await SahipListesiHazirlaAsync(vm);
            return View(vm);
        }

        var hayvan = vm.Hayvan;
        hayvan.Id = 0;
        // Sahip her zaman sunucuda belirlenir: üye için kendisi, admin için seçtiği üye.
        hayvan.SahipId = k.IsAdmin ? vm.SahipId! : k.UserId;
        hayvan.FotografYolu = await FotografKaydetAsync(vm.Fotograf);
        db.EvcilHayvanlar.Add(hayvan);
        await db.SaveChangesAsync();
        Bildir($"{hayvan.Ad} kaydedildi.");
        return RedirectToAction(nameof(Details), new { id = hayvan.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var (hayvan, sonuc) = await DuzenlenebilirGetirAsync(id);
        if (hayvan is null) return sonuc!;
        return View(new EvcilHayvanFormVm { Hayvan = hayvan });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EvcilHayvanFormVm vm)
    {
        var (hayvan, sonuc) = await DuzenlenebilirGetirAsync(id);
        if (hayvan is null) return sonuc!;
        FotografDogrula(vm.Fotograf);
        if (!string.IsNullOrWhiteSpace(vm.Hayvan.Ad) && await hayvanlar.AyniAdVarMiAsync(hayvan.SahipId, vm.Hayvan.Ad, hayvan.Id))
            ModelState.AddModelError("Hayvan.Ad", "Bu adda kayıtlı bir hayvan zaten var. Lütfen farklı bir ad verin.");
        // Doğum tarihi, kayıtlı ilk aşıdan sonraya alınamaz (aşı doğumdan önce yapılmış olamaz).
        var ilkAsi = await db.AsiKayitlari.Where(a => a.EvcilHayvanId == id)
            .OrderBy(a => a.YapildigiTarih).Select(a => (DateOnly?)a.YapildigiTarih).FirstOrDefaultAsync();
        if (ilkAsi is { } ilk && vm.Hayvan.DogumTarihi > ilk)
            ModelState.AddModelError("Hayvan.DogumTarihi", $"Doğum tarihi, ilk aşı tarihinden ({ilk:dd.MM.yyyy}) sonra olamaz.");
        if (!ModelState.IsValid)
        {
            vm.Hayvan.FotografYolu = hayvan.FotografYolu;
            return View(vm);
        }

        // Yalnızca formdaki alanlar güncellenir (SahipId gibi alanlar formdan değiştirilemez = overposting koruması)
        hayvan.Ad = vm.Hayvan.Ad;
        hayvan.Tur = vm.Hayvan.Tur;
        hayvan.Irk = vm.Hayvan.Irk;
        hayvan.DogumTarihi = vm.Hayvan.DogumTarihi;
        hayvan.Kilo = vm.Hayvan.Kilo;
        if (vm.Fotograf is not null)
        {
            FotografSil(hayvan.FotografYolu);
            hayvan.FotografYolu = await FotografKaydetAsync(vm.Fotograf);
        }
        await db.SaveChangesAsync();
        Bildir("Bilgiler güncellendi.");
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var (hayvan, sonuc) = await DuzenlenebilirGetirAsync(id);
        if (hayvan is null) return sonuc!;
        ViewBag.RandevuSayisi = await db.Randevular.CountAsync(r => r.EvcilHayvanId == id);
        ViewBag.SilinemezSayisi = User.IsInRole(Roller.Admin) ? 0 : await KorunanRandevuSayisiAsync(id);
        return View(hayvan);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var (hayvan, sonuc) = await DuzenlenebilirGetirAsync(id);
        if (hayvan is null) return sonuc!;
        // Üye, muayene geçmişini (ve ciro kaydını) hayvanı silerek yok edemez; admin silebilir.
        if (!User.IsInRole(Roller.Admin) && await KorunanRandevuSayisiAsync(id) > 0)
        {
            Bildir("Onaylanmış veya tamamlanmış randevusu olan hayvan silinemez (muayene geçmişi korunur).", "danger");
            return RedirectToAction(nameof(Details), new { id });
        }
        FotografSil(hayvan.FotografYolu);
        db.EvcilHayvanlar.Remove(hayvan); // aşı kayıtları ve randevular cascade ile silinir
        await db.SaveChangesAsync();
        Bildir($"{hayvan.Ad} silindi.", "warning");
        return RedirectToAction(nameof(Index));
    }

    // ------------- yardımcılar -------------

    /// <summary>Silinmesine izin verilmeyen (onaylı veya tamamlanmış) randevu sayısı.</summary>
    private Task<int> KorunanRandevuSayisiAsync(int hayvanId) => db.Randevular.CountAsync(r =>
        r.EvcilHayvanId == hayvanId && (r.Durum == RandevuDurumu.Onaylandi || r.Durum == RandevuDurumu.Tamamlandi));

    private async Task<(EvcilHayvan?, IActionResult?)> DuzenlenebilirGetirAsync(int id)
    {
        var k = await BaglamAsync();
        var hayvan = await hayvanlar.GetirAsync(id, k);
        if (hayvan is null) return (null, NotFound());
        if (!hayvanlar.DuzenleyebilirMi(hayvan, k)) return (null, Forbid());
        return (hayvan, null);
    }

    private async Task SahipListesiHazirlaAsync(EvcilHayvanFormVm vm)
    {
        if (!User.IsInRole(Roller.Admin)) return;
        var uyeler = await users.GetUsersInRoleAsync(Roller.Uye);
        vm.Sahipler = new SelectList(uyeler.OrderBy(u => u.AdSoyad)
            .Select(u => new { u.Id, Ad = $"{u.AdSoyad} ({u.Email})" }), "Id", "Ad", vm.SahipId);
    }

    private void FotografDogrula(IFormFile? dosya)
    {
        if (dosya is null) return;
        if (!IzinliUzantilar.Contains(Path.GetExtension(dosya.FileName).ToLowerInvariant()))
            ModelState.AddModelError(nameof(EvcilHayvanFormVm.Fotograf), "Yalnızca jpg, png veya webp yükleyebilirsiniz.");
        else if (!GercekResimMi(dosya))
            ModelState.AddModelError(nameof(EvcilHayvanFormVm.Fotograf), "Dosya geçerli bir resim değil (jpg, png veya webp olmalı).");
        if (dosya.Length > 2 * 1024 * 1024)
            ModelState.AddModelError(nameof(EvcilHayvanFormVm.Fotograf), "Fotoğraf en fazla 2 MB olabilir.");
    }

    /// <summary>
    /// Uzantıya güvenmeden dosyanın ilk baytlarına ("imza") bakar: adı resim.jpg yapılmış
    /// bir yazı dosyası reddedilir. JPG: FF D8 FF · PNG: 89 50 4E 47 · WebP: "RIFF....WEBP".
    /// </summary>
    private static bool GercekResimMi(IFormFile dosya)
    {
        var b = new byte[12];
        using var s = dosya.OpenReadStream();
        var okunan = s.ReadAtLeast(b, b.Length, throwOnEndOfStream: false);
        if (okunan < 4) return false;
        var jpg = b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;
        var png = b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;
        var webp = okunan >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F'
                   && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P';
        return jpg || png || webp;
    }

    private async Task<string?> FotografKaydetAsync(IFormFile? dosya)
    {
        if (dosya is null) return null;
        var klasor = Path.Combine(env.WebRootPath, "uploads");
        Directory.CreateDirectory(klasor);
        // Dosya adı kullanıcıdan alınmaz; rastgele ad verilir (path traversal riskine karşı).
        var ad = $"{Guid.NewGuid():N}{Path.GetExtension(dosya.FileName).ToLowerInvariant()}";
        await using var fs = System.IO.File.Create(Path.Combine(klasor, ad));
        await dosya.CopyToAsync(fs);
        return $"/uploads/{ad}";
    }

    private void FotografSil(string? yol)
    {
        if (string.IsNullOrEmpty(yol)) return;
        var tam = Path.Combine(env.WebRootPath, yol.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (System.IO.File.Exists(tam)) System.IO.File.Delete(tam);
    }
}
