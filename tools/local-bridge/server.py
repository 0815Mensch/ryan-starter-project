import os, pathlib, subprocess, httpx, lancedb
from mcp.server.mcpserver import MCPServer

mcp = MCPServer("local-coder-bridge")
OLLAMA_URL = os.getenv("OLLAMA_URL", "http://localhost:11434")
DEFAULT_MODEL = os.getenv("LOCAL_CODER_MODEL", "qwen3.5:9b")
EMBED_MODEL = os.getenv("LOCAL_EMBED_MODEL", "nomic-embed-text")
CODE_EXTS = {".py", ".ts", ".tsx", ".js", ".jsx", ".cs", ".go", ".rs", ".java", ".sql", ".md", ".json", ".yaml", ".yml", ".toml", ".html", ".css"}
NUM_CTX = 32768
# About 3 characters per token, with room left for the answer. Ollama cuts longer prompts silently.
MAX_PROMPT_CHARS = NUM_CTX * 3 * 3 // 4

def _project_files(root: pathlib.Path):
    # Git's own list, so that ignored files (build output, secrets) are never indexed.
    out = subprocess.run(["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard"],
                         cwd=root, capture_output=True, check=True).stdout
    for name in out.decode("utf-8").split("\0"):
        p = root / name
        if name and p.suffix.lower() in CODE_EXTS and not p.name.endswith(".lock.json") and p.is_file():
            yield p

def _embed(text: str) -> list[float]:
    r = httpx.post(f"{OLLAMA_URL}/api/embeddings", json={"model": EMBED_MODEL, "prompt": text[:6000]}, timeout=60)
    r.raise_for_status()
    return r.json()["embedding"]

@mcp.tool()
def ask_local_llm(prompt: str, context: str = "", model: str = "") -> str:
    """Delegate coding sub-tasks, file summaries, log analysis, or boilerplate to the local GPU LLM."""
    target = model or DEFAULT_MODEL
    full_prompt = f"Context:\n{context}\n\nTask:\n{prompt}" if context else prompt
    if len(full_prompt) > MAX_PROMPT_CHARS:
        raise ValueError(f"Prompt has {len(full_prompt)} characters, the limit is {MAX_PROMPT_CHARS}: send less context.")
    r = httpx.post(f"{OLLAMA_URL}/api/generate", json={
        "model": target,
        "prompt": full_prompt,
        "stream": False,
        "options": {"num_ctx": NUM_CTX}
    }, timeout=300)
    r.raise_for_status()
    return r.json()["response"]

@mcp.tool()
def index_codebase(repo_path: str) -> str:
    """Index or refresh local RAG embeddings for a repository folder."""
    root = pathlib.Path(repo_path).resolve()
    db = lancedb.connect(str(root / ".rag"))
    rows = []
    for p in _project_files(root):
        text = p.read_text(encoding="utf-8", errors="ignore")
        for i in range(0, len(text), 2000):
            chunk = text[i:i+2200]
            if chunk.strip():
                rows.append({"path": p.relative_to(root).as_posix(), "chunk": chunk, "vector": _embed(chunk)})
    if not rows:
        return "No indexable files found."
    db.create_table("code", data=rows, mode="overwrite")
    return f"Indexed {len(rows)} chunks across {root}."

@mcp.tool()
def search_codebase(repo_path: str, query: str, limit: int = 5) -> str:
    """Semantic RAG search across the indexed repository."""
    root = pathlib.Path(repo_path).resolve()
    db = lancedb.connect(str(root / ".rag"))
    if "code" not in db.table_names():
        return "Index not found. Call index_codebase first."
    hits = db.open_table("code").search(_embed(query)).limit(limit).to_list()
    return "\n\n---\n\n".join(f"File: {h['path']}\n{h['chunk']}" for h in hits)

@mcp.tool()
def unload_local_llm(model: str = "") -> str:
    """Immediately flush the local LLM from GPU VRAM."""
    target = model or DEFAULT_MODEL
    httpx.post(f"{OLLAMA_URL}/api/generate", json={"model": target, "keep_alive": 0}, timeout=30)
    return f"Unloaded {target} from VRAM."

if __name__ == "__main__":
    mcp.run()
