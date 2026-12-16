# dotnet-karar-ornegi

Türkçe müşteri destek taleplerini `Microsoft.Extensions.AI` 11.1.0 ile gelen deneysel `IDecisionClient` arayüzüyle sınıflandıran küçük bir örnek. Her talep için kategori olasılıkları, iade olasılığı ve beklenen aciliyet alınır; sonra basit bir eşik kuralıyla talebin otomatik bir ekibe mi yoksa bir insana mı gideceğine karar verilir.

## Önemli: deneme istemcisi gerçek model değil

`karar.cs` hiçbir yapay zekâ modeline bağlanmaz. İçindeki `DenemeKararIstemcisi`, talep metnindeki anahtar kelimelere bakarak (ör. "şifre", "giriş" → Hesap; "fatura", "ücret", "iade" → Fatura; "hata", "çöküyor" → Teknik) sabit kurallarla olasılık üretir. Amaç, API'nin şeklini ve eşik mantığını model kurmadan, hesap açmadan göstermek. Sonuçlar gerçek bir modelin vereceği sonuçlarla aynı olmaz.

## Çalıştırma

Gerekenler: .NET 10 SDK.

```
dotnet run karar.cs
```

İlk çalıştırmada `Microsoft.Extensions.AI` 11.1.0 paketi ve bağımlılıkları NuGet'ten indirilir. Proje dosyası yoktur; .NET 10'un dosya tabanlı uygulama özelliği (`#:package`, `#:property`) kullanılır.

## Örnek çıktı

```
UYARI: Bu sonuçlar gerçek bir yapay zekâ modelinden gelmiyor.
Kullanılan istemci: deneme / anahtar-kelime-v1 (anahtar kelimeye bakan sahte istemci)
Eşikler: kategori < %80 ya da iade ≥ %50 ise insana gönder.

[T-1001] Şifremi unuttum, giriş yapamıyorum. Doğrulama kodu da gelmiyor.
  Kategori dağılımı : Hesap %98  Fatura %1  Teknik %1
  Seçilen kategori  : Hesap (%98)
  İade olasılığı    : %5
  Beklenen aciliyet : 0,50 / 2 (düşük)
  KARAR             : OTOMATİK: Hesap ekibine

[T-1002] Bu ayki faturamda iki kez ücret kesilmiş. Fazla çekilen tutarın iadesini istiyorum.
  Kategori dağılımı : Hesap %1  Fatura %99  Teknik %1
  Seçilen kategori  : Fatura (%99)
  İade olasılığı    : %90
  Beklenen aciliyet : 0,50 / 2 (düşük)
  KARAR             : İNSANA GÖNDER — iade olasılığı yüksek (%90 ≥ %50)

[T-1003] Uygulama rapor sayfasında sürekli çöküyor, hata kodu veriyor. Ekibim bloke oldu, acil bakın.
  Kategori dağılımı : Hesap %2  Fatura %2  Teknik %95
  Seçilen kategori  : Teknik (%95)
  İade olasılığı    : %5
  Beklenen aciliyet : 1,83 / 2 (yüksek)
  KARAR             : OTOMATİK: Teknik ekibine

[T-1004] Dünden beri hesabıma girince ekran donuyor, bir de ücret konusunda sorum var.
  Kategori dağılımı : Hesap %33  Fatura %33  Teknik %33
  Seçilen kategori  : Hesap (%33)
  İade olasılığı    : %30
  Beklenen aciliyet : 0,50 / 2 (düşük)
  KARAR             : İNSANA GÖNDER — kategori belirsiz (%33 < %80)
```

## Eşik mantığı

Eşikler `karar.cs` dosyasının başında sabit olarak durur:

- `KategoriEsigi = 0.80`: En olası kategorinin olasılığı %80'in altındaysa model emin değil sayılır, talep insana gider.
- `IadeEsigi = 0.50`: İade olasılığı %50 ya da üstündeyse, kategori ne kadar net olursa olsun talep insana gider. Para iadesi kararı otomasyona bırakılmaz.

İki koşul da tutmuyorsa talep doğrudan en olası kategorinin ekibine gider. Beklenen aciliyet (0 = düşük, 1 = orta, 2 = yüksek) bu örnekte yalnız gösterilir, yönlendirmeyi değiştirmez.

Karar modelinin asıl faydası burada: tek bir etiket yerine olasılık döndüğü için "ne kadar emin?" sorusunu koda eşik olarak yazabilirsiniz.

## Gerçek modelle: karar-azure.cs

`karar-azure.cs` aynı tanımı ve talepleri Azure OpenAI üzerindeki bir karar modeliyle çalıştırmak içindir. Kurulum kısmı .NET blogundaki resmî örneğe dayanır.

**Bu dosya test edilmedi.** Azure OpenAI hesabı ve karar modeli dağıtımı ister; bu repo hazırlanırken derlenmedi ve çalıştırılmadı. Ek olarak `Microsoft.Extensions.AI.OpenAI` ve `Azure.Identity` paketlerini kullanır.

Gereken ortam değişkenleri:

- `AZURE_OPENAI_ENDPOINT`
- `AZURE_OPENAI_DECISION_DEPLOYMENT`

Kimlik doğrulama `DefaultAzureCredential` ile yapılır (ör. önce `az login`).

```
dotnet run karar-azure.cs
```

## API deneysel

`IDecisionClient` ve ilgili tipler deneyseldir (`MEAI001` uyarısı bu yüzden kapatıldı). .NET ekibi API'nin geri bildirimle değişebileceğini söylüyor; bu örnek 11.1.0 sürümüyle yazıldı, sonraki sürümlerde derlenmeyebilir.

## Kaynak

- .NET Blog, "Introducing IDecisionClient (experimental)", 15 Aralık 2026: https://devblogs.microsoft.com/dotnet/decisions-dotnet-preview/

## Lisans

MIT. Ayrıntı: [LICENSE](LICENSE).
