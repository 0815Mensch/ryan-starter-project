import pathlib
import subprocess
import tempfile
import unittest
from collections.abc import Callable
from dataclasses import dataclass
from functools import partial
from unittest import mock

import httpx
from mcp import Client
from mcp.server.mcpserver.exceptions import ToolError

import server


@dataclass(frozen=True)
class Post:
    url: str
    body: dict[str, object] | None


class MockReply:
    def raise_for_status(self) -> None:
        pass

    def json(self) -> dict[str, str]:
        return {"response": "ok"}


class MockEmbedding:
    def raise_for_status(self) -> None:
        pass

    def json(self) -> dict[str, list[float]]:
        return {"embedding": [1.0, 0.0, 0.0, 0.0]}


def create_error_reply() -> httpx.Response:
    return httpx.Response(500, request=httpx.Request(method="POST", url=server.OLLAMA_URL))


class LocalModelTests(unittest.TestCase):
    def setUp(self) -> None:
        self.posts: list[Post] = []
        self.enterContext(mock.patch.object(httpx, "post", side_effect=self.record))

    def record(self, url: str, json: dict[str, object] | None = None, timeout: float | None = None) -> MockReply:
        self.posts.append(Post(url, json))
        return MockReply()

    def assert_fails_on_an_error_reply(self, call: Callable[[], str]) -> None:
        with mock.patch.object(httpx, "post", return_value=create_error_reply()), \
                self.assertRaises(httpx.HTTPStatusError):
            call()

    def test_ask_refuses_without_a_model(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        with self.assertRaisesRegex(ToolError, "LOCAL_CODER_MODEL"):
            server.ask_local_llm("Summarise the file")
        self.assertEqual(self.posts, [])

    def test_ask_sends_the_model_passed(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        self.assertEqual(server.ask_local_llm("Summarise the file", model="passed-model"), "ok")
        self.assertEqual(self.posts[-1].body["model"], "passed-model")

    def test_ask_sends_the_configured_model(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", "configured-model"))
        server.ask_local_llm("Summarise the file")
        self.assertEqual(self.posts[-1].body["model"], "configured-model")

    def test_generate_sends_the_prompt_with_its_settings(self) -> None:
        server.generate("Summarise the file", model="chat-model", think=True)
        options = {"num_ctx": server.CONTEXT_TOKENS, "temperature": server.TEMPERATURE}
        body = {
            "model": "chat-model",
            "prompt": "Summarise the file",
            "stream": False,
            "think": True,
            "options": options,
        }
        self.assertEqual(self.posts, [Post(f"{server.OLLAMA_URL}/api/generate", body)])

    def test_ask_fails_when_the_model_server_answers_with_an_error(self) -> None:
        ask = partial(server.ask_local_llm, "Summarise the file", model="chat-model")
        self.assert_fails_on_an_error_reply(ask)

    def test_unload_fails_when_the_model_server_answers_with_an_error(self) -> None:
        self.assert_fails_on_an_error_reply(partial(server.unload_local_llm, "chat-model"))

    def test_ask_sends_a_prompt_exactly_at_the_limit(self) -> None:
        longest_prompt = "x" * server.MAX_PROMPT_CHARS
        self.assertEqual(server.ask_local_llm(longest_prompt, model="chat-model"), "ok")
        self.assertEqual(self.posts[-1].body["prompt"], longest_prompt)

    def test_unload_without_a_model_frees_only_the_embedding_model(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        message = server.unload_local_llm()
        self.assertEqual([post.url.rsplit("/", 1)[1] for post in self.posts], ["embed"])
        self.assertIn("LOCAL_CODER_MODEL", message)

    def test_unload_with_a_model_frees_the_chat_model_then_the_embedding_model(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", "configured-model"))
        server.unload_local_llm()
        self.assertEqual([post.url.rsplit("/", 1)[1] for post in self.posts], ["generate", "embed"])
        self.assertEqual(self.posts[0].body["model"], "configured-model")

    def test_unload_asks_for_the_model_to_leave_memory_at_once(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        server.unload_local_llm()
        self.assertEqual(self.posts[0].body["keep_alive"], 0)


class RepositoryTests(unittest.TestCase):
    def setUp(self) -> None:
        self.root = self.create_folder()
        subprocess.run(["git", "init", "-q", str(self.root)], check=True)
        self.embed = self.enterContext(mock.patch.object(httpx, "post", return_value=MockEmbedding()))

    def create_folder(self) -> pathlib.Path:
        return pathlib.Path(self.enterContext(tempfile.TemporaryDirectory()))

    def write_file(self, name: str, text: str) -> None:
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    def write_greeting(self) -> None:
        self.write_file("greeting.py", text="print('hello')\n")

    def list_indexed_files(self) -> set[str]:
        return {row.path for row in server._embed_chunks(self.root)}

    def ask_and_get_prompt(
        self,
        task: str,
        *,
        context: str = "",
        files: list[str] | None = None,
        skills: list[str] | None = None,
    ) -> str:
        with mock.patch.object(httpx, "post", return_value=MockReply()) as post:
            server.ask_local_llm(
                task,
                context=context,
                model="chat-model",
                repo_path=str(self.root),
                files=files,
                skills=skills,
            )
        return post.call_args.kwargs["json"]["prompt"]

    def test_long_files_are_split_into_overlapping_chunks_on_their_lines(self) -> None:
        self.write_file("long.py", text="x" * 4500 + "\n" + "y" * 3000)
        rows = server._embed_chunks(self.root)
        self.assertEqual([len(row.chunk) for row in rows], [2200, 2200, 2200, 1501])
        self.assertEqual([row.line for row in rows], [1, 1, 1, 2])

    def test_index_takes_code_files_and_git_hooks_but_no_lock_files(self) -> None:
        self.write_greeting()
        self.write_file("README.MD", text="# Greeting\n")
        self.write_file("lock.json", text="{}\n")
        self.write_file(".githooks/pre-push", text="exit 0\n")
        self.write_file("packages.lock.json", text="{}\n")
        self.write_file("hooks/pre-push", text="exit 0\n")
        self.write_file("notes.txt", text="hello\n")
        self.assertEqual(self.list_indexed_files(), {"greeting.py", "README.MD", "lock.json", ".githooks/pre-push"})

    def test_index_leaves_out_a_link_that_points_outside_the_repository(self) -> None:
        secret = self.create_folder() / "secret.py"
        secret.write_text("key = 1\n", encoding="utf-8")
        self.write_greeting()
        try:
            (self.root / "link.py").symlink_to(secret)
        except OSError:
            self.skipTest("This system does not let the test create a link.")
        self.assertEqual(self.list_indexed_files(), {"greeting.py"})

    def test_index_finds_nothing_in_a_repository_of_blank_files(self) -> None:
        self.write_file("blank.py", text="\n   \n")
        self.assertEqual(server.index_codebase(str(self.root)), "No indexable files found.")

    def test_index_folder_stays_out_of_git(self) -> None:
        self.write_greeting()
        server.index_codebase(str(self.root))
        status = subprocess.run(
            ["git", "status", "--porcelain", "--untracked-files=all"],
            cwd=self.root,
            capture_output=True,
            encoding="utf-8",
            check=True,
        )
        self.assertEqual(status.stdout, "?? greeting.py\n")

    def test_search_before_indexing_asks_for_the_index(self) -> None:
        answer = server.search_codebase(str(self.root), query="greeting")
        self.assertEqual(answer, "Index not found. Call index_codebase first.")

    def test_index_then_search_returns_the_file(self) -> None:
        self.write_greeting()
        self.assertTrue(server.index_codebase(str(self.root)).startswith("Indexed 1 chunks"))
        hits = server.search_codebase(str(self.root), query="greeting", limit=1, paths_only=True)
        self.assertEqual(hits, "greeting.py:1")
        self.assertEqual([call.kwargs["json"]["prompt"] for call in self.embed.call_args_list],
                         ["search_document: greeting.py\nprint('hello')\n", "search_query: greeting"])

    def test_search_shows_the_matching_text_with_its_place(self) -> None:
        self.write_greeting()
        server.index_codebase(str(self.root))
        self.assertEqual(server.search_codebase(str(self.root), query="greeting", limit=1),
                         "File: greeting.py:1\nprint('hello')\n")

    def test_ask_sends_the_context_then_the_tracked_file_then_the_task(self) -> None:
        self.write_greeting()
        prompt = self.ask_and_get_prompt("Summarise the file", context="A greeting tool.", files=["greeting.py"])
        self.assertEqual(
            prompt,
            "Context:\nA greeting tool.\n\n=== greeting.py\nprint('hello')\n\n\nTask:\nSummarise the file",
        )

    def test_ask_puts_the_skills_asked_for_before_the_task(self) -> None:
        self.write_file(".claude/skills/naming/SKILL.md", text="Spell every name out.")
        prompt = self.ask_and_get_prompt("Name the method", skills=["naming"])
        self.assertEqual(prompt, "Follow these project rules:\nSpell every name out.\n\nName the method")


class ClientTests(unittest.IsolatedAsyncioTestCase):
    def setUp(self) -> None:
        self.root = pathlib.Path(self.enterContext(tempfile.TemporaryDirectory()))
        subprocess.run(["git", "init", "-q", str(self.root)], check=True)
        (self.root / ".gitignore").write_text("secret.py\n", encoding="utf-8")
        (self.root / "secret.py").write_text("key = 1\n", encoding="utf-8")
        (self.root / ".claude" / "skills" / "naming").mkdir(parents=True)
        self.post = self.enterContext(mock.patch.object(httpx, "post"))

    async def call_refused_ask(self, **arguments: object) -> str:
        async with Client(server.mcp) as client:
            result = await client.call_tool(
                "ask_local_llm", {"prompt": "Summarise", "model": "chat-model", **arguments})
        self.assertTrue(result.is_error)
        self.post.assert_not_called()
        return result.content[0].text

    async def test_client_is_told_which_file_may_not_be_read(self) -> None:
        message = await self.call_refused_ask(repo_path=str(self.root), files=["secret.py"])
        self.assertIn("secret.py: not a text file of this repository", message)

    async def test_client_is_told_which_skills_exist(self) -> None:
        message = await self.call_refused_ask(repo_path=str(self.root), skills=["unknown"])
        self.assertIn("No skill unknown. Known: naming", message)

    async def test_client_is_told_that_the_prompt_is_too_long(self) -> None:
        message = await self.call_refused_ask(prompt="x" * (server.MAX_PROMPT_CHARS + 1))
        self.assertIn(f"Prompt has {server.MAX_PROMPT_CHARS + 1} characters, the limit is {server.MAX_PROMPT_CHARS}: "
                      "send fewer files.", message)


if __name__ == "__main__":
    unittest.main()
