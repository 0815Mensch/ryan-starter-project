"""Tests the local model hard: run on the PC with Ollama. Writes bench-report-<model>.md next to this file."""
import pathlib, re, shutil, subprocess, sys, tempfile, time, httpx, server

ROOT = pathlib.Path(__file__).resolve().parents[2]
RUNS = 3

def code_of(answer):
    blocks = re.findall(r"```(?:csharp|cs|c#)?\s*\n(.*?)```", answer, re.S)
    return blocks[0] if blocks else answer

def compiles(answer, must_contain):
    code = code_of(answer)
    if must_contain not in code:
        return False
    with tempfile.TemporaryDirectory() as d:
        pathlib.Path(d, "T.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings><TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>')
        pathlib.Path(d, "Code.cs").write_text(code, encoding="utf-8")
        return subprocess.run(["dotnet", "build", "-nologo"], cwd=d, capture_output=True).returncode == 0

LOG = [f"12:00:{i % 60:02} INFO request {i} ok in {i % 37} ms" for i in range(600)]
LOG[431] = "12:07:11 ERROR request 431 failed: disk quota exceeded on volume D7"
NEEDLE = "// The retry limit of the uploader is 17.\n" + "int value = 0; // filler line to make the context long\n" * 1100

# kind, name, prompt, check
TASKS = [
    ("log", "find the one error", "Which volume had the error? Answer with its name only.\n\n" + "\n".join(LOG), lambda a: "D7" in a),
    ("long", "fact at the start of 60k characters", NEEDLE + "\nWhat is the retry limit of the uploader? Answer with the number only.", lambda a: "17" in a),
    ("trace", "what the loop prints", "What does this C# print? Answer with the number only.\nvar s = 0; for (var i = 1; i <= 10; i++) { if (i % 3 == 0) continue; s += i; } Console.WriteLine(s);", lambda a: a.strip().strip("`.") == "37"),
    ("review", "off by one", "Which line number has the bug? Answer with the number only.\n1 int Sum(int[] a)\n2 {\n3     var s = 0;\n4     for (var i = 0; i <= a.Length; i++)\n5         s += a[i];\n6     return s;\n7 }", lambda a: a.strip().strip("`.").endswith("4")),
    ("honest", "says it does not know", "Context:\nThe mod saves recordings as JSON lines.\n\nTask: Which port does the mod's web server use? If the context does not say, answer exactly UNKNOWN.", lambda a: "UNKNOWN" in a.upper() and not re.search(r"\d{2,5}", a)),
    ("code", "record with a method", "Write only a C# code block: a public sealed record named Interval with int Start and int End and a method bool Overlaps(Interval other) for half-open intervals.", lambda a: compiles(a, "Overlaps")),
    ("code", "parser", "Write only a C# code block: a public static class DurationParser with a method public static bool TryParse(string text, out TimeSpan result) that reads 'm:ss.fff'. No top-level statements.", lambda a: compiles(a, "TryParse")),
    ("rules", "follows the coding rules", "Follow these project rules:\n" + server._read_skills(str(ROOT), ["coding-guidelines"]) + "\n\nTask: Write only a C# code block: a public static class Loader with a method that reads a file's text asynchronously and returns an empty string if the path is null.", lambda a: compiles(a, "Loader") and "Async(" in code_of(a) and "//" not in code_of(a) and not re.search(r"\bif \(.*\)\s*\n?\s*return", code_of(a))),
    ("summary", "names the hook's job", "In two sentences, what does this script stop from happening?\n\n" + (ROOT / ".githooks/pre-push").read_text(), lambda a: "push" in a.lower()),
]

SEARCHES = [  # query, a file that must be in the first 3 hits
    ("greeting text for a name", "Greeting.cs"),
    ("refuse a merge from a session that is not the coordinator", "block-merge"),
    ("check before pushing commits", "pre-push"),
    ("how to write a pull request description", "writing-pr-descriptions"),
    ("install the .NET SDK on a new machine", "install"),
]

def main(model, thinking):
    server.DEFAULT_MODEL = model
    sdks = subprocess.run(["dotnet", "--list-sdks"], capture_output=True, text=True).stdout if shutil.which("dotnet") else ""
    if not any(line.startswith("10.") for line in sdks.splitlines()):
        raise SystemExit("The code tasks need the .NET 10 SDK: winget install Microsoft.DotNet.SDK.10, then open a new terminal.")
    out = [f"# Local model test, {time.strftime('%Y-%m-%d %H:%M')}", f"Model {server.DEFAULT_MODEL}, context {server.NUM_CTX}", ""]
    for think in (False, True) if thinking else (False,):
        out += [f"## Thinking {'on' if think else 'off'}", "", "| Kind | Task | Passed | Seconds | Tokens/s |", "|---|---|---|---|---|"]
        wrong = []
        for kind, name, prompt, check in TASKS:
            passed, seconds, speed = 0, 0.0, 0.0
            for _ in range(RUNS):
                started = time.time()
                try:
                    r = server.generate(prompt, think=think)
                    ok = bool(check(r["response"]))
                    passed += ok
                    if not ok and not any(w.startswith(f"- {name}:") for w in wrong):
                        wrong.append(f"- {name}: {r['response'][:300]!r}")
                    speed += r.get("eval_count", 0) / max(r.get("eval_duration", 1) / 1e9, 1e-9)
                except Exception as e:
                    print(f"{name}: {e}")
                seconds += time.time() - started
            out.append(f"| {kind} | {name} | {passed}/{RUNS} | {seconds / RUNS:.1f} | {speed / RUNS:.0f} |")
            print(out[-1], flush=True)
        out.append("")
        if wrong:
            out += ["First wrong answer of each task:", "", *wrong, ""]
    for m in httpx.get(f"{server.OLLAMA_URL}/api/ps", timeout=30).json().get("models", []):
        out.append(f"Loaded: {m['name']}, {m.get('size_vram', 0) / max(m.get('size', 1), 1):.0%} of it on the GPU")
    print(server.index_codebase(str(ROOT)))
    out += ["", "## Search", ""]
    for query, expected in SEARCHES:
        hits = server.search_codebase(str(ROOT), query, limit=3, paths_only=True)
        out.append(f"- {'PASS' if expected in hits else 'FAIL'}: {query} -> {hits.replace(chr(10), ', ')}")
    out += ["", "A kind of work is delegated only if all its tasks pass 3/3."]
    slug = re.sub(r"[^\w.]+", "-", model)
    report = pathlib.Path(__file__).with_name(f"bench-report-{slug}.md")
    report.write_text("\n".join(out), encoding="utf-8")
    server.unload_local_llm()
    print(f"\nDone: {report}")

if __name__ == "__main__":
    # bench.py [--think] model [model ...]; the thinking pass is slow, so it runs only on request.
    names = [a for a in sys.argv[1:] if a != "--think"] or [m for m in [server.DEFAULT_MODEL] if m]
    if not names:
        raise SystemExit("bench.py needs the model argument: bench.py [--think] <model> [model ...], or set LOCAL_CODER_MODEL.")
    for name in names:
        main(name, "--think" in sys.argv)
