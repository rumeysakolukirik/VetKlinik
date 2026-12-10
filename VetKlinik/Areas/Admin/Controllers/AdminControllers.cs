using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Controllers;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Areas.Admin.Controllers;

/// <summary>Admin paneli: tüm controller'lar yalnızca Admin rolüne açıktır.</summary>
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public abstract class AdminController : AppController;

public class DashboardController(AppDbContext db, UserManager<ApplicationUser> users) : AdminController
{
    public async Task<IActionResult> Index()
    {
        var bugun = DateTime.Today;
        var simdi = DateTime.Now; // saati geçmiş bekleyen randevular onaylanamaz, "onay bekleyen" sayılmaz
        var vm = new DashboardVm
        {
            KlinikSayisi = await db.Klinikler.CountAsync(),
            HizmetSayisi = await db.Hizmetler.CountAsync(),
            VeterinerSayisi = await db.Veterinerler.CountAsync(),
            UyeSayisi = (await users.GetUsersInRoleAsync(Roller.Uye)).Count,
            HayvanSayisi = await db.EvcilHayvanlar.CountAsync(),
            BekleyenRandevu = await db.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor && r.Baslangic > simdi),
            BugunkuRandevu = await db.Randevular.CountAsync(r => r.Baslangic >= bugun && r.Baslangic < bugun.AddDays(1)),
            SonBekleyenler = await db.Randevular.Include(r => r.EvcilHayvan).Include(r => r.Veteriner).Include(r => r.Hizmet)
                .Where(r => r.Durum == RandevuDurumu.Bekliyor && r.Baslangic > simdi).OrderBy(r => r.Baslangic).Take(5).ToListAsync()
        };
        return View(vm);
    }

    /// <summary>Rapor sayfası; veriler jQuery ile /api/raporlar/hizmet ucundan çekilir.</summary>
    public IActionResult Rapor() => View();
}

public class KliniklerController(AppDbContext db) : AdminController
{
    public async Task<IActionResult> Index() =>
        View(await db.Klinikler.Include(k => k.Hizmetler).Include(k => k.Veterinerler).OrderBy(k => k.Ad).ToListAsync());

    public async Task<IActionResult> Details(int id)
    {
        var k = await db.Klinikler.Include(x => x.Hizmetler).Include(x => x.Veterinerler).FirstOrDefaultAsync(x => x.Id == id);
        return k is null ? NotFound() : View(k);
    }

    public IActionResult Create() => View(new Klinik());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Ad,Adres,Telefon,AcilisSaati,KapanisSaati")] Klinik klinik)
    {
        if (!ModelState.IsValid) return View(klinik);
        db.Klinikler.Add(klinik);
        await db.SaveChangesAsync();
        Bildir("Klinik eklendi.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var k = await db.Klinikler.FindAsync(id);
        return k is null ? NotFound() : View(k);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Ad,Adres,Telefon,AcilisSaati,KapanisSaati")] Klinik klinik)
    {
        if (id != klinik.Id) return BadRequest();
        if (!await db.Klinikler.AnyAsync(k => k.Id == id)) return NotFound();
        if (!ModelState.IsValid) return View(klinik);
        db.Update(klinik);
        await db.SaveChangesAsync();
        Bildir("Klinik güncellendi.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var k = await db.Klinikler.Include(x => x.Hizmetler).Include(x => x.Veterinerler).FirstOrDefaultAsync(x => x.Id == id);
        return k is null ? NotFound() : View(k);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var k = await db.Klinikler.FindAsync(id);
        if (k is null) return NotFound();
        if (await db.Hizmetler.AnyAsync(h => h.KlinikId == id) || await db.Veterinerler.AnyAsync(v => v.KlinikId == id))
        {
            Bildir("Bu kliniğe bağlı hizmet veya hekim var. Önce onları silin ya da başka kliniğe taşıyın.", "danger");
            return RedirectToAction(nameof(Delete), new { id });
        }
        db.Klinikler.Remove(k);
        await db.SaveChangesAsync();
        Bildir("Klinik silindi.", "warning");
        return RedirectToAction(nameof(Index));
    }
}

public class HizmetlerController(AppDbContext db) : AdminController
{
    public async Task<IActionResult> Index() =>
        View(await db.Hizmetler.Include(h => h.Klinik).Include(h => h.Veterinerler).OrderBy(h => h.Ad).ToListAsync());

    public async Task<IActionResult> Create()
    {
        await KlinikListesiAsync();
        return View(new Hizmet());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("KlinikId,Ad,Aciklama,SureDakika,Ucret")] Hizmet hizmet)
    {
        await KlinikDogrulaAsync(hizmet.KlinikId);
        if (!ModelState.IsValid) { await KlinikListesiAsync(hizmet.KlinikId); return View(hizmet); }
        db.Hizmetler.Add(hizmet);
        await db.SaveChangesAsync();
        Bildir("Hizmet eklendi.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var h = await db.Hizmetler.FindAsync(id);
        if (h is null) return NotFound();
        await KlinikListesiAsync(h.KlinikId);
        return View(h);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,KlinikId,Ad,Aciklama,SureDakika,Ucret")] Hizmet hizmet)
    {
        if (id != hizmet.Id) return BadRequest();
        if (!await db.Hizmetler.AnyAsync(h => h.Id == id)) return NotFound();
        await KlinikDogrulaAsync(hizmet.KlinikId);
        // Hizmet başka kliniğe taşınırsa, onu veren hekimler de o klinikte olmalı.
        if (await db.Veterinerler.AnyAsync(v => v.KlinikId != hizmet.KlinikId && v.Hizmetler.Any(h => h.Id == id)))
            ModelState.AddModelError(nameof(hizmet.KlinikId),
                "Bu hizmeti başka klinikteki hekimler veriyor. Önce o hekimlerden bu hizmeti kaldırın.");
        if (!ModelState.IsValid) { await KlinikListesiAsync(hizmet.KlinikId); return View(hizmet); }
        db.Update(hizmet);
        await db.SaveChangesAsync();
        Bildir("Hizmet güncellendi. (Mevcut randevuların süre/ücreti değişmez.)");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var h = await db.Hizmetler.Include(x => x.Klinik).FirstOrDefaultAsync(x => x.Id == id);
        if (h is null) return NotFound();
        ViewBag.RandevuSayisi = await db.Randevular.CountAsync(r => r.HizmetId == id);
        return View(h);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var h = await db.Hizmetler.FindAsync(id);
        if (h is null) return NotFound();
        if (await db.Randevular.AnyAsync(r => r.HizmetId == id))
        {
            Bildir("Bu hizmete ait randevular olduğu için silinemez (ciro raporu korunur).", "danger");
            return RedirectToAction(nameof(Delete), new { id });
        }
        db.Hizmetler.Remove(h);
        await db.SaveChangesAsync();
        Bildir("Hizmet silindi.", "warning");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Formdan gelen klinik numarası gerçekten var mı? (Yoksa veritabanı hatası yerine form uyarısı.)</summary>
    private async Task KlinikDogrulaAsync(int klinikId)
    {
        if (klinikId > 0 && !await db.Klinikler.AnyAsync(k => k.Id == klinikId))
            ModelState.AddModelError(nameof(Hizmet.KlinikId), "Geçerli bir klinik seçin.");
    }

    private async Task KlinikListesiAsync(int? secili = null) =>
        ViewBag.Klinikler = new SelectList(await db.Klinikler.OrderBy(k => k.Ad).ToListAsync(), "Id", "Ad", secili);
}

public class VeterinerlerController(AppDbContext db, UserManager<ApplicationUser> users) : AdminController
{
    public async Task<IActionResult> Index(string? uzmanlik)
    {
        var q = db.Veterinerler.Include(v => v.Klinik).Include(v => v.Hizmetler).Include(v => v.User).AsQueryable();
        var liste = await q.OrderBy(v => v.AdSoyad).ToListAsync();
        // Türkçe harf duyarsız uzmanlık filtresi (cerrahi = Cerrahi)
        if (!string.IsNullOrWhiteSpace(uzmanlik))
            liste = liste.Where(v => TurkceArama.Icerir(v.UzmanlikAlanlari, uzmanlik)).ToList();
        ViewBag.Uzmanlik = uzmanlik;
        return View(liste);
    }

    public async Task<IActionResult> Details(int id)
    {
        var v = await db.Veterinerler.Include(x => x.Klinik).Include(x => x.Hizmetler).Include(x => x.User)
            .Include(x => x.Musaitlikler).FirstOrDefaultAsync(x => x.Id == id);
        return v is null ? NotFound() : View(v);
    }

    public async Task<IActionResult> Create()
    {
        var vm = new VeterinerFormVm();
        await FormHazirlaAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinerFormVm vm)
    {
        if (!string.IsNullOrEmpty(vm.HesapEmail) && string.IsNullOrEmpty(vm.HesapSifre))
            ModelState.AddModelError(nameof(vm.HesapSifre), "Hesap oluşturmak için şifre girin.");
        await KlinikVeHizmetDogrulaAsync(vm);
        if (!ModelState.IsValid) { await FormHazirlaAsync(vm); return View(vm); }

        var v = new Veteriner
        {
            KlinikId = vm.Veteriner.KlinikId, AdSoyad = vm.Veteriner.AdSoyad, Telefon = vm.Veteriner.Telefon,
            UzmanlikAlanlari = string.Join(", ", vm.SeciliUzmanliklar),
            Hizmetler = await db.Hizmetler.Where(h => vm.SeciliHizmetler.Contains(h.Id)).ToListAsync()
        };

        if (!string.IsNullOrEmpty(vm.HesapEmail))
        {
            var (user, hata) = await HesapOlusturAsync(vm.HesapEmail, vm.HesapSifre!, v.AdSoyad);
            if (user is null)
            {
                ModelState.AddModelError(nameof(vm.HesapEmail), hata!);
                await FormHazirlaAsync(vm);
                return View(vm);
            }
            v.UserId = user.Id;
        }

        db.Veterinerler.Add(v);
        await db.SaveChangesAsync();
        Bildir("Hekim eklendi. Şimdi müsaitlik saatlerini tanımlayın.");
        return RedirectToAction(nameof(Musaitlik), new { id = v.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var v = await db.Veterinerler.Include(x => x.Hizmetler).Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
        if (v is null) return NotFound();
        var vm = new VeterinerFormVm
        {
            Veteriner = v,
            SeciliHizmetler = v.Hizmetler.Select(h => h.Id).ToList(),
            SeciliUzmanliklar = v.UzmanlikListesi.ToList(),
            MevcutHesapEmail = v.User?.Email
        };
        await FormHazirlaAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinerFormVm vm)
    {
        var v = await db.Veterinerler.Include(x => x.Hizmetler).Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
        if (v is null) return NotFound();
        if (v.UserId is null && !string.IsNullOrEmpty(vm.HesapEmail) && string.IsNullOrEmpty(vm.HesapSifre))
            ModelState.AddModelError(nameof(vm.HesapSifre), "Hesap oluşturmak için şifre girin.");
        await KlinikVeHizmetDogrulaAsync(vm);
        if (!ModelState.IsValid)
        {
            vm.Veteriner.Id = id;
            vm.MevcutHesapEmail = v.User?.Email;
            await FormHazirlaAsync(vm);
            return View(vm);
        }

        v.KlinikId = vm.Veteriner.KlinikId;
        v.AdSoyad = vm.Veteriner.AdSoyad;
        v.Telefon = vm.Veteriner.Telefon;
        v.UzmanlikAlanlari = string.Join(", ", vm.SeciliUzmanliklar);
        v.Hizmetler.Clear();
        foreach (var h in await db.Hizmetler.Where(h => vm.SeciliHizmetler.Contains(h.Id)).ToListAsync())
            v.Hizmetler.Add(h);

        if (v.UserId is null && !string.IsNullOrEmpty(vm.HesapEmail))
        {
            var (user, hata) = await HesapOlusturAsync(vm.HesapEmail, vm.HesapSifre!, v.AdSoyad);
            if (user is null)
            {
                ModelState.AddModelError(nameof(vm.HesapEmail), hata!);
                vm.Veteriner.Id = id;
                await FormHazirlaAsync(vm);
                return View(vm);
            }
            v.UserId = user.Id;
        }

        await db.SaveChangesAsync();
        Bildir("Hekim güncellendi.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var v = await db.Veterinerler.Include(x => x.Klinik).FirstOrDefaultAsync(x => x.Id == id);
        if (v is null) return NotFound();
        ViewBag.RandevuSayisi = await db.Randevular.CountAsync(r => r.VeterinerId == id);
        return View(v);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var v = await db.Veterinerler.FindAsync(id);
        if (v is null) return NotFound();
        if (await db.Randevular.AnyAsync(r => r.VeterinerId == id))
        {
            Bildir("Bu hekime ait randevular olduğu için silinemez.", "danger");
            return RedirectToAction(nameof(Delete), new { id });
        }
        if (v.UserId is not null)
        {
            var user = await users.FindByIdAsync(v.UserId);
            if (user is not null) await users.RemoveFromRoleAsync(user, Roller.Veteriner);
        }
        db.Veterinerler.Remove(v);
        await db.SaveChangesAsync();
        Bildir("Hekim silindi.", "warning");
        return RedirectToAction(nameof(Index));
    }

    // ---- Müsaitlik saatleri ----

    public async Task<IActionResult> Musaitlik(int id)
    {
        var v = await db.Veterinerler.Include(x => x.Musaitlikler).FirstOrDefaultAsync(x => x.Id == id);
        if (v is null) return NotFound();
        ViewBag.Veteriner = v;
        return View(new Musaitlik { VeterinerId = id, BaslangicSaati = new(9, 0), BitisSaati = new(17, 0) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Musaitlik([Bind("VeterinerId,Gun,BaslangicSaati,BitisSaati")] Musaitlik m)
    {
        var v = await db.Veterinerler.Include(x => x.Musaitlikler).FirstOrDefaultAsync(x => x.Id == m.VeterinerId);
        if (v is null) return NotFound();
        if (v.Musaitlikler.Any(x => x.Gun == m.Gun && x.BaslangicSaati < m.BitisSaati && x.BitisSaati > m.BaslangicSaati))
            ModelState.AddModelError(string.Empty, "Bu aralık aynı gündeki başka bir müsaitlik aralığıyla çakışıyor.");
        if (!ModelState.IsValid)
        {
            ViewBag.Veteriner = v;
            return View(m);
        }
        db.Musaitlikler.Add(m);
        await db.SaveChangesAsync();
        Bildir("Müsaitlik eklendi.");
        return RedirectToAction(nameof(Musaitlik), new { id = m.VeterinerId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikSil(int id)
    {
        var m = await db.Musaitlikler.FindAsync(id);
        if (m is null) return NotFound();
        db.Musaitlikler.Remove(m);
        await db.SaveChangesAsync();
        Bildir("Müsaitlik silindi.", "warning");
        return RedirectToAction(nameof(Musaitlik), new { id = m.VeterinerId });
    }

    /// <summary>
    /// Klinik gerçekten var olmalı ve hekim yalnızca kendi kliniğinin hizmetlerini verebilir
    /// (aksi halde hizmet bir klinikte görünür, randevu diğer kliniğin saatlerine göre alınırdı).
    /// </summary>
    private async Task KlinikVeHizmetDogrulaAsync(VeterinerFormVm vm)
    {
        var klinikId = vm.Veteriner.KlinikId;
        if (klinikId <= 0) return; // "Klinik seçin" uyarısını model zaten verir
        if (!await db.Klinikler.AnyAsync(k => k.Id == klinikId))
        {
            ModelState.AddModelError("Veteriner.KlinikId", "Geçerli bir klinik seçin.");
            return;
        }
        var yanlis = await db.Hizmetler
            .Where(h => vm.SeciliHizmetler.Contains(h.Id) && h.KlinikId != klinikId)
            .Select(h => h.Ad).ToListAsync();
        if (yanlis.Count > 0)
            ModelState.AddModelError(nameof(vm.SeciliHizmetler),
                "Hekim yalnızca kendi kliniğinin hizmetlerini verebilir. Başka kliniğe ait: " + string.Join(", ", yanlis));
    }

    private async Task FormHazirlaAsync(VeterinerFormVm vm)
    {
        vm.Klinikler = new SelectList(await db.Klinikler.OrderBy(k => k.Ad).ToListAsync(), "Id", "Ad", vm.Veteriner.KlinikId);
        vm.TumHizmetler = await db.Hizmetler.OrderBy(h => h.Ad).ToListAsync();
    }

    private async Task<(ApplicationUser?, string?)> HesapOlusturAsync(string email, string sifre, string adSoyad)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is not null)
        {
            if (await db.Veterinerler.AnyAsync(v => v.UserId == user.Id))
                return (null, "Bu e-posta başka bir hekime bağlı.");
            // Mevcut bir üyenin veya adminin hesabı sessizce hekime çevrilmesin.
            if (await users.IsInRoleAsync(user, Roller.Uye) || await users.IsInRoleAsync(user, Roller.Admin))
                return (null, "Bu e-posta bir üye veya yönetici hesabına ait. Hekim için farklı bir e-posta girin.");
        }
        else
        {
            user = new ApplicationUser { UserName = email, Email = email, AdSoyad = adSoyad, EmailConfirmed = true };
            var sonuc = await users.CreateAsync(user, sifre);
            if (!sonuc.Succeeded) return (null, string.Join(" ", sonuc.Errors.Select(e => e.Description).Distinct()));
        }
        if (!await users.IsInRoleAsync(user, Roller.Veteriner)) await users.AddToRoleAsync(user, Roller.Veteriner);
        return (user, null);
    }
}

/// <summary>Admin tüm randevuları görür, onaylar/reddeder, siler. Kurallar yine IRandevuService'te.</summary>
public class RandevularController(IRandevuService randevular) : AdminController
{
    public async Task<IActionResult> Index(RandevuDurumu? durum, int? veterinerId)
    {
        var q = randevular.Sorgu(await BaglamAsync());
        if (durum is not null) q = q.Where(r => r.Durum == durum);
        if (veterinerId is not null) q = q.Where(r => r.VeterinerId == veterinerId);
        ViewBag.Durum = durum;
        return View(await q.OrderByDescending(r => r.Baslangic).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Onayla(int id)
    {
        var s = await randevular.OnaylaAsync(id, await BaglamAsync());
        Bildir(s.Basarili ? "Randevu onaylandı." : s.Hatalar.First(), s.Basarili ? "success" : "danger");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reddet(int id, string? neden)
    {
        var s = await randevular.ReddetAsync(id, neden, await BaglamAsync());
        Bildir(s.Basarili ? "Randevu reddedildi." : s.Hatalar.First(), s.Basarili ? "warning" : "danger");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Sil(int id)
    {
        var s = await randevular.SilAsync(id, await BaglamAsync());
        Bildir(s.Basarili ? "Randevu silindi." : s.Hatalar.First(), s.Basarili ? "warning" : "danger");
        return RedirectToAction(nameof(Index));
    }
}
