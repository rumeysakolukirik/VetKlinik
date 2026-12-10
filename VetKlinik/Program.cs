using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using VetKlinik;
using VetKlinik.Data;
using VetKlinik.Mcp;
using VetKlinik.Models;
using VetKlinik.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Veritabanı (SQLite, Code First + Migration) ----------
Directory.CreateDirectory(Path.Combine(builder.Environment.ContentRootPath, "App_Data"));
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default")));

// ---------- Identity (üyelik + roller) ----------
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o =>
    {
        // Ödevdeki admin şifresi "sau" olduğu için şifre kuralları gevşetildi.
        o.Password.RequiredLength = 3;
        o.Password.RequireDigit = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
        o.User.RequireUniqueEmail = true;
        // Kullanıcı adı = e-posta. Varsayılan liste yalnızca İngilizce harflere izin verdiği için
        // "rümeysa@..." gibi Türkçe harfli adresler reddediliyordu. E-posta biçimi formda [EmailAddress] ile denetlenir.
        o.User.AllowedUserNameCharacters = string.Empty;
    })
    .AddErrorDescriber<TurkceKimlikHatalari>()   // Identity'nin hazır İngilizce hata mesajları yerine Türkçe
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/AccessDenied";
    // API/MCP isteklerinde login sayfasına yönlendirmek yerine 401/403 döndür.
    o.Events.OnRedirectToLogin = ctx => Yonlendir(ctx.HttpContext, ctx.RedirectUri, StatusCodes.Status401Unauthorized);
    o.Events.OnRedirectToAccessDenied = ctx => Yonlendir(ctx.HttpContext, ctx.RedirectUri, StatusCodes.Status403Forbidden);
});

// ---------- JWT (REST API + MCP istemcileri için) ----------
var jwtAnahtar = TokenService.AnahtarGetir(builder.Configuration, builder.Environment);
builder.Services.AddAuthentication()
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = TokenService.Issuer,
            ValidAudience = TokenService.Audience,
            IssuerSigningKey = jwtAnahtar,
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
    })
    // API: "Authorization: Bearer ..." başlığı varsa JWT, yoksa tarayıcı cookie'si kullanılır.
    .AddPolicyScheme(ApiAuth.Sema, "Cookie veya JWT", o => o.ForwardDefaultSelector = ctx =>
        ctx.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? JwtBearerDefaults.AuthenticationScheme
            : IdentityConstants.ApplicationScheme);

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(ApiAuth.McpPolitikasi, p => p
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser());

// ---------- Servis katmanı (MVC + API + MCP ortak) ----------
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IKullaniciBaglamiSaglayici, KullaniciBaglamiSaglayici>();
builder.Services.AddScoped<IRandevuService, RandevuService>();
builder.Services.AddScoped<IEvcilHayvanService, EvcilHayvanService>();
builder.Services.AddScoped<IKatalogService, KatalogService>();
builder.Services.AddScoped<TokenService>();

// Zorunlu alanlar açıkça [Required] ile belirtilir; SahipId gibi sunucuda atanan alanlar formdan beklenmez.
builder.Services.AddControllersWithViews(o =>
{
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    TurkceMesajlar.Uygula(o); // hazır İngilizce doğrulama mesajları yerine Türkçe
    o.ModelBinderProviders.Insert(0, new OndalikSayiBinderProvider()); // "4,5" = 4,5 (45 değil)
})
// API'de geçersiz istek (400) cevabı da diğer hatalar gibi {mesaj, detaylar} biçiminde ve Türkçe olsun
.ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
    new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new VetKlinik.Dtos.HataDto("Gönderilen bilgiler geçersiz.",
        ctx.ModelState.SelectMany(kv => kv.Value!.Errors.Select(e => TurkceMesajlar.ApiHatasi(kv.Key, e.ErrorMessage)))
            .Distinct().ToList())));

// ---------- MCP sunucusu ----------
builder.Services.AddMcpServer(o =>
    {
        o.ServerInfo = new() { Name = "VetKlinik", Version = "1.0.0" };
    })
    .WithHttpTransport(o => o.Stateless = true)
    // Türkçe karakterler (ş, ı, ğ...) ş gibi kaçışlı değil, okunur şekilde dönsün
    .WithTools<VetMcpAraclari>(new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver()
    })
    // Eksik/hatalı parametrede SDK'nın İngilizce genel hatasını Türkçe ve açıklayıcı hale getir
    .WithRequestFilters(f => f.AddCallToolFilter(next => async (ctx, ct) =>
    {
        try { return McpHataCevirici.Cevir(ctx.Params, await next(ctx, ct)); }
        catch (Exception ex) when (ex is not OperationCanceledException && ex is not ModelContextProtocol.McpException)
        {
            return McpHataCevirici.Cevir(ctx.Params, null);
        }
    }));

var app = builder.Build();

// Türkçe kültür; ancak sayılarda ondalık ayırıcı "." (HTML number input'u ile uyum için)
var tr = (CultureInfo)CultureInfo.GetCultureInfo("tr-TR").Clone();
tr.NumberFormat.NumberDecimalSeparator = ".";
tr.NumberFormat.NumberGroupSeparator = ",";
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(tr),
    SupportedCultures = [tr],
    SupportedUICultures = [tr],
    RequestCultureProviders = []
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseWhen(ctx => !ApiAuth.ApiIstegiMi(ctx.Request),
    b => b.UseStatusCodePagesWithReExecute("/Home/Durum", "?kod={0}"));
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.MapMcp("/mcp").RequireAuthorization(ApiAuth.McpPolitikasi);

await DbSeeder.SeedAsync(app.Services);

app.Run();

static Task Yonlendir(HttpContext ctx, string uri, int apiKodu)
{
    if (ApiAuth.ApiIstegiMi(ctx.Request)) ctx.Response.StatusCode = apiKodu;
    else ctx.Response.Redirect(uri);
    return Task.CompletedTask;
}

public partial class Program;
