# Pati Veteriner — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| | |
|---|---|
| **Öğrenci No** | B231200006 |
| **Ad Soyad** | Rümeysa Kolukırık |
| **Ders Grubu** | 1. Öğretim A Grubu |
| **GitHub** | https://github.com/rumeysakolukirik/VetKlinik |

Sakarya Üniversitesi · Web Programlama · 2026-2027 Güz Dönemi Proje Ödevi

---

## 1. Proje Tanıtımı

**Pati Veteriner**, ASP.NET Core MVC (.NET 10) ile geliştirilmiş bir veteriner kliniği randevu ve hasta takip sistemidir.

- **Hayvan sahipleri** üye olur, birden fazla evcil hayvan (tür, ırk, doğum tarihi, kilo, fotoğraf) kaydeder, aşı takvimini izler ve hizmet + hekim + saat seçerek randevu alır.
- **Veteriner hekimler** kendi randevularını onaylar/reddeder ve tamamlanan randevulara muayene notu girer.
- **Admin** klinik, hizmet, hekim ve müsaitlik saatlerini yönetir; tüm randevuları görür; hizmet bazlı ciro raporunu inceler.
- Uygulama bir **MCP (Model Context Protocol) sunucusu** içerir: Claude Desktop / VS Code / MCP Inspector gibi bir yapay zekâ asistanı "Pamuk'un bir sonraki aşısı ne zaman?" sorusunun cevabını doğrudan bu uygulamadan alır, hatta randevu oluşturabilir.

### Kullanılan teknolojiler

ASP.NET Core MVC (.NET 10) · C# · Entity Framework Core 10 (Code First + Migration) · SQLite · LINQ · ASP.NET Core Identity · JWT Bearer · ModelContextProtocol.AspNetCore (MCP C# SDK) · Bootstrap 5 · jQuery + jQuery Validation · Chart.js

### Roller ve demo hesaplar

| Rol | E-posta | Şifre | Yetkiler |
|---|---|---|---|
| Admin | `b231200006@sakarya.edu.tr` | `sau` | Her şey, admin paneli, rapor |
| Veteriner | `ayse.vet@vetklinik.com` (ayrıca `mehmet.vet@…`, `zeynep.vet@…`) | `vet123` | Kendi randevularını onay/red, muayene notu |
| Üye | `uye@ornek.com` (hayvanları: Pamuk, Karabaş) | `uye123` | Kendi hayvanları, aşıları, randevuları |
| Üye | `uye2@ornek.com` (hayvanı: Boncuk) | `uye123` | Yetkilendirme testi için ikinci üye |

> Demo verileri uygulama ilk açıldığında `Data/DbSeeder.cs` tarafından oluşturulur.

---

## 2. Kurulum ve Çalıştırma

Gereksinim: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

```powershell
git clone https://github.com/rumeysakolukirik/VetKlinik.git
cd VetKlinik
dotnet tool restore              # dotnet-ef aracını yükler
dotnet run --project VetKlinik --launch-profile http
```

Uygulama `http://localhost:5080` adresinde açılır. Veritabanı (`VetKlinik/App_Data/vetklinik.db`) ilk çalıştırmada migration'lar uygulanarak otomatik oluşturulur.

### Gizli bilgiler depoda yok

- Veritabanı SQLite dosyasıdır, parola içermez; `App_Data/` klasörü `.gitignore` ile depo dışındadır.
- JWT imza anahtarı **depoda değildir**. `Jwt:Key` ayarı user-secrets veya ortam değişkeniyle verilebilir:
  ```powershell
  dotnet user-secrets set "Jwt:Key" "<en az 32 karakterlik rastgele bir değer>" --project VetKlinik
  ```
  Verilmezse uygulama ilk açılışta rastgele bir anahtar üretip `App_Data/jwt.key` dosyasına (git'e girmeyen) yazar.

---

## 3. Mimari

```
VetKlinik/
├── Models/            Entity sınıfları (Klinik, Hizmet, Veteriner, Musaitlik, EvcilHayvan, AsiKaydi, Randevu, ApplicationUser)
├── Data/              AppDbContext (Fluent API ilişkileri), DbSeeder, Migrations/
├── Services/          ★ İş kuralları — MVC, REST API ve MCP'nin ORTAK servis katmanı
│   ├── RandevuService     uygun saat hesabı, çakışma kontrolü, onay/red/tamamlama
│   ├── EvcilHayvanService erişim kuralları, aşı takvimi (yaklaşan / gecikmiş dozlar)
│   ├── KatalogService     hizmet/hekim listeleri (LINQ filtreleri), ciro raporu (GroupBy)
│   └── TokenService       JWT üretimi
├── Controllers/       MVC controller'ları (Account, EvcilHayvanlar, AsiKayitlari, Randevular, VeterinerPanel)
├── Controllers/Api/   REST API controller'ları (DTO döner)
├── Areas/Admin/       Admin paneli (Dashboard, Klinikler, Hizmetler, Veterinerler, Randevular, Rapor)
├── Mcp/               MCP araçları (VetMcpAraclari)
├── Dtos/              API ve MCP'nin döndürdüğü DTO'lar
└── Views/             Razor görünümleri (Bootstrap 5)

araclar/McpIstemci/    MCP sunucusunu test eden küçük C# istemcisi (resmî ModelContextProtocol SDK)
```

**İş kuralları tek yerde:** Örneğin randevu çakışma kontrolü yalnızca `RandevuService.UygunlukHatalariAsync` içindedir. MVC'deki "Randevu Al" formu, `POST /api/randevular` ve MCP'deki `randevu_olustur` aracı aynı `IRandevuService.OlusturAsync` metodunu çağırır.

### Randevu kuralları (`RandevuService`)

Bir randevu ancak şu koşulların hepsi sağlanırsa oluşturulur; sağlanmazsa kullanıcıya **nedeni** gösterilir:

1. Geçmiş bir zamana alınamaz.
2. Seçilen hekim o hizmeti veriyor olmalıdır.
3. `[başlangıç, başlangıç + hizmet süresi)` aralığı klinik çalışma saatleri içinde olmalıdır.
4. Aynı aralık hekimin o günkü müsaitlik aralıklarından birinin içinde olmalıdır.
5. Hekimin "Bekliyor" veya "Onaylandı" durumundaki başka bir randevusuyla **çakışmamalıdır** (hizmet süresi dahil: `r.Baslangic < yeniBitis && r.Bitis > yeniBaslangic`).
6. Aynı evcil hayvanın aynı anda başka randevusu olmamalıdır.

Randevu **Bekliyor** durumunda oluşur → Admin veya ilgili hekim **Onaylar / Reddeder** → randevu saati geldikten sonra hekim muayene notu girince **Tamamlandı** olur. Sahip, başlamamış randevusunu **İptal** edebilir.

Kayıt bütünlüğü: Üye, onaylanmış veya tamamlanmış randevuyu silemez. Böyle bir randevusu olan hayvanı da silemez, çünkü muayene geçmişi ve ciro kaydı korunur. Admin bu kayıtları silebilir.

Diğer kurallar:
- Saati geçmiş bir randevu onaylanamaz, sadece reddedilebilir.
- Randevu en fazla 6 ay ileriye alınabilir.
- Bir üyenin iki hayvanı aynı adı taşıyamaz (Pamuk = pamuk). MCP araçları hayvanı adıyla bulduğu için bu kural, yanlış hayvanın seçilmesini önler.
- Doğum tarihi gelecekte veya 100 yıldan eski olamaz. Aşı, hayvanın doğumundan önce yapılmış olamaz; sonraki doz en fazla 10 yıl sonrası olabilir.
- Kilo ve ücret alanlarında Türkçe yazım geçerlidir: `4,5` ve `4.5` ikisi de 4,5 olarak kaydedilir (`OndalikSayiBinder`).
- Bir hekim yalnızca kendi kliniğinin hizmetlerini verebilir. Böylece randevu, hizmetin göründüğü kliniğin saatlerine göre alınır.

### Yetkilendirme (id değiştirme koruması)

Her sorgu, kullanıcının rolüne göre filtrelenmiş bir `IQueryable` üzerinden yapılır (`RandevuService.Sorgu(k)`, `EvcilHayvanService.Sorgu(k)`):

- Üye → yalnızca `SahipId == kendi Id'si` olan kayıtlar
- Veteriner → kendi randevuları + kendisine randevu almış hayvanlar
- Admin → tümü

Bu yüzden `uye@ornek.com` ile giriş yapıp adres çubuğuna `uye2@ornek.com`'un hayvanının id'sini (ör. `/EvcilHayvanlar/Details/3`) yazmak **404** döndürür. API ve MCP de aynı servisleri kullandığı için aynı koruma geçerlidir. Formlarda `SahipId` gibi alanlar formdan alınmaz, sunucuda atanır (overposting koruması).

---

## 4. Veritabanı Modeli (ER Diyagramı)

```mermaid
erDiagram
    AspNetUsers ||--o{ EvcilHayvan : "sahibi"
    AspNetUsers |o--o| Veteriner : "giriş hesabı"
    Klinik ||--o{ Hizmet : sunar
    Klinik ||--o{ Veteriner : "görev yapar"
    Veteriner }o--o{ Hizmet : "VeterinerHizmetleri"
    Veteriner ||--o{ Musaitlik : "çalışma saatleri"
    EvcilHayvan ||--o{ AsiKaydi : "aşı geçmişi"
    EvcilHayvan ||--o{ Randevu : alır
    Veteriner ||--o{ Randevu : "verir"
    Hizmet ||--o{ Randevu : "için"

    AspNetUsers {
        string Id PK
        string Email
        string AdSoyad
    }
    Klinik {
        int Id PK
        string Ad
        string Adres
        string Telefon
        time AcilisSaati
        time KapanisSaati
    }
    Hizmet {
        int Id PK
        int KlinikId FK
        string Ad
        int SureDakika
        decimal Ucret
    }
    Veteriner {
        int Id PK
        int KlinikId FK
        string AdSoyad
        string UzmanlikAlanlari
        string UserId FK
    }
    Musaitlik {
        int Id PK
        int VeterinerId FK
        int Gun
        time BaslangicSaati
        time BitisSaati
    }
    EvcilHayvan {
        int Id PK
        string SahipId FK
        string Ad
        string Tur
        string Irk
        date DogumTarihi
        double Kilo
        string FotografYolu
    }
    AsiKaydi {
        int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        date YapildigiTarih
        date SonrakiDozTarihi
    }
    Randevu {
        int Id PK
        int EvcilHayvanId FK
        int VeterinerId FK
        int HizmetId FK
        datetime Baslangic
        datetime Bitis
        int SureDakika
        decimal Ucret
        int Durum
        string MuayeneNotu
    }
```

- `Randevu.SureDakika` ve `Randevu.Ucret`, randevu anındaki hizmetten **kopyalanır**; hizmet fiyatı sonradan değişse de geçmiş ciro bozulmaz.
- `Randevu.Bitis` saklanır, böylece çakışma sorgusu doğrudan veritabanında çalışır.
- Silme davranışları: Hayvan silinirse aşı kayıtları ve randevuları silinir (Cascade). Randevusu olan hekim/hizmet silinemez (Restrict).

---

## 5. Ekran Görüntüleri

| Ana sayfa | Randevu alma (boş saatler API'den) |
|---|---|
| ![Ana sayfa](docs/ekranlar/anasayfa.png) | ![Randevu](docs/ekranlar/randevu-al.png) |
| **Evcil hayvan detayı / aşı takvimi** | **Hekim paneli (onay/red)** |
| ![Hayvan](docs/ekranlar/hayvan-detay.png) | ![Hekim](docs/ekranlar/hekim-paneli.png) |
| **Admin paneli** | **Ciro raporu** |
| ![Admin](docs/ekranlar/admin.png) | ![Rapor](docs/ekranlar/rapor.png) |

---

## 6. REST API

Tüm uçlar **entity değil DTO** döndürür; hata gövdesi `{ "mesaj": "...", "detaylar": [...] }` biçimindedir.
Kimlik doğrulama: tarayıcıdan cookie **veya** `Authorization: Bearer <JWT>` başlığı.

| Metot | Uç | Yetki | Açıklama | Durum kodları |
|---|---|---|---|---|
| POST | `/api/auth/token` | — | E-posta/şifre ile JWT alır | 200, 400, 401 |
| GET | `/api/hizmetler?klinikId=` | — | Hizmetleri listeler | 200 |
| GET | `/api/veterinerler?hizmetId=&uzmanlik=&klinikId=` | — | Tüm hekimler / LINQ filtreli | 200 |
| GET | `/api/veterinerler/{id}` | — | Tek hekim | 200, 404 |
| GET | `/api/uygun-saatler?hizmetId=&tarih=YYYY-MM-DD` | — | Seçilen gün ve hizmet için uygun hekimler ve boş saatler | 200, 400, 404 |
| GET | `/api/evcil-hayvanlar` | Giriş | Kullanıcının hayvanları | 200, 401 |
| GET | `/api/evcil-hayvanlar/{id}/asilar` | Giriş | Aşı geçmişi + yaklaşan + gecikmiş dozlar | 200, 401, 404 |
| GET | `/api/randevular?durum=&baslangic=&bitis=` | Giriş | Randevular (role göre) | 200, 401 |
| GET | `/api/randevular/{id}` | Giriş | Tek randevu | 200, 401, 404 |
| POST | `/api/randevular` | Giriş | Randevu oluşturur (Bekliyor) | **201**, 400, 401, 404 |
| PUT | `/api/randevular/{id}/onayla` | Admin/Veteriner | Onaylar | 204, 400, 403, 404 |
| PUT | `/api/randevular/{id}/reddet?neden=` | Admin/Veteriner | Reddeder | 204, 400, 403, 404 |
| DELETE | `/api/randevular/{id}` | Giriş | İptal eder | 204, 400, 404 |
| GET | `/api/raporlar/hizmet?baslangic=&bitis=` | Admin | Hizmet türüne göre randevu sayısı ve ciro | 200, 400, 401, 403 |

### Örnek istek / cevap

```http
GET /api/uygun-saatler?hizmetId=1&tarih=2026-11-25
```

```json
{
  "hizmetId": 1,
  "hizmet": "Genel Muayene",
  "sureDakika": 30,
  "ucret": 750.00,
  "tarih": "2026-11-25",
  "hekimler": [
    {
      "veterinerId": 1,
      "adSoyad": "Vet. Hek. Ayşe Yılmaz",
      "uzmanlikAlanlari": ["Küçük Hayvan", "Cerrahi"],
      "bosSaatler": [
        { "baslangic": "09:00", "bitis": "09:30" },
        { "baslangic": "09:15", "bitis": "09:45" }
      ]
    }
  ]
}
```

Çakışan bir randevu isteği:

```http
POST /api/randevular
Authorization: Bearer eyJhbGciOi...
Content-Type: application/json

{ "evcilHayvanId": 1, "hizmetId": 1, "veterinerId": 1, "baslangic": "2026-11-25T10:10:00" }
```

```json
HTTP/1.1 400 Bad Request
{
  "mesaj": "İşlem gerçekleştirilemedi.",
  "detaylar": [
    "Vet. Hek. Ayşe Yılmaz 10:00-10:30 arasında başka bir randevuda (istenen aralık 10:10-10:40, hizmet süresi dahil)."
  ]
}
```

---

## 7. MCP Sunucusu (Yapay Zekâ Entegrasyonu)

Uç: **`/mcp`** (Streamable HTTP) · Paket: `ModelContextProtocol.AspNetCore` · Yetkilendirme: **JWT Bearer** (zorunlu).
Araçlar `Mcp/VetMcpAraclari.cs` içindedir ve yalnızca token sahibinin verisini döndürür.

| Araç | Tür | Açıklama |
|---|---|---|
| `hizmetleri_listele()` | okuma | Hizmetler (id, süre, ücret) |
| `evcil_hayvanlarim()` | okuma | Erişilebilen hayvanlar (üye: kendi hayvanları, hekim: hastaları, admin: tümü) |
| `uygun_saatler(hizmetId, tarih)` | okuma | O gün boş olan hekim ve saatler |
| `asi_takvimi(hayvanAdi, evcilHayvanId?)` | okuma | Geçmiş, yaklaşan ve gecikmiş aşılar. Hekim/admin için aynı adda birden fazla hasta varsa seçenekleri listeler. |
| `randevularim(sadeceYaklasan)` | okuma | Randevular (üye: kendi hayvanlarının, hekim: kendisine alınanlar, admin: tümü) |
| `randevu_olustur(hayvanAdi, hizmetId, veterinerId, tarihSaat, not)` | **yazma** | "Bekliyor" randevu oluşturur; çakışma varsa nedenini açıklar |

### Bağlanma

0. **Program kurmadan deneme:** AI Asistan sayfasının altındaki **"Araçları deneyin"** bölümü, `asi_takvimi`,
   `uygun_saatler` ve `randevularim` araçlarını butonlarla çağırır (`wwwroot/js/mcp-dene.js`). Tarayıcı, `/mcp` ucuna
   asistanın gönderdiği JSON-RPC `tools/call` isteğinin aynısını, sunucunun o kullanıcı için ürettiği 1 saatlik JWT ile
   gönderir. Yapay zekâ kullanılmaz; sonuç tablo olarak, ham MCP cevabı da altta gösterilir.

   ![AI Asistan sayfası - Araçları deneyin (asi_takvimi)](docs/ekranlar/ai-asistan.png)
1. Uygulamada giriş yapın → menüde **AI Asistan** → **Anahtar Üret** (veya `POST /api/auth/token`).
2. **MCP Inspector:**
   ```powershell
   npx @modelcontextprotocol/inspector
   ```
   Transport: *Streamable HTTP* · URL: `http://localhost:5080/mcp` · Header: `Authorization: Bearer <anahtar>`
3. **C# test istemcisi** (depoda, `araclar/McpIstemci`, resmî `ModelContextProtocol` SDK'sı): JWT alır, araçları listeler ve çağırır.
   ```powershell
   dotnet run --project araclar/McpIstemci -- asi_takvimi randevu_olustur_cakisma randevu_olustur
   ```
4. **Claude Desktop** (`claude_desktop_config.json`):
   ```json
   {
     "mcpServers": {
       "vetklinik": {
         "command": "npx",
         "args": ["-y", "mcp-remote", "http://localhost:5080/mcp", "--header", "Authorization:${AUTH_HEADER}"],
         "env": { "AUTH_HEADER": "Bearer <anahtar>" }
       }
     }
   }
   ```
   > `Bearer <anahtar>` kısmı bilerek `env` içine yazılmıştır: Windows'taki Claude Desktop, `args` içindeki
   > boşlukları bozduğu için `"Authorization:Bearer ..."` şeklinde boşluklu yazım orada çalışmayabilir.

### MCP istemcisinden çağrı

Aşağıdaki görüntü `araclar/McpIstemci` istemcisinin gerçek çıktısıdır. Sırasıyla şunlar yapılıyor:
- JWT alınıyor, `initialize` ve `tools/list` ile 6 araç listeleniyor.
- `asi_takvimi("Pamuk")` aşı takvimini döndürüyor.
- `randevu_olustur` dolu bir saat için çakışmanın nedenini açıklıyor, uygun saatte ise "Bekliyor" durumunda randevu oluşturuyor.

![MCP istemcisi - araç çağrıları](docs/ekranlar/mcp-istemci.png)

Örnek `asi_takvimi("Pamuk")` cevabı (kısaltılmış):

```json
{
  "evcilHayvanId": 1,
  "hayvanAdi": "Pamuk",
  "yaklasanDozlar": [
    { "asiAdi": "İç Parazit", "yapildigiTarih": "2026-10-02", "sonrakiDozTarihi": "2026-12-22" },
    { "asiAdi": "Karma Aşı (FVRCP)", "yapildigiTarih": "2026-01-02", "sonrakiDozTarihi": "2027-01-02" }
  ],
  "gecikmisDozlar": [
    { "asiAdi": "Kuduz", "yapildigiTarih": "2025-11-22", "sonrakiDozTarihi": "2026-11-22" }
  ]
}
```

Çakışan saat için `randevu_olustur` cevabı:

```json
{
  "mesaj": "Randevu oluşturulamadı.",
  "detaylar": [
    "Vet. Hek. Ayşe Yılmaz 10:00-10:30 arasında başka bir randevuda (istenen aralık 10:15-10:45, hizmet süresi dahil).",
    "Evcil hayvanın bu saatle çakışan başka bir randevusu var."
  ]
}
```

---

## 8. Ödev Gereksinimleri Kontrol Listesi

- [x] Klinik tanımları, çalışma saatleri, hizmet (süre + ücret) — Yönetim › Klinikler / Hizmetler
- [x] Hekim, uzmanlık alanları, verebildiği hizmetler, müsaitlik saatleri — Yönetim › Veteriner Hekimler
- [x] Üyelik, birden fazla evcil hayvan, tür/ırk/doğum/kilo/fotoğraf, aşı kayıtları, muayene notu
- [x] Randevu: müsaitlik + çakışma (hizmet süresi dahil) kontrolü ve uyarı; Bekliyor → Onay/Red
- [x] CRUD: Klinik, Hizmet, Veteriner, Evcil Hayvan, Aşı Kaydı, Randevu
- [x] İstemci (jQuery Validation) + sunucu (DataAnnotations, IValidatableObject, servis kuralları) doğrulaması
- [x] Admin paneli, kayıt sayfası, 3 rol (Admin, Veteriner, Uye), id değiştirme koruması
- [x] REST API: LINQ filtreleme, DTO, doğru HTTP kodları (200/201/204/400/401/403/404)
- [x] MCP sunucusu: 6 araç (1'i yazma), JWT ile korumalı, ortak servis katmanı
