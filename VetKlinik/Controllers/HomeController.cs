using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

public class HomeController(IKatalogService katalog) : AppController
{
    public async Task<IActionResult> Index()
    {
        var vm = new AnaSayfaVm
        {
            Hizmetler = await katalog.HizmetlerAsync(),
            Veterinerler = await katalog.VeterinerlerAsync()
        };
        return View(vm);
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
