// This file requires an Azure OpenAI account and has NOT been tested.
// (Not compiled, not run; its packages were not downloaded.)
//
// The setup is based on the official sample on the .NET Blog:
// https://devblogs.microsoft.com/dotnet/decisions-dotnet-preview/
// Required environment variables:
//   AZURE_OPENAI_ENDPOINT             e.g. https://<resource-name>.openai.azure.com
//   AZURE_OPENAI_DECISION_DEPLOYMENT  deployment name of the decision model
// Authentication uses DefaultAzureCredential (e.g. run `az login` first).
//
// The ticket texts are intentionally in Turkish (the sample is about Turkish
// support tickets). The English gloss is only printed for readers and is not
// sent to the model.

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

// --- Thresholds (same as decision.cs) ----------------------------------------
// If the probability of the most likely category is below this value, the ticket goes to a human.
const double CategoryThreshold = 0.80;
// If the refund probability is equal to or above this value, the ticket always goes to a human.
const double RefundThreshold = 0.50;

Console.OutputEncoding = Encoding.UTF8;
var inv = CultureInfo.InvariantCulture;
string Pct(double value) => value.ToString("0%", inv);

var endpoint = new Uri(Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")!);
var deployment = Environment.GetEnvironmentVariable("AZURE_OPENAI_DECISION_DEPLOYMENT")!;

OpenAIClient openAI = new(
    new BearerTokenPolicy(new DefaultAzureCredential(), "https://ai.azure.com/.default"),
    new OpenAIClientOptions { Endpoint = new Uri(endpoint, "/openai/v1") });

using IDecisionClient client = openAI.GetDecisionsClient().AsIDecisionClient(deployment);

// --- Decision definition (same as decision.cs) -------------------------------
var definition = DecisionDefinition<TicketDecision>.Create(b =>
{
    b.Choice(r => r.Category, "Which team does this support ticket belong to?");
    b.BinaryProbability(r => r.RefundProbability, "Is the customer asking for a refund?");
    b.ExpectedScore(r => r.Urgency,
    [
        new("low", "Can wait in the normal queue."),
        new("medium", "Should be handled today."),
        new("high", "Should be handled immediately."),
    ]);
});

string categoryQuestion = definition.Questions.Single(q => q.Kind == DecisionKind.Choice).Id;

// --- Sample tickets (same as decision.cs) ------------------------------------
SupportTicket[] tickets =
[
    new("T-1001", "Şifremi unuttum, giriş yapamıyorum. Doğrulama kodu da gelmiyor.",
        "I forgot my password, can't sign in. The verification code doesn't arrive either."),
    new("T-1002", "Bu ayki faturamda iki kez ücret kesilmiş. Fazla çekilen tutarın iadesini istiyorum.",
        "I was charged twice on this month's bill. I want a refund of the overcharged amount."),
    new("T-1003", "Uygulama rapor sayfasında sürekli çöküyor, hata kodu veriyor. Ekibim bloke oldu, acil bakın.",
        "The app keeps crashing on the report page and shows an error code. My team is blocked, please look urgently."),
    new("T-1004", "Dünden beri hesabıma girince ekran donuyor, bir de ücret konusunda sorum var.",
        "Since yesterday the screen freezes when I open my account, and I also have a question about a charge."),
];

Console.WriteLine($"Azure OpenAI decision model: {deployment}");
Console.WriteLine($"Thresholds: send to a human if category < {Pct(CategoryThreshold)} or refund ≥ {Pct(RefundThreshold)}.");
Console.WriteLine();

foreach (var ticket in tickets)
{
    DecisionResponse<TicketDecision> response = await client.GetDecisionAsync(ticket, definition);
    TicketDecision decision = response.Result;

    var distribution = ((ChoiceDecisionAnswer)response.GetAnswer(categoryQuestion)).Probabilities;
    double top = distribution.Max(p => p.Value);

    Console.WriteLine($"[{ticket.Id}] {ticket.Text}");
    Console.WriteLine($"  (EN: {ticket.Gloss})");
    Console.WriteLine("  Category distribution : " + string.Join("  ", distribution.Select(p => $"{p.Id} {Pct(p.Value)}")));
    Console.WriteLine($"  Chosen category       : {decision.Category} ({Pct(top)})");
    Console.WriteLine($"  Refund probability    : {Pct(decision.RefundProbability)}");
    Console.WriteLine($"  Expected urgency      : {decision.Urgency.ToString("0.00", inv)} / 2");

    var reasons = new List<string>();
    if (top < CategoryThreshold)
        reasons.Add($"category uncertain ({Pct(top)} < {Pct(CategoryThreshold)})");
    if (decision.RefundProbability >= RefundThreshold)
        reasons.Add($"refund probability high ({Pct(decision.RefundProbability)} ≥ {Pct(RefundThreshold)})");

    Console.WriteLine(reasons.Count > 0
        ? $"  DECISION              : SEND TO HUMAN — {string.Join("; ", reasons)}"
        : $"  DECISION              : AUTO -> {decision.Category} team");
    Console.WriteLine();
}

// --- Types (same as decision.cs) ---------------------------------------------

[JsonConverter(typeof(JsonStringEnumConverter<Category>))]
enum Category
{
    [Description("Account: password, sign-in and verification problems")] Account,
    [Description("Billing: charges, payments and refunds")] Billing,
    [Description("Technical: errors, crashes and freezes")] Technical,
}

record TicketDecision(Category Category, double RefundProbability, double Urgency);

// Gloss is an English translation for readers only; [JsonIgnore] keeps it out of
// the state sent to the model, so only the Turkish text is classified.
record SupportTicket(string Id, string Text, [property: JsonIgnore] string Gloss);
