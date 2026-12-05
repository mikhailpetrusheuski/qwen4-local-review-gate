#!/usr/bin/env dotnet
#:package OpenAI@2.15.0

using System.ClientModel;
using OpenAI;
using OpenAI.Chat;

const int MaxCharacters = 120_000;
// Six characters per token is deliberately lenient, so only a badly cut
// prompt trips the token check. My 23,108-character test diff came to 9,028
// tokens, about 2.6 characters each.
const double LenientCharsPerToken = 6;

var endpoint = Environment.GetEnvironmentVariable("REVIEW_ENDPOINT")
    ?? "http://localhost:11434/v1";
var model = Environment.GetEnvironmentVariable("REVIEW_MODEL") ?? "qwen4-review";

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run review.cs -- <staged-diff-file>");
    return 1;
}

var diff = await File.ReadAllTextAsync(args[0]);
if (diff.Length == 0 || diff.Length > MaxCharacters)
{
    Console.Error.WriteLine(
        $"INPUT: diff has {diff.Length:N0} characters; allowed range is 1 to {MaxCharacters:N0}.");
    return 1;
}

// The codes appear only inside the diff message. A reviewer that never
// received the start or the end of the prompt cannot repeat them.
var begin = Guid.NewGuid().ToString("N")[..8];
var end = Guid.NewGuid().ToString("N")[..8];

var client = new ChatClient(
    model,
    new ApiKeyCredential("ollama"),
    new OpenAIClientOptions
    {
        Endpoint = new Uri(endpoint),
        NetworkTimeout = TimeSpan.FromMinutes(10)
    });

List<ChatMessage> messages =
[
    new SystemChatMessage("""
        Review the staged .NET diff in the next message for correctness,
        concurrency, authorization, data-loss and compatibility risks.

        The diff is wrapped in a line that starts with BEGIN- and a line that
        starts with END-, each followed by a code. Your first line must be
        exactly: Window: <begin code> <end code>

        Then return Markdown with these sections: Blocking findings,
        Non-blocking findings, Missing tests, Verdict.
        Every finding must name a file and quote the changed line.
        If the diff does not contain enough evidence, say so.
        """),
    new UserChatMessage($"BEGIN-{begin}\n{diff}\nEND-{end}")
];

ChatCompletion completion;
try
{
    completion = (await client.CompleteChatAsync(messages)).Value;
}
catch (Exception ex) when (ex is ClientResultException or HttpRequestException
    or TaskCanceledException)
{
    Console.Error.WriteLine($"REQUEST: {ex.Message}");
    return 4;
}

var promptTokens = completion.Usage.InputTokenCount;
var text = completion.Content.Count > 0 ? completion.Content[0].Text : "";
Console.Error.WriteLine(
    $"prompt tokens {promptTokens:N0}, finish reason {completion.FinishReason}");

var floor = (int)(diff.Length / LenientCharsPerToken);
if (promptTokens < floor)
{
    Console.Error.WriteLine(
        $"TRUNCATED: the server counted {promptTokens:N0} prompt tokens for a {diff.Length:N0}-character diff (floor {floor:N0}).");
    return 2;
}

if (!text.Contains(begin) || !text.Contains(end))
{
    Console.Error.WriteLine("WINDOW: the reply did not repeat both window codes. The prompt was cut, or the model ignored the instruction.");
    return 2;
}

if (completion.FinishReason == ChatFinishReason.Length || text.Length == 0)
{
    Console.Error.WriteLine("OUTPUT: the reply was cut off or empty.");
    return 3;
}

Console.WriteLine(text);
return 0;
