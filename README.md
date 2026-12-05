# Qwen4 Local Review Gate

A one-file C# reviewer for staged diffs behind Ollama's OpenAI-compatible endpoint. It fails when the prompt did not fit the context window, instead of reviewing half a diff.

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![.NET 10+](https://img.shields.io/badge/.NET_SDK-10%2B-512BD4)](https://dotnet.microsoft.com/)
[![Stars](https://img.shields.io/github/stars/mikhailpetrusheuski/qwen4-local-review-gate?style=social)](https://github.com/mikhailpetrusheuski/qwen4-local-review-gate/stargazers)

Read the write-up: [Qwen4 Has a 1M Context Window. Your .NET Client Won't Get It by Default](https://medium.com/@mikhail.petrusheuski/qwen4-has-a-1m-context-window-your-net-client-wont-get-it-by-default-1e0b78ebb2d4)

## Why it exists

Ollama's `/v1` endpoint has no field for context size, and its default depends on the machine. A prompt longer than the window can come back as a normal answer. The gate checks the token count the server reports, asks the model to repeat two codes that sit at the very start and end of the prompt, and refuses output that was cut off.

## Run

```bash
ollama create qwen4-review -f Modelfile
git diff --staged > review.diff
dotnet run review.cs -- review.diff
```

Settings come from environment variables: `REVIEW_ENDPOINT` (default `http://localhost:11434/v1`) and `REVIEW_MODEL` (default `qwen4-review`). The `num_ctx` in `Modelfile` is an example. Choose a value your memory can hold and check it with `ollama ps`.

| Exit code | Meaning |
| --- | --- |
| 0 | The prompt fit and the review is printed |
| 1 | Bad arguments, or the diff is empty or over 120,000 characters |
| 2 | The prompt looks cut: too few prompt tokens, or a window code is missing from the reply |
| 3 | The reply was cut off by the token limit, or empty |
| 4 | The request failed |

## Test

```bash
bash tests/run-tests.sh
```

This runs the gate against a fake server in five modes: `ok`, `truncated`, `lowusage`, `length` and `error`. It checks the gate's logic only.

## What was and was not run

Measured with Ollama 0.40.21 on a Windows PC with no discrete GPU, using `qwen3:0.6b`, not Qwen4:

- A 23,108-character diff sent to `/v1/chat/completions` with the default context (4,096 per `ollama ps`) came back with HTTP 200 and 2,050 prompt tokens. A copy of the model with `num_ctx 16384` reported 9,028.
- `review.cs` against the default model exited with code 2.
- With the 16,384 alias, the prompt fit but the 0.6B model did not repeat the window codes, so the gate also exited with 2. The same model failed on a 246-token prompt. The success path (exit code 0) was run only against the fake server.

Qwen4 itself (37 GB) was not downloaded, so none of this was run against it.
