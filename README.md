English | [Türkçe](README.tr.md)

# dotnet-decision-sample

A small sample that classifies Turkish customer support tickets with the experimental `IDecisionClient` interface that ships with `Microsoft.Extensions.AI` 11.1.0. For each ticket it gets category probabilities, a refund probability and an expected urgency; then a simple threshold rule decides whether the ticket goes straight to a team or to a human.

The ticket texts and the matching keywords are intentionally in Turkish. The program prints a short English gloss under each ticket.

## Important: the fake client is not a real model

`decision.cs` does not connect to any AI model. Its `FakeDecisionClient` looks at keywords in the ticket text (e.g. "şifre" (password), "giriş" (sign-in) → Account; "fatura" (bill), "ücret" (charge), "iade" (refund) → Billing; "hata" (error), "çöküyor" (crashes) → Technical) and produces probabilities with fixed rules. The goal is to show the shape of the API and the threshold logic without setting up a model or creating an account. The results will not match what a real model would return.

## Running

Requirements: .NET 10 SDK.

```
dotnet run decision.cs
```

On the first run, the `Microsoft.Extensions.AI` 11.1.0 package and its dependencies are downloaded from NuGet. There is no project file; the sample uses the .NET 10 file-based app feature (`#:package`, `#:property`).

## Sample output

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

## Threshold logic

The thresholds are constants at the top of `decision.cs`:

- `CategoryThreshold = 0.80`: if the probability of the most likely category is below 80%, the model is considered not sure and the ticket goes to a human.
- `RefundThreshold = 0.50`: if the refund probability is 50% or higher, the ticket goes to a human no matter how clear the category is. Refund decisions are not left to automation.

If neither condition holds, the ticket goes directly to the team of the most likely category. Expected urgency (0 = low, 1 = medium, 2 = high) is only displayed in this sample; it does not change the routing.

This is where a decision model pays off: because it returns probabilities instead of a single label, you can write "how sure is it?" into your code as a threshold.

## With a real model: decision-azure.cs

`decision-azure.cs` runs the same definition and tickets against a decision model on Azure OpenAI. The setup part is based on the official sample on the .NET Blog.

**This file has not been tested.** It requires an Azure OpenAI account and a decision model deployment; it was not compiled or run while this repo was prepared. It also uses the `Microsoft.Extensions.AI.OpenAI` and `Azure.Identity` packages.

Required environment variables:

- `AZURE_OPENAI_ENDPOINT`
- `AZURE_OPENAI_DECISION_DEPLOYMENT`

Authentication uses `DefaultAzureCredential` (e.g. run `az login` first).

```
dotnet run decision-azure.cs
```

## The API is experimental

`IDecisionClient` and the related types are experimental (that is why the `MEAI001` warning is suppressed). The .NET team says the API may change based on feedback; this sample was written against version 11.1.0 and may not compile with later versions.

## Source

- .NET Blog, "Introducing IDecisionClient (experimental)", December 15, 2026: https://devblogs.microsoft.com/dotnet/decisions-dotnet-preview/

## License

MIT. See [LICENSE](LICENSE).
