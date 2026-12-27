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


if __name__ == "__main__":
    unittest.main()
