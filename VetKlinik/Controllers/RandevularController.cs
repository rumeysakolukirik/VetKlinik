using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>
/// Hayvan sahibinin randevuları (CRUD). Tüm kurallar IRandevuService'tedir;
/// controller yalnızca formu servise iletir ve hataları ekranda gösterir.
/// </summary>
[Authorize]
public class RandevularController(
    IRandevuService randevular,
    IEvcilHayvanService hayvanlar,
    IKatalogService katalog) : AppController
{
    public async Task<IActionResult> Index(RandevuDurumu? durum)
    {
        var k = await BaglamAsync();
        // Bu sayfa "benim randevularım"dır; hekimin kendi hasta randevuları Veteriner Paneli'ndedir.
        var q = randevular.Sorgu(k);
        if (!k.IsAdmin) q = q.Where(r => r.EvcilHayvan!.SahipId == k.UserId);
        if (durum is not null) q = q.Where(r => r.Durum == durum);
        ViewBag.Durum = durum;
        return View(await q.OrderByDescending(r => r.Baslangic).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var r = await randevular.GetirAsync(id, await BaglamAsync());
        return r is null ? NotFound() : View(r);
    }

    public async Task<IActionResult> Create(int? evcilHayvanId, int? hizmetId)
    {
        var vm = new RandevuFormVm
        {
            EvcilHayvanId = evcilHayvanId ?? 0,
            HizmetId = hizmetId ?? 0,
            Tarih = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
        };
        await FormHazirlaAsync(vm);
        if (vm.Hayvanlar!.Count() == 0)
        {
            Bildir("Randevu almak için önce bir evcil hayvan eklemelisiniz.", "info");
            return RedirectToAction("Create", "EvcilHayvanlar");
        }
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RandevuFormVm vm)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await randevular.OlusturAsync(Talep(vm), await BaglamAsync());
            if (sonuc.Basarili)
            {
                Bildir("Randevu talebiniz alındı. Durum: Bekliyor (hekim/admin onayı gerekli).");
                return RedirectToAction(nameof(Details), new { id = sonuc.Veri!.Id });
            }
            HatalariEkle(sonuc); // ör. "Hekim 10:00-10:30 arasında başka bir randevuda"
        }
        await FormHazirlaAsync(vm);
        return View(vm);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var k = await BaglamAsync();
        var r = await randevular.GetirAsync(id, k);
        if (r is null || !(k.IsAdmin || r.EvcilHayvan!.SahipId == k.UserId)) return NotFound();
        if (r.Durum != RandevuDurumu.Bekliyor)
        {
            Bildir("Yalnızca onay bekleyen randevular düzenlenebilir.", "warning");
            return RedirectToAction(nameof(Details), new { id });
        }
        var vm = new RandevuFormVm
        {
            Id = r.Id, EvcilHayvanId = r.EvcilHayvanId, HizmetId = r.HizmetId, VeterinerId = r.VeterinerId,
            Tarih = DateOnly.FromDateTime(r.Baslangic), Saat = TimeOnly.FromDateTime(r.Baslangic), Not = r.SahipNotu
        };
        await FormHazirlaAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, RandevuFormVm vm)
    {
        vm.Id = id;
        if (ModelState.IsValid)
        {
            var sonuc = await randevular.GuncelleAsync(id, Talep(vm), await BaglamAsync());
            if (sonuc.Bulunamadi) return NotFound();
            if (sonuc.Basarili)
            {
                Bildir("Randevu güncellendi.");
                return RedirectToAction(nameof(Details), new { id });
            }
            HatalariEkle(sonuc);
        }
        await FormHazirlaAsync(vm);
        return View(vm);
    }

    public async Task<IActionResult> Delete(int id)
    {
        var k = await BaglamAsync();
        var r = await randevular.GetirAsync(id, k);
        if (r is null || !(k.IsAdmin || r.EvcilHayvan!.SahipId == k.UserId)) return NotFound();
        return View(r);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var sonuc = await randevular.SilAsync(id, await BaglamAsync());
        if (sonuc.Bulunamadi) return NotFound();
        if (!sonuc.Basarili)
        {
            Bildir(sonuc.Hatalar.First(), "danger");
            return RedirectToAction(nameof(Details), new { id });
        }
        Bildir("Randevu silindi.", "warning");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Iptal(int id)
    {
        var sonuc = await randevular.IptalEtAsync(id, await BaglamAsync());
        if (sonuc.Bulunamadi) return NotFound();
        Bildir(sonuc.Basarili ? "Randevu iptal edildi." : sonuc.Hatalar.First(), sonuc.Basarili ? "warning" : "danger");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ------------- yardımcılar -------------

    private static RandevuOlusturDto Talep(RandevuFormVm vm) => new()
    {
        EvcilHayvanId = vm.EvcilHayvanId,
        HizmetId = vm.HizmetId,
        VeterinerId = vm.VeterinerId,
        Baslangic = vm.Tarih!.Value.ToDateTime(vm.Saat!.Value),
        Not = vm.Not
    };

    private async Task FormHazirlaAsync(RandevuFormVm vm)
    {
        var k = await BaglamAsync();
        var q = hayvanlar.Sorgu(k);
        if (!k.IsAdmin) q = q.Where(e => e.SahipId == k.UserId);
        var liste = await q.OrderBy(e => e.Ad).ToListAsync();
        vm.Hayvanlar = new SelectList(
            liste.Select(e => new { e.Id, Ad = k.IsAdmin ? $"{e.Ad} ({e.Sahip?.AdSoyad})" : $"{e.Ad} ({e.Tur})" }),
            "Id", "Ad", vm.EvcilHayvanId);
        vm.Hizmetler = await katalog.HizmetlerAsync();
        vm.Veterinerler = await katalog.VeterinerlerAsync();
    }
}
