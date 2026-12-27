import pathlib
import subprocess
import tempfile
import unittest
from dataclasses import dataclass
from unittest import mock

import httpx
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


class LocalModelTests(unittest.TestCase):
    def setUp(self) -> None:
        self.posts: list[Post] = []
        self.enterContext(mock.patch.object(httpx, "post", side_effect=self.record))

    def record(self, url: str, json: dict[str, object] | None = None, timeout: float | None = None) -> MockReply:
        self.posts.append(Post(url, json))
        return MockReply()

    def test_ask_refuses_without_a_model(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        with self.assertRaisesRegex(ToolError, "LOCAL_CODER_MODEL"):
            server.ask_local_llm("hi")
        self.assertEqual(self.posts, [])

    def test_ask_sends_the_model_passed(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        self.assertEqual(server.ask_local_llm("hi", model="m1"), "ok")
        self.assertEqual(self.posts[-1].body["model"], "m1")

    def test_ask_sends_the_configured_model(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", "m2"))
        server.ask_local_llm("hi")
        self.assertEqual(self.posts[-1].body["model"], "m2")

    def test_unload_without_a_model_frees_only_the_embedding_model(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        message = server.unload_local_llm()
        self.assertEqual([post.url.rsplit("/", 1)[1] for post in self.posts], ["embed"])
        self.assertIn("LOCAL_CODER_MODEL", message)

    def test_unload_with_a_model_frees_the_chat_model_then_the_embedding_model(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", "m2"))
        server.unload_local_llm()
        self.assertEqual([post.url.rsplit("/", 1)[1] for post in self.posts], ["generate", "embed"])
        self.assertEqual(self.posts[0].body["model"], "m2")

    def test_unload_asks_for_the_model_to_leave_memory_at_once(self) -> None:
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        server.unload_local_llm()
        self.assertEqual(self.posts[0].body["keep_alive"], 0)


class RepositoryTests(unittest.TestCase):
    def setUp(self) -> None:
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = pathlib.Path(folder.name)
        subprocess.run(["git", "init", "-q", str(self.root)], check=True)
        self.embed = self.enterContext(mock.patch.object(httpx, "post", return_value=MockEmbedding()))

    def write_file(self, name: str, text: str) -> None:
        (self.root / name).write_text(text, encoding="utf-8")

    def test_long_files_are_split_into_overlapping_chunks_on_their_lines(self) -> None:
        self.write_file("a.py", "x" * 4500 + "\n" + "y" * 3000)
        rows = server._chunk_rows(self.root)
        self.assertEqual([len(row["chunk"]) for row in rows], [2200, 2200, 2200, 1501])
        self.assertEqual([row["line"] for row in rows], [1, 1, 1, 2])

    def test_index_then_search_returns_the_file(self) -> None:
        self.write_file("a.py", "print('a')\n")
        self.assertTrue(server.index_codebase(str(self.root)).startswith("Indexed 1 chunks"))
        self.assertEqual(server.search_codebase(str(self.root), "query", limit=1, paths_only=True), "a.py:1")
        self.assertEqual([call.kwargs["json"]["prompt"] for call in self.embed.call_args_list],
                         ["search_document: a.py\nprint('a')\n", "search_query: query"])

    def test_search_shows_the_matching_text_with_its_place(self) -> None:
        self.write_file("a.py", "print('a')\n")
        server.index_codebase(str(self.root))
        self.assertEqual(server.search_codebase(str(self.root), "query", limit=1),
                         "File: a.py:1\nprint('a')\n")

    def test_ask_sends_the_text_of_a_file_the_repository_tracks(self) -> None:
        self.write_file("a.py", "print('a')\n")
        with mock.patch.object(httpx, "post", return_value=MockReply()) as post:
            server.ask_local_llm("x", repo_path=str(self.root), files=["a.py"], model="m1")
        self.assertIn("=== a.py\nprint('a')\n", post.call_args.kwargs["json"]["prompt"])

    def test_ask_refuses_a_file_that_git_ignores(self) -> None:
        self.write_file(".gitignore", "secret.py\n")
        self.write_file("secret.py", "key = 1\n")
        with self.assertRaisesRegex(ValueError, "not a text file"):
            server.ask_local_llm("x", repo_path=str(self.root), files=["secret.py"], model="m1")

    def test_ask_sends_a_prompt_exactly_at_the_limit(self) -> None:
        with mock.patch.object(httpx, "post", return_value=MockReply()) as post:
            self.assertEqual(server.ask_local_llm("x" * server.MAX_PROMPT_CHARS, model="m1"), "ok")
        self.assertEqual(len(post.call_args.kwargs["json"]["prompt"]), server.MAX_PROMPT_CHARS)

    def test_ask_refuses_a_prompt_longer_than_the_limit(self) -> None:
        with self.assertRaisesRegex(ValueError, "send fewer files"):
            server.ask_local_llm("x" * (server.MAX_PROMPT_CHARS + 1), model="m1")


if __name__ == "__main__":
    unittest.main()
