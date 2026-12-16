#:package Microsoft.Extensions.AI@11.1.0
#:property NoWarn=$(NoWarn);MEAI001
#:property PublishAot=false

// Sample that classifies Turkish customer support tickets with the experimental
// IDecisionClient. This file does NOT use a real AI model. The FakeDecisionClient
// below looks at keywords in the ticket text and produces probabilities with fixed
// rules. Goal: show the shape of the API and the threshold logic without a model.
// For a real model, see decision-azure.cs.
//
// The ticket texts and the keyword lists are intentionally in Turkish: the sample
// is about routing Turkish support tickets, so the keywords must match Turkish
// text (lowercased with the tr-TR culture). Each ticket also carries a short
// English gloss that is only printed for readers; it is not sent to the client.

using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;

// --- Thresholds --------------------------------------------------------------
// If the probability of the most likely category is below this value, the model
// is considered "not sure" and the ticket goes to a human.
const double CategoryThreshold = 0.80;
// If the refund probability is equal to or above this value, the ticket always
// goes to a human (refund decisions are not left to automation).
const double RefundThreshold = 0.50;

Console.OutputEncoding = Encoding.UTF8;
var inv = CultureInfo.InvariantCulture;
string Pct(double value) => value.ToString("0%", inv);

// --- Decision definition -----------------------------------------------------
// Each property becomes a question; the question id is the property's JSON name.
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

// --- Sample tickets (Turkish text + English gloss) ---------------------------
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

using IDecisionClient client = new FakeDecisionClient();
var meta = client.GetService<DecisionClientMetadata>();

Console.WriteLine("WARNING: These results do not come from a real AI model.");
Console.WriteLine($"Client: {meta?.ProviderName} / {meta?.DefaultModelId} (fake client that only looks at keywords)");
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
    Console.WriteLine($"  Expected urgency      : {decision.Urgency.ToString("0.00", inv)} / 2 ({UrgencyName(decision.Urgency)})");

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

static string UrgencyName(double score) => score switch
{
    < 0.67 => "low",
    < 1.34 => "medium",
    _ => "high",
};

// --- Types -------------------------------------------------------------------

[JsonConverter(typeof(JsonStringEnumConverter<Category>))]
enum Category
{
    [Description("Account: password, sign-in and verification problems")] Account,
    [Description("Billing: charges, payments and refunds")] Billing,
    [Description("Technical: errors, crashes and freezes")] Technical,
}

record TicketDecision(Category Category, double RefundProbability, double Urgency);

// Gloss is an English translation for readers only; [JsonIgnore] keeps it out of
// the state sent to the decision client, so only the Turkish text is classified.
record SupportTicket(string Id, string Text, [property: JsonIgnore] string Gloss);

/// <summary>
/// FAKE decision client: this is NOT a real AI model.
/// It counts keywords in the ticket text and produces deterministic probabilities
/// with fixed rules. For testing and demos only.
/// </summary>
sealed class FakeDecisionClient : IDecisionClient
{
    static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    // Category candidate (enum JSON name) -> Turkish keywords.
    static readonly Dictionary<string, string[]> CategoryKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Account"] = ["şifre", "giriş", "oturum", "hesab", "doğrulama kodu"],
        ["Billing"] = ["fatura", "ücret", "iade", "ödeme", "abonelik", "tutar"],
        ["Technical"] = ["hata", "çöküyor", "donuyor", "açılmıyor"],
    };

    static readonly string[] StrongRefundKeywords = ["iade", "geri ödeme", "paramı geri"];
    static readonly string[] WeakRefundKeywords = ["ücret", "fazla", "kesilmiş"];
    static readonly string[] UrgentKeywords = ["acil", "ekibim", "bloke", "hemen", "çalışamıyor"];

    readonly DecisionClientMetadata _metadata = new("fake", null, "keyword-v1");

    public Task<DecisionResponse> GetDecisionAsync(DecisionRequest request, DecisionOptions? options = null, CancellationToken cancellationToken = default)
    {
        string text = FindText(request.State).ToLower(Tr);
        var answers = new List<DecisionAnswer>();

        foreach (var question in request.Questions)
        {
            answers.Add(question switch
            {
                ChoiceDecisionQuestion c => CategoryAnswer(c, text),
                BinaryDecisionQuestion b => new BinaryDecisionAnswer(b.Id, RefundProbability(text)),
                ScoreDecisionQuestion s => UrgencyAnswer(s, text),
                _ => throw new NotSupportedException($"The fake client does not know this question kind: {question.Kind}"),
            });
        }

        return Task.FromResult(new DecisionResponse(answers) { ModelId = _metadata.DefaultModelId });
    }

    // The typed GetDecisionAsync puts the ticket into State as JSON; we read the "Text" field.
    static string FindText(JsonElement? state)
    {
        if (state is { ValueKind: JsonValueKind.Object } obj)
            foreach (var property in obj.EnumerateObject())
                if (property.Name.Equals("Text", StringComparison.OrdinalIgnoreCase))
                    return property.Value.GetString() ?? "";
        return "";
    }

    static int Count(string text, IEnumerable<string> keywords) => keywords.Count(text.Contains);

    // Weight = 0.1 + (number of matching keywords)². Many matches in one category
    // concentrate the probability; scattered matches spread it out.
    static ChoiceDecisionAnswer CategoryAnswer(ChoiceDecisionQuestion question, string text)
    {
        var weights = question.Candidates
            .Select(c => (c.Id, Weight: 0.1 + Math.Pow(CategoryKeywords.TryGetValue(c.Id, out var k) ? Count(text, k) : 0, 2)))
            .ToList();
        double total = weights.Sum(w => w.Weight);
        var probabilities = weights.Select(w => new DecisionProbability(w.Id, w.Weight / total)).ToList();
        string chosen = probabilities.MaxBy(p => p.Value)!.Id;
        return new ChoiceDecisionAnswer(question.Id, chosen, probabilities);
    }

    static double RefundProbability(string text) =>
        Count(text, StrongRefundKeywords) > 0 ? 0.90 :
        Count(text, WeakRefundKeywords) > 0 ? 0.30 :
        0.05;

    static ScoreDecisionAnswer UrgencyAnswer(ScoreDecisionQuestion question, string text)
    {
        if (question.Levels.Count != 3)
            throw new NotSupportedException("The fake client only supports a 3-level urgency question.");

        double[] distribution = Count(text, UrgentKeywords) switch
        {
            0 => [0.60, 0.30, 0.10],
            1 => [0.10, 0.30, 0.60],
            _ => [0.02, 0.13, 0.85],
        };
        var probabilities = question.Levels.Select((level, i) => new DecisionProbability(level.Id, distribution[i])).ToList();
        return new ScoreDecisionAnswer(question.Id, null, probabilities);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is not null ? null :
        serviceType == typeof(DecisionClientMetadata) ? _metadata :
        serviceType.IsInstanceOfType(this) ? this :
        null;

    public void Dispose() { }
}
