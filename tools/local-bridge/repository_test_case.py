import pathlib
import subprocess
import tempfile
import unittest


class RepositoryTestCase(unittest.TestCase):
    def setUp(self) -> None:
        self.root = self.create_folder()
        subprocess.run(["git", "init", "-q", str(self.root)], check=True)

    def create_folder(self) -> pathlib.Path:
        return pathlib.Path(self.enterContext(tempfile.TemporaryDirectory()))

    def write_file(self, name: str, text: str) -> None:
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")
