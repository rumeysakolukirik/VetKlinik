using Microsoft.AspNetCore.Mvc;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

/// <summary>MVC controller'ları için ortak yardımcılar.</summary>
public abstract class AppController : Controller
{
    protected Task<KullaniciBaglami> BaglamAsync() =>
        HttpContext.RequestServices.GetRequiredService<IKullaniciBaglamiSaglayici>().GetirAsync(User);

    protected void Bildir(string mesaj, string tur = "success") { TempData["Mesaj"] = mesaj; TempData["MesajTuru"] = tur; }

    /// <summary>Servis hatalarını formun üstünde gösterilecek şekilde ModelState'e ekler.</summary>
    protected void HatalariEkle(IslemSonucu s)
    {
        foreach (var h in s.Hatalar) ModelState.AddModelError(string.Empty, h);
    }
}
