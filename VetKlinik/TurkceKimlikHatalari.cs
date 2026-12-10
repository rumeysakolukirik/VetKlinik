using Microsoft.AspNetCore.Identity;

namespace VetKlinik;

/// <summary>
/// ASP.NET Core Identity'nin (üyelik sistemi) hazır İngilizce hata mesajlarının Türkçesi.
/// Kayıt sayfasında ve admin'in hekim hesabı açtığı ekranda bu mesajlar görünür.
/// Bu projede kullanıcı adı = e-posta olduğu için kullanıcı adı hataları e-posta diliyle yazılmıştır.
/// </summary>
public class TurkceKimlikHatalari : IdentityErrorDescriber
{
    private static IdentityError Hata(string kod, string mesaj) => new() { Code = kod, Description = mesaj };

    public override IdentityError DefaultError() => Hata(nameof(DefaultError), "Beklenmeyen bir hata oluştu.");
    public override IdentityError ConcurrencyFailure() => Hata(nameof(ConcurrencyFailure), "Kayıt başka biri tarafından değiştirildi, lütfen tekrar deneyin.");
    public override IdentityError PasswordMismatch() => Hata(nameof(PasswordMismatch), "Şifre hatalı.");
    public override IdentityError InvalidToken() => Hata(nameof(InvalidToken), "Geçersiz bağlantı veya kod.");
    public override IdentityError LoginAlreadyAssociated() => Hata(nameof(LoginAlreadyAssociated), "Bu giriş yöntemi başka bir hesaba bağlı.");
    public override IdentityError InvalidUserName(string? userName) => Hata(nameof(InvalidUserName), $"'{userName}' geçerli bir e-posta değil.");
    public override IdentityError InvalidEmail(string? email) => Hata(nameof(InvalidEmail), $"'{email}' geçerli bir e-posta değil.");
    public override IdentityError DuplicateUserName(string userName) => Hata(nameof(DuplicateUserName), "Bu e-posta ile kayıtlı bir hesap var.");
    public override IdentityError DuplicateEmail(string email) => Hata(nameof(DuplicateEmail), "Bu e-posta ile kayıtlı bir hesap var.");
    public override IdentityError InvalidRoleName(string? role) => Hata(nameof(InvalidRoleName), $"'{role}' geçerli bir rol adı değil.");
    public override IdentityError DuplicateRoleName(string role) => Hata(nameof(DuplicateRoleName), $"'{role}' rolü zaten var.");
    public override IdentityError UserAlreadyHasPassword() => Hata(nameof(UserAlreadyHasPassword), "Bu kullanıcının zaten bir şifresi var.");
    public override IdentityError UserLockoutNotEnabled() => Hata(nameof(UserLockoutNotEnabled), "Bu kullanıcı için hesap kilitleme açık değil.");
    public override IdentityError UserAlreadyInRole(string role) => Hata(nameof(UserAlreadyInRole), $"Kullanıcı zaten '{role}' rolünde.");
    public override IdentityError UserNotInRole(string role) => Hata(nameof(UserNotInRole), $"Kullanıcı '{role}' rolünde değil.");
    public override IdentityError PasswordTooShort(int length) => Hata(nameof(PasswordTooShort), $"Şifre en az {length} karakter olmalıdır.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Hata(nameof(PasswordRequiresUniqueChars), $"Şifre en az {uniqueChars} farklı karakter içermelidir.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => Hata(nameof(PasswordRequiresNonAlphanumeric), "Şifre en az bir özel karakter içermelidir.");
    public override IdentityError PasswordRequiresDigit() => Hata(nameof(PasswordRequiresDigit), "Şifre en az bir rakam içermelidir.");
    public override IdentityError PasswordRequiresLower() => Hata(nameof(PasswordRequiresLower), "Şifre en az bir küçük harf içermelidir.");
    public override IdentityError PasswordRequiresUpper() => Hata(nameof(PasswordRequiresUpper), "Şifre en az bir büyük harf içermelidir.");
    public override IdentityError RecoveryCodeRedemptionFailed() => Hata(nameof(RecoveryCodeRedemptionFailed), "Kurtarma kodu kullanılamadı.");
}
