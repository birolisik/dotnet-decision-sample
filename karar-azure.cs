// Bu dosya Azure OpenAI hesabı ister ve test edilmedi.
// (Derlenmedi, çalıştırılmadı; paketleri indirilmedi.)
//
// Kurulum, .NET blogundaki resmî örneğe dayanır:
// https://devblogs.microsoft.com/dotnet/decisions-dotnet-preview/
// Gerekli ortam değişkenleri:
//   AZURE_OPENAI_ENDPOINT             ör. https://<kaynak-adi>.openai.azure.com
//   AZURE_OPENAI_DECISION_DEPLOYMENT  karar modelinin dağıtım (deployment) adı
// Kimlik doğrulama DefaultAzureCredential ile yapılır (ör. önce `az login`).

#:package Microsoft.Extensions.AI@11.1.0
#:package Microsoft.Extensions.AI.OpenAI@11.1.0
#:package Azure.Identity@1.17.1
#:property PublishAot=false
#:property NoWarn=$(NoWarn);MEAI001;OPENAI001

using System.ClientModel.Primitives;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using Azure.Identity;
using Microsoft.Extensions.AI;
using OpenAI;

// --- Eşikler (karar.cs ile aynı) ---------------------------------------------
// En olası kategorinin olasılığı bu değerin altındaysa talep insana gider.
const double KategoriEsigi = 0.80;
// İade olasılığı bu değere eşit ya da üstündeyse talep her durumda insana gider.
const double IadeEsigi = 0.50;

Console.OutputEncoding = Encoding.UTF8;
var tr = CultureInfo.GetCultureInfo("tr-TR");

var endpoint = new Uri(Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")!);
var deployment = Environment.GetEnvironmentVariable("AZURE_OPENAI_DECISION_DEPLOYMENT")!;

OpenAIClient openAI = new(
    new BearerTokenPolicy(new DefaultAzureCredential(), "https://ai.azure.com/.default"),
    new OpenAIClientOptions { Endpoint = new Uri(endpoint, "/openai/v1") });

using IDecisionClient client = openAI.GetDecisionsClient().AsIDecisionClient(deployment);

// --- Karar tanımı (karar.cs ile aynı) ----------------------------------------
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

// --- Örnek talepler (karar.cs ile aynı) --------------------------------------
DestekTalebi[] talepler =
[
    new("T-1001", "Şifremi unuttum, giriş yapamıyorum. Doğrulama kodu da gelmiyor."),
    new("T-1002", "Bu ayki faturamda iki kez ücret kesilmiş. Fazla çekilen tutarın iadesini istiyorum."),
    new("T-1003", "Uygulama rapor sayfasında sürekli çöküyor, hata kodu veriyor. Ekibim bloke oldu, acil bakın."),
    new("T-1004", "Dünden beri hesabıma girince ekran donuyor, bir de ücret konusunda sorum var."),
];

Console.WriteLine($"Azure OpenAI karar modeli: {deployment}");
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
    Console.WriteLine($"  Beklenen aciliyet : {karar.Aciliyet.ToString("0.00", tr)} / 2");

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

// --- Tipler (karar.cs ile aynı) ----------------------------------------------

[JsonConverter(typeof(JsonStringEnumConverter<Kategori>))]
enum Kategori
{
    [Description("Hesap: şifre, giriş, doğrulama sorunları")] Hesap,
    [Description("Fatura: ücret, ödeme, iade konuları")] Fatura,
    [Description("Teknik: hata, çökme, donma sorunları")] Teknik,
}

record TalepKarari(Kategori Kategori, double IadeOlasiligi, double Aciliyet);

record DestekTalebi(string Id, string Metin);
