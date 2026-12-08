// Lab 01: Fundamentals
// 1. Tokens are not words or characters.
// 2. The model does not remember you. Every request carries the whole conversation.
// 3. You pay per token, both ways.

using Anthropic;
using Anthropic.Models.Messages;

// The cheapest current model. The lesson is the same on any model.
const string Model = "claude-haiku-5-5";

// Price per million tokens for claude-haiku-5-5 on the Claude API (prompts up to 100,000 tokens), as of 2026-12-08.
// Check https://platform.claude.com/docs/en/about-claude/pricing before trusting it.
const decimal InputPricePerMTok = 0.10m;
const decimal OutputPricePerMTok = 0.50m;

AnthropicClient client = new();

// ---------------------------------------------------------------
// Part 1: count tokens for different kinds of text
// ---------------------------------------------------------------
Console.WriteLine("== Part 1: tokens are not words ==\n");

var samples = new Dictionary<string, string>
{
    ["English"] = "The quick brown fox jumps over the lazy dog.",
    ["Portuguese"] = "A rápida raposa marrom pula sobre o cão preguiçoso.",
    ["C#"] = "public record Order(Guid Id, decimal Total, DateTime CreatedAt);",
    ["JSON"] = """{"id":"3f2a","total":129.90,"items":[{"sku":"A-1","qty":2}]}""",
};

// The count includes a small fixed overhead for the message wrapper.
// We measure it once with a one-character message and subtract it.
long overhead = await CountTokens(".") - 1;

foreach (var (label, text) in samples)
{
    long tokens = await CountTokens(text) - overhead;
    Console.WriteLine($"{label,-11} {text.Length,3} chars  {tokens,3} tokens  {(double)text.Length / tokens:0.0} chars/token");
}

// ---------------------------------------------------------------
// Part 2: the model is stateless
// ---------------------------------------------------------------
Console.WriteLine("\n== Part 2: the model does not remember you ==\n");

const string Fact = "My favourite colour is teal. Just reply OK.";
const string Question = "What is my favourite colour? Answer in one short sentence.";

var first = await Ask([new UserMessageParam { Content = Fact }]);
Report("Request A (tells the fact)", first);

var withoutHistory = await Ask([new UserMessageParam { Content = Question }]);
Report("Request B (new request, no history)", withoutHistory);

var withHistory = await Ask(
[
    new UserMessageParam { Content = Fact },
    new AssistantMessageParam { Content = TextOf(first) },
    new UserMessageParam { Content = Question },
]);
Report("Request C (same question, history sent again)", withHistory);

Console.WriteLine("Look at input tokens: C pays again for everything in A.");
Console.WriteLine("Output tokens include thinking when the model thinks. Here it likely did not, so they match the answer.");

// ---------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------
async Task<long> CountTokens(string text)
{
    var result = await client.Messages.CountTokens(new MessageCountTokensParams
    {
        Model = Model,
        Messages = [new UserMessageParam { Content = text }],
    });
    return result.InputTokens;
}

async Task<Message> Ask(MessageParam[] messages)
{
    var response = await client.Messages.Create(new MessageCreateParams
    {
        Model = Model,
        MaxTokens = 2048,
        OutputConfig = new OutputConfig { Effort = Effort.Low },
        Messages = messages,
    });

    if (response.StopReason == StopReason.Refusal)
        throw new InvalidOperationException("The model declined this request.");

    return response;
}

static string TextOf(Message message) =>
    string.Concat(message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));

static void Report(string title, Message message)
{
    long input = message.Usage.InputTokens;
    long output = message.Usage.OutputTokens;
    decimal cost = input * InputPricePerMTok / 1_000_000m + output * OutputPricePerMTok / 1_000_000m;

    Console.WriteLine(title);
    Console.WriteLine($"  answer: {TextOf(message).Trim()}");
    Console.WriteLine($"  input tokens: {input}  output tokens: {output}  cost: ${cost:0.000000}\n");
}
