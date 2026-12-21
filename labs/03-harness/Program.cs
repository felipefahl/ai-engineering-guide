// Lab 03: The harness
// A small agent written by hand. It gets a bug report and three read-only tools.
// 1. The model only asks for a tool. This program runs it.
// 2. The loop goes on until the model stops asking, or until the program says stop.
// 3. Every turn sends the whole history again, tool results included.

using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;

// A low-cost model. The lesson is the same on any model.
const string Model = "claude-haiku-5-5";

// The harness decides when to give up, not the model.
const int MaxTurns = 10;

// Price per million tokens for claude-haiku-5-5 on the Claude API (prompts up to 100,000 tokens), as of 2026-12-21.
// Check https://platform.claude.com/docs/en/about-claude/pricing before trusting it.
const decimal InputPerMTok = 0.10m;
const decimal OutputPerMTok = 0.50m;

const string SystemPrompt =
    "You investigate bugs in a small .NET project. Use the tools to read the files before you answer. " +
    "Answer in at most three short sentences, with the file and the line.";

const string BugReport =
    "An order of exactly 200.00 with the coupon SAVE10 was charged 200.00. The customer expected 180.00. What is the cause?";

// The only folder the tools can read.
string root = Path.Combine(AppContext.BaseDirectory, "sample");

List<ToolUnion> tools =
[
    MakeTool(
        "list_files",
        "Lists the name of every file in the project folder. Use it first, to see what exists. " +
        "It takes no input. It does not return the content of the files, use read_file for that.",
        []),
    MakeTool(
        "read_file",
        "Returns the full content of one file, with line numbers. Use it when you know which file you need. " +
        "It reads one file per call. It cannot read anything outside the project folder.",
        new() { ["path"] = "File name as returned by list_files, for example README.md" }),
    MakeTool(
        "search_text",
        "Finds every line that contains a text, in all files. It returns the file, the line number and the line. " +
        "Use it to find where a name is used. It ignores case and does not support regular expressions.",
        new() { ["text"] = "The text to look for, for example DiscountFor" }),
];

AnthropicClient client = new();

List<MessageParam> messages = [new UserMessageParam { Content = BugReport }];
long inputTokens = 0, outputTokens = 0;
bool finished = false;

Console.WriteLine($"Task: {BugReport}\n");

// ---------------------------------------------------------------
// The agent loop
// ---------------------------------------------------------------
for (int turn = 1; turn <= MaxTurns && !finished; turn++)
{
    var response = await client.Messages.Create(new MessageCreateParams
    {
        Model = Model,
        MaxTokens = 2048,
        System = SystemPrompt,
        OutputConfig = new OutputConfig { Effort = Effort.Low },
        Tools = tools,
        Messages = messages,
    });

    inputTokens += response.Usage.InputTokens;
    outputTokens += response.Usage.OutputTokens;
    Console.WriteLine($"Turn {turn}: input {response.Usage.InputTokens}, output {response.Usage.OutputTokens}");

    var calls = response.Content.Select(b => b.Value).OfType<ToolUseBlock>().ToList();

    if (response.StopReason != StopReason.ToolUse || calls.Count == 0)
    {
        // No tool to run. Either the answer is ready or something cut it short.
        if (response.StopReason != StopReason.EndTurn)
            Console.WriteLine($"  Stopped early: {response.StopReason?.Raw()}");
        Console.WriteLine($"\nAnswer: {TextOf(response)}");
        finished = true;
        continue;
    }

    // Send the model's turn back exactly as it came.
    messages.Add(new AssistantMessageParam
    {
        Content = response.Content.Select(b => new ContentBlockParam(b.Json)).ToList(),
    });

    // One result per call, all in the same user message.
    List<ContentBlockParam> results = [];
    foreach (var call in calls)
    {
        var (output, isError) = RunTool(call.Name, call.Input);
        Console.WriteLine($"  {call.Name}({JsonSerializer.Serialize(call.Input)}) -> {(isError ? "error: " + output : $"{output.Length} chars")}");
        results.Add(new ToolResultBlockParam { ToolUseID = call.ID, Content = output, IsError = isError });
    }
    messages.Add(new UserMessageParam { Content = results });
}

if (!finished)
    Console.WriteLine($"\nStopped by the harness after {MaxTurns} turns, with no answer.");

decimal cost = inputTokens * InputPerMTok / 1_000_000m + outputTokens * OutputPerMTok / 1_000_000m;
Console.WriteLine($"\nTotal: input {inputTokens}, output {outputTokens}, cost ${cost:0.000000}");

// ---------------------------------------------------------------
// The tools. Plain C#, the model never touches the disk.
// ---------------------------------------------------------------
(string Output, bool IsError) RunTool(string name, IReadOnlyDictionary<string, JsonElement> input)
{
    try
    {
        return name switch
        {
            "list_files" => (string.Join("\n", Files().Select(Path.GetFileName)), false),
            "read_file" => (ReadFile(Text(input, "path")), false),
            "search_text" => (SearchText(Text(input, "text")), false),
            _ => ($"Unknown tool: {name}", true),
        };
    }
    catch (Exception e)
    {
        // An error goes back to the model as a result, so it can try something else.
        return (e.Message, true);
    }
}

string ReadFile(string path)
{
    // Only names from list_files are valid, so "../secrets.txt" never reaches the disk.
    string file = Files().FirstOrDefault(f => Path.GetFileName(f) == path)
        ?? throw new ArgumentException($"No file named '{path}'. Call list_files to see the names.");
    return string.Join("\n", File.ReadAllLines(file).Select((line, i) => $"{i + 1}: {line}"));
}

string SearchText(string text)
{
    var hits = Files().SelectMany(f => File.ReadAllLines(f)
        .Select((line, i) => (Line: line, Hit: $"{Path.GetFileName(f)}:{i + 1}: {line.Trim()}"))
        .Where(x => x.Line.Contains(text, StringComparison.OrdinalIgnoreCase))
        .Select(x => x.Hit)).ToList();
    return hits.Count > 0 ? string.Join("\n", hits) : "No matches.";
}

IEnumerable<string> Files() => Directory.GetFiles(root).Order();

static string Text(IReadOnlyDictionary<string, JsonElement> input, string key) =>
    input.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
        ? text
        : throw new ArgumentException($"Missing input: {key}");

// ---------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------
static ToolUnion MakeTool(string name, string description, Dictionary<string, string> inputs) => new Tool
{
    Name = name,
    Description = description,
    InputSchema = new()
    {
        Properties = inputs.ToDictionary(
            i => i.Key,
            i => JsonSerializer.SerializeToElement(new { type = "string", description = i.Value })),
        Required = [.. inputs.Keys],
    },
};

static string TextOf(Message message) =>
    string.Concat(message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text)).Trim();
