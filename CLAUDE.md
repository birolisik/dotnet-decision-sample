# dotnet-karar-ornegi

Türkçe destek taleplerini deneysel `IDecisionClient` (Microsoft.Extensions.AI 11.1.0) ile sınıflandıran, herkese açık olacak küçük örnek repo.

## Dosyalar

- `karar.cs`: dosya tabanlı uygulama; model olmadan çalışan sahte `DenemeKararIstemcisi` (anahtar kelimeye bakar) ve eşik mantığı.
- `karar-azure.cs`: aynı akış, Azure OpenAI karar modeliyle. Test edilmedi.
- `README.md`: açıklama, örnek çıktı, eşikler, kaynak.

## Çalıştırma

.NET 10 SDK ile `dotnet run karar.cs`. Proje dosyası yok.

## Kurallar

- `karar-azure.cs` test edilmedi; derlemek ya da çalıştırmak ek paket indirir (Microsoft.Extensions.AI.OpenAI, Azure.Identity). Birol onayı olmadan çalıştırma.
- Yeni paket eklemek ya da sürüm değiştirmek Birol'un onayını ister.
- Deneme istemcisinin gerçek model olmadığı kodda, çıktıda ve README'de açıkça yazmaya devam etmeli.
- README'deki örnek çıktı, `karar.cs` değişirse gerçek çalıştırmadan yeniden kopyalanır.
- Commit mesajlarına ve hiçbir çıktıya AI imzası ya da Co-Authored-By satırı eklenmez.
- Lisans henüz seçilmedi; Birol'a sormadan lisans dosyası ya da bölümü ekleme.
