import unittest
from unittest import mock

import httpx
import server
from mcp.server.mcpserver.exceptions import ToolError


class MockReply:
    def raise_for_status(self):
        pass

    def json(self):
        return {"response": "ok"}


class LocalModelTests(unittest.TestCase):
    def setUp(self):
        self.sent = []
        self.enterContext(mock.patch.object(httpx, "post", side_effect=self.record))

    def record(self, url, json=None, timeout=None):
        self.sent.append((url, json))
        return MockReply()

    def test_ask_refuses_without_a_model(self):
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        with self.assertRaisesRegex(ToolError, "LOCAL_CODER_MODEL"):
            server.ask_local_llm("hi")
        self.assertEqual(self.sent, [])

    def test_ask_sends_the_model_passed(self):
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        self.assertEqual(server.ask_local_llm("hi", model="m1"), "ok")
        self.assertEqual(self.sent[-1][1]["model"], "m1")

    def test_ask_sends_the_configured_model(self):
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", "m2"))
        server.ask_local_llm("hi")
        self.assertEqual(self.sent[-1][1]["model"], "m2")

    def test_unload_without_a_model_frees_only_the_embedding_model(self):
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", ""))
        message = server.unload_local_llm()
        self.assertEqual([url.rsplit("/", 1)[1] for url, _ in self.sent], ["embed"])
        self.assertIn("LOCAL_CODER_MODEL", message)

    def test_unload_with_a_model_frees_the_chat_model_then_the_embedding_model(self):
        self.enterContext(mock.patch.object(server, "DEFAULT_MODEL", "m2"))
        server.unload_local_llm()
        self.assertEqual([url.rsplit("/", 1)[1] for url, _ in self.sent], ["generate", "embed"])
        self.assertEqual(self.sent[0][1]["model"], "m2")


if __name__ == "__main__":
    unittest.main()
