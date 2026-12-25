import os, pathlib, httpx, lancedb
from mcp.server.mcpserver import MCPServer

mcp = MCPServer("local-coder-bridge")
OLLAMA_URL = os.getenv("OLLAMA_URL", "http://localhost:11434")
DEFAULT_MODEL = os.getenv("LOCAL_CODER_MODEL", "qwen3.5:9b")
EMBED_MODEL = os.getenv("LOCAL_EMBED_MODEL", "nomic-embed-text")
SKIP_DIRS = {".git", ".rag", "node_modules", ".venv", "__pycache__", "dist", "build"}
CODE_EXTS = {".py", ".ts", ".tsx", ".js", ".jsx", ".cs", ".go", ".rs", ".java", ".sql", ".md", ".json", ".yaml", ".yml", ".toml", ".html", ".css"}

def _embed(text: str) -> list[float]:
    r = httpx.post(f"{OLLAMA_URL}/api/embeddings", json={"model": EMBED_MODEL, "prompt": text[:6000]}, timeout=60)
    r.raise_for_status()
    return r.json()["embedding"]

@mcp.tool()
def ask_local_llm(prompt: str, context: str = "", model: str = "") -> str:
    """Delegate coding sub-tasks, file summaries, log analysis, or boilerplate to the local GPU LLM."""
    target = model or DEFAULT_MODEL
    full_prompt = f"Context:\n{context}\n\nTask:\n{prompt}" if context else prompt
    r = httpx.post(f"{OLLAMA_URL}/api/generate", json={
        "model": target,
        "prompt": full_prompt,
        "stream": False,
        "options": {"num_ctx": 32768}
    }, timeout=300)
    r.raise_for_status()
    return r.json()["response"]

@mcp.tool()
def index_codebase(repo_path: str) -> str:
    """Index or refresh local RAG embeddings for a repository folder."""
    root = pathlib.Path(repo_path).resolve()
    db = lancedb.connect(str(root / ".rag"))
    rows = []
    for p in root.rglob("*"):
        if p.is_file() and p.suffix.lower() in CODE_EXTS and not any(part in SKIP_DIRS for part in p.parts):
            text = p.read_text(errors="ignore")
            for i in range(0, len(text), 2000):
                chunk = text[i:i+2200]
                if chunk.strip():
                    rows.append({"path": str(p.relative_to(root)), "chunk": chunk, "vector": _embed(chunk)})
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
