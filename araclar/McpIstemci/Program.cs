using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

// VetKlinik MCP sunucusunu resmî C# MCP SDK'sı ile test eden küçük istemci.
// Kullanım (uygulama çalışırken):  dotnet run --project araclar/McpIstemci -- asi_takvimi randevu_olustur_cakisma randevu_olustur
Console.OutputEncoding = System.Text.Encoding.UTF8;
var sunucu = "http://localhost:5080";

// 1) JWT al (üye hesabı)
using var http = new HttpClient();
var yanit = await http.PostAsJsonAsync($"{sunucu}/api/auth/token", new { email = "uye@ornek.com", sifre = "uye123" });
var token = (await yanit.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
Console.WriteLine($"$ POST /api/auth/token  -> {(int)yanit.StatusCode} (JWT alındı)");

// 2) MCP sunucusuna Streamable HTTP ile bağlan
var transport = new HttpClientTransport(new HttpClientTransportOptions
{
    Endpoint = new Uri($"{sunucu}/mcp"),
    TransportMode = HttpTransportMode.StreamableHttp,
    AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {token}" }
});
await using var istemci = await McpClient.CreateAsync(transport);
Console.WriteLine($"$ initialize            -> {istemci.ServerInfo?.Name} {istemci.ServerInfo?.Version}");

// 3) Araçları listele
var araclar = await istemci.ListToolsAsync();
Console.WriteLine($"$ tools/list            -> {araclar.Count} araç");
foreach (var a in araclar)
    Console.WriteLine($"    • {a.Name,-20} {a.Description}");

// 4) Araç çağrıları
var json = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
async Task Cagir(string ad, Dictionary<string, object?> arg)
{
    Console.WriteLine();
    Console.WriteLine($"$ tools/call {ad} {JsonSerializer.Serialize(arg, json).Replace("\r\n", " ").Replace("\n", " ").Replace("  ", "")}");
    var s = await istemci.CallToolAsync(ad, arg);
    foreach (var c in s.Content.OfType<TextContentBlock>())
    {
        string metin;
        try { metin = JsonSerializer.Serialize(JsonDocument.Parse(c.Text).RootElement, json); } catch { metin = c.Text; }
        Console.WriteLine(metin);
    }
}
foreach (var istek in args.Length > 0 ? args : ["asi_takvimi"])
{
    switch (istek)
    {
        case "asi_takvimi": await Cagir("asi_takvimi", new() { ["hayvanAdi"] = "Pamuk" }); break;
        case "randevu_olustur_cakisma":
            await Cagir("randevu_olustur", new() { ["hayvanAdi"] = "Pamuk", ["hizmetId"] = 1, ["veterinerId"] = 1, ["tarihSaat"] = "2026-12-07 10:15" }); break;
        case "randevu_olustur":
            await Cagir("randevu_olustur", new() { ["hayvanAdi"] = "Pamuk", ["hizmetId"] = 2, ["veterinerId"] = 3, ["tarihSaat"] = "2026-12-09 11:00", ["not"] = "MCP ile oluşturuldu" }); break;
    }
}
