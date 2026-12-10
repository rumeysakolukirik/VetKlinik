using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

/// <summary>
/// Aşı kaydı CRUD. Listeleme (Read) evcil hayvan detay sayfasındadır.
/// Kayda yalnızca hayvanı görebilen kullanıcı (sahibi, admin, hayvana bakan hekim) erişebilir.
/// </summary>
[Authorize]
public class AsiKayitlariController(AppDbContext db, IEvcilHayvanService hayvanlar) : AppController
{
    public async Task<IActionResult> Create(int evcilHayvanId)
    {
        var hayvan = await hayvanlar.GetirAsync(evcilHayvanId, await BaglamAsync());
        if (hayvan is null) return NotFound();
        ViewBag.Hayvan = hayvan;
        return View(new AsiKaydi { EvcilHayvanId = evcilHayvanId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("EvcilHayvanId,AsiAdi,YapildigiTarih,SonrakiDozTarihi,Notlar")] AsiKaydi asi)
    {
        var hayvan = await hayvanlar.GetirAsync(asi.EvcilHayvanId, await BaglamAsync());
        if (hayvan is null) return NotFound();
        DogumdanOnceMi(asi.YapildigiTarih, hayvan);
        if (!ModelState.IsValid)
        {
            ViewBag.Hayvan = hayvan;
            return View(asi);
        }
        db.AsiKayitlari.Add(asi);
        await db.SaveChangesAsync();
        Bildir("Aşı kaydı eklendi.");
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = asi.EvcilHayvanId });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var asi = await hayvanlar.AsiGetirAsync(id, await BaglamAsync());
        if (asi is null) return NotFound();
        ViewBag.Hayvan = await hayvanlar.GetirAsync(asi.EvcilHayvanId, await BaglamAsync());
        return View(asi);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("AsiAdi,YapildigiTarih,SonrakiDozTarihi,Notlar")] AsiKaydi form)
    {
        var k = await BaglamAsync();
        var asi = await hayvanlar.AsiGetirAsync(id, k);
        if (asi is null) return NotFound();
        if (await hayvanlar.GetirAsync(asi.EvcilHayvanId, k) is { } h) DogumdanOnceMi(form.YapildigiTarih, h);
        if (!ModelState.IsValid)
        {
            form.Id = id;
            form.EvcilHayvanId = asi.EvcilHayvanId;
            ViewBag.Hayvan = await hayvanlar.GetirAsync(asi.EvcilHayvanId, k);
            return View(form);
        }
        asi.AsiAdi = form.AsiAdi;
        asi.YapildigiTarih = form.YapildigiTarih;
        asi.SonrakiDozTarihi = form.SonrakiDozTarihi;
        asi.Notlar = form.Notlar;
        await db.SaveChangesAsync();
        Bildir("Aşı kaydı güncellendi.");
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = asi.EvcilHayvanId });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var k = await BaglamAsync();
        var asi = await hayvanlar.AsiGetirAsync(id, k);
        if (asi is null) return NotFound();
        ViewBag.Hayvan = await hayvanlar.GetirAsync(asi.EvcilHayvanId, k);
        return View(asi);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var asi = await hayvanlar.AsiGetirAsync(id, await BaglamAsync());
        if (asi is null) return NotFound();
        db.AsiKayitlari.Remove(asi);
        await db.SaveChangesAsync();
        Bildir("Aşı kaydı silindi.", "warning");
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = asi.EvcilHayvanId });
    }

    /// <summary>Aşı, hayvanın doğum tarihinden önce yapılmış olamaz.</summary>
    private void DogumdanOnceMi(DateOnly yapildigiTarih, EvcilHayvan hayvan)
    {
        if (yapildigiTarih < hayvan.DogumTarihi)
            ModelState.AddModelError(nameof(AsiKaydi.YapildigiTarih),
                $"Aşı, hayvanın doğum tarihinden ({hayvan.DogumTarihi:dd.MM.yyyy}) önce yapılmış olamaz.");
    }
}
