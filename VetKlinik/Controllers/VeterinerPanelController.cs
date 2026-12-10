using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>Veteriner rolü: kendi randevularını onaylar/reddeder, tamamlanan randevulara muayene notu girer.</summary>
[Authorize(Roles = Roller.Veteriner)]
public class VeterinerPanelController(IRandevuService randevular) : AppController
{
    public async Task<IActionResult> Index(RandevuDurumu? durum, bool gecmis = false)
    {
        var k = await BaglamAsync();
        if (!k.IsVeteriner)
        {
            Bildir("Hesabınız bir hekim kaydına bağlı değil. Lütfen admin ile iletişime geçin.", "danger");
            return RedirectToAction("Index", "Home");
        }

        var q = randevular.Sorgu(k).Where(r => r.VeterinerId == k.VeterinerId);
        if (durum is not null) q = q.Where(r => r.Durum == durum);
        q = gecmis ? q.Where(r => r.Baslangic < DateTime.Today) : q.Where(r => r.Baslangic >= DateTime.Today);

        ViewBag.Durum = durum;
        ViewBag.Gecmis = gecmis;
        // Yalnızca saati henüz gelmemiş bekleyenler sayılır (saati geçmiş bekleyen randevu onaylanamaz)
        var simdi = DateTime.Now;
        ViewBag.BekleyenSayisi = await randevular.Sorgu(k)
            .CountAsync(r => r.VeterinerId == k.VeterinerId && r.Durum == RandevuDurumu.Bekliyor
                             && r.Baslangic > simdi);
        var liste = gecmis ? q.OrderByDescending(r => r.Baslangic) : q.OrderBy(r => r.Baslangic);
        return View(await liste.ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Onayla(int id)
    {
        var s = await randevular.OnaylaAsync(id, await BaglamAsync());
        if (s.Bulunamadi) return NotFound();
        Bildir(s.Basarili ? "Randevu onaylandı." : s.Hatalar.First(), s.Basarili ? "success" : "danger");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reddet(int id, string? neden)
    {
        var s = await randevular.ReddetAsync(id, neden, await BaglamAsync());
        if (s.Bulunamadi) return NotFound();
        Bildir(s.Basarili ? "Randevu reddedildi." : s.Hatalar.First(), s.Basarili ? "warning" : "danger");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Tamamla(int id)
    {
        var k = await BaglamAsync();
        var r = await randevular.GetirAsync(id, k);
        if (r is null || r.VeterinerId != k.VeterinerId) return NotFound();
        if (r.Baslangic > DateTime.Now)
        {
            Bildir($"Randevu saati ({r.Baslangic:dd.MM.yyyy HH:mm}) gelmeden muayene notu girilemez.", "warning");
            return RedirectToAction(nameof(Index));
        }
        return View(new MuayeneNotuVm { RandevuId = id, Randevu = r, MuayeneNotu = r.MuayeneNotu ?? "" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Tamamla(MuayeneNotuVm vm)
    {
        var k = await BaglamAsync();
        if (ModelState.IsValid)
        {
            var s = await randevular.TamamlaAsync(vm.RandevuId, vm.MuayeneNotu, k);
            if (s.Bulunamadi) return NotFound();
            if (s.Basarili)
            {
                Bildir("Muayene notu kaydedildi, randevu tamamlandı.");
                return RedirectToAction(nameof(Index));
            }
            HatalariEkle(s);
        }
        vm.Randevu = await randevular.GetirAsync(vm.RandevuId, k);
        if (vm.Randevu is null) return NotFound();
        return View(vm);
    }
}
