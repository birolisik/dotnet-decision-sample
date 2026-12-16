#:package Microsoft.Extensions.AI@11.1.0
#:property NoWarn=$(NoWarn);MEAI001
#:property PublishAot=false

// Türkçe destek taleplerini IDecisionClient (deneysel) ile sınıflandıran örnek.
// Bu dosya GERÇEK BİR YAPAY ZEKÂ MODELİ KULLANMAZ. Aşağıdaki DenemeKararIstemcisi
// talep metnindeki anahtar kelimelere bakıp sabit kurallarla olasılık üretir.
// Amaç: API'nin şeklini ve eşik mantığını model kurmadan göstermek.
// Gerçek model için karar-azure.cs dosyasına bakın.

using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;

// --- Eşikler -----------------------------------------------------------------
// En olası kategorinin olasılığı bu değerin altındaysa model "emin değil" sayılır
// ve talep insana gider.
const double KategoriEsigi = 0.80;
// İade olasılığı bu değere eşit ya da üstündeyse talep her durumda insana gider
// (para iadesi kararını otomasyona bırakmıyoruz).
const double IadeEsigi = 0.50;

Console.OutputEncoding = Encoding.UTF8;
var tr = CultureInfo.GetCultureInfo("tr-TR");

// --- Karar tanımı ------------------------------------------------------------
// Her özellik bir soru olur; soru kimliği özelliğin JSON adıdır.
var tanim = DecisionDefinition<TalepKarari>.Create(b =>
{
    b.Choice(r => r.Kategori, "Bu destek talebi hangi ekibe ait?");
    b.BinaryProbability(r => r.IadeOlasiligi, "Müşteri iade istiyor mu?");
    b.ExpectedScore(r => r.Aciliyet,
    [
        new("dusuk", "Normal sırada bekleyebilir."),
        new("orta", "Bugün ele alınmalı."),
        new("yuksek", "Hemen ele alınmalı."),
    ]);
});

string kategoriSorusu = tanim.Questions.Single(q => q.Kind == DecisionKind.Choice).Id;

// --- Örnek talepler ----------------------------------------------------------
DestekTalebi[] talepler =
[
    new("T-1001", "Şifremi unuttum, giriş yapamıyorum. Doğrulama kodu da gelmiyor."),
    new("T-1002", "Bu ayki faturamda iki kez ücret kesilmiş. Fazla çekilen tutarın iadesini istiyorum."),
    new("T-1003", "Uygulama rapor sayfasında sürekli çöküyor, hata kodu veriyor. Ekibim bloke oldu, acil bakın."),
    new("T-1004", "Dünden beri hesabıma girince ekran donuyor, bir de ücret konusunda sorum var."),
];

using IDecisionClient client = new DenemeKararIstemcisi();
var meta = client.GetService<DecisionClientMetadata>();

Console.WriteLine("UYARI: Bu sonuçlar gerçek bir yapay zekâ modelinden gelmiyor.");
Console.WriteLine($"Kullanılan istemci: {meta?.ProviderName} / {meta?.DefaultModelId} (anahtar kelimeye bakan sahte istemci)");
Console.WriteLine($"Eşikler: kategori < {KategoriEsigi.ToString("P0", tr)} ya da iade ≥ {IadeEsigi.ToString("P0", tr)} ise insana gönder.");
Console.WriteLine();

foreach (var talep in talepler)
{
    DecisionResponse<TalepKarari> yanit = await client.GetDecisionAsync(talep, tanim);
    TalepKarari karar = yanit.Result;

    var dagilim = ((ChoiceDecisionAnswer)yanit.GetAnswer(kategoriSorusu)).Probabilities;
    double enYuksek = dagilim.Max(p => p.Value);

    Console.WriteLine($"[{talep.Id}] {talep.Metin}");
    Console.WriteLine("  Kategori dağılımı : " + string.Join("  ", dagilim.Select(p => $"{p.Id} {p.Value.ToString("P0", tr)}")));
    Console.WriteLine($"  Seçilen kategori  : {karar.Kategori} ({enYuksek.ToString("P0", tr)})");
    Console.WriteLine($"  İade olasılığı    : {karar.IadeOlasiligi.ToString("P0", tr)}");
    Console.WriteLine($"  Beklenen aciliyet : {karar.Aciliyet.ToString("0.00", tr)} / 2 ({AciliyetAdi(karar.Aciliyet)})");

    var gerekceler = new List<string>();
    if (enYuksek < KategoriEsigi)
        gerekceler.Add($"kategori belirsiz ({enYuksek.ToString("P0", tr)} < {KategoriEsigi.ToString("P0", tr)})");
    if (karar.IadeOlasiligi >= IadeEsigi)
        gerekceler.Add($"iade olasılığı yüksek ({karar.IadeOlasiligi.ToString("P0", tr)} ≥ {IadeEsigi.ToString("P0", tr)})");

    Console.WriteLine(gerekceler.Count > 0
        ? $"  KARAR             : İNSANA GÖNDER — {string.Join("; ", gerekceler)}"
        : $"  KARAR             : OTOMATİK: {karar.Kategori} ekibine");
    Console.WriteLine();
}

static string AciliyetAdi(double puan) => puan switch
{
    < 0.67 => "düşük",
    < 1.34 => "orta",
    _ => "yüksek",
};

// --- Tipler ------------------------------------------------------------------

[JsonConverter(typeof(JsonStringEnumConverter<Kategori>))]
enum Kategori
{
    [Description("Hesap: şifre, giriş, doğrulama sorunları")] Hesap,
    [Description("Fatura: ücret, ödeme, iade konuları")] Fatura,
    [Description("Teknik: hata, çökme, donma sorunları")] Teknik,
}

record TalepKarari(Kategori Kategori, double IadeOlasiligi, double Aciliyet);

record DestekTalebi(string Id, string Metin);

/// <summary>
/// SAHTE karar istemcisi: gerçek bir yapay zekâ modeli DEĞİLDİR.
/// Talep metnindeki anahtar kelimeleri sayar ve sabit kurallarla deterministik
/// olasılıklar üretir. Yalnız test ve demo içindir.
/// </summary>
sealed class DenemeKararIstemcisi : IDecisionClient
{
    static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    // Kategori adayı (enum JSON adı) -> anahtar kelimeler.
    static readonly Dictionary<string, string[]> KategoriKelimeleri = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Hesap"] = ["şifre", "giriş", "oturum", "hesab", "doğrulama kodu"],
        ["Fatura"] = ["fatura", "ücret", "iade", "ödeme", "abonelik", "tutar"],
        ["Teknik"] = ["hata", "çöküyor", "donuyor", "açılmıyor"],
    };

    static readonly string[] GucluIadeKelimeleri = ["iade", "geri ödeme", "paramı geri"];
    static readonly string[] ZayifIadeKelimeleri = ["ücret", "fazla", "kesilmiş"];
    static readonly string[] AcilKelimeler = ["acil", "ekibim", "bloke", "hemen", "çalışamıyor"];

    readonly DecisionClientMetadata _metadata = new("deneme", null, "anahtar-kelime-v1");

    public Task<DecisionResponse> GetDecisionAsync(DecisionRequest request, DecisionOptions? options = null, CancellationToken cancellationToken = default)
    {
        string metin = MetniBul(request.State).ToLower(Tr);
        var cevaplar = new List<DecisionAnswer>();

        foreach (var soru in request.Questions)
        {
            cevaplar.Add(soru switch
            {
                ChoiceDecisionQuestion c => KategoriCevabi(c, metin),
                BinaryDecisionQuestion b => new BinaryDecisionAnswer(b.Id, IadeOlasiligi(metin)),
                ScoreDecisionQuestion s => AciliyetCevabi(s, metin),
                _ => throw new NotSupportedException($"Deneme istemcisi bu soru türünü bilmiyor: {soru.Kind}"),
            });
        }

        return Task.FromResult(new DecisionResponse(cevaplar) { ModelId = _metadata.DefaultModelId });
    }

    // Tipli GetDecisionAsync talebi JSON olarak State'e koyar; "metin" alanını okuruz.
    static string MetniBul(JsonElement? state)
    {
        if (state is { ValueKind: JsonValueKind.Object } nesne)
            foreach (var ozellik in nesne.EnumerateObject())
                if (ozellik.Name.Equals("Metin", StringComparison.OrdinalIgnoreCase))
                    return ozellik.Value.GetString() ?? "";
        return "";
    }

    static int Say(string metin, IEnumerable<string> kelimeler) => kelimeler.Count(metin.Contains);

    // Ağırlık = 0,1 + (eşleşen kelime sayısı)². Tek kategoride çok eşleşme varsa
    // olasılık yığılır; eşleşmeler dağınıksa olasılık da dağınık olur.
    static ChoiceDecisionAnswer KategoriCevabi(ChoiceDecisionQuestion soru, string metin)
    {
        var agirliklar = soru.Candidates
            .Select(a => (a.Id, Agirlik: 0.1 + Math.Pow(KategoriKelimeleri.TryGetValue(a.Id, out var k) ? Say(metin, k) : 0, 2)))
            .ToList();
        double toplam = agirliklar.Sum(a => a.Agirlik);
        var olasiliklar = agirliklar.Select(a => new DecisionProbability(a.Id, a.Agirlik / toplam)).ToList();
        string secilen = olasiliklar.MaxBy(p => p.Value)!.Id;
        return new ChoiceDecisionAnswer(soru.Id, secilen, olasiliklar);
    }

    static double IadeOlasiligi(string metin) =>
        Say(metin, GucluIadeKelimeleri) > 0 ? 0.90 :
        Say(metin, ZayifIadeKelimeleri) > 0 ? 0.30 :
        0.05;

    static ScoreDecisionAnswer AciliyetCevabi(ScoreDecisionQuestion soru, string metin)
    {
        if (soru.Levels.Count != 3)
            throw new NotSupportedException("Deneme istemcisi yalnız 3 seviyeli aciliyet sorusunu bilir.");

        double[] dagilim = Say(metin, AcilKelimeler) switch
        {
            0 => [0.60, 0.30, 0.10],
            1 => [0.10, 0.30, 0.60],
            _ => [0.02, 0.13, 0.85],
        };
        var olasiliklar = soru.Levels.Select((s, i) => new DecisionProbability(s.Id, dagilim[i])).ToList();
        return new ScoreDecisionAnswer(soru.Id, null, olasiliklar);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is not null ? null :
        serviceType == typeof(DecisionClientMetadata) ? _metadata :
        serviceType.IsInstanceOfType(this) ? this :
        null;

    public void Dispose() { }
}
