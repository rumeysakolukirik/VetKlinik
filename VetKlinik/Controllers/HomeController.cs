using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

public class HomeController(IKatalogService katalog, AppDbContext db) : AppController
{
    public async Task<IActionResult> Index()
    {
        var vm = new AnaSayfaVm
        {
            Hizmetler = await katalog.HizmetlerAsync(),
            Veterinerler = await katalog.VeterinerlerAsync(),
            CalismaSaatleri = await CalismaSaatleriAsync()
        };
        return View(vm);
    }

    /// <summary>
    /// Ana sayfadaki çalışma saati yazısı. Sabit yazmak yerine veritabanından üretilir:
    /// her gün için hekimlerin müsaitlik aralıkları, kliniğin açılış-kapanış saatleriyle kırpılır
    /// (randevu saatleri de aynı kuralla hesaplanır). Aynı saatteki ardışık günler birleştirilir.
    /// Örnek: "Pzt–Cum 09:00–17:00 · Cmt 10:00–14:00"
    /// </summary>
    private async Task<string> CalismaSaatleriAsync()
    {
        var araliklar = await db.Musaitlikler
            .Select(m => new { m.Gun, m.BaslangicSaati, m.BitisSaati, m.Veteriner!.Klinik!.AcilisSaati, m.Veteriner.Klinik.KapanisSaati })
            .ToListAsync();

        // Gün -> (en erken başlangıç, en geç bitiş)
        var gunluk = araliklar
            .Select(a => new { a.Gun, Bas = a.BaslangicSaati > a.AcilisSaati ? a.BaslangicSaati : a.AcilisSaati,
                                       Bit = a.BitisSaati < a.KapanisSaati ? a.BitisSaati : a.KapanisSaati })
            .Where(a => a.Bas < a.Bit)
            .GroupBy(a => a.Gun)
            .ToDictionary(g => g.Key, g => $"{g.Min(a => a.Bas):HH:mm}–{g.Max(a => a.Bit):HH:mm}");

        string[] kisa = ["Paz", "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt"];
        DayOfWeek[] sira = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
                            DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];
        var parcalar = new List<string>();
        for (var i = 0; i < sira.Length; i++)
        {
            if (!gunluk.TryGetValue(sira[i], out var saat)) continue;
            var j = i;
            while (j + 1 < sira.Length && gunluk.TryGetValue(sira[j + 1], out var s) && s == saat) j++;
            var gunler = i == j ? kisa[(int)sira[i]] : $"{kisa[(int)sira[i]]}–{kisa[(int)sira[j]]}";
            parcalar.Add($"{gunler} {saat}");
            i = j;
        }
        return string.Join(" · ", parcalar);
    }

    /// <summary>404 / 403 gibi durum kodları için kullanıcı dostu sayfa.</summary>
    public IActionResult Durum(int kod)
    {
        ViewBag.Kod = kod;
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
