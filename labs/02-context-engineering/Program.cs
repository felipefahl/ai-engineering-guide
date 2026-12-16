// Lab 02: Context engineering, managing the history
// The same 20-turn conversation, run three times:
// 1. Full: send the whole history every turn.
// 2. Window: send only the last 3 turns, plus the new question.
// 3. Summary: send a short summary of everything older, the last 3 turns and the new question.
// Compare input tokens, cost, and whether the model still remembers a fact from turn 1.

using Anthropic;
using Anthropic.Models.Messages;

// A low-cost model. The lesson is the same on any model.
const string Model = "claude-haiku-5-5";

// Window and Summary keep this many recent messages (3 turns = 6 messages).
const int RecentMessages = 6;

const string SystemPrompt = "You help .NET developers. Answer in one or two short sentences.";

string[] turns =
[
    "Before we start: my project is called Aurora and it ships on 3 March. Just reply OK.",
    "What is the difference between a record and a class in C#?",
    "When should I use a struct?",
    "What does async void do wrong?",
    "What is a CancellationToken for?",
    "Span<T> or array for parsing a large string?",
    "What does ConfigureAwait(false) change?",
    "IEnumerable or IQueryable for an EF Core repository method?",
    "Why does HttpClient need to be reused?",
    "What is the difference between Task.Run and Task.Factory.StartNew?",
    "What is a minimal API in ASP.NET Core?",
    "How do I read configuration with the options pattern?",
    "Scoped or singleton for a DbContext?",
    "What does the required keyword do on a property?",
    "What is a primary constructor?",
    "How do I log structured data with ILogger?",
    "What is the difference between == and Equals on a record?",
    "When is a ValueTask better than a Task?",
    "What does the init accessor do?",
    "What is my project called, and when does it ship?",
];

AnthropicClient client = new();

var results = new List<RunResult>
{
    await Run("Full", Strategy.Full),
    await Run("Window", Strategy.Window),
    await Run("Summary", Strategy.Summary),
};

// ---------------------------------------------------------------
// Report
// ---------------------------------------------------------------
Console.WriteLine("\n== Input tokens per turn ==\n");
Console.WriteLine($"{"Turn",4}  {"Full",7}  {"Window",7}  {"Summary",7}");
for (int i = 0; i < turns.Length; i++)
    Console.WriteLine($"{i + 1,4}  {results[0].InputPerTurn[i],7}  {results[1].InputPerTurn[i],7}  {results[2].InputPerTurn[i],7}");

Console.WriteLine("\n== Totals (summary calls included) ==\n");
foreach (var r in results)
{
    Console.WriteLine($"{r.Name}");
    Console.WriteLine($"  calls: {r.Calls}  input tokens: {r.InputTokens}  output tokens: {r.OutputTokens}  cost: ${r.Cost:0.000000}");
    Console.WriteLine($"  last answer: {r.LastAnswer}\n");
}

Console.WriteLine("Look at turn 20: which runs still know the project name and the date?");

// ---------------------------------------------------------------
// One conversation with one strategy
// ---------------------------------------------------------------
async Task<RunResult> Run(string name, Strategy strategy)
{
    Console.WriteLine($"Running {name}...");
    var result = new RunResult(name);

    var history = new List<MessageParam>(); // what this strategy keeps
    string summary = "";

    foreach (var turn in turns)
    {
        if (strategy == Strategy.Summary && history.Count > RecentMessages)
        {
            // Fold everything except the last 3 turns into the summary. This runs on every turn from turn 5.
            var older = history.Take(history.Count - RecentMessages).ToList();
            summary = await Summarize(summary, older, result);
            history = history.Skip(older.Count).ToList();
        }

        history.Add(new UserMessageParam { Content = turn });

        var toSend = strategy == Strategy.Window
            ? history.Skip(Math.Max(0, history.Count - RecentMessages - 1)).ToList()
            : history;

        string system = strategy == Strategy.Summary && summary.Length > 0
            ? $"{SystemPrompt}\n\nSummary of the conversation so far: {summary}"
            : SystemPrompt;

        var response = await Ask(system, toSend);
        result.Add(response, isTurn: true);

        string answer = TextOf(response);
        history.Add(new AssistantMessageParam { Content = answer });
        result.LastAnswer = answer.Trim();
    }

    return result;
}

async Task<string> Summarize(string previous, List<MessageParam> messages, RunResult result)
{
    var transcript = string.Join("\n", messages.Select(m => m.Value switch
    {
        UserMessageParam u => $"User: {u.Content}",
        AssistantMessageParam a => $"Assistant: {a.Content}",
        _ => "",
    }));

    string prompt =
        $"""
        Previous summary: {(previous.Length > 0 ? previous : "(none)")}

        New messages:
        {transcript}

        Write an updated summary in under 80 words. Keep every name, date and number the user gave.
        """;

    var response = await Ask("You summarize conversations.", [new UserMessageParam { Content = prompt }]);
    result.Add(response, isTurn: false);
    return TextOf(response).Trim();
}

// ---------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------
async Task<Message> Ask(string system, IEnumerable<MessageParam> messages)
{
    var response = await client.Messages.Create(new MessageCreateParams
    {
        Model = Model,
        MaxTokens = 1024,
        System = system,
        OutputConfig = new OutputConfig { Effort = Effort.Low },
        Messages = [.. messages],
    });

    if (response.StopReason == StopReason.Refusal)
        throw new InvalidOperationException("The model declined this request.");

    return response;
}

static string TextOf(Message message) =>
    string.Concat(message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));

enum Strategy { Full, Window, Summary }

class RunResult(string name)
{
    public string Name { get; } = name;
    public List<long> InputPerTurn { get; } = [];
    public int Calls { get; private set; }
    public long InputTokens { get; private set; }
    public long OutputTokens { get; private set; }
    public string LastAnswer { get; set; } = "";

    public decimal Cost =>
        InputTokens * Prices.InputPerMTok / 1_000_000m + OutputTokens * Prices.OutputPerMTok / 1_000_000m;

    public void Add(Message response, bool isTurn)
    {
        Calls++;
        InputTokens += response.Usage.InputTokens;
        OutputTokens += response.Usage.OutputTokens;
        if (isTurn) InputPerTurn.Add(response.Usage.InputTokens);
    }
}

// Price per million tokens for claude-haiku-5-5 on the Claude API (prompts up to 100,000 tokens), as of 2026-12-15.
// Check https://platform.claude.com/docs/en/about-claude/pricing before trusting it.
static class Prices
{
    public const decimal InputPerMTok = 0.10m;
    public const decimal OutputPerMTok = 0.50m;
}
