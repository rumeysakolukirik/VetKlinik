using System.Reflection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace VetKlinik.Mcp;

/// <summary>
/// MCP SDK, bir araç zorunlu parametresi eksik ya da yanlış türde çağrıldığında yalnızca
/// "An error occurred invoking '...'" der. Bu sınıf o mesajı Türkçe ve neyin eksik olduğunu
/// söyleyen bir mesajla değiştirir; böylece yapay zekâ asistanı hatasını düzeltip tekrar deneyebilir.
/// </summary>
public static class McpHataCevirici
{
    // Araç adı -> zorunlu parametre adları (varsayılan değeri olmayanlar)
    private static readonly Dictionary<string, string[]> ZorunluParametreler =
        typeof(VetMcpAraclari).GetMethods()
            .Select(m => (Metot: m, Arac: m.GetCustomAttribute<McpServerToolAttribute>()))
            .Where(x => x.Arac?.Name is not null)
            .ToDictionary(
                x => x.Arac!.Name!,
                x => x.Metot.GetParameters()
                    .Where(p => !p.HasDefaultValue && p.ParameterType != typeof(CancellationToken))
                    .Select(p => p.Name!)
                    .ToArray());

    /// <param name="sonuc">Aracın sonucu; araç istisna fırlattıysa null.</param>
    public static CallToolResult Cevir(CallToolRequestParams? istek, CallToolResult? sonuc)
    {
        if (istek is null) return sonuc ?? new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = "Araç çalıştırılamadı." }] };
        if (sonuc is not null)
        {
            if (sonuc.IsError != true) return sonuc;
            var metin = sonuc.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text ?? "";
            if (!metin.StartsWith("An error occurred invoking", StringComparison.Ordinal)) return sonuc;
        }

        var gelenler = istek.Arguments?.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        var eksikler = ZorunluParametreler.TryGetValue(istek.Name, out var zorunlu)
            ? zorunlu.Where(p => !gelenler.Contains(p)).ToList()
            : [];

        var mesaj = eksikler.Count > 0
            ? $"'{istek.Name}' aracı için eksik bilgi: {string.Join(", ", eksikler)}. Lütfen bu parametreleri de gönderin."
            : $"'{istek.Name}' aracına gönderilen parametrelerden biri geçersiz (ör. sayı yerine metin). " +
              $"Beklenen parametreler: {string.Join(", ", zorunlu ?? [])}.";

        return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = mesaj }] };
    }
}
