import os, pathlib, subprocess, httpx, lancedb
from mcp.server.mcpserver import MCPServer
from mcp.server.mcpserver.exceptions import ToolError

REPO = pathlib.Path(__file__).resolve().parents[2]
mcp = MCPServer("local-coder-bridge")
# Not "localhost": on Windows that costs about 2 s per request.
OLLAMA_URL = os.getenv("OLLAMA_URL", "http://127.0.0.1:11434")
DEFAULT_MODEL = os.getenv("LOCAL_CODER_MODEL", "")
EMBED_MODEL = os.getenv("LOCAL_EMBED_MODEL", "nomic-embed-text")
# Thinking makes answers much slower; bench.py measures whether it pays off.
THINK = os.getenv("LOCAL_CODER_THINK", "0") == "1"
CODE_EXTS = {".py", ".ts", ".tsx", ".js", ".jsx", ".cs", ".go", ".rs", ".java", ".sql", ".md", ".json", ".yaml", ".yml", ".toml", ".html", ".css", ".sh", ".ps1"}
NUM_CTX = 32768
# About 3 characters per token, with room left for the answer. Ollama cuts longer prompts silently.
MAX_PROMPT_CHARS = NUM_CTX * 3 * 3 // 4

def _project_files(root: pathlib.Path):
    # Git's own list, so that ignored files (build output, secrets) are never indexed.
    out = subprocess.run(["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard"],
                         cwd=root, capture_output=True, check=True).stdout
    for name in out.decode("utf-8").split("\0"):
        p = root / name
        if name and (p.suffix.lower() in CODE_EXTS or p.parent.name == ".githooks") and not p.name.endswith(".lock.json") and p.is_file() and p.resolve().is_relative_to(root.resolve()):
            yield p

def _embed(text: str, kind: str = "search_document") -> list[float]:
    # nomic-embed-text expects to be told whether a text is stored or searched for.
    r = httpx.post(f"{OLLAMA_URL}/api/embeddings", json={"model": EMBED_MODEL, "prompt": f"{kind}: {text[:6000]}"}, timeout=60)
    r.raise_for_status()
    return r.json()["embedding"]

def _read_files(repo_path: str, files: list[str]) -> str:
    root = pathlib.Path(repo_path).resolve()
    allowed = {p.resolve() for p in _project_files(root)}
    parts = []
    for name in files:
        path = (root / name).resolve()
        if path not in allowed:
            raise ValueError(f"{name}: not a text file of this repository (ignored files are never read).")
        parts.append(f"=== {name}\n{path.read_text(encoding='utf-8', errors='ignore')}")
    return "\n\n".join(parts)

def _read_skills(repo_path: str, skills: list[str]) -> str:
    folder = pathlib.Path(repo_path).resolve() / ".claude" / "skills"
    known = sorted(p.name for p in folder.iterdir() if p.is_dir())
    parts = []
    for name in skills:
        if name not in known:
            raise ValueError(f"No skill {name}. Known: {', '.join(known)}")
        parts += [p.read_text(encoding="utf-8") for p in sorted((folder / name).glob("*.md"))]
    return "\n\n".join(parts)

def _require_model(model: str) -> str:
    chosen = model or DEFAULT_MODEL
    if not chosen:
        raise ToolError("No local model is set: set the environment variable LOCAL_CODER_MODEL to an Ollama model name, or pass model. See docs/wiki/setup.md.")
    return chosen

def generate(prompt: str, model: str = "", think: bool = THINK) -> dict:
    chosen = _require_model(model)
    if len(prompt) > MAX_PROMPT_CHARS:
        raise ValueError(f"Prompt has {len(prompt)} characters, the limit is {MAX_PROMPT_CHARS}: send fewer files.")
    r = httpx.post(f"{OLLAMA_URL}/api/generate", json={
        "model": chosen,
        "prompt": prompt,
        "stream": False,
        "think": think,
        "options": {"num_ctx": NUM_CTX, "temperature": 0.2}
    }, timeout=600)
    r.raise_for_status()
    return r.json()

@mcp.tool()
def ask_local_llm(prompt: str, context: str = "", model: str = "", repo_path: str = "", files: list[str] | None = None, skills: list[str] | None = None) -> str:
    """Delegate file summaries, log analysis, boilerplate or small functions to the local GPU LLM.
    To ask about files, pass repo_path and files (paths in the repository): the server reads them,
    so their text never passes through you. For code, pass skills=["coding-guidelines"]: the model
    knows no project rules unless the server attaches them."""
    if files:
        context = "\n\n".join(x for x in (context, _read_files(repo_path or str(REPO), files)) if x)
    full_prompt = f"Context:\n{context}\n\nTask:\n{prompt}" if context else prompt
    if skills:
        full_prompt = f"Follow these project rules:\n{_read_skills(repo_path or str(REPO), skills)}\n\n{full_prompt}"
    return generate(full_prompt, model)["response"]

@mcp.tool()
def index_codebase(repo_path: str) -> str:
    """Index or refresh local RAG embeddings for a repository folder."""
    root = pathlib.Path(repo_path).resolve()
    # Ignores itself, so an indexed repository needs no .gitignore entry.
    (root / ".rag").mkdir(exist_ok=True)
    (root / ".rag" / ".gitignore").write_text("*\n", encoding="utf-8")
    db = lancedb.connect(str(root / ".rag"))
    rows = []
    for p in _project_files(root):
        text = p.read_text(encoding="utf-8", errors="ignore")
        for i in range(0, len(text), 2000):
            chunk = text[i:i+2200]
            if chunk.strip():
                name = p.relative_to(root).as_posix()
                rows.append({"path": name, "line": text.count("\n", 0, i) + 1, "chunk": chunk, "vector": _embed(f"{name}\n{chunk}")})
    if not rows:
        return "No indexable files found."
    db.create_table("code", data=rows, mode="overwrite")
    return f"Indexed {len(rows)} chunks across {root}."

@mcp.tool()
def search_codebase(repo_path: str, query: str, limit: int = 5, paths_only: bool = False) -> str:
    """Semantic RAG search across the indexed repository."""
    root = pathlib.Path(repo_path).resolve()
    db = lancedb.connect(str(root / ".rag"))
    if "code" not in db.table_names():
        return "Index not found. Call index_codebase first."
    hits = db.open_table("code").search(_embed(query, "search_query")).limit(limit).to_list()
    if paths_only:
        return "\n".join(f"{h['path']}:{h['line']}" for h in hits)
    return "\n\n---\n\n".join(f"File: {h['path']}:{h['line']}\n{h['chunk']}" for h in hits)

@mcp.tool()
def unload_local_llm(model: str = "") -> str:
    """Immediately flush the local LLM from GPU VRAM."""
    chat = model or DEFAULT_MODEL
    calls = [("embed", {"model": EMBED_MODEL, "input": ""})]
    if chat:
        calls.insert(0, ("generate", {"model": chat}))
    for url, body in calls:
        httpx.post(f"{OLLAMA_URL}/api/{url}", json={**body, "keep_alive": 0}, timeout=30).raise_for_status()
    if not chat:
        return f"Unloaded {EMBED_MODEL} from VRAM. No chat model is set: set the environment variable LOCAL_CODER_MODEL, or pass model, to unload one."
    return f"Unloaded {chat} and {EMBED_MODEL} from VRAM."

if __name__ == "__main__":
    mcp.run()
