import os
import pathlib
import subprocess
from collections.abc import Iterator
from dataclasses import asdict, dataclass
from typing import Any

import httpx
import lancedb
from mcp.server.mcpserver import MCPServer
from mcp.server.mcpserver.exceptions import ToolError

REPOSITORY = pathlib.Path(__file__).resolve().parents[2]
# Not "localhost": on Windows that costs about 2 s per request.
OLLAMA_URL = os.getenv("OLLAMA_URL", "http://127.0.0.1:11434")
DEFAULT_MODEL = os.getenv("LOCAL_CODER_MODEL", "")
EMBED_MODEL = os.getenv("LOCAL_EMBED_MODEL", "nomic-embed-text")
# Thinking makes answers much slower; bench.py measures whether it pays off.
THINK = os.getenv("LOCAL_CODER_THINK", "0") == "1"
CODE_EXTENSIONS = {
    ".py",
    ".ts",
    ".tsx",
    ".js",
    ".jsx",
    ".cs",
    ".go",
    ".rs",
    ".java",
    ".sql",
    ".md",
    ".json",
    ".yaml",
    ".yml",
    ".toml",
    ".html",
    ".css",
    ".sh",
    ".ps1",
}
CONTEXT_TOKENS = 32768
TEMPERATURE = 0.2
EMBED_TIMEOUT_SECONDS = 60
GENERATE_TIMEOUT_SECONDS = 600
QUICK_TIMEOUT_SECONDS = 30
MAX_EMBED_CHARS = 6000
CHUNK_STEP_CHARS = 2000
CHUNK_CHARS = 2200
RAG_FOLDER = ".rag"
CODE_TABLE = "code"
CHARS_PER_TOKEN = 3
PROMPT_SHARE = 0.75
# Ollama cuts longer prompts silently.
MAX_PROMPT_CHARS = int(CONTEXT_TOKENS * CHARS_PER_TOKEN * PROMPT_SHARE)

mcp = MCPServer("local-coder-bridge")


@dataclass(frozen=True)
class ChunkRow:
    path: str
    line: int
    chunk: str
    vector: list[float]


def _is_text_file(root: pathlib.Path, path: pathlib.Path) -> bool:
    is_code = path.suffix.lower() in CODE_EXTENSIONS or path.parent.name == ".githooks"
    return (is_code
            and not path.name.endswith(".lock.json")
            and path.is_file()
            and path.resolve().is_relative_to(root.resolve()))


def _project_files(root: pathlib.Path) -> Iterator[pathlib.Path]:
    # Git's own list, so that ignored files (build output, secrets) are never indexed.
    out = subprocess.run(
        ["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard"],
        cwd=root,
        capture_output=True,
        check=True,
    ).stdout
    for name in out.decode("utf-8").split("\0"):
        path = root / name
        if name and _is_text_file(root=root, path=path):
            yield path


def _post_to_ollama(endpoint: str, body: dict[str, object], *, timeout_seconds: int) -> httpx.Response:
    reply = httpx.post(f"{OLLAMA_URL}/api/{endpoint}", json=body, timeout=timeout_seconds)
    reply.raise_for_status()
    return reply


def _embed(text: str, kind: str = "search_document") -> list[float]:
    # nomic-embed-text expects to be told whether a text is stored or searched for.
    body = {"model": EMBED_MODEL, "prompt": f"{kind}: {text[:MAX_EMBED_CHARS]}"}
    return _post_to_ollama("embeddings", body, timeout_seconds=EMBED_TIMEOUT_SECONDS).json()["embedding"]


def _read_files(repo_path: str, files: list[str]) -> str:
    root = pathlib.Path(repo_path).resolve()
    allowed = {path.resolve() for path in _project_files(root)}
    parts = []
    for name in files:
        path = (root / name).resolve()
        if path not in allowed:
            raise ValueError(f"{name}: not a text file of this repository (ignored files are never read).")
        text = path.read_text(encoding="utf-8", errors="ignore")
        parts.append(f"=== {name}\n{text}")
    return "\n\n".join(parts)


def _read_skills(repo_path: str, skills: list[str]) -> str:
    folder = pathlib.Path(repo_path).resolve() / ".claude" / "skills"
    known = sorted(child.name for child in folder.iterdir() if child.is_dir())
    parts = []
    for name in skills:
        if name not in known:
            raise ValueError(f"No skill {name}. Known: {', '.join(known)}")
        parts += [path.read_text(encoding="utf-8") for path in sorted((folder / name).glob("*.md"))]
    return "\n\n".join(parts)


def _require_model(model: str) -> str:
    chosen = model or DEFAULT_MODEL
    if not chosen:
        raise ToolError(
            "No local model is set: set the environment variable LOCAL_CODER_MODEL to an Ollama model name, "
            "or pass model. See docs/wiki/setup.md.")
    return chosen


def generate(prompt: str, model: str = "", *, think: bool = THINK) -> dict[str, Any]:
    chosen = _require_model(model)
    if len(prompt) > MAX_PROMPT_CHARS:
        raise ValueError(f"Prompt has {len(prompt)} characters, the limit is {MAX_PROMPT_CHARS}: send fewer files.")
    body = {
        "model": chosen,
        "prompt": prompt,
        "stream": False,
        "think": think,
        "options": {"num_ctx": CONTEXT_TOKENS, "temperature": TEMPERATURE},
    }
    return _post_to_ollama("generate", body, timeout_seconds=GENERATE_TIMEOUT_SECONDS).json()


@mcp.tool()
def ask_local_llm(
    prompt: str,
    context: str = "",
    model: str = "",
    repo_path: str = "",
    files: list[str] | None = None,
    skills: list[str] | None = None,
) -> str:
    """Delegate file summaries, log analysis, boilerplate or small functions to the local GPU LLM.
    To ask about files, pass repo_path and files (paths in the repository): the server reads them,
    so their text never passes through you. For code, pass skills=["coding-guidelines"]: the model
    knows no project rules unless the server attaches them."""
    root = repo_path or str(REPOSITORY)
    file_texts = _read_files(root, files) if files else ""
    full_context = "\n\n".join(x for x in (context, file_texts) if x)
    full_prompt = f"Context:\n{full_context}\n\nTask:\n{prompt}" if full_context else prompt
    if skills:
        full_prompt = f"Follow these project rules:\n{_read_skills(root, skills)}\n\n{full_prompt}"
    return generate(full_prompt, model=model)["response"]


def _embed_chunks(root: pathlib.Path) -> list[ChunkRow]:
    rows = []
    for path in _project_files(root):
        text = path.read_text(encoding="utf-8", errors="ignore")
        name = path.relative_to(root).as_posix()
        for i in range(0, len(text), CHUNK_STEP_CHARS):
            chunk = text[i:i + CHUNK_CHARS]
            if chunk.strip():
                line = text.count("\n", 0, i) + 1
                rows.append(ChunkRow(path=name, line=line, chunk=chunk, vector=_embed(f"{name}\n{chunk}")))
    return rows


@mcp.tool()
def index_codebase(repo_path: str) -> str:
    """Index or refresh local RAG embeddings for a repository folder."""
    root = pathlib.Path(repo_path).resolve()
    # Ignores itself, so an indexed repository needs no .gitignore entry.
    (root / RAG_FOLDER).mkdir(exist_ok=True)
    (root / RAG_FOLDER / ".gitignore").write_text("*\n", encoding="utf-8")
    database = lancedb.connect(str(root / RAG_FOLDER))
    rows = _embed_chunks(root)
    if not rows:
        return "No indexable files found."
    database.create_table(CODE_TABLE, data=[asdict(row) for row in rows], mode="overwrite")
    return f"Indexed {len(rows)} chunks across {root}."


@mcp.tool()
def search_codebase(repo_path: str, query: str, limit: int = 5, *, paths_only: bool = False) -> str:
    """Semantic RAG search across the indexed repository."""
    root = pathlib.Path(repo_path).resolve()
    database = lancedb.connect(str(root / RAG_FOLDER))
    if CODE_TABLE not in database.table_names():
        return "Index not found. Call index_codebase first."
    hits = database.open_table(CODE_TABLE).search(_embed(query, kind="search_query")).limit(limit).to_list()
    if paths_only:
        return "\n".join(f"{hit['path']}:{hit['line']}" for hit in hits)
    return "\n\n---\n\n".join(f"File: {hit['path']}:{hit['line']}\n{hit['chunk']}" for hit in hits)


@mcp.tool()
def unload_local_llm(model: str = "") -> str:
    """Immediately flush the local LLM from GPU VRAM."""
    chat = model or DEFAULT_MODEL
    calls = [("embed", {"model": EMBED_MODEL, "input": ""})]
    if chat:
        calls.insert(0, ("generate", {"model": chat}))
    for endpoint, body in calls:
        _post_to_ollama(endpoint, {**body, "keep_alive": 0}, timeout_seconds=QUICK_TIMEOUT_SECONDS)
    if not chat:
        return (f"Unloaded {EMBED_MODEL} from VRAM. No chat model is set: "
                "set the environment variable LOCAL_CODER_MODEL, or pass model, to unload one.")
    return f"Unloaded {chat} and {EMBED_MODEL} from VRAM."


if __name__ == "__main__":
    mcp.run()
