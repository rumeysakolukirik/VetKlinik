using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Dtos;
using VetKlinik.Models;

namespace VetKlinik.ViewModels;

public class AnaSayfaVm
{
    public List<HizmetDto> Hizmetler { get; set; } = [];
    public List<VeterinerDto> Veterinerler { get; set; } = [];
    /// <summary>Hekimlerin müsaitlik ve klinik saatlerinden üretilen çalışma saati yazısı (ör. "Pzt–Cum 09:00–17:00").</summary>
    public string CalismaSaatleri { get; set; } = string.Empty;
}

public class GirisVm
{
    [Required(ErrorMessage = "E-posta zorunludur."), EmailAddress(ErrorMessage = "Geçerli bir e-posta girin.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur."), DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Sifre { get; set; } = string.Empty;

    [Display(Name = "Beni hatırla")]
    public bool BeniHatirla { get; set; }
}

public class KayitVm
{
    [Required(ErrorMessage = "Ad soyad zorunludur."), StringLength(100, MinimumLength = 3, ErrorMessage = "Ad soyad 3-100 karakter olmalıdır.")]
    [Display(Name = "Ad Soyad")]
    public string AdSoyad { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta zorunludur."), EmailAddress(ErrorMessage = "Geçerli bir e-posta girin.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Geçerli bir telefon girin.")]
    [Display(Name = "Telefon")]
    public string? Telefon { get; set; }

    [Required(ErrorMessage = "Şifre zorunludur."), StringLength(100, MinimumLength = 6, ErrorMessage = "Şifre en az 6 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Sifre { get; set; } = string.Empty;

    [Compare(nameof(Sifre), ErrorMessage = "Şifreler eşleşmiyor.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre (tekrar)")]
    public string SifreTekrar { get; set; } = string.Empty;
}

/// <summary>Evcil hayvan formu: entity + isteğe bağlı fotoğraf dosyası.</summary>
public class EvcilHayvanFormVm
{
    public EvcilHayvan Hayvan { get; set; } = new() { DogumTarihi = DateOnly.FromDateTime(DateTime.Today.AddYears(-1)) };

    [Display(Name = "Fotoğraf (jpg/png, en fazla 2 MB)")]
    public IFormFile? Fotograf { get; set; }

    /// <summary>Admin başka bir üye adına hayvan eklerken sahibi seçer.</summary>
    [Display(Name = "Sahibi")]
    public string? SahipId { get; set; }
    public SelectList? Sahipler { get; set; }
}

public class RandevuFormVm
{
    public int? Id { get; set; }

    [Display(Name = "Evcil Hayvan")]
    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçin.")]
    public int EvcilHayvanId { get; set; }

    [Display(Name = "Hizmet")]
    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçin.")]
    public int HizmetId { get; set; }

    [Display(Name = "Veteriner Hekim")]
    [Range(1, int.MaxValue, ErrorMessage = "Hekim seçin.")]
    public int VeterinerId { get; set; }

    [Required(ErrorMessage = "Tarih seçin.")]
    [DataType(DataType.Date)]
    [Display(Name = "Tarih")]
    public DateOnly? Tarih { get; set; }

    [Required(ErrorMessage = "Saat seçin.")]
    [DataType(DataType.Time)]
    [Display(Name = "Saat")]
    public TimeOnly? Saat { get; set; }

    [StringLength(500)]
    [Display(Name = "Hekime notunuz")]
    public string? Not { get; set; }

    public SelectList? Hayvanlar { get; set; }
    public List<HizmetDto> Hizmetler { get; set; } = [];
    public List<VeterinerDto> Veterinerler { get; set; } = [];
}

public class MuayeneNotuVm
{
    public int RandevuId { get; set; }
    public Randevu? Randevu { get; set; }

    [Required(ErrorMessage = "Muayene notu zorunludur.")]
    [StringLength(2000, MinimumLength = 5, ErrorMessage = "Not 5-2000 karakter olmalıdır.")]
    [Display(Name = "Muayene Notu")]
    public string MuayeneNotu { get; set; } = string.Empty;
}

public class VeterinerFormVm
{
    public Veteriner Veteriner { get; set; } = new();

    [Display(Name = "Verebildiği Hizmetler")]
    public List<int> SeciliHizmetler { get; set; } = [];

    [Display(Name = "Uzmanlık Alanları")]
    public List<string> SeciliUzmanliklar { get; set; } = [];

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta girin.")]
    [Display(Name = "Giriş e-postası (isteğe bağlı)")]
    public string? HesapEmail { get; set; }

    [StringLength(100, MinimumLength = 6, ErrorMessage = "Şifre en az 6 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Giriş şifresi")]
    public string? HesapSifre { get; set; }

    public SelectList? Klinikler { get; set; }
    public List<Hizmet> TumHizmetler { get; set; } = [];
    public string? MevcutHesapEmail { get; set; }
}

public class DashboardVm
{
    public int KlinikSayisi { get; set; }
    public int HizmetSayisi { get; set; }
    public int VeterinerSayisi { get; set; }
    public int UyeSayisi { get; set; }
    public int HayvanSayisi { get; set; }
    public int BekleyenRandevu { get; set; }
    public int BugunkuRandevu { get; set; }
    public List<Randevu> SonBekleyenler { get; set; } = [];
}
