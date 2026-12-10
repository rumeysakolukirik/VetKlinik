using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

public class AccountController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    TokenService tokens) : AppController
{
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View(new GirisVm());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(GirisVm vm, string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (!ModelState.IsValid) return View(vm);

        var sonuc = await signIn.PasswordSignInAsync(vm.Email, vm.Sifre, vm.BeniHatirla, lockoutOnFailure: false);
        if (!sonuc.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "E-posta veya şifre hatalı.");
            return View(vm);
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        var user = await users.FindByEmailAsync(vm.Email);
        if (await users.IsInRoleAsync(user!, Roller.Admin)) return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        if (await users.IsInRoleAsync(user!, Roller.Veteriner)) return RedirectToAction("Index", "VeterinerPanel");
        return RedirectToAction("Index", "Randevular");
    }

    [HttpGet]
    public IActionResult Register() => View(new KayitVm());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(KayitVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = new ApplicationUser
        {
            UserName = vm.Email, Email = vm.Email, AdSoyad = vm.AdSoyad, PhoneNumber = vm.Telefon
        };
        var sonuc = await users.CreateAsync(user, vm.Sifre);
        if (!sonuc.Succeeded)
        {
            // Mesajlar TurkceKimlikHatalari'ndan Türkçe gelir. Aynı e-posta için Identity iki hata verir
            // (DuplicateUserName + DuplicateEmail); ikisi de aynı mesaj olduğundan bir kez gösterilir.
            foreach (var mesaj in sonuc.Errors.Select(e => e.Description).Distinct())
                ModelState.AddModelError(string.Empty, mesaj);
            return View(vm);
        }

        // Kayıt olan herkes "Uye" (hayvan sahibi) rolündedir.
        await users.AddToRoleAsync(user, Roller.Uye);
        await signIn.SignInAsync(user, isPersistent: false);
        Bildir("Hoş geldiniz! Şimdi evcil hayvanınızı ekleyebilirsiniz.");
        return RedirectToAction("Create", "EvcilHayvanlar");
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    public IActionResult AccessDenied() => View();

    /// <summary>MCP istemcisi (Claude Desktop, MCP Inspector) ve API testi için kişisel JWT üretir.</summary>
    [Authorize, HttpGet]
    public async Task<IActionResult> ApiToken()
    {
        await DenemeAnahtariHazirlaAsync();
        return View();
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApiToken(bool uret)
    {
        var user = await users.GetUserAsync(User);
        ViewBag.Token = await tokens.UretAsync(user!);
        await DenemeAnahtariHazirlaAsync();
        return View();
    }

    /// <summary>
    /// Sayfadaki "Araçları dene" bölümü, tarayıcıdan /mcp ucunu çağırır. /mcp yalnızca JWT kabul ettiği için
    /// bu bölüme o kullanıcıya ait, 1 saat geçerli kısa ömürlü bir anahtar verilir.
    /// </summary>
    private async Task DenemeAnahtariHazirlaAsync()
    {
        var user = await users.GetUserAsync(User);
        ViewBag.DenemeAnahtari = (await tokens.UretAsync(user!, TimeSpan.FromHours(1))).Token;
    }
}
