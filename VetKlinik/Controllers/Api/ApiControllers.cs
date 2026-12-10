using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

/// <summary>Tüm API controller'larının ortak tabanı. Entity değil DTO döner; hata gövdesi HataDto'dur.</summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiBase : ControllerBase
{
    protected Task<KullaniciBaglami> BaglamAsync() =>
        HttpContext.RequestServices.GetRequiredService<IKullaniciBaglamiSaglayici>().GetirAsync(User);

    /// <summary>Servis sonucunu doğru HTTP durum koduna çevirir (404 / 400).</summary>
    protected ActionResult HataSonucu(IslemSonucu s) => s.Bulunamadi
        ? NotFound(new HataDto(s.Hatalar.First()))
        : BadRequest(new HataDto("İşlem gerçekleştirilemedi.", s.Hatalar));

    /// <summary>YYYY-MM-DD tarihini çözer; 2000-2100 dışındaki yıllar geçersiz sayılır (uç tarihlerde taşmayı önler).</summary>
    protected static bool TarihCoz(string? metin, out DateOnly tarih) =>
        DateOnly.TryParseExact(metin, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out tarih)
        && tarih.Year is >= 2000 and <= 2100;
}

/// <summary>POST /api/auth/token — e-posta/şifre ile JWT alır (MCP ve API istemcileri için).</summary>
[Route("api/auth")]
public class AuthApiController(UserManager<ApplicationUser> users, TokenService tokens) : ApiBase
{
    [HttpPost("token")]
    [ProducesResponseType<TokenDto>(200)]
    [ProducesResponseType<HataDto>(401)]
    public async Task<ActionResult<TokenDto>> Token(TokenIstegiDto istek)
    {
        var user = await users.FindByEmailAsync(istek.Email);
        if (user is null || !await users.CheckPasswordAsync(user, istek.Sifre))
            return Unauthorized(new HataDto("E-posta veya şifre hatalı."));
        return Ok(await tokens.UretAsync(user));
    }
}

/// <summary>Herkese açık hizmet listesi.</summary>
[Route("api/hizmetler")]
public class HizmetlerApiController(IKatalogService katalog) : ApiBase
{
    [HttpGet]
    public async Task<ActionResult<List<HizmetDto>>> Listele([FromQuery] int? klinikId) =>
        Ok(await katalog.HizmetlerAsync(klinikId));
}

/// <summary>Veteriner hekimler: tümü veya hizmet/uzmanlık/klinik filtresiyle (LINQ).</summary>
[Route("api/veterinerler")]
public class VeterinerlerApiController(IKatalogService katalog) : ApiBase
{
    /// <example>GET /api/veterinerler?hizmetId=1&amp;uzmanlik=Cerrahi</example>
    [HttpGet]
    public async Task<ActionResult<List<VeterinerDto>>> Listele(
        [FromQuery] int? hizmetId, [FromQuery] string? uzmanlik, [FromQuery] int? klinikId) =>
        Ok(await katalog.VeterinerlerAsync(hizmetId, uzmanlik, klinikId));

    [HttpGet("{id:int}")]
    [ProducesResponseType<VeterinerDto>(200)]
    [ProducesResponseType<HataDto>(404)]
    public async Task<ActionResult<VeterinerDto>> Getir(int id)
    {
        var v = await katalog.VeterinerAsync(id);
        return v is null ? NotFound(new HataDto("Veteriner hekim bulunamadı.")) : Ok(v);
    }
}

/// <summary>Belirli bir tarihte, seçilen hizmet için uygun hekimler ve boş saatler.</summary>
[Route("api/uygun-saatler")]
public class UygunSaatlerApiController(IRandevuService randevular) : ApiBase
{
    /// <example>GET /api/uygun-saatler?hizmetId=1&amp;tarih=2026-11-25</example>
    [HttpGet]
    [ProducesResponseType<UygunSaatlerDto>(200)]
    [ProducesResponseType<HataDto>(400)]
    [ProducesResponseType<HataDto>(404)]
    public async Task<ActionResult<UygunSaatlerDto>> Getir([FromQuery] int hizmetId, [FromQuery] string? tarih,
        [FromQuery] int? veterinerId)
    {
        if (!TarihCoz(tarih, out var gun))
            return BadRequest(new HataDto("tarih parametresi YYYY-MM-DD biçiminde, 2000-2100 arasında geçerli bir tarih olmalıdır."));
        var sonuc = await randevular.UygunSaatlerAsync(hizmetId, gun, veterinerId);
        return sonuc is null ? NotFound(new HataDto("Hizmet bulunamadı.")) : Ok(sonuc);
    }
}

/// <summary>Kullanıcının evcil hayvanları ve aşı takvimi. Başkasının hayvanı için 404 döner.</summary>
[Route("api/evcil-hayvanlar")]
[Authorize(AuthenticationSchemes = ApiAuth.Sema)]
public class EvcilHayvanlarApiController(IEvcilHayvanService hayvanlar) : ApiBase
{
    [HttpGet]
    public async Task<ActionResult<List<EvcilHayvanDto>>> Listele()
    {
        var k = await BaglamAsync();
        var liste = await hayvanlar.Sorgu(k).OrderBy(e => e.Ad).ToListAsync();
        return Ok(liste.Select(e => e.ToDto()));
    }

    /// <summary>Aşı geçmişi + yaklaşan + gecikmiş dozlar.</summary>
    [HttpGet("{id:int}/asilar")]
    [ProducesResponseType<AsiTakvimiDto>(200)]
    [ProducesResponseType<HataDto>(404)]
    public async Task<ActionResult<AsiTakvimiDto>> Asilar(int id)
    {
        var takvim = await hayvanlar.AsiTakvimiAsync(id, await BaglamAsync());
        return takvim is null ? NotFound(new HataDto("Evcil hayvan bulunamadı.")) : Ok(takvim);
    }
}

/// <summary>Randevular: listeleme, oluşturma (201), onay/red, iptal.</summary>
[Route("api/randevular")]
[Authorize(AuthenticationSchemes = ApiAuth.Sema)]
public class RandevularApiController(IRandevuService randevular) : ApiBase
{
    [HttpGet]
    public async Task<ActionResult<List<RandevuDto>>> Listele([FromQuery] RandevuDurumu? durum,
        [FromQuery] string? baslangic, [FromQuery] string? bitis)
    {
        var q = randevular.Sorgu(await BaglamAsync());
        if (durum is not null) q = q.Where(r => r.Durum == durum);
        if (TarihCoz(baslangic, out var b)) q = q.Where(r => r.Baslangic >= b.ToDateTime(TimeOnly.MinValue));
        if (TarihCoz(bitis, out var e)) q = q.Where(r => r.Baslangic < e.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var liste = await q.OrderByDescending(r => r.Baslangic).ToListAsync();
        return Ok(liste.Select(r => r.ToDto()));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<RandevuDto>(200)]
    [ProducesResponseType<HataDto>(404)]
    public async Task<ActionResult<RandevuDto>> Getir(int id)
    {
        var r = await randevular.GetirAsync(id, await BaglamAsync());
        return r is null ? NotFound(new HataDto("Randevu bulunamadı.")) : Ok(r.ToDto());
    }

    [HttpPost]
    [ProducesResponseType<RandevuDto>(201)]
    [ProducesResponseType<HataDto>(400)]
    [ProducesResponseType<HataDto>(404)]
    public async Task<ActionResult<RandevuDto>> Olustur(RandevuOlusturDto dto)
    {
        var sonuc = await randevular.OlusturAsync(dto, await BaglamAsync());
        if (!sonuc.Basarili) return HataSonucu(sonuc);
        return CreatedAtAction(nameof(Getir), new { id = sonuc.Veri!.Id }, sonuc.Veri.ToDto());
    }

    [HttpPut("{id:int}/onayla")]
    [Authorize(AuthenticationSchemes = ApiAuth.Sema, Roles = $"{Roller.Admin},{Roller.Veteriner}")]
    public async Task<ActionResult> Onayla(int id)
    {
        var s = await randevular.OnaylaAsync(id, await BaglamAsync());
        return s.Basarili ? NoContent() : HataSonucu(s);
    }

    [HttpPut("{id:int}/reddet")]
    [Authorize(AuthenticationSchemes = ApiAuth.Sema, Roles = $"{Roller.Admin},{Roller.Veteriner}")]
    public async Task<ActionResult> Reddet(int id, [FromQuery] string? neden)
    {
        var s = await randevular.ReddetAsync(id, neden, await BaglamAsync());
        return s.Basarili ? NoContent() : HataSonucu(s);
    }

    [HttpDelete("{id:int}")]
    public async Task<ActionResult> IptalEt(int id)
    {
        var s = await randevular.IptalEtAsync(id, await BaglamAsync());
        return s.Basarili ? NoContent() : HataSonucu(s);
    }
}

/// <summary>Admin raporu: hizmet türüne göre randevu sayısı ve ciro.</summary>
[Route("api/raporlar")]
[Authorize(AuthenticationSchemes = ApiAuth.Sema, Roles = Roller.Admin)]
public class RaporlarApiController(IKatalogService katalog) : ApiBase
{
    /// <example>GET /api/raporlar/hizmet?baslangic=2026-01-01&amp;bitis=2026-12-31</example>
    [HttpGet("hizmet")]
    [ProducesResponseType<HizmetRaporuDto>(200)]
    [ProducesResponseType<HataDto>(400)]
    public async Task<ActionResult<HizmetRaporuDto>> HizmetRaporu([FromQuery] string? baslangic, [FromQuery] string? bitis)
    {
        DateOnly? b = null, e = null;
        if (!string.IsNullOrEmpty(baslangic)) { if (!TarihCoz(baslangic, out var x)) return BadRequest(new HataDto("baslangic YYYY-MM-DD biçiminde, 2000-2100 arasında olmalı.")); b = x; }
        if (!string.IsNullOrEmpty(bitis)) { if (!TarihCoz(bitis, out var y)) return BadRequest(new HataDto("bitis YYYY-MM-DD biçiminde, 2000-2100 arasında olmalı.")); e = y; }
        if (b > e) return BadRequest(new HataDto("Başlangıç tarihi bitişten sonra olamaz."));
        return Ok(await katalog.HizmetRaporuAsync(b, e));
    }
}
