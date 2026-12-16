[English](README.md) | Türkçe

# dotnet-decision-sample

Türkçe müşteri destek taleplerini `Microsoft.Extensions.AI` 11.1.0 ile gelen deneysel `IDecisionClient` arayüzüyle sınıflandıran küçük bir örnek. Her talep için kategori olasılıkları, iade olasılığı ve beklenen aciliyet alınır; sonra basit bir eşik kuralıyla talebin otomatik bir ekibe mi yoksa bir insana mı gideceğine karar verilir.

Kod, yorumlar ve program çıktısı İngilizcedir. Talep metinleri ve eşleştirilen anahtar kelimeler bilerek Türkçe bırakıldı; program her talebin altına kısa bir İngilizce çevirisini (`EN:` satırı) yazar.

## Önemli: sahte istemci gerçek model değil

`decision.cs` hiçbir yapay zekâ modeline bağlanmaz. İçindeki `FakeDecisionClient`, talep metnindeki anahtar kelimelere bakarak (ör. "şifre", "giriş" → Account; "fatura", "ücret", "iade" → Billing; "hata", "çöküyor" → Technical) sabit kurallarla olasılık üretir. Amaç, API'nin şeklini ve eşik mantığını model kurmadan, hesap açmadan göstermek. Sonuçlar gerçek bir modelin vereceği sonuçlarla aynı olmaz.

## Çalıştırma

Gerekenler: .NET 10 SDK.

```
dotnet run decision.cs
```

İlk çalıştırmada `Microsoft.Extensions.AI` 11.1.0 paketi ve bağımlılıkları NuGet'ten indirilir. Proje dosyası yoktur; .NET 10'un dosya tabanlı uygulama özelliği (`#:package`, `#:property`) kullanılır.

## Örnek çıktı

```
WARNING: These results do not come from a real AI model.
Client: fake / keyword-v1 (fake client that only looks at keywords)
Thresholds: send to a human if category < 80% or refund ≥ 50%.

[T-1001] Şifremi unuttum, giriş yapamıyorum. Doğrulama kodu da gelmiyor.
  (EN: I forgot my password, can't sign in. The verification code doesn't arrive either.)
  Category distribution : Account 98%  Billing 1%  Technical 1%
  Chosen category       : Account (98%)
  Refund probability    : 5%
  Expected urgency      : 0.50 / 2 (low)
  DECISION              : AUTO -> Account team

[T-1002] Bu ayki faturamda iki kez ücret kesilmiş. Fazla çekilen tutarın iadesini istiyorum.
  (EN: I was charged twice on this month's bill. I want a refund of the overcharged amount.)
  Category distribution : Account 1%  Billing 99%  Technical 1%
  Chosen category       : Billing (99%)
  Refund probability    : 90%
  Expected urgency      : 0.50 / 2 (low)
  DECISION              : SEND TO HUMAN — refund probability high (90% ≥ 50%)

[T-1003] Uygulama rapor sayfasında sürekli çöküyor, hata kodu veriyor. Ekibim bloke oldu, acil bakın.
  (EN: The app keeps crashing on the report page and shows an error code. My team is blocked, please look urgently.)
  Category distribution : Account 2%  Billing 2%  Technical 95%
  Chosen category       : Technical (95%)
  Refund probability    : 5%
  Expected urgency      : 1.83 / 2 (high)
  DECISION              : AUTO -> Technical team

[T-1004] Dünden beri hesabıma girince ekran donuyor, bir de ücret konusunda sorum var.
  (EN: Since yesterday the screen freezes when I open my account, and I also have a question about a charge.)
  Category distribution : Account 33%  Billing 33%  Technical 33%
  Chosen category       : Account (33%)
  Refund probability    : 30%
  Expected urgency      : 0.50 / 2 (low)
  DECISION              : SEND TO HUMAN — category uncertain (33% < 80%)
```

## Eşik mantığı

Eşikler `decision.cs` dosyasının başında sabit olarak durur:

- `CategoryThreshold = 0.80`: En olası kategorinin olasılığı %80'in altındaysa model emin değil sayılır, talep insana gider.
- `RefundThreshold = 0.50`: İade olasılığı %50 ya da üstündeyse, kategori ne kadar net olursa olsun talep insana gider. Para iadesi kararı otomasyona bırakılmaz.

İki koşul da tutmuyorsa talep doğrudan en olası kategorinin ekibine gider. Beklenen aciliyet (0 = düşük, 1 = orta, 2 = yüksek) bu örnekte yalnız gösterilir, yönlendirmeyi değiştirmez.

Karar modelinin asıl faydası burada: tek bir etiket yerine olasılık döndüğü için "ne kadar emin?" sorusunu koda eşik olarak yazabilirsiniz.

## Gerçek modelle: decision-azure.cs

`decision-azure.cs` aynı tanımı ve talepleri Azure OpenAI üzerindeki bir karar modeliyle çalıştırmak içindir. Kurulum kısmı .NET blogundaki resmî örneğe dayanır.

**Bu dosya test edilmedi.** Azure OpenAI hesabı ve karar modeli dağıtımı ister; bu repo hazırlanırken derlenmedi ve çalıştırılmadı. Ek olarak `Microsoft.Extensions.AI.OpenAI` ve `Azure.Identity` paketlerini kullanır.

Gereken ortam değişkenleri:

- `AZURE_OPENAI_ENDPOINT`
- `AZURE_OPENAI_DECISION_DEPLOYMENT`

Kimlik doğrulama `DefaultAzureCredential` ile yapılır (ör. önce `az login`).

```
dotnet run decision-azure.cs
```

## API deneysel

`IDecisionClient` ve ilgili tipler deneyseldir (`MEAI001` uyarısı bu yüzden kapatıldı). .NET ekibi API'nin geri bildirimle değişebileceğini söylüyor; bu örnek 11.1.0 sürümüyle yazıldı, sonraki sürümlerde derlenmeyebilir.

## Kaynak

- .NET Blog, "Introducing IDecisionClient (experimental)", 15 Aralık 2026: https://devblogs.microsoft.com/dotnet/decisions-dotnet-preview/

## Lisans

MIT. Ayrıntı: [LICENSE](LICENSE).
